#!/usr/bin/env python3
"""Pack Beast Cannon robots, props, HUD controls, icons, and weather sprites
into texture atlases with unified rig_manifest.json, and mirror into
UnityClient/Assets/_Game/Art/.

Zero heavy AI dependencies (Pillow + stdlib only).
"""

from __future__ import annotations

import argparse
import json
import math
import shutil
from pathlib import Path

from PIL import Image


def shelf_pack(
    entries: list[tuple[str, Path]],
    max_width: int = 2048,
    padding: int = 4,
) -> tuple[Image.Image, dict[str, dict]]:
    """Deterministic height-sorted shelf packer returning (atlas_img, frames_dict)."""
    if not entries:
        empty = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        return empty, {}

    loaded: list[tuple[str, Image.Image]] = []
    for key, path in entries:
        im = Image.open(path).convert("RGBA")
        loaded.append((key, im))

    # Sort tallest first for tight packing
    loaded.sort(key=lambda item: (-item[1].height, -item[1].width, item[0]))

    # First pass: compute layout
    placements: list[tuple[str, Image.Image, int, int]] = []
    cx, cy, shelf_h = padding, padding, 0
    used_w = padding

    for key, im in loaded:
        if cx + im.width + padding > max_width and cx > padding:
            cy += shelf_h + padding
            cx = padding
            shelf_h = 0
        placements.append((key, im, cx, cy))
        cx += im.width + padding
        used_w = max(used_w, cx)
        shelf_h = max(shelf_h, im.height)

    total_h = cy + shelf_h + padding
    atlas_w = max(64, 1 << math.ceil(math.log2(max(used_w, 64))))
    atlas_h = max(64, 1 << math.ceil(math.log2(max(total_h, 64))))
    # Keep width/height tight multiples of 16 if pot would be huge waste
    if atlas_w > used_w * 1.65:
        atlas_w = int(math.ceil(used_w / 16.0) * 16)
    if atlas_h > total_h * 1.65:
        atlas_h = int(math.ceil(total_h / 16.0) * 16)

    atlas = Image.new("RGBA", (atlas_w, atlas_h), (0, 0, 0, 0))
    frames: dict[str, dict] = {}
    for key, im, x, y in placements:
        atlas.paste(im, (x, y))
        frames[key] = {
            "x": x,
            "y": y,
            "w": im.width,
            "h": im.height,
            "u0": round(x / atlas_w, 6),
            "v0": round(y / atlas_h, 6),
            "u1": round((x + im.width) / atlas_w, 6),
            "v1": round((y + im.height) / atlas_h, 6),
        }

    return atlas, frames


def copy_tree_clean(src: Path, dst: Path) -> int:
    if not src.exists():
        return 0
    if dst.exists():
        shutil.rmtree(dst)
    shutil.copytree(src, dst)
    return sum(1 for p in dst.rglob("*") if p.is_file())


def main() -> None:
    parser = argparse.ArgumentParser(description="Pack Beast Cannon atlases and mirror to UnityClient Art.")
    parser.add_argument(
        "--project-root",
        type=Path,
        default=Path("/home/slalglel/game/projects/beast-cannon"),
    )
    parser.add_argument("--allow-ref-fallback", action="store_true")
    args = parser.parse_args()

    root = args.project_root
    pipeline = root / "AssetPipeline"
    robots_dir = pipeline / "output" / "robots"
    robot_specs_dir = pipeline / "specs" / "robots"
    hud_dir = pipeline / "output" / "hud"
    props_dir = pipeline / "output" / "props"
    atlas_dir = pipeline / "output" / "atlas"
    unity_art = root / "UnityClient" / "Assets" / "_Game" / "Art"

    atlas_dir.mkdir(parents=True, exist_ok=True)

    # 1. Gather robot sprites
    expected_robots = [
        "lion", "giraffe", "elephant", "turtle", "chameleon", "leopard",
        "eagle", "rhinoceros", "crocodile", "wolf", "wolf_pup", "mole", "shark", "dirt_mound",
    ]
    robot_entries: list[tuple[str, Path]] = []
    robot_records: dict[str, dict] = {}

    for rid in expected_robots:
        rdir = robots_dir / rid
        if not rdir.exists():
            if args.allow_ref_fallback and (pipeline / "output" / "ref_extract" / f"{rid}.png").exists():
                key = f"robots/{rid}/full"
                robot_entries.append((key, pipeline / "output" / "ref_extract" / f"{rid}.png"))
                robot_records[rid] = {"id": rid, "parts": {"full": key}, "source": "ref_extract"}
            continue

        parts_map: dict[str, str] = {}
        for part_file in sorted(rdir.glob("*.png")):
            stem = part_file.stem
            # Skip intermediate debug images if any
            if stem.startswith("_"):
                continue
            key = f"robots/{rid}/{stem}"
            robot_entries.append((key, part_file))
            parts_map[stem] = f"output/robots/{rid}/{part_file.name}"

        rec: dict = {
            "id": rid,
            "parts": parts_map,
            "atlas_keys": {k: f"robots/{rid}/{k}" for k in parts_map},
            "source": "highres",
        }
        spec_file = robot_specs_dir / f"{rid}.json"
        if spec_file.exists():
            rec["rig"] = json.loads(spec_file.read_text(encoding="utf-8"))
        robot_records[rid] = rec

    # Keep both axes <= 4096 for universal Android/iOS GPU texture compatibility
    robots_atlas, robots_frames = shelf_pack(robot_entries, max_width=3840, padding=6)
    robots_atlas_png = atlas_dir / "robots_atlas.png"
    robots_atlas_json = atlas_dir / "robots_atlas.json"
    robots_atlas.save(robots_atlas_png)
    robots_atlas_json.write_text(
        json.dumps(
            {
                "image": "robots_atlas.png",
                "width": robots_atlas.width,
                "height": robots_atlas.height,
                "frames": robots_frames,
            },
            indent=2,
            ensure_ascii=False,
        ),
        encoding="utf-8",
    )

    # 2. Gather HUD, icons, weather, and props
    hud_prop_entries: list[tuple[str, Path]] = []
    hud_manifest: dict[str, str] = {}
    icon_manifest: dict[str, str] = {}
    weather_manifest: dict[str, str] = {}
    prop_manifest: dict[str, str] = {}

    if hud_dir.exists():
        for p in sorted(hud_dir.glob("*.png")):
            if "preview" in p.stem or p.stem.startswith("ref_"):
                continue
            key = f"hud/{p.stem}"
            hud_prop_entries.append((key, p))
            hud_manifest[p.stem] = key
        for p in sorted((hud_dir / "icons").glob("*.png")) if (hud_dir / "icons").exists() else []:
            key = f"hud/icons/{p.stem}"
            hud_prop_entries.append((key, p))
            icon_manifest[p.stem] = key
        for p in sorted((hud_dir / "weather").glob("*.png")) if (hud_dir / "weather").exists() else []:
            key = f"hud/weather/{p.stem}"
            hud_prop_entries.append((key, p))
            weather_manifest[p.stem] = key

    if props_dir.exists():
        for p in sorted(props_dir.glob("*.png")):
            key = f"props/{p.stem}"
            hud_prop_entries.append((key, p))
            prop_manifest[p.stem] = key

    hp_atlas, hp_frames = shelf_pack(hud_prop_entries, max_width=2048, padding=4)
    hp_atlas_png = atlas_dir / "hud_props_atlas.png"
    hp_atlas_json = atlas_dir / "hud_props_atlas.json"
    hp_atlas.save(hp_atlas_png)
    hp_atlas_json.write_text(
        json.dumps(
            {
                "image": "hud_props_atlas.png",
                "width": hp_atlas.width,
                "height": hp_atlas.height,
                "frames": hp_frames,
            },
            indent=2,
            ensure_ascii=False,
        ),
        encoding="utf-8",
    )

    # 3. Unified rig_manifest.json
    hud_layout_path = pipeline / "specs" / "hud_layout.json"
    hud_layout = json.loads(hud_layout_path.read_text(encoding="utf-8")) if hud_layout_path.exists() else {}

    manifest = {
        "schemaVersion": "2.0",
        "project": "BeastCannon",
        "bloodlessPolicy": {
            "hasVisualBlood": False,
            "rule": "All-ages eco-mecha robots. Shark BleedStatusEffect uses amber/brass leak alert icons & pulsing orb rim only.",
            "bleedIcons": [
                "hud/icons/icon_bleed_alert",
                "hud/icons/icon_bleed_warning_tri",
                "hud/icons/icon_leak_wave",
            ],
            "bleedOrbOverlay": "hud/orb_bleed_rim_alert",
        },
        "atlases": {
            "robots": {
                "image": "atlas/robots_atlas.png",
                "meta": "atlas/robots_atlas.json",
                "width": robots_atlas.width,
                "height": robots_atlas.height,
                "frameCount": len(robots_frames),
            },
            "hudProps": {
                "image": "atlas/hud_props_atlas.png",
                "meta": "atlas/hud_props_atlas.json",
                "width": hp_atlas.width,
                "height": hp_atlas.height,
                "frameCount": len(hp_frames),
            },
        },
        "robots": {},
        "hud": hud_manifest,
        "icons": icon_manifest,
        "weather": weather_manifest,
        "props": prop_manifest,
        "dualChamberOrb": hud_layout.get("dual_chamber_orb", {}),
        "powerGauge": hud_layout.get("power_gauge", {}),
        "frames": {
            "robots": robots_frames,
            "hudProps": hp_frames,
        },
    }

    for rid, rec in robot_records.items():
        manifest["robots"][rid] = {
            **rec,
            "atlasFrames": {
                part_name: robots_frames.get(akey)
                for part_name, akey in rec.get("atlas_keys", {}).items()
            },
        }

    manifest_path = atlas_dir / "rig_manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2, ensure_ascii=False), encoding="utf-8")

    # 4. Mirror cleanly into UnityClient/Assets/_Game/Art/
    unity_art.mkdir(parents=True, exist_ok=True)
    c_atlas = copy_tree_clean(atlas_dir, unity_art / "atlas")
    shutil.copy2(manifest_path, unity_art / "rig_manifest.json")
    c_hud = copy_tree_clean(hud_dir, unity_art / "hud")
    c_props = copy_tree_clean(props_dir, unity_art / "props")
    c_robots = copy_tree_clean(robots_dir, unity_art / "robots") if robots_dir.exists() else 0

    print(
        f"[pack_assets] robots={len(robot_records)} ({len(robots_frames)} sprites, {robots_atlas.width}x{robots_atlas.height}) | "
        f"hud_props={len(hp_frames)} sprites ({hp_atlas.width}x{hp_atlas.height}) | "
        f"mirrored to UnityClient Art: atlas={c_atlas}, hud={c_hud}, props={c_props}, robots={c_robots}"
    )


if __name__ == "__main__":
    main()
