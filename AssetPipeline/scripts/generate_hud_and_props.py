#!/usr/bin/env python3
"""High-resolution eco-mecha HUD, Dual-Chamber HP|FUEL Orb, Icons, Weather & Props generator.

Style matches AssetPipeline/raw_assets/hud_concept_bottom.jpg (bottom variant):
  - Brushed golden brass rims with riveted iron mounts
  - Crisp dark cel-shaded ink outlines (#1C1A17)
  - Supersampled (2x-4x) anti-aliased rendering using Pillow + NumPy
  - STRICT ALL-AGES BLOODLESS RULE: zero red blood droplets/splatters anywhere!
    Shark BleedStatusEffect uses amber/brass cracked gear, warning triangle & leak wave icons.
"""

from __future__ import annotations

import argparse
import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# Palette matching hud_concept_bottom.jpg
INK = (24, 21, 18, 255)
BRASS_HI = (248, 217, 130, 255)
BRASS_MID = (202, 152, 66, 255)
BRASS_LO = (112, 76, 26, 255)
BRASS_DARK = (72, 48, 18, 255)
IRON_HI = (138, 144, 152, 255)
IRON_MID = (78, 84, 92, 255)
IRON_LO = (44, 48, 54, 255)
IRON_DEEP = (26, 28, 32, 255)
CREAM_GLOW = (255, 244, 200, 255)
CREAM_WARM = (252, 216, 128, 255)
AMBER = (255, 176, 32, 255)
AMBER_DEEP = (214, 118, 16, 255)
VIOLET = (164, 86, 255, 255)
TEAL_HI = (94, 238, 224, 255)
TEAL_MID = (28, 172, 184, 255)
TEAL_LO = (16, 86, 108, 255)
EMERALD_HI = (104, 238, 138, 255)
EMERALD_MID = (44, 176, 82, 255)
CORAL_HI = (248, 118, 92, 255)
CORAL_MID = (210, 48, 38, 255)
CORAL_LO = (128, 20, 18, 255)
SKY_HI = (128, 210, 255, 255)
SKY_MID = (56, 142, 220, 255)

FONT_BOLD = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"


def get_font(size: int) -> ImageFont.FreeTypeFont:
    try:
        return ImageFont.truetype(FONT_BOLD, size)
    except OSError:
        return ImageFont.load_default()


def downsample(img: Image.Image, target_size: tuple[int, int]) -> Image.Image:
    return img.resize(target_size, Image.Resampling.LANCZOS)


def draw_rivet(draw: ImageDraw.ImageDraw, cx: float, cy: float, r: float, brass: bool = True) -> None:
    outline_w = max(1, int(r * 0.22))
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=INK)
    ri = r * 0.82
    base = BRASS_MID if brass else IRON_MID
    hi = BRASS_HI if brass else IRON_HI
    lo = BRASS_LO if brass else IRON_LO
    draw.ellipse([cx - ri, cy - ri, cx + ri, cy + ri], fill=lo)
    draw.ellipse([cx - ri * 0.88, cy - ri * 0.88, cx + ri * 0.72, cy + ri * 0.72], fill=base)
    draw.ellipse([cx - ri * 0.62, cy - ri * 0.68, cx + ri * 0.05, cy - ri * 0.05], fill=hi)


def metallic_gradient_rgba(
    w: int,
    h: int,
    top_col: tuple[int, int, int],
    mid_col: tuple[int, int, int],
    bot_col: tuple[int, int, int],
    horizontal: bool = False,
) -> Image.Image:
    t = np.linspace(0.0, 1.0, w if horizontal else h, dtype=np.float32)
    c0, c1, c2 = np.array(top_col), np.array(mid_col), np.array(bot_col)
    rgb = np.zeros((len(t), 3), dtype=np.float32)
    m1 = t <= 0.45
    u1 = t[m1] / 0.45
    rgb[m1] = c0[None, :] * (1 - u1[:, None]) + c1[None, :] * u1[:, None]
    m2 = ~m1
    u2 = (t[m2] - 0.45) / 0.55
    rgb[m2] = c1[None, :] * (1 - u2[:, None]) + c2[None, :] * u2[:, None]
    if horizontal:
        arr = np.broadcast_to(rgb[None, :, :], (h, w, 3)).astype(np.uint8)
    else:
        arr = np.broadcast_to(rgb[:, None, :], (h, w, 3)).astype(np.uint8)
    alpha = np.full((h, w, 1), 255, dtype=np.uint8)
    return Image.fromarray(np.concatenate([arr, alpha], axis=2), mode="RGBA")


def apply_alpha_mask(img: Image.Image, mask: Image.Image) -> Image.Image:
    out = img.copy()
    a = np.minimum(np.array(out.getchannel("A")), np.array(mask.convert("L")))
    out.putalpha(Image.fromarray(a, mode="L"))
    return out


# ---------------------------------------------------------------------------
# 1. GEAR D-PAD (matches hud_concept_bottom.jpg left toothed iron/brass wheel)
# ---------------------------------------------------------------------------
def build_gear_dpad(out_dir: Path) -> None:
    size = 320
    ss = 3
    S = size * ss
    cx = cy = S / 2.0

    # --- gear_dpad_ring.png ---
    ring = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(ring)
    num_teeth = 16
    r_tip = S * 0.465
    r_root = S * 0.395
    pts = []
    for i in range(num_teeth):
        a0 = (i / num_teeth) * 2 * math.pi
        step = (2 * math.pi) / num_teeth
        for frac, rad in [(0.08, r_root), (0.24, r_tip), (0.56, r_tip), (0.72, r_root)]:
            ang = a0 + frac * step
            pts.append((cx + math.cos(ang) * rad, cy + math.sin(ang) * rad))

    # Ink outer shadow/outline
    mask = Image.new("L", (S, S), 0)
    md = ImageDraw.Draw(mask)
    md.polygon(pts, fill=255)
    # Iron metallic body gradient
    iron_grad = metallic_gradient_rgba(S, S, (162, 168, 176), (82, 88, 96), (38, 41, 46))
    gear_body = apply_alpha_mask(iron_grad, mask)

    # Outer thick dark outline behind gear
    outline_mask = mask.filter(ImageFilter.MaxFilter(9))
    outline_layer = Image.new("RGBA", (S, S), INK)
    outline_layer = apply_alpha_mask(outline_layer, outline_mask)
    ring.alpha_composite(outline_layer)
    ring.alpha_composite(gear_body)

    # Beveled inner iron ring & dark recess
    d = ImageDraw.Draw(ring)
    r_rim = S * 0.365
    d.ellipse([cx - r_rim, cy - r_rim, cx + r_rim, cy + r_rim], fill=IRON_LO, outline=INK, width=5)
    r_rim_in = S * 0.335
    d.ellipse([cx - r_rim_in, cy - r_rim_in, cx + r_rim_in, cy + r_rim_in], fill=IRON_MID, outline=IRON_HI, width=4)
    # Inner chamfered track
    r_track = S * 0.312
    d.ellipse([cx - r_track, cy - r_track, cx + r_track, cy + r_track], fill=IRON_DEEP, outline=INK, width=4)

    # Subtle radial bevel lines inside gear ring
    for i in range(num_teeth):
        ang = ((i + 0.40) / num_teeth) * 2 * math.pi
        x0, y0 = cx + math.cos(ang) * (r_root * 0.94), cy + math.sin(ang) * (r_root * 0.94)
        x1, y1 = cx + math.cos(ang) * (r_tip * 0.95), cy + math.sin(ang) * (r_tip * 0.95)
        d.line([(x0, y0), (x1, y1)], fill=(195, 200, 208, 70), width=3)

    # 8 brass rivets around inner collar
    for i in range(8):
        ang = (i / 8.0) * 2 * math.pi + math.pi / 8.0
        draw_rivet(d, cx + math.cos(ang) * (S * 0.348), cy + math.sin(ang) * (S * 0.348), S * 0.013, brass=True)

    # Punch subtle center hole shadow (keeps center ring clean)
    r_brass = S * 0.305
    d.ellipse([cx - r_brass, cy - r_brass, cx + r_brass, cy + r_brass], outline=BRASS_MID, width=6)

    ring_out = downsample(ring, (size, size))
    ring_out.save(out_dir / "gear_dpad_ring.png")

    # --- gear_dpad_arrows.png ---
    arrows = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ad = ImageDraw.Draw(arrows)
    r_pad = S * 0.295
    ad.ellipse([cx - r_pad, cy - r_pad, cx + r_pad, cy + r_pad], fill=(58, 62, 68, 255), outline=INK, width=5)
    # Brushed ring highlight
    ad.ellipse([cx - r_pad * 0.94, cy - r_pad * 0.94, cx + r_pad * 0.94, cy + r_pad * 0.94], outline=(112, 118, 126, 220), width=4)
    # Divider seams
    r_in_ring = S * 0.145
    for ang_deg in [45, 135, 225, 315]:
        ang = math.radians(ang_deg)
        ad.line(
            [
                (cx + math.cos(ang) * r_in_ring, cy + math.sin(ang) * r_in_ring),
                (cx + math.cos(ang) * (r_pad * 0.97), cy + math.sin(ang) * (r_pad * 0.97)),
            ],
            fill=INK,
            width=6,
        )

    # 4 glowing cream-amber triangles
    glow_layer = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow_layer)
    tri_r = S * 0.215
    tri_sz = S * 0.044
    for ang_deg in [-90, 0, 90, 180]:
        ang = math.radians(ang_deg)
        ux, uy = math.cos(ang), math.sin(ang)
        px, py = -uy, ux
        tip = (cx + ux * (tri_r + tri_sz * 1.15), cy + uy * (tri_r + tri_sz * 1.15))
        b1 = (cx + ux * (tri_r - tri_sz * 0.45) + px * tri_sz, cy + uy * (tri_r - tri_sz * 0.45) + py * tri_sz)
        b2 = (cx + ux * (tri_r - tri_sz * 0.45) - px * tri_sz, cy + uy * (tri_r - tri_sz * 0.45) - py * tri_sz)
        gd.polygon([tip, b1, b2], fill=(255, 210, 110, 160))
        ad.polygon([tip, b1, b2], fill=CREAM_WARM, outline=INK, width=4)
        # Inner hot highlight
        t_in = (cx + ux * (tri_r + tri_sz * 0.72), cy + uy * (tri_r + tri_sz * 0.72))
        b1i = (cx + ux * (tri_r - tri_sz * 0.22) + px * tri_sz * 0.56, cy + uy * (tri_r - tri_sz * 0.22) + py * tri_sz * 0.56)
        b2i = (cx + ux * (tri_r - tri_sz * 0.22) - px * tri_sz * 0.56, cy + uy * (tri_r - tri_sz * 0.22) - py * tri_sz * 0.56)
        ad.polygon([t_in, b1i, b2i], fill=CREAM_GLOW)

    glow_layer = glow_layer.filter(ImageFilter.GaussianBlur(10))
    arrows_final = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    arrows_final.alpha_composite(arrows)
    # Soft glow behind arrows? Blend lightly on top so triangles glow warmly
    arrows_final.alpha_composite(glow_layer)
    # Re-draw crisp inner triangles over glow
    af = ImageDraw.Draw(arrows_final)
    for ang_deg in [-90, 0, 90, 180]:
        ang = math.radians(ang_deg)
        ux, uy = math.cos(ang), math.sin(ang)
        px, py = -uy, ux
        tip = (cx + ux * (tri_r + tri_sz * 1.1), cy + uy * (tri_r + tri_sz * 1.1))
        b1 = (cx + ux * (tri_r - tri_sz * 0.42) + px * tri_sz * 0.94, cy + uy * (tri_r - tri_sz * 0.42) + py * tri_sz * 0.94)
        b2 = (cx + ux * (tri_r - tri_sz * 0.42) - px * tri_sz * 0.94, cy + uy * (tri_r - tri_sz * 0.42) - py * tri_sz * 0.94)
        af.polygon([tip, b1, b2], fill=CREAM_WARM, outline=INK, width=4)
        t_in = (cx + ux * (tri_r + tri_sz * 0.65), cy + uy * (tri_r + tri_sz * 0.65))
        b1i = (cx + ux * (tri_r - tri_sz * 0.18) + px * tri_sz * 0.50, cy + uy * (tri_r - tri_sz * 0.18) + py * tri_sz * 0.50)
        b2i = (cx + ux * (tri_r - tri_sz * 0.18) - px * tri_sz * 0.50, cy + uy * (tri_r - tri_sz * 0.18) - py * tri_sz * 0.50)
        af.polygon([t_in, b1i, b2i], fill=CREAM_GLOW)

    # Recessed collar around center button
    af.ellipse([cx - r_in_ring, cy - r_in_ring, cx + r_in_ring, cy + r_in_ring], fill=IRON_DEEP, outline=BRASS_LO, width=5)
    downsample(arrows_final, (size, size)).save(out_dir / "gear_dpad_arrows.png")

    # --- gear_dpad_center_btn.png ---
    bsize = 128
    BS = bsize * ss
    bc = BS / 2.0
    btn = Image.new("RGBA", (BS, BS), (0, 0, 0, 0))
    bd = ImageDraw.Draw(btn)
    bd.ellipse([bc - BS * 0.46, bc - BS * 0.46, bc + BS * 0.46, bc + BS * 0.46], fill=INK)
    brass_m = Image.new("L", (BS, BS), 0)
    ImageDraw.Draw(brass_m).ellipse([bc - BS * 0.42, bc - BS * 0.42, bc + BS * 0.42, bc + BS * 0.42], fill=255)
    btn.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(BS, BS, (248, 217, 130), (194, 142, 56), (96, 66, 22)), brass_m))
    bd = ImageDraw.Draw(btn)
    bd.ellipse([bc - BS * 0.34, bc - BS * 0.34, bc + BS * 0.34, bc + BS * 0.34], fill=INK)
    dome_m = Image.new("L", (BS, BS), 0)
    ImageDraw.Draw(dome_m).ellipse([bc - BS * 0.31, bc - BS * 0.31, bc + BS * 0.31, bc + BS * 0.31], fill=255)
    btn.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(BS, BS, (124, 130, 140), (66, 70, 76), (34, 37, 42)), dome_m))
    bd = ImageDraw.Draw(btn)
    # Glossy crescent highlight
    bd.arc([bc - BS * 0.25, bc - BS * 0.25, bc + BS * 0.25, bc + BS * 0.25], start=205, end=330, fill=(220, 228, 236, 180), width=int(BS * 0.032))
    downsample(btn, (bsize, bsize)).save(out_dir / "gear_dpad_center_btn.png")

    # --- gear_dpad_assembled.png ---
    asm = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    asm.alpha_composite(Image.open(out_dir / "gear_dpad_ring.png"))
    asm.alpha_composite(Image.open(out_dir / "gear_dpad_arrows.png"))
    cb = Image.open(out_dir / "gear_dpad_center_btn.png").resize((94, 94), Image.Resampling.LANCZOS)
    asm.alpha_composite(cb, ((size - 94) // 2, (size - 94) // 2))
    asm.save(out_dir / "gear_dpad_assembled.png")


# ---------------------------------------------------------------------------
# 2. CURVED 0-50-100% POWER GAUGE (matches hud_concept_bottom.jpg)
# ---------------------------------------------------------------------------
def build_power_gauge(out_dir: Path) -> None:
    W, H = 680, 160
    ss = 2
    SW, SH = W * ss, H * ss
    cx, cy = SW * 0.5, SH * 3.88
    r_outer = SH * 3.48
    r_inner = SH * 3.16
    half_ang = 28.0  # degrees

    def arc_pts(r_in: float, r_out: float, a0: float, a1: float, steps: int = 90):
        outer = []
        inner = []
        for i in range(steps + 1):
            ang = math.radians(-90.0 + a0 + (a1 - a0) * (i / steps))
            outer.append((cx + math.cos(ang) * r_out, cy + math.sin(ang) * r_out))
            inner.append((cx + math.cos(ang) * r_in, cy + math.sin(ang) * r_in))
        return outer + inner[::-1]

    # --- power_gauge_frame.png ---
    frame = Image.new("RGBA", (SW, SH), (0, 0, 0, 0))
    d = ImageDraw.Draw(frame)

    # Top trapezoidal label plate ("0%   50%   100%")
    plate_pts = [
        (SW * 0.255, SH * 0.16),
        (SW * 0.285, SH * 0.045),
        (SW * 0.715, SH * 0.045),
        (SW * 0.745, SH * 0.16),
        (SW * 0.755, SH * 0.34),
        (SW * 0.245, SH * 0.34),
    ]
    d.polygon(plate_pts, fill=BRASS_MID, outline=INK, width=5)
    plate_in = [
        (SW * 0.268, SH * 0.165),
        (SW * 0.292, SH * 0.075),
        (SW * 0.708, SH * 0.075),
        (SW * 0.732, SH * 0.165),
        (SW * 0.738, SH * 0.30),
        (SW * 0.262, SH * 0.30),
    ]
    d.polygon(plate_in, fill=(92, 66, 36, 255), outline=BRASS_HI, width=2)

    # Outer dark ink silhouette for curved brass arch
    arch_ink = arc_pts(r_inner - 24, r_outer + 24, -half_ang - 1.8, half_ang + 1.8)
    d.polygon(arch_ink, fill=INK)

    # Main brass bezel
    brass_mask = Image.new("L", (SW, SH), 0)
    ImageDraw.Draw(brass_mask).polygon(arc_pts(r_inner - 17, r_outer + 17, -half_ang - 1.1, half_ang + 1.1), fill=255)
    brass_grad = metallic_gradient_rgba(SW, SH, (248, 217, 130), (192, 144, 58), (104, 70, 24))
    frame.alpha_composite(apply_alpha_mask(brass_grad, brass_mask))

    # Recessed dark trough where fill lives
    d = ImageDraw.Draw(frame)
    d.polygon(arc_pts(r_inner - 2, r_outer + 2, -half_ang, half_ang), fill=(26, 24, 22, 255), outline=INK, width=4)

    # End mounting lugs & rivets
    for side in (-1, 1):
        ang = math.radians(-90.0 + side * (half_ang + 1.2))
        lx = cx + math.cos(ang) * ((r_inner + r_outer) * 0.5)
        ly = cy + math.sin(ang) * ((r_inner + r_outer) * 0.5)
        lr = 28
        d.ellipse([lx - lr - 5, ly - lr - 5, lx + lr + 5, ly + lr + 5], fill=INK)
        d.ellipse([lx - lr, ly - lr, lx + lr, ly + lr], fill=BRASS_MID, outline=BRASS_HI, width=2)
        draw_rivet(d, lx, ly, 10, brass=False)

    # Labels on plate
    font = get_font(int(SH * 0.145))
    for pct, label in [(0.0, "0%"), (0.5, "50%"), (1.0, "100%")]:
        lx = SW * (0.315 + pct * 0.37)
        ly = SH * 0.165
        d.text((lx + 2, ly + 2), label, font=font, fill=INK, anchor="mm")
        d.text((lx, ly), label, font=font, fill=CREAM_GLOW, anchor="mm")

    # Small brass rivets along arch border
    for frac in [0.05, 0.25, 0.5, 0.75, 0.95]:
        a = math.radians(-90.0 + (-half_ang + frac * 2 * half_ang))
        draw_rivet(d, cx + math.cos(a) * (r_outer + 9), cy + math.sin(a) * (r_outer + 9), 5.5, brass=True)
        draw_rivet(d, cx + math.cos(a) * (r_inner - 9), cy + math.sin(a) * (r_inner - 9), 5.5, brass=True)

    # Crisp inner tick marks drawn on top later? Put them on frame with high contrast inside trough edges
    for i in range(0, 21):
        frac = i / 20.0
        a = math.radians(-90.0 + (-half_ang + frac * 2 * half_ang))
        major = (i % 5 == 0)
        t_len = 22 if major else 11
        w_t = 4 if major else 2
        x0, y0 = cx + math.cos(a) * r_inner, cy + math.sin(a) * r_inner
        x1, y1 = cx + math.cos(a) * (r_inner + t_len), cy + math.sin(a) * (r_inner + t_len)
        d.line([(x0, y0), (x1, y1)], fill=(255, 240, 196, 175 if major else 110), width=w_t)

    downsample(frame, (W, H)).save(out_dir / "power_gauge_frame.png")

    # --- power_gauge_fill.png (green -> yellow -> red curved bar) ---
    yy, xx = np.mgrid[0:SH, 0:SW].astype(np.float32)
    dx = xx - cx
    dy = yy - cy
    rr = np.sqrt(dx * dx + dy * dy)
    ang_deg = np.degrees(np.arctan2(dy, dx)) + 90.0
    in_arc = (rr >= r_inner) & (rr <= r_outer) & (ang_deg >= -half_ang) & (ang_deg <= half_ang)
    t = np.clip((ang_deg + half_ang) / (2 * half_ang), 0.0, 1.0)
    # Green (#38C950) -> Amber (#F4B62A) -> Red (#D83628)
    g_col = np.array([56, 201, 80], dtype=np.float32)
    a_col = np.array([244, 182, 42], dtype=np.float32)
    r_col = np.array([216, 54, 40], dtype=np.float32)
    rgb = np.zeros((SH, SW, 3), dtype=np.float32)
    m1 = t <= 0.5
    u1 = t[m1] / 0.5
    rgb[m1] = g_col[None, :] * (1 - u1[:, None]) + a_col[None, :] * u1[:, None]
    m2 = ~m1
    u2 = (t[m2] - 0.5) / 0.5
    rgb[m2] = a_col[None, :] * (1 - u2[:, None]) + r_col[None, :] * u2[:, None]
    # Glossy top highlight & bottom shade along radius
    rn = np.clip((rr - r_inner) / (r_outer - r_inner), 0.0, 1.0)
    shine = np.where(rn > 0.62, 1.0 + 0.34 * ((rn - 0.62) / 0.38), 0.72 + 0.28 * (rn / 0.62))
    rgb = np.clip(rgb * shine[:, :, None], 0, 255).astype(np.uint8)
    alpha = np.where(in_arc, 255, 0).astype(np.uint8)
    fill_img = Image.fromarray(np.dstack([rgb, alpha]), mode="RGBA")
    # Crisp ticks carved lightly on fill
    fd = ImageDraw.Draw(fill_img)
    for i in range(1, 20):
        frac = i / 20.0
        a = math.radians(-90.0 + (-half_ang + frac * 2 * half_ang))
        major = (i % 5 == 0)
        t_len = 22 if major else 12
        x0, y0 = cx + math.cos(a) * r_inner, cy + math.sin(a) * r_inner
        x1, y1 = cx + math.cos(a) * (r_inner + t_len), cy + math.sin(a) * (r_inner + t_len)
        fd.line([(x0, y0), (x1, y1)], fill=(20, 18, 16, 175), width=3 if major else 2)
    downsample(fill_img, (W, H)).save(out_dir / "power_gauge_fill.png")

    # --- power_gauge_needle.png (orange main shot needle) ---
    nw, nh = 48, 112
    NS_W, NS_H = nw * 3, nh * 3
    ndl = Image.new("RGBA", (NS_W, NS_H), (0, 0, 0, 0))
    nd = ImageDraw.Draw(ndl)
    ncx = NS_W / 2.0
    # Thin brass shaft spanning gauge height
    nd.rectangle([ncx - 7, 16, ncx + 7, NS_H - 68], fill=BRASS_HI, outline=INK, width=5)
    # Beveled orange arrowhead at bottom pointing up into gauge
    tri = [(ncx, NS_H - 110), (ncx - 42, NS_H - 22), (ncx, NS_H - 36), (ncx + 42, NS_H - 22)]
    nd.polygon(tri, fill=(246, 128, 38, 255), outline=INK, width=6)
    nd.polygon([(ncx, NS_H - 94), (ncx - 24, NS_H - 34), (ncx, NS_H - 44)], fill=(255, 194, 92, 255))
    downsample(ndl, (nw, nh)).save(out_dir / "power_gauge_needle.png")

    # --- power_gauge_prev_marker.png (green previous-shot marker!) ---
    pmw, pmh = 44, 108
    PS_W, PS_H = pmw * 3, pmh * 3
    pm = Image.new("RGBA", (PS_W, PS_H), (0, 0, 0, 0))
    pd = ImageDraw.Draw(pm)
    pcx = PS_W / 2.0
    pd.rectangle([pcx - 6, 14, pcx + 6, PS_H - 66], fill=(224, 240, 210, 255), outline=INK, width=5)
    gtri = [(pcx, PS_H - 106), (pcx - 38, PS_H - 22), (pcx + 38, PS_H - 22)]
    pd.polygon(gtri, fill=(78, 214, 92, 255), outline=INK, width=6)
    pd.polygon([(pcx, PS_H - 90), (pcx - 20, PS_H - 34), (pcx, PS_H - 34)], fill=(158, 248, 152, 255))
    downsample(pm, (pmw, pmh)).save(out_dir / "power_gauge_prev_marker.png")


# ---------------------------------------------------------------------------
# 3. ACTION SLOT FRAMES + 9-PATCH PANEL + TOP BAR + WIND GAUGE + HUD BACKDROP
# ---------------------------------------------------------------------------
def build_action_slots_and_panels(out_dir: Path) -> None:
    def make_slot(name: str, border_top, border_mid, border_bot, inner_bg, inner_glow=None):
        sz = 128
        S = sz * 3
        im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
        d = ImageDraw.Draw(im)
        r = 44
        # Dark outer outline
        d.rounded_rectangle([8, 8, S - 8, S - 8], radius=r + 4, fill=INK)
        # Beveled frame
        m = Image.new("L", (S, S), 0)
        ImageDraw.Draw(m).rounded_rectangle([20, 20, S - 20, S - 20], radius=r, fill=255)
        im.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(S, S, border_top, border_mid, border_bot), m))
        d = ImageDraw.Draw(im)
        # Inner recess
        d.rounded_rectangle([42, 42, S - 42, S - 42], radius=24, fill=inner_bg, outline=INK, width=6)
        if inner_glow:
            gl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
            ImageDraw.Draw(gl).rounded_rectangle([48, 48, S - 48, S - 48], radius=22, outline=inner_glow, width=10)
            gl = gl.filter(ImageFilter.GaussianBlur(7))
            im.alpha_composite(gl)
        d = ImageDraw.Draw(im)
        # 4 corner rivets
        for rx, ry in [(34, 34), (S - 34, 34), (34, S - 34), (S - 34, S - 34)]:
            draw_rivet(d, rx, ry, 8.5, brass=True)
        downsample(im, (sz, sz)).save(out_dir / name)

    make_slot("action_slot_frame.png", (174, 178, 184), (96, 102, 110), (46, 50, 56), (34, 38, 44, 245))
    make_slot(
        "action_slot_frame_active.png",
        (252, 224, 134),
        (218, 162, 62),
        (132, 86, 26),
        (54, 42, 28, 248),
        inner_glow=(255, 206, 84, 220),
    )
    make_slot("action_slot_frame_cooldown.png", (102, 108, 114), (60, 64, 70), (34, 36, 40), (22, 24, 28, 245))

    # --- panel_9patch.png ---
    sz = 128
    S = sz * 2
    p = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(p)
    d.rounded_rectangle([4, 4, S - 4, S - 4], radius=34, fill=INK)
    bm = Image.new("L", (S, S), 0)
    ImageDraw.Draw(bm).rounded_rectangle([12, 12, S - 12, S - 12], radius=28, fill=255)
    p.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(S, S, (238, 204, 116), (178, 132, 54), (96, 66, 24)), bm))
    d = ImageDraw.Draw(p)
    d.rounded_rectangle([24, 24, S - 24, S - 24], radius=18, fill=(38, 42, 48, 242), outline=INK, width=4)
    for rx, ry in [(26, 26), (S - 26, 26), (26, S - 26), (S - 26, S - 26)]:
        draw_rivet(d, rx, ry, 7.5, brass=True)
    downsample(p, (sz, sz)).save(out_dir / "panel_9patch.png")

    # --- hud_bar_backdrop.png ---
    W, H = 1024, 220
    bg = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(bg)
    rail_pts = [(120, 74), (904, 74), (984, 136), (984, 212), (40, 212), (40, 136)]
    d.polygon(rail_pts, fill=INK)
    rm = Image.new("L", (W, H), 0)
    ImageDraw.Draw(rm).polygon([(124, 80), (900, 80), (976, 138), (976, 206), (48, 206), (48, 138)], fill=255)
    bg.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(W, H, (124, 96, 56), (72, 58, 42), (38, 34, 30)), rm))
    d = ImageDraw.Draw(bg)
    # Recessed dark center plate for slots
    d.rounded_rectangle([248, 114, 776, 202], radius=14, fill=(28, 30, 34, 245), outline=BRASS_LO, width=3)
    # Brass edge trim
    d.line([(124, 82), (900, 82)], fill=BRASS_HI, width=4)
    d.line([(48, 204), (976, 204)], fill=BRASS_DARK, width=4)
    for rx in range(268, 760, 80):
        draw_rivet(d, rx, 98, 5, brass=True)
    bg.save(out_dir / "hud_bar_backdrop.png")

    # --- turn_bar_frame.png ---
    TW, TH = 800, 88
    tb = Image.new("RGBA", (TW, TH), (0, 0, 0, 0))
    td = ImageDraw.Draw(tb)
    td.rounded_rectangle([6, 6, TW - 6, TH - 6], radius=24, fill=INK)
    tm = Image.new("L", (TW, TH), 0)
    ImageDraw.Draw(tm).rounded_rectangle([11, 11, TW - 11, TH - 11], radius=20, fill=255)
    tb.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(TW, TH, (228, 194, 112), (168, 124, 48), (92, 64, 24)), tm))
    td = ImageDraw.Draw(tb)
    td.rounded_rectangle([18, 18, TW - 18, TH - 18], radius=14, fill=(32, 36, 42, 242), outline=INK, width=3)
    for rx, ry in [(26, 26), (TW - 26, 26), (26, TH - 26), (TW - 26, TH - 26)]:
        draw_rivet(td, rx, ry, 5, brass=True)
    tb.save(out_dir / "turn_bar_frame.png")

    # --- wind_gauge_frame.png ---
    WW, WH = 220, 72
    wg = Image.new("RGBA", (WW, WH), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wg)
    wd.rounded_rectangle([4, 4, WW - 4, WH - 4], radius=22, fill=INK)
    wm = Image.new("L", (WW, WH), 0)
    ImageDraw.Draw(wm).rounded_rectangle([8, 8, WW - 8, WH - 8], radius=18, fill=255)
    wg.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(WW, WH, (238, 206, 122), (178, 132, 52), (96, 68, 24)), wm))
    wd = ImageDraw.Draw(wg)
    wd.rounded_rectangle([14, 14, WW - 14, WH - 14], radius=12, fill=(30, 38, 46, 242), outline=INK, width=3)
    wd.line([(WW // 2, 18), (WW // 2, WH - 18)], fill=(120, 142, 160, 140), width=2)
    wg.save(out_dir / "wind_gauge_frame.png")


# ---------------------------------------------------------------------------
# 4. DUAL-CHAMBER GLASS ORB (LEFT: HP | BRASS DIVIDER | RIGHT: FUEL)
# ---------------------------------------------------------------------------
def build_dual_chamber_orb(out_dir: Path) -> None:
    size = 320
    ss = 3
    S = size * ss
    cx = cy = S / 2.0
    r_outer = S * 0.455
    r_bezel_in = S * 0.382
    r_glass = S * 0.376
    div_w = 14 * ss
    half_div = div_w / 2.0

    # --- orb_backplate.png (dark recessed interior glass cavity) ---
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    rr = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    in_glass = rr <= r_glass
    rn = np.clip(rr / r_glass, 0.0, 1.0)
    # Recessed moody glass gradient (lighter near upper-left, dark concave wall near rim)
    d_ul = np.sqrt((xx - (cx - r_glass * 0.25)) ** 2 + (yy - (cy - r_glass * 0.25)) ** 2) / r_glass
    base_v = np.clip(82 - d_ul * 46 - (rn ** 3) * 34, 18, 92)
    rgb = np.stack([base_v * 0.92, base_v * 0.96, base_v * 1.08], axis=-1).astype(np.uint8)
    alpha = np.where(in_glass, 245, 0).astype(np.uint8)
    back = Image.fromarray(np.dstack([rgb, alpha]), mode="RGBA")
    downsample(back, (size, size)).save(out_dir / "orb_backplate.png")

    # --- orb_liquid_hp_mask.png (LEFT chamber pure white alpha mask) ---
    hp_mask = (rr <= r_glass - 2) & (xx <= cx - half_div + 1)
    hp_m_img = Image.fromarray(np.where(hp_mask, 255, 0).astype(np.uint8), mode="L")
    hp_m_rgba = Image.new("RGBA", (S, S), (255, 255, 255, 255))
    hp_m_rgba.putalpha(hp_m_img)
    downsample(hp_m_rgba, (size, size)).save(out_dir / "orb_liquid_hp_mask.png")

    # --- orb_liquid_fuel_mask.png (RIGHT chamber pure white alpha mask) ---
    fuel_mask = (rr <= r_glass - 2) & (xx >= cx + half_div - 1)
    fuel_m_img = Image.fromarray(np.where(fuel_mask, 255, 0).astype(np.uint8), mode="L")
    fuel_m_rgba = Image.new("RGBA", (S, S), (255, 255, 255, 255))
    fuel_m_rgba.putalpha(fuel_m_img)
    downsample(fuel_m_rgba, (size, size)).save(out_dir / "orb_liquid_fuel_mask.png")

    # --- orb_divider_brass.png (vertical riveted brass divider bar) ---
    div = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    dd = ImageDraw.Draw(div)
    top_y = cy - r_glass - 4
    bot_y = cy + r_glass + 4
    # Outer dark ink edge
    dd.rectangle([cx - half_div - 5, top_y, cx + half_div + 5, bot_y], fill=INK)
    # Horizontal metallic sheen across vertical brass divider
    dm = Image.new("L", (S, S), 0)
    ImageDraw.Draw(dm).rectangle([cx - half_div, top_y + 2, cx + half_div, bot_y - 2], fill=255)
    div.alpha_composite(apply_alpha_mask(metallic_gradient_rgba(S, S, (124, 84, 28), (248, 217, 130), (104, 68, 22), horizontal=True), dm))
    dd = ImageDraw.Draw(div)
    # Specular vertical crease line
    dd.line([(cx - half_div * 0.35, top_y + 12), (cx - half_div * 0.35, bot_y - 12)], fill=(255, 245, 204, 210), width=4)
    # Top & bottom bolted flange caps locking divider into housing bezel
    for cap_y in (cy - r_glass + 6, cy + r_glass - 6):
        dd.rounded_rectangle([cx - half_div * 1.9, cap_y - 18, cx + half_div * 1.9, cap_y + 18], radius=8, fill=BRASS_MID, outline=INK, width=5)
        draw_rivet(dd, cx, cap_y, 9, brass=False)
    # 3 micro rivets along vertical spine
    for ry in (cy - r_glass * 0.52, cy, cy + r_glass * 0.52):
        draw_rivet(dd, cx, ry, 7, brass=True)
    downsample(div, (size, size)).save(out_dir / "orb_divider_brass.png")

    # --- orb_housing_rim.png (bolted golden brass bezel ring) ---
    rim = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    # Subtle side iron mounting bracket on lower-left (matching hud_concept_bottom.jpg)
    rd.polygon(
        [
            (cx - r_outer * 1.01, cy - S * 0.08),
            (cx - r_outer * 0.90, cy - S * 0.08),
            (cx - r_outer * 0.90, cy + S * 0.14),
            (cx - r_outer * 1.01, cy + S * 0.14),
        ],
        fill=IRON_MID,
        outline=INK,
        width=6,
    )
    # Outer dark outline ring ONLY (transparent inside r_bezel_in so glass & dual chambers show through!)
    ink_ring_m = Image.new("L", (S, S), 0)
    imd = ImageDraw.Draw(ink_ring_m)
    imd.ellipse([cx - r_outer - 8, cy - r_outer - 8, cx + r_outer + 8, cy + r_outer + 8], fill=255)
    imd.ellipse([cx - r_bezel_in + 6, cy - r_bezel_in + 6, cx + r_bezel_in - 6, cy + r_bezel_in - 6], fill=0)
    rim.alpha_composite(apply_alpha_mask(Image.new("RGBA", (S, S), INK), ink_ring_m))
    # Golden brass ring gradient
    rm = Image.new("L", (S, S), 0)
    rmd = ImageDraw.Draw(rm)
    rmd.ellipse([cx - r_outer, cy - r_outer, cx + r_outer, cy + r_outer], fill=255)
    rmd.ellipse([cx - r_bezel_in, cy - r_bezel_in, cx + r_bezel_in, cy + r_bezel_in], fill=0)
    brass_ring = apply_alpha_mask(metallic_gradient_rgba(S, S, (252, 224, 138), (206, 154, 62), (112, 74, 24)), rm)
    rim.alpha_composite(brass_ring)
    rd = ImageDraw.Draw(rim)
    # Inner chamfer outline
    rd.ellipse([cx - r_bezel_in, cy - r_bezel_in, cx + r_bezel_in, cy + r_bezel_in], outline=INK, width=7)
    rd.ellipse([cx - r_bezel_in - 8, cy - r_bezel_in - 8, cx + r_bezel_in + 8, cy + r_bezel_in + 8], outline=BRASS_HI, width=4)
    # 8 perimeter rivets
    for i in range(8):
        ang = math.radians(i * 45 + 22.5)
        draw_rivet(rd, cx + math.cos(ang) * (r_bezel_in + (r_outer - r_bezel_in) * 0.54), cy + math.sin(ang) * (r_bezel_in + (r_outer - r_bezel_in) * 0.54), S * 0.017, brass=False)
    downsample(rim, (size, size)).save(out_dir / "orb_housing_rim.png")

    # --- orb_glass_overlay.png (glossy dome specular reflection) ---
    glass = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    gld = ImageDraw.Draw(glass)
    # Big upper-left glossy curved specular sweep
    gld.ellipse([cx - r_glass * 0.72, cy - r_glass * 0.78, cx + r_glass * 0.18, cy - r_glass * 0.16], fill=(255, 255, 255, 92))
    gld.ellipse([cx - r_glass * 0.56, cy - r_glass * 0.72, cx - r_glass * 0.18, cy - r_glass * 0.44], fill=(255, 255, 255, 165))
    # Secondary right rim reflection arc
    gld.arc([cx - r_glass * 0.88, cy - r_glass * 0.88, cx + r_glass * 0.88, cy + r_glass * 0.88], start=305, end=355, fill=(225, 248, 255, 145), width=14)
    # Bottom caustic gleam
    gld.arc([cx - r_glass * 0.84, cy - r_glass * 0.84, cx + r_glass * 0.84, cy + r_glass * 0.84], start=58, end=122, fill=(255, 255, 255, 80), width=12)
    glass = glass.filter(ImageFilter.GaussianBlur(4))
    # Clip strictly to r_glass
    g_mask = Image.fromarray(np.where(rr <= r_glass, 255, 0).astype(np.uint8), mode="L")
    glass = apply_alpha_mask(glass, g_mask)
    downsample(glass, (size, size)).save(out_dir / "orb_glass_overlay.png")

    # --- orb_bleed_rim_alert.png (BLOODLESS amber/violet leak alert on LEFT HP chamber!) ---
    alert = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ald = ImageDraw.Draw(alert)
    # Glowing amber-gold left-hemisphere hazard rim (ZERO red blood!)
    ald.arc([cx - r_bezel_in - 6, cy - r_bezel_in - 6, cx + r_bezel_in + 6, cy + r_bezel_in + 6], start=90, end=270, fill=(255, 184, 38, 245), width=26)
    ald.arc([cx - r_bezel_in + 10, cy - r_bezel_in + 10, cx + r_bezel_in - 10, cy + r_bezel_in - 10], start=94, end=266, fill=(182, 92, 255, 200), width=14)
    # Subtle outer chevron warning notches on left rim
    for ang_deg in [120, 150, 180, 210, 240]:
        a = math.radians(ang_deg)
        ux, uy = math.cos(a), math.sin(a)
        p0 = (cx + ux * (r_outer - 2), cy + uy * (r_outer - 2))
        p1 = (cx + ux * (r_outer + 26) - uy * 14, cy + uy * (r_outer + 26) + ux * 14)
        p2 = (cx + ux * (r_outer + 26) + uy * 14, cy + uy * (r_outer + 26) - ux * 14)
        ald.polygon([p0, p1, p2], fill=AMBER, outline=INK, width=4)
    alert = alert.filter(ImageFilter.GaussianBlur(3))
    ald2 = ImageDraw.Draw(alert)
    ald2.arc([cx - r_bezel_in - 4, cy - r_bezel_in - 4, cx + r_bezel_in + 4, cy + r_bezel_in + 4], start=92, end=268, fill=(255, 214, 72, 255), width=10)
    downsample(alert, (size, size)).save(out_dir / "orb_bleed_rim_alert.png")

    # --- orb_dual_preview.png (composite showcase with Left HP 70% | Right FUEL 84%) ---
    comp = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    comp.alpha_composite(Image.open(out_dir / "orb_backplate.png"))

    # Synthesize sample liquid waves for preview
    py, px = np.mgrid[0:size, 0:size].astype(np.float32)
    hp_level_y = 160 + 122 - (122 * 2 * 0.68) + np.sin(px * 0.085) * 6.5
    fuel_level_y = 160 + 122 - (122 * 2 * 0.82) + np.sin(px * 0.085 + 1.8) * 5.5

    hp_liq = np.zeros((size, size, 4), dtype=np.uint8)
    hp_t = np.clip((py - hp_level_y) / 170.0, 0.0, 1.0)
    hp_liq[:, :, 0] = np.clip(248 - hp_t * 105, 0, 255).astype(np.uint8)
    hp_liq[:, :, 1] = np.clip(98 - hp_t * 78, 0, 255).astype(np.uint8)
    hp_liq[:, :, 2] = np.clip(82 - hp_t * 62, 0, 255).astype(np.uint8)
    hp_liq[:, :, 3] = np.where(py >= hp_level_y, 240, 0).astype(np.uint8)
    # Meniscus foam highlight
    hp_foam = (py >= hp_level_y) & (py < hp_level_y + 4.0)
    hp_liq[hp_foam] = (255, 198, 178, 255)
    hp_layer = apply_alpha_mask(Image.fromarray(hp_liq, mode="RGBA"), Image.open(out_dir / "orb_liquid_hp_mask.png").getchannel("A"))
    comp.alpha_composite(hp_layer)

    fuel_liq = np.zeros((size, size, 4), dtype=np.uint8)
    ft = np.clip((py - fuel_level_y) / 200.0, 0.0, 1.0)
    fuel_liq[:, :, 0] = np.clip(78 - ft * 62, 0, 255).astype(np.uint8)
    fuel_liq[:, :, 1] = np.clip(236 - ft * 128, 0, 255).astype(np.uint8)
    fuel_liq[:, :, 2] = np.clip(224 - ft * 92, 0, 255).astype(np.uint8)
    fuel_liq[:, :, 3] = np.where(py >= fuel_level_y, 240, 0).astype(np.uint8)
    fuel_foam = (py >= fuel_level_y) & (py < fuel_level_y + 4.0)
    fuel_liq[fuel_foam] = (206, 255, 250, 255)
    fuel_layer = apply_alpha_mask(Image.fromarray(fuel_liq, mode="RGBA"), Image.open(out_dir / "orb_liquid_fuel_mask.png").getchannel("A"))
    comp.alpha_composite(fuel_layer)

    # Small bubbles inside chambers
    cd = ImageDraw.Draw(comp)
    for bx, by, br in [(108, 178, 4), (124, 206, 6), (92, 214, 3), (198, 166, 4), (218, 194, 5), (206, 224, 3)]:
        cd.ellipse([bx - br, by - br, bx + br, by + br], outline=(255, 255, 255, 195), width=2)

    comp.alpha_composite(Image.open(out_dir / "orb_divider_brass.png"))
    comp.alpha_composite(Image.open(out_dir / "orb_glass_overlay.png"))
    comp.alpha_composite(Image.open(out_dir / "orb_housing_rim.png"))

    # Crisp subtle embossed chamber tags for preview clarity
    cd = ImageDraw.Draw(comp)
    f = get_font(19)
    for lx, txt in [(112, "HP"), (208, "FUEL")]:
        cd.text((lx + 1, 108), txt, font=f, fill=INK, anchor="mm")
        cd.text((lx, 107), txt, font=f, fill=(255, 246, 214, 235), anchor="mm")
    comp.save(out_dir / "orb_dual_preview.png")


# ---------------------------------------------------------------------------
# 5. CRISP ECO-MECHA ICONS (20 icons, 128x128 RGBA, 4x supersampled)
# ---------------------------------------------------------------------------
def _icon_canvas(ss: int = 4, size: int = 128) -> tuple[Image.Image, ImageDraw.ImageDraw, int]:
    S = size * ss
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im), S


def _gear_polygon(cx: float, cy: float, r_in: float, r_out: float, teeth: int) -> list[tuple[float, float]]:
    pts = []
    for i in range(teeth):
        a0 = (i / teeth) * 2 * math.pi
        st = (2 * math.pi) / teeth
        for frac, rad in [(0.08, r_in), (0.25, r_out), (0.55, r_out), (0.72, r_in)]:
            a = a0 + frac * st
            pts.append((cx + math.cos(a) * rad, cy + math.sin(a) * rad))
    return pts


def build_icons(icons_dir: Path) -> None:
    icons_dir.mkdir(parents=True, exist_ok=True)
    SZ = 128

    # 1. basic_cannon (classic iron cannonball + bold warm orange flame trail)
    im, d, S = _icon_canvas()
    # Outer flame plume bottom-left
    d.polygon([(S * 0.08, S * 0.90), (S * 0.24, S * 0.44), (S * 0.56, S * 0.76)], fill=(255, 118, 22, 255), outline=INK, width=14)
    d.polygon([(S * 0.16, S * 0.82), (S * 0.28, S * 0.52), (S * 0.48, S * 0.72)], fill=(255, 194, 48, 255))
    d.polygon([(S * 0.24, S * 0.74), (S * 0.32, S * 0.58), (S * 0.42, S * 0.68)], fill=(255, 242, 168, 255))
    # Iron cannonball
    d.ellipse([S * 0.28, S * 0.16, S * 0.86, S * 0.74], fill=IRON_LO, outline=INK, width=16)
    d.ellipse([S * 0.33, S * 0.21, S * 0.79, S * 0.67], fill=IRON_MID)
    d.ellipse([S * 0.40, S * 0.27, S * 0.58, S * 0.43], fill=(214, 222, 232, 240))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_basic_cannon.png")

    # 2. special_shot (red/silver rocket matching hud_concept_bottom.jpg!)
    im, d, S = _icon_canvas()
    # Exhaust flame
    d.polygon([(S * 0.14, S * 0.86), (S * 0.26, S * 0.54), (S * 0.44, S * 0.72)], fill=(255, 146, 26, 255), outline=INK, width=12)
    d.polygon([(S * 0.22, S * 0.78), (S * 0.30, S * 0.60), (S * 0.38, S * 0.68)], fill=(255, 236, 128, 255))
    # Rocket body rotated 45 deg
    body = [(S * 0.30, S * 0.58), (S * 0.60, S * 0.28), (S * 0.82, S * 0.18), (S * 0.72, S * 0.40), (S * 0.42, S * 0.70)]
    d.polygon(body, fill=(214, 220, 228, 255), outline=INK, width=14)
    # Red nose cone
    d.polygon([(S * 0.60, S * 0.28), (S * 0.82, S * 0.18), (S * 0.72, S * 0.40)], fill=CORAL_MID, outline=INK, width=12)
    # Red fins
    d.polygon([(S * 0.30, S * 0.58), (S * 0.18, S * 0.48), (S * 0.40, S * 0.46)], fill=CORAL_MID, outline=INK, width=10)
    d.polygon([(S * 0.42, S * 0.70), (S * 0.52, S * 0.82), (S * 0.54, S * 0.60)], fill=CORAL_MID, outline=INK, width=10)
    # Porthole window
    d.ellipse([S * 0.48, S * 0.40, S * 0.60, S * 0.52], fill=SKY_HI, outline=INK, width=9)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_special_shot.png")

    # 3. ultimate (golden burst gear-star)
    im, d, S = _icon_canvas()
    c = S * 0.5
    pts = []
    for i in range(16):
        a = math.radians(i * 22.5 - 90)
        r = S * (0.44 if i % 2 == 0 else 0.23)
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=AMBER, outline=INK, width=14)
    d.ellipse([c - S * 0.18, c - S * 0.18, c + S * 0.18, c + S * 0.18], fill=CREAM_GLOW, outline=INK, width=10)
    d.ellipse([c - S * 0.09, c - S * 0.09, c + S * 0.09, c + S * 0.09], fill=(255, 255, 255, 255))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_ultimate.png")

    # 4. double_fire (twin flaming shells + x2 badge)
    im, d, S = _icon_canvas()
    for ox, oy in [(-S * 0.14, S * 0.06), (S * 0.14, -S * 0.10)]:
        d.polygon([(S * 0.22 + ox, S * 0.72 + oy), (S * 0.36 + ox, S * 0.44 + oy), (S * 0.52 + ox, S * 0.56 + oy)], fill=(255, 134, 28, 255), outline=INK, width=10)
        d.ellipse([S * 0.36 + ox, S * 0.34 + oy, S * 0.68 + ox, S * 0.66 + oy], fill=IRON_MID, outline=INK, width=12)
        d.ellipse([S * 0.42 + ox, S * 0.40 + oy, S * 0.54 + ox, S * 0.52 + oy], fill=(224, 232, 240, 230))
    d.rounded_rectangle([S * 0.56, S * 0.58, S * 0.92, S * 0.90], radius=24, fill=AMBER, outline=INK, width=12)
    d.text((S * 0.74, S * 0.74), "x2", font=get_font(int(S * 0.20)), fill=INK, anchor="mm")
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_double_fire.png")

    # 5. repair_kit (emerald energy canister + mechanical wrench — bloodless eco-repair!)
    im, d, S = _icon_canvas()
    d.rounded_rectangle([S * 0.20, S * 0.24, S * 0.80, S * 0.86], radius=48, fill=EMERALD_MID, outline=INK, width=16)
    d.rounded_rectangle([S * 0.32, S * 0.12, S * 0.68, S * 0.30], radius=18, fill=BRASS_MID, outline=INK, width=12)
    # Crisp white + emblem
    d.rectangle([S * 0.43, S * 0.39, S * 0.57, S * 0.71], fill=(242, 255, 244, 255), outline=INK, width=8)
    d.rectangle([S * 0.34, S * 0.48, S * 0.66, S * 0.62], fill=(242, 255, 244, 255), outline=INK, width=8)
    # Shine
    d.ellipse([S * 0.28, S * 0.34, S * 0.37, S * 0.56], fill=(192, 255, 206, 175))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_repair_kit.png")

    # 6. shield (beveled steel-cyan armor shield)
    im, d, S = _icon_canvas()
    sh = [(S * 0.50, S * 0.10), (S * 0.84, S * 0.24), (S * 0.80, S * 0.58), (S * 0.50, S * 0.90), (S * 0.20, S * 0.58), (S * 0.16, S * 0.24)]
    d.polygon(sh, fill=SKY_MID, outline=INK, width=16)
    sh_in = [(S * 0.50, S * 0.20), (S * 0.75, S * 0.30), (S * 0.72, S * 0.56), (S * 0.50, S * 0.80), (S * 0.28, S * 0.56), (S * 0.25, S * 0.30)]
    d.polygon(sh_in, fill=(214, 224, 236, 255), outline=INK, width=10)
    # Half bright bevel
    d.polygon([(S * 0.50, S * 0.20), (S * 0.50, S * 0.80), (S * 0.28, S * 0.56), (S * 0.25, S * 0.30)], fill=(244, 250, 255, 255))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_shield.png")

    # 7. power_up (golden upward arrow matching hud_concept_bottom.jpg!)
    im, d, S = _icon_canvas()
    d.ellipse([S * 0.12, S * 0.12, S * 0.88, S * 0.88], fill=(255, 168, 24, 110))
    arr = [
        (S * 0.50, S * 0.12),
        (S * 0.84, S * 0.50),
        (S * 0.65, S * 0.50),
        (S * 0.65, S * 0.86),
        (S * 0.35, S * 0.86),
        (S * 0.35, S * 0.50),
        (S * 0.16, S * 0.50),
    ]
    d.polygon(arr, fill=AMBER, outline=INK, width=16)
    arr_in = [(S * 0.50, S * 0.22), (S * 0.72, S * 0.46), (S * 0.58, S * 0.46), (S * 0.58, S * 0.78), (S * 0.42, S * 0.78), (S * 0.42, S * 0.46), (S * 0.28, S * 0.46)]
    d.polygon(arr_in, fill=CREAM_GLOW)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_power_up.png")

    # 8. teleport (swirling cyan warp portal)
    im, d, S = _icon_canvas()
    c = S * 0.5
    d.ellipse([S * 0.14, S * 0.14, S * 0.86, S * 0.86], fill=(22, 86, 134, 255), outline=INK, width=16)
    d.arc([S * 0.22, S * 0.22, S * 0.78, S * 0.78], start=10, end=230, fill=TEAL_HI, width=28)
    d.arc([S * 0.32, S * 0.32, S * 0.68, S * 0.68], start=190, end=50, fill=CREAM_GLOW, width=20)
    d.ellipse([c - S * 0.10, c - S * 0.10, c + S * 0.10, c + S * 0.10], fill=(255, 255, 255, 255))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_teleport.png")

    # 9. wind_shift (curved teal twin gusts + brass pivot)
    im, d, S = _icon_canvas()
    for y_off, end_x in [(-S * 0.16, S * 0.78), (0.0, S * 0.86), (S * 0.16, S * 0.72)]:
        y = S * 0.5 + y_off
        d.line([(S * 0.14, y), (end_x - S * 0.10, y)], fill=INK, width=30)
        d.line([(S * 0.14, y), (end_x - S * 0.10, y)], fill=TEAL_HI, width=16)
        d.arc([end_x - S * 0.20, y - S * 0.16, end_x + S * 0.04, y + S * 0.02], start=270, end=90, fill=TEAL_HI, width=14)
    d.ellipse([S * 0.42, S * 0.42, S * 0.58, S * 0.58], fill=BRASS_HI, outline=INK, width=10)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_wind_shift.png")

    # 10. water_bomb (glass aqua sphere bomb)
    im, d, S = _icon_canvas()
    d.rounded_rectangle([S * 0.40, S * 0.10, S * 0.60, S * 0.26], radius=12, fill=BRASS_MID, outline=INK, width=12)
    d.ellipse([S * 0.16, S * 0.22, S * 0.84, S * 0.90], fill=SKY_MID, outline=INK, width=16)
    d.chord([S * 0.20, S * 0.26, S * 0.80, S * 0.86], start=0, end=180, fill=TEAL_MID)
    d.line([(S * 0.22, S * 0.56), (S * 0.40, S * 0.50), (S * 0.60, S * 0.60), (S * 0.78, S * 0.54)], fill=(212, 255, 255, 235), width=12)
    d.ellipse([S * 0.28, S * 0.34, S * 0.44, S * 0.48], fill=(245, 255, 255, 215))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_water_bomb.png")

    # 11. bleed_alert (STRICTLY BLOODLESS! Amber/brass cracked gear + exclamation!)
    im, d, S = _icon_canvas()
    c = S * 0.5
    gpts = _gear_polygon(c, c, S * 0.31, S * 0.43, 8)
    d.polygon(gpts, fill=AMBER, outline=INK, width=16)
    d.ellipse([c - S * 0.24, c - S * 0.24, c + S * 0.24, c + S * 0.24], fill=(56, 40, 26, 255), outline=INK, width=10)
    # Mechanical fracture zig-zag across right rim (violet/amber energy leak — NO red blood!)
    crack = [(S * 0.58, S * 0.18), (S * 0.64, S * 0.34), (S * 0.55, S * 0.46), (S * 0.72, S * 0.64), (S * 0.66, S * 0.82)]
    d.line(crack, fill=INK, width=18)
    d.line(crack, fill=VIOLET, width=9)
    # Bold exclamation mark in center
    d.rounded_rectangle([S * 0.44, S * 0.29, S * 0.56, S * 0.57], radius=14, fill=CREAM_GLOW, outline=INK, width=8)
    d.ellipse([S * 0.44, S * 0.62, S * 0.56, S * 0.74], fill=CREAM_GLOW, outline=INK, width=8)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_bleed_alert.png")

    # 12. bleed_warning_tri (STRICTLY BLOODLESS! Amber hazard triangle + cracked gear glyph)
    im, d, S = _icon_canvas()
    tri = [(S * 0.50, S * 0.10), (S * 0.90, S * 0.86), (S * 0.10, S * 0.86)]
    d.polygon(tri, fill=AMBER, outline=INK, width=18)
    tri_in = [(S * 0.50, S * 0.23), (S * 0.79, S * 0.79), (S * 0.21, S * 0.79)]
    d.polygon(tri_in, fill=(255, 226, 108, 255), outline=INK, width=8)
    # Gear crack bolt icon
    d.rounded_rectangle([S * 0.44, S * 0.36, S * 0.56, S * 0.60], radius=12, fill=INK)
    d.ellipse([S * 0.44, S * 0.65, S * 0.56, S * 0.76], fill=INK)
    # Electric violet leak zigzag beside triangle edge
    d.line([(S * 0.74, S * 0.36), (S * 0.84, S * 0.48), (S * 0.76, S * 0.58)], fill=VIOLET, width=12)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_bleed_warning_tri.png")

    # 13. leak_wave (STRICTLY BLOODLESS! Amber-violet sine pressure wave + gear cap)
    im, d, S = _icon_canvas()
    c = S * 0.5
    d.ellipse([S * 0.12, S * 0.12, S * 0.88, S * 0.88], fill=(42, 34, 58, 250), outline=BRASS_MID, width=18)
    # Dual sine waves representing mechanical pressure leak
    for col, phase, yoff, wd in [(AMBER, 0.0, -S * 0.06, 18), (VIOLET, 1.5, S * 0.09, 14)]:
        pts = [(S * (0.18 + i * 0.032), c + yoff + math.sin(i * 0.75 + phase) * S * 0.11) for i in range(21)]
        d.line(pts, fill=col, width=wd)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_leak_wave.png")

    # 14. surface_warning (Mole 3-turn underground warning!)
    im, d, S = _icon_canvas()
    # Brown soil mound cap
    d.chord([S * 0.12, S * 0.56, S * 0.88, S * 1.12], start=180, end=360, fill=(134, 88, 48, 255), outline=INK, width=14)
    # Upward amber breach arrow
    arr = [(S * 0.50, S * 0.10), (S * 0.78, S * 0.42), (S * 0.62, S * 0.42), (S * 0.62, S * 0.72), (S * 0.38, S * 0.72), (S * 0.38, S * 0.42), (S * 0.22, S * 0.42)]
    d.polygon(arr, fill=AMBER, outline=INK, width=14)
    d.text((S * 0.50, S * 0.49), "!", font=get_font(int(S * 0.28)), fill=INK, anchor="mm")
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_surface_warning.png")

    # 15. mode_defense (Turtle hexagonal shell)
    im, d, S = _icon_canvas()
    d.chord([S * 0.10, S * 0.24, S * 0.90, S * 1.04], start=180, end=360, fill=(102, 146, 72, 255), outline=INK, width=16)
    d.polygon([(S * 0.36, S * 0.40), (S * 0.64, S * 0.40), (S * 0.72, S * 0.58), (S * 0.50, S * 0.66), (S * 0.28, S * 0.58)], fill=(132, 178, 92, 255), outline=INK, width=10)
    d.rectangle([S * 0.14, S * 0.64, S * 0.86, S * 0.78], fill=BRASS_MID, outline=INK, width=12)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_defense.png")

    # 16. mode_flight (Eagle spread wings)
    im, d, S = _icon_canvas()
    lw = [(S * 0.50, S * 0.62), (S * 0.10, S * 0.28), (S * 0.22, S * 0.54), (S * 0.16, S * 0.64), (S * 0.40, S * 0.72)]
    rw = [(S * 0.50, S * 0.62), (S * 0.90, S * 0.28), (S * 0.78, S * 0.54), (S * 0.84, S * 0.64), (S * 0.60, S * 0.72)]
    d.polygon(lw, fill=BRASS_HI, outline=INK, width=14)
    d.polygon(rw, fill=BRASS_HI, outline=INK, width=14)
    d.ellipse([S * 0.42, S * 0.38, S * 0.58, S * 0.78], fill=(244, 246, 250, 255), outline=INK, width=12)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_flight.png")

    # 17. mode_burrow (Mole digging claws)
    im, d, S = _icon_canvas()
    for ang_deg, ox in [(-28, -S * 0.18), (0, 0), (28, S * 0.18)]:
        claw = [(S * 0.50 + ox, S * 0.18), (S * 0.59 + ox, S * 0.46), (S * 0.50 + ox, S * 0.84), (S * 0.41 + ox, S * 0.46)]
        d.polygon(claw, fill=(214, 206, 186, 255), outline=INK, width=13)
    d.rounded_rectangle([S * 0.22, S * 0.16, S * 0.78, S * 0.36], radius=24, fill=(168, 122, 68, 255), outline=INK, width=14)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_burrow.png")

    # 18. mode_jump (Leopard parabolic leap arc)
    im, d, S = _icon_canvas()
    d.arc([S * 0.12, S * 0.24, S * 0.88, S * 1.00], start=200, end=340, fill=INK, width=32)
    d.arc([S * 0.12, S * 0.24, S * 0.88, S * 1.00], start=200, end=340, fill=AMBER, width=18)
    d.polygon([(S * 0.86, S * 0.54), (S * 0.64, S * 0.46), (S * 0.78, S * 0.28)], fill=CREAM_GLOW, outline=INK, width=10)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_jump.png")

    # 19. mode_bite (Crocodile mechanical jaw-snap)
    im, d, S = _icon_canvas()
    # Upper & lower jaws
    d.polygon([(S * 0.14, S * 0.42), (S * 0.86, S * 0.18), (S * 0.80, S * 0.38), (S * 0.16, S * 0.52)], fill=(96, 152, 76, 255), outline=INK, width=14)
    d.polygon([(S * 0.14, S * 0.58), (S * 0.84, S * 0.78), (S * 0.78, S * 0.60), (S * 0.18, S * 0.50)], fill=(78, 128, 62, 255), outline=INK, width=14)
    # Sharp white teeth
    for tx in [0.34, 0.50, 0.66]:
        d.polygon([(S * (tx - 0.05), S * 0.44), (S * (tx + 0.05), S * 0.40), (S * tx, S * 0.54)], fill=(252, 250, 240, 255), outline=INK, width=6)
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_bite.png")

    # 20. mode_stealth (Chameleon shimmering eye)
    im, d, S = _icon_canvas()
    d.ellipse([S * 0.10, S * 0.26, S * 0.90, S * 0.74], fill=(58, 198, 124, 215), outline=INK, width=16)
    d.ellipse([S * 0.32, S * 0.30, S * 0.68, S * 0.70], fill=TEAL_HI, outline=INK, width=12)
    d.ellipse([S * 0.44, S * 0.40, S * 0.56, S * 0.60], fill=INK)
    d.ellipse([S * 0.40, S * 0.36, S * 0.48, S * 0.44], fill=(255, 255, 255, 255))
    downsample(im, (SZ, SZ)).save(icons_dir / "icon_mode_stealth.png")


# ---------------------------------------------------------------------------
# 6. WEATHER ICONS (Clear, Rain, Gust, HighTide, LowTide)
# ---------------------------------------------------------------------------
def build_weather_icons(wdir: Path) -> None:
    wdir.mkdir(parents=True, exist_ok=True)
    SZ = 128

    # clear
    im, d, S = _icon_canvas()
    c = S * 0.5
    for i in range(12):
        a = math.radians(i * 30)
        x0, y0 = c + math.cos(a) * S * 0.28, c + math.sin(a) * S * 0.28
        x1, y1 = c + math.cos(a) * S * 0.44, c + math.sin(a) * S * 0.44
        d.line([(x0, y0), (x1, y1)], fill=INK, width=24)
        d.line([(x0, y0), (x1, y1)], fill=AMBER, width=12)
    d.ellipse([c - S * 0.24, c - S * 0.24, c + S * 0.24, c + S * 0.24], fill=(255, 214, 62, 255), outline=INK, width=14)
    d.ellipse([c - S * 0.14, c - S * 0.16, c + S * 0.04, c + S * 0.02], fill=(255, 248, 194, 220))
    downsample(im, (SZ, SZ)).save(wdir / "weather_clear.png")

    # rain
    im, d, S = _icon_canvas()
    # Rain streaks
    for rx in [0.28, 0.46, 0.64, 0.78]:
        d.line([(S * rx, S * 0.60), (S * (rx - 0.08), S * 0.86)], fill=INK, width=22)
        d.line([(S * rx, S * 0.60), (S * (rx - 0.08), S * 0.86)], fill=SKY_HI, width=10)
    # Cloud
    d.ellipse([S * 0.16, S * 0.30, S * 0.50, S * 0.60], fill=(176, 194, 214, 255), outline=INK, width=14)
    d.ellipse([S * 0.34, S * 0.18, S * 0.72, S * 0.56], fill=(198, 214, 232, 255), outline=INK, width=14)
    d.ellipse([S * 0.56, S * 0.32, S * 0.86, S * 0.60], fill=(168, 186, 208, 255), outline=INK, width=14)
    d.rectangle([S * 0.30, S * 0.38, S * 0.74, S * 0.58], fill=(184, 202, 222, 255))
    downsample(im, (SZ, SZ)).save(wdir / "weather_rain.png")

    # gust
    im, d, S = _icon_canvas()
    for y_off, wfrac in [(0.34, 0.76), (0.52, 0.88), (0.70, 0.68)]:
        y = S * y_off
        d.line([(S * 0.12, y), (S * wfrac, y)], fill=INK, width=28)
        d.line([(S * 0.12, y), (S * wfrac, y)], fill=(196, 248, 242, 255), width=14)
        d.arc([S * (wfrac - 0.16), y - S * 0.14, S * (wfrac + 0.06), y + S * 0.02], start=260, end=80, fill=TEAL_HI, width=13)
    downsample(im, (SZ, SZ)).save(wdir / "weather_gust.png")

    # high_tide
    im, d, S = _icon_canvas()
    d.polygon([(S * 0.50, S * 0.12), (S * 0.72, S * 0.36), (S * 0.58, S * 0.36), (S * 0.58, S * 0.52), (S * 0.42, S * 0.52), (S * 0.42, S * 0.36), (S * 0.28, S * 0.36)], fill=AMBER, outline=INK, width=12)
    wave = [(S * 0.10, S * 0.84), (S * 0.10, S * 0.60), (S * 0.32, S * 0.48), (S * 0.56, S * 0.64), (S * 0.76, S * 0.48), (S * 0.90, S * 0.58), (S * 0.90, S * 0.84)]
    d.polygon(wave, fill=SKY_MID, outline=INK, width=14)
    d.line([(S * 0.14, S * 0.60), (S * 0.32, S * 0.50), (S * 0.56, S * 0.66), (S * 0.76, S * 0.50), (S * 0.88, S * 0.58)], fill=TEAL_HI, width=10)
    downsample(im, (SZ, SZ)).save(wdir / "weather_high_tide.png")

    # low_tide
    im, d, S = _icon_canvas()
    d.polygon([(S * 0.50, S * 0.56), (S * 0.72, S * 0.32), (S * 0.58, S * 0.32), (S * 0.58, S * 0.14), (S * 0.42, S * 0.14), (S * 0.42, S * 0.32), (S * 0.28, S * 0.32)], fill=BRASS_HI, outline=INK, width=12)
    wave = [(S * 0.10, S * 0.86), (S * 0.10, S * 0.70), (S * 0.32, S * 0.64), (S * 0.56, S * 0.74), (S * 0.76, S * 0.64), (S * 0.90, S * 0.70), (S * 0.90, S * 0.86)]
    d.polygon(wave, fill=(38, 128, 178, 255), outline=INK, width=14)
    d.line([(S * 0.14, S * 0.70), (S * 0.32, S * 0.64), (S * 0.56, S * 0.74), (S * 0.76, S * 0.64), (S * 0.88, S * 0.70)], fill=TEAL_HI, width=9)
    downsample(im, (SZ, SZ)).save(wdir / "weather_low_tide.png")


# ---------------------------------------------------------------------------
# 7. CEL-SHADED ECO-MECHA PROPS (boulder, tree, bush — crisp inked 384x384)
# ---------------------------------------------------------------------------
def build_props(pdir: Path) -> None:
    pdir.mkdir(parents=True, exist_ok=True)
    SZ = 384
    ss = 2
    S = SZ * ss

    # boulder.png — faceted cliff boulder with moss cap
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    outer = [
        (S * 0.14, S * 0.64),
        (S * 0.22, S * 0.34),
        (S * 0.44, S * 0.16),
        (S * 0.72, S * 0.22),
        (S * 0.88, S * 0.46),
        (S * 0.84, S * 0.76),
        (S * 0.60, S * 0.88),
        (S * 0.28, S * 0.86),
    ]
    d.polygon(outer, fill=(116, 122, 128, 255), outline=INK, width=12)
    # Lit upper-left facet
    d.polygon([(S * 0.22, S * 0.34), (S * 0.44, S * 0.16), (S * 0.64, S * 0.38), (S * 0.40, S * 0.54), (S * 0.16, S * 0.62)], fill=(158, 164, 170, 255))
    # Dark lower-right facet
    d.polygon([(S * 0.64, S * 0.38), (S * 0.88, S * 0.46), (S * 0.84, S * 0.76), (S * 0.60, S * 0.88), (S * 0.40, S * 0.54)], fill=(78, 84, 92, 255))
    # Crisp internal facet lines
    d.line([(S * 0.44, S * 0.16), (S * 0.64, S * 0.38), (S * 0.88, S * 0.46)], fill=INK, width=7)
    d.line([(S * 0.64, S * 0.38), (S * 0.40, S * 0.54), (S * 0.16, S * 0.62)], fill=INK, width=6)
    d.line([(S * 0.40, S * 0.54), (S * 0.60, S * 0.88)], fill=INK, width=6)
    # Lush moss cap
    moss = [
        (S * 0.24, S * 0.36),
        (S * 0.32, S * 0.24),
        (S * 0.46, S * 0.14),
        (S * 0.62, S * 0.18),
        (S * 0.72, S * 0.24),
        (S * 0.66, S * 0.33),
        (S * 0.54, S * 0.29),
        (S * 0.42, S * 0.36),
    ]
    d.polygon(moss, fill=(92, 178, 72, 255), outline=INK, width=8)
    d.polygon([(S * 0.32, S * 0.24), (S * 0.46, S * 0.14), (S * 0.58, S * 0.18), (S * 0.48, S * 0.26)], fill=(142, 214, 98, 255))
    # Re-stroke crisp boulder outer outline
    d.polygon(outer, outline=INK, width=10)
    downsample(im, (SZ, SZ)).save(pdir / "boulder.png")

    # tree.png — lush stylized eco-cliff tree
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # Curved trunk + roots
    trunk = [
        (S * 0.34, S * 0.90),
        (S * 0.44, S * 0.72),
        (S * 0.44, S * 0.48),
        (S * 0.56, S * 0.48),
        (S * 0.57, S * 0.72),
        (S * 0.68, S * 0.90),
        (S * 0.54, S * 0.87),
        (S * 0.50, S * 0.82),
        (S * 0.46, S * 0.87),
    ]
    d.polygon(trunk, fill=(116, 76, 46, 255), outline=INK, width=10)
    d.polygon([(S * 0.45, S * 0.50), (S * 0.50, S * 0.50), (S * 0.49, S * 0.78), (S * 0.44, S * 0.76)], fill=(148, 102, 62, 255))
    # Layered cel-shaded canopy puffs
    puffs = [
        (0.32, 0.46, 0.19, (46, 128, 62, 255)),
        (0.68, 0.46, 0.19, (46, 128, 62, 255)),
        (0.50, 0.50, 0.22, (56, 148, 68, 255)),
        (0.34, 0.34, 0.18, (76, 178, 76, 255)),
        (0.66, 0.34, 0.18, (72, 168, 72, 255)),
        (0.50, 0.26, 0.22, (98, 202, 86, 255)),
    ]
    # Draw ink silhouette pass first
    for px, py, pr, _ in puffs:
        d.ellipse([S * (px - pr) - 10, S * (py - pr) - 10, S * (px + pr) + 10, S * (py + pr) + 10], fill=INK)
    for px, py, pr, col in puffs:
        d.ellipse([S * (px - pr), S * (py - pr), S * (px + pr), S * (py + pr)], fill=col)
    # Warm sunlit leaf crown highlight arcs
    for px, py, pr in [(0.48, 0.22, 0.14), (0.31, 0.31, 0.10), (0.64, 0.30, 0.09)]:
        d.ellipse([S * (px - pr), S * (py - pr * 0.75), S * (px + pr * 0.75), S * (py + pr * 0.35)], fill=(158, 232, 114, 215))
    downsample(im, (SZ, SZ)).save(pdir / "tree.png")

    # bush.png — dense stealth bush with cel-shaded tufts
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    bpuffs = [
        (0.24, 0.68, 0.18, (36, 112, 58, 255)),
        (0.76, 0.68, 0.18, (36, 112, 58, 255)),
        (0.42, 0.68, 0.20, (44, 134, 66, 255)),
        (0.60, 0.68, 0.20, (44, 134, 66, 255)),
        (0.32, 0.54, 0.17, (68, 168, 76, 255)),
        (0.68, 0.54, 0.17, (64, 162, 74, 255)),
        (0.50, 0.48, 0.21, (86, 194, 86, 255)),
    ]
    for px, py, pr, _ in bpuffs:
        d.ellipse([S * (px - pr) - 10, S * (py - pr) - 10, S * (px + pr) + 10, S * (py + pr) + 10], fill=INK)
    for px, py, pr, col in bpuffs:
        d.ellipse([S * (px - pr), S * (py - pr), S * (px + pr), S * (py + pr)], fill=col)
    for px, py, pr in [(0.48, 0.44, 0.13), (0.29, 0.50, 0.09)]:
        d.ellipse([S * (px - pr), S * (py - pr * 0.7), S * (px + pr * 0.7), S * (py + pr * 0.35)], fill=(154, 232, 116, 210))
    # Tiny golden-white eco blossoms (NOT red droplets!)
    for bx, by in [(0.34, 0.56), (0.58, 0.46), (0.70, 0.62)]:
        d.ellipse([S * bx - 10, S * by - 10, S * bx + 10, S * by + 10], fill=(255, 236, 146, 255), outline=INK, width=5)
    # Trim bottom flat so bush grounds crisply on terrain
    arr = np.array(im)
    arr[int(S * 0.85):, :, :] = 0
    downsample(Image.fromarray(arr, mode="RGBA"), (SZ, SZ)).save(pdir / "bush.png")


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate high-res Beast Cannon HUD, icons, weather & props.")
    parser.add_argument(
        "--pipeline-dir",
        type=Path,
        default=Path("/home/slalglel/game/projects/beast-cannon/AssetPipeline"),
    )
    args = parser.parse_args()

    hud_dir = args.pipeline_dir / "output" / "hud"
    hud_dir.mkdir(parents=True, exist_ok=True)
    build_gear_dpad(hud_dir)
    build_power_gauge(hud_dir)
    build_action_slots_and_panels(hud_dir)
    build_dual_chamber_orb(hud_dir)
    build_icons(hud_dir / "icons")
    build_weather_icons(hud_dir / "weather")
    build_props(args.pipeline_dir / "output" / "props")
    print(f"[generate_hud_and_props] Generated HUD, dual-chamber orb, 20 icons, 5 weather icons, and 3 props under {args.pipeline_dir / 'output'}")


if __name__ == "__main__":
    main()
