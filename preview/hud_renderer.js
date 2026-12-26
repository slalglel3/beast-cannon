/* Beast Cannon — Eco-Mecha Canvas HUD Renderer
 * Renders:
 *   1. Brass mechanical Gear D-Pad wheel (rotates with walk input)
 *   2. Curved 0% - 50% - 100% Arc Power Gauge (orange primary needle + green previous-shot marker)
 *   3. Dual-Chamber Glass Orb (VERTICAL brass divider splitting Left HP liquid wave & Right FUEL liquid wave)
 *      Strictly BLOODLESS BleedAlert: amber/brass pulsing rim & leak shimmer, ZERO red blood!
 */
(function (global) {
  "use strict";

  function drawGearWheel(ctx, w, h, angleRad) {
    ctx.clearRect(0, 0, w, h);
    const cx = w * 0.5;
    const cy = h * 0.5;
    const outerR = Math.min(w, h) * 0.45;
    const innerR = outerR * 0.84;
    const teeth = 14;

    ctx.save();
    ctx.translate(cx, cy);
    ctx.rotate(angleRad);

    // Outer teeth path
    ctx.beginPath();
    for (let i = 0; i < teeth; i++) {
      const a0 = (i / teeth) * Math.PI * 2;
      const a1 = a0 + (0.3 / teeth) * Math.PI * 2;
      const a2 = a0 + (0.5 / teeth) * Math.PI * 2;
      const a3 = a0 + (0.8 / teeth) * Math.PI * 2;
      if (i === 0) ctx.moveTo(Math.cos(a0) * innerR, Math.sin(a0) * innerR);
      else ctx.lineTo(Math.cos(a0) * innerR, Math.sin(a0) * innerR);
      ctx.lineTo(Math.cos(a1) * outerR, Math.sin(a1) * outerR);
      ctx.lineTo(Math.cos(a2) * outerR, Math.sin(a2) * outerR);
      ctx.lineTo(Math.cos(a3) * innerR, Math.sin(a3) * innerR);
    }
    ctx.closePath();

    const grad = ctx.createRadialGradient(-12, -16, 12, 0, 0, outerR);
    grad.addColorStop(0, "#f3cf75");
    grad.addColorStop(0.55, "#b98426");
    grad.addColorStop(1, "#5c3f11");
    ctx.fillStyle = grad;
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#2b1c07";
    ctx.stroke();

    // Inner recessed iron face
    ctx.beginPath();
    ctx.arc(0, 0, innerR * 0.82, 0, Math.PI * 2);
    const face = ctx.createRadialGradient(0, -10, 6, 0, 0, innerR * 0.82);
    face.addColorStop(0, "#334454");
    face.addColorStop(1, "#16202a");
    ctx.fillStyle = face;
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#e2b552";
    ctx.stroke();

    // Rivets
    ctx.fillStyle = "#f2c96b";
    for (let i = 0; i < 4; i++) {
      const a = i * Math.PI * 0.5 + Math.PI * 0.25;
      ctx.beginPath();
      ctx.arc(Math.cos(a) * innerR * 0.68, Math.sin(a) * innerR * 0.68, 2.8, 0, Math.PI * 2);
      ctx.fill();
    }

    ctx.restore();
  }

  function drawArcPowerGauge(ctx, w, h, powerPct, prevPowerPct) {
    ctx.clearRect(0, 0, w, h);
    const cx = w * 0.5;
    const cy = h * 0.92;
    const r = Math.min(w * 0.44, h * 0.82);
    const startA = Math.PI * 1.08;
    const endA = Math.PI * 1.92;
    const span = endA - startA;

    // Brass backing plate
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, cy, r + 10, startA - 0.05, endA + 0.05);
    ctx.arc(cx, cy, r - 22, endA + 0.05, startA - 0.05, true);
    ctx.closePath();
    ctx.fillStyle = "rgba(18, 28, 38, 0.9)";
    ctx.fill();
    ctx.lineWidth = 2.5;
    ctx.strokeStyle = "#d9a441";
    ctx.stroke();

    // Gradient arc (Green -> Yellow -> Orange -> Red)
    const segments = 48;
    for (let i = 0; i < segments; i++) {
      const t0 = i / segments;
      const t1 = (i + 1) / segments;
      const a0 = startA + t0 * span;
      const a1 = startA + t1 * span + 0.01;
      const hue = 128 - t0 * 118;
      ctx.beginPath();
      ctx.arc(cx, cy, r - 6, a0, a1);
      ctx.strokeStyle = `hsl(${hue}, 82%, 52%)`;
      ctx.lineWidth = 14;
      ctx.stroke();
    }

    // Tick labels (0%, 50%, 100%)
    ctx.fillStyle = "#eef4f8";
    ctx.font = "bold 11px 'Segoe UI', sans-serif";
    ctx.textAlign = "center";
    for (const [pct, lbl] of [[0, "0%"], [0.5, "50%"], [1, "100%"]]) {
      const a = startA + pct * span;
      ctx.fillText(lbl, cx + Math.cos(a) * (r - 30), cy + Math.sin(a) * (r - 30) + 4);
    }

    // GREEN previous-shot marker
    if (prevPowerPct >= 0) {
      const pa = startA + (prevPowerPct / 100) * span;
      ctx.save();
      ctx.translate(cx + Math.cos(pa) * (r + 1), cy + Math.sin(pa) * (r + 1));
      ctx.rotate(pa + Math.PI * 0.5);
      ctx.fillStyle = "#48f06a";
      ctx.strokeStyle = "#0e2b14";
      ctx.lineWidth = 1.5;
      ctx.beginPath();
      ctx.moveTo(0, 12);
      ctx.lineTo(-6, -4);
      ctx.lineTo(6, -4);
      ctx.closePath();
      ctx.fill();
      ctx.stroke();
      ctx.restore();
    }

    // ORANGE primary needle
    const na = startA + (powerPct / 100) * span;
    ctx.save();
    ctx.strokeStyle = "#ff9d2e";
    ctx.lineWidth = 4;
    ctx.lineCap = "round";
    ctx.beginPath();
    ctx.moveTo(cx, cy);
    ctx.lineTo(cx + Math.cos(na) * (r + 4), cy + Math.sin(na) * (r + 4));
    ctx.stroke();
    ctx.fillStyle = "#f2c96b";
    ctx.strokeStyle = "#2b1c07";
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(cx, cy, 8, 0, Math.PI * 2);
    ctx.fill();
    ctx.stroke();
    ctx.restore();

    ctx.fillStyle = "#ffcf6a";
    ctx.font = "800 13px 'Segoe UI', sans-serif";
    ctx.fillText(`${Math.round(powerPct)}%`, cx, cy - 22);
    ctx.restore();
  }

  function drawDualChamberOrb(ctx, w, h, state, clock) {
    ctx.clearRect(0, 0, w, h);
    const cx = w * 0.5;
    const cy = h * 0.5;
    const r = Math.min(w, h) * 0.43;

    const hp01 = Math.max(0, Math.min(1, state.hp / Math.max(1, state.maxHp)));
    const fuel01 = Math.max(0, Math.min(1, state.fuel / Math.max(1, state.maxFuel)));
    const bleed = !!state.bleedAlert;
    const pulse = 0.5 + 0.5 * Math.sin(clock * 8.5);

    ctx.save();

    // Outer ambient glow if bloodless BleedAlert is active (amber/brass, ZERO red blood!)
    if (bleed) {
      ctx.beginPath();
      ctx.arc(cx, cy, r + 6 + pulse * 4, 0, Math.PI * 2);
      ctx.strokeStyle = `rgba(255, 200, 62, ${0.35 + 0.55 * pulse})`;
      ctx.lineWidth = 4;
      ctx.stroke();
    }

    // Clip to inner glass sphere
    ctx.save();
    ctx.beginPath();
    ctx.arc(cx, cy, r - 4, 0, Math.PI * 2);
    ctx.clip();

    // Dark recessed interior
    ctx.fillStyle = "#101a24";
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
      const wy = hpTopY + Math.sin(clock * 3.8 + px * 0.09) * 3.8;
      ctx.lineTo(px, wy);
    }
    ctx.lineTo(cx, h);
    ctx.closePath();
    const hpGrad = ctx.createLinearGradient(0, hpTopY, 0, cy + r);
    if (bleed) {
      // Bloodless amber/brass leak shimmer!
      hpGrad.addColorStop(0, `rgba(255, 212, 82, 0.96)`);
      hpGrad.addColorStop(1, `rgba(210, 118, 22, 0.96)`);
    } else {
      hpGrad.addColorStop(0, "#ff685f");
      hpGrad.addColorStop(1, "#a82424");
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
      const wy = fuelTopY + Math.sin(clock * 4.4 + px * 0.1 + 1.4) * 3.5;
      ctx.lineTo(px, wy);
    }
    ctx.lineTo(w, h);
    ctx.closePath();
    const fuelGrad = ctx.createLinearGradient(0, fuelTopY, 0, cy + r);
    if (fuel01 < 0.25 || state.mustSurface) {
      fuelGrad.addColorStop(0, "#ffd25c");
      fuelGrad.addColorStop(1, "#c46e18");
    } else {
      fuelGrad.addColorStop(0, "#3ee2f0");
      fuelGrad.addColorStop(1, "#126d88");
    }
    ctx.fillStyle = fuelGrad;
    ctx.fill();
    ctx.restore();

    // Central VERTICAL BRASS DIVIDER separating HP | FUEL
    const divGrad = ctx.createLinearGradient(cx - 4, 0, cx + 4, 0);
    divGrad.addColorStop(0, "#614111");
    divGrad.addColorStop(0.5, "#f3cf75");
    divGrad.addColorStop(1, "#614111");
    ctx.fillStyle = divGrad;
    ctx.fillRect(cx - 3.5, cy - r, 7, r * 2);

    // Glossy curved dome highlight
    const gloss = ctx.createRadialGradient(cx - r * 0.3, cy - r * 0.42, 4, cx, cy, r);
    gloss.addColorStop(0, "rgba(255, 255, 255, 0.42)");
    gloss.addColorStop(0.45, "rgba(255, 255, 255, 0.06)");
    gloss.addColorStop(1, "rgba(0, 0, 0, 0.25)");
    ctx.fillStyle = gloss;
    ctx.fillRect(0, 0, w, h);

    // Labels inside chambers
    ctx.textAlign = "center";
    ctx.font = "800 11px 'Segoe UI', sans-serif";
    ctx.fillStyle = "rgba(255,255,255,0.9)";
    ctx.shadowColor = "rgba(0,0,0,0.85)";
    ctx.shadowBlur = 4;
    ctx.fillText("HP", cx - r * 0.46, cy - 8);
    ctx.fillText("FUEL", cx + r * 0.46, cy - 8);
    ctx.font = "900 16px 'Segoe UI', sans-serif";
    ctx.fillText(String(Math.round(state.hp)), cx - r * 0.46, cy + 12);
    ctx.fillText(`${Math.round(fuel01 * 100)}%`, cx + r * 0.46, cy + 12);
    ctx.shadowBlur = 0;

    ctx.restore();

    // Outer brass bezel ring
    const bezel = ctx.createLinearGradient(0, cy - r, 0, cy + r);
    bezel.addColorStop(0, bleed ? "#ffe17d" : "#f2cf75");
    bezel.addColorStop(0.5, "#9c6d1d");
    bezel.addColorStop(1, "#4c330c");
    ctx.beginPath();
    ctx.arc(cx, cy, r - 2, 0, Math.PI * 2);
    ctx.lineWidth = 7;
    ctx.strokeStyle = bezel;
    ctx.stroke();

    ctx.restore();
  }

  global.BeastHUD = {
    drawGearWheel,
    drawArcPowerGauge,
    drawDualChamberOrb
  };
})(window);
