#!/usr/bin/env python3
"""Lightweight HSV/NumPy + OpenCV extractor for the Shark cell in animal_robots_12.jpg.

Removes:
  - Cyan/aqua water backdrop and sky above waterline
  - Bottom-right sparkle watermark star
  - Small floating bubble fragments
Preserves:
  - Mechanical great white shark slate-blue dorsal armor, bright white belly, teeth, dorsal cannon.
Zero heavy AI models (Pillow + NumPy + OpenCV only).
"""

from __future__ import annotations

import argparse
from pathlib import Path

import cv2
import numpy as np
from PIL import Image


def extract_shark(
    src_path: Path,
    out_path: Path,
    crop: tuple[int, int, int, int] | None = None,
    strip_watermark: bool = True,
    pad: int = 4,
) -> dict:
    im = Image.open(src_path).convert("RGB")
    if crop is not None:
        im = im.crop(crop)

    rgb = np.array(im, dtype=np.uint8)
    h, w, _ = rgb.shape
    hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
    hh = hsv[:, :, 0].astype(np.int16)  # 0..179
    ss = hsv[:, :, 1].astype(np.int16)  # 0..255
    vv = hsv[:, :, 2].astype(np.int16)  # 0..255

    # Identify clear background candidates seeded from borders:
    # 1) Studio off-white sky above waterline (low saturation, high value)
    is_sky_white = (ss < 28) & (vv > 210)
    # 2) Aqua/turquoise water background (distinctly cyan hue 84..102, moderate+ sat)
    #    Shark's armor is cooler blue-grey (hue ~100..112, lower brightness or darker ink edge).
    is_aqua_water = (hh >= 82) & (hh <= 101) & (ss >= 38) & (vv >= 105)
    # 3) Very pale water foam strips in the upper water band
    is_pale_cyan = (hh >= 78) & (hh <= 106) & (ss >= 14) & (ss < 48) & (vv >= 190)

    bg_candidate = (is_sky_white | is_aqua_water | is_pale_cyan).astype(np.uint8)

    # Flood-fill strictly from image borders so interior shark white belly & highlights stay intact!
    ff_mask = np.zeros((h + 2, w + 2), np.uint8)
    bg_flood = np.zeros((h, w), np.uint8)

    # Collect border pixels that are background candidates
    seeds: list[tuple[int, int]] = []
    for x in range(w):
        if bg_candidate[0, x]:
            seeds.append((x, 0))
        if bg_candidate[h - 1, x]:
            seeds.append((x, h - 1))
    for y in range(h):
        if bg_candidate[y, 0]:
            seeds.append((0, y))
        if bg_candidate[y, w - 1]:
            seeds.append((w - 1, y))

    # Also treat dark/bright blue gradient water strip in bottom 18% connected to border
    for sx, sy in seeds:
        if ff_mask[sy + 1, sx + 1] == 0 and bg_candidate[sy, sx]:
            cv2.floodFill(bg_candidate.copy(), ff_mask, (sx, sy), 2, flags=4 | (255 << 8))

    bg_flood = (ff_mask[1:-1, 1:-1] > 0).astype(np.uint8)

    # Strip bottom-right Gemini sparkle watermark if present (pale star in lower-right 22% corner)
    if strip_watermark:
        wm_x0 = int(w * 0.78)
        wm_y0 = int(h * 0.68)
        corner_region = np.zeros((h, w), dtype=bool)
        corner_region[wm_y0:, wm_x0:] = True
        is_wm_pale = corner_region & (ss < 45) & (vv > 185)
        bg_flood[is_wm_pale] = 1

    fg_mask = (1 - bg_flood).astype(np.uint8)

    # Keep only the single largest connected component (the shark) so water fragments/stars never linger
    num_labels, labels, stats, _ = cv2.connectedComponentsWithStats(fg_mask, connectivity=8)
    if num_labels > 1:
        areas = stats[1:, cv2.CC_STAT_AREA]
        largest_idx = 1 + int(np.argmax(areas))
        fg_mask = (labels == largest_idx).astype(np.uint8)

    # Fill tiny enclosed interior holes (eyes/belly reflections) so no cutouts punch inside shark
    inv = (1 - fg_mask).astype(np.uint8)
    hole_mask = np.zeros((h + 2, w + 2), np.uint8)
    cv2.floodFill(inv, hole_mask, (0, 0), 2, flags=4)
    # Any pixel in inv still == 1 is interior to the shark
    fg_mask[inv == 1] = 1

    # Soft anti-aliased alpha edge + cyan defringe
    alpha = (fg_mask * 255).astype(np.float32)
    alpha = cv2.GaussianBlur(alpha, (3, 3), 0.7)
    alpha = np.where(fg_mask == 1, np.maximum(alpha, 235.0), alpha * 0.45)
    alpha = np.clip(alpha, 0, 255).astype(np.uint8)

    # Subtle cyan/white edge despill on semi-transparent boundary pixels
    out_rgb = rgb.astype(np.float32)
    edge_band = (alpha > 10) & (alpha < 245)
    if np.any(edge_band):
        # Pull cyan fringe slightly toward neutral dark slate outline
        r, g, b = out_rgb[:, :, 0], out_rgb[:, :, 1], out_rgb[:, :, 2]
        cyan_excess = np.maximum(0.0, np.minimum(g, b) - r)
        out_rgb[:, :, 1] = np.where(edge_band, g - cyan_excess * 0.45, g)
        out_rgb[:, :, 2] = np.where(edge_band, b - cyan_excess * 0.45, b)
        # Slightly darken bright white fringe on semi-transparent edge
        luma = 0.299 * out_rgb[:, :, 0] + 0.587 * out_rgb[:, :, 1] + 0.114 * out_rgb[:, :, 2]
        bright_edge = edge_band & (luma > 180)
        out_rgb[bright_edge] *= 0.65

    rgba = np.dstack([np.clip(out_rgb, 0, 255).astype(np.uint8), alpha])

    # Tight crop with small padding
    ys, xs = np.where(alpha > 16)
    if len(xs) > 0:
        x0 = max(0, int(xs.min()) - pad)
        y0 = max(0, int(ys.min()) - pad)
        x1 = min(w, int(xs.max()) + 1 + pad)
        y1 = min(h, int(ys.max()) + 1 + pad)
        rgba = rgba[y0:y1, x0:x1]

    out_path.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(rgba, mode="RGBA").save(out_path)
    return {
        "out": str(out_path),
        "size": [int(rgba.shape[1]), int(rgba.shape[0])],
        "opaque_ratio": round(float((rgba[:, :, 3] > 128).mean()), 4),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="Extract shark robot from water-wave backdrop cleanly.")
    parser.add_argument("src", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--crop", type=int, nargs=4, metavar=("X0", "Y0", "X1", "Y1"), default=None)
    parser.add_argument("--no-strip-watermark", action="store_true")
    parser.add_argument("--pad", type=int, default=4)
    args = parser.parse_args()

    result = extract_shark(
        args.src,
        args.out,
        crop=tuple(args.crop) if args.crop else None,
        strip_watermark=not args.no_strip_watermark,
        pad=args.pad,
    )
    print(f"[extract_shark_water] saved {result['out']} size={result['size']} opaque={result['opaque_ratio']}")


if __name__ == "__main__":
    main()
