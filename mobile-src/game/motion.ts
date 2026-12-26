/* Beast Cannon — Biomechanical Procedural Motion, Roar & Sprite Articulation Engine
 * Ported & upgraded from preview/motion_engine.js to strict TypeScript.
 * STRICTLY BLOODLESS (zero red blood particles/sprites/stains).
 */

import { SPECIES_META } from './data';
import type { ActorMotion, GameAssets, PoseState } from './types';

function clamp(v: number, lo: number, hi: number): number {
  return v < lo ? lo : v > hi ? hi : v;
}

function lerp(a: number, b: number, t: number): number {
  return a + (b - a) * t;
}

function smoothstep(t: number): number {
  const c = clamp(t, 0, 1);
  return c * c * (3 - 2 * c);
}

const DEFAULT_TURRET_PIVOT = { x: 0.48, y: 0.34 };
const DEFAULT_TURRET_LOCAL = { x: 0.25, y: 0.6 };

function normPt(p: unknown, fallback: { x: number; y: number }): { x: number; y: number } {
  if (Array.isArray(p) && p.length >= 2) {
    return { x: Number(p[0]), y: Number(p[1]) };
  }
  if (p && typeof p === 'object' && 'x' in p && 'y' in p) {
    const obj = p as { x: number; y: number };
    if (typeof obj.x === 'number' && typeof obj.y === 'number') {
      return { x: obj.x, y: obj.y };
    }
  }
  return fallback;
}

export function createActorMotion(id: ActorMotion['id'], hp = 1000): ActorMotion {
  const m = SPECIES_META[id];
  return {
    id,
    facing: 1,
    aimDeg: 28,
    speedNorm: 0,
    phase: Math.random() * Math.PI * 2,
    lastHalfCycle: -1,
    recoil: 0,
    shellRetract: 0,
    turtleDefense: false,
    burrowDepth: 0,
    moleBurrowed: false,
    undergroundTurns: 0,
    stealthAlpha: 1,
    stealthed: false,
    airborne: id === 'eagle',
    crashing: false,
    crashAngle: 0,
    jumping: false,
    breaching: false,
    inWater: false,
    vy: 0,
    roarTimer: 0,
    roarDuration: m.roarSec,
    roarCooldown: 4 + Math.random() * 5,
    blinkTimer: 0,
    blinkCooldown: 2 + Math.random() * 3,
    thrashTimer: 0,
    hp,
    maxHp: hp,
    bleedAlert: false,
    bleedTicks: 0,
    showOverhead: true,
  };
}

export function triggerRoar(actor: ActorMotion, durationOverride?: number): void {
  const m = SPECIES_META[actor.id];
  actor.roarDuration = durationOverride ?? m.roarSec;
  actor.roarTimer = actor.roarDuration;
  actor.roarCooldown = 7 + Math.random() * 6;
}

export function evaluatePose(actor: ActorMotion, dt: number, clock: number, assets?: GameAssets): PoseState {
  const m = SPECIES_META[actor.id];
  const anim = assets?.animProfiles[actor.id];
  const baseHz = Number(anim?.cycleHz) || m.cycleHz;
  const isSwimming = actor.id === 'shark' || actor.inWater;
  const rate =
    actor.id === 'eagle' && actor.airborne
      ? 1.0
      : isSwimming
        ? 0.65 + actor.speedNorm * 0.78
        : lerp(0.16, 1.0, actor.speedNorm);

  actor.phase += dt * baseHz * rate * Math.PI * 2;
  actor.shellRetract = lerp(actor.shellRetract, actor.turtleDefense ? 1 : 0, clamp(dt * 5.2, 0, 1));
  actor.burrowDepth = lerp(actor.burrowDepth, actor.moleBurrowed ? 1 : 0, clamp(dt * 4.5, 0, 1));
  actor.stealthAlpha = lerp(actor.stealthAlpha, actor.stealthed ? 0.34 : 1.0, clamp(dt * 6, 0, 1));
  actor.recoil = Math.max(0, actor.recoil - dt * 2.5);
  actor.thrashTimer = Math.max(0, actor.thrashTimer - dt);

  // Periodic blink
  actor.blinkCooldown -= dt;
  if (actor.blinkCooldown <= 0) {
    actor.blinkTimer = 0.14;
    actor.blinkCooldown = 2.6 + Math.random() * 3.4;
  }
  const blink01 =
    actor.blinkTimer > 0 ? Math.sin(clamp(1 - actor.blinkTimer / 0.14, 0, 1) * Math.PI) : 0;
  actor.blinkTimer = Math.max(0, actor.blinkTimer - dt);

  const halfCycle = Math.floor(actor.phase / Math.PI);
  const stepEvent = (actor.speedNorm > 0.15 || actor.moleBurrowed) && halfCycle !== actor.lastHalfCycle;
  if (stepEvent) actor.lastHalfCycle = halfCycle;

  let roarEnv = 0;
  let roarT = 0;
  if (actor.roarTimer > 0) {
    actor.roarTimer = Math.max(0, actor.roarTimer - dt);
    roarT = 1 - actor.roarTimer / Math.max(0.1, actor.roarDuration);
    roarEnv =
      roarT < 0.18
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

  const pose: PoseState = {
    bobX: 0,
    bobY: breath * 1.4,
    pitchDeg: 0,
    scaleX: 1,
    scaleY: 1 + breath * 0.015,
    spineShear: 0,
    legSwing: 0,
    legPhaseStyle: 'diag',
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
    stompImpact: 0,
  };

  switch (actor.id) {
    case 'lion':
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
    case 'giraffe':
      pose.legPhaseStyle = 'amble';
      pose.bobY -= Math.abs(s) * 3.6 * mv;
      pose.pitchDeg = s * 2.2 * mv;
      pose.neckSway = -s * 0.11 * mv + Math.sin(clock * 1.15) * 0.03;
      pose.headOffX = s * 3.5 * mv;
      pose.headTiltDeg = s * 3.0 * mv - 12 * roarEnv;
      pose.tailWave = Math.sin(clock * 3.1) * 0.09;
      pose.legSwing = s * 0.2 * mv;
      pose.jawOpen = roarEnv * 0.5;
      break;
    case 'elephant': {
      pose.legPhaseStyle = 'stomp';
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
    case 'turtle': {
      pose.legPhaseStyle = 'waddle';
      const open = 1 - actor.shellRetract;
      pose.bobX = s * 1.2 * mv * open;
      pose.bobY -= Math.abs(s2) * 1.8 * mv * open;
      pose.pitchDeg = s * 3.4 * mv * open;
      pose.headOffX = -actor.shellRetract * 14;
      pose.headOffY = actor.shellRetract * 4;
      pose.scaleX = 1 + actor.shellRetract * 0.06;
      pose.scaleY = 1 - actor.shellRetract * 0.08 + 0.04 * roarEnv;
      pose.legSwing = s * 0.09 * mv * open;
      pose.headTiltDeg = -6 * roarEnv;
      break;
    }
    case 'chameleon': {
      pose.legPhaseStyle = 'waddle';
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
    case 'leopard':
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
    case 'eagle':
      pose.legPhaseStyle = 'flap';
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
        pose.bobY -= actor.airborne ? Math.cos(actor.phase * 1.35) * 7 : Math.abs(s) * 2.5 * mv;
        pose.pitchDeg = actor.airborne ? Math.sin(actor.phase * 1.35 - 0.5) * 6.5 : 0;
        pose.headTiltDeg = -20 * roarEnv;
        pose.jawOpen = roarEnv;
        pose.scaleX = 1 + 0.05 * roarEnv;
        pose.scaleY = 1 + 0.06 * roarEnv;
      }
      break;
    case 'rhinoceros': {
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
    case 'crocodile':
      pose.legPhaseStyle = 'crawl';
      pose.thrashDeg = actor.thrashTimer > 0 ? Math.sin(clock * 38) * 22 : 0;
      pose.bobX = s * 1.5 * mv;
      pose.bobY -= Math.abs(s) * 1.5 * mv;
      pose.pitchDeg = pose.thrashDeg * 0.35;
      pose.spineShear = s * (0.045 + 0.06 * mv);
      pose.swimWaveAmp = 3.5 + 5.5 * mv;
      pose.tailWave = s * (0.14 + 0.18 * mv);
      pose.legSwing = s * 0.13 * mv;
      pose.jawOpen =
        actor.roarTimer <= 0 ? 0 : roarT < 0.4 ? roarT / 0.4 : Math.max(0, 1 - (roarT - 0.4) * 5.5);
      pose.headTiltDeg = pose.thrashDeg * 0.5 - 10 * pose.jawOpen;
      break;
    case 'wolf':
      pose.bobY -= Math.abs(s2) * 4.2 * mv;
      pose.pitchDeg = c * 3.2 * mv;
      pose.tailWave = Math.sin(actor.phase * 0.9 - 0.7) * (0.12 + 0.13 * mv);
      pose.legSwing = s * 0.18 * mv;
      pose.headTiltDeg = -c * 1.8 * mv - 32 * roarEnv;
      pose.jawOpen = roarEnv * 0.95;
      pose.scaleX = 1 + 0.05 * roarEnv;
      pose.scaleY = 1 + 0.07 * roarEnv;
      break;
    case 'wolf_pup':
      pose.bobY -= Math.abs(s) * (3.5 + 4.5 * mv);
      pose.pitchDeg = c * 6.5 * (0.4 + 0.6 * mv);
      pose.tailWave = Math.sin(actor.phase * 1.8) * 0.2;
      pose.legSwing = s * 0.22 * mv;
      pose.headTiltDeg = -14 * roarEnv;
      pose.jawOpen = roarEnv * 0.8;
      break;
    case 'mole': {
      pose.legPhaseStyle = 'dig';
      const scrabble = Math.sin(actor.phase * 1.9);
      pose.bobX = scrabble * 1.8 * (mv + actor.burrowDepth * 0.6);
      pose.bobY -= Math.abs(s2) * 2.4 * mv - actor.burrowDepth * 16;
      pose.pitchDeg = s * 3.5 * (mv + actor.burrowDepth * 0.4);
      pose.legSwing = scrabble * 0.22 * (0.25 + 0.75 * mv + actor.burrowDepth * 0.45);
      pose.headTiltDeg = -9 * Math.abs(Math.sin(roarT * 14)) * roarEnv;
      pose.jawOpen = Math.abs(Math.sin(roarT * 14)) * roarEnv * 0.6;
      break;
    }
    case 'shark':
      pose.legPhaseStyle = 'swim';
      if (actor.breaching) {
        const vyN = clamp(actor.vy / 380, -1, 1);
        pose.pitchDeg = -vyN * 42;
        pose.swimWaveAmp = 9;
        pose.scaleX = 1.12;
        pose.scaleY = 0.9;
      } else {
        pose.bobY += Math.sin(actor.phase * 0.8) * 4.0;
        pose.pitchDeg = Math.cos(actor.phase * 0.8) * 4.5;
        pose.swimWaveAmp = 5.5 + 4.0 * mv;
        pose.tailWave = Math.sin(actor.phase * 1.25) * 0.18;
        pose.jawOpen =
          actor.roarTimer <= 0 ? 0 : roarT < 0.4 ? roarT / 0.4 : Math.max(0, 1 - (roarT - 0.4) * 5.5);
      }
      break;
  }

  return pose;
}

function drawArticulatedSprite(
  ctx: CanvasRenderingContext2D,
  img: HTMLImageElement,
  drawW: number,
  drawH: number,
  actor: ActorMotion,
  pose: PoseState
): void {
  const id = actor.id;
  const ox = -drawW * 0.5;
  const oy = -drawH;

  if (id === 'shark' || id === 'crocodile') {
    const slices = 16;
    const sw = img.width / slices;
    const dw = drawW / slices;
    for (let i = 0; i < slices; i++) {
      const u = i / (slices - 1);
      const tailBias = Math.pow(1 - u, 1.4);
      const waveY =
        Math.sin(actor.phase * 1.35 - u * 4.2) * pose.swimWaveAmp * (0.2 + 0.85 * tailBias);
      const snoutLift =
        id === 'shark' && u > 0.72 && pose.jawOpen > 0 ? -pose.jawOpen * (u - 0.72) * 24 : 0;
      ctx.drawImage(
        img,
        i * sw,
        0,
        sw,
        img.height,
        ox + i * dw,
        oy + waveY + snoutLift,
        dw + 0.7,
        drawH
      );
    }
    return;
  }

  if (id === 'eagle') {
    const slices = 14;
    const sw = img.width / slices;
    const dw = drawW / slices;
    for (let i = 0; i < slices; i++) {
      const u = i / (slices - 1);
      const dist = Math.abs(u - 0.5) * 2;
      const flapY = Math.pow(dist, 1.35) * pose.wingFlap * drawH * 0.85;
      const flapScale = 1 - Math.abs(pose.wingFlap) * dist * 0.22;
      const dy = oy + drawH * 0.5 * (1 - flapScale) + flapY;
      ctx.drawImage(
        img,
        i * sw,
        0,
        sw,
        img.height,
        ox + i * dw,
        dy,
        dw + 0.7,
        drawH * flapScale
      );
    }
    return;
  }

  if (id === 'giraffe') {
    const legY = 0.62;
    const neckY = 0.38;
    ctx.save();
    ctx.transform(1, 0, pose.legSwing, 1, 0, 0);
    ctx.drawImage(
      img,
      0,
      img.height * legY,
      img.width,
      img.height * (1 - legY),
      ox,
      oy + drawH * legY,
      drawW,
      drawH * (1 - legY)
    );
    ctx.restore();

    ctx.drawImage(
      img,
      0,
      img.height * neckY,
      img.width,
      img.height * (legY - neckY),
      ox,
      oy + drawH * neckY,
      drawW,
      drawH * (legY - neckY) + 1
    );

    ctx.save();
    ctx.translate(ox + drawW * 0.62, oy + drawH * neckY);
    ctx.rotate(pose.neckSway + ((pose.headTiltDeg * Math.PI) / 180) * 0.45);
    ctx.drawImage(
      img,
      0,
      0,
      img.width,
      img.height * neckY + 2,
      -drawW * 0.62,
      -drawH * neckY,
      drawW,
      drawH * neckY + 2
    );
    ctx.restore();
    return;
  }

  const legSplit =
    id === 'elephant' ? 0.66 : id === 'turtle' ? 0.72 : id === 'mole' ? 0.68 : 0.64;
  const legs = 4;
  const lsw = img.width / legs;
  const ldw = drawW / legs;
  for (let i = 0; i < legs; i++) {
    const phaseSign = i === 0 || i === 3 ? 1 : -1;
    const denom = Math.sin(actor.phase);
    const swing =
      pose.legSwing *
      (pose.legPhaseStyle === 'stomp'
        ? (Math.sin(actor.phase + i * Math.PI * 0.5) / (Math.abs(denom) < 0.15 ? 0.15 : denom)) *
          0.36
        : phaseSign);
    const lift = Math.max(0, Math.sin(actor.phase + (i % 2) * Math.PI)) * (actor.speedNorm * 3.8);
    ctx.save();
    const pivotX = ox + (i + 0.5) * ldw;
    const pivotY = oy + drawH * legSplit;
    ctx.translate(pivotX, pivotY - lift * 0.5);
    ctx.transform(1, 0, clamp(swing, -0.25, 0.25), 1, 0, 0);
    ctx.drawImage(
      img,
      i * lsw,
      img.height * legSplit,
      lsw,
      img.height * (1 - legSplit),
      -ldw * 0.5,
      0,
      ldw + 0.8,
      drawH * (1 - legSplit)
    );
    ctx.restore();
  }

  const headCut = id === 'wolf' ? 0.62 : id === 'lion' ? 0.6 : id === 'elephant' ? 0.56 : 0.68;
  ctx.save();
  ctx.transform(1, 0, pose.spineShear, 1, 0, 0);
  ctx.drawImage(
    img,
    0,
    0,
    img.width * headCut,
    img.height * (legSplit + 0.03),
    ox,
    oy,
    drawW * headCut + 1,
    drawH * (legSplit + 0.03)
  );
  ctx.restore();

  ctx.save();
  const hpX = ox + drawW * headCut + pose.headOffX;
  const hpY =
    oy + drawH * (id === 'wolf' ? 0.36 : id === 'elephant' ? 0.44 : 0.38) + pose.headOffY;
  ctx.translate(hpX, hpY);
  const tiltRad =
    ((pose.headTiltDeg || 0) * Math.PI) / 180 +
    (id === 'elephant' ? pose.trunkSwing * 0.28 : 0);
  ctx.rotate(tiltRad);
  ctx.scale(1 + pose.jawOpen * 0.05, 1 + pose.jawOpen * 0.14);
  ctx.drawImage(
    img,
    img.width * headCut,
    0,
    img.width * (1 - headCut),
    img.height * (legSplit + 0.04),
    -1,
    -(hpY - oy),
    drawW * (1 - headCut) + 1,
    drawH * (legSplit + 0.04)
  );
  ctx.restore();
}

function drawFallbackSilhouette(
  ctx: CanvasRenderingContext2D,
  actor: ActorMotion,
  pose: PoseState,
  w: number,
  h: number
): void {
  const m = SPECIES_META[actor.id];
  ctx.save();
  const r = Math.min(w, h) * 0.28;

  ctx.fillStyle = '#2b3846';
  const legH = actor.id === 'giraffe' ? h * 0.42 : h * 0.26;
  const legOffsets = actor.id === 'shark' ? [] : [-0.28, -0.1, 0.12, 0.28];
  for (let i = 0; i < legOffsets.length; i++) {
    const lx = w * legOffsets[i];
    const swing = (i % 2 === 0 ? 1 : -1) * pose.legSwing * legH * 1.4;
    ctx.beginPath();
    ctx.roundRect(lx - 6 + swing * 0.4, -legH, 12, legH, 5);
    ctx.fill();
    ctx.strokeStyle = '#111a24';
    ctx.lineWidth = 2;
    ctx.stroke();
  }

  ctx.fillStyle = m.color;
  ctx.strokeStyle = '#141d26';
  ctx.lineWidth = 2.5;
  ctx.beginPath();
  if (actor.id === 'shark') {
    ctx.ellipse(0, -h * 0.48, w * 0.42, h * 0.2, 0, 0, Math.PI * 2);
  } else if (actor.id === 'turtle') {
    ctx.arc(0, -h * 0.34, w * 0.34, Math.PI, 0);
    ctx.closePath();
  } else {
    ctx.ellipse(0, -legH - h * 0.18, w * 0.34, h * 0.22, 0, 0, Math.PI * 2);
  }
  ctx.fill();
  ctx.stroke();

  ctx.fillStyle = m.accent;
  ctx.beginPath();
  ctx.ellipse(-w * 0.04, -legH - h * 0.23, w * 0.2, h * 0.09, 0, 0, Math.PI * 2);
  ctx.fill();

  ctx.save();
  ctx.translate(
    w * 0.26 + pose.headOffX,
    -legH - h * (actor.id === 'giraffe' ? 0.56 : 0.24) + pose.headOffY
  );
  ctx.rotate((pose.headTiltDeg * Math.PI) / 180);
  ctx.fillStyle = m.color;
  ctx.beginPath();
  ctx.ellipse(6, 0, r * 0.88, r * 0.7, 0, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();
  ctx.fillStyle = actor.id === 'wolf' || actor.id === 'wolf_pup' ? '#4ae2ff' : '#fff';
  ctx.beginPath();
  ctx.arc(11 + pose.eyeScanX * 2, -3, 4, 0, Math.PI * 2);
  ctx.fill();
  ctx.fillStyle = '#111';
  ctx.beginPath();
  ctx.arc(12 + pose.eyeScanX * 2.5, -3, pose.blink01 > 0.5 ? 0.5 : 2, 0, Math.PI * 2);
  ctx.fill();
  ctx.restore();

  ctx.save();
  ctx.translate(0, -legH - h * 0.34);
  ctx.rotate((-actor.aimDeg * Math.PI) / 180);
  ctx.fillStyle = '#3e5163';
  ctx.strokeStyle = '#111a24';
  ctx.lineWidth = 2;
  ctx.beginPath();
  ctx.roundRect(-5 - actor.recoil * 12, -6, w * 0.3, 12, 4);
  ctx.fill();
  ctx.stroke();
  ctx.restore();

  ctx.restore();
}

export function getMuzzleWorldPos(
  actor: ActorMotion,
  x: number,
  y: number,
  assets: GameAssets,
  targetHeight: number
): { x: number; y: number } {
  const imgSet = assets.robots[actor.id];
  const spec = imgSet?.spec;
  const rad = (actor.aimDeg * Math.PI) / 180;
  const useSplitTurret = !!(
    actor.id !== 'wolf_pup' &&
    imgSet?.turret &&
    imgSet?.body &&
    spec?.parts?.body?.turretCutApplied
  );

  if (useSplitTurret && imgSet?.body && imgSet?.turret && spec?.parts?.turret) {
    const img = imgSet.body;
    const drawW = targetHeight * (img.width / Math.max(1, img.height));
    const drawH = targetHeight;
    const fullW = spec.fullSize?.w || img.width;
    const fullH = spec.fullSize?.h || img.height;
    const scale = drawW / Math.max(1, fullW);
    const tpFull = normPt(spec.parts.turret.pivotInFull, DEFAULT_TURRET_PIVOT);
    const px = -drawW * 0.5 + tpFull.x * fullW * scale;
    const py = -drawH + tpFull.y * fullH * scale;
    const barrelLen = Math.max(24, imgSet.turret.width * scale * 0.72);
    return {
      x: x + actor.facing * (px + Math.cos(rad) * barrelLen),
      y: y + py - Math.sin(rad) * barrelLen,
    };
  }

  return {
    x: x + actor.facing * (Math.cos(rad) * (targetHeight * 0.5)),
    y: y - targetHeight * 0.6 - Math.sin(rad) * (targetHeight * 0.45),
  };
}

export function renderActor(
  ctx: CanvasRenderingContext2D,
  actor: ActorMotion,
  assets: GameAssets,
  pose: PoseState,
  x: number,
  y: number,
  targetHeight: number,
  clock: number,
  options?: { hidden?: boolean; showCallout?: boolean }
): void {
  if (options?.hidden) return;
  const imgSet = assets.robots[actor.id];
  const spec = imgSet?.spec ?? null;
  const useSplitTurret = !!(
    actor.id !== 'wolf_pup' &&
    imgSet?.turret &&
    imgSet?.body &&
    spec?.parts?.body?.turretCutApplied
  );
  const img = useSplitTurret ? imgSet?.body ?? null : imgSet?.full ?? imgSet?.body ?? null;

  ctx.save();
  ctx.translate(x, y);

  // Active turn pulsing indicator ring underneath feet
  if (actor.isActive) {
    const pulse = 0.5 + 0.5 * Math.sin(clock * 6);
    ctx.save();
    ctx.strokeStyle = actor.teamColor || '#ffd966';
    ctx.globalAlpha = 0.6 + 0.35 * pulse;
    ctx.lineWidth = 3;
    ctx.beginPath();
    ctx.ellipse(0, 2, targetHeight * 0.52 + pulse * 5, 10 + pulse * 2, 0, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();
  }

  // Ground contact shadow
  if (actor.id !== 'eagle' || !actor.airborne) {
    const shW =
      targetHeight * (actor.id === 'elephant' ? 0.66 : actor.id === 'shark' ? 0.58 : 0.46);
    ctx.fillStyle = 'rgba(8, 16, 24, 0.34)';
    ctx.beginPath();
    ctx.ellipse(0, 3, shW, 7, 0, 0, Math.PI * 2);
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
    drawW = targetHeight * (img.width / Math.max(1, img.height));
    drawH = targetHeight;
    drawArticulatedSprite(ctx, img, drawW, drawH, actor, pose);

    if (useSplitTurret && imgSet?.turret && spec?.parts?.turret) {
      const tpFull = normPt(
        spec.parts.turret.pivotInFull,
        normPt(spec.pivots?.turretPivot, DEFAULT_TURRET_PIVOT)
      );
      const tpLocal = normPt(spec.parts.turret.pivotLocal, DEFAULT_TURRET_LOCAL);
      const fullW = spec.fullSize?.w || img.width;
      const fullH = spec.fullSize?.h || img.height;
      const scale = drawW / Math.max(1, fullW);
      const tw = imgSet.turret.width * scale;
      const th = imgSet.turret.height * scale;
      ctx.save();
      ctx.translate(-drawW * 0.5 + tpFull.x * fullW * scale, -drawH + tpFull.y * fullH * scale);
      ctx.rotate((-(actor.aimDeg - 22) * Math.PI) / 180);
      ctx.translate(-actor.recoil * 10, 0);
      ctx.drawImage(imgSet.turret, -tpLocal.x * tw, -tpLocal.y * th, tw, th);
      ctx.restore();
    }
  } else {
    drawFallbackSilhouette(ctx, actor, pose, drawW, drawH);
  }

  // Turtle Defense hexagonal brass shield
  if (actor.id === 'turtle' && actor.shellRetract > 0.15) {
    ctx.save();
    ctx.globalAlpha = actor.shellRetract * 0.48;
    ctx.strokeStyle = '#f2c96b';
    ctx.fillStyle = 'rgba(242, 201, 107, 0.16)';
    ctx.lineWidth = 2.8;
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
    ctx.strokeStyle = '#5fffe0';
    ctx.setLineDash([5, 5]);
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.ellipse(0, -drawH * 0.5, drawW * 0.46, drawH * 0.5, 0, 0, Math.PI * 2);
    ctx.stroke();
    ctx.restore();
  }

  // Mole dirt mound overlay
  if (actor.id === 'mole' && actor.burrowDepth > 0.05) {
    ctx.save();
    ctx.globalAlpha = 1;
    const moundImg = assets.dirtMound;
    const mw = drawW * 1.12;
    const mh = mw * 0.4;
    const bubble = Math.sin(clock * 14) * 2.2 * actor.speedNorm;
    if (moundImg) {
      ctx.drawImage(moundImg, -mw * 0.5, -mh * 0.62 - actor.burrowDepth * 5 + bubble, mw, mh);
    } else {
      ctx.fillStyle = '#6e492c';
      ctx.strokeStyle = '#2b1b10';
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.ellipse(0, 2 - actor.burrowDepth * 6 + bubble, mw * 0.45, mh * 0.52, 0, Math.PI, 0);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
    }
    ctx.restore();
  }

  // Acoustic roar/howl/trumpet shockwave arcs
  if (pose.roarEnv > 0.05) {
    ctx.save();
    ctx.globalAlpha = pose.roarEnv * 0.85;
    ctx.strokeStyle = actor.id === 'wolf' ? '#66e8ff' : '#ffd66b';
    ctx.lineWidth = 2.8;
    const rx = drawW * 0.34;
    const ry = -drawH * (actor.id === 'giraffe' ? 0.82 : 0.62);
    const wave = (clock * 3.2) % 1;
    ctx.beginPath();
    ctx.arc(rx, ry, 10 + wave * 32, -0.8, 0.8);
    ctx.stroke();
    ctx.beginPath();
    ctx.arc(rx, ry, 4 + wave * 18, -0.7, 0.7);
    ctx.stroke();
    ctx.restore();
  }

  ctx.restore();

  // Overhead compact HP bar + STRICTLY BLOODLESS BleedAlert badge
  const topY = y - targetHeight - 16;
  if (actor.showOverhead !== false) {
    const bw = actor.id === 'wolf_pup' ? 38 : 58;
    const hpRatio = clamp(actor.hp / Math.max(1, actor.maxHp), 0, 1);

    if (actor.label) {
      ctx.save();
      ctx.font = '800 10px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.lineWidth = 3;
      ctx.strokeStyle = 'rgba(0,0,0,0.85)';
      ctx.strokeText(actor.label, x, topY - 4);
      ctx.fillStyle = actor.isPlayer ? '#ffe599' : actor.teamColor || '#eef4f8';
      ctx.fillText(actor.label, x, topY - 4);
      ctx.restore();
    }

    ctx.fillStyle = 'rgba(8, 16, 24, 0.82)';
    ctx.beginPath();
    ctx.roundRect(x - bw * 0.5, topY, bw, 7.5, 3.5);
    ctx.fill();
    ctx.fillStyle = actor.bleedAlert ? '#f5a623' : actor.teamColor || '#4cd964';
    ctx.beginPath();
    ctx.roundRect(x - bw * 0.5 + 1, topY + 1, Math.max(0, (bw - 2) * hpRatio), 5.5, 2.5);
    ctx.fill();

    // WolfPup age badge
    if (actor.id === 'wolf_pup' && typeof actor.pupAge === 'number') {
      ctx.save();
      ctx.fillStyle = '#50d8ff';
      ctx.font = '900 9px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.fillText(`${5 - actor.pupAge}T`, x, topY - 4);
      ctx.restore();
    }

    // BLOODLESS BleedAlert: amber/brass pulsing ring & '!' badge — ZERO red blood!
    if (actor.bleedAlert) {
      const pulse = 0.5 + 0.5 * Math.sin(clock * 9);
      const bx = x + bw * 0.5 + 12;
      const by = topY + 3.5;
      ctx.save();
      ctx.strokeStyle = `rgba(255, 206, 75, ${0.45 + 0.5 * pulse})`;
      ctx.lineWidth = 2;
      ctx.beginPath();
      ctx.arc(bx, by, 7.5 + pulse * 3.5, 0, Math.PI * 2);
      ctx.stroke();
      ctx.fillStyle = '#ffbe3b';
      ctx.beginPath();
      ctx.arc(bx, by, 6, 0, Math.PI * 2);
      ctx.fill();
      ctx.fillStyle = '#2b1903';
      ctx.font = 'bold 9px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.textBaseline = 'middle';
      ctx.fillText('!', bx, by + 0.5);
      ctx.restore();
    }

    if (actor.id === 'mole' && actor.undergroundTurns >= 3 && actor.moleBurrowed) {
      ctx.save();
      ctx.fillStyle = '#ffae42';
      ctx.strokeStyle = '#1f1202';
      ctx.lineWidth = 3;
      ctx.font = '900 10px system-ui, sans-serif';
      ctx.textAlign = 'center';
      ctx.strokeText('▲ SURFACE!', x, topY - 14);
      ctx.fillText('▲ SURFACE!', x, topY - 14);
      ctx.restore();
    }
  }

  // Roar callout text pop
  if (options?.showCallout !== false && pose.roarEnv > 0.16) {
    const m = SPECIES_META[actor.id];
    ctx.save();
    ctx.globalAlpha = pose.roarEnv;
    ctx.font = '900 14px system-ui, sans-serif';
    ctx.textAlign = 'center';
    ctx.lineWidth = 4;
    ctx.strokeStyle = '#1a1204';
    const tx = x + actor.facing * 24;
    const ty = topY - 16 - (1 - pose.roarEnv) * 8;
    ctx.strokeText(m.roarText, tx, ty);
    ctx.fillStyle = actor.id === 'wolf' || actor.id === 'wolf_pup' ? '#7aeaff' : '#ffe07d';
    ctx.fillText(m.roarText, tx, ty);
    ctx.restore();
  }
}
