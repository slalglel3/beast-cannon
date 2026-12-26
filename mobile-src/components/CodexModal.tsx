/* Beast Cannon — Interactive Motion & Vocalization Codex Modal (All 12 + Wolf Pup) */

import { useEffect, useRef, useState } from 'react';
import { Volume2, X } from 'lucide-react';
import type { SoundSynth } from '../audio/soundSynth';
import { ALL_VISUAL_IDS, SPECIES_META } from '../game/data';
import { createActorMotion, evaluatePose, renderActor, triggerRoar } from '../game/motion';
import type { ActorVisualId, GameAssets } from '../game/types';

interface CodexModalProps {
  assets: GameAssets;
  sound: SoundSynth;
  onClose: () => void;
}

export function CodexModal({ assets, sound, onClose }: CodexModalProps) {
  const [selected, setSelected] = useState<ActorVisualId>('lion');
  const [walking, setWalking] = useState(true);
  const [specialOn, setSpecialOn] = useState(false);
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const actorRef = useRef(createActorMotion('lion', SPECIES_META.lion.hp));

  useEffect(() => {
    const m = createActorMotion(selected, SPECIES_META[selected].hp);
    m.showOverhead = false;
    m.speedNorm = walking ? 0.95 : 0;
    actorRef.current = m;
    setSpecialOn(false);
  }, [selected]);

  useEffect(() => {
    actorRef.current.speedNorm = walking ? 0.95 : 0;
  }, [walking]);

  useEffect(() => {
    const a = actorRef.current;
    a.turtleDefense = selected === 'turtle' && specialOn;
    a.moleBurrowed = selected === 'mole' && specialOn;
    a.undergroundTurns = a.moleBurrowed ? 3 : 0;
    a.airborne = selected === 'eagle' ? !specialOn : false;
    a.crashing = selected === 'eagle' && specialOn;
    a.stealthed = selected === 'chameleon' && specialOn;
    a.bleedAlert = selected === 'shark' && specialOn;
    a.breaching = selected === 'shark' && specialOn;
    a.thrashTimer = selected === 'crocodile' && specialOn ? 1.5 : 0;
  }, [specialOn, selected]);

  useEffect(() => {
    let raf = 0;
    let last = performance.now();
    const start = last;
    const loop = (now: number) => {
      const dt = Math.min(0.05, (now - last) / 1000);
      last = now;
      const clock = (now - start) / 1000;
      const c = canvasRef.current;
      if (c) {
        const ctx = c.getContext('2d');
        if (ctx) {
          const w = c.width;
          const h = c.height;
          ctx.clearRect(0, 0, w, h);

          // Stage background
          const bg = ctx.createLinearGradient(0, 0, 0, h);
          bg.addColorStop(0, '#2a4c6b');
          bg.addColorStop(0.75, '#4a7a94');
          bg.addColorStop(1, '#1d3228');
          ctx.fillStyle = bg;
          ctx.fillRect(0, 0, w, h);

          const groundY = h * 0.82;
          ctx.fillStyle = '#3f7d41';
          ctx.fillRect(0, groundY, w, 10);
          ctx.fillStyle = '#4e3824';
          ctx.fillRect(0, groundY + 10, w, h - groundY);

          const actor = actorRef.current;
          const pose = evaluatePose(actor, dt, clock, assets);
          const drawY = actor.id === 'eagle' && actor.airborne ? groundY - 42 : groundY + 4;
          renderActor(ctx, actor, assets, pose, w * 0.5, drawY, Math.min(138, h * 0.62), clock, {
            showCallout: true,
          });
        }
      }
      raf = requestAnimationFrame(loop);
    };
    raf = requestAnimationFrame(loop);
    return () => cancelAnimationFrame(raf);
  }, [assets]);

  const meta = SPECIES_META[selected];

  const handleRoar = () => {
    sound.unlock();
    sound.roar(selected);
    triggerRoar(actorRef.current);
  };

  return (
    <div
      style={{
        position: 'fixed',
        inset: 0,
        zIndex: 50,
        background: 'rgba(6, 12, 18, 0.82)',
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
        padding: '12px',
      }}
    >
      <div
        className="mecha-panel"
        style={{
          width: 'min(920px, 100%)',
          height: 'min(520px, 94vh)',
          display: 'flex',
          flexDirection: 'column',
          overflow: 'hidden',
          padding: '12px',
          gap: '10px',
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '8px' }}>
          <div style={{ fontWeight: 900, fontSize: '16px', color: '#ffe299' }}>
            🐾 동물 메카 모션 도감 (12종 + 새끼 늑대)
          </div>
          <button type="button" className="mecha-btn" onClick={onClose} style={{ display: 'flex', alignItems: 'center', gap: '4px', padding: '4px 10px' }}>
            <div style={{ width: '16px', height: '16px', minWidth: '16px', minHeight: '16px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
              <X size={14} />
            </div>
            닫기
          </button>
        </div>

        <div style={{ flex: 1, minHeight: 0, display: 'flex', gap: '10px' }}>
          {/* Left selector grid */}
          <div
            className="scroll-y"
            style={{
              width: '210px',
              minWidth: '170px',
              minHeight: 0,
              display: 'grid',
              gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
              gap: '6px',
              alignContent: 'start',
              paddingRight: '4px',
            }}
          >
            {ALL_VISUAL_IDS.map((id) => {
              const m = SPECIES_META[id];
              const active = id === selected;
              return (
                <button
                  key={id}
                  type="button"
                  className={`mecha-btn ${active ? 'mecha-btn-primary' : ''}`}
                  onClick={() => {
                    sound.buttonClick();
                    setSelected(id);
                  }}
                  style={{
                    padding: '6px 4px',
                    fontSize: '11px',
                    display: 'flex',
                    flexDirection: 'column',
                    alignItems: 'center',
                    gap: '2px',
                  }}
                >
                  <span style={{ fontSize: '16px' }}>{m.icon}</span>
                  <span>{m.koName}</span>
                </button>
              );
            })}
          </div>

          {/* Right showcase stage */}
          <div style={{ flex: 1, minWidth: 0, minHeight: 0, display: 'flex', flexDirection: 'column', gap: '8px' }}>
            <div style={{ position: 'relative', flex: 1, minHeight: 0, borderRadius: '10px', overflow: 'hidden', border: '2px solid #8a6a2a' }}>
              <canvas
                ref={canvasRef}
                width={580}
                height={240}
                style={{ width: '100%', height: '100%', display: 'block', objectFit: 'cover' }}
              />
              <div
                className="mecha-pill"
                style={{ position: 'absolute', top: '8px', left: '8px', padding: '3px 10px', fontSize: '12px', fontWeight: 900, color: '#ffe399' }}
              >
                {meta.icon} {meta.koName} ({meta.name}) · {meta.habitat}
              </div>
            </div>

            <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px', alignItems: 'center' }}>
              <button type="button" className={`mecha-btn ${walking ? 'mecha-btn-active' : ''}`} onClick={() => setWalking((v) => !v)} style={{ fontSize: '12px' }}>
                {walking ? '🚶 걷기 중' : '🧍 대기 중'}
              </button>
              <button type="button" className="mecha-btn mecha-btn-primary" onClick={handleRoar} style={{ fontSize: '12px', display: 'flex', alignItems: 'center', gap: '4px' }}>
                <div style={{ width: '15px', height: '15px', minWidth: '15px', minHeight: '15px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <Volume2 size={14} />
                </div>
                {meta.roarKo} ({meta.roarText})
              </button>
              <button type="button" className={`mecha-btn ${specialOn ? 'mecha-btn-active' : ''}`} onClick={() => setSpecialOn((v) => !v)} style={{ fontSize: '12px' }}>
                특수 자세: {specialOn ? 'ON' : 'OFF'}
              </button>
            </div>

            <div style={{ background: 'rgba(10, 18, 28, 0.72)', borderRadius: '8px', padding: '8px 10px', fontSize: '12px', lineHeight: 1.45, border: '1px solid rgba(217,164,65,0.35)' }}>
              <div style={{ color: '#ffd978', fontWeight: 800, marginBottom: '2px' }}>
                HP {meta.hp} · 연료 {meta.fuel} · 최대 경사 {meta.slope}° · 최대 각도 {meta.maxAim}°
              </div>
              <div style={{ color: '#e6eff5' }}>{meta.gimmickKo}</div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
