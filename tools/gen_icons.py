"""Draws the 24x22 health-panel icons MedLab ships. Run: python -I gen_icons.py"""
import math
import os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "icons")
S = 8  # supersample
G = 13  # glyph size in final pixels
W, H = 24, 22


def canvas():
    im = Image.new("L", (G * S, G * S), 0)
    return im, ImageDraw.Draw(im)


def p(x, y):
    return (x * S, y * S)


def heart(d):
    d.ellipse([p(1.0, 1.6), p(6.6, 7.2)], fill=255)
    d.ellipse([p(6.4, 1.6), p(12.0, 7.2)], fill=255)
    d.polygon([p(1.3, 5.0), p(11.7, 5.0), p(6.5, 12.0)], fill=255)


def cross(d):
    d.rectangle([p(5.0, 1.0), p(8.0, 12.0)], fill=255)
    d.rectangle([p(1.0, 5.0), p(12.0, 8.0)], fill=255)


def syringe(d):
    d.polygon([p(2.2, 8.6), p(8.6, 2.2), p(10.8, 4.4), p(4.4, 10.8)], fill=255)
    d.line([p(9.8, 1.2), p(11.8, 3.2)], fill=255, width=S * 2)
    d.line([p(8.0, 3.0), p(10.2, 5.2)], fill=0, width=S // 2)
    d.line([p(6.2, 4.8), p(8.4, 7.0)], fill=0, width=S // 2)
    d.line([p(2.6, 10.4), p(0.8, 12.2)], fill=255, width=S)


def pill(d):
    r = 2.4
    d.rounded_rectangle([p(0.6, 4.2), p(12.4, 8.8)], radius=r * S, fill=255)
    d.line([p(6.5, 4.2), p(6.5, 8.8)], fill=0, width=S // 2)


def bandage(d):
    d.polygon([p(1.4, 9.4), p(9.4, 1.4), p(11.6, 3.6), p(3.6, 11.6)], fill=255)
    d.polygon([p(5.2, 4.8), p(6.6, 3.4), p(9.6, 6.4), p(8.2, 7.8)], fill=0)


def drop(d):
    d.ellipse([p(2.6, 5.0), p(10.4, 12.4)], fill=255)
    d.polygon([p(6.5, 0.4), p(2.9, 7.0), p(10.1, 7.0)], fill=255)


def bolt(d):
    d.polygon([p(7.6, 0.6), p(2.4, 7.2), p(6.0, 7.2), p(4.6, 12.4), p(10.8, 5.4), p(7.0, 5.4)], fill=255)


def flame(d):
    d.polygon([p(6.5, 0.4), p(9.8, 4.6), p(11.4, 8.0), p(9.6, 11.8), p(6.5, 12.6),
               p(3.4, 11.8), p(1.6, 8.0), p(3.4, 5.4), p(4.6, 7.0), p(5.4, 3.6)], fill=255)
    d.ellipse([p(4.6, 7.4), p(8.4, 11.6)], fill=0)


def shield(d):
    d.polygon([p(6.5, 0.6), p(11.8, 2.4), p(11.4, 7.6), p(6.5, 12.4), p(1.6, 7.6), p(1.2, 2.4)], fill=255)
    d.line([p(6.5, 3.0), p(6.5, 9.6)], fill=0, width=S // 2)


def skull(d):
    d.ellipse([p(1.4, 0.8), p(11.6, 9.0)], fill=255)
    d.rectangle([p(3.6, 7.0), p(9.4, 12.2)], fill=255)
    d.ellipse([p(3.0, 4.0), p(5.6, 6.8)], fill=0)
    d.ellipse([p(7.4, 4.0), p(10.0, 6.8)], fill=0)
    d.line([p(5.4, 9.6), p(5.4, 12.2)], fill=0, width=S // 2)
    d.line([p(7.6, 9.6), p(7.6, 12.2)], fill=0, width=S // 2)


def leaf(d):
    d.polygon([p(1.2, 11.8), p(1.8, 5.6), p(6.4, 1.2), p(11.8, 1.0), p(11.6, 6.6), p(7.0, 11.4)], fill=255)
    d.line([p(1.6, 11.6), p(9.0, 4.2)], fill=0, width=S // 2)


def star(d):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5
        r = 6.0 if i % 2 == 0 else 2.6
        pts.append(p(6.5 + r * math.cos(a), 6.9 + r * math.sin(a)))
    d.polygon(pts, fill=255)


def snow(d):
    for i in range(3):
        a = i * math.pi / 3
        dx, dy = 5.6 * math.cos(a), 5.6 * math.sin(a)
        d.line([p(6.5 - dx, 6.5 - dy), p(6.5 + dx, 6.5 + dy)], fill=255, width=int(S * 1.3))
    d.ellipse([p(4.8, 4.8), p(8.2, 8.2)], fill=255)


def hourglass(d):
    d.polygon([p(2.4, 0.8), p(10.6, 0.8), p(6.5, 6.5)], fill=255)
    d.polygon([p(6.5, 6.5), p(10.6, 12.2), p(2.4, 12.2)], fill=255)
    d.rectangle([p(1.6, 0.2), p(11.4, 1.4)], fill=255)
    d.rectangle([p(1.6, 11.6), p(11.4, 12.8)], fill=255)


def fist(d):
    d.rounded_rectangle([p(1.6, 3.4), p(11.4, 11.6)], radius=2 * S, fill=255)
    for x in (4.2, 6.6, 9.0):
        d.line([p(x, 3.6), p(x, 6.6)], fill=0, width=S // 2)
    d.rectangle([p(4.0, 10.4), p(9.0, 12.4)], fill=255)


# name -> (drawer, top colour, bottom colour)
ICONS = {
    "heart": (heart, (214, 66, 77), (128, 24, 40)),
    "cross": (cross, (72, 176, 96), (28, 98, 52)),
    "syringe": (syringe, (52, 186, 190), (18, 98, 112)),
    "pill": (pill, (226, 132, 168), (132, 52, 92)),
    "bandage": (bandage, (206, 168, 112), (116, 84, 44)),
    "drop": (drop, (74, 150, 226), (28, 70, 140)),
    "bolt": (bolt, (236, 196, 62), (146, 104, 20)),
    "flame": (flame, (238, 128, 52), (150, 56, 18)),
    "shield": (shield, (110, 132, 214), (48, 58, 134)),
    "skull": (skull, (150, 150, 158), (66, 66, 74)),
    "leaf": (leaf, (132, 196, 70), (56, 110, 30)),
    "star": (star, (238, 214, 90), (160, 112, 26)),
    "snow": (snow, (140, 214, 240), (52, 112, 150)),
    "hourglass": (hourglass, (176, 120, 214), (88, 46, 134)),
    "fist": (fist, (214, 112, 86), (124, 44, 36)),
}


def make(name, drawer, top, bottom):
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    px = img.load()
    for y in range(H):
        t = y / (H - 1)
        base = tuple(int(top[i] * (1 - t) + bottom[i] * t) for i in range(3))
        for x in range(W):
            edge = min(x, y, W - 1 - x, H - 1 - y)
            if edge == 0:
                px[x, y] = (22, 22, 24, 255)
            elif edge == 1:
                px[x, y] = (58, 62, 65, 255)
            else:
                px[x, y] = base + (255,)
    px[0, 0] = (0, 0, 0, 0)
    px[0, H - 1] = (0, 0, 0, 0)

    mask, d = canvas()
    drawer(d)
    mask = mask.resize((G, G), Image.LANCZOS)
    ox, oy = (W - G) // 2 + 1, (H - G) // 2
    shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    glyph = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    glyph.paste((246, 248, 250, 255), (ox, oy), mask)
    shadow.paste((0, 0, 0, 120), (ox + 1, oy + 1), mask)
    img = Image.alpha_composite(img, shadow)
    img = Image.alpha_composite(img, glyph)
    img.save(os.path.join(OUT, name + ".png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, (drawer, top, bottom) in ICONS.items():
        make(name, drawer, top, bottom)
    # contact sheet for eyeballing
    sheet = Image.new("RGBA", (len(ICONS) * (W * 6 + 8) + 8, H * 6 + 16), (24, 26, 30, 255))
    for i, name in enumerate(ICONS):
        ic = Image.open(os.path.join(OUT, name + ".png")).resize((W * 6, H * 6), Image.NEAREST)
        sheet.alpha_composite(ic, (8 + i * (W * 6 + 8), 8))
    sheet.save(os.path.join(os.path.dirname(OUT), "contact.png"))
    print(len(ICONS), "icons")


if __name__ == "__main__":
    main()
