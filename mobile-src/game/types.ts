/* Beast Cannon — Core TypeScript Domain & Rendering Types */

export type SpeciesId =
  | 'lion'
  | 'giraffe'
  | 'elephant'
  | 'turtle'
  | 'chameleon'
  | 'leopard'
  | 'eagle'
  | 'rhinoceros'
  | 'crocodile'
  | 'wolf'
  | 'mole'
  | 'shark';

export type ActorVisualId = SpeciesId | 'wolf_pup';

export type HabitatType = 'Land' | 'Amphibious' | 'Aerial' | 'Subterranean' | 'Aquatic' | 'Summon';

export type BlastShape = 'Circle' | 'EllipseWide' | 'EllipseTall' | 'Directional';

export type ElementType = 'Explosive' | 'Fire' | 'Water' | 'Electric' | 'Kinetic' | 'Pierce';

export type WeaponSlot = 'Basic' | 'Special' | 'Ultimate';

export type GameMode = '1v1' | '2v2' | '3team' | 'ffa4';

export type DifficultyTier = 'easy' | 'normal' | 'tactical' | 'master';

export type MapId = 'emerald_cliff' | 'mangrove_isles' | 'highland_falls' | 'volcanic_springs';

export type WeatherType = 'Clear' | 'RainShower' | 'Gust' | 'HighTide' | 'LowTide';

export type ItemId = 'repair_kit' | 'double_shot' | 'power_up' | 'teleport' | 'wind_shift' | 'water_bomb';

export type MaterialCode = 0 | 1 | 2 | 3 | 4 | 5; // Empty=0, Soil=1, Rock=2, Moss=3, Mud=4, Bedrock=5

export interface WeaponDef {
  id: string;
  displayName: string;
  slot: WeaponSlot;
  damage: number;
  blastRadius: number;
  blastShape: BlastShape;
  element: ElementType;
  projectileSpeedScale: number;
  knockback: number;
  cooldownTurns: number;
  projectileCount: number;
  spreadDeg: number;
  requiresFullGauge: boolean;
}

export interface RobotDef {
  id: SpeciesId;
  displayName: string;
  role: string;
  habitat: HabitatType;
  maxHp: number;
  maxFuel: number;
  moveSpeed: number;
  fuelPerPx: number;
  minAimAngleDeg: number;
  maxAimAngleDeg: number;
  maxSlopeDeg: number;
  stepClimbHeight: number;
  slopeFuelPenalty: number;
  radius: number;
  maxLaunchSpeed: number;
  passiveSummary: string;
  roarEventName: string;
  roarIntervalSec: number;
  roarDurationSec: number;
  parameters: Record<string, number>;
  weapons: WeaponDef[];
}

export interface SpeciesMeta {
  id: ActorVisualId;
  name: string;
  koName: string;
  icon: string;
  habitat: HabitatType;
  color: string;
  accent: string;
  hp: number;
  fuel: number;
  slope: number;
  maxAim: number;
  roarText: string;
  roarKo: string;
  cycleHz: number;
  breathHz: number;
  roarSec: number;
  gimmickKo: string;
  specialLabelKo: string;
}

export interface AnimProfile {
  gaitType: string;
  strideLength: number;
  cycleHz: number;
  bodyBobPx: number;
  bodyPitchDeg: number;
  spineFlex: number;
  headBob: number;
  tailWave: number;
  wingFlap: number;
  neckSwing: number;
  roarIntervalSec: number;
  roarDurationSec: number;
  roarJawDeg: number;
  roarHeadTiltDeg: number;
  roarEventName: string;
  idleFidgets: string[];
  specialAnimTriggers: string[];
}

export interface ItemDef {
  id: ItemId;
  enumName: string;
  displayName: string;
  koName: string;
  description: string;
  icon: string;
  usesPerMatch: number;
  healRatio?: number;
  projectileCount?: number;
  damageMultiplier?: number;
  outgoingMultiplier?: number;
  durationTurns?: number;
  puddleHalfWidth?: number;
  extinguishRadius?: number;
  requiresTargetPos?: boolean;
}

export interface WaterBodyDef {
  id: string;
  minX: number;
  maxX: number;
  surfaceY: number;
}

export interface MapDef {
  mapId: MapId;
  displayName: string;
  koName: string;
  width: number;
  height: number;
  seed: number;
  baseWaterLevelY: number;
  tideAmplitude: number;
  abyssY: number;
  waterBodies: WaterBodyDef[];
  boulders: Array<{ id: string; x: number; y: number; radius: number }>;
  trees: Array<{ id: string; x: number; y: number; trunkHeight: number }>;
  bushes: Array<{ id: string; x: number; y: number; radius: number }>;
  spawnPoints: Array<{ x: number; y: number; teamHint: number }>;
}

export interface RigSpec {
  id: string;
  fullSize?: { w: number; h: number };
  parts?: {
    body?: { turretCutApplied?: boolean };
    turret?: {
      pivotInFull?: [number, number] | { x: number; y: number };
      pivotLocal?: [number, number] | { x: number; y: number };
      muzzleLocal?: [number, number] | { x: number; y: number };
      muzzleInFull?: [number, number] | { x: number; y: number };
    };
  };
  pivots?: Record<string, [number, number] | { x: number; y: number } | number | unknown>;
}

export interface RobotImageSet {
  full: HTMLImageElement | null;
  body: HTMLImageElement | null;
  turret: HTMLImageElement | null;
  head: HTMLImageElement | null;
  spec: RigSpec | null;
}

export interface GameAssets {
  robots: Partial<Record<ActorVisualId, RobotImageSet>>;
  robotDefs: Record<SpeciesId, RobotDef>;
  animProfiles: Partial<Record<ActorVisualId, AnimProfile>>;
  maps: Partial<Record<MapId, MapDef>>;
  dirtMound: HTMLImageElement | null;
  boulder: HTMLImageElement | null;
  tree: HTMLImageElement | null;
  bush: HTMLImageElement | null;
  icons: Record<string, HTMLImageElement | null>;
  loadedCount: number;
}

export interface PoseState {
  bobX: number;
  bobY: number;
  pitchDeg: number;
  scaleX: number;
  scaleY: number;
  spineShear: number;
  legSwing: number;
  legPhaseStyle: 'diag' | 'amble' | 'stomp' | 'waddle' | 'crawl' | 'swim' | 'flap' | 'dig';
  headTiltDeg: number;
  headOffX: number;
  headOffY: number;
  jawOpen: number;
  neckSway: number;
  tailWave: number;
  trunkSwing: number;
  earFlap: number;
  wingFlap: number;
  swimWaveAmp: number;
  eyeScanX: number;
  thrashDeg: number;
  roarEnv: number;
  roarT: number;
  blink01: number;
  stepEvent: boolean;
  stompImpact: number;
}

export interface ActorMotion {
  id: ActorVisualId;
  facing: 1 | -1;
  aimDeg: number;
  speedNorm: number;
  phase: number;
  lastHalfCycle: number;
  recoil: number;
  shellRetract: number;
  turtleDefense: boolean;
  burrowDepth: number;
  moleBurrowed: boolean;
  undergroundTurns: number;
  stealthAlpha: number;
  stealthed: boolean;
  airborne: boolean;
  crashing: boolean;
  crashAngle: number;
  jumping: boolean;
  breaching: boolean;
  inWater: boolean;
  vy: number;
  roarTimer: number;
  roarDuration: number;
  roarCooldown: number;
  blinkTimer: number;
  blinkCooldown: number;
  thrashTimer: number;
  hp: number;
  maxHp: number;
  bleedAlert: boolean;
  bleedTicks: number;
  showOverhead?: boolean;
  teamColor?: string;
  label?: string;
  isActive?: boolean;
  isPlayer?: boolean;
  pupAge?: number;
}

export interface StatusEffects {
  bleedTicks: number;
  bleedDamage: number;
  burnTicks: number;
  powerUpTurns: number;
  doubleShotActive: boolean;
  stealthed: boolean;
}

export interface CombatRobot extends ActorMotion {
  uid: string;
  speciesId: SpeciesId;
  name: string;
  koName: string;
  team: number;
  isAi: boolean;
  aiTier: DifficultyTier;
  x: number;
  y: number;
  vx: number;
  vy: number;
  radius: number;
  alive: boolean;
  grounded: boolean;
  fuel: number;
  maxFuel: number;
  prevPowerPct: number;
  specialCooldown: number;
  ultimateGauge: number; // 0..100
  selectedSlot: 'basic' | 'special' | 'ultimate';
  itemCharges: Record<ItemId, number>;
  status: StatusEffects;
  mustSurfaceThisTurn: boolean;
  ramCooldown: number;
  stepDistAccum: number;
  fallStartY: number | null;
  lastSafeX: number;
  lastSafeY: number;
  def: RobotDef;
  inBush: boolean;
  dryLandTurns: number;
  totalDamageDealt: number;
  kills: number;
  hiddenFromPlayer: boolean;
}

export interface WolfPupEntity extends ActorMotion {
  uid: string;
  ownerUid: string;
  team: number;
  x: number;
  y: number;
  vx: number;
  vy: number;
  radius: number;
  ageTurns: number;
  maxTurns: number;
  alive: boolean;
  walkRemaining: number;
  walkDir: 1 | -1;
}

export interface RollingBoulder {
  uid: string;
  x: number;
  y: number;
  vx: number;
  vy: number;
  radius: number;
  angle: number;
  active: boolean;
  inWater: boolean;
  lastHitTime: number;
}

export interface TreeProp {
  uid: string;
  x: number;
  y: number;
  trunkHeight: number;
  hp: number;
  maxHp: number;
  burning: boolean;
  fallen: boolean;
  fallAngle: number;
  fallDir: 1 | -1;
}

export interface BushProp {
  uid: string;
  x: number;
  y: number;
  radius: number;
  hp: number;
  burning: boolean;
  destroyed: boolean;
}

export interface ProjectileEntity {
  uid: string;
  ownerUid: string;
  ownerTeam: number;
  x: number;
  y: number;
  vx: number;
  vy: number;
  weapon: WeaponDef;
  damageMultiplier: number;
  isCrit: boolean;
  appliesBleed: boolean;
  bleedTicks: number;
  bleedDamage: number;
  trajectoryVisibleToAll: boolean;
  trail: Array<{ x: number; y: number }>;
  age: number;
  alive: boolean;
  isWaterBomb?: boolean;
}

export interface Particle {
  x: number;
  y: number;
  vx: number;
  vy: number;
  size: number;
  color: string;
  alpha: number;
  life: number;
  maxLife: number;
  gravity: number;
  kind: 'circle' | 'ring' | 'spark' | 'smoke' | 'droplet' | 'soil' | 'flame';
}

export interface FloatingText {
  x: number;
  y: number;
  vy: number;
  text: string;
  color: string;
  size: number;
  life: number;
  maxLife: number;
}

export interface TurnOrderPill {
  uid: string;
  speciesId: SpeciesId;
  koName: string;
  team: number;
  teamColor: string;
  hpPct: number;
  alive: boolean;
  isActive: boolean;
  isPlayer: boolean;
}

export interface HudSnapshot {
  phase: 'lobby' | 'playing' | 'paused' | 'victory' | 'defeat';
  turnNumber: number;
  turnTimer: number;
  maxTurnTimer: number;
  turnState: 'player_input' | 'ai_thinking' | 'resolving' | 'transition';
  wind: number;
  weather: WeatherType;
  nextWeather: WeatherType;
  waterLevelY: number;
  overviewMode: boolean;
  charging: boolean;
  powerPct: number;
  prevPowerPct: number;
  activeUnit: {
    uid: string;
    speciesId: SpeciesId;
    name: string;
    koName: string;
    team: number;
    isPlayer: boolean;
    hp: number;
    maxHp: number;
    fuel: number;
    maxFuel: number;
    aimDeg: number;
    facing: 1 | -1;
    minAim: number;
    maxAim: number;
    bleedAlert: boolean;
    bleedTicks: number;
    burnTicks: number;
    mustSurface: boolean;
    moleBurrowed: boolean;
    undergroundTurns: number;
    turtleDefense: boolean;
    airborne: boolean;
    stealthed: boolean;
    inWater: boolean;
    powerUpActive: boolean;
    doubleShotActive: boolean;
    specialCooldown: number;
    ultimateGauge: number;
    selectedSlot: 'basic' | 'special' | 'ultimate';
    specialLabelKo: string;
    contextEnabled: boolean;
    contextActive: boolean;
    canFire: boolean;
    itemCharges: Record<ItemId, number>;
    weapons: WeaponDef[];
  } | null;
  turnOrder: TurnOrderPill[];
  bannerText: string | null;
  bannerColor: string;
  playerRobotId: SpeciesId;
  resultSummary: MatchResultSummary | null;
}

export interface MatchResultSummary {
  won: boolean;
  winningTeam: number;
  turnsPlayed: number;
  durationSec: number;
  rankings: Array<{
    uid: string;
    speciesId: SpeciesId;
    koName: string;
    team: number;
    teamColor: string;
    isPlayer: boolean;
    alive: boolean;
    hp: number;
    maxHp: number;
    damageDealt: number;
    kills: number;
  }>;
}

export interface LobbyConfig {
  playerSpecies: SpeciesId;
  mode: GameMode;
  mapId: MapId;
  difficulty: DifficultyTier;
}

export interface ControlInputState {
  left: boolean;
  right: boolean;
  aimUp: boolean;
  aimDown: boolean;
  charging: boolean;
}
