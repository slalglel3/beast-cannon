# Beast Cannon — AssetPipeline

All-ages eco-mecha asset extraction, high-resolution HUD synthesis, part rigging, and texture atlas packing pipeline.

> **Zero Heavy Local AI**: Uses only Pillow, NumPy, OpenCV, and `/home/slalglel/.local/bin/concept-asset` offline CV (`extract-backdrop`, `split-parts`, `slice-9`, `pack-atlas`). No `rembg`, `onnxruntime`, or `PyTorch`.

> **All-Ages Bloodless Policy**: Mechanical animal robots never render red blood droplets or splatters. Shark's `BleedStatusEffect` uses amber/brass cracked gear (`icon_bleed_alert.png`), pulsing warning triangle (`icon_bleed_warning_tri.png`), mechanical pressure leak wave (`icon_leak_wave.png`), and the left-chamber orb rim alert (`orb_bleed_rim_alert.png`).

## Directory Layout

```text
AssetPipeline/
├── raw_assets/                   # Original reference sheets (animal_robots_12.jpg, hud_concept_bottom.jpg)
├── raw_highres/                  # Drop-in 1024x1024 white-bg masters (<id>.png) for future upgrades
├── specs/
│   ├── robot_cells.json          # 4x3 grid crop specs for animal_robots_12.jpg
│   ├── hud_layout.json           # Bottom HUD variant, dual-chamber orb & power gauge geometry
│   └── robots/<id>.json          # Normalized pivots (bodyCenter, feetGroundY, turretPivot, muzzleTip, headPivot, etc.)
├── scripts/
│   ├── slice_and_extract.sh      # Runs concept-asset extract-backdrop + extract_shark_water.py on reference sheet
│   ├── extract_shark_water.py    # Lightweight HSV/NumPy + OpenCV water/watermark remover for Shark
│   ├── split_robot_parts.sh      # Offline concept-asset split-parts & part readiness audit
│   ├── slice_hud_elements.sh     # Slices bottom HUD reference + generates crisp HUD/icons/weather/props + slice-9
│   ├── generate_hud_and_props.py # Supersampled PIL/NumPy eco-mecha HUD, Dual-Chamber HP|FUEL Orb, 20 icons, 5 weather, 3 props
│   └── pack_assets.py            # Packs robots + HUD/props atlases, builds rig_manifest.json, mirrors to UnityClient/Assets/_Game/Art/
└── output/
    ├── ref_extract/              # Reference cutouts from animal_robots_12.jpg
    ├── robots/<id>/              # Final RGBA parts: full.png, body.png, turret.png, head_part.png (+ dirt_mound, wolf_pup)
    ├── hud/                      # Gear D-pad, curved power gauge, action slots, dual-chamber orb layers, icons/, weather/, sliced/
    ├── props/                    # boulder.png, tree.png, bush.png
    └── atlas/                    # robots_atlas.{png,json}, hud_props_atlas.{png,json}, rig_manifest.json
```

## Run Full Pipeline

```bash
cd /home/slalglel/game/projects/beast-cannon
./AssetPipeline/scripts/slice_and_extract.sh
./AssetPipeline/scripts/slice_hud_elements.sh
./AssetPipeline/scripts/split_robot_parts.sh
python3 ./AssetPipeline/scripts/pack_assets.py
```

## Drop-In Upgrade Path (1024×1024 ComfyUI / `image-generator`)

When Windows ComfyUI (`:8188`) or cloud `image-generator` is available:
1. Save pure `#FFFFFF`-background side-profile (facing RIGHT) 1024×1024 renders to `AssetPipeline/raw_highres/<id>.png` (for any of the 12 robots, `wolf_pup`, `dirt_mound`, or props `boulder`/`tree`/`bush`).
2. Extract clean transparent RGBA parts (preserving interior whites like teeth, tusks, eagle head, shark belly) into `AssetPipeline/output/robots/<id>/{full,body,turret,head_part}.png` via `concept-asset extract-backdrop` or `split-parts`.
3. Update `AssetPipeline/specs/robots/<id>.json` if silhouettes shifted significantly.
4. Re-run `python3 ./AssetPipeline/scripts/pack_assets.py` to regenerate both atlases, `rig_manifest.json`, and mirror cleanly into `UnityClient/Assets/_Game/Art/`.
