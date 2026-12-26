/* Beast Cannon — 4-Tier Offline Tactical AI (Ballistic Wind Solver + Species Awareness) */

import type { DestructibleTerrain } from './terrain';
import type { CombatRobot, DifficultyTier, ItemId, WeaponDef } from './types';

export const GRAVITY = 460;
export const WIND_ACCEL_PER_UNIT = 24;

export interface AiPlan {
  moveDir: -1 | 0 | 1;
  moveTime: number;
  aimDeg: number;
  facing: 1 | -1;
  powerPct: number;
  weaponSlot: 'basic' | 'special' | 'ultimate';
  useItem: ItemId | null;
  triggerContext: boolean;
}

function getScatterForTier(tier: DifficultyTier): number {
  switch (tier) {
    case 'easy':
      return 12;
    case 'normal':
      return 6;
    case 'tactical':
      return 2.6;
    case 'master':
      return 0.7;
  }
}

export function chooseAiTarget(actor: CombatRobot, all: CombatRobot[]): CombatRobot | null {
  const enemies = all.filter((u) => {
    if (!u.alive || u.team === actor.team) return false;
    // Chameleon stealth hides it unless it's the only target left
    if (u.stealthed && u.speciesId === 'chameleon') return false;
    return true;
  });

  const pool = enemies.length > 0 ? enemies : all.filter((u) => u.alive && u.team !== actor.team);
  if (pool.length === 0) return null;

  // Prefer wounded or close targets
  pool.sort((a, b) => {
    const scoreA = a.hp * 0.45 + Math.hypot(a.x - actor.x, a.y - actor.y) * 0.55;
    const scoreB = b.hp * 0.45 + Math.hypot(b.x - actor.x, b.y - actor.y) * 0.55;
    return scoreA - scoreB;
  });
  return pool[0];
}

function simulateShotDist(
  startX: number,
  startY: number,
  vx: number,
  vy: number,
  wind: number,
  targetX: number,
  targetY: number,
  terrain: DestructibleTerrain
): number {
  let x = startX;
  let y = startY;
  let cvx = vx;
  let cvy = vy;
  const windAx = wind * WIND_ACCEL_PER_UNIT;
  const dt = 0.045;
  let bestDist = Infinity;

  for (let i = 0; i < 110; i++) {
    cvx += windAx * dt;
    cvy += GRAVITY * dt;
    x += cvx * dt;
    y += cvy * dt;

    const d = Math.hypot(x - targetX, y - targetY);
    if (d < bestDist) bestDist = d;

    if (x < -40 || x > terrain.width + 40 || y > terrain.height + 40) break;
    if (i > 2 && terrain.isSolid(x, y)) break;
  }
  return bestDist;
}

export function computeAiPlan(
  actor: CombatRobot,
  all: CombatRobot[],
  wind: number,
  terrain: DestructibleTerrain
): AiPlan {
  const target = chooseAiTarget(actor, all);
  const tier = actor.aiTier;
  const scatter = getScatterForTier(tier);

  if (!target) {
    return {
      moveDir: 0,
      moveTime: 0,
      aimDeg: 35,
      facing: 1,
      powerPct: 55,
      weaponSlot: 'basic',
      useItem: null,
      triggerContext: false,
    };
  }

  const dx = target.x - actor.x;
  const facing: 1 | -1 = dx >= 0 ? 1 : -1;
  const dist = Math.hypot(dx, target.y - actor.y);

  // Item decision
  let useItem: ItemId | null = null;
  if (actor.hp / actor.maxHp < 0.45 && actor.itemCharges.repair_kit > 0) {
    useItem = 'repair_kit';
  } else if (tier !== 'easy' && actor.itemCharges.power_up > 0 && dist < 820 && Math.random() < 0.35) {
    useItem = 'power_up';
  } else if (tier !== 'easy' && actor.itemCharges.double_shot > 0 && Math.random() < 0.25) {
    useItem = 'double_shot';
  } else if (
    tier !== 'easy' &&
    actor.speciesId === 'shark' &&
    !actor.inWater &&
    actor.itemCharges.water_bomb > 0
  ) {
    useItem = 'water_bomb';
  }

  // Species-specific tactical context action
  let triggerContext = false;
  if (actor.speciesId === 'mole') {
    if (actor.moleBurrowed && actor.undergroundTurns >= 2) {
      triggerContext = true; // Surface safely before suffocation!
    } else if (!actor.moleBurrowed && actor.hp / actor.maxHp < 0.65 && Math.random() < 0.55) {
      triggerContext = true;
    }
  } else if (actor.speciesId === 'turtle') {
    const lowHp = actor.hp / actor.maxHp < 0.55;
    if (lowHp && !actor.turtleDefense) triggerContext = true;
    if (!lowHp && actor.turtleDefense) triggerContext = true;
  } else if (actor.speciesId === 'crocodile' && dist <= 64) {
    triggerContext = true;
  } else if (actor.speciesId === 'eagle' && !actor.airborne && actor.inWater) {
    triggerContext = true;
  } else if (actor.speciesId === 'leopard' && actor.fuel >= 35 && dist > 200 && Math.random() < 0.25) {
    triggerContext = true;
  } else if (actor.speciesId === 'shark' && actor.inWater && Math.random() < 0.35) {
    triggerContext = true;
  } else if (actor.speciesId === 'rhinoceros' && dist < 130 && Math.abs(target.y - actor.y) < 55) {
    triggerContext = true;
  }

  // Movement choice
  let moveDir: -1 | 0 | 1 = 0;
  let moveTime = 0;
  if (actor.speciesId === 'shark' && !actor.inWater) {
    // Move toward nearest water body
    const nearestWater = terrain.waterBodies.reduce(
      (best, wb) => {
        const cx = (wb.minX + wb.maxX) * 0.5;
        const d = Math.abs(cx - actor.x);
        return d < best.d ? { cx, d } : best;
      },
      { cx: actor.x, d: Infinity }
    );
    if (nearestWater.d > 40) {
      moveDir = nearestWater.cx > actor.x ? 1 : -1;
      moveTime = 0.85;
    }
  } else if (actor.speciesId !== 'chameleon' || Math.random() < 0.25) {
    // Small repositioning for non-stealth units
    if (dist > 950) {
      moveDir = facing;
      moveTime = 0.65;
    } else if (dist < 110 && actor.speciesId !== 'crocodile' && actor.speciesId !== 'rhinoceros') {
      moveDir = facing === 1 ? -1 : 1;
      moveTime = 0.45;
    } else if (Math.random() < 0.55) {
      moveDir = Math.random() < 0.5 ? 1 : -1;
      moveTime = 0.25 + Math.random() * 0.35;
    }
  }

  // Weapon selection
  let weaponSlot: 'basic' | 'special' | 'ultimate' = 'basic';
  if (actor.ultimateGauge >= 100) weaponSlot = 'ultimate';
  else if (actor.specialCooldown <= 0 && (tier !== 'easy' || Math.random() < 0.5)) {
    weaponSlot = 'special';
  }
  const weapon: WeaponDef =
    weaponSlot === 'ultimate'
      ? actor.def.weapons[2]
      : weaponSlot === 'special'
        ? actor.def.weapons[1]
        : actor.def.weapons[0];

  // Numerical ballistic search across elevation angles & powers
  const minA = Math.max(10, actor.def.minAimAngleDeg);
  const maxA = Math.min(82, actor.def.maxAimAngleDeg);
  const startX = actor.x + facing * 18;
  const startY = actor.y - 42;
  const baseMaxSpeed = actor.def.maxLaunchSpeed * (weapon?.projectileSpeedScale ?? 1);

  let bestAngle = 42;
  let bestPower = 62;
  let bestErr = Infinity;

  const angleStep = tier === 'master' ? 5 : tier === 'tactical' ? 7 : 10;
  const powerStep = tier === 'master' ? 5 : tier === 'tactical' ? 7 : 10;

  for (let ang = minA; ang <= maxA; ang += angleStep) {
    const rad = (ang * Math.PI) / 180;
    for (let pwr = 25; pwr <= 100; pwr += powerStep) {
      const spd = baseMaxSpeed * (0.28 + 0.72 * (pwr / 100));
      const vx = facing * Math.cos(rad) * spd;
      const vy = -Math.sin(rad) * spd;
      const err = simulateShotDist(startX, startY, vx, vy, wind, target.x, target.y - 26, terrain);
      if (err < bestErr) {
        bestErr = err;
        bestAngle = ang;
        bestPower = pwr;
      }
    }
  }

  // Apply tier inaccuracy
  const aimDeg = Math.max(
    actor.def.minAimAngleDeg,
    Math.min(actor.def.maxAimAngleDeg, bestAngle + (Math.random() * 2 - 1) * scatter * 0.8)
  );
  const powerPct = Math.max(20, Math.min(100, bestPower + (Math.random() * 2 - 1) * scatter));

  return {
    moveDir,
    moveTime,
    aimDeg,
    facing,
    powerPct,
    weaponSlot,
    useItem,
    triggerContext,
  };
}
