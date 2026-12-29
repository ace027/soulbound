"""Puts a whole person together: head, hair, body and clothes as Parts with pictures and weights, ready to look at or to hand to the game."""
import numpy as np

from .form import *
from .solid import *
from . import body, build, ear, hair, head

TALL = 1.843   # the crown, without hair or soles, of a Human in the game


def away3(line, p):
    """Distance from points to a path in space, and how far along it (0 to 1) the nearest spot lies."""
    line = np.asarray(line, float)
    best, at = np.full(len(p), 1e9), np.zeros(len(p))
    n = len(line) - 1
    for i, (a, b) in enumerate(zip(line[:-1], line[1:])):
        d = b - a
        t = np.clip(((p - a) @ d) / max(d @ d, 1e-12), 0, 1)
        e = np.linalg.norm(p - a - t[:, None] * d, axis=1)
        m = e < best
        best[m], at[m] = e[m], (i + t[m]) / n
    return best, at


class Person:
    def __init__(self, race, head_=None, body_=None, ears=None, head_size=1.0, skin="ffece2", skin_shade="f3b9a6"):
        self.race = race
        s = head_ or head.shape()
        self.head = head.Head({**s, "skin": {**s["skin"], "base": skin, "shade": skin_shade}})   # one skin for face, ears, neck and hands
        self.body = body.Body(body_)
        self.size = head_size
        self.at = np.array([0, -0.006, 1.463])
        self.k = TALL / (self.at[2] + 0.231 * head_size)
        self.skin, self.shade = rgb(skin), rgb(skin_shade)
        self.parts, self.ears = [], ears
        self.fist = self.at * 0
        self.bones = build.bones(self)

    def build(self, tall=1.0, **sizes):
        """Turn the finished person into another build. tall: the crown's height as a share of the Human's. The rest: see build.sizes. Call it once, after everything is added."""
        grow, new = build.warp(self.bones, build.sizes(**sizes))
        crown = self.at + [0, 0, 0.231 * self.size]
        one = {"head": np.ones(1)}
        crown = build.follow(crown[None], one, self.bones, grow, new)[0]
        self.fist = build.follow(self.fist[None], {"hand_R": np.ones(1)}, self.bones, grow, new)[0]
        for p in self.parts:
            p.verts = build.follow(p.verts, p.weights, self.bones, grow, new)
            if p.blink is not None:
                p.blink = build.follow(p.blink, p.weights, self.bones, grow, new)
            if p.normals is not None:
                p.normals = build.turned(p.normals, p.weights, grow)
        low = min([p.verts[:, 2].min() for p in self.parts if "foot_L" in p.weights] or [0.0])
        up = np.array([0, 0, -low])   # back onto the ground
        for p in self.parts:
            p.verts = p.verts + up
            if p.blink is not None:
                p.blink = p.blink + up
        self.fist = self.fist + up
        self.bones = {n: (a, s + up, e + up) for n, (a, s, e) in new.items()}
        self.at = build.follow(self.at[None], one, build.bones(self), grow, new)[0] + up
        self.size *= grow["head"][0, 0]
        self.k = TALL * tall / (crown + up)[2]
        return self

    # ---- adding parts -----------------------------------------------------------------------

    def add(self, part, bones=None):
        """bones: a dict of arrays, or None to ask the body."""
        w = bones if bones is not None else self.body.weights(part.verts)
        part.weights = {b: a for b, a in w.items() if a.max() > 0.004}
        self.parts.append(part)
        return part

    def on_head(self, part, weights=None):
        part.verts = part.verts * self.size + self.at
        if part.blink is not None:
            part.blink = part.blink * self.size + self.at
        return self.add(part, weights(part.verts) if weights else {"head": np.ones(len(part.verts))})

    def solid(self, name, f, lo, hi, cell, faces, paint, size=1024, keep=None, both=False, bones=None):
        """Mesh a solid, lay it flat, paint it and add it. both: also its mirror image."""
        v, t, n = mesh(f, lo, hi, cell, faces, keep)
        v, t, n, uv = unwrap(v, t, n)
        p = Part(name, v, t, uv, picture(v, t, uv, n, size, paint), n)
        if both:
            q = p.mirrored()
            p.verts, p.uv, p.normals = np.vstack([p.verts, q.verts]), np.vstack([p.uv, q.uv]), np.vstack([p.normals, q.normals])
            p.faces = p.faces + [tuple(i + len(v) for i in f_) for f_ in q.faces]
        return self.add(p, bones(p.verts) if bones else None)

    # ---- the person ---------------------------------------------------------------------------

    def face(self):
        mid = np.array([0, 0.010, 0.100])
        for p in self.head.parts():
            if p.name == "face":
                n = (p.verts - mid) * [1, 1, 0.45]
                p.normals = n / np.linalg.norm(n, axis=1, keepdims=True)
            self.on_head(p)
        v, f, deep = ear.ear(self.ears)
        n = 64
        pic = np.ones((n, n, 4), np.float32)
        pic[..., :3] = mix(np.broadcast_to(self.skin, (n, n, 3)), self.shade, np.linspace(0, 1, n)[None, :] * 0.85)
        e = Part("skin_ear", v, f, np.stack([deep, np.full(len(v), 0.5)], 1), pic)
        self.on_head(e)
        m = Part("skin_ear", e.verts * [-1, 1, 1], [x[::-1] for x in f], e.uv)
        self.add(m, {"head": np.ones(len(v))})

    def neck(self, down_to=1.36):
        f = self.body.trunk
        def paint(p, n):
            under = ramp(p[:, 2], self.at[2] - 0.045, self.at[2] - 0.020) * ramp(p[:, 1], 0.06, 0.02)
            return mix(np.broadcast_to(self.skin, p.shape), self.shade, 0.75 * under)
        self.solid("skin", f, (-0.09, -0.06, down_to - 0.01), (0.09, 0.11, 1.512), 0.004, 900, paint, 256, keep=lambda c: (c[:, 2] > down_to) & (c[:, 2] < 1.5))

    def hands(self, start=0.62):
        """Skin from partway down the forearm. The left hand rests, the right one holds a grip."""
        J, B = self.body.J, self.body
        a = J["elbow"] + (J["wrist"] - J["elbow"]) * start
        for name, side, curl, thumb in (("skin_hand", 1, (18, 28, 18), (10, 14, 12)), ("skin_fist", -1, (66, 84, 52), "grip")):
            f = B.hand(curl, thumb, 4.0 if side > 0 else 1.0)
            grip = B._grip
            def paint(p, n):
                open_ = hollow(f, p, n, 0.012, 3)
                tip = ramp((p - J["wrist"]) @ B.way, 0.10, 0.18)
                c = mix(np.broadcast_to(self.skin, p.shape), self.shade, 0.80 * ramp(open_, 0.75, 0.25))
                return mix(c, rgb("f7b3a3"), 0.22 * tip)
            v, t, n = mesh(f, np.minimum(a, J["wrist"]) - [0.05, 0.09, 0.20], J["wrist"] + [0.19, 0.09, 0.02 + a[2] - J["wrist"][2]], 0.0023, 3200, keep=lambda c: (c - a) @ B.way > 0)
            v, t, n, uv = unwrap(v, t, n)
            p = Part(name, v, t, uv, picture(v, t, uv, n, 512, paint), n)
            if side < 0:
                q = p.mirrored()
                q.name, q.picture = name, p.picture
                p = q
                self.fist = grip * [-1, 1, 1]
            self.add(p)

    def cloth(self, color, shade, solid=None, strokes=(), dirt=0.55, fade=None, reach=0.045):
        """A paint for cloth: flat color, darker in folds and where parts meet, with drawn lines.
        strokes: (path, width in metres, color or None for the shade, softness, both sides?). fade: (from height, to height, strength) toward the shade."""
        color, shade = rgb(color), rgb(shade)
        def lay(l):
            """The drawn line, pulled onto the cloth."""
            q = spline(l, 40)
            for _ in range(10 if solid is not None else 0):
                g, m = slope(solid, q, 0.0015)
                q = q - g / np.maximum(m, 0.3) ** 2 * np.clip(solid(q), -0.03, 0.03)[:, None] * 0.8
            return q
        lines = [(lay(l), w, shade if c is None else rgb(c), s, b) for l, w, c, s, b in strokes]
        def paint(p, n):
            c = np.broadcast_to(color, p.shape).copy()
            if solid is not None:
                c = mix(c, shade, dirt * ramp(hollow(solid, p, n, reach), 0.80, 0.30))
            if fade:
                c = mix(c, shade, fade[2] * ramp(p[:, 2], fade[0], fade[1]))
            for l, w, k, s, both in lines:
                q = mirror(p) if both else p
                d, t = away3(l, q)
                wide = w / 2 * (np.sin(np.pi * np.clip(t, 0.0, 1.0)) ** 0.5 if s >= 0 else 1.0)
                c = mix(c, k, ramp(d, wide + abs(s) + 0.0008, wide) * (wide > 0.0002))
            return c
        return paint

    # ---- plain clothes, all from the body itself ------------------------------------------------

    def plain(self, top="3a4056", top_shade="23263a", legs="5b5560", legs_shade="38333f", boots="4a3730", boots_shade="2b1e1d", belt="6b4a35", metal="d9b66a", sleeve=0.66):
        B, J = self.body, self.body.J
        el, wr = J["elbow"], J["wrist"]
        cuff = el + (wr - el) * sleeve

        # Top: the body grown a little, looser at the waist and the elbow, with a collar.
        def shirt(p):
            q = mirror(p)
            t = B.trunk(p) - 0.0045 - 0.0055 * bump(((p[:, 2] - 1.035) / 0.05) ** 2)
            a = B.arm(p) - 0.0065 - 0.004 * bump((((q - el) @ B.way + 0.02) / 0.05) ** 2)
            a = np.maximum(a, below(q, cuff, B.way))
            d = melt(t, a, 0.040)
            along = (q - el) @ B.way
            d = d + 0.0016 * np.sin(along * 210 + 9 * p[:, 1]) * bump((along / 0.035) ** 2) * ramp(-(q - el) @ np.array([0.7, -0.4, 0.7]), -0.03, 0.02)
            band = np.maximum(B.arm(p) - 0.0095, np.maximum(below(q, cuff, B.way), -below(q, cuff - B.way * 0.030, B.way)))
            d = np.minimum(d, band + 0.0)
            collar = cuts(q, [(1.372, 0.062, 0.057, 0.060, 0.027, 2.0), (1.400, 0.0545, 0.052, 0.055, 0.025, 2.0), (1.440, 0.0510, 0.050, 0.055, 0.022, 2.0)])
            collar = np.maximum(collar, p[:, 2] - (1.428 + 0.10 * (p[:, 1] - 0.02)))
            d = melt(d, collar, 0.008)
            return np.maximum(d, 0.965 - p[:, 2])
        seam = [
            ([(0.000, -0.11, 1.40), (0.000, -0.11, 1.20), (0.000, -0.09, 0.96)], 0.0022, None, -0.0004, False),
            ([(0.030, -0.06, 1.392), (0.085, -0.05, 1.365), (0.140, -0.055, 1.330), (0.150, -0.075, 1.270)], 0.0020, None, -0.0004, True),
            ([(0.150, -0.045, 1.215), (0.120, -0.085, 1.190), (0.085, -0.10, 1.185)], 0.006, None, 0.0012, True),
            ([(0.120, -0.05, 1.075), (0.080, -0.08, 1.055), (0.040, -0.09, 1.060)], 0.006, None, 0.0012, True),
            ([(0.125, -0.02, 1.035), (0.090, -0.07, 1.010), (0.035, -0.085, 1.005)], 0.008, None, 0.0012, True),
            ([(0.10, 0.08, 1.06), (0.05, 0.075, 1.04), (0.0, 0.07, 1.05)], 0.007, None, 0.0012, True),
        ]
        self.solid("top", shirt, (-0.50, -0.14, 0.955), (0.50, 0.14, 1.46), 0.0045, 7500, self.cloth(top, top_shade, shirt, seam, fade=(1.12, 0.96, 0.35)),
                   keep=lambda c: ~((c[:, 2] < 0.972) & (np.abs(c[:, 0]) < 0.11)))

        # Trousers: wider than the leg, gathered where they go into the boots.
        hem = 0.375
        def trousers(p):
            q = mirror(p)
            wide = [(0.00, 0.078, 0.080, 0.086, 0), (0.12, 0.081, 0.084, 0.086, 0), (0.30, 0.074, 0.078, 0.075, 0), (0.45, 0.066, 0.067, 0.064, 0), (0.52, 0.065, 0.066, 0.063, 0.002),
                    (0.565, 0.069, 0.069, 0.071, 0), (0.605, 0.067, 0.066, 0.073, 0), (0.64, 0.052, 0.050, 0.062, 0), (1.0, 0.045, 0.045, 0.045, 0)]
            leg = B.leg(p, wide)
            z = p[:, 2]
            leg = leg + 0.0022 * np.sin(z * 170 + q[:, 0] * 25 + 12 * p[:, 1]) * bump(((z - 0.425) / 0.035) ** 2)
            t = cuts(q, [(0.775, 0.080, 0.066, 0.078, 0.012, 2.0), (0.83, 0.136, 0.085, 0.102, 0.010, 2.1), (0.88, 0.152, 0.089, 0.105, 0.010, 2.2), (0.93, 0.149, 0.088, 0.092, 0.008, 2.2), (1.000, 0.133, 0.086, 0.077, 0.003, 2.2)])
            d = melt(t, leg, 0.026)
            return np.maximum(np.maximum(d, p[:, 2] - 0.992), hem - 0.03 - p[:, 2])
        fold = [
            ([(0.000, -0.10, 0.985), (0.000, -0.10, 0.90), (0.004, -0.08, 0.800)], 0.0022, None, -0.0004, False),
            ([(0.012, -0.075, 0.822), (0.055, -0.085, 0.850), (0.100, -0.075, 0.862)], 0.007, None, 0.0012, True),
            ([(0.016, -0.065, 0.790), (0.060, -0.08, 0.805), (0.090, -0.08, 0.808)], 0.006, None, 0.0012, True),
            ([(0.150, 0.01, 0.96), (0.152, 0.01, 0.70), (0.150, 0.0, 0.45)], 0.0020, None, -0.0004, True),
            ([(0.050, -0.05, 0.510), (0.085, -0.075, 0.497), (0.125, -0.05, 0.512)], 0.006, None, 0.0012, True),
            ([(0.040, -0.03, 0.455), (0.080, -0.075, 0.447), (0.130, -0.05, 0.462)], 0.007, None, 0.0012, True),
            ([(0.045, 0.05, 0.480), (0.090, 0.07, 0.470), (0.140, 0.04, 0.485)], 0.008, None, 0.0012, True),
            ([(0.030, 0.09, 0.815), (0.085, 0.11, 0.800), (0.135, 0.075, 0.830)], 0.007, None, 0.0012, True),
        ]
        self.solid("trousers", trousers, (-0.20, -0.13, 0.33), (0.20, 0.14, 1.00), 0.0050, 6000, self.cloth(legs, legs_shade, trousers, fold, fade=(0.60, 0.36, 0.30)),
                   keep=lambda c: ~((c[:, 2] > 0.988) | (c[:, 2] < hem - 0.022)))

        # Belt: the trousers' top grown a little.
        def strap(p):
            q = mirror(p)
            d = cuts(q, [(0.93, 0.156, 0.0945, 0.098, 0.008, 2.2), (1.010, 0.139, 0.0905, 0.081, 0.003, 2.2)])
            return -melt(-d, 0.0185 - np.abs(p[:, 2] - 0.972), 0.004)
        def buckle(p):
            q = p - np.array([0, -0.0905, 0.972])
            out = np.maximum(np.abs(q[:, 0]) - 0.0235, np.abs(q[:, 2]) - 0.0205)
            hole = np.maximum(np.abs(q[:, 0]) - 0.0155, np.abs(q[:, 2]) - 0.0125)
            return carve(np.maximum(out, np.abs(q[:, 1]) - 0.0050), hole, 0.003) - 0.0010
        self.solid("belt", strap, (-0.17, -0.11, 0.945), (0.17, 0.115, 1.0), 0.0045, 1500, self.cloth(belt, "3d2720", None, [], fade=None), 512, keep=lambda c: ~((np.abs(np.abs(c[:, 2] - 0.972) - 0.0185) < 0.0025) & (np.hypot(c[:, 0] / 0.145, (c[:, 1] - 0.005) / 0.088) < 0.93)))
        self.solid("metal", buckle, (-0.03, -0.105, 0.945), (0.03, -0.078, 1.0), 0.0018, 700, self.cloth(metal, "a5763a", buckle, [], reach=0.008), 128)

        # Boots.
        an = J["ankle"]
        toe = np.array([0.018, -1.0, 0]) / np.hypot(0.018, 1)
        foot_path = [an + [0, 0.028, -0.043], an + [0.001, -0.035, -0.040], an + [0.004, -0.100, -0.045], an + [0.006, -0.158, -0.052]]
        foot_rows = [(0, 0.0340, 0.040, 0.038), (0.30, 0.0360, 0.043, 0.038), (0.62, 0.0440, 0.031, 0.034), (0.85, 0.0425, 0.025, 0.030), (1, 0.0330, 0.021, 0.026)]
        def upper(p):
            q = mirror(p)
            shaft = limb(p if False else q, [(0.0935, 0.012, 0.415), (0.0975, 0.022, 0.24), (0.100, 0.030, 0.055)], [(0, 0.0660, 0.0600, 0.0760), (0.22, 0.0640, 0.0560, 0.0740), (0.55, 0.0500, 0.0460, 0.0560), (0.78, 0.0405, 0.0430, 0.0440), (1.0, 0.0380, 0.044, 0.0410)])
            top_ = 0.402 - 0.12 * (p[:, 1] + 0.05) * (p[:, 1] < 0.04) - 0.0108 * (p[:, 1] >= 0.04)
            shaft = np.maximum(shaft, p[:, 2] - top_)
            foot = limb(q, foot_path, foot_rows, up=(0, 0, 1))
            d = melt(shaft, foot, 0.045)
            d = d + 0.0016 * np.sin(p[:, 2] * 190 + 20 * p[:, 1]) * bump(((p[:, 2] - 0.120) / 0.028) ** 2)
            cuffed = np.maximum(shaft - 0.0050, np.maximum(p[:, 2] - top_, top_ - 0.045 - p[:, 2]))
            d = np.minimum(d, cuffed)
            return np.maximum(d, 0.016 - p[:, 2])
        def sole(p):
            q = mirror(p)
            flat = q.copy()
            flat[:, 2] = 0.034
            o = limb(flat, foot_path, foot_rows, up=(0, 0, 1)) - 0.0035
            heel = np.maximum(o + 0.001, below(q, an + [0, -0.012, 0], (0, -1, 0)))
            a = -melt(-o, 0.0085 - np.abs(p[:, 2] - 0.0145), 0.005)
            b = -melt(-heel, 0.0105 - np.abs(p[:, 2] - 0.0105), 0.004)
            lift = p[:, 2] - 0.004
            return np.minimum(np.maximum(a, -lift), b)
        lines = [([(0.10, -0.08, 0.075), (0.10, -0.04, 0.115), (0.0975, -0.034, 0.20), (0.0955, -0.05, 0.34)], 0.0022, None, -0.0004, True),
                 ([(0.06, -0.075, 0.03), (0.075, -0.09, 0.075), (0.103, -0.092, 0.085), (0.13, -0.085, 0.07), (0.15, -0.07, 0.03)], 0.0026, None, -0.0004, True),
                 ([(0.06, 0.00, 0.13), (0.095, -0.03, 0.122), (0.14, 0.00, 0.135)], 0.007, None, 0.0012, True),
                 ([(0.06, 0.01, 0.165), (0.095, -0.03, 0.158), (0.14, 0.01, 0.168)], 0.005, None, 0.0012, True)]
        self.solid("boots", upper, (0.01, -0.20, 0.01), (0.19, 0.12, 0.42), 0.0032, 3200, self.cloth(boots, boots_shade, upper, lines, fade=(0.14, 0.02, 0.35)), both=True, keep=lambda c: c[:, 2] > 0.018)
        self.solid("soles", sole, (0.01, -0.21, -0.004), (0.19, 0.12, 0.03), 0.0032, 800, self.cloth("2e2524", "1b1416"), 128, both=True)
