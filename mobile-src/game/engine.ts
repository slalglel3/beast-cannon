/* Beast Cannon — Full 60FPS Offline Game Simulation & Canvas 2D Renderer
 * Supports:
 * - All 12 playable animal mecha robots + autonomous WolfPup summons
 * - Modes: 1v1, 2v2, 3팀(1v1v1), 4인 FFA (round-robin team interleaving)
 * - 15s fixed turn timer, wind (-10..+10), 5-weather forecast cycle
 * - Destructible terrain, rolling boulders, burning/toppling trees, stealth bushes, water electrocution
 * - STRICTLY BLOODLESS (zero red blood anywhere; amber/brass BleedAlert ONLY!)
 */

import type { SoundSynth } from '../audio/soundSynth';
import { computeAiPlan, GRAVITY, WIND_ACCEL_PER_UNIT } from './ai';
import { PLAYABLE_SPECIES, SPECIES_META, TEAM_COLORS, WEATHER_META } from './data';
import { createActorMotion, evaluatePose, getMuzzleWorldPos, renderActor, triggerRoar } from './motion';
import { DestructibleTerrain } from './terrain';
import type {
  BushProp,
  CombatRobot,
  ControlInputState,
  FloatingText,
  GameAssets,
  HudSnapshot,
  ItemId,
  LobbyConfig,
  MapDef,
  Particle,
  ProjectileEntity,
  RollingBoulder,
  SpeciesId,
  TreeProp,
  WeatherType,
  WolfPupEntity,
} from './types';

const WEATHER_ORDER: WeatherType[] = ['Clear', 'RainShower', 'Gust', 'HighTide', 'LowTide'];
const TURN_SECONDS = 15;
const ROBOT_DRAW_H = 74;

function clamp(v: number, lo: number, hi: number): number {
  return v < lo ? lo : v > hi ? hi : v;
}

function randRange(lo: number, hi: number): number {
  return lo + Math.random() * (hi - lo);
}

export class BeastCannonEngine {
  private canvas: HTMLCanvasElement;
  private ctx: CanvasRenderingContext2D;
  private assets: GameAssets;
  private sound: SoundSynth;
  private onHudUpdate: (snap: HudSnapshot) => void;

  private rafId: number | null = null;
  private lastTs = 0;
  private clock = 0;
  private hudEmitAccum = 0;
  private uidCounter = 1;

  private phase: HudSnapshot['phase'] = 'lobby';
  private config: LobbyConfig;
  private terrain: DestructibleTerrain;
  private robots: CombatRobot[] = [];
  private pups: WolfPupEntity[] = [];
  private boulders: RollingBoulder[] = [];
  private trees: TreeProp[] = [];
  private bushes: BushProp[] = [];
  private projectiles: ProjectileEntity[] = [];
  private particles: Particle[] = [];
  private floatTexts: FloatingText[] = [];

  // Lobby animated heroes
  private lobbyActors: Array<{ motion: ReturnType<typeof createActorMotion>; baseX: number; x: number; dir: 1 | -1; speed: number }> = [];

  // Match flow
  private turnOrderUids: string[] = [];
  private turnIndex = 0;
  private turnNumber = 1;
  private turnTimer = TURN_SECONDS;
  private turnState: HudSnapshot['turnState'] = 'player_input';
  private resolveTimer = 0;
  private transitionTimer = 0;
  private matchElapsedSec = 0;
  private wind = 1;
  private weather: WeatherType = 'Clear';
  private nextWeather: WeatherType = 'RainShower';
  private weatherIdx = 0;
  private bannerText: string | null = null;
  private bannerColor = '#ffd966';
  private bannerTimer = 0;
  private resultSummary: HudSnapshot['resultSummary'] = null;

  // Input & charging
  private input: ControlInputState = { left: false, right: false, aimUp: false, aimDown: false, charging: false };
  private powerPct = 0;
  private chargeDir = 1;
  private chargeTickAccum = 0;
  private fireQueued = false;
  private lastStepSound = 0;

  // AI execution state
  private aiDelayTimer = 0;
  private aiPlan: ReturnType<typeof computeAiPlan> | null = null;
  private aiMoveRemaining = 0;

  // Camera
  private viewW = 1280;
  private viewH = 720;
  private camX = 768;
  private camY = 384;
  private camZoom = 1;
  private targetCamX = 768;
  private targetCamY = 384;
  private targetCamZoom = 1;
  private overviewMode = false;
  private shakeMag = 0;
  private panOffsetX = 0;
  private panOffsetY = 0;
  private manualPanActive = false;

  // Pointer pan & pinch-zoom
  private activePointers = new Map<number, { x: number; y: number }>();
  private lastPinchDist = 0;
  private lastPanPos: { x: number; y: number } | null = null;
  private rainDrops: Array<{ x: number; y: number; len: number; spd: number }> = [];

  private nextUid(prefix: string): string {
    this.uidCounter++;
    return `${prefix}_${this.uidCounter}`;
  }

  constructor(
    canvas: HTMLCanvasElement,
    assets: GameAssets,
    sound: SoundSynth,
    initialConfig: LobbyConfig,
    onHudUpdate: (snap: HudSnapshot) => void
  ) {
    this.canvas = canvas;
    const ctx = canvas.getContext('2d');
    if (!ctx) throw new Error('Canvas 2D unavailable');
    this.ctx = ctx;
    this.assets = assets;
    this.sound = sound;
    this.config = initialConfig;
    this.onHudUpdate = onHudUpdate;

    const mapDef = this.getMapDef(initialConfig.mapId);
    this.terrain = new DestructibleTerrain(mapDef);
    this.initRain();
    this.setupLobbyStage();
    this.attachPointerListeners();
    this.resize();
  }

  private getMapDef(mapId: LobbyConfig['mapId']): MapDef {
    return this.assets.maps[mapId] ?? Object.values(this.assets.maps)[0]!;
  }

  private initRain(): void {
    this.rainDrops = Array.from({ length: 80 }, () => ({
      x: Math.random() * 1600,
      y: Math.random() * 800,
      len: 10 + Math.random() * 10,
      spd: 460 + Math.random() * 180,
    }));
  }

  public setAssets(assets: GameAssets): void {
    this.assets = assets;
  }

  public updateConfig(cfg: LobbyConfig): void {
    const mapChanged = cfg.mapId !== this.config.mapId;
    this.config = cfg;
    if (this.phase === 'lobby' && mapChanged) {
      this.terrain = new DestructibleTerrain(this.getMapDef(cfg.mapId));
    }
  }

  public resize(): void {
    const rect = this.canvas.getBoundingClientRect();
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.viewW = Math.max(320, rect.width || window.innerWidth);
    this.viewH = Math.max(240, rect.height || window.innerHeight);
    this.canvas.width = Math.round(this.viewW * dpr);
    this.canvas.height = Math.round(this.viewH * dpr);
    this.ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  private setupLobbyStage(): void {
    const heroIds: SpeciesId[] = ['lion', 'eagle', 'wolf', 'elephant', 'shark'];
    this.lobbyActors = heroIds.map((id, i) => {
      const m = createActorMotion(id, 1000);
      m.showOverhead = false;
      m.speedNorm = id === 'eagle' ? 0.9 : 0.45;
      m.airborne = id === 'eagle';
      m.facing = i % 2 === 0 ? 1 : -1;
      const baseX = 240 + i * 260;
      return { motion: m, baseX, x: baseX, dir: m.facing, speed: 32 + (i % 3) * 14 };
    });
  }

  public start(): void {
    if (this.rafId !== null) return;
    this.lastTs = performance.now();
    const loop = (ts: number) => {
      const rawDt = (ts - this.lastTs) / 1000;
      this.lastTs = ts;
      const dt = Math.min(0.05, Math.max(0.001, rawDt));
      this.tick(dt);
      this.render();
      this.rafId = requestAnimationFrame(loop);
    };
    this.rafId = requestAnimationFrame(loop);
  }

  public dispose(): void {
    if (this.rafId !== null) {
      cancelAnimationFrame(this.rafId);
      this.rafId = null;
    }
    this.detachPointerListeners();
  }

  private onPointerDown = (e: PointerEvent) => {
    this.sound.unlock();
    this.activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });
    if (this.activePointers.size === 1) {
      this.lastPanPos = { x: e.clientX, y: e.clientY };
    } else if (this.activePointers.size === 2) {
      const pts = Array.from(this.activePointers.values());
      this.lastPinchDist = Math.hypot(pts[1].x - pts[0].x, pts[1].y - pts[0].y);
    }
  };

  private onPointerMove = (e: PointerEvent) => {
    if (!this.activePointers.has(e.pointerId) || this.phase !== 'playing') return;
    this.activePointers.set(e.pointerId, { x: e.clientX, y: e.clientY });

    if (this.activePointers.size === 2) {
      const pts = Array.from(this.activePointers.values());
      const dist = Math.hypot(pts[1].x - pts[0].x, pts[1].y - pts[0].y);
      if (this.lastPinchDist > 10) {
        const ratio = dist / this.lastPinchDist;
        this.targetCamZoom = clamp(this.targetCamZoom * ratio, 0.45, 1.85);
        this.overviewMode = this.targetCamZoom < 0.72;
      }
      this.lastPinchDist = dist;
    } else if (this.activePointers.size === 1 && this.lastPanPos) {
      const dx = e.clientX - this.lastPanPos.x;
      const dy = e.clientY - this.lastPanPos.y;
      if (Math.hypot(dx, dy) > 2) {
        this.manualPanActive = true;
        this.panOffsetX = clamp(this.panOffsetX - dx / this.camZoom, -620, 620);
        this.panOffsetY = clamp(this.panOffsetY - dy / this.camZoom, -260, 260);
      }
      this.lastPanPos = { x: e.clientX, y: e.clientY };
    }
  };

  private onPointerUp = (e: PointerEvent) => {
    this.activePointers.delete(e.pointerId);
    if (this.activePointers.size < 2) this.lastPinchDist = 0;
    if (this.activePointers.size === 0) this.lastPanPos = null;
  };

  private attachPointerListeners(): void {
    this.canvas.addEventListener('pointerdown', this.onPointerDown);
    window.addEventListener('pointermove', this.onPointerMove);
    window.addEventListener('pointerup', this.onPointerUp);
    window.addEventListener('pointercancel', this.onPointerUp);
  }

  private detachPointerListeners(): void {
    this.canvas.removeEventListener('pointerdown', this.onPointerDown);
    window.removeEventListener('pointermove', this.onPointerMove);
    window.removeEventListener('pointerup', this.onPointerUp);
    window.removeEventListener('pointercancel', this.onPointerUp);
  }

  // --- Public UI Controls ---

  public startMatch(config?: LobbyConfig): void {
    if (config) this.config = config;
    this.sound.unlock();
    this.sound.buttonClick();

    const mapDef = this.getMapDef(this.config.mapId);
    this.terrain = new DestructibleTerrain(mapDef);
    this.robots = [];
    this.pups = [];
    this.projectiles = [];
    this.particles = [];
    this.floatTexts = [];
    this.resultSummary = null;
    this.turnNumber = 1;
    this.turnIndex = 0;
    this.matchElapsedSec = 0;
    this.powerPct = 0;
    this.input = { left: false, right: false, aimUp: false, aimDown: false, charging: false };
    this.fireQueued = false;
    this.overviewMode = false;
    this.manualPanActive = false;
    this.panOffsetX = 0;
    this.panOffsetY = 0;

    // Weather setup
    this.weatherIdx = 0;
    this.weather = 'Clear';
    this.nextWeather = WEATHER_ORDER[1];
    this.terrain.applyWeatherTide(this.weather);
    this.wind = Math.round(randRange(-4, 4));

    // Props from map definition
    this.boulders = mapDef.boulders.map((b) => ({
      uid: b.id,
      x: b.x,
      y: Math.min(b.y, this.terrain.getSurfaceY(b.x, 0) - b.radius + 2),
      vx: 0,
      vy: 0,
      radius: b.radius,
      angle: 0,
      active: true,
      inWater: false,
      lastHitTime: -1,
    }));

    this.trees = mapDef.trees.map((t) => ({
      uid: t.id,
      x: t.x,
      y: this.terrain.getSurfaceY(t.x, 0),
      trunkHeight: t.trunkHeight,
      hp: 110,
      maxHp: 110,
      burning: false,
      fallen: false,
      fallAngle: 0,
      fallDir: Math.random() < 0.5 ? -1 : 1,
    }));

    this.bushes = mapDef.bushes.map((b) => ({
      uid: b.id,
      x: b.x,
      y: this.terrain.getSurfaceY(b.x, 0),
      radius: b.radius,
      hp: 60,
      burning: false,
      destroyed: false,
    }));

    // Build roster according to mode
    const roster = this.buildRoster(this.config);
    const spawns = mapDef.spawnPoints;
    const teamSpawns = [
      spawns.filter((s) => s.teamHint === 0),
      spawns.filter((s) => s.teamHint === 1),
    ];

    roster.forEach((slot, idx) => {
      const def = this.assets.robotDefs[slot.speciesId];
      const sp = this.pickSpawnForSlot(slot.team, idx, roster.length, teamSpawns, spawns);
      const groundY = this.terrain.getSurfaceY(sp.x, Math.max(0, sp.y - 120));
      const waterY = this.terrain.getWaterSurfaceAt(sp.x);
      let y = Math.min(groundY, waterY !== null && slot.speciesId === 'shark' ? waterY + 12 : groundY);
      if (slot.speciesId === 'eagle') y = Math.max(120, y - 95);

      const motion = createActorMotion(slot.speciesId, def.maxHp);
      motion.facing = sp.x < mapDef.width * 0.5 ? 1 : -1;
      motion.aimDeg = slot.speciesId === 'giraffe' ? 42 : 28;
      motion.teamColor = TEAM_COLORS[slot.team % TEAM_COLORS.length];
      motion.isPlayer = slot.isPlayer;
      motion.label = slot.isPlayer ? `나 (${SPECIES_META[slot.speciesId].koName})` : SPECIES_META[slot.speciesId].koName;

      const robot: CombatRobot = {
        ...motion,
        uid: this.nextUid('r'),
        speciesId: slot.speciesId,
        name: def.displayName,
        koName: SPECIES_META[slot.speciesId].koName,
        team: slot.team,
        isAi: !slot.isPlayer,
        aiTier: this.config.difficulty,
        x: sp.x,
        y,
        vx: 0,
        vy: 0,
        radius: def.radius,
        alive: true,
        grounded: slot.speciesId !== 'eagle',
        fuel: def.maxFuel,
        maxFuel: def.maxFuel,
        prevPowerPct: -1,
        specialCooldown: 0,
        ultimateGauge: 0,
        selectedSlot: 'basic',
        itemCharges: {
          double_shot: 1,
          repair_kit: 1,
          power_up: 1,
          water_bomb: 1,
          wind_shift: 1,
          teleport: 1,
        },
        status: {
          bleedTicks: 0,
          bleedDamage: 35,
          burnTicks: 0,
          powerUpTurns: 0,
          doubleShotActive: false,
          stealthed: false,
        },
        mustSurfaceThisTurn: false,
        ramCooldown: 0,
        stepDistAccum: 0,
        fallStartY: null,
        lastSafeX: sp.x,
        lastSafeY: y,
        def,
        inBush: false,
        dryLandTurns: 0,
        totalDamageDealt: 0,
        kills: 0,
        hiddenFromPlayer: false,
      };
      this.robots.push(robot);
    });

    // Round-robin team interleaving order
    this.turnOrderUids = this.buildInterleavedTurnOrder();
    this.phase = 'playing';
    this.beginCurrentTurn();
    this.emitHud();
  }

  private pickSpawnForSlot(
    team: number,
    idx: number,
    total: number,
    teamSpawns: Array<Array<{ x: number; y: number }>>,
    allSpawns: Array<{ x: number; y: number }>
  ): { x: number; y: number } {
    if (this.config.mode === '3team' || this.config.mode === 'ffa4') {
      const spreadIdx = Math.floor((idx / Math.max(1, total)) * allSpawns.length) % allSpawns.length;
      return allSpawns[spreadIdx];
    }
    const bucket = teamSpawns[team % 2];
    if (bucket.length > 0) {
      return bucket[idx % bucket.length];
    }
    return allSpawns[idx % allSpawns.length];
  }

  private buildRoster(cfg: LobbyConfig): Array<{ speciesId: SpeciesId; team: number; isPlayer: boolean }> {
    const others = PLAYABLE_SPECIES.filter((id) => id !== cfg.playerSpecies);
    const pick = () => {
      const i = Math.floor(Math.random() * others.length);
      return others.splice(i, 1)[0] ?? 'lion';
    };

    switch (cfg.mode) {
      case '1v1':
        return [
          { speciesId: cfg.playerSpecies, team: 0, isPlayer: true },
          { speciesId: pick(), team: 1, isPlayer: false },
        ];
      case '2v2':
        return [
          { speciesId: cfg.playerSpecies, team: 0, isPlayer: true },
          { speciesId: pick(), team: 1, isPlayer: false },
          { speciesId: pick(), team: 0, isPlayer: false },
          { speciesId: pick(), team: 1, isPlayer: false },
        ];
      case '3team':
        return [
          { speciesId: cfg.playerSpecies, team: 0, isPlayer: true },
          { speciesId: pick(), team: 1, isPlayer: false },
          { speciesId: pick(), team: 2, isPlayer: false },
        ];
      case 'ffa4':
        return [
          { speciesId: cfg.playerSpecies, team: 0, isPlayer: true },
          { speciesId: pick(), team: 1, isPlayer: false },
          { speciesId: pick(), team: 2, isPlayer: false },
          { speciesId: pick(), team: 3, isPlayer: false },
        ];
    }
  }

  private buildInterleavedTurnOrder(): string[] {
    const teams = new Map<number, CombatRobot[]>();
    for (const r of this.robots) {
      if (!teams.has(r.team)) teams.set(r.team, []);
      teams.get(r.team)!.push(r);
    }
    const ordered: string[] = [];
    let added = true;
    while (added) {
      added = false;
      for (const [, list] of teams) {
        if (list.length > 0) {
          ordered.push(list.shift()!.uid);
          added = true;
        }
      }
    }
    return ordered;
  }

  public setPaused(paused: boolean): void {
    if (this.phase === 'playing' && paused) {
      this.phase = 'paused';
      this.input = { left: false, right: false, aimUp: false, aimDown: false, charging: false };
      this.emitHud();
    } else if (this.phase === 'paused' && !paused) {
      this.phase = 'playing';
      this.emitHud();
    }
  }

  public returnToLobby(): void {
    this.phase = 'lobby';
    this.input = { left: false, right: false, aimUp: false, aimDown: false, charging: false };
    this.setupLobbyStage();
    this.emitHud();
  }

  public toggleOverview(): void {
    this.overviewMode = !this.overviewMode;
    this.manualPanActive = false;
    this.panOffsetX = 0;
    this.panOffsetY = 0;
    this.sound.buttonClick();
    this.emitHud();
  }

  public setControlInput(partial: Partial<ControlInputState>): void {
    const actor = this.getActiveRobot();
    const canAct = this.phase === 'playing' && this.turnState === 'player_input' && actor && !actor.isAi;

    if (partial.charging === false && this.input.charging && canAct && this.powerPct >= 8) {
      this.fireQueued = true;
    }

    Object.assign(this.input, partial);
    if (partial.left || partial.right || partial.aimUp || partial.aimDown) {
      this.manualPanActive = false;
      this.panOffsetX = 0;
      this.panOffsetY = 0;
    }
  }

  public selectWeaponSlot(slot: 'basic' | 'special' | 'ultimate'): void {
    const actor = this.getActiveRobot();
    if (!actor || actor.isAi || this.turnState !== 'player_input') return;
    if (slot === 'special' && actor.specialCooldown > 0) return;
    if (slot === 'ultimate' && actor.ultimateGauge < 100) return;
    actor.selectedSlot = slot;
    this.sound.gearClick();
    this.emitHud();
  }

  public useItem(itemId: ItemId): void {
    const actor = this.getActiveRobot();
    if (!actor || actor.isAi || this.turnState !== 'player_input') return;
    this.applyItemToActor(actor, itemId);
    this.emitHud();
  }

  public triggerContextAction(): void {
    const actor = this.getActiveRobot();
    if (!actor || actor.isAi || this.turnState !== 'player_input') return;
    this.executeContextAction(actor);
    this.emitHud();
  }

  private getActiveRobot(): CombatRobot | null {
    const uid = this.turnOrderUids[this.turnIndex];
    return this.robots.find((r) => r.uid === uid && r.alive) ?? null;
  }

  private showBanner(text: string, color = '#ffd966', sec = 1.7): void {
    this.bannerText = text;
    this.bannerColor = color;
    this.bannerTimer = sec;
  }

  private addFloatText(x: number, y: number, text: string, color: string, size = 15): void {
    this.floatTexts.push({ x, y, vy: -46, text, color, size, life: 1.35, maxLife: 1.35 });
  }

  // --- Turn Lifecycle ---

  private beginCurrentTurn(): void {
    // Skip dead robots
    for (let i = 0; i < this.turnOrderUids.length; i++) {
      const candidate = this.robots.find((r) => r.uid === this.turnOrderUids[this.turnIndex]);
      if (candidate && candidate.alive) break;
      this.turnIndex = (this.turnIndex + 1) % this.turnOrderUids.length;
    }

    const actor = this.getActiveRobot();
    if (!actor) {
      this.checkMatchEnd();
      return;
    }

    this.robots.forEach((r) => (r.isActive = r.uid === actor.uid));
    this.turnTimer = TURN_SECONDS;
    this.powerPct = 0;
    this.chargeDir = 1;
    this.fireQueued = false;
    this.input = { left: false, right: false, aimUp: false, aimDown: false, charging: false };
    this.manualPanActive = false;
    this.panOffsetX = 0;
    this.panOffsetY = 0;

    // Weather rotation every 3 turns
    if (this.turnNumber > 1 && this.turnNumber % 3 === 1) {
      this.weatherIdx = (this.weatherIdx + 1) % WEATHER_ORDER.length;
      this.weather = WEATHER_ORDER[this.weatherIdx];
      this.nextWeather = WEATHER_ORDER[(this.weatherIdx + 1) % WEATHER_ORDER.length];
      this.terrain.applyWeatherTide(this.weather);
      if (this.weather === 'RainShower') {
        this.extinguishAllFires();
        this.showBanner('🌧️ 소나기! 화재 진화 · 수위 상승', '#6fd4ff', 2.0);
      } else {
        this.showBanner(`${WEATHER_META[this.weather].icon} ${WEATHER_META[this.weather].ko}!`, '#b7e6ff', 1.8);
      }
    }

    const wr = WEATHER_META[this.weather].windRange;
    this.wind = Math.round(randRange(wr[0], wr[1]));

    // Refresh cooldowns & fuel
    if (actor.specialCooldown > 0) actor.specialCooldown--;
    if (actor.ramCooldown > 0) actor.ramCooldown--;
    actor.status.powerUpTurns = Math.max(0, actor.status.powerUpTurns - 1);
    actor.fuel = actor.turtleDefense
      ? Math.round(actor.def.maxFuel * 0.5)
      : actor.speciesId === 'eagle' && actor.airborne
        ? actor.def.maxFuel + 20
        : actor.def.maxFuel;
    actor.maxFuel = actor.turtleDefense ? Math.round(actor.def.maxFuel * 0.5) : actor.def.maxFuel;

    // Status DoT ticks (STRICTLY BLOODLESS BleedAlert!)
    if (actor.status.bleedTicks > 0) {
      actor.status.bleedTicks--;
      actor.bleedTicks = actor.status.bleedTicks;
      actor.bleedAlert = actor.status.bleedTicks > 0;
      this.applyDamage(actor, actor.status.bleedDamage, null, 'BLEED!', '#ffbe3b');
      this.sound.bleedAlert();
      this.spawnAmberLeakBurst(actor.x, actor.y - 32, 10);
      if (!actor.alive) {
        this.advanceTurnSoon();
        return;
      }
    }

    if (actor.status.burnTicks > 0) {
      actor.status.burnTicks--;
      this.applyDamage(actor, 28, null, '화상!', '#ff9440');
      if (!actor.alive) {
        this.advanceTurnSoon();
        return;
      }
    }

    // Species turn-start hooks
    if (actor.speciesId === 'chameleon') {
      actor.status.stealthed = true;
      actor.stealthed = true;
      this.addFloatText(actor.x, actor.y - 78, '은신 활성', '#5fffe0', 13);
    }

    if (actor.speciesId === 'wolf') {
      this.trySpawnWolfPup(actor);
    }

    if (actor.speciesId === 'mole') {
      if (actor.moleBurrowed) {
        actor.undergroundTurns++;
        if (actor.undergroundTurns >= 3) {
          actor.mustSurfaceThisTurn = true;
          this.showBanner('⚠️ 두더지: SURFACE! 이번 턴에 지상으로!', '#ffae42', 2.2);
          this.addFloatText(actor.x, actor.y - 84, '▲ SURFACE!', '#ffae42', 14);
        }
      } else {
        actor.undergroundTurns = 0;
        actor.mustSurfaceThisTurn = false;
      }
    }

    if (actor.speciesId === 'shark') {
      if (!actor.inWater) {
        actor.dryLandTurns++;
        this.applyDamage(actor, 35, null, '건조 피해!', '#f4b06a');
        if (!actor.alive) {
          this.advanceTurnSoon();
          return;
        }
      } else {
        actor.dryLandTurns = 0;
      }
    }

    // Advance autonomous WolfPups belonging to active wolf (or any team!)
    this.tickWolfPupsForOwner(actor);

    // Trigger occasional species vocalization on turn start
    if (Math.random() < 0.65) {
      triggerRoar(actor);
      this.sound.roar(actor.speciesId);
    }

    if (actor.isAi) {
      this.turnState = 'ai_thinking';
      this.aiDelayTimer = 0.75;
      this.aiPlan = computeAiPlan(actor, this.robots, this.wind, this.terrain);
      this.aiMoveRemaining = this.aiPlan.moveTime;
      this.showBanner(`${actor.koName} AI 턴`, TEAM_COLORS[actor.team % TEAM_COLORS.length], 1.2);
    } else {
      this.turnState = 'player_input';
      this.sound.turnStart();
      this.showBanner(`내 턴! (${actor.koName})`, '#ffe38a', 1.3);
    }

    this.emitHud();
  }

  private advanceTurnSoon(): void {
    if (this.checkMatchEnd()) return;
    this.turnState = 'transition';
    this.transitionTimer = 0.9;
  }

  private endActiveTurn(): void {
    const actor = this.getActiveRobot();
    if (actor && actor.alive) {
      // Mole suffocation penalty if still burrowed on turn 4+
      if (actor.speciesId === 'mole' && actor.moleBurrowed && actor.undergroundTurns >= 4) {
        this.applyDamage(actor, 90, null, '질식 피해!', '#ff9d3b');
        this.sound.roar('mole');
      }
    }

    if (this.checkMatchEnd()) return;
    this.turnIndex = (this.turnIndex + 1) % this.turnOrderUids.length;
    this.turnNumber++;
    this.beginCurrentTurn();
  }

  private checkMatchEnd(): boolean {
    const aliveTeams = new Set<number>();
    for (const r of this.robots) {
      if (r.alive) aliveTeams.add(r.team);
    }
    if (aliveTeams.size > 1) return false;

    const winningTeam = aliveTeams.size === 1 ? Array.from(aliveTeams)[0] : -1;
    const player = this.robots.find((r) => !r.isAi);
    const won = !!player && player.team === winningTeam;

    this.phase = won ? 'victory' : 'defeat';
    this.resultSummary = {
      won,
      winningTeam,
      turnsPlayed: this.turnNumber,
      durationSec: Math.round(this.matchElapsedSec),
      rankings: [...this.robots]
        .sort((a, b) => Number(b.alive) - Number(a.alive) || b.totalDamageDealt - a.totalDamageDealt)
        .map((r) => ({
          uid: r.uid,
          speciesId: r.speciesId,
          koName: r.koName,
          team: r.team,
          teamColor: TEAM_COLORS[r.team % TEAM_COLORS.length],
          isPlayer: !r.isAi,
          alive: r.alive,
          hp: Math.max(0, Math.round(r.hp)),
          maxHp: r.maxHp,
          damageDealt: Math.round(r.totalDamageDealt),
          kills: r.kills,
        })),
    };

    if (won) this.sound.victory();
    else this.sound.defeat();
    this.emitHud();
    return true;
  }

  // --- Species Special Actions & Items ---

  private applyItemToActor(actor: CombatRobot, itemId: ItemId): void {
    if (actor.itemCharges[itemId] <= 0) return;
    actor.itemCharges[itemId]--;

    switch (itemId) {
      case 'repair_kit': {
        const heal = Math.round(actor.maxHp * 0.25);
        actor.hp = Math.min(actor.maxHp, actor.hp + heal);
        this.sound.heal();
        this.addFloatText(actor.x, actor.y - 76, `+${heal} HP`, '#5ef08c', 16);
        this.spawnRing(actor.x, actor.y - 34, 48, '#5ef08c');
        break;
      }
      case 'double_shot':
        actor.status.doubleShotActive = true;
        this.sound.buttonClick();
        this.addFloatText(actor.x, actor.y - 76, '더블 샷 준비!', '#ffd966', 14);
        break;
      case 'power_up':
        actor.status.powerUpTurns = 1;
        this.sound.crit();
        this.addFloatText(actor.x, actor.y - 76, '공격력 +30%!', '#ffad42', 15);
        this.spawnRing(actor.x, actor.y - 34, 52, '#ffad42');
        break;
      case 'wind_shift':
        this.wind = -this.wind;
        this.sound.gearClick();
        this.showBanner(`풍향 전환! (${this.wind > 0 ? `+${this.wind}` : this.wind})`, '#8ae0ff', 1.5);
        break;
      case 'water_bomb': {
        const tx = clamp(actor.x + actor.facing * 220, 80, this.terrain.width - 80);
        this.terrain.addPuddle(tx, 70);
        this.extinguishNear(tx, this.terrain.getSurfaceY(tx, 0), 120);
        this.sound.splash();
        this.spawnSplash(tx, this.terrain.getSurfaceY(tx, 0), 22);
        this.addFloatText(tx, this.terrain.getSurfaceY(tx, 0) - 36, '💧 웅덩이 생성!', '#5cd6ff', 14);
        break;
      }
      case 'teleport': {
        const tx = clamp(actor.x + actor.facing * 230, 80, this.terrain.width - 80);
        const ty = this.terrain.getSurfaceY(tx, 0);
        actor.x = tx;
        actor.y = actor.speciesId === 'eagle' && actor.airborne ? Math.max(120, ty - 90) : ty;
        actor.vx = 0;
        actor.vy = 0;
        this.sound.electricZap();
        this.spawnRing(actor.x, actor.y - 32, 60, '#5fffe0');
        this.addFloatText(actor.x, actor.y - 78, '순간이동!', '#5fffe0', 14);
        break;
      }
    }
  }

  private executeContextAction(actor: CombatRobot): void {
    switch (actor.speciesId) {
      case 'lion':
        triggerRoar(actor);
        this.sound.roar('lion');
        this.spawnRing(actor.x, actor.y - 40, 110, '#ffd66b');
        this.addFloatText(actor.x, actor.y - 84, 'ROAR!', '#ffe07d', 18);
        break;
      case 'elephant':
        triggerRoar(actor);
        this.sound.roar('elephant');
        this.emitGroundTremor(actor, 210);
        break;
      case 'turtle':
        actor.turtleDefense = !actor.turtleDefense;
        actor.maxFuel = actor.turtleDefense ? Math.round(actor.def.maxFuel * 0.5) : actor.def.maxFuel;
        actor.fuel = Math.min(actor.fuel, actor.maxFuel);
        this.sound.roar('turtle');
        triggerRoar(actor, 0.65);
        this.addFloatText(
          actor.x,
          actor.y - 78,
          actor.turtleDefense ? '방어자세 (피해 0.35x)' : '공격자세',
          '#a8f0a2',
          14
        );
        break;
      case 'chameleon':
        actor.status.stealthed = !actor.status.stealthed;
        actor.stealthed = actor.status.stealthed;
        this.sound.roar('chameleon');
        this.addFloatText(actor.x, actor.y - 78, actor.stealthed ? '은신!' : '은신 해제', '#5fffe0', 14);
        break;
      case 'leopard':
        if (actor.fuel >= 25 && actor.grounded) {
          actor.fuel -= 25;
          actor.jumping = true;
          actor.grounded = false;
          actor.vx = actor.facing * 245;
          actor.vy = -345;
          triggerRoar(actor, 0.65);
          this.sound.jump();
          this.addFloatText(actor.x, actor.y - 78, '도약!', '#ffd166', 15);
        }
        break;
      case 'eagle':
        actor.airborne = !actor.airborne;
        if (actor.airborne) {
          actor.vy = -190;
          actor.grounded = false;
          actor.crashing = false;
          triggerRoar(actor, 0.85);
          this.sound.roar('eagle');
          this.addFloatText(actor.x, actor.y - 84, '비행 시작!', '#fff0c4', 14);
        } else {
          this.addFloatText(actor.x, actor.y - 78, '착지!', '#e2d6bc', 13);
        }
        break;
      case 'rhinoceros':
        if (actor.fuel >= 18) {
          actor.fuel -= 18;
          actor.vx = actor.facing * 360;
          triggerRoar(actor, 0.7);
          this.sound.roar('rhinoceros');
          this.spawnDust(actor.x - actor.facing * 20, actor.y, 12);
          this.addFloatText(actor.x, actor.y - 78, '돌진!', '#f0d8a8', 15);
        }
        break;
      case 'crocodile': {
        const target = this.findAdjacentEnemy(actor, 76);
        if (target) {
          actor.thrashTimer = 0.65;
          triggerRoar(actor, 0.75);
          this.sound.bite();
          this.applyDamage(target, 110, actor, '물어뜯기!', '#b6f082');
          const angle = (randRange(28, 152) * Math.PI) / 180;
          const spd = randRange(290, 520);
          target.vx = Math.cos(angle) * spd * (Math.random() < 0.5 ? 1 : -1) * 0.75;
          target.vy = -Math.sin(angle) * spd * 0.75;
          target.grounded = false;
          target.fallStartY = target.y;
          this.shakeMag = Math.max(this.shakeMag, 8);
          this.addFloatText(target.x, target.y - 60, '내던지기!', '#ffe07d', 15);
        } else {
          triggerRoar(actor, 0.65);
          this.sound.roar('crocodile');
          this.addFloatText(actor.x, actor.y - 76, '대상이 멀어요', '#cbd6dc', 12);
        }
        break;
      }
      case 'wolf':
        triggerRoar(actor);
        this.sound.roar('wolf');
        this.trySpawnWolfPup(actor);
        break;
      case 'mole':
        actor.moleBurrowed = !actor.moleBurrowed;
        this.sound.burrow();
        if (actor.moleBurrowed) {
          this.terrain.carveTunnel(actor.x, actor.y - 10, 22);
          this.addFloatText(actor.x, actor.y - 78, '땅굴 잠복!', '#e3b282', 14);
        } else {
          actor.undergroundTurns = 0;
          actor.mustSurfaceThisTurn = false;
          this.addFloatText(actor.x, actor.y - 78, '지상 복귀!', '#f0dca8', 14);
        }
        break;
      case 'shark':
        if (actor.inWater || actor.grounded) {
          actor.breaching = true;
          actor.grounded = false;
          actor.vx = actor.facing * 240;
          actor.vy = -380;
          this.sound.splash();
          this.sound.roar('shark');
          triggerRoar(actor, 0.75);
          this.spawnSplash(actor.x, actor.y, 16);
          this.addFloatText(actor.x, actor.y - 78, '수면 도약!', '#78ddff', 15);
        }
        break;
      case 'giraffe':
        triggerRoar(actor, 0.8);
        this.sound.roar('giraffe');
        actor.aimDeg = clamp(actor.aimDeg + 18, actor.def.minAimAngleDeg, 88);
        this.addFloatText(actor.x, actor.y - 84, `고각 ${Math.round(actor.aimDeg)}°`, '#ffe299', 14);
        break;
    }
  }

  private findAdjacentEnemy(actor: CombatRobot, range: number): CombatRobot | null {
    let best: CombatRobot | null = null;
    let bestD = range;
    for (const other of this.robots) {
      if (!other.alive || other.team === actor.team) continue;
      const d = Math.hypot(other.x - actor.x, other.y - actor.y);
      if (d <= bestD) {
        bestD = d;
        best = other;
      }
    }
    return best;
  }

  private trySpawnWolfPup(wolf: CombatRobot): void {
    const activePups = this.pups.filter((p) => p.alive && p.ownerUid === wolf.uid);
    if (activePups.length >= 5) return;

    const dir: 1 | -1 = Math.random() < 0.5 ? 1 : -1;
    const m = createActorMotion('wolf_pup', 120);
    m.facing = dir;
    m.teamColor = TEAM_COLORS[wolf.team % TEAM_COLORS.length];
    m.showOverhead = true;
    m.pupAge = 0;

    const px = clamp(wolf.x + dir * 42, 40, this.terrain.width - 40);
    const pup: WolfPupEntity = {
      ...m,
      uid: this.nextUid('pup'),
      ownerUid: wolf.uid,
      team: wolf.team,
      x: px,
      y: this.terrain.getSurfaceY(px, Math.max(0, wolf.y - 80)),
      vx: 0,
      vy: 0,
      radius: 14,
      ageTurns: 0,
      maxTurns: 5,
      alive: true,
      walkRemaining: 0,
      walkDir: dir,
    };
    this.pups.push(pup);
    this.sound.roar('wolf_pup');
    this.addFloatText(px, pup.y - 46, '새끼 늑대!', '#66e8ff', 12);
  }

  private tickWolfPupsForOwner(owner: CombatRobot): void {
    for (const pup of this.pups) {
      if (!pup.alive || pup.ownerUid !== owner.uid) continue;
      pup.ageTurns++;
      pup.pupAge = pup.ageTurns;
      pup.walkDir = pup.x >= owner.x ? 1 : -1;
      pup.facing = pup.walkDir;
      pup.walkRemaining = 36;
      if (pup.ageTurns >= pup.maxTurns) {
        this.detonateWolfPup(pup);
      }
    }
  }

  private detonateWolfPup(pup: WolfPupEntity): void {
    if (!pup.alive) return;
    pup.alive = false;
    this.terrain.carveCrater(pup.x, pup.y - 6, 36, 'Circle');
    this.sound.explosion(false);
    this.spawnExplosion(pup.x, pup.y - 10, 40, 'Explosive');
    this.shakeMag = Math.max(this.shakeMag, 6);
    const owner = this.robots.find((r) => r.uid === pup.ownerUid) ?? null;
    for (const r of this.robots) {
      if (!r.alive || r.team === pup.team) continue;
      const d = Math.hypot(r.x - pup.x, r.y - 24 - pup.y);
      if (d <= 62) {
        this.applyDamage(r, Math.round(72 * (1 - d / 90)), owner, '늑대 폭발!', '#66e8ff');
      }
    }
  }

  private emitGroundTremor(source: CombatRobot, radius: number): void {
    this.shakeMag = Math.max(this.shakeMag, 4.5);
    this.spawnRing(source.x, source.y, radius * 0.65, '#d6b685');
    this.sound.footstep(true);

    for (const r of this.robots) {
      if (!r.alive || r.uid === source.uid || r.airborne) continue;
      const d = Math.hypot(r.x - source.x, r.y - source.y);
      if (d <= radius) {
        const shift = randRange(-3, 3);
        r.x = clamp(r.x + shift, 30, this.terrain.width - 30);
        r.grounded = false;
      }
    }
    for (const b of this.boulders) {
      if (!b.active) continue;
      const d = Math.hypot(b.x - source.x, b.y - source.y);
      if (d <= radius) {
        b.vx += randRange(-30, 30);
        b.x = clamp(b.x + randRange(-3, 3), 24, this.terrain.width - 24);
      }
    }
  }

  // --- Firing & Projectiles ---

  private fireWeapon(actor: CombatRobot, powerPct: number, slotOverride?: 'basic' | 'special' | 'ultimate'): void {
    const slot = slotOverride ?? actor.selectedSlot;
    const weapon =
      slot === 'ultimate'
        ? actor.def.weapons[2]
        : slot === 'special'
          ? actor.def.weapons[1]
          : actor.def.weapons[0];

    actor.prevPowerPct = powerPct;
    actor.recoil = 1.0;

    if (slot === 'special') actor.specialCooldown = Math.max(1, weapon.cooldownTurns);
    if (slot === 'ultimate') actor.ultimateGauge = 0;

    const muzzle = getMuzzleWorldPos(actor, actor.x, actor.y, this.assets, ROBOT_DRAW_H);
    const doubleActive = actor.status.doubleShotActive && slot === 'basic';
    actor.status.doubleShotActive = false;

    const count = Math.max(1, weapon.projectileCount * (doubleActive ? 2 : 1));
    const baseDmgMult =
      (doubleActive ? 0.75 : 1.0) * (actor.status.powerUpTurns > 0 ? 1.3 : 1.0);
    const speedBase = actor.def.maxLaunchSpeed * weapon.projectileSpeedScale;
    const speed = speedBase * (0.28 + 0.72 * (clamp(powerPct, 8, 100) / 100));

    // Lion 20% crit passive!
    let isCrit = false;
    if (actor.speciesId === 'lion' && Math.random() < 0.2) {
      isCrit = true;
      triggerRoar(actor);
      this.sound.roar('lion');
      this.sound.crit();
      this.addFloatText(actor.x, actor.y - 88, '치명타 2.0×!', '#ffe066', 17);
    }

    for (let i = 0; i < count; i++) {
      const spreadOffset = count > 1 ? (i - (count - 1) * 0.5) * Math.max(3.5, weapon.spreadDeg) : 0;
      const rad = ((actor.aimDeg + spreadOffset) * Math.PI) / 180;
      const p: ProjectileEntity = {
        uid: this.nextUid('p'),
        ownerUid: actor.uid,
        ownerTeam: actor.team,
        x: muzzle.x,
        y: muzzle.y,
        vx: actor.facing * Math.cos(rad) * speed,
        vy: -Math.sin(rad) * speed,
        weapon,
        damageMultiplier: baseDmgMult * (isCrit ? 2.0 : 1.0),
        isCrit,
        appliesBleed: actor.speciesId === 'shark',
        bleedTicks: 3,
        bleedDamage: 35,
        trajectoryVisibleToAll: true,
        trail: [{ x: muzzle.x, y: muzzle.y }],
        age: 0,
        alive: true,
      };
      this.projectiles.push(p);
    }

    // Chameleon shot reveals arc (already visible) & keeps stealth if not moved!
    this.sound.fire(weapon.element);
    this.spawnRing(muzzle.x, muzzle.y, 18, '#ffcf6a');
    this.turnState = 'resolving';
    this.resolveTimer = 0.6;
    this.powerPct = 0;
    this.input.charging = false;
    this.emitHud();
  }

  private detonateProjectile(p: ProjectileEntity): void {
    if (!p.alive) return;
    p.alive = false;

    const owner = this.robots.find((r) => r.uid === p.ownerUid) ?? null;
    const radius = p.weapon.blastRadius;
    this.terrain.carveCrater(p.x, p.y, radius, p.weapon.blastShape);
    this.spawnExplosion(p.x, p.y, radius, p.weapon.element);
    this.sound.explosion(radius >= 48);
    this.shakeMag = Math.max(this.shakeMag, Math.min(14, radius * 0.18));

    // Electric conduction in water!
    const inWater = this.terrain.isInWater(p.x, p.y);
    if (p.weapon.element === 'Electric' && inWater) {
      this.sound.electricZap();
      this.showBanner('⚡ 수면 감전 연쇄!', '#7cf4ff', 1.6);
      for (const r of this.robots) {
        if (r.alive && r.inWater && !r.airborne) {
          this.applyDamage(r, 85, owner, '감전!', '#7cf4ff');
          this.spawnRing(r.x, r.y - 26, 42, '#7cf4ff');
        }
      }
    }

    // Fire ignites trees & bushes; Water extinguishes!
    if (p.weapon.element === 'Fire') {
      for (const t of this.trees) {
        if (!t.fallen && Math.hypot(t.x - p.x, t.y - 34 - p.y) <= radius + 48) {
          t.burning = true;
          t.hp -= 45;
        }
      }
      for (const b of this.bushes) {
        if (!b.destroyed && Math.hypot(b.x - p.x, b.y - p.y) <= radius + 44) {
          b.burning = true;
          b.hp -= 35;
        }
      }
    } else if (p.weapon.element === 'Water') {
      this.extinguishNear(p.x, p.y, radius + 58);
    }

    // Damage robots
    const hitRadius = radius + 28;
    for (const r of this.robots) {
      if (!r.alive) continue;
      const d = Math.hypot(r.x - p.x, r.y - 30 - p.y);
      if (d <= hitRadius) {
        const falloff = clamp(1 - d / (hitRadius * 1.15), 0.25, 1.0);
        const dmg = Math.round(p.weapon.damage * p.damageMultiplier * falloff);
        const label = p.isCrit ? `CRIT -${dmg}!` : undefined;
        this.applyDamage(r, dmg, owner, label, p.isCrit ? '#ffe066' : undefined);

        // Knockback
        const kDir = r.x >= p.x ? 1 : -1;
        r.vx += kDir * p.weapon.knockback * falloff * 0.72;
        r.vy -= p.weapon.knockback * falloff * 0.55;
        r.grounded = false;
        r.fallStartY = r.y;

        // Eagle hit while flying -> ForceCrash!
        if (r.speciesId === 'eagle' && r.airborne && r.alive) {
          r.airborne = false;
          r.crashing = true;
          r.fallStartY = r.y;
          r.vy = 40;
          this.addFloatText(r.x, r.y - 78, '추락!', '#ffad42', 16);
        }

        // Shark BLOODLESS BleedStatusEffect (3 ticks x 35 dmg, amber/brass alert ONLY!)
        if (p.appliesBleed && r.team !== p.ownerTeam && r.alive) {
          r.status.bleedTicks = p.bleedTicks;
          r.status.bleedDamage = p.bleedDamage;
          r.bleedTicks = p.bleedTicks;
          r.bleedAlert = true;
          this.sound.bleedAlert();
          this.addFloatText(r.x, r.y - 84, '⚠️ 출혈경보 (3턴)', '#ffbe3b', 14);
        }

        // Charge attacker ultimate gauge
        if (owner && r.team !== owner.team) {
          owner.ultimateGauge = Math.min(100, owner.ultimateGauge + 35);
        }
      }
    }

    // Wake boulders near blast!
    for (const b of this.boulders) {
      if (!b.active) continue;
      const d = Math.hypot(b.x - p.x, b.y - p.y);
      if (d <= radius + 65) {
        const push = b.x >= p.x ? 1 : -1;
        b.vx += push * 130;
        b.vy -= 90;
      }
    }
  }

  private applyDamage(
    target: CombatRobot,
    rawDmg: number,
    attacker: CombatRobot | null,
    label?: string,
    color = '#ffcf70'
  ): void {
    if (!target.alive) return;
    let dmg = Math.max(1, Math.round(rawDmg));
    if (target.speciesId === 'turtle' && target.turtleDefense) {
      dmg = Math.max(1, Math.round(dmg * 0.35));
    }
    target.hp = Math.max(0, target.hp - dmg);
    target.ultimateGauge = Math.min(100, target.ultimateGauge + 18);
    if (attacker && attacker.team !== target.team) {
      attacker.totalDamageDealt += dmg;
    }

    this.addFloatText(
      target.x + randRange(-14, 14),
      target.y - 68,
      label ? `${label} (-${dmg})` : `-${dmg}`,
      color,
      dmg >= 180 ? 18 : 15
    );

    if (target.hp <= 0) {
      target.alive = false;
      if (attacker && attacker.team !== target.team) attacker.kills++;
      this.spawnExplosion(target.x, target.y - 28, 56, 'Fire');
      this.sound.explosion(true);
      this.showBanner(`💥 ${target.koName} 격파!`, '#ffe082', 1.9);
    }
  }

  private extinguishNear(x: number, y: number, radius: number): void {
    for (const t of this.trees) {
      if (Math.hypot(t.x - x, t.y - y) <= radius) t.burning = false;
    }
    for (const b of this.bushes) {
      if (Math.hypot(b.x - x, b.y - y) <= radius) b.burning = false;
    }
  }

  private extinguishAllFires(): void {
    this.trees.forEach((t) => (t.burning = false));
    this.bushes.forEach((b) => (b.burning = false));
  }

  // --- Main Simulation Step ---

  private tick(dt: number): void {
    this.clock += dt;

    if (this.phase === 'lobby') {
      this.tickLobby(dt);
      return;
    }
    if (this.phase === 'paused' || this.phase === 'victory' || this.phase === 'defeat') {
      return;
    }

    this.matchElapsedSec += dt;
    this.terrain.updateTide(dt);
    this.shakeMag = Math.max(0, this.shakeMag - dt * 22);
    if (this.bannerTimer > 0) {
      this.bannerTimer -= dt;
      if (this.bannerTimer <= 0) this.bannerText = null;
    }

    this.tickActiveTurn(dt);
    this.tickProjectiles(dt);
    this.tickRobotsPhysics(dt);
    this.tickWolfPupsPhysics(dt);
    this.tickProps(dt);
    this.tickParticles(dt);
    this.tickRain(dt);
    this.tickCamera(dt);

    this.hudEmitAccum += dt;
    if (this.hudEmitAccum >= 0.08) {
      this.hudEmitAccum = 0;
      this.emitHud();
    }
  }

  private tickLobby(dt: number): void {
    for (const la of this.lobbyActors) {
      la.x += la.dir * la.speed * dt;
      if (la.x > la.baseX + 70) la.dir = -1;
      if (la.x < la.baseX - 70) la.dir = 1;
      la.motion.facing = la.dir;
      la.motion.roarCooldown -= dt;
      if (la.motion.roarCooldown <= 0) {
        triggerRoar(la.motion);
      }
      evaluatePose(la.motion, dt, this.clock, this.assets);
    }
  }

  private tickActiveTurn(dt: number): void {
    const actor = this.getActiveRobot();
    if (!actor) return;

    if (this.turnState === 'player_input') {
      this.turnTimer -= dt;
      if (this.turnTimer <= 0) {
        this.turnTimer = 0;
        this.showBanner('시간 초과! 턴 종료', '#ffbd69', 1.3);
        this.endActiveTurn();
        return;
      }

      // Movement
      const moveAxis = (this.input.right ? 1 : 0) - (this.input.left ? 1 : 0);
      if (moveAxis !== 0) {
        this.tryMoveRobot(actor, moveAxis as 1 | -1, dt);
      } else {
        actor.speedNorm = Math.max(0, actor.speedNorm - dt * 5);
      }

      // Aiming
      const aimSpeed = 48;
      if (this.input.aimUp) {
        actor.aimDeg = clamp(actor.aimDeg + aimSpeed * dt, actor.def.minAimAngleDeg, actor.def.maxAimAngleDeg);
      }
      if (this.input.aimDown) {
        actor.aimDeg = clamp(actor.aimDeg - aimSpeed * dt, actor.def.minAimAngleDeg, actor.def.maxAimAngleDeg);
      }

      // Power charging
      if (this.input.charging) {
        this.powerPct += this.chargeDir * 72 * dt;
        if (this.powerPct >= 100) {
          this.powerPct = 100;
          this.chargeDir = -1;
        } else if (this.powerPct <= 8) {
          this.powerPct = 8;
          this.chargeDir = 1;
        }
        this.chargeTickAccum += dt;
        if (this.chargeTickAccum >= 0.08) {
          this.chargeTickAccum = 0;
          this.sound.chargeTick(this.powerPct / 100);
        }
      }

      if (this.fireQueued) {
        this.fireQueued = false;
        this.fireWeapon(actor, this.powerPct);
      }
    } else if (this.turnState === 'ai_thinking') {
      if (!this.aiPlan) return;
      this.aiDelayTimer -= dt;
      if (this.aiDelayTimer > 0) return;

      if (this.aiPlan.useItem) {
        const it = this.aiPlan.useItem;
        this.aiPlan.useItem = null;
        this.applyItemToActor(actor, it);
      }
      if (this.aiPlan.triggerContext) {
        this.aiPlan.triggerContext = false;
        this.executeContextAction(actor);
      }
      if (this.aiMoveRemaining > 0 && this.aiPlan.moveDir !== 0 && actor.fuel > 6) {
        this.aiMoveRemaining -= dt;
        this.tryMoveRobot(actor, this.aiPlan.moveDir, dt);
        return;
      }
      actor.speedNorm = 0;
      actor.facing = this.aiPlan.facing;
      actor.aimDeg += (this.aiPlan.aimDeg - actor.aimDeg) * Math.min(1, dt * 8);
      if (Math.abs(actor.aimDeg - this.aiPlan.aimDeg) < 2.2) {
        this.fireWeapon(actor, this.aiPlan.powerPct, this.aiPlan.weaponSlot);
      }
    } else if (this.turnState === 'resolving') {
      actor.speedNorm = Math.max(0, actor.speedNorm - dt * 5);
      const anyFlying = this.projectiles.some((p) => p.alive);
      const anyBoulderFast = this.boulders.some((b) => b.active && Math.hypot(b.vx, b.vy) > 40);
      if (!anyFlying && !anyBoulderFast) {
        this.resolveTimer -= dt;
        if (this.resolveTimer <= 0) {
          this.endActiveTurn();
        }
      }
    } else if (this.turnState === 'transition') {
      this.transitionTimer -= dt;
      if (this.transitionTimer <= 0) {
        this.endActiveTurn();
      }
    }
  }

  private tryMoveRobot(actor: CombatRobot, dir: 1 | -1, dt: number): void {
    actor.facing = dir;
    if (actor.fuel <= 0) {
      actor.speedNorm = 0;
      return;
    }

    // Chameleon stealth breaks on move!
    if (actor.speciesId === 'chameleon' && actor.stealthed) {
      actor.stealthed = false;
      actor.status.stealthed = false;
      this.addFloatText(actor.x, actor.y - 76, '은신 해제', '#85e0d4', 12);
    }

    const baseSpeed = actor.def.moveSpeed;
    let speedMult = 1.0;
    if (actor.speciesId === 'turtle' && actor.turtleDefense) speedMult = 0.45;
    if (actor.speciesId === 'shark' && actor.inWater) speedMult = 1.35;
    if (actor.speciesId === 'shark' && !actor.inWater) speedMult = 0.58;
    if (actor.speciesId === 'eagle' && actor.airborne) speedMult = 1.3;

    const dx = dir * baseSpeed * speedMult * dt;
    const nextX = clamp(actor.x + dx, 28, this.terrain.width - 28);

    if (actor.speciesId === 'eagle' && actor.airborne) {
      actor.x = nextX;
      actor.y = clamp(actor.y + Math.sin(this.clock * 3) * 8 * dt, 70, this.terrain.height - 120);
      actor.fuel = Math.max(0, actor.fuel - Math.abs(dx) * actor.def.fuelPerPx * 0.85);
      actor.speedNorm = 1;
      return;
    }

    if (actor.speciesId === 'mole' && actor.moleBurrowed) {
      actor.x = nextX;
      this.terrain.carveTunnel(actor.x, actor.y - 10, 20);
      actor.fuel = Math.max(0, actor.fuel - Math.abs(dx) * actor.def.fuelPerPx * 1.1);
      actor.speedNorm = 1;
      if (this.clock - this.lastStepSound > 0.25) {
        this.lastStepSound = this.clock;
        this.sound.burrow();
        this.spawnDust(actor.x, actor.y, 3);
      }
      return;
    }

    const support = this.terrain.sampleSupport(nextX, actor.y, actor.radius);
    const maxSlope = actor.turtleDefense ? 22 : actor.def.maxSlopeDeg;
    const climbHeight = actor.y - support.surfaceY;

    if (climbHeight > actor.def.stepClimbHeight && support.slopeDeg > maxSlope) {
      actor.speedNorm = 0.1;
      return;
    }

    const fuelCost =
      Math.abs(dx) *
      actor.def.fuelPerPx *
      (climbHeight > 2 ? 1 + actor.def.slopeFuelPenalty * 0.45 : 1) *
      (actor.speciesId === 'shark' && actor.inWater ? 0.55 : 1);

    actor.x = nextX;
    if (support.grounded && Math.abs(climbHeight) <= actor.def.stepClimbHeight + 8) {
      actor.y = support.surfaceY;
      actor.lastSafeX = actor.x;
      actor.lastSafeY = actor.y;
    }
    actor.fuel = Math.max(0, actor.fuel - fuelCost);
    actor.speedNorm = 1.0;

    // Elephant tremor per step!
    actor.stepDistAccum += Math.abs(dx);
    if (actor.stepDistAccum >= 18) {
      actor.stepDistAccum = 0;
      if (actor.speciesId === 'elephant') {
        this.emitGroundTremor(actor, 180);
      } else if (this.clock - this.lastStepSound > 0.22) {
        this.lastStepSound = this.clock;
        this.sound.footstep(false);
      }
    }
  }

  private tickProjectiles(dt: number): void {
    const windAx = this.wind * WIND_ACCEL_PER_UNIT;
    for (const p of this.projectiles) {
      if (!p.alive) continue;
      p.age += dt;
      p.vx += windAx * dt;
      p.vy += GRAVITY * dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;

      if (p.trail.length === 0 || Math.hypot(p.x - p.trail[p.trail.length - 1].x, p.y - p.trail[p.trail.length - 1].y) > 8) {
        p.trail.push({ x: p.x, y: p.y });
        if (p.trail.length > 42) p.trail.shift();
      }

      if (p.x < -60 || p.x > this.terrain.width + 60 || p.y > this.terrain.height + 60) {
        p.alive = false;
        continue;
      }

      // Hit robot directly
      let hit = false;
      if (p.age > 0.08) {
        for (const r of this.robots) {
          if (!r.alive || (r.uid === p.ownerUid && p.age < 0.28)) continue;
          if (Math.hypot(r.x - p.x, r.y - 30 - p.y) <= r.radius + 10) {
            hit = true;
            break;
          }
        }
      }

      // Hit boulder
      if (!hit) {
        for (const b of this.boulders) {
          if (!b.active) continue;
          if (Math.hypot(b.x - p.x, b.y - p.y) <= b.radius + 6) {
            hit = true;
            break;
          }
        }
      }

      // Hit terrain
      if (!hit && this.terrain.isSolid(p.x, p.y)) {
        hit = true;
      }

      if (hit) {
        this.detonateProjectile(p);
      } else if (this.terrain.isInWater(p.x, p.y) && p.weapon.element === 'Electric') {
        this.detonateProjectile(p);
      }
    }

    if (this.projectiles.length > 24) {
      this.projectiles = this.projectiles.filter((p) => p.alive);
    }
  }

  private tickRobotsPhysics(dt: number): void {
    for (const r of this.robots) {
      if (!r.alive) continue;

      r.inWater = this.terrain.isInWater(r.x, r.y - 12);
      r.inBush = this.bushes.some((b) => !b.destroyed && Math.hypot(b.x - r.x, b.y - r.y) < b.radius + 14);
      r.hiddenFromPlayer = r.team !== 0 && r.stealthed && r.speciesId === 'chameleon';

      if (!(r.speciesId === 'eagle' && r.airborne)) {
        r.vy += GRAVITY * dt;
        r.x = clamp(r.x + r.vx * dt, 24, this.terrain.width - 24);
        r.y += r.vy * dt;
        r.vx *= Math.pow(0.08, dt);

        const surfY = this.terrain.getSurfaceY(r.x, Math.max(0, r.y - 36));
        if (r.y >= surfY) {
          // Fall damage (Eagle crash or cliff toss)
          if (!r.grounded && r.fallStartY !== null) {
            const drop = r.y - r.fallStartY;
            if (r.crashing && drop > 30) {
              this.applyDamage(r, Math.round(drop * 0.5), null, '추락 피해!', '#ffad42');
            } else if (drop > 150) {
              this.applyDamage(r, Math.round((drop - 120) * 0.35), null, '낙하!', '#ffcf70');
            }
          }
          r.y = surfY;
          r.vy = 0;
          r.grounded = true;
          r.jumping = false;
          r.breaching = false;
          r.crashing = false;
          r.fallStartY = null;
        } else {
          if (r.grounded) r.fallStartY = r.y;
          r.grounded = false;
        }
      }

      // Rhinoceros ram collision check!
      if (r.speciesId === 'rhinoceros' && Math.abs(r.vx) > 90 && r.ramCooldown <= 0) {
        const victim = this.findAdjacentEnemy(r, r.radius + 26);
        if (victim) {
          r.ramCooldown = 1;
          r.vx = 0;
          const pushDir = victim.x >= r.x ? 1 : -1;
          victim.vx = pushDir * 290;
          victim.vy = -190;
          victim.grounded = false;
          this.applyDamage(victim, 95, r, '돌진 충격!', '#f5c26b');
          this.applyDamage(r, 40, null, '반동!', '#e0a56b');
          this.sound.explosion(false);
          this.shakeMag = Math.max(this.shakeMag, 9);
        }
      }

      // Water abyss drowning (except aquatic/amphibious/eagle!)
      if (r.y >= this.terrain.mapDef.abyssY) {
        this.applyDamage(r, 9999, null, '낙사!', '#75d6ff');
      }

      // Idle periodic roar
      r.roarCooldown -= dt;
      if (r.roarCooldown <= 0 && r.roarTimer <= 0 && !r.isActive) {
        triggerRoar(r);
      }

      evaluatePose(r, dt, this.clock, this.assets);
    }
  }

  private tickWolfPupsPhysics(dt: number): void {
    for (const pup of this.pups) {
      if (!pup.alive) continue;
      if (pup.walkRemaining > 0) {
        const step = Math.min(pup.walkRemaining, 90 * dt);
        pup.x = clamp(pup.x + pup.walkDir * step, 24, this.terrain.width - 24);
        pup.walkRemaining -= step;
        pup.speedNorm = 1;
      } else {
        pup.speedNorm = 0;
      }
      pup.y = this.terrain.getSurfaceY(pup.x, Math.max(0, pup.y - 40));

      // Contact enemy -> bite & detonate!
      for (const r of this.robots) {
        if (!r.alive || r.team === pup.team) continue;
        if (Math.hypot(r.x - pup.x, r.y - pup.y) <= r.radius + pup.radius + 10) {
          this.detonateWolfPup(pup);
          break;
        }
      }

      evaluatePose(pup, dt, this.clock, this.assets);
    }
    this.pups = this.pups.filter((p) => p.alive);
  }

  private tickProps(dt: number): void {
    for (const b of this.boulders) {
      if (!b.active) continue;
      const support = this.terrain.sampleSupport(b.x, b.y + b.radius, b.radius);
      if (!support.grounded || support.slopeDeg > 14) {
        b.vy += GRAVITY * dt;
        b.vx += support.nx * support.slopeDeg * 2.2 * dt;
      } else {
        b.vy = 0;
        b.vx *= Math.pow(0.25, dt);
      }
      b.x = clamp(b.x + b.vx * dt, b.radius, this.terrain.width - b.radius);
      b.y += b.vy * dt;
      b.angle += (b.vx / Math.max(10, b.radius)) * dt;

      const sy = this.terrain.getSurfaceY(b.x, Math.max(0, b.y - b.radius));
      if (b.y + b.radius >= sy) {
        b.y = sy - b.radius;
        b.vy = 0;
      }

      const nowInWater = this.terrain.isInWater(b.x, b.y);
      if (nowInWater && !b.inWater) {
        this.spawnSplash(b.x, b.y, 14);
        this.sound.splash();
      }
      b.inWater = nowInWater;

      // Rolling boulder impacts robots!
      if (Math.hypot(b.vx, b.vy) > 65 && this.clock - b.lastHitTime > 0.6) {
        for (const r of this.robots) {
          if (!r.alive || r.airborne) continue;
          if (Math.hypot(r.x - b.x, r.y - 26 - b.y) <= r.radius + b.radius) {
            b.lastHitTime = this.clock;
            this.applyDamage(r, 75, null, '낙석 충돌!', '#e3c898');
            this.shakeMag = Math.max(this.shakeMag, 7);
            break;
          }
        }
      }
    }

    for (const t of this.trees) {
      if (t.burning) {
        t.hp -= 12 * dt;
        if (Math.random() < 0.25) {
          this.particles.push({
            x: t.x + randRange(-14, 14),
            y: t.y - t.trunkHeight * 0.75,
            vx: this.wind * 5 + randRange(-10, 10),
            vy: -randRange(35, 70),
            size: randRange(4, 8),
            color: Math.random() < 0.5 ? '#ff9d2e' : '#ffe066',
            alpha: 0.9,
            life: 0.55,
            maxLife: 0.55,
            gravity: -20,
            kind: 'flame',
          });
        }
        if (t.hp <= 0) {
          t.burning = false;
          t.fallen = true;
        }
      }
      if (t.fallen && t.fallAngle < Math.PI * 0.48) {
        t.fallAngle = Math.min(Math.PI * 0.48, t.fallAngle + dt * 2.2);
      }
    }

    for (const bu of this.bushes) {
      if (bu.destroyed || !bu.burning) continue;
      bu.hp -= 14 * dt;
      if (Math.random() < 0.2) {
        this.particles.push({
          x: bu.x + randRange(-16, 16),
          y: bu.y - 16,
          vx: this.wind * 4 + randRange(-8, 8),
          vy: -randRange(28, 55),
          size: randRange(4, 7),
          color: '#ff9d2e',
          alpha: 0.85,
          life: 0.48,
          maxLife: 0.48,
          gravity: -18,
          kind: 'flame',
        });
      }
      if (bu.hp <= 0) {
        bu.burning = false;
        bu.destroyed = true;
      }
    }
  }

  private tickParticles(dt: number): void {
    for (const p of this.particles) {
      p.life -= dt;
      p.vy += p.gravity * dt;
      p.x += p.vx * dt;
      p.y += p.vy * dt;
      if (p.kind === 'ring') p.size += dt * 115;
    }
    this.particles = this.particles.filter((p) => p.life > 0);

    for (const ft of this.floatTexts) {
      ft.life -= dt;
      ft.y += ft.vy * dt;
    }
    this.floatTexts = this.floatTexts.filter((ft) => ft.life > 0);
  }

  private tickRain(dt: number): void {
    if (this.weather !== 'RainShower') return;
    for (const d of this.rainDrops) {
      d.x += this.wind * 16 * dt;
      d.y += d.spd * dt;
      if (d.y > 800) {
        d.y = -20;
        d.x = Math.random() * 1600;
      }
    }
  }

  private tickCamera(dt: number): void {
    const worldW = this.terrain.width;
    const worldH = this.terrain.height;
    const fitZoom = Math.min(this.viewW / worldW, (this.viewH * 0.92) / worldH);

    if (this.overviewMode) {
      this.targetCamZoom = fitZoom;
      this.targetCamX = worldW * 0.5;
      this.targetCamY = worldH * 0.52;
    } else if (this.manualPanActive) {
      const base = this.getActiveRobot();
      if (base) {
        this.targetCamX = clamp(base.x + this.panOffsetX, 180, worldW - 180);
        this.targetCamY = clamp(base.y - 40 + this.panOffsetY, 160, worldH - 120);
      }
    } else {
      const flying = this.projectiles.find((p) => p.alive);
      const actor = this.getActiveRobot();
      if (flying) {
        this.targetCamZoom = clamp(fitZoom * 1.15, 0.65, 1.05);
        this.targetCamX = flying.x;
        this.targetCamY = flying.y;
      } else if (actor) {
        this.targetCamZoom = clamp(fitZoom * 1.38, 0.78, 1.25);
        this.targetCamX = actor.x + actor.facing * 60;
        this.targetCamY = actor.y - 55;
      }
    }

    const s = Math.min(1, dt * 5.2);
    this.camX += (this.targetCamX - this.camX) * s;
    this.camY += (this.targetCamY - this.camY) * s;
    this.camZoom += (this.targetCamZoom - this.camZoom) * s;
  }

  // --- Particle Helpers (STRICTLY BLOODLESS!) ---

  private spawnRing(x: number, y: number, maxSize: number, color: string): void {
    this.particles.push({ x, y, vx: 0, vy: 0, size: maxSize * 0.25, color, alpha: 0.9, life: 0.45, maxLife: 0.45, gravity: 0, kind: 'ring' });
  }

  private spawnDust(x: number, y: number, count: number): void {
    for (let i = 0; i < count; i++) {
      this.particles.push({
        x: x + randRange(-14, 14),
        y: y + randRange(-6, 4),
        vx: randRange(-45, 45),
        vy: -randRange(25, 75),
        size: randRange(4, 9),
        color: '#b59d78',
        alpha: 0.72,
        life: randRange(0.35, 0.6),
        maxLife: 0.6,
        gravity: 90,
        kind: 'smoke',
      });
    }
  }

  private spawnSplash(x: number, y: number, count: number): void {
    for (let i = 0; i < count; i++) {
      this.particles.push({
        x: x + randRange(-12, 12),
        y,
        vx: randRange(-110, 110),
        vy: -randRange(120, 260),
        size: randRange(3, 7),
        color: '#8ce6ff',
        alpha: 0.9,
        life: randRange(0.4, 0.75),
        maxLife: 0.75,
        gravity: 420,
        kind: 'droplet',
      });
    }
  }

  private spawnAmberLeakBurst(x: number, y: number, count: number): void {
    // STRICTLY BLOODLESS amber/brass spark puffs!
    for (let i = 0; i < count; i++) {
      this.particles.push({
        x: x + randRange(-10, 10),
        y: y + randRange(-10, 10),
        vx: randRange(-65, 65),
        vy: -randRange(40, 120),
        size: randRange(3, 6),
        color: Math.random() < 0.5 ? '#ffbe3b' : '#f7e188',
        alpha: 0.95,
        life: randRange(0.35, 0.6),
        maxLife: 0.6,
        gravity: 160,
        kind: 'spark',
      });
    }
  }

  private spawnExplosion(x: number, y: number, radius: number, element: string): void {
    const color =
      element === 'Electric' ? '#7cf4ff' : element === 'Water' ? '#58c9ff' : '#ffb84d';
    this.spawnRing(x, y, radius * 1.15, color);
    for (let i = 0; i < 18; i++) {
      const a = Math.random() * Math.PI * 2;
      const spd = randRange(50, radius * 4.5);
      this.particles.push({
        x,
        y,
        vx: Math.cos(a) * spd,
        vy: Math.sin(a) * spd - 45,
        size: randRange(4, 10),
        color: i % 3 === 0 ? '#5c4b3a' : color,
        alpha: 0.95,
        life: randRange(0.32, 0.68),
        maxLife: 0.68,
        gravity: i % 3 === 0 ? 320 : 120,
        kind: i % 3 === 0 ? 'soil' : 'flame',
      });
    }
  }

  // --- Rendering ---

  private render(): void {
    const ctx = this.ctx;
    const w = this.viewW;
    const h = this.viewH;
    const p = this.terrain.palette;

    // Sky gradient
    const sky = ctx.createLinearGradient(0, 0, 0, h);
    sky.addColorStop(0, p.skyTop);
    sky.addColorStop(0.55, p.skyMid);
    sky.addColorStop(1, p.skyBot);
    ctx.fillStyle = sky;
    ctx.fillRect(0, 0, w, h);

    // Sun disc + subtle clouds
    ctx.save();
    ctx.fillStyle = 'rgba(255, 246, 200, 0.9)';
    ctx.beginPath();
    ctx.arc(w * 0.78, h * 0.2, 34, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = 'rgba(255, 246, 200, 0.22)';
    ctx.beginPath();
    ctx.arc(w * 0.78, h * 0.2, 68, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();

    // Parallax mountain silhouettes
    ctx.fillStyle = p.hillFar;
    ctx.beginPath();
    ctx.moveTo(0, h);
    for (let x = 0; x <= w; x += 60) {
      ctx.lineTo(x, h * 0.56 + Math.sin(x * 0.008 + this.camX * 0.0005) * 42);
    }
    ctx.lineTo(w, h);
    ctx.closePath();
    ctx.fill();

    if (this.phase === 'lobby') {
      this.renderLobbyStage(ctx, w, h);
      return;
    }

    // World camera transform
    const shakeX = this.shakeMag > 0 ? randRange(-this.shakeMag, this.shakeMag) : 0;
    const shakeY = this.shakeMag > 0 ? randRange(-this.shakeMag, this.shakeMag) : 0;
    ctx.save();
    ctx.translate(w * 0.5 + shakeX, h * 0.5 + shakeY);
    ctx.scale(this.camZoom, this.camZoom);
    ctx.translate(-this.camX, -this.camY);

    // Terrain canvas
    ctx.drawImage(this.terrain.canvas, 0, 0);

    // Waterfall stream on Highland Falls map
    if (this.terrain.mapDef.mapId === 'highland_falls') {
      const wfGrad = ctx.createLinearGradient(540, 335, 540, 620);
      wfGrad.addColorStop(0, 'rgba(130, 224, 255, 0.85)');
      wfGrad.addColorStop(1, 'rgba(220, 248, 255, 0.45)');
      ctx.fillStyle = wfGrad;
      ctx.fillRect(540, 335 + Math.sin(this.clock * 8) * 3, 28, 285);
    }

    // Water bodies (animated wave surface)
    for (const wb of this.terrain.waterBodies) {
      const wy = wb.surfaceY + this.terrain.tideOffsetY;
      const wg = ctx.createLinearGradient(0, wy, 0, this.terrain.height);
      wg.addColorStop(0, p.waterTop);
      wg.addColorStop(1, p.waterBot);
      ctx.fillStyle = wg;
      ctx.beginPath();
      ctx.moveTo(wb.minX, this.terrain.height);
      for (let x = wb.minX; x <= wb.maxX; x += 12) {
        ctx.lineTo(x, wy + Math.sin(this.clock * 3.2 + x * 0.05) * 3.5);
      }
      ctx.lineTo(wb.maxX, this.terrain.height);
      ctx.closePath();
      ctx.fill();
    }

    // WaterBomb puddles
    for (const pd of this.terrain.puddles) {
      ctx.fillStyle = 'rgba(48, 178, 228, 0.72)';
      ctx.beginPath();
      ctx.ellipse(pd.x, pd.y, (pd.maxX - pd.minX) * 0.5, 9, 0, 0, Math.PI * 2);
      ctx.fill();
    }

    // Trees
    for (const t of this.trees) {
      ctx.save();
      ctx.translate(t.x, t.y);
      ctx.rotate(t.fallDir * t.fallAngle);
      if (this.assets.tree) {
        const tw = t.trunkHeight * 0.95;
        ctx.drawImage(this.assets.tree, -tw * 0.5, -t.trunkHeight, tw, t.trunkHeight);
      } else {
        ctx.fillStyle = '#5c3c22';
        ctx.fillRect(-7, -t.trunkHeight * 0.65, 14, t.trunkHeight * 0.65);
        ctx.fillStyle = t.burning ? '#d96b27' : '#3d8b40';
        ctx.beginPath();
        ctx.arc(0, -t.trunkHeight * 0.75, 28, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }

    // Bushes
    for (const bu of this.bushes) {
      if (bu.destroyed) continue;
      if (this.assets.bush) {
        const bw = bu.radius * 2.2;
        ctx.drawImage(this.assets.bush, bu.x - bw * 0.5, bu.y - bw * 0.72, bw, bw * 0.78);
      } else {
        ctx.fillStyle = bu.burning ? '#c96828' : '#3c8546';
        ctx.beginPath();
        ctx.ellipse(bu.x, bu.y - 12, bu.radius, bu.radius * 0.62, 0, 0, Math.PI * 2);
        ctx.fill();
      }
    }

    // Boulders
    for (const b of this.boulders) {
      if (!b.active) continue;
      ctx.save();
      ctx.translate(b.x, b.y);
      ctx.rotate(b.angle);
      if (this.assets.boulder) {
        const d = b.radius * 2.2;
        ctx.drawImage(this.assets.boulder, -d * 0.5, -d * 0.5, d, d);
      } else {
        ctx.fillStyle = '#737c84';
        ctx.strokeStyle = '#252b30';
        ctx.lineWidth = 2.5;
        ctx.beginPath();
        ctx.arc(0, 0, b.radius, 0, Math.PI * 2);
        ctx.fill();
        ctx.stroke();
      }
      ctx.restore();
    }

    // Aim trajectory preview dots for player's active turn
    const active = this.getActiveRobot();
    if (active && !active.isAi && this.turnState === 'player_input') {
      const muzzle = getMuzzleWorldPos(active, active.x, active.y, this.assets, ROBOT_DRAW_H);
      const rad = (active.aimDeg * Math.PI) / 180;
      const previewPower = this.input.charging ? this.powerPct : active.prevPowerPct > 0 ? active.prevPowerPct : 50;
      const weapon =
        active.selectedSlot === 'ultimate'
          ? active.def.weapons[2]
          : active.selectedSlot === 'special'
            ? active.def.weapons[1]
            : active.def.weapons[0];
      const spd = active.def.maxLaunchSpeed * weapon.projectileSpeedScale * (0.28 + 0.72 * (previewPower / 100));
      let px = muzzle.x;
      let py = muzzle.y;
      let pvx = active.facing * Math.cos(rad) * spd;
      let pvy = -Math.sin(rad) * spd;
      ctx.save();
      for (let i = 0; i < 16; i++) {
        pvx += this.wind * WIND_ACCEL_PER_UNIT * 0.05;
        pvy += GRAVITY * 0.05;
        px += pvx * 0.05;
        py += pvy * 0.05;
        ctx.fillStyle = this.input.charging ? `rgba(255, 200, 75, ${0.9 - i * 0.05})` : `rgba(255, 255, 255, ${0.65 - i * 0.038})`;
        ctx.beginPath();
        ctx.arc(px, py, this.input.charging ? 3.5 : 2.5, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }

    // Wolf Pups
    for (const pup of this.pups) {
      if (!pup.alive) continue;
      const pose = evaluatePose(pup, 0, this.clock, this.assets);
      renderActor(ctx, pup, this.assets, pose, pup.x, pup.y, 40, this.clock);
    }

    // Combat Robots
    for (const r of this.robots) {
      if (!r.alive) continue;
      const pose = evaluatePose(r, 0, this.clock, this.assets);
      renderActor(ctx, r, this.assets, pose, r.x, r.y, ROBOT_DRAW_H, this.clock, {
        hidden: r.hiddenFromPlayer,
      });
    }

    // Projectiles + ALWAYS-VISIBLE trajectory arcs
    for (const proj of this.projectiles) {
      if (!proj.alive) continue;
      if (proj.trail.length > 1) {
        ctx.save();
        ctx.strokeStyle =
          proj.weapon.element === 'Electric'
            ? 'rgba(110, 244, 255, 0.85)'
            : proj.weapon.element === 'Water'
              ? 'rgba(90, 205, 255, 0.85)'
              : 'rgba(255, 210, 95, 0.85)';
        ctx.lineWidth = proj.isCrit ? 4.5 : 3;
        ctx.beginPath();
        proj.trail.forEach((pt, idx) => {
          if (idx === 0) ctx.moveTo(pt.x, pt.y);
          else ctx.lineTo(pt.x, pt.y);
        });
        ctx.stroke();
        ctx.restore();
      }
      ctx.save();
      ctx.translate(proj.x, proj.y);
      ctx.rotate(Math.atan2(proj.vy, proj.vx));
      ctx.fillStyle = proj.isCrit ? '#ffe46b' : proj.weapon.element === 'Electric' ? '#7cf4ff' : '#ff9d2e';
      ctx.strokeStyle = '#1f1506';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(0, 0, 10, 5.5, 0, 0, Math.PI * 2);
      ctx.fill();
      ctx.stroke();
      ctx.restore();
    }

    // Particles (strictly bloodless)
    for (const pt of this.particles) {
      const a = Math.max(0, pt.life / pt.maxLife) * pt.alpha;
      ctx.save();
      ctx.globalAlpha = a;
      if (pt.kind === 'ring') {
        ctx.strokeStyle = pt.color;
        ctx.lineWidth = 3;
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, pt.size, 0, Math.PI * 2);
        ctx.stroke();
      } else {
        ctx.fillStyle = pt.color;
        ctx.beginPath();
        ctx.arc(pt.x, pt.y, pt.size, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }

    // Floating combat texts
    for (const ft of this.floatTexts) {
      const a = clamp(ft.life / ft.maxLife, 0, 1);
      ctx.save();
      ctx.globalAlpha = a;
      ctx.font = `900 ${ft.size}px system-ui, sans-serif`;
      ctx.textAlign = 'center';
      ctx.lineWidth = 3.5;
      ctx.strokeStyle = '#121212';
      ctx.strokeText(ft.text, ft.x, ft.y);
      ctx.fillStyle = ft.color;
      ctx.fillText(ft.text, ft.x, ft.y);
      ctx.restore();
    }

    ctx.restore();

    // Screen-space rain effect
    if (this.weather === 'RainShower') {
      ctx.save();
      ctx.strokeStyle = 'rgba(190, 232, 255, 0.42)';
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      for (const d of this.rainDrops) {
        const rx = (d.x / 1600) * w;
        const ry = (d.y / 800) * h;
        ctx.moveTo(rx, ry);
        ctx.lineTo(rx + this.wind * 0.6, ry + d.len);
      }
      ctx.stroke();
      ctx.restore();
    }
  }

  private renderLobbyStage(ctx: CanvasRenderingContext2D, w: number, h: number): void {
    // Lush cliff meadow backdrop with animated eco-mecha heroes!
    const groundY = h * 0.78;
    const gg = ctx.createLinearGradient(0, groundY, 0, h);
    gg.addColorStop(0, '#4f9e48');
    gg.addColorStop(0.18, '#6e4c2e');
    gg.addColorStop(1, '#312316');
    ctx.fillStyle = gg;
    ctx.beginPath();
    ctx.moveTo(0, groundY);
    for (let x = 0; x <= w; x += 50) {
      ctx.lineTo(x, groundY + Math.sin(x * 0.012) * 8);
    }
    ctx.lineTo(w, h);
    ctx.lineTo(0, h);
    ctx.closePath();
    ctx.fill();

    // Shimmering ocean band on left/right
    ctx.fillStyle = 'rgba(38, 152, 206, 0.55)';
    ctx.fillRect(0, groundY + 4, w, 12);

    const scaleX = w / 1536;
    for (const la of this.lobbyActors) {
      const x = la.x * scaleX;
      const y = la.motion.id === 'eagle' ? groundY - 125 + Math.sin(this.clock * 2) * 14 : groundY + 6;
      const pose = evaluatePose(la.motion, 0, this.clock, this.assets);
      renderActor(ctx, la.motion, this.assets, pose, x, y, Math.min(96, h * 0.2), this.clock, {
        showCallout: true,
      });
    }
  }

  private emitHud(): void {
    const active = this.getActiveRobot();
    const canFire = !!active && !active.isAi && this.turnState === 'player_input';

    let contextEnabled = canFire;
    if (active && canFire) {
      if (active.speciesId === 'leopard') contextEnabled = active.fuel >= 25 && active.grounded;
      if (active.speciesId === 'crocodile') contextEnabled = !!this.findAdjacentEnemy(active, 76);
      if (active.speciesId === 'rhinoceros') contextEnabled = active.fuel >= 18;
      if (active.speciesId === 'shark') contextEnabled = active.inWater || active.grounded;
    }

    this.onHudUpdate({
      phase: this.phase,
      turnNumber: this.turnNumber,
      turnTimer: Math.max(0, this.turnTimer),
      maxTurnTimer: TURN_SECONDS,
      turnState: this.turnState,
      wind: this.wind,
      weather: this.weather,
      nextWeather: this.nextWeather,
      waterLevelY: Math.round(this.terrain.getCurrentBaseWaterLevelY()),
      overviewMode: this.overviewMode,
      charging: this.input.charging,
      powerPct: this.powerPct,
      prevPowerPct: active?.prevPowerPct ?? -1,
      activeUnit: active
        ? {
            uid: active.uid,
            speciesId: active.speciesId,
            name: active.name,
            koName: active.koName,
            team: active.team,
            isPlayer: !active.isAi,
            hp: Math.round(active.hp),
            maxHp: active.maxHp,
            fuel: Math.round(active.fuel),
            maxFuel: active.maxFuel,
            aimDeg: Math.round(active.aimDeg),
            facing: active.facing,
            minAim: active.def.minAimAngleDeg,
            maxAim: active.def.maxAimAngleDeg,
            bleedAlert: active.bleedAlert,
            bleedTicks: active.bleedTicks,
            burnTicks: active.status.burnTicks,
            mustSurface: active.mustSurfaceThisTurn,
            moleBurrowed: active.moleBurrowed,
            undergroundTurns: active.undergroundTurns,
            turtleDefense: active.turtleDefense,
            airborne: active.airborne,
            stealthed: active.stealthed,
            inWater: active.inWater,
            powerUpActive: active.status.powerUpTurns > 0,
            doubleShotActive: active.status.doubleShotActive,
            specialCooldown: active.specialCooldown,
            ultimateGauge: Math.round(active.ultimateGauge),
            selectedSlot: active.selectedSlot,
            specialLabelKo: SPECIES_META[active.speciesId].specialLabelKo,
            contextEnabled,
            contextActive:
              (active.speciesId === 'turtle' && active.turtleDefense) ||
              (active.speciesId === 'mole' && active.moleBurrowed) ||
              (active.speciesId === 'eagle' && active.airborne) ||
              (active.speciesId === 'chameleon' && active.stealthed),
            canFire,
            itemCharges: { ...active.itemCharges },
            weapons: active.def.weapons,
          }
        : null,
      turnOrder: this.turnOrderUids.map((uid) => {
        const r = this.robots.find((u) => u.uid === uid)!;
        return {
          uid: r.uid,
          speciesId: r.speciesId,
          koName: r.koName,
          team: r.team,
          teamColor: TEAM_COLORS[r.team % TEAM_COLORS.length],
          hpPct: Math.max(0, Math.min(100, Math.round((r.hp / Math.max(1, r.maxHp)) * 100))),
          alive: r.alive,
          isActive: active?.uid === r.uid,
          isPlayer: !r.isAi,
        };
      }),
      bannerText: this.bannerText,
      bannerColor: this.bannerColor,
      playerRobotId: this.config.playerSpecies,
      resultSummary: this.resultSummary,
    });
  }
}
