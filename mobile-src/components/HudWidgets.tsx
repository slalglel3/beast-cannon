/* Beast Cannon — Eco-Mecha Canvas HUD Widgets (Gear D-Pad, Arc Gauge, Dual Orb) */

import { useEffect, useRef } from 'react';
import { drawArcPowerGauge, drawDualChamberOrb, drawGearWheel } from '../game/hudDraw';
import type { ControlInputState } from '../game/types';

interface GearDpadProps {
  disabled: boolean;
  charging: boolean;
  facing: 1 | -1;
  aimDeg: number;
  onInput: (partial: Partial<ControlInputState>) => void;
}

export function GearDpad({ disabled, charging, aimDeg, onInput }: GearDpadProps) {
  const wheelRef = useRef<HTMLCanvasElement | null>(null);
  const angleRef = useRef(0);
  const moveRef = useRef(0);

  useEffect(() => {
    let raf = 0;
    let last = performance.now();
    const tick = (now: number) => {
      const dt = Math.min(0.05, (now - last) / 1000);
      last = now;
      if (moveRef.current !== 0) {
        angleRef.current += moveRef.current * dt * 2.4;
      }
      const c = wheelRef.current;
      if (c) {
        const ctx = c.getContext('2d');
        if (ctx) drawGearWheel(ctx, c.width, c.height, angleRef.current);
      }
      raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, []);

  const bindHold = (key: keyof ControlInputState, moveDir = 0) => ({
    onPointerDown: (e: React.PointerEvent<HTMLButtonElement>) => {
      e.preventDefault();
      e.stopPropagation();
      e.currentTarget.setPointerCapture?.(e.pointerId);
      if (moveDir !== 0) moveRef.current = moveDir;
      onInput({ [key]: true });
    },
    onPointerUp: (e: React.PointerEvent<HTMLButtonElement>) => {
      e.preventDefault();
      e.stopPropagation();
      if (moveDir !== 0) moveRef.current = 0;
      onInput({ [key]: false });
    },
    onPointerCancel: () => {
      if (moveDir !== 0) moveRef.current = 0;
      onInput({ [key]: false });
    },
  });

  return (
    <div
      className="touch-control"
      style={{
        position: 'relative',
        width: '132px',
        height: '132px',
        minWidth: '132px',
        minHeight: '132px',
        opacity: disabled ? 0.52 : 1,
      }}
    >
      <canvas
        ref={wheelRef}
        width={132}
        height={132}
        style={{ width: '132px', height: '132px', display: 'block', pointerEvents: 'none' }}
      />

      {/* UP (Aim Up) */}
      <button
        type="button"
        disabled={disabled}
        aria-label="조준 상향"
        {...bindHold('aimUp')}
        style={{
          position: 'absolute',
          top: '6px',
          left: '44px',
          width: '44px',
          height: '32px',
          borderRadius: '8px',
          border: '1.5px solid #e6b858',
          background: 'rgba(20,34,46,0.72)',
          color: '#ffe499',
          fontWeight: 900,
          fontSize: '14px',
          cursor: 'pointer',
        }}
      >
        ▲
      </button>

      {/* DOWN (Aim Down) */}
      <button
        type="button"
        disabled={disabled}
        aria-label="조준 하향"
        {...bindHold('aimDown')}
        style={{
          position: 'absolute',
          bottom: '6px',
          left: '44px',
          width: '44px',
          height: '32px',
          borderRadius: '8px',
          border: '1.5px solid #e6b858',
          background: 'rgba(20,34,46,0.72)',
          color: '#ffe499',
          fontWeight: 900,
          fontSize: '14px',
          cursor: 'pointer',
        }}
      >
        ▼
      </button>

      {/* LEFT */}
      <button
        type="button"
        disabled={disabled}
        aria-label="왼쪽 이동"
        {...bindHold('left', -1)}
        style={{
          position: 'absolute',
          left: '6px',
          top: '44px',
          width: '34px',
          height: '44px',
          borderRadius: '8px',
          border: '1.5px solid #e6b858',
          background: 'rgba(20,34,46,0.72)',
          color: '#ffe499',
          fontWeight: 900,
          fontSize: '14px',
          cursor: 'pointer',
        }}
      >
        ◀
      </button>

      {/* RIGHT */}
      <button
        type="button"
        disabled={disabled}
        aria-label="오른쪽 이동"
        {...bindHold('right', 1)}
        style={{
          position: 'absolute',
          right: '6px',
          top: '44px',
          width: '34px',
          height: '44px',
          borderRadius: '8px',
          border: '1.5px solid #e6b858',
          background: 'rgba(20,34,46,0.72)',
          color: '#ffe499',
          fontWeight: 900,
          fontSize: '14px',
          cursor: 'pointer',
        }}
      >
        ▶
      </button>

      {/* CENTER FIRE BUTTON (Hold to Charge, Release to Fire!) */}
      <button
        type="button"
        disabled={disabled}
        aria-label="발사 (길게 누르기)"
        {...bindHold('charging')}
        style={{
          position: 'absolute',
          left: '41px',
          top: '41px',
          width: '50px',
          height: '50px',
          borderRadius: '50%',
          border: charging ? '2.5px solid #fff2b3' : '2px solid #ffe08a',
          background: charging
            ? 'radial-gradient(circle, #ffdf6b 0%, #e07614 100%)'
            : 'radial-gradient(circle, #f3b13b 0%, #9b520e 100%)',
          color: '#1b1102',
          fontWeight: 900,
          fontSize: '11px',
          lineHeight: 1.05,
          boxShadow: charging ? '0 0 18px rgba(255, 200, 70, 0.9)' : '0 3px 8px rgba(0,0,0,0.55)',
          cursor: 'pointer',
        }}
      >
        발사
        <br />
        <span style={{ fontSize: '9px' }}>{aimDeg}°</span>
      </button>
    </div>
  );
}

interface ArcGaugeProps {
  powerPct: number;
  prevPowerPct: number;
  charging: boolean;
}

export function ArcPowerGauge({ powerPct, prevPowerPct, charging }: ArcGaugeProps) {
  const ref = useRef<HTMLCanvasElement | null>(null);

  useEffect(() => {
    const c = ref.current;
    if (!c) return;
    const ctx = c.getContext('2d');
    if (ctx) drawArcPowerGauge(ctx, c.width, c.height, powerPct, prevPowerPct, charging);
  }, [powerPct, prevPowerPct, charging]);

  return (
    <canvas
      ref={ref}
      width={186}
      height={84}
      style={{ width: '186px', height: '84px', display: 'block', pointerEvents: 'none' }}
    />
  );
}

interface DualOrbProps {
  hp: number;
  maxHp: number;
  fuel: number;
  maxFuel: number;
  bleedAlert: boolean;
  mustSurface: boolean;
}

export function DualChamberOrb({
  hp,
  maxHp,
  fuel,
  maxFuel,
  bleedAlert,
  mustSurface,
}: DualOrbProps) {
  const ref = useRef<HTMLCanvasElement | null>(null);

  useEffect(() => {
    let raf = 0;
    const start = performance.now();
    const tick = (now: number) => {
      const c = ref.current;
      if (c) {
        const ctx = c.getContext('2d');
        if (ctx) {
          drawDualChamberOrb(
            ctx,
            c.width,
            c.height,
            hp,
            maxHp,
            fuel,
            maxFuel,
            bleedAlert,
            mustSurface,
            (now - start) / 1000
          );
        }
      }
      raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [hp, maxHp, fuel, maxFuel, bleedAlert, mustSurface]);

  return (
    <div
      className={bleedAlert ? 'bleed-alert-pulse' : undefined}
      style={{
        position: 'relative',
        width: '108px',
        height: '108px',
        minWidth: '108px',
        minHeight: '108px',
        borderRadius: '50%',
      }}
    >
      <canvas
        ref={ref}
        width={108}
        height={108}
        style={{ width: '108px', height: '108px', display: 'block' }}
      />
      {bleedAlert && (
        <div
          style={{
            position: 'absolute',
            top: '-6px',
            left: '50%',
            transform: 'translateX(-50%)',
            background: '#ffbe3b',
            color: '#2b1903',
            fontWeight: 900,
            fontSize: '9px',
            padding: '1px 6px',
            borderRadius: '999px',
            border: '1px solid #2b1903',
            whiteSpace: 'nowrap',
          }}
        >
          ⚠ 출혈경보
        </div>
      )}
      {mustSurface && (
        <div
          style={{
            position: 'absolute',
            bottom: '-6px',
            left: '50%',
            transform: 'translateX(-50%)',
            background: '#ff9d2e',
            color: '#1f1202',
            fontWeight: 900,
            fontSize: '9px',
            padding: '1px 6px',
            borderRadius: '999px',
            border: '1px solid #1f1202',
            whiteSpace: 'nowrap',
          }}
        >
          ▲ SURFACE!
        </div>
      )}
    </div>
  );
}
