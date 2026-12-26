"""Generate original placeholder artwork and package logos for the MaiBoard prototype.

Everything produced here is local, deterministic and original. No game art is downloaded.
"""

from __future__ import annotations

import colorsys
import math
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont


ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "src" / "MaiBoard.App" / "Assets"
COVERS = ASSETS / "Covers"
WIDGET_COVERS = ASSETS / "WidgetCovers"
PROVIDER_ASSETS = ROOT / "src" / "MaiBoard.App" / "ProviderAssets"

FONT_CJK = r"C:\Windows\Fonts\msyhbd.ttc"
FONT_LATIN = r"C:\Windows\Fonts\segoeuib.ttf"

SONGS = [
    (1, "系"), (2, "ツギ"), (3, "PDX"), (4, "QZK"), (5, "封焔"),
    (6, "LK"), (7, "墓守"), (8, "雷切"), (9, "神威"), (10, "OW"),
    (11, "白花"), (12, "息吹"), (13, "SAF"), (14, "KX"), (15, "GL"),
    (16, "FA"), (17, "8bit"), (18, "TEMP"), (19, "HEC"), (20, "øl"),
    (21, "夜虫"), (22, "超常"), (23, "WEL"), (24, "星詠"), (25, "CPF"),
    (26, "アマ"), (27, "ネコ"), (28, "雨ペ"), (29, "夜話"), (30, "群青"),
    (31, "GE"), (32, "天翼"), (33, "レゾ"), (34, "苦巧"), (35, "命嫌"),
    (36, "ドラマ"), (37, "号哭"), (38, "メルト"), (39, "千本"), (40, "脳漿"),
]


def hsl(h: float, s: float, l: float) -> tuple[int, int, int]:
    r, g, b = colorsys.hls_to_rgb((h % 360) / 360.0, l, s)
    return (int(r * 255), int(g * 255), int(b * 255))


def font_for(text: str, size: int) -> ImageFont.FreeTypeFont:
    path = FONT_LATIN if text.isascii() else FONT_CJK
    return ImageFont.truetype(path, size=size)


def cover_gradient(seed: int, size: int = 512) -> Image.Image:
    rng = random.Random(seed)
    hue = (seed * 137.508 + 205) % 360
    hue2 = (hue + rng.choice([32, 48, 62, 84, 118])) % 360
    c1 = np.array(hsl(hue, 0.62, 0.20), dtype=np.float32)
    c2 = np.array(hsl(hue2, 0.78, 0.50), dtype=np.float32)
    c3 = np.array(hsl((hue2 + 24) % 360, 0.82, 0.66), dtype=np.float32)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / (size - 1)
    wave = 0.08 * np.sin(xx * 7.5 + rng.random() * 6.0)
    t = np.clip(0.58 * xx + 0.42 * yy + wave, 0.0, 1.0)
    mid = np.clip(t * 1.7, 0.0, 1.0)
    high = np.clip((t - 0.55) / 0.45, 0.0, 1.0)
    rgb = np.broadcast_to(c1, (size, size, 3)).copy()
    rgb = rgb * (1 - mid[..., None]) + c2 * mid[..., None]
    rgb = rgb * (1 - high[..., None] * 0.55) + c3 * (high[..., None] * 0.55)
    glow = np.exp(-(((xx - 0.22) ** 2 + (yy - 0.18) ** 2) / 0.09))
    rgb += glow[..., None] * 38
    vignette = 1.0 - 0.28 * ((xx - 0.5) ** 2 + (yy - 0.45) ** 2)
    rgb *= vignette[..., None]
    rgb = np.clip(rgb, 0, 255).astype(np.uint8)
    return Image.fromarray(rgb, "RGB").convert("RGBA")


def draw_cover(song_id: int, mono: str, index: int) -> Image.Image:
    rng = random.Random(9200 + song_id)
    size = 512
    base = cover_gradient(song_id, size)
    deco = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(deco)
    pattern = index % 6
    white = (255, 255, 255)
    dark = (8, 12, 24)
    accent = hsl((song_id * 43 + 28) % 360, 0.88, 0.72)

    if pattern == 0:  # concentric arcs, bottom right
        for r in (110, 180, 250, 320, 390):
            d.ellipse((370 - r, 430 - r, 370 + r, 430 + r), outline=white + (62,), width=7)
        d.ellipse((315, 375, 425, 485), fill=accent + (190,))
    elif pattern == 1:  # diagonal bands
        for i in range(-6, 10):
            x = i * 80 + rng.randint(-16, 16)
            d.polygon([(x, 0), (x + 42, 0), (x - 220, size), (x - 262, size)], fill=white + (24,))
        d.polygon([(0, 388), (size, 224), (size, 310), (0, 474)], fill=dark + (80,))
    elif pattern == 2:  # sun and horizon
        d.ellipse((300, 44, 480, 224), fill=accent + (215,))
        for y in (246, 278, 314, 354):
            d.rectangle((0, y, size, y + 9), fill=white + (45,))
        d.ellipse((300, 44, 480, 224), outline=white + (80,), width=8)
    elif pattern == 3:  # diamond lattice
        for i in range(-2, 7):
            x = i * 104
            d.line([(x, 0), (x + 320, size)], fill=white + (38,), width=8)
            d.line([(size - x, 0), (size - x - 320, size)], fill=dark + (47,), width=14)
        cx, cy = 396, 106
        d.polygon([(cx, cy - 74), (cx + 74, cy), (cx, cy + 74), (cx - 74, cy)], fill=accent + (155,), outline=white + (150,))
    elif pattern == 4:  # orbit rings
        cx, cy = 352, 172
        for r in (46, 92, 138, 184):
            d.ellipse((cx - r, cy - r * 0.66, cx + r, cy + r * 0.66), outline=white + (70,), width=8)
        d.ellipse((cx - 38, cy - 38, cx + 38, cy + 38), fill=accent + (215,))
        d.ellipse((cx + 114, cy - 52, cx + 148, cy - 18), fill=white + (195,))
    else:  # stacked squares / steps
        for i, (x, y, w) in enumerate([(292, 70, 152), (326, 104, 118), (360, 138, 84)]):
            d.rounded_rectangle((x, y, x + w, y + w), radius=24, outline=white + (75,), width=9)
        d.rectangle((0, 394, size, 408), fill=accent + (200,))
        d.rectangle((0, 426, 300, 436), fill=white + (70,))

    # fine paper-like grain keeps flat gradients from looking sterile
    arr = np.array(deco)
    noise = rng_noise(song_id, size)
    arr[..., :3] = np.clip(arr[..., :3].astype(np.int16) + noise[..., None], 0, 255).astype(np.uint8)
    deco = Image.fromarray(arr, "RGBA")
    base.alpha_composite(deco)

    # dark lower-left wash so the monogram always reads
    wash = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    wd = ImageDraw.Draw(wash)
    for i in range(240):
        alpha = int(118 * (1 - i / 240) ** 1.8)
        wd.line((0, size - 260 + i, size, size - 260 + i), fill=(5, 8, 18, alpha))
    base.alpha_composite(wash)

    draw = ImageDraw.Draw(base)
    small = ImageFont.truetype(FONT_LATIN, 23)
    draw.text((58, 34), "SAMPLE", font=small, fill=(255, 255, 255, 210))
    draw.text((58, 64), f"NO. {song_id:02d}", font=ImageFont.truetype(FONT_LATIN, 19), fill=(255, 255, 255, 155))
    draw.rounded_rectangle((40, 46, 46, 188), radius=3, fill=(255, 154, 84, 245))

    size_px = 144 if len(mono) == 1 else 120 if len(mono) == 2 else 102
    font = font_for(mono, size_px)
    bbox = draw.textbbox((0, 0), mono, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    x = 38 - bbox[0]
    y = size - 44 - th - bbox[1]
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.text((x + 5, y + 7), mono, font=font, fill=(0, 0, 0, 150))
    shadow = shadow.filter(ImageFilter.GaussianBlur(7))
    base.alpha_composite(shadow)
    ImageDraw.Draw(base).text((x, y), mono, font=font, fill=(255, 255, 255, 250))

    return base.convert("RGB").resize((256, 256), Image.Resampling.LANCZOS)


_noise_cache: dict[int, np.ndarray] = {}


def rng_noise(seed: int, size: int) -> np.ndarray:
    if seed not in _noise_cache:
        r = np.random.default_rng(seed + 77)
        _noise_cache[seed] = r.integers(-9, 10, size=(size, size), dtype=np.int16)
    return _noise_cache[seed]


def rounded_mask(size: int, radius: int) -> Image.Image:
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius=radius, fill=255)
    return mask


def draw_avatar() -> Image.Image:
    size = 512
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / (size - 1)
    a = np.array([28.0, 36.0, 66.0])
    b = np.array([112.0, 88.0, 188.0])
    c = np.array([244.0, 139.0, 92.0])
    t = np.clip(0.55 * xx + 0.45 * yy, 0, 1)
    rgb = a * (1 - t[..., None]) + b * t[..., None]
    glow = np.exp(-(((xx - 0.76) ** 2 + (yy - 0.25) ** 2) / 0.06))
    rgb = rgb * (1 - glow[..., None] * 0.48) + c * (glow[..., None] * 0.48)
    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    d = ImageDraw.Draw(img)
    d.ellipse((40, 74, 470, 504), outline=(255, 255, 255, 38), width=8)
    d.ellipse((96, 130, 414, 448), outline=(255, 255, 255, 55), width=7)
    d.ellipse((116, 118, 154, 156), fill=(255, 183, 112, 235))
    d.ellipse((394, 353, 420, 379), fill=(255, 255, 255, 210))
    font = ImageFont.truetype(FONT_CJK, 206)
    glyph = "旅"
    box = d.textbbox((0, 0), glyph, font=font)
    x = (512 - (box[2] - box[0])) / 2 - box[0]
    y = (512 - (box[3] - box[1])) / 2 - box[1] - 4
    shadow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).text((x + 5, y + 9), glyph, font=font, fill=(0, 0, 0, 155))
    img.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(9)))
    d = ImageDraw.Draw(img)
    d.text((x, y), glyph, font=font, fill=(255, 255, 255, 252))
    return img.resize((256, 256), Image.Resampling.LANCZOS).convert("RGB")


def draw_mark(size: int, rounded: bool = True, transparent: bool = False) -> Image.Image:
    scale = 3
    s = size * scale
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    if not transparent:
        # dark rounded tile with a restrained warm-to-cool wash
        d.rounded_rectangle((0, 0, s - 1, s - 1), radius=int(s * 0.23), fill=(23, 27, 38, 255))
        d.ellipse((-s * 0.3, -s * 0.48, s * 0.82, s * 0.62), fill=(255, 126, 70, 72))
        d.ellipse((s * 0.36, s * 0.44, s * 1.24, s * 1.25), fill=(89, 190, 255, 54))
    # three ascending bars = scoreboard / board
    bw = int(s * 0.145)
    gap = int(s * 0.085)
    base_y = int(s * 0.76)
    xs = int(s * 0.21)
    heights = [0.26, 0.41, 0.56]
    colors = [(255, 255, 255, 242), (255, 166, 106, 255), (112, 219, 255, 255)]
    for i, (h, col) in enumerate(zip(heights, colors)):
        x = xs + i * (bw + gap)
        top = int(base_y - s * h)
        d.rounded_rectangle((x, top, x + bw, base_y), radius=bw // 2, fill=col)
    # small star accent
    cx, cy, r = int(s * 0.72), int(s * 0.27), int(s * 0.06)
    pts = []
    for i in range(8):
        ang = -math.pi / 2 + i * math.pi / 4
        rr = r if i % 2 == 0 else r * 0.35
        pts.append((cx + math.cos(ang) * rr, cy + math.sin(ang) * rr))
    d.polygon(pts, fill=(255, 255, 255, 240))
    img = img.resize((size, size), Image.Resampling.LANCZOS)
    if rounded and not transparent:
        mask = rounded_mask(size, int(size * 0.23))
        out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        out.paste(img, (0, 0), mask)
        return out
    return img


def save_logo(img: Image.Image, name: str) -> None:
    img.save(ASSETS / name, optimize=True)


def draw_wide(width: int, height: int, compact: bool = False) -> Image.Image:
    scale = 2
    w, h = width * scale, height * scale
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    xx /= w - 1
    yy /= h - 1
    c1 = np.array([17.0, 21.0, 32.0])
    c2 = np.array([32.0, 37.0, 56.0])
    rgb = c1 + (c2 - c1) * yy[..., None]
    glow = np.exp(-(((xx - 0.12) ** 2 + (yy - 0.1) ** 2) / 0.08))
    rgb += glow[..., None] * np.array([45.0, 24.0, 20.0])
    bg = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGB").convert("RGBA")
    mark_size = int(h * 0.46)
    mark = draw_mark(mark_size)
    mx = int(w * 0.075)
    my = (h - mark_size) // 2
    bg.alpha_composite(mark, (mx, my))
    if not compact:
        d = ImageDraw.Draw(bg)
        title_size = int(h * 0.235)
        title_font = ImageFont.truetype(FONT_LATIN, title_size)
        sub_font = ImageFont.truetype(FONT_LATIN, int(h * 0.074))
        tx = mx + mark_size + int(w * 0.036)
        ty = h * 0.27
        d.text((tx, ty), "MaiBoard", font=title_font, fill=(247, 249, 255, 255))
        d.text((tx + 2, ty + title_size * 1.17), "OFFLINE PROTOTYPE", font=sub_font, fill=(172, 192, 214, 200))
        if width >= 1000:
            # subtle scorecard bars on the far right
            bx = int(w * 0.76)
            base = int(h * 0.70)
            for i, (bh, col) in enumerate([(0.17, (255, 255, 255, 38)), (0.29, (255, 166, 106, 120)), (0.42, (112, 219, 255, 120))]):
                x = bx + i * int(w * 0.048)
                d.rounded_rectangle((x, base - int(h * bh), x + int(w * 0.024), base), radius=int(w * 0.012), fill=col)
    return bg.resize((width, height), Image.Resampling.LANCZOS).convert("RGB")


def main() -> None:
    COVERS.mkdir(parents=True, exist_ok=True)
    WIDGET_COVERS.mkdir(parents=True, exist_ok=True)
    PROVIDER_ASSETS.mkdir(parents=True, exist_ok=True)

    for index, (song_id, mono) in enumerate(SONGS):
        cover = draw_cover(song_id, mono, index)
        cover.save(COVERS / f"cover_{song_id}.png", optimize=True)
        cover.resize((96, 96), Image.Resampling.LANCZOS).save(WIDGET_COVERS / f"widget_cover_{song_id}.png", optimize=True)

    draw_avatar().save(ASSETS / "avatar.png", optimize=True)

    mark300 = draw_mark(300)
    mark300.save(ASSETS / "Square150x150Logo.scale-200.png", optimize=True)
    draw_mark(88).save(ASSETS / "Square44x44Logo.scale-200.png", optimize=True)
    draw_mark(24).save(ASSETS / "Square44x44Logo.targetsize-24_altform-unplated.png", optimize=True)
    draw_mark(50).save(ASSETS / "StoreLogo.png", optimize=True)
    draw_mark(48).save(ASSETS / "LockScreenLogo.scale-200.png", optimize=True)
    draw_mark(64).save(ASSETS / "AppMark.png", optimize=True)
    draw_wide(620, 300).save(ASSETS / "Wide310x150Logo.scale-200.png", optimize=True)
    draw_wide(1240, 600, compact=True).save(ASSETS / "SplashScreen.scale-200.png", optimize=True)

    draw_mark(64, transparent=False).save(PROVIDER_ASSETS / "B15_Icon.png", optimize=True)
    # This placeholder is replaced by a capture from the real Windows widget when available.
    if not (PROVIDER_ASSETS / "B15_Screenshot.png").exists():
        shot = Image.new("RGBA", (620, 300), (27, 31, 43, 255))
        d = ImageDraw.Draw(shot)
        mark = draw_mark(62)
        shot.alpha_composite(mark, (32, 30))
        d.text((110, 36), "MaiBoard · Best 15", font=ImageFont.truetype(FONT_LATIN, 32), fill=(247, 249, 255, 255))
        d.text((110, 82), "Windows 小组件离线原型（真实面板截图待替换）", font=ImageFont.truetype(FONT_CJK, 18), fill=(177, 188, 204, 255))
        shot.convert("RGB").save(PROVIDER_ASSETS / "B15_Screenshot.png", optimize=True)


if __name__ == "__main__":
    main()
