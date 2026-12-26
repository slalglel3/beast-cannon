/* Beast Cannon — Biomechanical Motion, Roar & Sprite Articulation Engine
 * Pure vanilla JS (zero build). STRICTLY BLOODLESS (zero red blood particles/sprites).
 */
(function (global) {
  "use strict";

  const SPECIES_META = [
    { id: "lion", name: "Lion", icon: "🦁", habitat: "Land", color: "#e8a838", accent: "#f7d16f", hp: 1000, fuel: 120, slope: 45, maxAim: 72, roarText: "ROAR!", cycleHz: 2.1, breathHz: 0.42, roarSec: 1.25, gimmick: "20% crit chance (2.0× dmg). Predatory rolling stride & shockwave roar." },
    { id: "giraffe", name: "Giraffe", icon: "🦒", habitat: "Land", color: "#d9b44a", accent: "#8c6130", hp: 920, fuel: 130, slope: 70, maxAim: 88, roarText: "SNORT!", cycleHz: 1.35, breathHz: 0.34, roarSec: 0.95, gimmick: "Ultra-high 88° aim angle & 70° steep cliff climbing. Long-leg pacing amble." },
    { id: "elephant", name: "Elephant", icon: "🐘", habitat: "Land", color: "#6a8096", accent: "#b6c7d8", hp: 1200, fuel: 100, slope: 38, maxAim: 65, roarText: "TRUMPET!", cycleHz: 1.05, breathHz: 0.28, roarSec: 1.35, gimmick: "Heavy step emits GroundTremorEvent (-3..+3px) shaking nearby robots & boulders!" },
    { id: "turtle", name: "Turtle", icon: "🐢", habitat: "Amphibious", color: "#5c8c4a", accent: "#a8c67f", hp: 1180, fuel: 110, slope: 40, maxAim: 68, roarText: "HISS!", cycleHz: 1.15, breathHz: 0.28, roarSec: 0.95, gimmick: "Defense mode retracts head & legs inside shell (0.35× dmg taken, reduced speed/slope)." },
    { id: "chameleon", name: "Chameleon", icon: "🦎", habitat: "Land", color: "#45b87b", accent: "#3b9de0", hp: 850, fuel: 130, slope: 52, maxAim: 74, roarText: "FLICK!", cycleHz: 1.25, breathHz: 0.44, roarSec: 0.9, gimmick: "Stealth on turn start; moving reveals. Fired shot arc stays visible to enemies!" },
    { id: "leopard", name: "Leopard", icon: "🐆", habitat: "Land", color: "#e5b242", accent: "#362b22", hp: 880, fuel: 150, slope: 52, maxAim: 70, roarText: "GROWL!", cycleHz: 2.8, breathHz: 0.48, roarSec: 0.95, gimmick: "Parabolic ledge jump (25 fuel) with sleek prowling trot & squash/stretch leap." },
    { id: "eagle", name: "Eagle", icon: "🦅", habitat: "Aerial", color: "#9c6d41", accent: "#f2efe8", hp: 820, fuel: 160, slope: 60, maxAim: 75, roarText: "SCREECH!", cycleHz: 2.2, breathHz: 0.46, roarSec: 1.05, gimmick: "Airborne flight ignores water. Hit in mid-air triggers crash tumble + fall damage!" },
    { id: "rhinoceros", name: "Rhinoceros", icon: "🦏", habitat: "Land", color: "#7f878f", accent: "#bcc6d0", hp: 1150, fuel: 115, slope: 42, maxAim: 62, roarText: "SNORT!", cycleHz: 1.95, breathHz: 0.34, roarSec: 0.95, gimmick: "Ramming collision pushes target back & damages both rhino (40) and target (95)." },
    { id: "crocodile", name: "Crocodile", icon: "🐊", habitat: "Amphibious", color: "#587d43", accent: "#b6cf82", hp: 1080, fuel: 115, slope: 40, maxAim: 65, roarText: "SNAP!", cycleHz: 1.65, breathHz: 0.32, roarSec: 0.72, gimmick: "Adjacent Bite & Throw: grabs target, thrashes side-to-side, launches at RNG angle!" },
    { id: "wolf", name: "Wolf", icon: "🐺", habitat: "Land", color: "#93a3b5", accent: "#4ad3ff", hp: 940, fuel: 140, slope: 50, maxAim: 70, roarText: "HOWL!", cycleHz: 2.65, breathHz: 0.46, roarSec: 1.55, gimmick: "Summons WolfPup each turn (max 5). Pups trot away, bite & detonate craters!" },
    { id: "mole", name: "Mole", icon: "🐾", habitat: "Subterranean", color: "#9c6b47", accent: "#e8a29f", hp: 960, fuel: 125, slope: 48, maxAim: 66, roarText: "PANT!", cycleHz: 3.4, breathHz: 0.62, roarSec: 0.9, gimmick: "Burrows underground inside soil mound. After 3 turns underground must surface!" },
    { id: "shark", name: "Shark", icon: "🦈", habitat: "Aquatic", color: "#3b8cc4", accent: "#e8f3fa", hp: 1020, fuel: 150, slope: 35, maxAim: 68, roarText: "CHOMP!", cycleHz: 1.85, breathHz: 0.4, roarSec: 0.75, gimmick: "Applies BLOODLESS BleedAlert (3×35 dmg) + water swim & breaching leap!" },
    { id: "wolf_pup", name: "Wolf Pup", icon: "🐶", habitat: "Summon", color: "#a5b5c7", accent: "#50d8ff", hp: 120, fuel: 80, slope: 50, maxAim: 45, roarText: "YIP!", cycleHz: 3.8, breathHz: 0.7, roarSec: 0.65, gimmick: "Autonomous summon: hops away from Wolf each turn, detonates on contact or turn 5!" }
  ];

  const META_BY_ID = Object.fromEntries(SPECIES_META.map((m) => [m.id, m]));

  const DEFAULT_PIVOTS = {
    bodyCenter: { x: 0.5, y: 0.5 },
    feetGroundY: 0.94,
    turretPivot: { x: 0.48, y: 0.34 },
    muzzleTip: { x: 0.85, y: 0.28 },
    headPivot: { x: 0.70, y: 0.38 },
    jawPivot: { x: 0.80, y: 0.47 },
    tailPivot: { x: 0.16, y: 0.52 },
    eyePos: { x: 0.75, y: 0.34 }
  };

  function clamp(v, lo, hi) {
    return v < lo ? lo : v > hi ? hi : v;
  }

  function lerp(a, b, t) {
    return a + (b - a) * t;
  }

  function smoothstep(t) {
    const c = clamp(t, 0, 1);
    return c * c * (3 - 2 * c);
  }

  function loadImage(src) {
    return new Promise((resolve) => {
      const img = new Image();
      img.onload = () => resolve(img);
      img.onerror = () => resolve(null);
      img.src = src;
    });
  }

  async function loadJson(src) {
    try {
      const res = await fetch(src, { cache: "no-store" });
      if (!res.ok) return null;
      return await res.json();
    } catch {
      return null;
    }
  }

  /* Optional subtle Web Audio synthesizer so Roar!/Trumpet!/Howl!/Fire! have tactile life */
  class SynthSfx {
    constructor() {
      this.enabled = false;
      this.ctx = null;
    }
    ensure() {
      if (!this.enabled) return null;
      if (!this.ctx) {
        const AC = global.AudioContext || global.webkitAudioContext;
        if (!AC) return null;
        this.ctx = new AC();
      }
      if (this.ctx.state === "suspended") this.ctx.resume().catch(() => {});
      return this.ctx;
    }
    roar(speciesId) {
      const ctx = this.ensure();
      if (!ctx) return;
      const now = ctx.currentTime;
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      const cfg = {
        lion: ["sawtooth", 145, 78, 0.55],
        elephant: ["sawtooth", 240, 520, 0.6],
        wolf: ["triangle", 260, 480, 0.85],
        eagle: ["sawtooth", 1220, 680, 0.42],
        crocodile: ["square", 110, 55, 0.22],
        shark: ["square", 130, 62, 0.22],
        rhinoceros: ["sawtooth", 98, 66, 0.35],
        giraffe: ["triangle", 190, 145, 0.28],
        turtle: ["sawtooth", 310, 180, 0.28],
        chameleon: ["sine", 540, 820, 0.22],
        leopard: ["sawtooth", 170, 92, 0.38],
        mole: ["sine", 420, 320, 0.24],
        wolf_pup: ["triangle", 620, 890, 0.2]
      }[speciesId] || ["sawtooth", 160, 90, 0.4];

      osc.type = cfg[0];
      osc.frequency.setValueAtTime(cfg[1], now);
      osc.frequency.exponentialRampToValueAtTime(cfg[2], now + cfg[3]);
      gain.gain.setValueAtTime(0.001, now);
      gain.gain.linearRampToValueAtTime(0.08, now + 0.05);
      gain.gain.exponentialRampToValueAtTime(0.001, now + cfg[3]);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + cfg[3] + 0.03);
    }
    fire() {
      const ctx = this.ensure();
      if (!ctx) return;
      const now = ctx.currentTime;
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = "triangle";
      osc.frequency.setValueAtTime(220, now);
      osc.frequency.exponentialRampToValueAtTime(48, now + 0.2);
      gain.gain.setValueAtTime(0.14, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.22);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.23);
    }
  }

  /* Evaluates distinct biomechanical pose curves for each of the 12 species + wolf_pup */
  function evaluatePose(actor, dt, clock) {
    const m = META_BY_ID[actor.id] || META_BY_ID.lion;
    const anim = actor.animProfile || {};
    const baseHz = Number(anim.cycleHz) || m.cycleHz;
    const isSwimming = actor.id === "shark" || actor.inWater;
    const rate = actor.id === "eagle" && actor.airborne
      ? 1.0
      : isSwimming
        ? 0.65 + actor.speedNorm * 0.75
        : lerp(0.16, 1.0, actor.speedNorm);

    actor.phase += dt * baseHz * rate * Math.PI * 2;
    actor.shellRetract = lerp(actor.shellRetract, actor.turtleDefense ? 1 : 0, clamp(dt * 5.2, 0, 1));
    actor.burrowDepth = lerp(actor.burrowDepth, actor.moleBurrowed ? 1 : 0, clamp(dt * 4.5, 0, 1));
    actor.stealthAlpha = lerp(actor.stealthAlpha, actor.stealthed ? 0.34 : 1.0, clamp(dt * 6, 0, 1));
    actor.recoil = Math.max(0, actor.recoil - dt * 2.2);

    // Periodic blink
    actor.blinkCooldown -= dt;
    if (actor.blinkCooldown <= 0) {
      actor.blinkTimer = 0.14;
      actor.blinkCooldown = 2.6 + Math.random() * 3.4;
    }
    const blink01 = actor.blinkTimer > 0
      ? Math.sin(clamp(1 - actor.blinkTimer / 0.14, 0, 1) * Math.PI)
      : 0;
    actor.blinkTimer = Math.max(0, actor.blinkTimer - dt);

    // Step event detection (for Elephant tremor ripples & dust)
    const halfCycle = Math.floor(actor.phase / Math.PI);
    const stepEvent = (actor.speedNorm > 0.15 || actor.moleBurrowed) && halfCycle !== actor.lastHalfCycle;
    if (stepEvent) actor.lastHalfCycle = halfCycle;

    // Active roar / vocalization envelope
    let roarEnv = 0;
    let roarT = 0;
    if (actor.roarTimer > 0) {
      actor.roarTimer = Math.max(0, actor.roarTimer - dt);
      roarT = 1 - actor.roarTimer / Math.max(0.1, actor.roarDuration);
      roarEnv = roarT < 0.18
        ? smoothstep(roarT / 0.18)
        : roarT < 0.72
          ? 1
          : 1 - smoothstep((roarT - 0.72) / 0.28);
    }

    const s = Math.sin(actor.phase);
    const c = Math.cos(actor.phase);
    const s2 = Math.sin(actor.phase * 2);
    const c2 = Math.cos(actor.phase * 2);
    const mv = actor.speedNorm;
    const breath = Math.sin(clock * m.breathHz * Math.PI * 2);

    const pose = {
      bobX: 0,
      bobY: breath * 1.4,
      pitchDeg: 0,
      scaleX: 1,
      scaleY: 1 + breath * 0.015,
      spineShear: 0,
      legSwing: 0,
      legPhaseStyle: "diag", // diag | amble | stomp | waddle | crawl | swim | flap | dig
      headTiltDeg: 0,
      headOffX: 0,
      headOffY: 0,
      jawOpen: 0,
      neckSway: 0,
      tailWave: 0,
      trunkSwing: 0,
      earFlap: 0,
      wingFlap: 0,
      swimWaveAmp: 0,
      eyeScanX: 0,
      thrashDeg: 0,
      roarEnv,
      roarT,
      blink01,
      stepEvent,
      stompImpact: 0
    };

    switch (actor.id) {
      case "lion":
        pose.bobX = s * 1.6 * mv;
        pose.bobY -= Math.abs(s) * 5.2 * mv;
        pose.pitchDeg = c * 3.4 * mv;
        pose.spineShear = c * 0.048 * mv;
        pose.tailWave = Math.sin(actor.phase * 0.75 - 0.7) * (0.09 + 0.11 * mv);
        pose.legSwing = s * 0.16 * mv;
        pose.headTiltDeg = -c * 2.5 * mv - 15 * roarEnv;
        pose.jawOpen = roarEnv;
        pose.scaleX = 1 + c2 * 0.025 * mv + 0.06 * roarEnv;
        pose.scaleY = 1 - c2 * 0.02 * mv + 0.06 * roarEnv + breath * 0.015;
        break;
      case "giraffe":
        pose.legPhaseStyle = "amble";
        pose.bobY -= Math.abs(s) * 3.6 * mv;
        pose.pitchDeg = s * 2.2 * mv;
        pose.neckSway = -s * 0.11 * mv + Math.sin(clock * 1.15) * 0.03;
        pose.headOffX = s * 3.5 * mv;
        pose.headTiltDeg = s * 3.0 * mv - 12 * roarEnv;
        pose.tailWave = Math.sin(clock * 3.1) * 0.09;
        pose.legSwing = s * 0.2 * mv;
        pose.jawOpen = roarEnv * 0.5;
        break;
      case "elephant": {
        pose.legPhaseStyle = "stomp";
        const impact = clamp(1 - Math.abs(c) * 4.6, 0, 1) * mv;
        pose.stompImpact = impact;
        pose.bobY -= Math.pow(Math.abs(s), 0.75) * 4.2 * mv - impact * 2.6;
        pose.pitchDeg = c * 2.6 * mv;
        pose.scaleX = 1 + impact * 0.05 + 0.07 * roarEnv;
        pose.scaleY = 1 - impact * 0.06 + 0.06 * roarEnv;
        pose.trunkSwing = Math.sin(actor.phase - 0.6) * (0.08 + 0.14 * mv) - 0.45 * roarEnv;
        pose.earFlap = Math.sin(clock * 2.2) * 0.07 + c2 * 0.06 * mv;
        pose.headTiltDeg = c * 2 * mv - 16 * roarEnv;
        pose.legSwing = s * 0.11 * mv;
        pose.jawOpen = roarEnv * 0.65;
        break;
      }
      case "turtle": {
        pose.legPhaseStyle = "waddle";
        const open = 1 - actor.shellRetract;
        pose.bobX = s * 1.2 * mv * open;
        pose.bobY -= Math.abs(s2) * 1.8 * mv * open;
        pose.pitchDeg = s * 3.4 * mv * open;
        pose.headOffX = -actor.shellRetract * 18;
        pose.headOffY = actor.shellRetract * 4;
        pose.scaleX = 1 + actor.shellRetract * 0.05;
        pose.scaleY = 1 - actor.shellRetract * 0.07 + 0.04 * roarEnv;
        pose.legSwing = s * 0.09 * mv * open;
        pose.headTiltDeg = -6 * roarEnv;
        break;
      }
      case "chameleon": {
        pose.legPhaseStyle = "waddle";
        const jerk = Math.sin(actor.phase) + 0.45 * Math.sin(actor.phase * 3);
        pose.bobX = jerk * 2.8 * mv;
        pose.bobY -= Math.abs(s2) * 2.2 * mv;
        pose.pitchDeg = clamp(s * 2.5, -1, 1) * 2.8 * mv;
        pose.tailWave = Math.sin(clock * 2.0 + actor.phase * 0.3) * 0.14;
        pose.eyeScanX = Math.sin(clock * 1.8) + 0.4 * Math.cos(clock * 3.3);
        pose.legSwing = jerk * 0.09 * mv;
        pose.jawOpen = roarEnv * 0.8;
        break;
      }
      case "leopard":
        if (actor.jumping) {
          const vyN = clamp(actor.vy / 420, -1, 1);
          pose.pitchDeg = -vyN * 26;
          pose.scaleX = 1.16;
          pose.scaleY = 0.86;
          pose.tailWave = vyN * 0.25;
          pose.legSwing = 0.2;
        } else {
          pose.bobX = s * 2.2 * mv;
          pose.bobY -= Math.abs(s2) * 4.2 * mv - 1.5 * mv;
          pose.pitchDeg = c2 * 3.8 * mv;
          pose.spineShear = c * 0.075 * mv;
          pose.tailWave = Math.sin(actor.phase * 0.8 - 1.0) * (0.14 + 0.16 * mv);
          pose.legSwing = s * 0.21 * mv;
          pose.headTiltDeg = 7 * roarEnv;
          pose.jawOpen = roarEnv;
          pose.scaleX = 1 + s2 * 0.04 * mv + 0.04 * roarEnv;
          pose.scaleY = 1 - s2 * 0.03 * mv + 0.04 * roarEnv;
        }
        break;
      case "eagle":
        pose.legPhaseStyle = "flap";
        if (actor.crashing) {
          actor.crashAngle += dt * 430;
          pose.pitchDeg = actor.crashAngle;
          pose.wingFlap = Math.sin(clock * 28) * 0.32;
        } else {
          actor.crashAngle = 0;
          const glide = actor.airborne && Math.sin(clock * 0.72) > 0.48;
          pose.wingFlap = glide
            ? Math.sin(clock * 2.2) * 0.04
            : Math.sin(actor.phase * 1.35) * (actor.airborne ? 0.22 : 0.09);
          pose.bobY -= actor.airborne ? Math.cos(actor.phase * 1.35) * 9 : Math.abs(s) * 2.5 * mv;
          pose.pitchDeg = actor.airborne ? Math.sin(actor.phase * 1.35 - 0.5) * 6.5 : 0;
          pose.headTiltDeg = -20 * roarEnv;
          pose.jawOpen = roarEnv;
          pose.scaleX = 1 + 0.05 * roarEnv;
          pose.scaleY = 1 + 0.06 * roarEnv;
        }
        break;
      case "rhinoceros": {
        const gallop = clamp((mv - 0.45) * 1.7, 0, 1);
        pose.bobX = c * 1.6 * mv;
        pose.bobY -= Math.abs(s) * (3.8 + 3.0 * gallop) * mv;
        pose.pitchDeg = Math.sin(actor.phase - 0.3) * (3.5 + 4.8 * gallop) * mv;
        pose.headTiltDeg = -Math.abs(s) * 4.5 * gallop + 11 * roarEnv;
        pose.legSwing = s * (0.14 + 0.06 * gallop) * mv;
        pose.scaleX = 1 + c2 * 0.035 * mv + 0.065 * roarEnv;
        pose.scaleY = 1 - c2 * 0.03 * mv + 0.05 * roarEnv;
        break;
      }
      case "crocodile":
        pose.legPhaseStyle = "crawl";
        pose.thrashDeg = actor.thrashTimer > 0 ? Math.sin(clock * 36) * 20 : 0;
        pose.bobX = s * 1.5 * mv;
        pose.bobY -= Math.abs(s) * 1.5 * mv;
        pose.pitchDeg = pose.thrashDeg * 0.35;
        pose.spineShear = s * (0.045 + 0.06 * mv);
        pose.swimWaveAmp = 4 + 6 * mv;
        pose.tailWave = s * (0.14 + 0.18 * mv);
        pose.legSwing = s * 0.13 * mv;
        // Snappy jaw curve!
        pose.jawOpen = roarT < 0.4 ? roarT / 0.4 : Math.max(0, 1 - (roarT - 0.4) * 5.5);
        if (actor.roarTimer <= 0) pose.jawOpen = 0;
        pose.headTiltDeg = pose.thrashDeg * 0.5 - 10 * pose.jawOpen;
        break;
      case "wolf":
        pose.bobY -= Math.abs(s2) * 4.2 * mv;
        pose.pitchDeg = c * 3.2 * mv;
        pose.tailWave = Math.sin(actor.phase * 0.9 - 0.7) * (0.12 + 0.13 * mv);
        pose.legSwing = s * 0.18 * mv;
        // Dramatic skyward head-back HOWL!
        pose.headTiltDeg = -c * 1.8 * mv - 32 * roarEnv;
        pose.jawOpen = roarEnv * 0.95;
        pose.scaleX = 1 + 0.05 * roarEnv;
        pose.scaleY = 1 + 0.07 * roarEnv;
        break;
      case "wolf_pup":
        pose.bobY -= Math.abs(s) * (3.5 + 4.5 * mv);
        pose.pitchDeg = c * 6.5 * (0.4 + 0.6 * mv);
        pose.tailWave = Math.sin(actor.phase * 1.8) * 0.2;
        pose.legSwing = s * 0.22 * mv;
        pose.headTiltDeg = -14 * roarEnv;
        pose.jawOpen = roarEnv * 0.8;
        break;
      case "mole": {
        pose.legPhaseStyle = "dig";
        const scrabble = Math.sin(actor.phase * 1.9);
        pose.bobX = scrabble * 1.8 * (mv + actor.burrowDepth * 0.6);
        pose.bobY -= Math.abs(s2) * 2.4 * mv - actor.burrowDepth * 22;
        pose.pitchDeg = s * 3.5 * (mv + actor.burrowDepth * 0.4);
        pose.legSwing = scrabble * 0.22 * (0.25 + 0.75 * mv + actor.burrowDepth * 0.45);
        pose.headTiltDeg = -9 * Math.abs(Math.sin(roarT * 14)) * roarEnv;
        pose.jawOpen = Math.abs(Math.sin(roarT * 14)) * roarEnv * 0.6;
        break;
      }
      case "shark":
        pose.legPhaseStyle = "swim";
        if (actor.breaching) {
          const vyN = clamp(actor.vy / 380, -1, 1);
          pose.pitchDeg = -vyN * 42;
          pose.swimWaveAmp = 10;
          pose.scaleX = 1.12;
          pose.scaleY = 0.90;
        } else {
          pose.bobY += Math.sin(actor.phase * 0.8) * 4.5;
          pose.pitchDeg = Math.cos(actor.phase * 0.8) * 5.0;
          pose.swimWaveAmp = 6.5 + 4.5 * mv;
          pose.tailWave = Math.sin(actor.phase * 1.25) * 0.18;
          pose.jawOpen = roarT < 0.4 ? roarT / 0.4 : Math.max(0, 1 - (roarT - 0.4) * 5.5);
          if (actor.roarTimer <= 0) pose.jawOpen = 0;
        }
        break;
    }

    return pose;
  }

  /* Draws a high-res transparent sprite using organic multi-strip slicing for limbs/swim/spine/neck */
  function drawArticulatedSprite(ctx, img, drawW, drawH, actor, pose) {
    const id = actor.id;
    // Turtle shell retraction squeezes the silhouette neatly
    const w = drawW;
    const h = drawH;
    const ox = -w * 0.5;
    const oy = -h;

    if (id === "shark" || id === "crocodile") {
      // Horizontal/vertical slices creating unmistakable lateral S-wave propulsion!
      const slices = 18;
      const sw = img.width / slices;
      const dw = w / slices;
      for (let i = 0; i < slices; i++) {
        const u = i / (slices - 1); // 0=tail, 1=snout
        const tailBias = Math.pow(1 - u, 1.4);
        const waveY = Math.sin(actor.phase * 1.35 - u * 4.2) * pose.swimWaveAmp * (0.2 + 0.85 * tailBias);
        const snoutLift = id === "shark" && u > 0.72 && pose.jawOpen > 0 ? -pose.jawOpen * (u - 0.72) * 28 : 0;
        ctx.drawImage(
          img,
          i * sw, 0, sw, img.height,
          ox + i * dw, oy + waveY + snoutLift, dw + 0.6, h
        );
      }
      return;
    }

    if (id === "eagle") {
      // Central torso stays crisp while left/right wing margins smoothly flap vertically
      const slices = 15;
      const sw = img.width / slices;
      const dw = w / slices;
      for (let i = 0; i < slices; i++) {
        const u = i / (slices - 1);
        const dist = Math.abs(u - 0.5) * 2; // 0 center, 1 wingtip
        const flapY = Math.pow(dist, 1.35) * pose.wingFlap * h * 0.9;
        const flapScale = 1 - Math.abs(pose.wingFlap) * dist * 0.25;
        const dy = oy + h * 0.5 * (1 - flapScale) + flapY;
        ctx.drawImage(img, i * sw, 0, sw, img.height, ox + i * dw, dy, dw + 0.6, h * flapScale);
      }
      return;
    }

    if (id === "giraffe") {
      // Split into lower legs (amble swing), torso, and upper neck+head (counter-sway!)
      const legY = 0.62;
      const neckY = 0.38;
      // Legs slice
      ctx.save();
      ctx.transform(1, 0, pose.legSwing, 1, 0, 0);
      ctx.drawImage(img, 0, img.height * legY, img.width, img.height * (1 - legY), ox, oy + h * legY, w, h * (1 - legY));
      ctx.restore();
      // Mid torso
      ctx.drawImage(img, 0, img.height * neckY, img.width, img.height * (legY - neckY), ox, oy + h * neckY, w, h * (legY - neckY) + 1);
      // Tall neck & head counter-bob
      ctx.save();
      ctx.translate(ox + w * 0.62, oy + h * neckY);
      ctx.rotate(pose.neckSway + (pose.headTiltDeg * Math.PI) / 180 * 0.45);
      ctx.drawImage(img, 0, 0, img.width, img.height * neckY + 2, -w * 0.62, -h * neckY, w, h * neckY + 2);
      ctx.restore();
      return;
    }

    // Standard articulated quadruped / mecha split: upper torso + lower legs + front head tilt
    const legSplit = id === "elephant" ? 0.66 : id === "turtle" ? 0.72 : id === "mole" ? 0.68 : 0.64;
    const legs = 4;
    const lsw = img.width / legs;
    const ldw = w / legs;
    for (let i = 0; i < legs; i++) {
      const phaseSign = (i === 0 || i === 3) ? 1 : -1;
      const swing = pose.legSwing * (pose.legPhaseStyle === "stomp"
        ? Math.sin(actor.phase + i * Math.PI * 0.5) / (Math.sin(actor.phase) || 1) * 0.4
        : phaseSign);
      const lift = Math.max(0, Math.sin(actor.phase + (i % 2) * Math.PI)) * (actor.speedNorm * 4.5);
      ctx.save();
      const pivotX = ox + (i + 0.5) * ldw;
      const pivotY = oy + h * legSplit;
      ctx.translate(pivotX, pivotY - lift * 0.5);
      ctx.transform(1, 0, clamp(swing, -0.26, 0.26), 1, 0, 0);
      ctx.drawImage(
        img,
        i * lsw, img.height * legSplit, lsw, img.height * (1 - legSplit),
        -ldw * 0.5, 0, ldw + 0.7, h * (1 - legSplit)
      );
      ctx.restore();
    }

    // Rear tail / upper body flex
    const headCut = id === "wolf" ? 0.62 : id === "lion" ? 0.60 : id === "elephant" ? 0.56 : 0.68;
    // Rear + torso with subtle spine shear
    ctx.save();
    ctx.transform(1, 0, pose.spineShear, 1, 0, 0);
    ctx.drawImage(img, 0, 0, img.width * headCut, img.height * (legSplit + 0.03), ox, oy, w * headCut + 1, h * (legSplit + 0.03));
    ctx.restore();

    // Front head / jaw / trunk pivots cleanly for roars, howls, trumpets, snorts!
    ctx.save();
    const hpX = ox + w * headCut + pose.headOffX;
    const hpY = oy + h * (id === "wolf" ? 0.36 : id === "elephant" ? 0.44 : 0.38) + pose.headOffY;
    ctx.translate(hpX, hpY);
    const tiltRad = ((pose.headTiltDeg || 0) * Math.PI) / 180 + (id === "elephant" ? pose.trunkSwing * 0.28 : 0);
    ctx.rotate(tiltRad);
    const jawScaleY = 1 + pose.jawOpen * 0.14;
    ctx.scale(1 + pose.jawOpen * 0.05, jawScaleY);
    ctx.drawImage(
      img,
      img.width * headCut, 0, img.width * (1 - headCut), img.height * (legSplit + 0.04),
      -1, -(hpY - oy), w * (1 - headCut) + 1, h * (legSplit + 0.04)
    );
    ctx.restore();
  }

  /* Crisp eco-mecha fallback silhouette if PNG asset hasn't loaded yet */
  function drawFallbackSilhouette(ctx, actor, pose, w, h) {
    const m = META_BY_ID[actor.id] || META_BY_ID.lion;
    ctx.save();
    const r = Math.min(w, h) * 0.28;

    // Legs
    ctx.fillStyle = "#2b3846";
    const legH = actor.id === "giraffe" ? h * 0.42 : h * 0.26;
    const legOffsets = actor.id === "shark" ? [] : [-0.28, -0.1, 0.12, 0.28];
    for (let i = 0; i < legOffsets.length; i++) {
      const lx = w * legOffsets[i];
      const swing = (i % 2 === 0 ? 1 : -1) * pose.legSwing * legH * 1.4;
      ctx.beginPath();
      ctx.roundRect(lx - 7 + swing * 0.4, -legH, 14, legH, 6);
      ctx.fill();
      ctx.strokeStyle = "#111a24";
      ctx.lineWidth = 2;
      ctx.stroke();
    }

    // Body armor
    ctx.fillStyle = m.color;
    ctx.strokeStyle = "#141d26";
    ctx.lineWidth = 3;
    ctx.beginPath();
    if (actor.id === "shark") {
      ctx.ellipse(0, -h * 0.48, w * 0.42, h * 0.2, 0, 0, Math.PI * 2);
    } else if (actor.id === "turtle") {
      ctx.arc(0, -h * 0.34, w * 0.34, Math.PI, 0);
      ctx.closePath();
    } else {
      ctx.ellipse(0, -legH - h * 0.18, w * 0.34, h * 0.22, 0, 0, Math.PI * 2);
    }
    ctx.fill();
    ctx.stroke();

    // Accent dorsal plate
    ctx.fillStyle = m.accent;
    ctx.beginPath();
    ctx.ellipse(-w * 0.04, -legH - h * 0.23, w * 0.2, h * 0.09, 0, 0, Math.PI * 2);
    ctx.fill();

    // Head
    ctx.save();
    ctx.translate(w * 0.28 + pose.headOffX, -legH - h * (actor.id === "giraffe" ? 0.56 : 0.24) + pose.headOffY);
    ctx.rotate((pose.headTiltDeg * Math.PI) / 180);
    ctx.fillStyle = m.color;
    ctx.beginPath();
    ctx.ellipse(8, 0, r * 0.9, r * 0.72, 0, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    // Eye
    ctx.fillStyle = actor.id === "wolf" || actor.id === "wolf_pup" ? "#4ae2ff" : "#fff";
    ctx.beginPath();
    ctx.arc(14 + pose.eyeScanX * 2, -4, 4.5, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = "#111";
    ctx.beginPath();
    ctx.arc(15 + pose.eyeScanX * 2.5, -4, pose.blink01 > 0.5 ? 0.5 : 2.2, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    // Dorsal turret
    ctx.save();
    ctx.translate(0, -legH - h * 0.34);
    ctx.rotate((-actor.aimDeg * Math.PI) / 180);
    ctx.fillStyle = "#3e5163";
    ctx.strokeStyle = "#111a24";
    ctx.lineWidth = 2.5;
    ctx.beginPath();
    ctx.roundRect(-6 - actor.recoil * 16, -7, w * 0.32, 14, 5);
    ctx.fill();
    ctx.stroke();
    ctx.restore();

    ctx.restore();
  }

  function normPt(p, fallback) {
    if (Array.isArray(p) && p.length >= 2) return { x: Number(p[0]), y: Number(p[1]) };
    if (p && typeof p.x === "number" && typeof p.y === "number") return { x: p.x, y: p.y };
    return fallback || { x: 0.5, y: 0.5 };
  }

  /* Renders a single living actor (sprite or fallback) + overlays + BLOODLESS BleedAlert badge */
  function renderActor(ctx, actor, assets, pose, x, y, targetHeight, clock) {
    const imgSet = assets.robots[actor.id] || {};
    const spec = imgSet.spec || null;
    const useSplitTurret = !!(actor.id !== "wolf_pup" && imgSet.turret && imgSet.body && spec && spec.parts && spec.parts.body && spec.parts.body.turretCutApplied);
    const img = useSplitTurret ? imgSet.body : (imgSet.full || imgSet.body);

    ctx.save();
    ctx.translate(x, y);

    // Ground contact shadow
    if (actor.id !== "eagle" || !actor.airborne) {
      const shW = targetHeight * (actor.id === "elephant" ? 0.68 : actor.id === "shark" ? 0.62 : 0.48);
      ctx.fillStyle = "rgba(8, 16, 24, 0.32)";
      ctx.beginPath();
      ctx.ellipse(0, 4, shW, 8, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.globalAlpha = actor.stealthAlpha;
    ctx.translate(pose.bobX, pose.bobY);
    ctx.scale(actor.facing, 1);
    ctx.rotate((pose.pitchDeg * Math.PI) / 180);
    ctx.scale(pose.scaleX, pose.scaleY);

    let drawW = targetHeight * 1.25;
    let drawH = targetHeight;
    if (img) {
      const aspect = img.width / Math.max(1, img.height);
      drawW = targetHeight * aspect;
      drawH = targetHeight;
      drawArticulatedSprite(ctx, img, drawW, drawH, actor, pose);

      // Clean independent aiming rotation using exact pivotInFull + pivotLocal from rig spec!
      if (useSplitTurret) {
        const tpFull = normPt(spec.parts.turret.pivotInFull, normPt(spec.pivots && spec.pivots.turretPivot, DEFAULT_PIVOTS.turretPivot));
        const tpLocal = normPt(spec.parts.turret.pivotLocal, { x: 0.25, y: 0.6 });
        const fullW = (spec.fullSize && spec.fullSize.w) || img.width;
        const fullH = (spec.fullSize && spec.fullSize.h) || img.height;
        const scale = drawW / Math.max(1, fullW);
        const tw = imgSet.turret.width * scale;
        const th = imgSet.turret.height * scale;
        ctx.save();
        ctx.translate(-drawW * 0.5 + tpFull.x * fullW * scale, -drawH + tpFull.y * fullH * scale);
        // Aim relative to default barrel angle (~22 deg up-right in reference art)
        ctx.rotate((-(actor.aimDeg - 22) * Math.PI) / 180);
        ctx.translate(-actor.recoil * 12, 0);
        ctx.drawImage(imgSet.turret, -tpLocal.x * tw, -tpLocal.y * th, tw, th);
        ctx.restore();
      }
    } else {
      drawFallbackSilhouette(ctx, actor, pose, drawW, drawH);
    }

    // Turtle hexagonal energy shield in Defense mode
    if (actor.id === "turtle" && actor.shellRetract > 0.15) {
      ctx.save();
      ctx.globalAlpha = actor.shellRetract * 0.45;
      ctx.strokeStyle = "#f2c96b";
      ctx.fillStyle = "rgba(242, 201, 107, 0.14)";
      ctx.lineWidth = 3;
      ctx.beginPath();
      ctx.arc(0, -drawH * 0.42, drawH * 0.58, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();
      ctx.restore();
    }

    // Chameleon stealth shimmer ring
    if (actor.stealthed) {
      ctx.save();
      ctx.globalAlpha = 0.45 + 0.25 * Math.sin(clock * 8);
      ctx.strokeStyle = "#5fffe0";
      ctx.setLineDash([6, 6]);
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(0, -drawH * 0.5, drawW * 0.48, drawH * 0.52, 0, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }

    // Mole dirt mound overlay when burrowing!
    if (actor.id === "mole" && actor.burrowDepth > 0.05) {
      ctx.save();
      ctx.globalAlpha = 1;
      const moundImg = assets.dirtMound;
      const mw = drawW * 1.1;
      const mh = mw * 0.42;
      const bubble = Math.sin(clock * 14) * 2.5 * actor.speedNorm;
      if (moundImg) {
        ctx.drawImage(moundImg, -mw * 0.5, -mh * 0.65 - actor.burrowDepth * 8 + bubble, mw, mh);
      } else {
        ctx.fillStyle = "#6e492c";
        ctx.strokeStyle = "#2b1b10";
        ctx.lineWidth = 2.5;
        ctx.beginPath();
        ctx.ellipse(0, 2 - actor.burrowDepth * 10 + bubble, mw * 0.46, mh * 0.55, 0, Math.PI, 0);
        ctx.closePath();
        ctx.fill();
        ctx.stroke();
      }
      ctx.restore();
    }

    // Subtle vocalization glow ring around head during Roar/Howl/Trumpet
    if (pose.roarEnv > 0.05) {
      const m = META_BY_ID[actor.id] || META_BY_ID.lion;
      ctx.save();
      ctx.globalAlpha = pose.roarEnv * 0.85;
      ctx.strokeStyle = m.id === "wolf" ? "#66e8ff" : "#ffd66b";
      ctx.lineWidth = 3;
      const rx = drawW * 0.34;
      const ry = -drawH * (actor.id === "giraffe" ? 0.82 : 0.62);
      const wave = ((clock * 3.2) % 1);
      ctx.beginPath();
      ctx.arc(rx, ry, 14 + wave * 34, -0.8, 0.8);
      ctx.stroke();
      ctx.beginPath();
      ctx.arc(rx, ry, 6 + wave * 20, -0.7, 0.7);
      ctx.stroke();
      ctx.restore();
    }

    ctx.restore();

    // Overhead compact status bar + STRICTLY BLOODLESS BleedAlert badge
    const topY = y - targetHeight - 16;
    if (actor.showOverhead !== false) {
      const bw = 64;
      const hpRatio = clamp(actor.hp / Math.max(1, actor.maxHp), 0, 1);
      ctx.fillStyle = "rgba(10, 18, 28, 0.78)";
      ctx.beginPath();
      ctx.roundRect(x - bw * 0.5, topY, bw, 8, 4);
      ctx.fill();
      ctx.fillStyle = actor.bleedAlert ? "#f5a623" : "#4cd964";
      ctx.beginPath();
      ctx.roundRect(x - bw * 0.5 + 1, topY + 1, (bw - 2) * hpRatio, 6, 3);
      ctx.fill();

      // BLOODLESS BleedAlert: amber/brass rotating gear & pulsing ring — ZERO red blood!
      if (actor.bleedAlert) {
        const pulse = 0.5 + 0.5 * Math.sin(clock * 9);
        const bx = x + bw * 0.5 + 14;
        const by = topY + 4;
        ctx.save();
        ctx.strokeStyle = `rgba(255, 206, 75, ${0.45 + 0.5 * pulse})`;
        ctx.lineWidth = 2;
        ctx.beginPath();
        ctx.arc(bx, by, 8 + pulse * 4, 0, Math.PI * 2);
        ctx.stroke();
        ctx.fillStyle = "#ffbe3b";
        ctx.beginPath();
        ctx.arc(bx, by, 6.5, 0, Math.PI * 2);
        ctx.fill();
        ctx.fillStyle = "#2b1903";
        ctx.font = "bold 9px sans-serif";
        ctx.textAlign = "center";
        ctx.textBaseline = "middle";
        ctx.fillText("!", bx, by + 0.5);
        ctx.restore();
      }

      if (actor.id === "mole" && actor.undergroundTurns >= 3 && actor.moleBurrowed) {
        ctx.save();
        ctx.fillStyle = "#ff9933";
        ctx.font = "bold 11px sans-serif";
        ctx.textAlign = "center";
        ctx.fillText("▲ SURFACE!", x, topY - 10);
        ctx.restore();
      }
    }

    // Roar callout text pop
    if (pose.roarEnv > 0.15) {
      const m = META_BY_ID[actor.id] || META_BY_ID.lion;
      ctx.save();
      ctx.globalAlpha = pose.roarEnv;
      ctx.font = "900 16px 'Segoe UI', system-ui, sans-serif";
      ctx.textAlign = "center";
      ctx.lineWidth = 4;
      ctx.strokeStyle = "#1a1204";
      const tx = x + actor.facing * 26;
      const ty = topY - 16 - (1 - pose.roarEnv) * 8;
      ctx.strokeText(m.roarText, tx, ty);
      ctx.fillStyle = actor.id === "wolf" ? "#7aeaff" : "#ffe07d";
      ctx.fillText(m.roarText, tx, ty);
      ctx.restore();
    }
  }

  async function loadAllAssets() {
    const robotsJson = await loadJson("../SharedData/robots.json");
    const animsJson = await loadJson("../SharedData/animations.json");
    const assets = {
      robots: {},
      robotsJson,
      animsJson,
      dirtMound: await loadImage("../AssetPipeline/output/robots/dirt_mound/full.png"),
      boulder: await loadImage("../AssetPipeline/output/props/boulder.png"),
      tree: await loadImage("../AssetPipeline/output/props/tree.png"),
      bush: await loadImage("../AssetPipeline/output/props/bush.png"),
      loadedCount: 0
    };

    const promises = SPECIES_META.map(async (m) => {
      const base = `../AssetPipeline/output/robots/${m.id}`;
      const [full, body, turret, head, spec] = await Promise.all([
        loadImage(`${base}/full.png`),
        loadImage(`${base}/body.png`),
        loadImage(`${base}/turret.png`),
        loadImage(`${base}/head_part.png`),
        loadJson(`../AssetPipeline/specs/robots/${m.id}.json`)
      ]);
      if (full || body) assets.loadedCount++;
      assets.robots[m.id] = { full, body, turret, head, spec };
    });

    await Promise.all(promises);
    return assets;
  }

  global.BeastMotion = {
    SPECIES_META,
    META_BY_ID,
    SynthSfx,
    evaluatePose,
    renderActor,
    loadAllAssets,
    clamp,
    lerp
  };
})(window);
