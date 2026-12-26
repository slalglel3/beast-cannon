/* Beast Cannon — Eco-Mecha Canvas HUD Drawers
 * 1. Brass Gear D-Pad Wheel (rotates with walk input)
 * 2. Curved 0% - 50% - 100% Arc Power Gauge (orange live needle + green prev-shot marker)
 * 3. Dual-Chamber Glass Orb (VERTICAL brass divider: Left HP | Right FUEL)
 *    STRICTLY BLOODLESS BleedAlert: amber/brass pulsing rim & leak shimmer, ZERO red blood!
 */

export function drawGearWheel(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  angleRad: number
): void {
  ctx.clearRect(0, 0, w, h);
  const cx = w * 0.5;
  const cy = h * 0.5;
  const outerR = Math.min(w, h) * 0.47;
  const innerR = outerR * 0.84;
  const teeth = 14;

  ctx.save();
  ctx.translate(cx, cy);
  ctx.rotate(angleRad);

  // Outer brass gear teeth
  ctx.beginPath();
  for (let i = 0; i < teeth; i++) {
    const a0 = (i / teeth) * Math.PI * 2;
    const a1 = a0 + (0.28 / teeth) * Math.PI * 2;
    const a2 = a0 + (0.52 / teeth) * Math.PI * 2;
    const a3 = a0 + (0.8 / teeth) * Math.PI * 2;
    if (i === 0) ctx.moveTo(Math.cos(a0) * innerR, Math.sin(a0) * innerR);
    else ctx.lineTo(Math.cos(a0) * innerR, Math.sin(a0) * innerR);
    ctx.lineTo(Math.cos(a1) * outerR, Math.sin(a1) * outerR);
    ctx.lineTo(Math.cos(a2) * outerR, Math.sin(a2) * outerR);
    ctx.lineTo(Math.cos(a3) * innerR, Math.sin(a3) * innerR);
  }
  ctx.closePath();

  const grad = ctx.createRadialGradient(-outerR * 0.25, -outerR * 0.3, outerR * 0.1, 0, 0, outerR);
  grad.addColorStop(0, '#f5d47e');
  grad.addColorStop(0.55, '#b88224');
  grad.addColorStop(1, '#583b0f');
  ctx.fillStyle = grad;
  ctx.fill();
  ctx.lineWidth = 2;
  ctx.strokeStyle = '#241705';
  ctx.stroke();

  // Inner recessed dark steel face
  ctx.beginPath();
  ctx.arc(0, 0, innerR * 0.84, 0, Math.PI * 2);
  const face = ctx.createRadialGradient(0, -outerR * 0.15, outerR * 0.08, 0, 0, innerR * 0.84);
  face.addColorStop(0, '#334657');
  face.addColorStop(1, '#131d26');
  ctx.fillStyle = face;
  ctx.fill();
  ctx.lineWidth = 2;
  ctx.strokeStyle = '#e5b855';
  ctx.stroke();

  // Corner brass rivets
  ctx.fillStyle = '#f3cf75';
  for (let i = 0; i < 4; i++) {
    const a = i * Math.PI * 0.5 + Math.PI * 0.25;
    ctx.beginPath();
    ctx.arc(Math.cos(a) * innerR * 0.72, Math.sin(a) * innerR * 0.72, 2.5, 0, Math.PI * 2);
    ctx.fill();
  }
  ctx.restore();
}

export function drawArcPowerGauge(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  powerPct: number,
  prevPowerPct: number,
  charging: boolean
): void {
  ctx.clearRect(0, 0, w, h);
  const cx = w * 0.5;
  const cy = h * 0.94;
  const r = Math.min(w * 0.44, h * 0.84);
  const startA = Math.PI * 1.07;
  const endA = Math.PI * 1.93;
  const span = endA - startA;

  ctx.save();

  // Brass backing plate
  ctx.beginPath();
  ctx.arc(cx, cy, r + 9, startA - 0.04, endA + 0.04);
  ctx.arc(cx, cy, r - 20, endA + 0.04, startA - 0.04, true);
  ctx.closePath();
  ctx.fillStyle = charging ? 'rgba(26, 38, 50, 0.96)' : 'rgba(14, 24, 34, 0.9)';
  ctx.fill();
  ctx.lineWidth = charging ? 2.5 : 2;
  ctx.strokeStyle = charging ? '#ffcf6a' : '#c9973e';
  ctx.stroke();

  // Color spectrum arc
  const segments = 44;
  for (let i = 0; i < segments; i++) {
    const t0 = i / segments;
    const t1 = (i + 1) / segments;
    const a0 = startA + t0 * span;
    const a1 = startA + t1 * span + 0.012;
    const hue = 128 - t0 * 110;
    const isLit = t0 * 100 <= powerPct + 1;
    ctx.beginPath();
    ctx.arc(cx, cy, r - 5, a0, a1);
    ctx.strokeStyle = isLit
      ? `hsl(${hue}, 88%, 54%)`
      : `hsla(${hue}, 38%, 32%, 0.48)`;
    ctx.lineWidth = 11;
    ctx.stroke();
  }

  // Labels 0% / 50% / 100%
  ctx.fillStyle = '#e7eff5';
  ctx.font = 'bold 10px system-ui, sans-serif';
  ctx.textAlign = 'center';
  for (const [pct, lbl] of [
    [0, '0'],
    [0.5, '50'],
    [1, '100'],
  ] as const) {
    const a = startA + pct * span;
    ctx.fillText(lbl, cx + Math.cos(a) * (r - 27), cy + Math.sin(a) * (r - 27) + 3);
  }

  // GREEN previous-shot marker
  if (prevPowerPct >= 0) {
    const pa = startA + (Math.max(0, Math.min(100, prevPowerPct)) / 100) * span;
    ctx.save();
    ctx.translate(cx + Math.cos(pa) * (r + 1), cy + Math.sin(pa) * (r + 1));
    ctx.rotate(pa + Math.PI * 0.5);
    ctx.fillStyle = '#48f06a';
    ctx.strokeStyle = '#0c2612';
    ctx.lineWidth = 1.5;
    ctx.beginPath();
    ctx.moveTo(0, 10);
    ctx.lineTo(-5.5, -4);
    ctx.lineTo(5.5, -4);
    ctx.closePath();
    ctx.fill();
    ctx.stroke();
    ctx.restore();
  }

  // ORANGE live needle
  const na = startA + (Math.max(0, Math.min(100, powerPct)) / 100) * span;
  ctx.save();
  ctx.strokeStyle = charging ? '#ffb347' : '#ff8c24';
  ctx.lineWidth = 3.5;
  ctx.lineCap = 'round';
  ctx.beginPath();
  ctx.moveTo(cx, cy);
  ctx.lineTo(cx + Math.cos(na) * (r + 3), cy + Math.sin(na) * (r + 3));
  ctx.stroke();
  ctx.fillStyle = '#f2c96b';
  ctx.strokeStyle = '#2b1c07';
  ctx.lineWidth = 1.8;
  ctx.beginPath();
  ctx.arc(cx, cy, 6.5, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();
  ctx.restore();

  ctx.fillStyle = charging ? '#ffe49e' : '#ffcf6a';
  ctx.font = '900 12px system-ui, sans-serif';
  ctx.fillText(`${Math.round(powerPct)}%`, cx, cy - 16);

  ctx.restore();
}

export function drawDualChamberOrb(
  ctx: CanvasRenderingContext2D,
  w: number,
  h: number,
  hp: number,
  maxHp: number,
  fuel: number,
  maxFuel: number,
  bleedAlert: boolean,
  mustSurface: boolean,
  clock: number
): void {
  ctx.clearRect(0, 0, w, h);
  const cx = w * 0.5;
  const cy = h * 0.5;
  const r = Math.min(w, h) * 0.43;

  const hp01 = Math.max(0, Math.min(1, hp / Math.max(1, maxHp)));
  const fuel01 = Math.max(0, Math.min(1, fuel / Math.max(1, maxFuel)));
  const pulse = 0.5 + 0.5 * Math.sin(clock * 8.5);

  ctx.save();

  // Outer amber/brass glow when bloodless BleedAlert is active
  if (bleedAlert) {
    ctx.beginPath();
    ctx.arc(cx, cy, r + 5 + pulse * 3.5, 0, Math.PI * 2);
    ctx.strokeStyle = `rgba(255, 200, 62, ${0.4 + 0.55 * pulse})`;
    ctx.lineWidth = 4;
    ctx.stroke();
  }

  // Clip inner sphere
  ctx.save();
  ctx.beginPath();
  ctx.arc(cx, cy, r - 3.5, 0, Math.PI * 2);
  ctx.clip();

  ctx.fillStyle = '#0e1822';
  ctx.fillRect(0, 0, w, h);

  // LEFT CHAMBER: HP liquid wave
  ctx.save();
  ctx.beginPath();
  ctx.rect(0, 0, cx - 2, h);
  ctx.clip();
  const hpTopY = cy + r - hp01 * (r * 2);
  ctx.beginPath();
  ctx.moveTo(0, h);
  for (let px = 0; px <= cx; px += 4) {
    ctx.lineTo(px, hpTopY + Math.sin(clock * 3.8 + px * 0.09) * 3.2);
  }
  ctx.lineTo(cx, h);
  ctx.closePath();
  const hpGrad = ctx.createLinearGradient(0, hpTopY, 0, cy + r);
  if (bleedAlert) {
    // STRICTLY BLOODLESS amber/brass shimmer!
    hpGrad.addColorStop(0, '#ffd452');
    hpGrad.addColorStop(1, '#c97114');
  } else {
    hpGrad.addColorStop(0, '#58e284');
    hpGrad.addColorStop(1, '#1a7a42');
  }
  ctx.fillStyle = hpGrad;
  ctx.fill();
  ctx.restore();

  // RIGHT CHAMBER: FUEL liquid wave
  ctx.save();
  ctx.beginPath();
  ctx.rect(cx + 2, 0, w - cx, h);
  ctx.clip();
  const fuelTopY = cy + r - fuel01 * (r * 2);
  ctx.beginPath();
  ctx.moveTo(cx, h);
  for (let px = cx; px <= w; px += 4) {
    ctx.lineTo(px, fuelTopY + Math.sin(clock * 4.4 + px * 0.1 + 1.4) * 3.0);
  }
  ctx.lineTo(w, h);
  ctx.closePath();
  const fuelGrad = ctx.createLinearGradient(0, fuelTopY, 0, cy + r);
  if (fuel01 < 0.25 || mustSurface) {
    fuelGrad.addColorStop(0, '#ffd25c');
    fuelGrad.addColorStop(1, '#bf6d17');
  } else {
    fuelGrad.addColorStop(0, '#44e5f2');
    fuelGrad.addColorStop(1, '#126d8a');
  }
  ctx.fillStyle = fuelGrad;
  ctx.fill();
  ctx.restore();

  // Central VERTICAL BRASS DIVIDER
  const divGrad = ctx.createLinearGradient(cx - 4, 0, cx + 4, 0);
  divGrad.addColorStop(0, '#5c3d10');
  divGrad.addColorStop(0.5, '#f5d27b');
  divGrad.addColorStop(1, '#5c3d10');
  ctx.fillStyle = divGrad;
  ctx.fillRect(cx - 3, cy - r, 6, r * 2);

  // Curved glass dome highlight
  const gloss = ctx.createRadialGradient(cx - r * 0.3, cy - r * 0.4, 3, cx, cy, r);
  gloss.addColorStop(0, 'rgba(255,255,255,0.42)');
  gloss.addColorStop(0.45, 'rgba(255,255,255,0.06)');
  gloss.addColorStop(1, 'rgba(0,0,0,0.28)');
  ctx.fillStyle = gloss;
  ctx.fillRect(0, 0, w, h);

  // Numeric readouts
  ctx.textAlign = 'center';
  ctx.shadowColor = 'rgba(0,0,0,0.9)';
  ctx.shadowBlur = 4;
  ctx.fillStyle = 'rgba(255,255,255,0.92)';
  ctx.font = '800 9.5px system-ui, sans-serif';
  ctx.fillText('HP', cx - r * 0.47, cy - 6);
  ctx.fillText('연료', cx + r * 0.47, cy - 6);
  ctx.font = '900 13.5px system-ui, sans-serif';
  ctx.fillText(String(Math.max(0, Math.round(hp))), cx - r * 0.47, cy + 11);
  ctx.fillText(`${Math.round(fuel01 * 100)}%`, cx + r * 0.47, cy + 11);
  ctx.shadowBlur = 0;

  ctx.restore();

  // Outer riveted brass bezel ring
  const bezel = ctx.createLinearGradient(0, cy - r, 0, cy + r);
  bezel.addColorStop(0, bleedAlert ? '#ffe385' : '#f2cf75');
  bezel.addColorStop(0.5, '#9b6b1c');
  bezel.addColorStop(1, '#4a310b');
  ctx.beginPath();
  ctx.arc(cx, cy, r - 1.5, 0, Math.PI * 2);
  ctx.lineWidth = 6;
  ctx.strokeStyle = bezel;
  ctx.stroke();

  // Rivets on bezel
  ctx.fillStyle = '#fff0bf';
  for (let i = 0; i < 4; i++) {
    const a = i * Math.PI * 0.5 + Math.PI * 0.25;
    ctx.beginPath();
    ctx.arc(cx + Math.cos(a) * (r - 1.5), cy + Math.sin(a) * (r - 1.5), 1.8, 0, Math.PI * 2);
    ctx.fill();
  }

  ctx.restore();
}
