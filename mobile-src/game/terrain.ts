/* Beast Cannon — Destructible 2D Terrain Engine (Uint8Array Mask + Dirty-Rect Offscreen Canvas) */

import type { BlastShape, MapDef, MapId, MaterialCode, WaterBodyDef, WeatherType } from './types';

export const MAT_EMPTY: MaterialCode = 0;
export const MAT_SOIL: MaterialCode = 1;
export const MAT_ROCK: MaterialCode = 2;
export const MAT_MOSS: MaterialCode = 3;
export const MAT_MUD: MaterialCode = 4;
export const MAT_BEDROCK: MaterialCode = 5;

export interface SupportSample {
  grounded: boolean;
  surfaceY: number;
  slopeDeg: number;
  nx: number;
  ny: number;
  material: MaterialCode;
}

interface Palette {
  mossTop: [number, number, number];
  mossMid: [number, number, number];
  soilA: [number, number, number];
  soilB: [number, number, number];
  rock: [number, number, number];
  mud: [number, number, number];
  bedrock: [number, number, number];
  skyTop: string;
  skyMid: string;
  skyBot: string;
  waterTop: string;
  waterBot: string;
  hillFar: string;
  hillMid: string;
}

export const MAP_PALETTES: Record<MapId, Palette> = {
  emerald_cliff: {
    mossTop: [96, 178, 72],
    mossMid: [66, 134, 52],
    soilA: [132, 92, 54],
    soilB: [104, 70, 40],
    rock: [108, 118, 126],
    mud: [82, 66, 48],
    bedrock: [46, 52, 60],
    skyTop: '#2f72b0',
    skyMid: '#6eb4db',
    skyBot: '#d9eff2',
    waterTop: 'rgba(34, 152, 206, 0.78)',
    waterBot: 'rgba(12, 62, 108, 0.94)',
    hillFar: '#598fa0',
    hillMid: '#3d7464',
  },
  mangrove_isles: {
    mossTop: [78, 168, 76],
    mossMid: [50, 118, 56],
    soilA: [118, 86, 52],
    soilB: [88, 62, 36],
    rock: [98, 108, 100],
    mud: [72, 60, 40],
    bedrock: [40, 48, 46],
    skyTop: '#267892',
    skyMid: '#62b8be',
    skyBot: '#e2f2db',
    waterTop: 'rgba(28, 148, 142, 0.78)',
    waterBot: 'rgba(10, 58, 68, 0.94)',
    hillFar: '#4f8c8a',
    hillMid: '#356b59',
  },
  highland_falls: {
    mossTop: [106, 168, 68],
    mossMid: [72, 126, 48],
    soilA: [122, 96, 68],
    soilB: [94, 72, 48],
    rock: [118, 126, 134],
    mud: [82, 74, 62],
    bedrock: [48, 54, 64],
    skyTop: '#3e6d9e',
    skyMid: '#86b5d8',
    skyBot: '#ecf2ef',
    waterTop: 'rgba(54, 168, 224, 0.80)',
    waterBot: 'rgba(18, 72, 122, 0.94)',
    hillFar: '#6b8ea6',
    hillMid: '#48706e',
  },
  volcanic_springs: {
    mossTop: [126, 148, 62],
    mossMid: [88, 102, 46],
    soilA: [98, 78, 66],
    soilB: [74, 56, 46],
    rock: [86, 82, 86],
    mud: [64, 54, 52],
    bedrock: [34, 32, 38],
    skyTop: '#564d68',
    skyMid: '#c4835c',
    skyBot: '#f0cfa0',
    waterTop: 'rgba(58, 186, 178, 0.76)',
    waterBot: 'rgba(18, 86, 98, 0.94)',
    hillFar: '#6a5864',
    hillMid: '#52464b',
  },
};

function seededNoise(x: number, seed: number): number {
  const n = Math.sin(x * 127.1 + seed * 311.7) * 43758.5453123;
  return n - Math.floor(n);
}

function fbm1D(x: number, seed: number): number {
  return (
    Math.sin(x * 0.011 + seed) * 0.5 +
    Math.sin(x * 0.029 + seed * 2.1) * 0.3 +
    Math.sin(x * 0.067 + seed * 3.7) * 0.2
  );
}

export class DestructibleTerrain {
  public readonly width: number;
  public readonly height: number;
  public readonly mapDef: MapDef;
  public readonly palette: Palette;
  public readonly mask: Uint8Array;
  public readonly canvas: HTMLCanvasElement;
  private readonly ctx: CanvasRenderingContext2D;
  private readonly imgData: ImageData;
  public waterBodies: WaterBodyDef[];
  public tideOffsetY = 0;
  public targetTideOffsetY = 0;
  public puddles: Array<{ x: number; minX: number; maxX: number; y: number }> = [];

  constructor(mapDef: MapDef) {
    this.mapDef = mapDef;
    this.width = mapDef.width;
    this.height = mapDef.height;
    this.palette = MAP_PALETTES[mapDef.mapId] || MAP_PALETTES.emerald_cliff;
    this.mask = new Uint8Array(this.width * this.height);
    this.waterBodies = mapDef.waterBodies.map((wb) => ({ ...wb }));

    this.canvas = document.createElement('canvas');
    this.canvas.width = this.width;
    this.canvas.height = this.height;
    const ctx = this.canvas.getContext('2d');
    if (!ctx) throw new Error('Failed to create terrain canvas');
    this.ctx = ctx;
    this.imgData = ctx.createImageData(this.width, this.height);

    this.generate();
    this.renderRect(0, 0, this.width, this.height);
  }

  private sampleBaseHeight(x: number): number {
    const w = this.width;
    const u = x / w;
    const seed = this.mapDef.seed;
    const ripple = fbm1D(x, seed * 0.13) * 18;

    switch (this.mapDef.mapId) {
      case 'emerald_cliff': {
        // Two lush coastal cliffs flanking a central lagoon
        if (u < 0.31) return 325 + Math.sin(u * 14) * 16 + ripple * 0.5;
        if (u < 0.37) {
          const t = (u - 0.31) / 0.06;
          return 330 + t * t * (655 - 330) + ripple * 0.3;
        }
        if (u < 0.63) return 652 + Math.sin(u * 22) * 10 + ripple * 0.4;
        if (u < 0.69) {
          const t = (u - 0.63) / 0.06;
          return 655 - t * t * (655 - 335) + ripple * 0.3;
        }
        return 335 + Math.sin(u * 16) * 16 + ripple * 0.5;
      }
      case 'mangrove_isles': {
        // 4 island arches separated by 3 tidal lagoons
        const islandH = 495;
        const bedH = 650;
        const lagoon = (cx: number, hw: number) => {
          const d = Math.abs(x - cx) / hw;
          if (d >= 1) return 0;
          return Math.cos(d * Math.PI * 0.5);
        };
        const dip = Math.max(lagoon(340, 130), lagoon(770, 140), lagoon(1205, 135));
        return islandH + dip * (bedH - islandH) + ripple * 0.55;
      }
      case 'highland_falls': {
        // High plateau with upper lake -> waterfall cliff drop -> lower river gorge
        if (u < 0.18) return 268 + ripple * 0.5;
        if (u < 0.36) {
          const d = Math.abs(u - 0.27) / 0.09;
          return 270 + Math.max(0, 1 - d * d) * 120 + ripple * 0.3;
        }
        if (u < 0.43) return 278 + ripple * 0.4;
        if (u < 0.52) {
          const t = (u - 0.43) / 0.09;
          const s = t * t * (3 - 2 * t);
          return 280 + s * (628 - 280) + ripple * 0.25;
        }
        if (u < 0.85) return 632 + Math.sin(u * 18) * 12 + ripple * 0.4;
        const t = (u - 0.85) / 0.15;
        return 630 - t * 140 + ripple * 0.4;
      }
      case 'volcanic_springs': {
        // Twin volcanic hot springs flanking a central ridge!
        const spring = (cx: number, hw: number) => {
          const d = Math.abs(x - cx) / hw;
          if (d >= 1) return 0;
          return Math.cos(d * Math.PI * 0.5);
        };
        const ridge = Math.exp(-Math.pow((x - 768) / 170, 2)) * 160;
        const dip = Math.max(spring(420, 130), spring(1115, 130));
        return 468 - ridge + dip * 172 + ripple * 0.5;
      }
    }
  }

  private generate(): void {
    const { width, height, mapDef } = this;
    const bedrockY = height - 22;

    for (let x = 0; x < width; x++) {
      const surfY = Math.round(this.sampleBaseHeight(x));
      const rockStart = surfY + 42 + Math.round(fbm1D(x * 1.4, mapDef.seed + 77) * 18);

      for (let y = 0; y < height; y++) {
        const idx = y * width + x;
        if (y >= bedrockY + Math.round(Math.sin(x * 0.08) * 3)) {
          this.mask[idx] = MAT_BEDROCK;
        } else if (y < surfY) {
          this.mask[idx] = MAT_EMPTY;
        } else if (y < surfY + 12) {
          this.mask[idx] = surfY > mapDef.baseWaterLevelY - 8 ? MAT_MUD : MAT_MOSS;
        } else if (y < rockStart) {
          this.mask[idx] = MAT_SOIL;
        } else {
          this.mask[idx] = MAT_ROCK;
        }
      }
    }
  }

  private colorFor(mat: MaterialCode, x: number, y: number): [number, number, number, number] {
    if (mat === MAT_EMPTY) return [0, 0, 0, 0];
    const p = this.palette;
    const strata = Math.sin(y * 0.14 + Math.sin(x * 0.03) * 1.8);
    const grain = (seededNoise(x * 0.31 + y * 0.17, this.mapDef.seed) - 0.5) * 18;

    let base: [number, number, number];
    if (mat === MAT_MOSS) {
      base = strata > 0.1 ? p.mossTop : p.mossMid;
    } else if (mat === MAT_SOIL) {
      base = strata > 0 ? p.soilA : p.soilB;
    } else if (mat === MAT_ROCK) {
      base = p.rock;
    } else if (mat === MAT_MUD) {
      base = p.mud;
    } else {
      base = p.bedrock;
    }

    // Subtle dark crust along exposed surface edge
    let shade = 1.0;
    if (y > 0 && this.mask[(y - 1) * this.width + x] === MAT_EMPTY) shade = 1.18;
    else if (y > 1 && this.mask[(y - 2) * this.width + x] === MAT_EMPTY) shade = 1.08;
    else if (y < this.height - 1 && this.mask[(y + 1) * this.width + x] === MAT_EMPTY) shade = 0.72;

    const r = Math.max(0, Math.min(255, Math.round(base[0] * shade + grain)));
    const g = Math.max(0, Math.min(255, Math.round(base[1] * shade + grain)));
    const b = Math.max(0, Math.min(255, Math.round(base[2] * shade + grain)));
    return [r, g, b, 255];
  }

  public renderRect(x0: number, y0: number, x1: number, y1: number): void {
    const lx0 = Math.max(0, Math.floor(x0));
    const ly0 = Math.max(0, Math.floor(y0));
    const lx1 = Math.min(this.width, Math.ceil(x1));
    const ly1 = Math.min(this.height, Math.ceil(y1));
    if (lx1 <= lx0 || ly1 <= ly0) return;

    const data = this.imgData.data;
    for (let y = ly0; y < ly1; y++) {
      const row = y * this.width;
      for (let x = lx0; x < lx1; x++) {
        const mat = this.mask[row + x] as MaterialCode;
        const p = (row + x) * 4;
        const [r, g, b, a] = this.colorFor(mat, x, y);
        data[p] = r;
        data[p + 1] = g;
        data[p + 2] = b;
        data[p + 3] = a;
      }
    }
    this.ctx.putImageData(this.imgData, 0, 0, lx0, ly0, lx1 - lx0, ly1 - ly0);
  }

  public getMaterial(x: number, y: number): MaterialCode {
    const ix = Math.floor(x);
    const iy = Math.floor(y);
    if (ix < 0 || ix >= this.width || iy < 0) return MAT_EMPTY;
    if (iy >= this.height) return MAT_BEDROCK;
    return this.mask[iy * this.width + ix] as MaterialCode;
  }

  public isSolid(x: number, y: number): boolean {
    return this.getMaterial(x, y) !== MAT_EMPTY;
  }

  public getSurfaceY(x: number, startY = 0): number {
    const ix = Math.max(0, Math.min(this.width - 1, Math.floor(x)));
    const sy = Math.max(0, Math.floor(startY));
    for (let y = sy; y < this.height; y++) {
      if (this.mask[y * this.width + ix] !== MAT_EMPTY) {
        return y;
      }
    }
    return this.height;
  }

  public sampleSupport(x: number, y: number, radius = 12): SupportSample {
    const ix = Math.max(0, Math.min(this.width - 1, Math.floor(x)));
    const searchStart = Math.max(0, Math.floor(y - radius * 1.4));
    const sy = this.getSurfaceY(ix, searchStart);
    const grounded = sy <= y + 10 && sy < this.height;

    const span = Math.max(6, Math.round(radius * 0.6));
    const yL = this.getSurfaceY(ix - span, Math.max(0, sy - 42));
    const yR = this.getSurfaceY(ix + span, Math.max(0, sy - 42));
    const dx = span * 2;
    const dy = yR - yL;
    const len = Math.hypot(dx, dy) || 1;
    const nx = dy / len;
    const ny = -dx / len;
    const slopeDeg = Math.abs((Math.atan2(dy, dx) * 180) / Math.PI);

    return {
      grounded,
      surfaceY: sy,
      slopeDeg,
      nx,
      ny,
      material: this.getMaterial(ix, Math.min(this.height - 1, sy)),
    };
  }

  public carveCrater(cx: number, cy: number, radius: number, shape: BlastShape = 'Circle'): number {
    const rx = shape === 'EllipseWide' ? radius * 1.35 : shape === 'EllipseTall' ? radius * 0.78 : radius;
    const ry = shape === 'EllipseTall' ? radius * 1.32 : shape === 'EllipseWide' ? radius * 0.76 : radius;
    const x0 = Math.max(0, Math.floor(cx - rx - 4));
    const x1 = Math.min(this.width - 1, Math.ceil(cx + rx + 4));
    const y0 = Math.max(0, Math.floor(cy - ry - 4));
    const y1 = Math.min(this.height - 1, Math.ceil(cy + ry + 4));

    let removed = 0;
    for (let y = y0; y <= y1; y++) {
      const row = y * this.width;
      const dy = (y - cy) / ry;
      for (let x = x0; x <= x1; x++) {
        const dx = (x - cx) / rx;
        const d2 = dx * dx + dy * dy;
        if (d2 <= 1.0) {
          const mat = this.mask[row + x];
          if (mat !== MAT_EMPTY && mat !== MAT_BEDROCK) {
            this.mask[row + x] = MAT_EMPTY;
            removed++;
          }
        }
      }
    }

    if (removed > 0) {
      this.renderRect(x0 - 2, y0 - 2, x1 + 3, y1 + 3);
      // Scorched crater rim highlight
      this.ctx.save();
      this.ctx.globalCompositeOperation = 'source-atop';
      this.ctx.strokeStyle = 'rgba(28, 20, 14, 0.52)';
      this.ctx.lineWidth = 6;
      this.ctx.beginPath();
      this.ctx.ellipse(cx, cy, rx + 1, ry + 1, 0, 0, Math.PI * 2);
      this.ctx.stroke();
      this.ctx.restore();
    }
    return removed;
  }

  public carveTunnel(cx: number, cy: number, radius: number): number {
    const x0 = Math.max(0, Math.floor(cx - radius - 2));
    const x1 = Math.min(this.width - 1, Math.ceil(cx + radius + 2));
    const y0 = Math.max(0, Math.floor(cy - radius - 2));
    const y1 = Math.min(this.height - 1, Math.ceil(cy + radius + 2));
    let removed = 0;
    const r2 = radius * radius;
    for (let y = y0; y <= y1; y++) {
      const row = y * this.width;
      for (let x = x0; x <= x1; x++) {
        const d2 = (x - cx) * (x - cx) + (y - cy) * (y - cy);
        if (d2 <= r2) {
          const mat = this.mask[row + x];
          if (mat === MAT_SOIL || mat === MAT_MOSS || mat === MAT_MUD) {
            this.mask[row + x] = MAT_EMPTY;
            removed++;
          }
        }
      }
    }
    if (removed > 0) this.renderRect(x0 - 2, y0 - 2, x1 + 3, y1 + 3);
    return removed;
  }

  public applyWeatherTide(weather: WeatherType): void {
    const amp = this.mapDef.tideAmplitude;
    if (weather === 'HighTide') this.targetTideOffsetY = -amp;
    else if (weather === 'RainShower') this.targetTideOffsetY = -amp * 0.45;
    else if (weather === 'LowTide') this.targetTideOffsetY = amp * 0.85;
    else this.targetTideOffsetY = 0;
  }

  public updateTide(dt: number): void {
    this.tideOffsetY += (this.targetTideOffsetY - this.tideOffsetY) * Math.min(1, dt * 1.4);
  }

  public getWaterSurfaceAt(x: number): number | null {
    for (const wb of this.waterBodies) {
      if (x >= wb.minX && x <= wb.maxX) {
        return wb.surfaceY + this.tideOffsetY;
      }
    }
    for (const pd of this.puddles) {
      if (x >= pd.minX && x <= pd.maxX) {
        return pd.y;
      }
    }
    return null;
  }

  public isInWater(x: number, y: number): boolean {
    const wy = this.getWaterSurfaceAt(x);
    return wy !== null && y >= wy - 2;
  }

  public addPuddle(cx: number, halfWidth: number): void {
    const surf = this.getSurfaceY(cx, 0);
    this.puddles.push({
      x: cx,
      minX: Math.max(0, cx - halfWidth),
      maxX: Math.min(this.width, cx + halfWidth),
      y: Math.min(this.height - 28, surf - 6),
    });
  }

  public getCurrentBaseWaterLevelY(): number {
    return this.mapDef.baseWaterLevelY + this.tideOffsetY;
  }
}
