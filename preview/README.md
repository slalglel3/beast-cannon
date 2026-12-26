# Beast Cannon — Live Motion & HUD Preview

Zero-build interactive HTML5 Canvas preview showcasing all **12 animal robots + WolfPup**, natural biomechanical gaits, periodic roaring/vocalizations, signature special actions, and the eco-mecha **dual-chamber HP | FUEL glass orb** HUD.

## Launch

Run from the **project root** (`/home/slalglel/game/projects/beast-cannon`):

```bash
cd /home/slalglel/game/projects/beast-cannon
python3 -m http.server 8080
```

Then open in your browser:

```
http://localhost:8080/preview/
```

## Features

- **3 Modes**: `Stage Scene` (emerald cliff + animated water + boulder + tree + bush + weather), `Spotlight Studio` (clean inspection view), and `All 12 Parade` (all 12 species + WolfPup moving & roaring simultaneously!).
- **Real Asset Hot-Loading**: Reads `../SharedData/robots.json`, `../SharedData/animations.json`, `../AssetPipeline/specs/robots/<id>.json`, and high-res transparent PNGs from `../AssetPipeline/output/robots/<id>/` (`full.png`, `body.png`, `turret.png`, `head_part.png`, plus `dirt_mound/full.png`). Falls back seamlessly to stylized eco-mecha silhouettes if any image is still missing.
- **Mesh-Strip Organic Articulation**: Animates real sprite cutouts with distinct leg-stride slices, lateral S-wave (Shark/Crocodile), spine flex (Lion/Leopard), neck counter-bob (Giraffe), trunk/ear sway (Elephant), wingbeat/crash-tumble (Eagle), shell retraction (Turtle), soil mound bubbling (Mole), and dramatic Roar/Howl/Trumpet/Screech/Snort/Jaw-Snap bursts!
- **All-Ages Bloodless Design**: Zero red blood anywhere! Shark's `BleedAlert` renders strictly via amber/brass pulsing rim, rotating leak gear icon, and the Left HP chamber shimmer inside the 2-chamber glass orb.
- **Keyboard Shortcuts**: `A`/`D` walk · `W`/`S` aim · `R` roar · `Space` fire · `E` special · `B` bleed alert toggle.
