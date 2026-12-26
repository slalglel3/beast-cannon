/* Beast Cannon — Offline Landscape Mobile Game App Shell (Capacitor + React + TS)
 * STRICTLY OFFLINE (zero external fonts/CDNs/fetch calls).
 * STRICTLY BLOODLESS (zero red blood anywhere; amber/brass BleedAlert ONLY).
 */

import { useEffect, useRef, useState } from 'react';
import { App as CapApp } from '@capacitor/app';
import {
  ArrowLeft,
  Eye,
  HelpCircle,
  Pause,
  Play,
  RotateCcw,
  Volume2,
  VolumeX,
  X,
} from 'lucide-react';
import { SoundSynth } from './audio/soundSynth';
import { CodexModal } from './components/CodexModal';
import { ArcPowerGauge, DualChamberOrb, GearDpad } from './components/HudWidgets';
import { loadGameAssets } from './game/assetLoader';
import {
  DIFFICULTY_OPTIONS,
  MAP_OPTIONS,
  MODE_OPTIONS,
  PLAYABLE_SPECIES,
  SPECIES_META,
  TEAM_NAMES_KO,
  WEATHER_META,
} from './game/data';
import { BeastCannonEngine } from './game/engine';
import type { ControlInputState, GameAssets, HudSnapshot, ItemId, LobbyConfig, SpeciesId } from './game/types';

type ActiveModal = null | 'codex' | 'help';

const INITIAL_CONFIG: LobbyConfig = {
  playerSpecies: 'lion',
  mode: '1v1',
  mapId: 'emerald_cliff',
  difficulty: 'normal',
};

const WEATHER_ICON_SRC: Record<string, string> = {
  Clear: './assets/hud/weather/weather_clear.png',
  RainShower: './assets/hud/weather/weather_rain.png',
  Gust: './assets/hud/weather/weather_gust.png',
  HighTide: './assets/hud/weather/weather_high_tide.png',
  LowTide: './assets/hud/weather/weather_low_tide.png',
};

const CONTEXT_ICON_SRC: Record<SpeciesId, string> = {
  lion: './assets/hud/icons/icon_power_up.png',
  giraffe: './assets/hud/icons/icon_special_shot.png',
  elephant: './assets/hud/icons/icon_wind_shift.png',
  turtle: './assets/hud/icons/icon_mode_defense.png',
  chameleon: './assets/hud/icons/icon_mode_stealth.png',
  leopard: './assets/hud/icons/icon_mode_jump.png',
  eagle: './assets/hud/icons/icon_mode_flight.png',
  rhinoceros: './assets/hud/icons/icon_shield.png',
  crocodile: './assets/hud/icons/icon_mode_bite.png',
  wolf: './assets/hud/icons/icon_ultimate.png',
  mole: './assets/hud/icons/icon_mode_burrow.png',
  shark: './assets/hud/icons/icon_leak_wave.png',
};

function IconBox({ src, fallback, size = 24 }: { src?: string; fallback: string; size?: number }) {
  const [failed, setFailed] = useState(false);
  return (
    <div
      style={{
        width: `${size}px`,
        height: `${size}px`,
        minWidth: `${size}px`,
        minHeight: `${size}px`,
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'center',
      }}
    >
      {src && !failed ? (
        <img
          src={src}
          alt=""
          onError={() => setFailed(true)}
          style={{ width: `${size}px`, height: `${size}px`, objectFit: 'contain', display: 'block' }}
        />
      ) : (
        <span style={{ fontSize: `${Math.round(size * 0.72)}px`, lineHeight: 1 }}>{fallback}</span>
      )}
    </div>
  );
}

export function App() {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);
  const engineRef = useRef<BeastCannonEngine | null>(null);
  const soundRef = useRef<SoundSynth>(new SoundSynth());

  const [assets, setAssets] = useState<GameAssets | null>(null);
  const [loadPct, setLoadPct] = useState(0);
  const [config, setConfig] = useState<LobbyConfig>(INITIAL_CONFIG);
  const [hud, setHud] = useState<HudSnapshot | null>(null);
  const [muted, setMuted] = useState(false);
  const [modal, setModal] = useState<ActiveModal>(null);

  // Load offline sprites + static JSON specs once
  useEffect(() => {
    let alive = true;
    loadGameAssets((pct) => {
      if (alive) setLoadPct(pct);
    }).then((loaded) => {
      if (!alive) return;
      setAssets(loaded);
      engineRef.current?.setAssets(loaded);
    });
    return () => {
      alive = false;
    };
  }, []);

  // Boot 60FPS engine once canvas & initial assets exist
  useEffect(() => {
    if (!canvasRef.current || !assets || engineRef.current) return;
    const engine = new BeastCannonEngine(
      canvasRef.current,
      assets,
      soundRef.current,
      config,
      (snap) => setHud(snap)
    );
    engineRef.current = engine;
    engine.start();

    const onResize = () => engine.resize();
    window.addEventListener('resize', onResize);
    window.addEventListener('orientationchange', onResize);

    return () => {
      window.removeEventListener('resize', onResize);
      window.removeEventListener('orientationchange', onResize);
      engine.dispose();
      engineRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [assets]);

  // Sync lobby config changes to engine
  useEffect(() => {
    engineRef.current?.updateConfig(config);
  }, [config]);

  // Toggle sound mute
  useEffect(() => {
    soundRef.current.setEnabled(!muted);
  }, [muted]);

  // Optional keyboard bindings for desktop testing
  useEffect(() => {
    const onKey = (e: KeyboardEvent, down: boolean) => {
      const eng = engineRef.current;
      if (!eng) return;
      if (e.code === 'ArrowLeft' || e.code === 'KeyA') eng.setControlInput({ left: down });
      else if (e.code === 'ArrowRight' || e.code === 'KeyD') eng.setControlInput({ right: down });
      else if (e.code === 'ArrowUp' || e.code === 'KeyW') eng.setControlInput({ aimUp: down });
      else if (e.code === 'ArrowDown' || e.code === 'KeyS') eng.setControlInput({ aimDown: down });
      else if (e.code === 'Space') {
        e.preventDefault();
        eng.setControlInput({ charging: down });
      }
    };
    const kd = (e: KeyboardEvent) => onKey(e, true);
    const ku = (e: KeyboardEvent) => onKey(e, false);
    window.addEventListener('keydown', kd);
    window.addEventListener('keyup', ku);
    return () => {
      window.removeEventListener('keydown', kd);
      window.removeEventListener('keyup', ku);
    };
  }, []);

  // Android hardware back button handling via @capacitor/app (safe try/catch for web!)
  useEffect(() => {
    let handler: { remove: () => Promise<void> } | null = null;
    try {
      CapApp.addListener('backButton', () => {
        if (modal) {
          setModal(null);
        } else if (hud?.phase === 'playing') {
          engineRef.current?.setPaused(true);
        } else if (hud?.phase === 'paused') {
          engineRef.current?.setPaused(false);
        } else if (hud?.phase === 'victory' || hud?.phase === 'defeat') {
          engineRef.current?.returnToLobby();
        }
      })
        .then((h) => {
          handler = h;
        })
        .catch(() => {});
    } catch {
      // Browser environment without Capacitor bridge
    }
    return () => {
      if (handler && typeof handler.remove === 'function') {
        handler.remove().catch(() => {});
      }
    };
  }, [modal, hud?.phase]);

  const phase = hud?.phase ?? 'lobby';
  const activeUnit = hud?.activeUnit ?? null;
  const selectedMeta = SPECIES_META[config.playerSpecies];

  const handleControlInput = (partial: Partial<ControlInputState>) => {
    soundRef.current.unlock();
    engineRef.current?.setControlInput(partial);
  };

  const handleStart = () => {
    soundRef.current.unlock();
    engineRef.current?.startMatch(config);
  };

  const handleQuickItem = (itemId: ItemId) => {
    soundRef.current.unlock();
    engineRef.current?.useItem(itemId);
  };

  return (
    <div style={{ position: 'relative', width: '100%', height: '100%', overflow: 'hidden', background: '#0d1620' }}>
      {/* Live 60FPS Game / Lobby World Canvas */}
      <canvas ref={canvasRef} className="game-canvas" />

      {/* Initial Loading Overlay */}
      {!assets && (
        <div
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 80,
            background: 'linear-gradient(180deg, #1b3650 0%, #0d1620 100%)',
            display: 'flex',
            flexDirection: 'column',
            alignItems: 'center',
            justifyContent: 'center',
            gap: '12px',
          }}
        >
          <div style={{ fontSize: '26px', fontWeight: 900, color: '#ffe38f', letterSpacing: '0.04em' }}>
            🦁 BEAST CANNON
          </div>
          <div style={{ width: '240px', height: '10px', borderRadius: '999px', background: '#162432', border: '1.5px solid #c9973e', overflow: 'hidden' }}>
            <div style={{ width: `${loadPct}%`, height: '100%', background: 'linear-gradient(90deg, #e5a93a, #ffe299)', transition: 'width 120ms ease' }} />
          </div>
          <div style={{ fontSize: '12px', color: '#cbd9e3' }}>에셋 불러오는 중… {loadPct}%</div>
        </div>
      )}

      {/* Portrait Phone Rotation Tip */}
      <div
        className="portrait-guard"
        style={{
          position: 'fixed',
          inset: 0,
          zIndex: 90,
          background: 'rgba(8, 14, 22, 0.96)',
          alignItems: 'center',
          justifyContent: 'center',
          flexDirection: 'column',
          gap: '12px',
          textAlign: 'center',
          padding: '24px',
        }}
      >
        <div style={{ fontSize: '42px' }}>📱↻</div>
        <div style={{ fontSize: '18px', fontWeight: 900, color: '#ffe399' }}>가로 모드로 돌려주세요</div>
        <div style={{ fontSize: '13px', color: '#cbd9e3' }}>
          Beast Cannon은 가로 화면에 최적화된 턴제 포격 액션 게임입니다.
        </div>
      </div>

      {/* LOBBY / TITLE SCREEN */}
      {assets && phase === 'lobby' && (
        <div
          className="safe-container"
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 20,
            display: 'flex',
            flexDirection: 'column',
            justifyContent: 'space-between',
            pointerEvents: 'none',
          }}
        >
          {/* Top Brand Bar */}
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '8px', pointerEvents: 'auto' }}>
            <div className="mecha-panel" style={{ padding: '6px 14px', display: 'flex', alignItems: 'center', gap: '8px' }}>
              <span style={{ fontSize: '20px' }}>🦁</span>
              <div>
                <div style={{ fontWeight: 900, fontSize: '16px', color: '#ffe294', lineHeight: 1.05 }}>
                  BEAST CANNON
                </div>
                <div style={{ fontSize: '10px', color: '#c4d8e4' }}>에코 메카 턴제 포격 대전 · 오프라인</div>
              </div>
            </div>

            <div style={{ display: 'flex', gap: '6px', alignItems: 'center' }}>
              <button
                type="button"
                className="mecha-btn"
                onClick={() => {
                  soundRef.current.unlock();
                  soundRef.current.buttonClick();
                  setModal('codex');
                }}
                style={{ fontSize: '12px', padding: '6px 10px' }}
              >
                🐾 모션 도감
              </button>
              <button
                type="button"
                className="mecha-btn"
                onClick={() => setModal('help')}
                aria-label="도움말"
                style={{ padding: '6px 8px', display: 'flex', alignItems: 'center' }}
              >
                <div style={{ width: '16px', height: '16px', minWidth: '16px', minHeight: '16px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <HelpCircle size={15} />
                </div>
              </button>
              <button
                type="button"
                className="mecha-btn"
                onClick={() => setMuted((m) => !m)}
                aria-label="소리 토글"
                style={{ padding: '6px 8px', display: 'flex', alignItems: 'center' }}
              >
                <div style={{ width: '16px', height: '16px', minWidth: '16px', minHeight: '16px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  {muted ? <VolumeX size={15} /> : <Volume2 size={15} />}
                </div>
              </button>
            </div>
          </div>

          {/* Center-Bottom Lobby Picker Card */}
          <div
            style={{
              display: 'flex',
              alignItems: 'flex-end',
              justifyContent: 'space-between',
              gap: '10px',
              pointerEvents: 'auto',
              maxHeight: '62vh',
            }}
          >
            {/* 12 Robot Selector */}
            <div
              className="mecha-panel"
              style={{
                flex: 1,
                minWidth: 0,
                maxWidth: '580px',
                padding: '8px',
                display: 'flex',
                flexDirection: 'column',
                gap: '6px',
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', fontSize: '11px', color: '#ffe299', fontWeight: 800 }}>
                <span>출격 로봇 선택 ({selectedMeta.icon} {selectedMeta.koName})</span>
                <span style={{ color: '#cde0ea', fontWeight: 600 }}>HP {selectedMeta.hp} · 연료 {selectedMeta.fuel} · {selectedMeta.maxAim}°</span>
              </div>
              <div
                style={{
                  display: 'grid',
                  gridTemplateColumns: 'repeat(6, minmax(0, 1fr))',
                  gap: '5px',
                }}
              >
                {PLAYABLE_SPECIES.map((id) => {
                  const m = SPECIES_META[id];
                  const active = config.playerSpecies === id;
                  return (
                    <button
                      key={id}
                      type="button"
                      className={`mecha-btn ${active ? 'mecha-btn-primary' : ''}`}
                      onClick={() => {
                        soundRef.current.unlock();
                        soundRef.current.roar(id);
                        setConfig((c) => ({ ...c, playerSpecies: id }));
                      }}
                      style={{
                        padding: '5px 2px',
                        fontSize: '10px',
                        display: 'flex',
                        flexDirection: 'column',
                        alignItems: 'center',
                        gap: '1px',
                      }}
                    >
                      <span style={{ fontSize: '15px', lineHeight: 1.1 }}>{m.icon}</span>
                      <span style={{ whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis', maxWidth: '100%' }}>
                        {m.koName}
                      </span>
                    </button>
                  );
                })}
              </div>
              <div style={{ fontSize: '10.5px', color: '#e2eef4', background: 'rgba(8,16,24,0.58)', padding: '4px 8px', borderRadius: '6px' }}>
                ✨ {selectedMeta.gimmickKo}
              </div>
            </div>

            {/* Mode / Map / Difficulty / Start Panel */}
            <div
              className="mecha-panel"
              style={{
                width: '270px',
                minWidth: '235px',
                padding: '8px',
                display: 'flex',
                flexDirection: 'column',
                gap: '6px',
              }}
            >
              <div style={{ display: 'flex', gap: '4px' }}>
                {MODE_OPTIONS.map((opt) => (
                  <button
                    key={opt.id}
                    type="button"
                    className={`mecha-btn ${config.mode === opt.id ? 'mecha-btn-active' : ''}`}
                    onClick={() => {
                      soundRef.current.buttonClick();
                      setConfig((c) => ({ ...c, mode: opt.id }));
                    }}
                    style={{ flex: 1, padding: '4px 2px', fontSize: '10.5px' }}
                  >
                    {opt.label}
                  </button>
                ))}
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, minmax(0, 1fr))', gap: '4px' }}>
                {MAP_OPTIONS.map((mp) => (
                  <button
                    key={mp.id}
                    type="button"
                    className={`mecha-btn ${config.mapId === mp.id ? 'mecha-btn-active' : ''}`}
                    onClick={() => {
                      soundRef.current.buttonClick();
                      setConfig((c) => ({ ...c, mapId: mp.id }));
                    }}
                    style={{ padding: '4px 4px', fontSize: '10px', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}
                  >
                    {mp.koName}
                  </button>
                ))}
              </div>

              <div style={{ display: 'flex', gap: '4px' }}>
                {DIFFICULTY_OPTIONS.map((d) => (
                  <button
                    key={d.id}
                    type="button"
                    className={`mecha-btn ${config.difficulty === d.id ? 'mecha-btn-active' : ''}`}
                    onClick={() => {
                      soundRef.current.buttonClick();
                      setConfig((c) => ({ ...c, difficulty: d.id }));
                    }}
                    style={{ flex: 1, padding: '4px 2px', fontSize: '10px' }}
                  >
                    {d.label}
                  </button>
                ))}
              </div>

              <button
                type="button"
                className="mecha-btn mecha-btn-primary"
                onClick={handleStart}
                style={{
                  padding: '9px 10px',
                  fontSize: '15px',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  gap: '6px',
                }}
              >
                <div style={{ width: '18px', height: '18px', minWidth: '18px', minHeight: '18px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <Play size={16} fill="#1f1302" />
                </div>
                전투 시작
              </button>
            </div>
          </div>
        </div>
      )}

      {/* IN-GAME LANDSCAPE TOUCH HUD */}
      {assets && hud && (phase === 'playing' || phase === 'paused') && (
        <div
          className="safe-container"
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 15,
            display: 'flex',
            flexDirection: 'column',
            justifyContent: 'space-between',
            pointerEvents: 'none',
          }}
        >
          {/* TOP BAR */}
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '6px', pointerEvents: 'auto' }}>
            {/* Turn Order Pills */}
            <div style={{ display: 'flex', alignItems: 'center', gap: '4px', overflow: 'hidden' }}>
              {hud.turnOrder.map((pill) => (
                <div
                  key={pill.uid}
                  className="mecha-pill"
                  style={{
                    padding: '2px 7px',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '4px',
                    borderColor: pill.isActive ? '#ffe385' : pill.teamColor,
                    opacity: pill.alive ? 1 : 0.35,
                    transform: pill.isActive ? 'scale(1.06)' : 'scale(1)',
                    fontSize: '10.5px',
                    fontWeight: 800,
                  }}
                >
                  <span>{SPECIES_META[pill.speciesId].icon}</span>
                  <span style={{ color: pill.isPlayer ? '#ffe28a' : '#eef5fa' }}>{pill.koName}</span>
                  <span style={{ color: pill.teamColor, fontSize: '9px' }}>{pill.hpPct}%</span>
                </div>
              ))}
            </div>

            {/* Center Timer + Wind + Next Weather */}
            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
              <div
                className="mecha-pill"
                style={{
                  padding: '3px 10px',
                  fontSize: '13px',
                  fontWeight: 900,
                  color: hud.turnTimer <= 4 ? '#ffbe3b' : '#ffe399',
                  borderColor: hud.turnTimer <= 4 ? '#ffbe3b' : '#c9973e',
                }}
              >
                ⏱ {Math.ceil(hud.turnTimer)}s
              </div>

              <div className="mecha-pill" style={{ padding: '3px 9px', fontSize: '11px', fontWeight: 800, color: '#a8e4ff' }}>
                {hud.wind > 0 ? `바람 ▶ +${hud.wind}` : hud.wind < 0 ? `◀ ${hud.wind} 바람` : '무풍 0'}
              </div>

              <div className="mecha-pill" style={{ padding: '2px 8px', display: 'flex', alignItems: 'center', gap: '4px', fontSize: '10px', color: '#e6eff5' }}>
                <IconBox src={WEATHER_ICON_SRC[hud.weather]} fallback={WEATHER_META[hud.weather].icon} size={18} />
                <span>{WEATHER_META[hud.weather].ko}</span>
                <span style={{ color: '#9db6c8' }}>→ {WEATHER_META[hud.nextWeather].icon}</span>
              </div>
            </div>

            {/* Right Utility Buttons */}
            <div style={{ display: 'flex', alignItems: 'center', gap: '5px' }}>
              <button
                type="button"
                className={`mecha-btn ${hud.overviewMode ? 'mecha-btn-active' : ''}`}
                onClick={() => engineRef.current?.toggleOverview()}
                style={{ padding: '4px 8px', fontSize: '10.5px', display: 'flex', alignItems: 'center', gap: '3px' }}
              >
                <div style={{ width: '14px', height: '14px', minWidth: '14px', minHeight: '14px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <Eye size={13} />
                </div>
                {hud.overviewMode ? '추적' : '전체'}
              </button>
              <button
                type="button"
                className="mecha-btn"
                onClick={() => setMuted((m) => !m)}
                aria-label="소리 토글"
                style={{ padding: '4px 7px', display: 'flex', alignItems: 'center' }}
              >
                <div style={{ width: '14px', height: '14px', minWidth: '14px', minHeight: '14px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  {muted ? <VolumeX size={13} /> : <Volume2 size={13} />}
                </div>
              </button>
              <button
                type="button"
                className="mecha-btn"
                onClick={() => engineRef.current?.setPaused(true)}
                aria-label="일시정지"
                style={{ padding: '4px 7px', display: 'flex', alignItems: 'center' }}
              >
                <div style={{ width: '14px', height: '14px', minWidth: '14px', minHeight: '14px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <Pause size={13} />
                </div>
              </button>
            </div>
          </div>

          {/* Center Event Banner */}
          {hud.bannerText && (
            <div style={{ display: 'flex', justifyContent: 'center', marginTop: '4px' }}>
              <div
                className="mecha-pill"
                style={{
                  padding: '4px 16px',
                  fontSize: '13px',
                  fontWeight: 900,
                  color: hud.bannerColor,
                  borderColor: hud.bannerColor,
                }}
              >
                {hud.bannerText}
              </div>
            </div>
          )}

          {/* Spacer */}
          <div style={{ flex: 1 }} />

          {/* BOTTOM TOUCH HUD BAR */}
          <div
            style={{
              display: 'flex',
              alignItems: 'flex-end',
              justifyContent: 'space-between',
              gap: '8px',
              pointerEvents: 'auto',
            }}
          >
            {/* Left: Brass Gear D-Pad */}
            <GearDpad
              disabled={!activeUnit?.canFire}
              charging={hud.charging}
              facing={activeUnit?.facing ?? 1}
              aimDeg={activeUnit?.aimDeg ?? 28}
              onInput={handleControlInput}
            />

            {/* Center: Curved Power Gauge + 6-Slot Action Bar */}
            <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '4px', minWidth: 0 }}>
              <ArcPowerGauge
                powerPct={hud.powerPct}
                prevPowerPct={hud.prevPowerPct}
                charging={hud.charging}
              />

              <div
                className="mecha-panel"
                style={{
                  padding: '5px',
                  display: 'flex',
                  alignItems: 'center',
                  gap: '5px',
                  borderRadius: '12px',
                }}
              >
                {/* Slot 1: Basic Shot */}
                <button
                  type="button"
                  disabled={!activeUnit?.canFire}
                  className={`mecha-btn ${activeUnit?.selectedSlot === 'basic' ? 'mecha-btn-primary' : ''}`}
                  onClick={() => engineRef.current?.selectWeaponSlot('basic')}
                  style={{ width: '54px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox src="./assets/hud/icons/icon_basic_cannon.png" fallback="💣" size={22} />
                  <span>기본탄</span>
                </button>

                {/* Slot 2: Special Shot */}
                <button
                  type="button"
                  disabled={!activeUnit?.canFire || (activeUnit?.specialCooldown ?? 0) > 0}
                  className={`mecha-btn ${activeUnit?.selectedSlot === 'special' ? 'mecha-btn-primary' : ''}`}
                  onClick={() => engineRef.current?.selectWeaponSlot('special')}
                  style={{ width: '54px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox src="./assets/hud/icons/icon_special_shot.png" fallback="🔥" size={22} />
                  <span>{(activeUnit?.specialCooldown ?? 0) > 0 ? `대기 ${activeUnit?.specialCooldown}` : '특성탄'}</span>
                </button>

                {/* Slot 3: Ultimate Shot */}
                <button
                  type="button"
                  disabled={!activeUnit?.canFire || (activeUnit?.ultimateGauge ?? 0) < 100}
                  className={`mecha-btn ${activeUnit?.selectedSlot === 'ultimate' ? 'mecha-btn-primary' : ''}`}
                  onClick={() => engineRef.current?.selectWeaponSlot('ultimate')}
                  style={{ width: '54px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox src="./assets/hud/icons/icon_ultimate.png" fallback="⚡" size={22} />
                  <span>{(activeUnit?.ultimateGauge ?? 0) >= 100 ? '필살!' : `${activeUnit?.ultimateGauge ?? 0}%`}</span>
                </button>

                {/* Slot 4: Unique Context Action / Toggle */}
                <button
                  type="button"
                  disabled={!activeUnit?.contextEnabled}
                  className={`mecha-btn ${activeUnit?.contextActive ? 'mecha-btn-active' : ''}`}
                  onClick={() => engineRef.current?.triggerContextAction()}
                  style={{ width: '58px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox
                    src={activeUnit ? CONTEXT_ICON_SRC[activeUnit.speciesId] : undefined}
                    fallback="✨"
                    size={22}
                  />
                  <span>{activeUnit?.specialLabelKo ?? '특수'}</span>
                </button>

                {/* Slot 5: Double Shot Item */}
                <button
                  type="button"
                  disabled={!activeUnit?.canFire || (activeUnit?.itemCharges.double_shot ?? 0) <= 0}
                  className={`mecha-btn ${activeUnit?.doubleShotActive ? 'mecha-btn-active' : ''}`}
                  onClick={() => handleQuickItem('double_shot')}
                  style={{ width: '54px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox src="./assets/hud/icons/icon_double_fire.png" fallback="×2" size={22} />
                  <span>더블샷</span>
                </button>

                {/* Slot 6: Repair Kit Item */}
                <button
                  type="button"
                  disabled={!activeUnit?.canFire || (activeUnit?.itemCharges.repair_kit ?? 0) <= 0}
                  className="mecha-btn"
                  onClick={() => handleQuickItem('repair_kit')}
                  style={{ width: '54px', padding: '4px 2px', fontSize: '9.5px', display: 'flex', flexDirection: 'column', alignItems: 'center', gap: '2px' }}
                >
                  <IconBox src="./assets/hud/icons/icon_repair_kit.png" fallback="✚" size={22} />
                  <span>수리</span>
                </button>

                {/* Bonus quick items stacked compactly */}
                <div style={{ display: 'flex', flexDirection: 'column', gap: '3px' }}>
                  <button
                    type="button"
                    disabled={!activeUnit?.canFire || (activeUnit?.itemCharges.power_up ?? 0) <= 0}
                    className={`mecha-btn ${activeUnit?.powerUpActive ? 'mecha-btn-active' : ''}`}
                    onClick={() => handleQuickItem('power_up')}
                    style={{ padding: '2px 6px', fontSize: '9px' }}
                  >
                    +30%
                  </button>
                  <button
                    type="button"
                    disabled={!activeUnit?.canFire || (activeUnit?.itemCharges.water_bomb ?? 0) <= 0}
                    className="mecha-btn"
                    onClick={() => handleQuickItem('water_bomb')}
                    style={{ padding: '2px 6px', fontSize: '9px' }}
                  >
                    💧밤
                  </button>
                </div>
              </div>
            </div>

            {/* Right: Dual-Chamber Glass Orb (HP | FUEL) */}
            <DualChamberOrb
              hp={activeUnit?.hp ?? 0}
              maxHp={activeUnit?.maxHp ?? 1000}
              fuel={activeUnit?.fuel ?? 0}
              maxFuel={activeUnit?.maxFuel ?? 100}
              bleedAlert={!!activeUnit?.bleedAlert}
              mustSurface={!!activeUnit?.mustSurface}
            />
          </div>
        </div>
      )}

      {/* PAUSE MODAL */}
      {phase === 'paused' && (
        <div style={{ position: 'fixed', inset: 0, zIndex: 45, background: 'rgba(6, 12, 18, 0.78)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: '16px' }}>
          <div className="mecha-panel" style={{ width: 'min(340px, 100%)', padding: '16px', display: 'flex', flexDirection: 'column', gap: '10px', textAlign: 'center' }}>
            <div style={{ fontSize: '18px', fontWeight: 900, color: '#ffe399' }}>일시정지</div>
            <button type="button" className="mecha-btn mecha-btn-primary" onClick={() => engineRef.current?.setPaused(false)}>
              계속하기
            </button>
            <button type="button" className="mecha-btn" onClick={() => setModal('help')}>
              조작법 / 도움말
            </button>
            <button type="button" className="mecha-btn" onClick={() => engineRef.current?.startMatch(config)}>
              다시 시작
            </button>
            <button type="button" className="mecha-btn mecha-btn-danger" onClick={() => engineRef.current?.returnToLobby()} style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '4px' }}>
              <div style={{ width: '15px', height: '15px', minWidth: '15px', minHeight: '15px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                <ArrowLeft size={14} />
              </div>
              로비로 나가기
            </button>
          </div>
        </div>
      )}

      {/* VICTORY / DEFEAT RESULT MODAL */}
      {hud?.resultSummary && (phase === 'victory' || phase === 'defeat') && (
        <div style={{ position: 'fixed', inset: 0, zIndex: 48, background: 'rgba(6, 12, 18, 0.84)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: '14px' }}>
          <div className="mecha-panel" style={{ width: 'min(520px, 100%)', maxHeight: '90vh', padding: '16px', display: 'flex', flexDirection: 'column', gap: '10px' }}>
            <div style={{ textAlign: 'center' }}>
              <div style={{ fontSize: '26px', fontWeight: 900, color: hud.resultSummary.won ? '#ffe066' : '#ff9d70' }}>
                {hud.resultSummary.won ? '🏆 승리!' : '패배'}
              </div>
              <div style={{ fontSize: '12px', color: '#cbd9e3' }}>
                총 {hud.resultSummary.turnsPlayed}턴 · {hud.resultSummary.durationSec}초 · 우승: {TEAM_NAMES_KO[hud.resultSummary.winningTeam % TEAM_NAMES_KO.length] ?? '무승부'}
              </div>
            </div>

            <div className="scroll-y" style={{ flex: 1, minHeight: 0, display: 'flex', flexDirection: 'column', gap: '5px' }}>
              {hud.resultSummary.rankings.map((r, idx) => (
                <div
                  key={r.uid}
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'space-between',
                    padding: '6px 10px',
                    borderRadius: '8px',
                    background: r.isPlayer ? 'rgba(229, 169, 58, 0.18)' : 'rgba(12, 22, 32, 0.65)',
                    border: `1.5px solid ${r.teamColor}`,
                    fontSize: '12px',
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', gap: '6px', fontWeight: 800 }}>
                    <span>#{idx + 1}</span>
                    <span>{SPECIES_META[r.speciesId].icon}</span>
                    <span>{r.koName}{r.isPlayer ? ' (나)' : ''}</span>
                  </div>
                  <div style={{ color: '#dbe7ef', fontSize: '11px' }}>
                    HP {r.hp}/{r.maxHp} · 피해 {r.damageDealt} · 격파 {r.kills}
                  </div>
                </div>
              ))}
            </div>

            <div style={{ display: 'flex', gap: '8px' }}>
              <button type="button" className="mecha-btn mecha-btn-primary" onClick={handleStart} style={{ flex: 1, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '5px' }}>
                <div style={{ width: '16px', height: '16px', minWidth: '16px', minHeight: '16px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <RotateCcw size={15} />
                </div>
                재대결
              </button>
              <button type="button" className="mecha-btn" onClick={() => engineRef.current?.returnToLobby()} style={{ flex: 1 }}>
                로봇 변경
              </button>
            </div>
          </div>
        </div>
      )}

      {/* CODEX MODAL */}
      {assets && modal === 'codex' && (
        <CodexModal assets={assets} sound={soundRef.current} onClose={() => setModal(null)} />
      )}

      {/* HELP MODAL */}
      {modal === 'help' && (
        <div style={{ position: 'fixed', inset: 0, zIndex: 55, background: 'rgba(6, 12, 18, 0.84)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: '14px' }}>
          <div className="mecha-panel" style={{ width: 'min(520px, 100%)', maxHeight: '88vh', padding: '14px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
              <div style={{ fontWeight: 900, fontSize: '15px', color: '#ffe399' }}>조작법 & 규칙 안내</div>
              <button type="button" className="mecha-btn" onClick={() => setModal(null)} style={{ padding: '4px 9px', display: 'flex', alignItems: 'center', gap: '4px' }}>
                <div style={{ width: '14px', height: '14px', minWidth: '14px', minHeight: '14px', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <X size={13} />
                </div>
                닫기
              </button>
            </div>
            <div className="scroll-y" style={{ flex: 1, minHeight: 0, fontSize: '12px', lineHeight: 1.55, color: '#e4eef5', display: 'flex', flexDirection: 'column', gap: '6px' }}>
              <div>• <b>좌측 황동 기어 D-Pad</b>: ◀/▶ 길게 눌러 이동, ▲/▼로 포신 각도 조절</div>
              <div>• <b>중앙 [발사] 버튼</b>: 길게 눌러 파워 충전 (초록 삼각형은 직전 발사 파워!), 손을 떼면 발사!</div>
              <div>• <b>하단 액션 바</b>: 기본탄 / 특성탄 / 필살탄(게이지 100%) / 고유 액션 / 더블샷 / 수리 키트 / +30% / 워터밤</div>
              <div>• <b>우측 이중 유리구슬</b>: 왼쪽 HP / 오른쪽 연료. 상어의 <b>출혈경보</b>는 무혈 호박색 링으로 표시되며 3턴×35 피해!</div>
              <div>• <b>지형/날씨 상호작용</b>: 바위 낙석·나무 화재(소나기 진화)·수면 감전(전기탄)·만조/간조 수위 변화</div>
              <div>• <b>카메라</b>: 전장을 드래그해 둘러보거나 두 손가락으로 확대/축소, 상단 [전체/추적] 버튼 사용</div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
