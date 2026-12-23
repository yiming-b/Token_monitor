"""Generate the two interchangeable sprite layers and smoke from original vector poses.
Run with Python 3 and Pillow when changing the design. No runtime dependencies.
"""

import math
import random
from pathlib import Path

from PIL import Image, ImageDraw

gold, white = "#ffcf59", "#f6f9ff"
# Base fabric, highlights and creases
outfits = {
    "Navy": ("#26355a", "#496492", "#172540"),
    "Jade": ("#18605b", "#459f87", "#123c41"),
    "Plum": ("#673b78", "#a470b7", "#402451"),
    "Crimson": ("#963a4a", "#dc7280", "#622139"),
    "Slate": ("#424857", "#818eaa", "#262936"),
}
scarves = {
    "Gold": (gold, "#d68119"),
    "Coral": ("#ff7262", "#c73347"),
    "Mint": ("#7eeac9", "#21a997"),
    "Sky": ("#7acfff", "#3982df"),
    "Lilac": ("#ddafff", "#9862d9"),
}


def clamp(t):
    return min(1, max(0, t))


def ease(t):
    return clamp(t) ** 2 * (3 - 2 * clamp(t))


def out(t):
    return 1 - (1 - clamp(t)) ** 4


def ninja(t, outfit=None, scarf=None):
    # The two layers share the choreography. Clear occluded portions of the
    # scarf as the hood and hands pass in front of it.
    clear = (0, 0, 0, 0)
    dark, rim, white = ("#0a1125", "#97c5e9", "#f6f9ff") if outfit else (clear,) * 3
    suit, light, fold = outfit or (clear,) * 3
    silk, shade = scarf or (clear,) * 2
    p = Image.new("RGBA", (900, 700))
    g = ImageDraw.Draw(p)

    def oval(x, y, rx, ry, fill, outline=None, w=6):
        g.ellipse((x - rx, y - ry, x + rx, y + ry), fill, outline, w)

    def line(x1, y1, x2, y2, w, col):
        g.line((x1, y1, x2, y2), col, w)
        for xx, yy in ((x1, y1), (x2, y2)):
            oval(xx, yy, w * 0.5, w * 0.5, col)

    def pill(x1, y1, x2, y2, r, fill, outline=None, w=6):
        g.rounded_rectangle((x1, y1, x2, y2), r, fill, outline, w)

    u = t - 13.5
    hop = math.sin(math.pi * clamp(u / 0.71))
    crouch = out((t - 16.15) / 0.32)
    bob = round(5 * math.sin(7 * t) + 30 * crouch + hop * 11)
    # Wind ripples through both tails of the scarf.
    for j in range(2):
        upper = []
        lower = []
        for i in range(70):
            a = i / 69
            xx = 468 - (391 - 87 * j) * a
            yy = 352 + bob - (83 - 181 * j) * a + 29 * math.sin(a * 7 - 10 * t + j * 1.7) * a
            upper.append((xx, yy - 29 * (1 - 0.6 * a)))
            lower.append((xx, yy + 25 * (1 - 0.75 * a)))
        g.polygon(upper + lower[::-1], silk if j == 0 else shade)
    # Hips, shoes, tunic and sash
    for s in (-1, 1):
        fx = 500 + s * (92 + hop * 36 + 18 * crouch)
        fy = 568 - (85 if s < 0 else 39) * hop
        for col, w in [(rim, 89), (dark, 79), (suit, 59)]:
            line(500 + 37 * s, 464 + bob, fx, fy, w, col)
        pill(fx - 57, fy - 25, fx + 57, fy + 48, 32, dark, rim, 6)
        line(fx - 28, fy + 25, fx + 28, fy + 25, 9, light)
    g.polygon([(413, 362 + bob), (587, 362 + bob), (615, 510 + bob), (385, 510 + bob)], suit, rim, 6)
    g.polygon([(423, 378 + bob), (563, 378 + bob), (500, 454 + bob)], light)
    pill(389, 446 + bob, 611, 484 + bob, 15, dark)
    oval(500, 463 + bob, 27, 27, gold if outfit else clear, "#b86619" if outfit else clear)
    oval(492, 455 + bob, 8, 8, "#fff9c6")
    # Hood and face opening
    oval(500, 221 + bob, 210, 189, dark, rim, 8)
    oval(500, 214 + bob, 198, 175, suit)
    # Broad crescent shadow, seam above the eyes and fabric folds.
    g.arc((305, 45 + bob, 696, 389 + bob), -24, 69, fold, 28)
    g.arc((342, 140 + bob, 660, 222 + bob), 206, 284, light, 10)
    g.polygon([(591, 160 + bob), (659, 129 + bob), (631, 164 + bob)], fold)
    g.polygon([(393, 484 + bob), (462, 489 + bob), (389, 504 + bob)], fold)
    g.polygon([(560, 487 + bob), (607, 485 + bob), (610, 507 + bob)], fold)
    g.arc((322, 62 + bob, 679, 367 + bob), 208, 283, light, 23)
    pill(316, 176 + bob, 684, 333 + bob, 78, dark)
    pill(335, 195 + bob, 665, 314 + bob, 60, "#ffdaa0" if outfit else clear)
    blink = clamp(1 - abs(t - 15.26) / 0.086)
    for s in (-1, 1):
        ex = 500 + s * 80
        if blink > 0.6:
            line(ex - 14, 256 + bob, ex + 14, 256 + bob, 10, dark)
        else:
            oval(ex, 256 + bob, 18, 31 * (1 - blink), dark)
            oval(ex - 5, 244 + bob, 6, 7, white)
        line(ex - 23 * s, 228 + bob, ex + 23 * s, 214 + bob, 13, dark)
    pill(371, 355 + bob, 628, 410 + bob, 24, shade, dark, 6)
    pill(384, 355 + bob, 616, 387 + bob, 15, silk)
    # Two gloved hands come together before a puff of smoke.
    clasp = ease((u - 0.78) / 0.39)
    for s in (-1, 1):
        ex = 500 + s * (197 - 168 * clasp)
        ey = 467 + bob - 80 * clasp - 84 * hop
        for col, w in [(dark, 80), (light, 58)]:
            line(500 + s * 121, 425 + bob, ex, ey, w, col)
        oval(ex, ey, 37, 40, dark, rim, 4)
        if clasp > 0.6:
            line(ex, ey - 5, ex, ey - 54 * clasp, 31, dark)
    return p


def poof(t):
    u = t - 16.5
    if u < -0.1 or u > 1.36:
        return
    # An expanding front followed by small buoyant curls and gold sparks.
    rand = random.Random(1217)
    p = Image.new("RGBA", (1220, 1010))
    g = ImageDraw.Draw(p)

    def disk(x, y, r, fill):
        g.ellipse((x - r, y - r, x + r, y + r), fill)

    for layer in range(3):
        count = [16, 13, 9][layer]
        for i in range(count):
            angle = math.tau * (i + rand.random() * 0.45) / count
            delay = rand.uniform(-0.09, 0.01) if layer == 0 else rand.uniform(-0.035, 0.07)
            life = rand.uniform(0.84, 1.32) - layer * 0.13
            v = clamp((u - delay) / life)
            expand = out(v * 1.77)
            r = rand.uniform(90, 146) * out(v * 4.6) * (1 - ease((v - 0.28) / 0.72))
            destX = math.cos(angle) * (378 - 110 * layer) + rand.uniform(-48, 48)
            destY = math.sin(angle) * (213 - 51 * layer) + rand.uniform(-36, 36)
            xx = 610 + destX * expand + math.sin(v * 7 + i) * v * 54
            yy = 518 - 173 * (1 - expand) + destY * expand - 147 * v * v
            if r < 1:
                continue
            disk(xx, yy, r, ["#8da1c7", "#b8cde8", "#dcf2ff"][layer])
            disk(xx - r * 0.07, yy - r * 0.17, r * 0.84, ["#b8cfeb", "#deecff", "#f2faff"][layer])
            disk(xx - r * 0.49, yy - r * 0.1, r * 0.46, ["#afc9eb", "#dae9fa", "#eaf6ff"][layer])
    if u >= 0:
        for i in range(33):
            a = i * math.tau / 33
            v = clamp(u / rand.uniform(0.5, 1.17))
            rad = out(v * 1.3)
            xx = 610 + math.cos(a) * rad * rand.uniform(372, 565)
            yy = 455 + math.sin(a) * rad * rand.uniform(295, 442) + 80 * v * v
            r = rand.uniform(9, 29) * math.sin(math.pi * v)
            if r < 1:
                continue
            if i % 3:
                disk(xx, yy, r * 0.35, white)
            else:
                pts = []
                for j in range(8):
                    angle = math.pi * j / 4 + v
                    length = r * (1 if j % 2 == 0 else 0.29)
                    pts.append((xx + length * math.cos(angle), yy + length * math.sin(angle)))
                g.polygon(pts, gold)
    return p


def atlas(name, cols, width, height, frame):
    sheet = Image.new("RGBA", (cols * width, cols * height))
    for i in range(cols * cols):
        pose = frame(i).resize((width, height), Image.Resampling.LANCZOS)
        sheet.paste(pose, (i % cols * width, i // cols * height))
    sheet.save(Path(__file__).resolve().parents[1] / "src" / "Assets" / f"ninja-{name}.png", optimize=True)


if __name__ == "__main__":
    # Sample the same timeline as the 20s demo. Frame 0 starts at the tray click.
    for name, palette in outfits.items():
        atlas(name, 6, 162, 126, lambda i, colors=palette: ninja(13.5 + i / 12, outfit=colors))
    for name, palette in scarves.items():
        atlas(name, 6, 162, 126, lambda i, colors=palette: ninja(13.5 + i / 12, scarf=colors))
    atlas("smoke", 4, 336, 280, lambda i: poof(16.55 + i / 14))
