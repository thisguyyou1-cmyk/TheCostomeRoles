"""Draws the custom hats, visors, and nameplates used by the mod.

Run from the repository root: python tools/cosmetics/make_cosmetics.py
Needs Pillow.
"""

import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "assets", "cosmetics")
S = 4
INK = (18, 16, 22, 255)


def rgb(h, a=255):
    return ((h >> 16) & 255, (h >> 8) & 255, h & 255, a)


def shade(c, f=0.72):
    return (int(c[0] * f), int(c[1] * f), int(c[2] * f), c[3])


def light(c, f=0.35):
    return (int(c[0] + (255 - c[0]) * f), int(c[1] + (255 - c[1]) * f), int(c[2] + (255 - c[2]) * f), c[3])


class Canvas:
    def __init__(self, w=300, h=375):
        self.w, self.h = w, h
        self.im = Image.new("RGBA", (w * S, h * S), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def _p(self, pts):
        return [(x * S, y * S) for x, y in pts]

    def _b(self, b):
        return [v * S for v in b]

    def poly(self, pts, fill, w=5):
        p = self._p(pts)
        self.d.polygon(p, fill=fill)
        if w:
            self.d.line(p + [p[0]], fill=INK, width=int(w * S), joint="curve")
            for x, y in p:
                r = w * S / 2
                self.d.ellipse([x - r, y - r, x + r, y + r], fill=INK)

    def ell(self, b, fill, w=5):
        self.d.ellipse(self._b(b), fill=fill, outline=INK if w else None, width=int(w * S))

    def rect(self, b, fill, r=6, w=5):
        self.d.rounded_rectangle(self._b(b), radius=r * S, fill=fill, outline=INK if w else None, width=int(w * S))

    def line(self, pts, fill, w=4):
        p = self._p(pts)
        self.d.line(p, fill=fill, width=int(w * S), joint="curve")
        for x, y in (p[0], p[-1]):
            r = w * S / 2
            self.d.ellipse([x - r, y - r, x + r, y + r], fill=fill)

    def tube(self, pts, fill, w=8, o=4):
        self.line(pts, INK, w + o * 2)
        self.line(pts, fill, w)

    def arc(self, b, a0, a1, fill, w=4):
        self.d.arc(self._b(b), a0, a1, fill=fill, width=int(w * S))

    def pie(self, b, a0, a1, fill, w=5):
        self.d.chord(self._b(b), a0, a1, fill=fill, outline=INK if w else None, width=int(w * S))

    def star(self, cx, cy, r, fill, n=5, inner=0.45, w=4, rot=-90):
        pts = []
        for i in range(n * 2):
            rr = r if i % 2 == 0 else r * inner
            a = math.radians(rot + i * 180 / n)
            pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
        self.poly(pts, fill, w)

    def heart(self, cx, cy, r, fill, w=4):
        pts = []
        for i in range(60):
            t = i / 60 * 2 * math.pi
            x = 16 * math.sin(t) ** 3
            y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
            pts.append((cx + x * r / 16, cy + y * r / 16))
        self.poly(pts, fill, w)

    def clip(self, shape, draw):
        """Draw inside a mask."""
        layer = Canvas(self.w, self.h)
        draw(layer)
        mask = Image.new("L", self.im.size, 0)
        shape(ImageDraw.Draw(mask))
        a = layer.im.getchannel("A")
        layer.im.putalpha(ImageChops.multiply(a, mask))
        self.im.alpha_composite(layer.im)

    def dome(self, b, fill, w=5):
        x0, y0, x1, y1 = b
        self.pie((x0, y0, x1, y1 + (y1 - y0)), 180, 360, fill, w)

    def out(self):
        return self.im.resize((self.w, self.h), Image.LANCZOS)


def bez(p0, p1, p2, n=16):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1]) for t in (i / n for i in range(n + 1))]


# Head sits around x 115-225, top y 116. Hats rest near y 145. Visor is about x 148-243, y 146-213.
HX = 172
HY = 146

hats = {}
visors = {}
plates = {}


def hat(key, name, back=False):
    def wrap(fn):
        hats[key] = (name, fn, back)
        return fn
    return wrap


def visor(key, name):
    def wrap(fn):
        visors[key] = (name, fn)
        return fn
    return wrap


def plate(key, name):
    def wrap(fn):
        plates[key] = (name, fn)
        return fn
    return wrap


# ---------------- Hats ----------------

@hat("crown", "Golden Crown")
def _(c):
    g = rgb(0xFFC93C)
    c.poly([(122, HY), (116, 82), (146, 110), (172, 70), (198, 110), (228, 82), (222, HY)], g)
    c.rect((120, 128, 224, HY + 4), shade(g, 0.85), 5)
    for x, col in ((142, 0xE53935), (172, 0x29B6F6), (202, 0x43A047)):
        c.ell((x - 7, 131, x + 7, 145), rgb(col), 3)
    for x, y in ((116, 80), (172, 68), (228, 80)):
        c.ell((x - 8, y - 8, x + 8, y + 8), rgb(0xFFF3C4), 4)


@hat("tophat", "Midnight Top Hat")
def _(c):
    k = rgb(0x2B2D42)
    c.poly([(134, 140), (130, 58), (214, 58), (210, 140)], k)
    c.ell((130, 48, 214, 68), light(k, 0.15))
    c.poly([(133, 112), (211, 112), (210, 132), (134, 132)], rgb(0xC62828), 4)
    c.ell((104, 130, 240, 156), k)
    c.line([(146, 72), (148, 104)], light(k, 0.3), 4)


@hat("party", "Party Hat")
def _(c):
    p = rgb(0xFF4FA3)
    pts = [(132, HY), (176, 52), (214, HY)]
    c.poly(pts, p)
    c.clip(lambda d: d.polygon([(x * S, y * S) for x, y in pts]), lambda l: [
        l.line([(110, y), (240, y - 30)], rgb(0xFFE14D), 9) for y in (90, 120, 150)])
    c.poly(pts, None)
    c.ell((162, 38, 190, 66), rgb(0x4DD0E1), 4)


@hat("wizard", "Star Wizard Hat")
def _(c):
    b = rgb(0x3F3DA8)
    c.poly([(124, 140), (150, 90), (168, 50), (210, 34), (196, 66), (220, 140)], b)
    c.ell((100, 128, 244, 158), shade(b, 0.85))
    c.star(170, 108, 12, rgb(0xFFD54A), w=3)
    c.star(186, 78, 7, rgb(0xFFD54A), w=2)


@hat("beanie", "Cozy Beanie")
def _(c):
    r = rgb(0xE4572E)
    c.ell((156, 62, 188, 94), rgb(0xFFF4E0))
    c.dome((114, 84, 230, 142), r)
    for x in (140, 160, 184, 204):
        c.line([(x, 104), (x, 128)], shade(r), 3)
    c.rect((108, 124, 236, 152), light(r, 0.15), 10)


@hat("cap", "Backwards Cap")
def _(c):
    b = rgb(0x1E88E5)
    c.ell((74, 124, 150, 148), shade(b, 0.8))
    c.dome((114, 88, 232, 146), b)
    c.arc((150, 90, 200, 200), 200, 300, shade(b), 3)
    c.ell((166, 82, 180, 94), light(b), 3)
    c.pie((196, 126, 222, 160), 180, 360, rgb(0xFFFFFF), 3)


@hat("halo", "Angel Halo")
def _(c):
    g = rgb(0xFFE066)
    c.ell((122, 70, 222, 100), g, 4)
    c.d.ellipse(c._b((138, 79, 206, 91)), fill=(0, 0, 0, 0), outline=INK, width=3 * S)
    c.arc((128, 74, 216, 96), 200, 260, rgb(0xFFFFFF), 3)


@hat("horns", "Devil Horns")
def _(c):
    r = rgb(0xD32F2F)
    for x, s in ((138, -1), (204, 1)):
        pts = bez((x - 14, 140), (x + s * 10, 100), (x + s * 22, 72)) + bez((x + s * 22, 72), (x + 6, 110), (x + 14, 140))[1:]
        c.poly(pts, r)
        c.line(bez((x - 4, 132), (x + s * 6, 108), (x + s * 14, 88)), light(r), 3)


@hat("catears", "Cat Ears")
def _(c):
    k = rgb(0xF5F5F5)
    for x, s in ((136, -1), (206, 1)):
        c.poly([(x - 20, 142), (x + s * 8, 84), (x + 20, 138)], k)
        c.poly([(x - 9, 134), (x + s * 6, 102), (x + 9, 132)], rgb(0xFF9EB5), 0)


@hat("bunny", "Bunny Ears")
def _(c):
    k = rgb(0xFAFAFA)
    for x, s in ((148, -1), (194, 1)):
        outer = bez((x - 12, 136), (x + s * 30 - 14, 70), (x + s * 18, 30)) + bez((x + s * 18, 30), (x + s * 30 + 14, 70), (x + 12, 136))[1:]
        c.poly(outer, k)
        inner = bez((x - 5, 128), (x + s * 22 - 6, 80), (x + s * 16, 50)) + bez((x + s * 16, 50), (x + s * 26 + 6, 80), (x + 5, 128))[1:]
        c.poly(inner, rgb(0xFFB3C7), 0)
    c.arc((118, 112, 226, 200), 200, 340, INK, 10)
    c.arc((120, 114, 224, 198), 202, 338, rgb(0xFF6FA5), 5)


@hat("headphones", "Gamer Headset")
def _(c):
    k = rgb(0x37474F)
    c.arc((108, 96, 236, 230), 190, 350, INK, 16)
    c.arc((111, 99, 233, 227), 192, 348, rgb(0x00E5FF), 8)
    c.rect((96, 146, 128, 200), k, 12)
    c.rect((104, 158, 118, 188), rgb(0x00E5FF), 5, 0)
    c.tube([(114, 198), (124, 222), (160, 230)], k, 4, 3)
    c.ell((156, 222, 174, 238), rgb(0x00E5FF), 3)


@hat("cowboy", "Cowboy Hat")
def _(c):
    b = rgb(0xA0673A)
    c.poly([(130, 136), (136, 82), (158, 76), (172, 88), (186, 76), (208, 82), (214, 136)], b)
    c.poly([(132, 116), (212, 116), (213, 132), (131, 132)], rgb(0x5D3A1A), 3)
    brim = bez((90, 116), (172, 196), (254, 116)) + bez((254, 116), (172, 150), (90, 116))[1:-1]
    c.poly(brim, light(b, 0.1))


@hat("viking", "Viking Helmet")
def _(c):
    m = rgb(0x9EA7B3)
    bone = rgb(0xFFF1D6)
    for x, s in ((124, -1), (220, 1)):
        pts = bez((x, 128), (x + s * 40, 120), (x + s * 36, 70)) + bez((x + s * 36, 70), (x + s * 20, 104), (x, 108))[1:]
        c.poly(pts, bone)
    c.dome((114, 84, 230, 146), m)
    c.rect((110, 130, 234, 150), rgb(0xC9A227), 6)
    c.line([(172, 90), (172, 130)], shade(m), 5)


@hat("pirate", "Pirate Hat")
def _(c):
    k = rgb(0x262626)
    c.poly([(96, 136), (120, 96), (172, 78), (224, 96), (248, 136), (172, 150)], k)
    c.line([(104, 132), (172, 144), (240, 132)], rgb(0xD4AF37), 4)
    c.ell((160, 96, 184, 118), rgb(0xFFFFFF), 3)
    c.ell((165, 103, 171, 109), INK, 0)
    c.ell((173, 103, 179, 109), INK, 0)


@hat("chef", "Chef Hat")
def _(c):
    w = rgb(0xFFFFFF)
    for x, y, r in ((140, 78, 24), (204, 78, 24), (172, 66, 28)):
        c.ell((x - r, y - r, x + r, y + r), w)
    c.rect((128, 80, 216, 140), w, 8)
    c.rect((132, 76, 212, 100), w, 0, 0)
    for x in (152, 172, 192):
        c.line([(x, 92), (x, 124)], rgb(0xCFD8DC), 3)
    c.rect((124, 126, 220, 150), rgb(0xECEFF1), 5)


@hat("propeller", "Propeller Cap")
def _(c):
    c.dome((116, 92, 228, 148), rgb(0xFFCA28))
    c.clip(lambda d: d.chord([116 * S, 92 * S, 228 * S, 204 * S], 180, 360, fill=255), lambda l: (
        l.poly([(172, 90), (110, 150), (150, 150)], rgb(0xEF5350), 0),
        l.poly([(172, 90), (194, 150), (234, 150)], rgb(0x42A5F5), 0)))
    c.dome((116, 92, 228, 148), None)
    c.tube([(172, 94), (172, 74)], rgb(0xB0BEC5), 4, 3)
    c.ell((136, 66, 172, 80), rgb(0x66BB6A), 4)
    c.ell((172, 66, 208, 80), rgb(0xEF5350), 4)


@hat("flower", "Flower Crown")
def _(c):
    c.tube(bez((114, 146), (172, 108), (230, 146)), rgb(0x43A047), 6, 3)
    cols = [0xFF80AB, 0xFFEB3B, 0xFFFFFF, 0xCE93D8, 0xFF8A65]
    for i, (x, y) in enumerate(bez((120, 142), (172, 108), (224, 142), 4)):
        for a in range(5):
            t = math.radians(a * 72)
            px, py = x + 8 * math.cos(t), y + 8 * math.sin(t)
            c.ell((px - 7, py - 7, px + 7, py + 7), rgb(cols[i]), 3)
        c.ell((x - 5, y - 5, x + 5, y + 5), rgb(0xFFB300), 2)


@hat("santa", "Winter Hat")
def _(c):
    r = rgb(0xD50000)
    c.poly(bez((118, 140), (140, 60), (214, 70)) + bez((214, 70), (250, 80), (250, 120))[1:] + [(226, 140)], r)
    c.rect((110, 128, 234, 154), rgb(0xFFFFFF), 12)
    c.ell((238, 112, 264, 138), rgb(0xFFFFFF), 4)


@hat("pumpkin", "Pumpkin Head")
def _(c):
    o = rgb(0xFF8F00)
    c.tube([(172, 84), (176, 66)], rgb(0x558B2F), 6, 3)
    c.ell((112, 80, 232, 152), o)
    c.arc((140, 82, 204, 150), 100, 260, shade(o), 3)
    c.arc((140, 82, 204, 150), 280, 80, shade(o), 3)
    c.poly([(144, 112), (156, 98), (164, 114)], rgb(0xFFE082), 3)
    c.poly([(182, 114), (190, 98), (202, 112)], rgb(0xFFE082), 3)
    c.poly([(146, 126), (198, 126), (186, 138), (172, 132), (158, 138)], rgb(0xFFE082), 3)


@hat("detective", "Detective Hat")
def _(c):
    b = rgb(0x8D6E63)
    c.ell((92, 128, 252, 152), shade(b, 0.85))
    c.dome((116, 86, 228, 142), b)
    c.clip(lambda d: d.chord([116 * S, 86 * S, 228 * S, 198 * S], 180, 360, fill=255), lambda l: [
        l.line([(x, 80), (x, 150)], shade(b), 3) for x in range(126, 230, 16)] + [
        l.line([(110, y), (234, y)], shade(b), 3) for y in range(96, 150, 14)])
    c.dome((116, 86, 228, 142), None)
    c.ell((164, 80, 180, 94), shade(b), 3)


@hat("sheriff", "Sheriff Hat")
def _(c):
    b = rgb(0xD7B98E)
    c.poly([(128, 136), (134, 84), (172, 74), (210, 84), (216, 136)], b)
    c.rect((130, 116, 214, 132), rgb(0x6D4C41), 3, 3)
    c.ell((94, 128, 250, 154), b)
    c.star(172, 104, 14, rgb(0xFFD54A), w=3)


@hat("medic", "Medic Cap")
def _(c):
    c.poly([(126, 148), (114, 104), (172, 92), (230, 104), (218, 148)], rgb(0xFFFFFF))
    c.rect((164, 108, 180, 140), rgb(0xE53935), 2, 0)
    c.rect((156, 116, 188, 132), rgb(0xE53935), 2, 0)
    c.line([(126, 140), (218, 140)], rgb(0xB0BEC5), 3)


@hat("jester", "Jester Hat")
def _(c):
    a, b = rgb(0x8E24AA), rgb(0x43A047)
    c.poly(bez((120, 140), (110, 70), (84, 96)) + bez((84, 96), (150, 70), (176, 140))[1:], a)
    c.poly(bez((168, 140), (194, 70), (260, 96)) + bez((260, 96), (234, 70), (224, 140))[1:], b)
    c.poly([(150, 140), (172, 62), (194, 140)], rgb(0xFDD835))
    for x, y in ((84, 98), (260, 98), (172, 60)):
        c.ell((x - 9, y - 9, x + 9, y + 9), rgb(0xFFB300), 4)
    c.rect((114, 130, 230, 150), rgb(0xE53935), 6)


@hat("mushroom", "Mushroom Cap")
def _(c):
    r = rgb(0xE53935)
    c.dome((96, 70, 248, 140), r)
    for x, y, s in ((130, 112, 10), (172, 92, 12), (214, 114, 10), (160, 124, 7)):
        c.ell((x - s, y - s, x + s, y + s), rgb(0xFFFFFF), 0)
    c.rect((104, 134, 240, 150), rgb(0xFFF3E0), 8)


@hat("antenna", "Alien Antennae")
def _(c):
    g = rgb(0x76FF03)
    for x, s in ((150, -1), (194, 1)):
        c.tube(bez((x, 132), (x + s * 6, 90), (x + s * 26, 66)), rgb(0x9CCC65), 5, 3)
        c.ell((x + s * 26 - 12, 54, x + s * 26 + 12, 78), g, 4)


@hat("cape", "Hero Cape", back=True)
def _(c):
    r = rgb(0xE53935)
    pts = [(130, 200), (90, 210), (52, 300), (80, 316), (104, 304), (130, 320), (160, 300), (170, 210)]
    c.poly(pts, r)
    c.line([(110, 220), (84, 296)], shade(r), 4)
    c.line([(140, 224), (128, 304)], shade(r), 4)


@hat("wings", "Feather Wings", back=True)
def _(c):
    w = rgb(0xFFFFFF)
    pts = bez((120, 210), (60, 110), (24, 150)) + bez((24, 150), (30, 220), (70, 250))[1:] + bez((70, 250), (100, 270), (124, 250))[1:]
    c.poly(pts, w)
    for i in range(3):
        c.line(bez((110, 220 + i * 10), (70, 190 + i * 18), (40 + i * 12, 170 + i * 26)), rgb(0xB3E5FC), 4)


@hat("jetpack", "Rocket Pack", back=True)
def _(c):
    m = rgb(0xB0BEC5)
    c.poly([(66, 280), (84, 340), (102, 280)], rgb(0xFF9800), 4)
    c.poly([(74, 282), (84, 318), (94, 282)], rgb(0xFFEB3B), 0)
    c.rect((60, 176, 108, 284), m, 14)
    c.pie((60, 160, 108, 208), 180, 360, rgb(0xE53935))
    c.rect((56, 270, 112, 288), rgb(0x546E7A), 4, 4)
    c.line([(72, 196), (72, 260)], rgb(0xFFFFFF), 4)


# ---------------- Visors ----------------

VX0, VY0, VX1, VY1 = 148, 146, 243, 213


def lens(c, fill, shine=True):
    c.rect((VX0, VY0, VX1, VY1), fill, 30, 6)
    c.clip(lambda d: d.rounded_rectangle([(VX0 + 6) * S, (VY0 + 6) * S, (VX1 - 6) * S, (VY1 - 6) * S], radius=24 * S, fill=255),
           lambda l: l.ell((VX0 - 10, VY0 + 34, VX1 + 10, VY1 + 40), shade(fill, 0.75), 0))
    if shine:
        c.rect((VX0 + 34, VY0 + 12, VX1 - 14, VY0 + 22), light(fill, 0.6), 5, 0)


@visor("ruby", "Ruby Visor")
def _(c):
    lens(c, rgb(0xE53950))


@visor("emerald", "Emerald Visor")
def _(c):
    lens(c, rgb(0x2ECC71))


@visor("gold", "Gold Visor")
def _(c):
    lens(c, rgb(0xF5C542))


@visor("galaxy", "Galaxy Visor")
def _(c):
    lens(c, rgb(0x3B1F7A), False)
    rnd = random.Random(3)
    for _ in range(14):
        x, y = rnd.randint(VX0 + 14, VX1 - 14), rnd.randint(VY0 + 12, VY1 - 12)
        r = rnd.choice((1.5, 2, 2.5))
        c.ell((x - r, y - r, x + r, y + r), rgb(0xFFFFFF), 0)
    c.star(VX0 + 64, VY0 + 24, 9, rgb(0xFFD54A), w=0)


@visor("sunset", "Sunset Visor")
def _(c):
    c.rect((VX0, VY0, VX1, VY1), rgb(0xFF7043), 30, 6)

    def bands(l):
        for i, col in enumerate((0x7E57C2, 0xEC407A, 0xFF7043, 0xFFCA28)):
            l.rect((VX0, VY0 + i * 17, VX1, VY0 + i * 17 + 18), rgb(col), 0, 0)
        l.ell((VX0 + 30, VY0 + 30, VX0 + 66, VY0 + 66), rgb(0xFFF59D), 0)
    c.clip(lambda d: d.rounded_rectangle([(VX0 + 6) * S, (VY0 + 6) * S, (VX1 - 6) * S, (VY1 - 6) * S], radius=24 * S, fill=255), bands)


@visor("shades", "Cool Shades")
def _(c):
    k = rgb(0x1C1C1C)
    c.tube([(112, 166), (150, 168)], k, 5, 2)
    c.rect((146, 158, 192, 196), k, 10, 4)
    c.rect((198, 158, 246, 196), k, 10, 4)
    c.line([(190, 166), (200, 166)], INK, 6)
    c.line([(156, 168), (166, 168)], rgb(0xFFFFFF), 3)
    c.line([(208, 168), (218, 168)], rgb(0xFFFFFF), 3)


@visor("hearts", "Heart Glasses")
def _(c):
    c.tube([(112, 168), (150, 170)], rgb(0xFF4F8B), 4, 2)
    c.heart(172, 180, 22, rgb(0xFF4F8B), 4)
    c.heart(222, 180, 22, rgb(0xFF4F8B), 4)
    c.line([(190, 172), (204, 172)], INK, 5)


@visor("stars", "Star Glasses")
def _(c):
    c.tube([(112, 168), (150, 170)], rgb(0xFFC107), 4, 2)
    c.star(172, 180, 26, rgb(0xFFC107), w=4)
    c.star(224, 180, 26, rgb(0xFFC107), w=4)


@visor("nerd", "Nerd Glasses")
def _(c):
    c.tube([(112, 168), (148, 170)], INK, 3, 1)
    for x in (172, 222):
        c.ell((x - 22, 158, x + 22, 202), rgb(0xE3F2FD, 200), 5)
        c.line([(x - 10, 170), (x - 2, 164)], rgb(0xFFFFFF), 3)
    c.line([(194, 176), (200, 176)], INK, 5)


@visor("goggles", "Lab Goggles")
def _(c):
    c.tube([(110, 176), (150, 176)], rgb(0x455A64), 8, 3)
    c.rect((142, 150, 250, 206), rgb(0x78909C), 18)
    c.rect((152, 158, 240, 198), rgb(0x80DEEA), 12, 3)
    c.line([(196, 158), (196, 198)], rgb(0x78909C), 5)
    c.line([(162, 168), (176, 164)], rgb(0xFFFFFF), 3)


@visor("eyepatch", "Pirate Eyepatch")
def _(c):
    c.line([(112, 150), (240, 196)], INK, 5)
    c.ell((196, 158, 240, 202), rgb(0x212121), 4)


@visor("monocle", "Fancy Monocle")
def _(c):
    c.line(bez((232, 198), (246, 230), (226, 250)), rgb(0xD4AF37), 3)
    c.ell((194, 154, 242, 202), rgb(0xE1F5FE, 170), 0)
    c.arc((194, 154, 242, 202), 0, 360, INK, 9)
    c.arc((196, 156, 240, 200), 0, 360, rgb(0xD4AF37), 5)


@visor("mustache", "Curly Mustache")
def _(c):
    b = rgb(0x5D4037)
    pts = bez((200, 218), (170, 206), (150, 226)) + bez((150, 226), (176, 240), (200, 228))[1:] + \
        bez((200, 228), (224, 240), (250, 226))[1:] + bez((250, 226), (230, 206), (200, 218))[1:-1]
    c.poly(pts, b, 4)


@visor("scarf", "Winter Scarf")
def _(c):
    r = rgb(0xD32F2F)
    c.poly([(150, 236), (138, 296), (164, 300), (172, 240)], shade(r, 0.85))
    c.rect((108, 214, 238, 246), r, 14)
    for x in range(124, 230, 18):
        c.line([(x, 220), (x, 240)], rgb(0xFFFFFF), 4)


@visor("bowtie", "Bow Tie")
def _(c):
    r = rgb(0x1E88E5)
    c.poly([(198, 232), (164, 216), (164, 250)], r)
    c.poly([(198, 232), (232, 216), (232, 250)], r)
    c.ell((190, 224, 206, 240), shade(r), 4)


@visor("bandana", "Outlaw Bandana")
def _(c):
    r = rgb(0xC62828)
    c.poly([(112, 214), (238, 214), (220, 250), (190, 272), (140, 246)], r)
    for x, y in ((140, 226), (170, 236), (200, 228), (188, 252)):
        c.ell((x - 3, y - 3, x + 3, y + 3), rgb(0xFFFFFF), 0)


@visor("blush", "Rosy Cheeks")
def _(c):
    c.ell((138, 212, 172, 230), rgb(0xFF8FAB), 2)
    c.ell((210, 212, 240, 230), rgb(0xFF8FAB), 2)


@visor("mask", "Hero Mask")
def _(c):
    k = rgb(0x212121)
    c.poly([(112, 160), (150, 150), (244, 150), (252, 176), (240, 206), (150, 206), (112, 196)], k)
    c.ell((160, 166, 190, 188), rgb(0xFFFFFF), 0)
    c.ell((204, 166, 234, 188), rgb(0xFFFFFF), 0)


@visor("cyber", "Cyber Visor")
def _(c):
    c.poly([(112, 162), (150, 152), (246, 156), (252, 184), (240, 202), (150, 204), (112, 194)], rgb(0x263238))
    c.rect((150, 170, 244, 186), rgb(0x00E5FF), 6, 0)
    c.rect((180, 174, 230, 182), rgb(0xE0FFFF), 4, 0)


@visor("necklace", "Gold Chain")
def _(c):
    g = rgb(0xFFC93C)
    c.tube(bez((118, 220), (190, 270), (234, 222)), g, 5, 2)
    c.ell((176, 240, 204, 268), g, 4)
    c.star(190, 254, 8, rgb(0xFFF3C4), w=0)


# ---------------- Nameplates ----------------

PW, PH = 275, 68


def base(c, top, bottom, border=None):
    def fill(l):
        for y in range(PH):
            t = y / (PH - 1)
            col = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,)
            l.d.rectangle([0, y * S, PW * S, (y + 1) * S], fill=col)
    c.rect((2, 2, PW - 2, PH - 2), top, 8, 0)
    c.clip(lambda d: d.rounded_rectangle([2 * S, 2 * S, (PW - 2) * S, (PH - 2) * S], radius=8 * S, fill=255), fill)


def inside(c, fn):
    c.clip(lambda d: d.rounded_rectangle([2 * S, 2 * S, (PW - 2) * S, (PH - 2) * S], radius=8 * S, fill=255), fn)


def frame(c, col=INK):
    c.d.rounded_rectangle(c._b((2, 2, PW - 2, PH - 2)), radius=8 * S, outline=col, width=3 * S)


def scatter(l, seed, n, fn):
    rnd = random.Random(seed)
    for _ in range(n):
        fn(l, rnd.uniform(0, PW), rnd.uniform(0, PH), rnd)


@plate("night", "Starry Night")
def _(c):
    base(c, rgb(0x2C3E8C), rgb(0x6A4FB0))
    inside(c, lambda l: scatter(l, 1, 40, lambda l, x, y, r: l.ell((x - 1.2, y - 1.2, x + 1.2, y + 1.2), rgb(0xFFFFFF, 220), 0)))
    inside(c, lambda l: l.ell((226, 10, 256, 40), rgb(0xFFF4C2), 0))
    inside(c, lambda l: l.ell((234, 6, 264, 36), rgb(0x3A4293), 0))
    frame(c)


@plate("sunset", "Sunset")
def _(c):
    base(c, rgb(0xFF7E5F), rgb(0xFEB47B))
    inside(c, lambda l: l.ell((200, 30, 260, 90), rgb(0xFFF1B8), 0))
    inside(c, lambda l: l.poly([(0, 70), (0, 52), (60, 40), (120, 56), (180, 44), (275, 58), (275, 70)], rgb(0x6A2C70), 0))
    frame(c)


@plate("ocean", "Ocean Waves")
def _(c):
    base(c, rgb(0x29B6F6), rgb(0x01579B))

    def waves(l):
        for k in range(3):
            pts = [(x, 30 + k * 14 + 4 * math.sin(x / 14 + k)) for x in range(0, PW + 5, 5)]
            l.line(pts, rgb(0xE1F5FE, 160), 2)
    inside(c, waves)
    frame(c)


@plate("forest", "Forest")
def _(c):
    base(c, rgb(0xA5D6A7), rgb(0x388E3C))

    def trees(l):
        for x in range(10, PW, 34):
            l.poly([(x, 30), (x - 12, 70), (x + 12, 70)], rgb(0x1B5E20, 200), 0)
    inside(c, trees)
    frame(c)


@plate("lava", "Lava")
def _(c):
    base(c, rgb(0x3E0A00), rgb(0xD84315))
    inside(c, lambda l: scatter(l, 4, 22, lambda l, x, y, r: l.ell((x - 3, y - 3, x + 3, y + 3), rgb(0xFFB300, 200), 0)))
    frame(c)


@plate("ice", "Frost")
def _(c):
    base(c, rgb(0xE0F7FA), rgb(0x81D4FA))

    def flakes(l):
        scatter(l, 5, 14, lambda l, x, y, r: [l.line([(x - 5, y), (x + 5, y)], rgb(0xFFFFFF), 1.5),
                                                l.line([(x, y - 5), (x, y + 5)], rgb(0xFFFFFF), 1.5)])
    inside(c, flakes)
    frame(c)


@plate("candy", "Candy Stripes")
def _(c):
    base(c, rgb(0xFFC1E3), rgb(0xFF8FC7))
    inside(c, lambda l: [l.line([(x, -10), (x + 40, 80)], rgb(0xFFFFFF, 150), 8) for x in range(-40, PW, 30)])
    frame(c)


@plate("rainbow", "Rainbow")
def _(c):
    base(c, rgb(0xFFFFFF), rgb(0xFFFFFF))
    cols = [0xEF5350, 0xFFA726, 0xFFEE58, 0x66BB6A, 0x42A5F5, 0xAB47BC]
    inside(c, lambda l: [l.rect((0, i * PH / 6, PW, (i + 1) * PH / 6 + 1), rgb(col), 0, 0) for i, col in enumerate(cols)])
    frame(c)


@plate("gold", "Gold Rush")
def _(c):
    base(c, rgb(0xFFE082), rgb(0xC79100))
    inside(c, lambda l: scatter(l, 6, 10, lambda l, x, y, r: l.star(x, y, 5, rgb(0xFFFDE7, 220), n=4, inner=0.3, w=0)))
    frame(c, rgb(0x6D4C00))


@plate("neon", "Neon Grid")
def _(c):
    base(c, rgb(0x3A1A66), rgb(0x5C2A8A))

    def grid(l):
        for x in range(0, PW, 20):
            l.line([(x, 0), (x, PH)], rgb(0xFF00E5, 120), 1)
        for y in range(0, PH, 14):
            l.line([(0, y), (PW, y)], rgb(0x00E5FF, 120), 1)
    inside(c, grid)
    frame(c, rgb(0x00E5FF))


@plate("hearts", "Sweetheart")
def _(c):
    base(c, rgb(0xFF8A80), rgb(0xE53935))
    inside(c, lambda l: scatter(l, 7, 12, lambda l, x, y, r: l.heart(x, y, r.uniform(4, 8), rgb(0xFFCDD2, 200), 0)))
    frame(c)


@plate("space", "Deep Space")
def _(c):
    base(c, rgb(0x2A2A55), rgb(0x4A3A80))
    inside(c, lambda l: scatter(l, 8, 50, lambda l, x, y, r: l.ell((x - 1, y - 1, x + 1, y + 1), rgb(0xFFFFFF, 200), 0)))
    inside(c, lambda l: (l.ell((214, 18, 250, 54), rgb(0xFF8A65), 0), l.arc((202, 30, 262, 44), 0, 360, rgb(0xFFE0B2), 2)))
    frame(c)


@plate("meadow", "Flower Meadow")
def _(c):
    base(c, rgb(0xC5E1A5), rgb(0x7CB342))
    inside(c, lambda l: scatter(l, 9, 16, lambda l, x, y, r: l.ell((x - 3, y - 3, x + 3, y + 3), rgb(r.choice((0xFFFFFF, 0xFFEB3B, 0xF48FB1))), 0)))
    frame(c)


@plate("storm", "Thunderstorm")
def _(c):
    base(c, rgb(0x37474F), rgb(0x102027))
    inside(c, lambda l: l.poly([(232, 6), (214, 38), (228, 38), (218, 64), (246, 28), (232, 28), (242, 6)], rgb(0xFFEB3B), 0))
    inside(c, lambda l: scatter(l, 10, 30, lambda l, x, y, r: l.line([(x, y), (x - 3, y + 7)], rgb(0x90CAF9, 150), 1)))
    frame(c)


@plate("fireworks", "New Year Fireworks")
def _(c):
    base(c, rgb(0x2E3A7A), rgb(0x5A3F96))

    def burst(l, cx, cy, col):
        for i in range(12):
            a = i * math.pi / 6
            l.line([(cx + 5 * math.cos(a), cy + 5 * math.sin(a)), (cx + 16 * math.cos(a), cy + 16 * math.sin(a))], rgb(col), 2)
    inside(c, lambda l: (burst(l, 230, 26, 0xFFD54A), burst(l, 180, 44, 0xFF4081), burst(l, 120, 20, 0x40C4FF)))
    frame(c)


@plate("camo", "Camouflage")
def _(c):
    base(c, rgb(0x6B7B3A), rgb(0x55632C))
    inside(c, lambda l: scatter(l, 11, 26, lambda l, x, y, r: l.ell((x - 14, y - 8, x + 14, y + 8), rgb(r.choice((0x3E4A1F, 0x8D7B4A, 0x2E2E1E)), 220), 0)))
    frame(c)


SOURCE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "source")


def photo(c, name, crop, box, radius, w=4):
    src = Image.open(os.path.join(SOURCE, name)).convert("RGBA")
    if crop:
        src = src.crop(crop)
    x0, y0, x1, y1 = [int(v * S) for v in box]
    img = ImageOps.fit(src, (x1 - x0, y1 - y0), Image.LANCZOS)
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, img.size[0] - 1, img.size[1] - 1], radius=radius * S, fill=255)
    c.im.paste(img, (x0, y0), mask)
    c.rect(box, None, radius, w)


@hat("daboi", "Da Boi Phonk Poster")
def _(c):
    c.tube([(172, 128), (172, 104)], rgb(0x8D6E63), 5, 3)
    photo(c, "daboi.jpg", None, (132, 8, 212, 114), 6)


@visor("daboi", "Da Boi Phonk Visor")
def _(c):
    photo(c, "daboi.jpg", (150, 420, 780, 900), (VX0, VY0, VX1, VY1), 26, 6)


@plate("daboi", "Da Boi Phonk")
def _(c):
    photo(c, "daboi.jpg", (0, 560, 896, 800), (2, 2, PW - 2, PH - 2), 8, 3)


def climb_of(img):
    """Shift a front hat onto the climbing pose."""
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    out.paste(img, (-16, -4))
    return out


def save(img, name):
    img.save(os.path.join(OUT, name + ".png"), optimize=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    lines = []
    for key, (name, fn, back) in hats.items():
        c = Canvas()
        fn(c)
        img = c.out()
        save(img, f"hat_{key}")
        if not back:
            save(climb_of(img), f"hat_{key}_climb")
        lines.append(f"hat|{key}|{name}|{'back' if back else 'front'}")
    for key, (name, fn) in visors.items():
        c = Canvas()
        fn(c)
        save(c.out(), f"visor_{key}")
        lines.append(f"visor|{key}|{name}|")
    for key, (name, fn) in plates.items():
        c = Canvas(PW, PH)
        fn(c)
        save(c.out(), f"plate_{key}")
        lines.append(f"plate|{key}|{name}|")
    with open(os.path.join(OUT, "index.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")
    print(f"{len(hats)} hats, {len(visors)} visors, {len(plates)} nameplates")


if __name__ == "__main__":
    main()
