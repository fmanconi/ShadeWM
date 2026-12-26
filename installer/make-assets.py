"""Draws the app icon and the installer wizard images. Run once when the artwork changes."""
import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
BG, MINT, LIME, NAVY = (14, 36, 33), (143, 208, 176), (211, 224, 122), (17, 22, 34)
SS = 8  # supersampling factor


def hexagon(cx, cy, r):
    return [(cx + r * math.cos(math.pi / 3 * i + math.pi / 6),
             cy + r * math.sin(math.pi / 3 * i + math.pi / 6)) for i in range(6)]


def mark(size):
    s = size * SS
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = s / 2
    d.polygon(hexagon(c, c, s * 0.49), fill=BG + (255,))
    ring = hexagon(c, c, s * 0.375)
    d.line(ring + ring[:2], fill=LIME + (255,), width=max(SS, round(s * 0.065)), joint="curve")
    d.polygon(hexagon(c, c, s * 0.17), fill=MINT + (255,))
    return img.resize((size, size), Image.LANCZOS)


def panel(w, h, mark_size, centre_y):
    img = Image.new("RGB", (w * SS, h * SS), NAVY)
    d = ImageDraw.Draw(img)
    r = w * SS / 9
    step_x, step_y = math.sqrt(3) * r, 1.5 * r
    for row in range(int(h * SS / step_y) + 2):
        for col in range(int(w * SS / step_x) + 2):
            x, y = col * step_x + (step_x / 2 if row % 2 else 0), row * step_y
            # tiles fade in towards the bottom, like the dissolve effect
            t = max(0.0, (y / (h * SS) - 0.45) / 0.55)
            if t > 0:
                colour = tuple(round(n + (m - n) * t * 0.35) for n, m in zip(NAVY, MINT))
                d.polygon(hexagon(x, y, r * 0.9), fill=colour)
    img = img.resize((w, h), Image.LANCZOS)
    m = mark(mark_size)
    img.paste(m, ((w - mark_size) // 2, centre_y - mark_size // 2), m)
    return img


if __name__ == "__main__":
    sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
    images = [mark(n) for n in sizes]
    images[-1].save(ROOT / "src/ShadeWM/Assets/ShadeWM.ico",
                    sizes=[(n, n) for n in sizes], append_images=images[:-1])
    mark(256).save(ROOT / "docs/logo.png")
    panel(328, 628, 180, 200).save(ROOT / "installer/wizard.bmp")
    small = Image.new("RGB", (110, 110), (255, 255, 255))
    m = mark(100)
    small.paste(m, (5, 5), m)
    small.save(ROOT / "installer/wizard-small.bmp")
