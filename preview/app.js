/* Beast Cannon — Live Interactive Motion & HUD Preview App */
(function () {
  "use strict";

  const { SPECIES_META, META_BY_ID, SynthSfx, evaluatePose, renderActor, loadAllAssets, clamp } = window.BeastMotion;
  const { drawGearWheel, drawArcPowerGauge, drawDualChamberOrb } = window.BeastHUD;

  const canvas = document.getElementById("stage-canvas");
  const ctx = canvas.getContext("2d");
  const gearCanvas = document.getElementById("hud-gear-canvas");
  const gearCtx = gearCanvas.getContext("2d");
  const gaugeCanvas = document.getElementById("hud-gauge-canvas");
  const gaugeCtx = gaugeCanvas.getContext("2d");
  const orbCanvas = document.getElementById("hud-orb-canvas");
  const orbCtx = orbCanvas.getContext("2d");

  const sfx = new SynthSfx();

  const WEATHERS = [
    { id: "Clear", icon: "☀", label: "Clear" },
    { id: "RainShower", icon: "🌧", label: "Rain" },
    { id: "Gust", icon: "💨", label: "Gust ×2" },
    { id: "HighTide", icon: "🌊", label: "High Tide" },
    { id: "LowTide", icon: "🏖", label: "Low Tide" }
  ];

  const TURN_SAMPLE = [
    { name: "T1 Lion", team: "#e8a838" },
    { name: "T2 Shark", team: "#38a9e8" },
    { name: "T3 Wolf", team: "#96a8bd" },
    { name: "T1 Giraffe", team: "#e8a838" },
    { name: "T2 Mole", team: "#38a9e8" },
    { name: "T3 Eagle", team: "#96a8bd" },
    { name: "T1 Rhino", team: "#e8a838" },
    { name: "T2 Croc", team: "#38a9e8" }
  ];

  const state = {
    mode: "stage", // stage | spotlight | parade
    selectedId: "lion",
    walking: true,
    autoRoar: true,
    showHud: true,
    wind: 2.4,
    weatherIdx: 0,
    turnIdx: 0,
    turnTimer: 15,
    gearAngle: 0,
    aimDeg: 28,
    powerPct: 62,
    prevPowerPct: 48,
    speedMult: 1.0,
    selectedSlot: 0,
    camShake: 0,
    clock: 0,
    waterTideOffset: 0,
    holdMove: 0,
    holdAim: 0,
    assets: { robots: {}, loadedCount: 0 }
  };

  function makeActor(id, x, y, facing = 1) {
    const m = META_BY_ID[id] || META_BY_ID.lion;
    return {
      id,
      x,
      y,
      vx: 0,
      vy: 0,
      facing,
      phase: Math.random() * Math.PI * 2,
      lastHalfCycle: -1,
      speedNorm: 0.9,
      aimDeg: id === "giraffe" ? 64 : 28,
      recoil: 0,
      hp: m.hp,
      maxHp: m.hp,
      fuel: m.fuel,
      maxFuel: m.fuel,
      turtleDefense: false,
      moleBurrowed: false,
      undergroundTurns: 0,
      stealthed: false,
      stealthAlpha: 1,
      bleedAlert: false,
      airborne: id === "eagle",
      crashing: false,
      crashAngle: 0,
      jumping: false,
      breaching: false,
      inWater: id === "shark",
      thrashTimer: 0,
      shellRetract: 0,
      burrowDepth: 0,
      roarTimer: 0,
      roarDuration: m.roarSec,
      nextRoarIn: 1.8 + Math.random() * 5.0,
      blinkCooldown: 1.5 + Math.random() * 3.0,
      blinkTimer: 0,
      showOverhead: true
    };
  }

  let hero = makeActor("lion", 460, 448, 1);
  const paradeActors = SPECIES_META.map((m, i) => {
    const laneX = 120 + (i % 7) * 165;
    const laneY = i < 7 ? 310 : 485;
    const a = makeActor(m.id, laneX, laneY, i % 2 === 0 ? 1 : -1);
    a.nextRoarIn = 1.2 + i * 0.7;
    return a;
  });

  const pups = [];
  const projectiles = [];
  const ripples = [];
  const particles = [];
  const boulder = { x: 850, y: 405, r: 26, angle: 0, shakeX: 0 };
  const dummy = { active: false, x: 0, y: 0, vx: 0, vy: 0, rot: 0, life: 0 };

  function spawnRipple(x, y, maxR, color, lineWidth = 3) {
    ripples.push({ x, y, r: 8, maxR, color, lineWidth, alpha: 0.95 });
  }

  function spawnBurst(x, y, count, color, speed = 120, upBias = 60, size = 4) {
    for (let i = 0; i < count; i++) {
      const ang = Math.random() * Math.PI * 2;
      const spd = (0.3 + Math.random() * 0.7) * speed;
      particles.push({
        x, y,
        vx: Math.cos(ang) * spd,
        vy: Math.sin(ang) * spd - upBias,
        life: 0.55 + Math.random() * 0.5,
        maxLife: 1.0,
        size: size * (0.6 + Math.random() * 0.8),
        color
      });
    }
  }

  function triggerRoarFor(actor) {
    const m = META_BY_ID[actor.id] || META_BY_ID.lion;
    actor.roarDuration = m.roarSec;
    actor.roarTimer = m.roarSec;
    actor.nextRoarIn = 4.5 + Math.random() * 4.5;
    if (actor === hero) sfx.roar(actor.id);

    if (actor.id === "rhinoceros") {
      spawnBurst(actor.x + actor.facing * 52, actor.y - 68, 12, "rgba(235,244,250,0.8)", 90, 50, 7);
    } else if (actor.id === "wolf" || actor.id === "wolf_pup") {
      spawnRipple(actor.x + actor.facing * 24, actor.y - 88, 110, "#6ee8ff", 3);
    } else if (actor.id === "elephant") {
      spawnRipple(actor.x + actor.facing * 54, actor.y - 78, 125, "#ffd972", 3.5);
      state.camShake = Math.max(state.camShake, 5);
    } else if (actor.id === "lion" || actor.id === "eagle" || actor.id === "leopard") {
      spawnRipple(actor.x + actor.facing * 36, actor.y - 76, 115, "#ffcf56", 3.5);
      state.camShake = Math.max(state.camShake, 3);
    } else if (actor.id === "chameleon") {
      spawnRipple(actor.x + actor.facing * 28, actor.y - 54, 70, "#63ffd9", 2.5);
    } else if (actor.id === "crocodile" || actor.id === "shark") {
      spawnBurst(actor.x + actor.facing * 52, actor.y - 52, 8, "#ffe48f", 140, 20, 3);
    }
  }

  function fireFromHero() {
    hero.recoil = 1.0;
    state.prevPowerPct = state.powerPct;
    sfx.fire();
    state.camShake = Math.max(state.camShake, 4.5);
    const rad = (-state.aimDeg * Math.PI) / 180;
    const speed = 260 + state.powerPct * 6.4;
    const mx = hero.x + hero.facing * 42;
    const my = hero.y - 72;
    projectiles.push({
      x: mx,
      y: my,
      vx: Math.cos(rad) * speed * hero.facing,
      vy: Math.sin(rad) * speed,
      trail: [{ x: mx, y: my }],
      visibleFromStealth: hero.stealthed,
      color: hero.id === "chameleon" ? "#5fffe0" : hero.id === "shark" ? "#45d3ff" : "#ffae3b"
    });
    spawnBurst(mx, my, 10, "#ffcf66", 130, 30, 4.5);
    hero.fuel = Math.max(0, hero.fuel - 6);
  }

  function triggerSpecial() {
    if (hero.id === "turtle") {
      hero.turtleDefense = !hero.turtleDefense;
      triggerRoarFor(hero);
    } else if (hero.id === "mole") {
      hero.moleBurrowed = !hero.moleBurrowed;
      if (hero.moleBurrowed) {
        hero.undergroundTurns = Math.min(4, hero.undergroundTurns + 1);
        spawnBurst(hero.x, hero.y - 4, 16, "#8c5c34", 110, 120, 6);
      } else {
        hero.undergroundTurns = 0;
        spawnBurst(hero.x, hero.y - 4, 14, "#a87447", 120, 150, 5.5);
      }
      triggerRoarFor(hero);
    } else if (hero.id === "chameleon") {
      hero.stealthed = !hero.stealthed;
      spawnRipple(hero.x, hero.y - 52, 85, "#5fffe0", 3);
      fireFromHero();
    } else if (hero.id === "leopard" && !hero.jumping) {
      hero.jumping = true;
      hero.vy = -420;
      hero.fuel = Math.max(0, hero.fuel - 25);
      spawnBurst(hero.x, hero.y, 12, "#d2c1a0", 110, 60, 4);
    } else if (hero.id === "shark" && !hero.breaching) {
      hero.breaching = true;
      hero.vy = -450;
      spawnBurst(hero.x, hero.y - 10, 22, "rgba(180, 236, 255, 0.9)", 180, 210, 6);
      spawnRipple(hero.x, hero.y, 95, "#9ceeff", 3);
    } else if (hero.id === "eagle") {
      if (hero.airborne) {
        hero.airborne = false;
        hero.crashing = true;
        hero.vy = 20;
        triggerRoarFor(hero);
      } else {
        hero.airborne = true;
        hero.crashing = false;
      }
    } else if (hero.id === "crocodile") {
      hero.thrashTimer = 0.85;
      triggerRoarFor(hero);
      dummy.active = true;
      dummy.x = hero.x + hero.facing * 52;
      dummy.y = hero.y - 52;
      const randAng = (28 + Math.random() * 62) * (Math.PI / 180);
      const randSpd = 340 + Math.random() * 240;
      dummy.vx = Math.cos(randAng) * randSpd * hero.facing;
      dummy.vy = -Math.sin(randAng) * randSpd;
      dummy.life = 2.4;
    } else if (hero.id === "wolf") {
      if (pups.length >= 5) pups.shift();
      const pup = makeActor("wolf_pup", hero.x + hero.facing * 48, hero.y, hero.facing);
      pup.age = 1;
      pup.showOverhead = false;
      pups.push(pup);
      triggerRoarFor(hero);
    } else if (hero.id === "elephant") {
      spawnRipple(hero.x, hero.y, 210, "#ffd972", 4);
      boulder.shakeX = (Math.random() - 0.5) * 14;
      state.camShake = 7;
      triggerRoarFor(hero);
    } else if (hero.id === "rhinoceros") {
      hero.x += hero.facing * 56;
      spawnBurst(hero.x - hero.facing * 20, hero.y - 10, 16, "#dce5ee", 140, 80, 6);
      state.camShake = 6;
      triggerRoarFor(hero);
    } else {
      triggerRoarFor(hero);
      fireFromHero();
    }
    syncUiButtons();
  }

  function selectSpecies(id) {
    state.selectedId = id;
    const prevBleed = hero.bleedAlert;
    hero = makeActor(id, id === "shark" ? 1050 : 460, id === "eagle" ? 290 : id === "shark" ? 492 : 448, 1);
    if (state.assets && state.assets.animsJson && state.assets.animsJson[id]) {
      hero.animProfile = state.assets.animsJson[id];
    }
    hero.bleedAlert = prevBleed;
    state.aimDeg = hero.aimDeg;
    const m = META_BY_ID[id];
    document.getElementById("rng-aim").max = String(m.maxAim);
    document.getElementById("rng-aim").value = String(state.aimDeg);
    document.getElementById("lbl-aim").textContent = `${Math.round(state.aimDeg)}°`;
    document.getElementById("info-name").textContent = `${m.icon} ${m.name}`;
    document.getElementById("info-habitat").textContent = m.habitat;
    document.getElementById("info-gimmick").textContent = m.gimmick;
    document.getElementById("info-stats").innerHTML =
      `<span>HP ${m.hp}</span><span>Fuel ${m.fuel}</span><span>Slope ${m.slope}°</span><span>Aim ${m.maxAim}°</span>`;
    document.querySelectorAll(".roster-btn").forEach((b) => b.classList.toggle("active", b.dataset.id === id));
    syncUiButtons();
  }

  function syncUiButtons() {
    document.getElementById("btn-walk").textContent = state.walking ? "Pause Walk" : "Resume Walk";
    document.getElementById("btn-turtle").textContent = hero.turtleDefense ? "Turtle: DEF" : "Turtle Mode";
    document.getElementById("btn-mole").textContent = hero.moleBurrowed ? `Burrow (${hero.undergroundTurns}/3)` : "Mole Burrow";
    document.getElementById("btn-bleed").textContent = hero.bleedAlert ? "Bleed Alert: ON" : "Bleed Alert";
    document.getElementById("orb-bleed-badge").hidden = !hero.bleedAlert;
    document.getElementById("orb-surface-badge").hidden = !(hero.id === "mole" && hero.moleBurrowed && hero.undergroundTurns >= 3);
    const center = document.getElementById("dpad-center");
    center.textContent = {
      turtle: hero.turtleDefense ? "ATK" : "DEF",
      mole: hero.moleBurrowed ? "UP" : "DIG",
      eagle: hero.airborne ? "LAND" : "FLY",
      leopard: "JUMP",
      crocodile: "BITE",
      shark: "LEAP"
    }[hero.id] || "FIRE";
    renderTurnQueue();
  }

  function renderTurnQueue() {
    const q = document.getElementById("turn-queue");
    q.innerHTML = "";
    TURN_SAMPLE.forEach((p, idx) => {
      const el = document.createElement("span");
      el.className = "turn-badge" + (idx === state.turnIdx ? " active" : "") + (hero.bleedAlert && idx === 1 ? " leak" : "");
      el.style.borderColor = p.team;
      el.textContent = p.name;
      q.appendChild(el);
    });
  }

  function initControls() {
    const grid = document.getElementById("roster-grid");
    SPECIES_META.forEach((m) => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "roster-btn" + (m.id === state.selectedId ? " active" : "");
      btn.dataset.id = m.id;
      btn.innerHTML = `<span>${m.icon}</span><span>${m.name}</span>`;
      btn.addEventListener("click", () => selectSpecies(m.id));
      grid.appendChild(btn);
    });

    const slotsEl = document.getElementById("action-slots");
    const slotDefs = [
      ["💥", "BASIC"], ["⚡", "SPEC"], ["🌟", "ULT"],
      ["🔧", "REPAIR"], ["×2", "DOUBLE"], ["💧", "WATER"]
    ];
    slotDefs.forEach(([ico, lbl], idx) => {
      const s = document.createElement("button");
      s.type = "button";
      s.className = "action-slot" + (idx === 0 ? " selected" : "");
      s.innerHTML = `<span class="slot-ico">${ico}</span><span>${lbl}</span>`;
      s.addEventListener("click", () => {
        state.selectedSlot = idx;
        slotsEl.querySelectorAll(".action-slot").forEach((el, i) => el.classList.toggle("selected", i === idx));
        if (idx === 0) fireFromHero();
        if (idx === 1 || idx === 2) triggerSpecial();
        if (idx === 3) hero.hp = Math.min(hero.maxHp, hero.hp + 180);
      });
      slotsEl.appendChild(s);
    });

    document.querySelectorAll(".tab-btn").forEach((btn) => {
      btn.addEventListener("click", () => {
        state.mode = btn.dataset.mode;
        document.querySelectorAll(".tab-btn").forEach((b) => b.classList.toggle("active", b === btn));
      });
    });

    document.getElementById("chk-auto-roar").addEventListener("change", (e) => { state.autoRoar = e.target.checked; });
    document.getElementById("chk-show-hud").addEventListener("change", (e) => {
      state.showHud = e.target.checked;
      document.getElementById("hud-overlay").classList.toggle("hidden", !state.showHud);
    });
    document.getElementById("chk-sound").addEventListener("change", (e) => { sfx.enabled = e.target.checked; });

    document.getElementById("btn-walk").addEventListener("click", () => { state.walking = !state.walking; syncUiButtons(); });
    document.getElementById("btn-roar").addEventListener("click", () => triggerRoarFor(hero));
    document.getElementById("btn-fire").addEventListener("click", fireFromHero);
    document.getElementById("btn-special").addEventListener("click", triggerSpecial);
    document.getElementById("btn-turtle").addEventListener("click", () => {
      if (hero.id !== "turtle") selectSpecies("turtle");
      hero.turtleDefense = !hero.turtleDefense;
      triggerRoarFor(hero);
      syncUiButtons();
    });
    document.getElementById("btn-mole").addEventListener("click", () => {
      if (hero.id !== "mole") selectSpecies("mole");
      hero.moleBurrowed = !hero.moleBurrowed;
      hero.undergroundTurns = hero.moleBurrowed ? (hero.undergroundTurns % 4) + 1 : 0;
      triggerRoarFor(hero);
      syncUiButtons();
    });
    document.getElementById("btn-bleed").addEventListener("click", () => {
      hero.bleedAlert = !hero.bleedAlert;
      if (hero.bleedAlert) hero.hp = Math.max(120, hero.hp - 70);
      syncUiButtons();
    });
    document.getElementById("btn-stealth").addEventListener("click", () => {
      hero.stealthed = !hero.stealthed;
      spawnRipple(hero.x, hero.y - 52, 80, "#5fffe0", 3);
    });

    document.getElementById("btn-weather").addEventListener("click", () => {
      state.weatherIdx = (state.weatherIdx + 1) % WEATHERS.length;
      const cur = WEATHERS[state.weatherIdx];
      const nxt = WEATHERS[(state.weatherIdx + 1) % WEATHERS.length];
      document.getElementById("weather-icon").textContent = cur.icon;
      document.getElementById("weather-label").textContent = `${cur.label} → ${nxt.label}`;
      state.waterTideOffset = cur.id === "HighTide" ? -26 : cur.id === "LowTide" ? 22 : cur.id === "RainShower" ? -10 : 0;
    });

    document.getElementById("wind-pill").addEventListener("click", () => {
      state.wind = Math.round((Math.random() * 16 - 8) * 10) / 10;
      document.getElementById("wind-arrow").textContent = state.wind >= 0 ? "→" : "←";
      document.getElementById("wind-val").textContent = Math.abs(state.wind).toFixed(1);
    });

    document.getElementById("rng-aim").addEventListener("input", (e) => {
      state.aimDeg = Number(e.target.value);
      hero.aimDeg = state.aimDeg;
      document.getElementById("lbl-aim").textContent = `${Math.round(state.aimDeg)}°`;
    });
    document.getElementById("rng-power").addEventListener("input", (e) => {
      state.powerPct = Number(e.target.value);
      document.getElementById("lbl-power").textContent = `${Math.round(state.powerPct)}%`;
    });
    document.getElementById("rng-speed").addEventListener("input", (e) => {
      state.speedMult = Number(e.target.value);
      document.getElementById("lbl-speed").textContent = `${state.speedMult.toFixed(2)}×`;
    });

    // D-Pad press-and-hold controls
    const bindHold = (id, fn) => {
      const el = document.getElementById(id);
      const start = (e) => { e.preventDefault(); fn(true); };
      const stop = () => fn(false);
      el.addEventListener("pointerdown", start);
      window.addEventListener("pointerup", stop);
    };
    bindHold("dpad-left", (on) => { state.holdMove = on ? -1 : 0; });
    bindHold("dpad-right", (on) => { state.holdMove = on ? 1 : 0; });
    bindHold("dpad-up", (on) => { state.holdAim = on ? 1 : 0; });
    bindHold("dpad-down", (on) => { state.holdAim = on ? -1 : 0; });
    document.getElementById("dpad-center").addEventListener("click", () => {
      if (["turtle", "mole", "eagle", "leopard", "crocodile", "shark"].includes(hero.id)) triggerSpecial();
      else fireFromHero();
    });

    window.addEventListener("keydown", (e) => {
      const k = e.key.toLowerCase();
      if (k === "a" || k === "arrowleft") state.holdMove = -1;
      if (k === "d" || k === "arrowright") state.holdMove = 1;
      if (k === "w" || k === "arrowup") state.holdAim = 1;
      if (k === "s" || k === "arrowdown") state.holdAim = -1;
      if (k === "r") triggerRoarFor(hero);
      if (k === " ") { e.preventDefault(); fireFromHero(); }
      if (k === "e") triggerSpecial();
      if (k === "b") {
        hero.bleedAlert = !hero.bleedAlert;
        syncUiButtons();
      }
    });
    window.addEventListener("keyup", (e) => {
      const k = e.key.toLowerCase();
      if (["a", "d", "arrowleft", "arrowright"].includes(k)) state.holdMove = 0;
      if (["w", "s", "arrowup", "arrowdown"].includes(k)) state.holdAim = 0;
    });
  }

  function updateActor(actor, dt, minX, maxX, groundFn) {
    const m = META_BY_ID[actor.id] || META_BY_ID.lion;
    if (actor.thrashTimer > 0) actor.thrashTimer = Math.max(0, actor.thrashTimer - dt);

    const activeWalk = actor === hero
      ? (state.holdMove !== 0 || state.walking)
      : true;
    const dir = actor === hero && state.holdMove !== 0 ? state.holdMove : actor.facing;
    if (actor === hero && state.holdMove !== 0) actor.facing = state.holdMove;

    const defenseSlow = actor.turtleDefense ? 0.42 : 1.0;
    const moveSpd = (actor.id === "eagle" ? 115 : actor.id === "leopard" ? 132 : actor.id === "turtle" ? 48 : 84) * state.speedMult * defenseSlow;

    if (activeWalk && !actor.crashing) {
      actor.x += dir * moveSpd * dt;
      actor.speedNorm = clamp(moveSpd / 85, 0, 1.3);
      if (actor.x > maxX) { actor.x = maxX; actor.facing = -1; }
      if (actor.x < minX) { actor.x = minX; actor.facing = 1; }
      if (actor === hero && state.holdMove !== 0) {
        state.gearAngle += state.holdMove * dt * 2.8;
        actor.fuel = Math.max(0, actor.fuel - dt * 6);
      }
    } else {
      actor.speedNorm = lerp(actor.speedNorm, 0, dt * 8);
    }

    // Vertical physics (Leopard jump, Shark breach, Eagle flight/crash)
    if (actor.jumping || actor.breaching || actor.crashing) {
      actor.vy += 900 * dt;
      actor.y += actor.vy * dt;
      const gY = groundFn(actor.x);
      if (actor.y >= gY) {
        actor.y = gY;
        if (actor.crashing) {
          actor.crashing = false;
          spawnBurst(actor.x, actor.y, 18, "#c2b298", 160, 90, 5.5);
          state.camShake = 7;
        }
        actor.jumping = false;
        actor.breaching = false;
        actor.vy = 0;
        if (actor.id === "shark") {
          spawnBurst(actor.x, actor.y - 4, 20, "rgba(180,238,255,0.92)", 175, 190, 5);
          spawnRipple(actor.x, actor.y, 105, "#a3eeff", 3);
        }
      }
    } else if (actor.id === "eagle" && actor.airborne) {
      actor.y = lerp(actor.y, 260 + Math.sin(state.clock * 1.4) * 18, dt * 3);
    } else if (actor.id === "shark") {
      actor.y = lerp(actor.y, 492 + state.waterTideOffset * 0.65, dt * 3);
    } else {
      actor.y = groundFn(actor.x);
    }

    // Periodic auto-roar!
    if (state.autoRoar && actor.roarTimer <= 0) {
      actor.nextRoarIn -= dt;
      if (actor.nextRoarIn <= 0) triggerRoarFor(actor);
    }

    const pose = evaluatePose(actor, dt, state.clock);
    if (pose.stepEvent && actor.id === "elephant" && actor === hero) {
      spawnRipple(actor.x, actor.y + 2, 165, "#f2c96b", 2.5);
      boulder.shakeX = (Math.random() - 0.5) * 10;
      state.camShake = Math.max(state.camShake, 3.2);
      spawnBurst(actor.x, actor.y, 6, "rgba(195,168,128,0.8)", 60, 50, 4.5);
    }
    if (pose.stepEvent && actor.speedNorm > 0.25 && actor.id !== "shark" && actor.id !== "eagle") {
      spawnBurst(actor.x - actor.facing * 14, actor.y, 3, "rgba(195,175,140,0.65)", 42, 35, 3.5);
    }
    return pose;
  }

  function groundAtStage(x) {
    // Lush stepped cliff + central bay plateau
    if (x < 920) {
      return 446 + Math.sin(x * 0.008) * 14 - (x > 640 ? (x - 640) * 0.14 : 0);
    }
    return 492 + state.waterTideOffset;
  }

  function drawStageBackground(w, h) {
    // Bright eco-mecha sky gradient
    const sky = ctx.createLinearGradient(0, 0, 0, h);
    const rain = WEATHERS[state.weatherIdx].id === "RainShower";
    sky.addColorStop(0, rain ? "#29465e" : "#2f74a8");
    sky.addColorStop(0.55, rain ? "#56798e" : "#7dc6e8");
    sky.addColorStop(1, rain ? "#829ea8" : "#d9f0e4");
    ctx.fillStyle = sky;
    ctx.fillRect(0, 0, w, h);

    // Distant mountains
    ctx.fillStyle = rain ? "rgba(62,88,108,0.55)" : "rgba(74,132,160,0.45)";
    ctx.beginPath();
    ctx.moveTo(0, 420);
    ctx.lineTo(190, 260);
    ctx.lineTo(390, 385);
    ctx.lineTo(610, 240);
    ctx.lineTo(840, 390);
    ctx.lineTo(1060, 290);
    ctx.lineTo(1280, 390);
    ctx.lineTo(1280, h);
    ctx.lineTo(0, h);
    ctx.closePath();
    ctx.fill();

    // Sun glow
    if (!rain) {
      const sun = ctx.createRadialGradient(220, 120, 10, 220, 120, 120);
      sun.addColorStop(0, "rgba(255, 244, 196, 0.92)");
      sun.addColorStop(1, "rgba(255, 244, 196, 0)");
      ctx.fillStyle = sun;
      ctx.fillRect(80, 0, 280, 260);
    }

    // Drifting clouds
    ctx.fillStyle = rain ? "rgba(180,198,210,0.55)" : "rgba(255,255,255,0.68)";
    for (let i = 0; i < 4; i++) {
      const cx = ((i * 340 + state.clock * (12 + state.wind * 2.5)) % (w + 220)) - 110;
      const cy = 90 + (i % 2) * 52;
      ctx.beginPath();
      ctx.ellipse(cx, cy, 62, 22, 0, 0, Math.PI * 2);
      ctx.ellipse(cx - 32, cy + 6, 36, 16, 0, 0, Math.PI * 2);
      ctx.ellipse(cx + 34, cy + 5, 38, 17, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    if (state.mode === "spotlight") {
      // Clean studio turntable grid
      ctx.fillStyle = "#1c2b3a";
      ctx.fillRect(0, 0, w, h);
      const spot = ctx.createRadialGradient(w * 0.5, h * 0.45, 20, w * 0.5, h * 0.45, 380);
      spot.addColorStop(0, "#2f4b63");
      spot.addColorStop(1, "#101a24");
      ctx.fillStyle = spot;
      ctx.fillRect(0, 0, w, h);
      ctx.strokeStyle = "rgba(217, 164, 65, 0.25)";
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(w * 0.5, 456, 260, 42, 0, 0, Math.PI * 2);
      ctx.stroke();
      return;
    }

    // Lush emerald cliff landmass
    ctx.beginPath();
    ctx.moveTo(0, groundAtStage(0));
    for (let x = 0; x <= 930; x += 20) ctx.lineTo(x, groundAtStage(x));
    ctx.lineTo(955, h);
    ctx.lineTo(0, h);
    ctx.closePath();
    const soil = ctx.createLinearGradient(0, 420, 0, h);
    soil.addColorStop(0, "#9b6a40");
    soil.addColorStop(1, "#4e331f");
    ctx.fillStyle = soil;
    ctx.fill();

    // Mossy grass cap
    ctx.beginPath();
    ctx.moveTo(0, groundAtStage(0));
    for (let x = 0; x <= 920; x += 18) ctx.lineTo(x, groundAtStage(x));
    for (let x = 920; x >= 0; x -= 18) ctx.lineTo(x, groundAtStage(x) + 18);
    ctx.closePath();
    ctx.fillStyle = "#56b54e";
    ctx.fill();

    // Animated water bay (right side)
    const waterTop = 472 + state.waterTideOffset;
    const wg = ctx.createLinearGradient(0, waterTop, 0, h);
    wg.addColorStop(0, "rgba(42, 188, 232, 0.80)");
    wg.addColorStop(1, "rgba(12, 68, 122, 0.96)");
    ctx.fillStyle = wg;
    ctx.beginPath();
    ctx.moveTo(890, h);
    for (let x = 890; x <= w; x += 14) {
      const wy = waterTop + Math.sin(state.clock * 2.8 + x * 0.04) * 5;
      ctx.lineTo(x, wy);
    }
    ctx.lineTo(w, h);
    ctx.closePath();
    ctx.fill();

    // Environment props (Tree, Bush, Rolling Boulder)
    if (state.mode === "stage") {
      const sway = Math.sin(state.clock * 1.6) * state.wind * 0.8;
      // Tree
      if (state.assets.tree) {
        ctx.save();
        ctx.translate(185, groundAtStage(185));
        ctx.rotate((sway * Math.PI) / 180);
        ctx.drawImage(state.assets.tree, -55, -130, 110, 130);
        ctx.restore();
      } else {
        ctx.save();
        ctx.translate(185, groundAtStage(185));
        ctx.fillStyle = "#6e4a2b";
        ctx.fillRect(-10, -76, 20, 76);
        ctx.rotate((sway * Math.PI) / 180);
        ctx.fillStyle = "#3f9c42";
        ctx.beginPath();
        ctx.arc(0, -88, 42, 0, Math.PI * 2);
        ctx.fill();
        ctx.restore();
      }

      // Bush (stealth cover)
      if (state.assets.bush) {
        ctx.drawImage(state.assets.bush, 285, groundAtStage(315) - 52, 74, 52);
      } else {
        ctx.fillStyle = "#338c46";
        ctx.beginPath();
        ctx.arc(312, groundAtStage(312) - 18, 22, 0, Math.PI * 2);
        ctx.arc(336, groundAtStage(336) - 15, 18, 0, Math.PI * 2);
        ctx.fill();
      }

      // Rolling Boulder (reacts to Elephant tremors!)
      boulder.shakeX *= 0.86;
      const bx = boulder.x + boulder.shakeX;
      const by = groundAtStage(boulder.x) - boulder.r + 4;
      ctx.save();
      ctx.translate(bx, by);
      ctx.rotate(boulder.angle);
      if (state.assets.boulder) {
        ctx.drawImage(state.assets.boulder, -boulder.r, -boulder.r, boulder.r * 2, boulder.r * 2);
      } else {
        ctx.fillStyle = "#7a858f";
        ctx.strokeStyle = "#2b333b";
        ctx.lineWidth = 3;
        ctx.beginPath();
        ctx.arc(0, 0, boulder.r, 0, Math.PI * 2);
        ctx.fill();
        ctx.stroke();
      }
      ctx.restore();
    }

    // Rain streaks
    if (rain) {
      ctx.strokeStyle = "rgba(210, 238, 255, 0.42)";
      ctx.lineWidth = 1.5;
      for (let i = 0; i < 42; i++) {
        const rx = ((i * 73 + state.clock * 220 * (state.wind >= 0 ? 1 : -1)) % w + w) % w;
        const ry = ((i * 119 + state.clock * 640) % h);
        ctx.beginPath();
        ctx.moveTo(rx, ry);
        ctx.lineTo(rx + state.wind * 2, ry + 18);
        ctx.stroke();
      }
    }
  }

  let lastTs = performance.now();
  function frame(ts) {
    const dt = Math.min(0.05, (ts - lastTs) / 1000);
    lastTs = ts;
    state.clock += dt;

    // 15s turn timer loop
    state.turnTimer -= dt;
    if (state.turnTimer <= 0) {
      state.turnTimer = 15;
      state.turnIdx = (state.turnIdx + 1) % TURN_SAMPLE.length;
      if (hero.bleedAlert) hero.hp = Math.max(80, hero.hp - 35);
      renderTurnQueue();
    }
    document.getElementById("timer-text").textContent = `${Math.ceil(state.turnTimer)}s`;
    document.getElementById("timer-dot").style.background = state.turnTimer <= 4 ? "#ff9933" : "#58c962";

    // Hold-to-aim input
    if (state.holdAim !== 0) {
      const m = META_BY_ID[hero.id];
      state.aimDeg = clamp(state.aimDeg + state.holdAim * dt * 42, -15, m.maxAim);
      hero.aimDeg = state.aimDeg;
      document.getElementById("rng-aim").value = String(Math.round(state.aimDeg));
      document.getElementById("lbl-aim").textContent = `${Math.round(state.aimDeg)}°`;
    }

    // Regenerate fuel gently if idle
    if (state.holdMove === 0) hero.fuel = Math.min(hero.maxFuel, hero.fuel + dt * 5);

    ctx.save();
    if (state.camShake > 0.1) {
      ctx.translate((Math.random() - 0.5) * state.camShake, (Math.random() - 0.5) * state.camShake);
      state.camShake *= 0.88;
    }

    drawStageBackground(canvas.width, canvas.height);

    if (state.mode === "parade") {
      paradeActors.forEach((a, i) => {
        const laneY = i < 7 ? 310 : 482;
        const minX = 95;
        const maxX = 1185;
        const pose = updateActor(a, dt, minX, maxX, () => laneY);
        renderActor(ctx, a, state.assets, pose, a.x, a.y, a.id === "wolf_pup" ? 72 : 108, state.clock);
      });
    } else if (state.mode === "spotlight") {
      const pose = evaluatePose(hero, dt, state.clock);
      hero.speedNorm = state.walking ? state.speedMult * (hero.turtleDefense ? 0.42 : 1.0) : 0;
      if (state.autoRoar && hero.roarTimer <= 0) {
        hero.nextRoarIn -= dt;
        if (hero.nextRoarIn <= 0) triggerRoarFor(hero);
      }
      renderActor(ctx, hero, state.assets, pose, 640, 444, 240, state.clock);
    } else {
      const minX = hero.id === "shark" ? 950 : 120;
      const maxX = hero.id === "shark" ? 1200 : 810;
      const pose = updateActor(hero, dt, minX, maxX, groundAtStage);
      renderActor(ctx, hero, state.assets, pose, hero.x, hero.y, hero.id === "wolf_pup" ? 92 : 148, state.clock);
    }

    // Update & draw WolfPups
    for (let i = pups.length - 1; i >= 0; i--) {
      const p = pups[i];
      p.age += dt * 0.45;
      p.x += p.facing * 52 * dt;
      p.y = groundAtStage(p.x);
      p.speedNorm = 1;
      const pp = evaluatePose(p, dt, state.clock);
      renderActor(ctx, p, state.assets, pp, p.x, p.y, 70, state.clock);
      if (p.age >= 5 || p.x > 880 || p.x < 60) {
        spawnBurst(p.x, p.y - 16, 18, "#ffd07a", 150, 120, 6);
        spawnRipple(p.x, p.y, 68, "#ff9933", 3);
        pups.splice(i, 1);
      }
    }

    // Crocodile tossed dummy
    if (dummy.active) {
      dummy.life -= dt;
      dummy.vy += 680 * dt;
      dummy.x += dummy.vx * dt;
      dummy.y += dummy.vy * dt;
      dummy.rot += dt * 11;
      ctx.save();
      ctx.translate(dummy.x, dummy.y);
      ctx.rotate(dummy.rot);
      ctx.fillStyle = "#d9a441";
      ctx.strokeStyle = "#2b1c07";
      ctx.lineWidth = 2;
      ctx.fillRect(-14, -20, 28, 40);
      ctx.strokeRect(-14, -20, 28, 40);
      ctx.restore();
      if (dummy.y > groundAtStage(dummy.x) || dummy.life <= 0) {
        spawnBurst(dummy.x, Math.min(dummy.y, groundAtStage(dummy.x)), 12, "#d8c6a6", 130, 80, 4.5);
        dummy.active = false;
      }
    }

    // Projectiles (Chameleon shot trajectory remains visible even in stealth!)
    for (let i = projectiles.length - 1; i >= 0; i--) {
      const pr = projectiles[i];
      pr.vx += state.wind * 18 * dt;
      pr.vy += 520 * dt;
      pr.x += pr.vx * dt;
      pr.y += pr.vy * dt;
      pr.trail.push({ x: pr.x, y: pr.y });
      if (pr.trail.length > 42) pr.trail.shift();

      ctx.save();
      ctx.strokeStyle = pr.visibleFromStealth ? "#5fffe0" : "rgba(255, 224, 120, 0.8)";
      ctx.lineWidth = pr.visibleFromStealth ? 3.5 : 2.5;
      if (pr.visibleFromStealth) ctx.setLineDash([7, 5]);
      ctx.beginPath();
      pr.trail.forEach((pt, idx) => (idx === 0 ? ctx.moveTo(pt.x, pt.y) : ctx.lineTo(pt.x, pt.y)));
      ctx.stroke();
      ctx.restore();

      ctx.fillStyle = pr.color;
      ctx.beginPath();
      ctx.arc(pr.x, pr.y, 7, 0, Math.PI * 2);
      ctx.fill();

      if (pr.x < -40 || pr.x > canvas.width + 40 || pr.y > groundAtStage(pr.x)) {
        spawnBurst(pr.x, Math.min(pr.y, groundAtStage(pr.x)), 18, "#ffcf56", 180, 120, 5.5);
        spawnRipple(pr.x, Math.min(pr.y, groundAtStage(pr.x)), 74, "#ffa63b", 3.5);
        projectiles.splice(i, 1);
      }
    }

    // Expanding shockwave / sonic rings
    for (let i = ripples.length - 1; i >= 0; i--) {
      const r = ripples[i];
      r.r += (r.maxR - r.r) * dt * 6.5 + 16 * dt;
      r.alpha -= dt * 1.4;
      if (r.alpha <= 0.02) { ripples.splice(i, 1); continue; }
      ctx.save();
      ctx.globalAlpha = r.alpha;
      ctx.strokeStyle = r.color;
      ctx.lineWidth = r.lineWidth;
      ctx.beginPath();
      ctx.arc(r.x, r.y, r.r, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    // Particles (dust, steam, soil clods, splash droplets — ZERO red blood!)
    for (let i = particles.length - 1; i >= 0; i--) {
      const p = particles[i];
      p.life -= dt;
      if (p.life <= 0) { particles.splice(i, 1); continue; }
      p.vy += 320 * dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      ctx.save();
      ctx.globalAlpha = clamp(p.life / 0.55, 0, 1);
      ctx.fillStyle = p.color;
      ctx.beginPath();
      ctx.arc(p.x, p.y, p.size, 0, Math.PI * 2);
      ctx.fill();
      ctx.restore();
    }

    ctx.restore();

    // Update Canvas HUD elements
    if (state.showHud) {
      drawGearWheel(gearCtx, gearCanvas.width, gearCanvas.height, state.gearAngle);
      drawArcPowerGauge(gaugeCtx, gaugeCanvas.width, gaugeCanvas.height, state.powerPct, state.prevPowerPct);
      drawDualChamberOrb(orbCtx, orbCanvas.width, orbCanvas.height, {
        hp: hero.hp,
        maxHp: hero.maxHp,
        fuel: hero.fuel,
        maxFuel: hero.maxFuel,
        bleedAlert: hero.bleedAlert,
        mustSurface: hero.id === "mole" && hero.moleBurrowed && hero.undergroundTurns >= 3
      }, state.clock);
    }

    requestAnimationFrame(frame);
  }

  initControls();
  selectSpecies("lion");
  renderTurnQueue();

  loadAllAssets().then((assets) => {
    state.assets = assets;
    if (assets.animsJson) {
      if (assets.animsJson[hero.id]) hero.animProfile = assets.animsJson[hero.id];
      paradeActors.forEach((a) => {
        if (assets.animsJson[a.id]) a.animProfile = assets.animsJson[a.id];
      });
    }
    const badge = document.getElementById("asset-badge");
    badge.textContent = assets.loadedCount > 0
      ? `Real PNGs: ${assets.loadedCount}/13`
      : "Fallback silhouettes";
    if (assets.loadedCount === 0) {
      badge.style.color = "#ffd97d";
    }
  });

  requestAnimationFrame(frame);
})();
