/* Beast Cannon — Offline CSP-Safe Asset Loader
 * Zero fetch() calls! Strict CSP `connect-src 'none'` compliant:
 * - JSON data & rig specs are statically ES-imported and bundled directly by Vite.
 * - PNG sprites & icons are loaded from `./assets/...` via `new Image()` (`img-src 'self'`).
 */

import rawRobotsJson from '../../SharedData/robots.json';
import rawAnimsJson from '../../SharedData/animations.json';
import rawEmeraldMap from '../../SharedData/maps/emerald_cliff.json';
import rawMangroveMap from '../../SharedData/maps/mangrove_isles.json';
import rawHighlandMap from '../../SharedData/maps/highland_falls.json';
import rawVolcanicMap from '../../SharedData/maps/volcanic_springs.json';

import specLion from '../../AssetPipeline/specs/robots/lion.json';
import specGiraffe from '../../AssetPipeline/specs/robots/giraffe.json';
import specElephant from '../../AssetPipeline/specs/robots/elephant.json';
import specTurtle from '../../AssetPipeline/specs/robots/turtle.json';
import specChameleon from '../../AssetPipeline/specs/robots/chameleon.json';
import specLeopard from '../../AssetPipeline/specs/robots/leopard.json';
import specEagle from '../../AssetPipeline/specs/robots/eagle.json';
import specRhinoceros from '../../AssetPipeline/specs/robots/rhinoceros.json';
import specCrocodile from '../../AssetPipeline/specs/robots/crocodile.json';
import specWolf from '../../AssetPipeline/specs/robots/wolf.json';
import specWolfPup from '../../AssetPipeline/specs/robots/wolf_pup.json';
import specMole from '../../AssetPipeline/specs/robots/mole.json';
import specShark from '../../AssetPipeline/specs/robots/shark.json';

import { ALL_VISUAL_IDS, FALLBACK_MAPS, FALLBACK_ROBOT_DEFS } from './data';
import type {
  ActorVisualId,
  AnimProfile,
  GameAssets,
  MapDef,
  RigSpec,
  RobotDef,
  SpeciesId,
} from './types';

function loadImage(src: string): Promise<HTMLImageElement | null> {
  return new Promise((resolve) => {
    const img = new Image();
    img.decoding = 'async';
    img.onload = () => resolve(img);
    img.onerror = () => resolve(null);
    img.src = src;
  });
}

const RIG_SPECS: Record<ActorVisualId, RigSpec> = {
  lion: specLion as unknown as RigSpec,
  giraffe: specGiraffe as unknown as RigSpec,
  elephant: specElephant as unknown as RigSpec,
  turtle: specTurtle as unknown as RigSpec,
  chameleon: specChameleon as unknown as RigSpec,
  leopard: specLeopard as unknown as RigSpec,
  eagle: specEagle as unknown as RigSpec,
  rhinoceros: specRhinoceros as unknown as RigSpec,
  crocodile: specCrocodile as unknown as RigSpec,
  wolf: specWolf as unknown as RigSpec,
  wolf_pup: specWolfPup as unknown as RigSpec,
  mole: specMole as unknown as RigSpec,
  shark: specShark as unknown as RigSpec,
};

const ICON_NAMES = [
  'icon_basic_cannon',
  'icon_special_shot',
  'icon_ultimate',
  'icon_double_fire',
  'icon_repair_kit',
  'icon_power_up',
  'icon_water_bomb',
  'icon_wind_shift',
  'icon_teleport',
  'icon_bleed_alert',
  'icon_bleed_warning_tri',
  'icon_leak_wave',
  'icon_surface_warning',
  'icon_mode_defense',
  'icon_mode_stealth',
  'icon_mode_jump',
  'icon_mode_flight',
  'icon_mode_bite',
  'icon_mode_burrow',
  'icon_shield',
];

const WEATHER_ICON_NAMES = [
  'weather_clear',
  'weather_rain',
  'weather_gust',
  'weather_high_tide',
  'weather_low_tide',
];

function buildInitialAssets(): GameAssets {
  const robotDefs: Record<SpeciesId, RobotDef> = { ...FALLBACK_ROBOT_DEFS };
  if (Array.isArray(rawRobotsJson)) {
    for (const def of rawRobotsJson) {
      if (def && def.id) {
        robotDefs[def.id as SpeciesId] = def as unknown as RobotDef;
      }
    }
  }

  const maps: Partial<Record<MapDef['mapId'], MapDef>> = {
    emerald_cliff: { ...FALLBACK_MAPS.emerald_cliff, ...(rawEmeraldMap as unknown as Partial<MapDef>), koName: FALLBACK_MAPS.emerald_cliff.koName },
    mangrove_isles: { ...FALLBACK_MAPS.mangrove_isles, ...(rawMangroveMap as unknown as Partial<MapDef>), koName: FALLBACK_MAPS.mangrove_isles.koName },
    highland_falls: { ...FALLBACK_MAPS.highland_falls, ...(rawHighlandMap as unknown as Partial<MapDef>), koName: FALLBACK_MAPS.highland_falls.koName },
    volcanic_springs: { ...FALLBACK_MAPS.volcanic_springs, ...(rawVolcanicMap as unknown as Partial<MapDef>), koName: FALLBACK_MAPS.volcanic_springs.koName },
  };

  const robots: GameAssets['robots'] = {};
  for (const id of ALL_VISUAL_IDS) {
    robots[id] = {
      full: null,
      body: null,
      turret: null,
      head: null,
      spec: RIG_SPECS[id] ?? null,
    };
  }

  return {
    robots,
    robotDefs,
    animProfiles: (rawAnimsJson as unknown as Partial<Record<ActorVisualId, AnimProfile>>) ?? {},
    maps,
    dirtMound: null,
    boulder: null,
    tree: null,
    bush: null,
    icons: {},
    loadedCount: 0,
  };
}

export async function loadGameAssets(onProgress?: (pct: number) => void): Promise<GameAssets> {
  const assets = buildInitialAssets();

  let done = 0;
  const total = 4 + ALL_VISUAL_IDS.length + 1;
  const bump = () => {
    done++;
    onProgress?.(Math.min(100, Math.round((done / total) * 100)));
  };

  const [dirtMound, boulder, tree, bush] = await Promise.all([
    loadImage('./assets/robots/dirt_mound/full.png').finally(bump),
    loadImage('./assets/props/boulder.png').finally(bump),
    loadImage('./assets/props/tree.png').finally(bump),
    loadImage('./assets/props/bush.png').finally(bump),
  ]);

  assets.dirtMound = dirtMound;
  assets.boulder = boulder;
  assets.tree = tree;
  assets.bush = bush;

  const robotPromises = ALL_VISUAL_IDS.map(async (id) => {
    const base = `./assets/robots/${id}`;
    const [full, body, turret, head] = await Promise.all([
      loadImage(`${base}/full.png`),
      loadImage(`${base}/body.png`),
      loadImage(`${base}/turret.png`),
      loadImage(`${base}/head_part.png`),
    ]);
    if (full || body) assets.loadedCount++;
    assets.robots[id] = {
      full,
      body,
      turret,
      head,
      spec: RIG_SPECS[id] ?? null,
    };
    bump();
  });

  const iconPromise = (async () => {
    const entries = await Promise.all([
      ...ICON_NAMES.map(async (name) => [name, await loadImage(`./assets/hud/icons/${name}.png`)] as const),
      ...WEATHER_ICON_NAMES.map(async (name) => [name, await loadImage(`./assets/hud/weather/${name}.png`)] as const),
    ]);
    for (const [k, img] of entries) assets.icons[k] = img;
    bump();
  })();

  await Promise.all([...robotPromises, iconPromise]);
  return assets;
}
