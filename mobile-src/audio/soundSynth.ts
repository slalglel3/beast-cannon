/* Beast Cannon — 100% Offline Web Audio API Procedural Sound Synthesizer */

import type { ActorVisualId } from '../game/types';

export class SoundSynth {
  private ctx: AudioContext | null = null;
  private noiseBuf: AudioBuffer | null = null;
  public enabled = true;

  public setEnabled(on: boolean): void {
    this.enabled = on;
  }

  public unlock(): void {
    const ctx = this.ensureContext();
    if (ctx && ctx.state === 'suspended') {
      ctx.resume().catch(() => {});
    }
  }

  private ensureContext(): AudioContext | null {
    if (!this.enabled) return null;
    if (!this.ctx) {
      const w = window as unknown as {
        AudioContext?: typeof AudioContext;
        webkitAudioContext?: typeof AudioContext;
      };
      const AC = w.AudioContext || w.webkitAudioContext;
      if (!AC) return null;
      try {
        this.ctx = new AC();
      } catch {
        return null;
      }
    }
    if (this.ctx.state === 'suspended') {
      this.ctx.resume().catch(() => {});
    }
    return this.ctx;
  }

  private getNoiseBuffer(ctx: AudioContext): AudioBuffer {
    if (this.noiseBuf) return this.noiseBuf;
    const len = ctx.sampleRate * 0.6;
    const buf = ctx.createBuffer(1, len, ctx.sampleRate);
    const data = buf.getChannelData(0);
    for (let i = 0; i < len; i++) {
      data[i] = Math.random() * 2 - 1;
    }
    this.noiseBuf = buf;
    return buf;
  }

  private tone(
    type: OscillatorType,
    f0: number,
    f1: number,
    dur: number,
    vol = 0.1,
    delay = 0
  ): void {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime + delay;
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = type;
    osc.frequency.setValueAtTime(Math.max(20, f0), now);
    osc.frequency.exponentialRampToValueAtTime(Math.max(20, f1), now + dur);
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(vol, now + Math.min(0.03, dur * 0.2));
    gain.gain.exponentialRampToValueAtTime(0.0001, now + dur);
    osc.connect(gain);
    gain.connect(ctx.destination);
    osc.start(now);
    osc.stop(now + dur + 0.04);
  }

  private noise(dur: number, cutoffHz: number, vol = 0.08, delay = 0, q = 1.0): void {
    const ctx = this.ensureContext();
    if (!ctx) return;
    const now = ctx.currentTime + delay;
    const src = ctx.createBufferSource();
    src.buffer = this.getNoiseBuffer(ctx);
    const filter = ctx.createBiquadFilter();
    filter.type = 'lowpass';
    filter.frequency.setValueAtTime(cutoffHz, now);
    filter.Q.setValueAtTime(q, now);
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(vol, now + Math.min(0.02, dur * 0.2));
    gain.gain.exponentialRampToValueAtTime(0.0001, now + dur);
    src.connect(filter);
    filter.connect(gain);
    gain.connect(ctx.destination);
    src.start(now);
    src.stop(now + dur + 0.05);
  }

  public roar(speciesId: ActorVisualId): void {
    if (!this.enabled) return;
    switch (speciesId) {
      case 'lion':
        this.tone('sawtooth', 148, 68, 0.62, 0.11);
        this.tone('sawtooth', 220, 96, 0.56, 0.05, 0.04);
        this.noise(0.55, 650, 0.07, 0.02, 2.2);
        break;
      case 'elephant':
        this.tone('sawtooth', 210, 560, 0.36, 0.09);
        this.tone('sawtooth', 560, 410, 0.35, 0.08, 0.3);
        this.tone('square', 280, 390, 0.52, 0.03, 0.05);
        break;
      case 'wolf':
        this.tone('triangle', 260, 510, 0.42, 0.09);
        this.tone('sine', 510, 430, 0.58, 0.08, 0.38);
        break;
      case 'wolf_pup':
        this.tone('triangle', 580, 920, 0.16, 0.07);
        this.tone('triangle', 760, 620, 0.12, 0.05, 0.12);
        break;
      case 'eagle':
        this.tone('sawtooth', 1380, 620, 0.42, 0.07);
        this.tone('triangle', 1650, 880, 0.3, 0.05, 0.05);
        break;
      case 'rhinoceros':
        this.tone('sawtooth', 98, 58, 0.28, 0.1);
        this.noise(0.28, 520, 0.09, 0.02, 1.8);
        break;
      case 'crocodile':
        this.tone('square', 135, 48, 0.14, 0.12);
        this.noise(0.1, 1800, 0.12, 0, 3.0);
        break;
      case 'shark':
        this.tone('square', 120, 52, 0.16, 0.11);
        this.noise(0.16, 950, 0.09, 0.01, 2.0);
        break;
      case 'leopard':
        this.tone('sawtooth', 180, 88, 0.36, 0.09);
        this.noise(0.3, 760, 0.06, 0.02, 2.4);
        break;
      case 'giraffe':
        this.tone('triangle', 185, 142, 0.32, 0.08);
        this.tone('sine', 278, 224, 0.26, 0.05, 0.05);
        break;
      case 'turtle':
        this.noise(0.32, 2600, 0.06, 0, 3.5);
        this.tone('sawtooth', 260, 155, 0.22, 0.04, 0.02);
        break;
      case 'chameleon':
        this.tone('sine', 540, 890, 0.12, 0.07);
        this.tone('triangle', 740, 460, 0.1, 0.05, 0.09);
        break;
      case 'mole':
        this.noise(0.12, 1900, 0.05, 0, 2.8);
        this.noise(0.12, 2200, 0.05, 0.14, 2.8);
        this.tone('sine', 420, 330, 0.14, 0.05, 0.04);
        break;
    }
  }

  public gearClick(): void {
    this.tone('triangle', 320, 190, 0.045, 0.04);
  }

  public buttonClick(): void {
    this.tone('sine', 560, 740, 0.06, 0.05);
  }

  public footstep(heavy = false): void {
    if (heavy) {
      this.tone('sine', 85, 32, 0.24, 0.16);
      this.noise(0.22, 280, 0.11, 0, 1.2);
    } else {
      this.noise(0.06, 520, 0.03, 0, 1.4);
    }
  }

  public chargeTick(power01: number): void {
    this.tone('triangle', 220 + power01 * 480, 250 + power01 * 500, 0.055, 0.035);
  }

  public fire(element: string): void {
    if (element === 'Electric') {
      this.tone('sawtooth', 780, 190, 0.18, 0.1);
      this.noise(0.12, 2800, 0.06, 0, 2.5);
    } else if (element === 'Water') {
      this.tone('triangle', 340, 110, 0.2, 0.11);
      this.noise(0.18, 1200, 0.07, 0.01, 1.6);
    } else {
      this.tone('triangle', 210, 44, 0.24, 0.14);
      this.noise(0.2, 950, 0.1, 0, 1.2);
    }
  }

  public explosion(big = false): void {
    const dur = big ? 0.56 : 0.36;
    this.tone('sine', big ? 110 : 140, 28, dur, big ? 0.2 : 0.15);
    this.noise(dur, big ? 820 : 620, big ? 0.16 : 0.12, 0, 0.9);
  }

  public splash(): void {
    this.noise(0.32, 1600, 0.09, 0, 1.4);
    this.tone('sine', 420, 140, 0.2, 0.05);
  }

  public electricZap(): void {
    this.tone('sawtooth', 980, 280, 0.18, 0.08);
    this.tone('square', 640, 1120, 0.1, 0.05, 0.06);
  }

  public crit(): void {
    this.tone('triangle', 587, 880, 0.18, 0.09);
    this.tone('sine', 880, 1175, 0.26, 0.08, 0.09);
  }

  public bleedAlert(): void {
    this.tone('square', 620, 460, 0.11, 0.06);
    this.tone('square', 520, 420, 0.11, 0.05, 0.13);
  }

  public heal(): void {
    this.tone('sine', 440, 660, 0.16, 0.07);
    this.tone('sine', 660, 880, 0.22, 0.07, 0.1);
  }

  public jump(): void {
    this.tone('triangle', 200, 520, 0.22, 0.08);
  }

  public burrow(): void {
    this.noise(0.28, 380, 0.1, 0, 1.2);
    this.tone('sine', 120, 68, 0.22, 0.08);
  }

  public bite(): void {
    this.tone('square', 170, 55, 0.16, 0.12);
    this.noise(0.12, 1400, 0.11, 0.01, 2.6);
  }

  public turnStart(): void {
    this.tone('triangle', 523, 659, 0.1, 0.06);
    this.tone('triangle', 659, 784, 0.14, 0.05, 0.08);
  }

  public victory(): void {
    this.tone('triangle', 523, 523, 0.18, 0.09, 0);
    this.tone('triangle', 659, 659, 0.18, 0.09, 0.14);
    this.tone('triangle', 784, 784, 0.18, 0.09, 0.28);
    this.tone('triangle', 1046, 1046, 0.42, 0.11, 0.42);
  }

  public defeat(): void {
    this.tone('sawtooth', 330, 294, 0.24, 0.07, 0);
    this.tone('sawtooth', 262, 196, 0.44, 0.08, 0.22);
  }
}
