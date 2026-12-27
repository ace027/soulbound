"""The base anime head: skull, face and hair. Humanoid races reuse it by changing the numbers in a Look, not the code.

Head shapes are given as a share of head height from chin (0) to skull top (1). Hair lives on an egg around the skull,
addressed by (degrees around, degrees up, share of the egg's radius): 0 around is the front, +90 the character's left.
"""
import random
from dataclasses import dataclass, field

from kit import *

SIDES = (("_L", 1), ("_R", -1))
HEAD = {"head": 1}


@dataclass
class Look:
    chin: float = 1.440
    top: float = 1.712
    # share of height: half width, front depth, back depth
    profile: list = field(default_factory=lambda: [
        (0.00, (0.013, 0.0800, -0.062)), (0.03, (0.027, 0.0875, -0.046)), (0.08, (0.046, 0.0915, -0.026)), (0.15, (0.066, 0.0935, 0.002)),
        (0.24, (0.0840, 0.0950, 0.038)), (0.34, (0.0965, 0.0960, 0.070)), (0.45, (0.1030, 0.0965, 0.092)), (0.58, (0.1080, 0.1000, 0.106)),
        (0.72, (0.1070, 0.1010, 0.110)), (0.84, (0.0950, 0.0900, 0.098)), (0.93, (0.0700, 0.0680, 0.074)), (0.98, (0.0380, 0.0380, 0.042)), (1.00, (0.010, 0.0100, 0.012))])
    boxy: float = 2.2
    eye_x: float = 0.0460
    eye_z: float = 1.5420
    eye_w: float = 0.0290
    eye_h: float = 0.0238
    tilt: float = 0.14         # how far the outer corner sits above the inner one
    skin: str = "FFF1E8"
    hair: str = "E58E5C"       # the tips; roots are this, darkened
    brow: str = "A8553B"
    iris: str = "6FE3CF"
    line: str = "4A2230"


class Head:
    def __init__(self, look):
        self.look = look
        self.skin, self.hair = material("skin", look.skin), material("hair", look.hair)
        self.line, self.brow = material("face_line", look.line), material("face_brow", look.brow)

    # ---- skull -------------------------------------------------------------------

    def z(self, t):
        return lerp(self.look.chin, self.look.top, t)

    def face_y(self, x, z):
        """Where the front of the face is."""
        lk = self.look
        w, f, _ = curve(lk.profile, (z - lk.chin) / (lk.top - lk.chin))
        y = -f * max(1 - min(abs(x) / w, 1) ** lk.boxy, 0) ** (1 / lk.boxy)
        tip, bridge = self.z(0.245), self.z(0.33)
        y -= 0.0098 * math.exp(-(x / 0.0062) ** 2 - ((z - tip) / (0.0060 if z < tip else 0.0110)) ** 2)
        y -= 0.0030 * math.exp(-(x / 0.0065) ** 2 - ((z - bridge) / 0.018) ** 2)
        for s in (1, -1):   # shallow sockets, so the eyes sit back under the brow
            y += 0.0030 * math.exp(-((x - s * lk.eye_x) / 0.024) ** 2 - ((z - lk.eye_z) / 0.022) ** 2)
        return y

    def skull(self, mesh, neck):
        lk = self.look
        rows, around = 72, 88
        middle = Vector((0, 0.030, self.z(0.55)))
        rings = []
        for i in range(rows + 1):
            t = i / rows
            t = lerp(t, t * t * (3 - 2 * t), 0.35)
            z = self.z(t)
            w, f, b = curve(lk.profile, t)
            r = []
            for j in range(around):
                # more points in front, where the face is
                u = j / around
                a = TAU * (u - 0.055 * math.sin(2 * TAU * (u - 0.25)) * (1 if u < 0.5 else 0))
                c, s = sq(math.cos(a), lk.boxy), sq(math.sin(a), lk.boxy)
                p = Vector((w * c, -(f if s > 0 else b) * s, z))
                if s > 0.5:
                    p.y = lerp(p.y, self.face_y(p.x, z), min((s - 0.5) * 5, 1))
                r.append(p)
            rings.append(r)

        def tint(v):
            red = sum(math.exp(-((v.x - s * 0.060) / 0.017) ** 2 - ((v.z - self.z(0.29)) / 0.0095) ** 2) for s in (1, -1)) if v.y < -0.02 else 0
            red += 0.45 * math.exp(-(v.x / 0.007) ** 2 - ((v.z - self.z(0.245)) / 0.006) ** 2) if v.y < -0.08 else 0
            return (1, 1 - 0.20 * red, 1 - 0.20 * red)

        def smooth(v):   # light falls on the face as if it were an egg: one clean edge of shade, never patches
            n = v - middle
            n = Vector((n.x * 0.95, n.y, n.z * 0.42)).normalized()
            return n, 0.88 if v.y < -0.045 or (v.z > self.z(0.30) and v.y < 0.02) else 0.25
        mesh.loft(rings, self.skin, HEAD, color=tint, normal=smooth)
        for s in (1, -1):   # ears
            x, z = 0.098, self.z(0.38)
            mesh.tube([(x * s, 0.010, z - 0.030), ((x + 0.006) * s, 0.014, z - 0.014), ((x + 0.015) * s, 0.024, z + 0.008), ((x + 0.013) * s, 0.030, z + 0.026), ((x + 0.004) * s, 0.026, z + 0.032)],
                      [(0.005, 0.003), (0.010, 0.005), (0.016, 0.005), (0.013, 0.005), (0.004, 0.003)], self.skin, HEAD, 12, up=(s, -0.5, 0), steps=12, color=(lambda v: (1, 0.90, 0.89)))
        # The neck is always a little in the head's shade.
        mesh.tube([(0, 0.014, 1.33), (0, 0.012, 1.39), (0, 0.010, 1.44), (0, 0.014, 1.49)], [(0.056, 0.050), (0.041, 0.041), (0.039, 0.041), (0.046, 0.050)], self.skin, neck, 28, steps=16,
                  color=lambda v: (lambda k: (1 - 0.06 * k, 1 - 0.20 * k, 1 - 0.17 * k))(min(max((v.z - 1.385) / 0.03, 0), 1)))

    # ---- face, as thin shapes lying on the head --------------------------------------

    def upper(self, u):
        lk = self.look
        return lk.eye_z + lk.eye_h * (0.96 * max(1 - abs(u + 0.06 * (1 - u * u)) ** 2.5, 0) ** 0.85 + lk.tilt * u - 0.10)

    def lower(self, u):
        lk = self.look
        return lk.eye_z - lk.eye_h * (0.84 * max(1 - abs(u - 0.10 * (1 - u * u)) ** 2.3, 0) ** 0.9 - lk.tilt * u + 0.10)

    def features(self, mesh):
        """Eyes, brows and mouth. Returns where each vertex goes when the eyes shut."""
        lk = self.look
        white, iris = material("eye_white", "FFFFFF"), material("eye_iris", lk.iris)
        pupil, shine, fold = material("eye_pupil", "12222E"), material("eye_shine", "FFFFFF"), material("face_fold", "C98A80")
        shut = {}

        def put(points, faces, mat, lift, color=None, lid=None):
            ids = mesh.add([(x, self.face_y(x, z) - lift, z) for x, z in points], faces, mat, HEAD,
                           [color(x, z) for x, z in points] if color else None)
            if lid:
                for i, (x, z) in zip(ids, points):
                    zz = lid(x, z)
                    shut[i] = Vector((x, self.face_y(x, zz) - lift, zz))

        def patch(outline, mat, lift, color=None, lid=None, layers=7):
            n = len(outline)
            cx, cz = sum(p[0] for p in outline) / n, sum(p[1] for p in outline) / n
            pts = [(lerp(cx, x, k / layers), lerp(cz, z, k / layers)) for k in range(1, layers + 1) for x, z in outline] + [(cx, cz)]
            faces = [(len(pts) - 1, j, (j + 1) % n) for j in range(n)]
            for k in range(layers - 1):
                faces += [(k * n + j, (k + 1) * n + j, (k + 1) * n + (j + 1) % n, k * n + (j + 1) % n) for j in range(n)]
            put(pts, faces, mat, lift, color, lid)

        def stroke(line, mat, lift, lid=None, color=None):
            """line: [(x, z, thickness above, thickness below)]"""
            pts = [p for x, z, a, b in line for p in ((x, z + a), (x, z - b))]
            put(pts, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(line) - 1)], mat, lift, color, lid)

        for s in (1, -1):
            def at(u, s=s):
                return s * (lk.eye_x + u * lk.eye_w)

            def u_of(x, s=s):
                return max(-1, min(1, (x * s - lk.eye_x) / lk.eye_w))

            def fold_down(x, z):   # everything inside the eye folds onto the lower lid
                return self.lower(u_of(x)) + 0.0025

            us = [-math.cos(math.pi * i / 28) for i in range(29)]

            def sclera(x, z):   # the lid casts a cool shade on the white
                k = min(max((z - (self.upper(u_of(x)) - 0.020)) / 0.014, 0), 1)
                return (1 - 0.26 * k, 1 - 0.24 * k, 1 - 0.10 * k)
            patch([(at(u), self.upper(u)) for u in us] + [(at(u), self.lower(u)) for u in us[-2:0:-1]], white, 0.0006, sclera, fold_down)

            cx, cz, rx, rz = at(-0.04), lk.eye_z - 0.0010, 0.0184, 0.0252

            def disc(x0, z0, w, h, mat, lift, color=None, n=40, layers=7, power=2.0, clip=0.0004):
                pts = []
                for i in range(n):
                    a = TAU * i / n
                    x, z = x0 + w * sq(math.cos(a), power), z0 + h * sq(math.sin(a), power)
                    pts.append((x, min(max(z, self.lower(u_of(x)) + clip), self.upper(u_of(x)))))
                patch(pts, mat, lift, color, fold_down, layers)

            def depth(x, z):   # dark at the top, lit from below, with a darker rim
                k = min(max((cz + rz - z) / (2 * rz), 0), 1)
                r = math.hypot((x - cx) / rx, (z - cz) / rz)
                low = curve([(0, (0.10, 0.17, 0.27)), (0.35, (0.16, 0.36, 0.44)), (0.62, (0.38, 0.72, 0.74)), (0.86, (0.92, 1.0, 0.96)), (1, (1, 1, 0.92))], k)
                edge = min(max((r - 0.80) / 0.14, 0), 1) * 0.62
                return tuple(lerp(c, d, edge) for c, d in zip(low, (0.12, 0.26, 0.38)))
            disc(cx, cz, rx, rz, iris, 0.0011, depth, layers=12, power=2.15)
            disc(cx, cz + 0.0015, 0.0064, 0.0112, pupil, 0.0019, layers=4)
            disc(cx - 0.0068, cz + 0.0110, 0.0054, 0.0066, shine, 0.0025, layers=3)   # both eyes catch the same light
            disc(cx + 0.0078, cz - 0.0118, 0.0027, 0.0032, shine, 0.0025, layers=3)

            def follow(x, z):   # the upper lid comes down, and flattens
                return fold_down(x, z) + (z - self.upper(u_of(x))) * 0.7
            lash = []
            for i in range(33):
                u = -1.03 + 2.36 * i / 32
                k = (u + 1.03) / 2.36
                v = min(u, 1)
                z = self.upper(max(v, -1)) + max(u - 1, 0) * 0.0135   # the wing lifts away from the corner
                thick = curve([(0, 0.0004), (0.12, 0.0022), (0.45, 0.0040), (0.78, 0.0052), (0.88, 0.0036), (1, 0.0002)], k)
                lash.append((at(u), z, thick, curve([(0, 0.0004), (0.5, 0.0010), (0.86, 0.0012), (1, 0.0001)], k)))
            stroke(lash, self.line, 0.0030, follow)
            for u, w, h in ((1.00, 0.0062, 0.0062),):   # one loose lash
                x0, z0 = at(u), self.upper(min(u, 1)) + 0.0014
                put([(x0 - s * 0.0045, z0), (x0 + s * 0.0010, z0), (x0 + s * w, z0 + h)], [(0, 1, 2)], self.line, 0.0030, None, follow)
            stroke([(at(u), self.lower(u), 0.0002, curve([(0.0, 0.0001), (0.6, 0.0013), (1.0, 0.0006)], u)) for u in [0.02 + 0.98 * i / 14 for i in range(15)]], self.line, 0.0024)
            stroke([(at(u), self.upper(u) + 0.0092 - 0.0022 * abs(u) ** 2, 0.0006 * (1 - ((u - 0.1) / 0.9) ** 2), 0.0004) for u in [-0.72 + 1.6 * i / 16 for i in range(17)]], fold, 0.0010)
            brow = [(-0.98, (0.0385, 0.0016)), (-0.70, (0.0400, 0.0030)), (0.10, (0.0442, 0.0027)), (0.62, (0.0440, 0.0019)), (1.22, (0.0375, 0.0002))]
            stroke([(at(u), lk.eye_z + c[0], c[1], c[1]) for u in [-0.98 + 2.2 * i / 20 for i in range(21)] for c in [curve(brow, u)]], self.brow, 0.0016)

        z = self.z(0.135)
        stroke([(0.0135 * u, z + 0.0030 * abs(u) ** 2.2 - 0.0006 * math.cos(u * 4.2), 0.0010 * (1 - abs(u) ** 2.5) + 0.0002, 0.0002) for u in [-1 + i / 10 for i in range(21)]], self.line, 0.0010)
        stroke([(0.0048 * u, z - 0.0088, 0.0006 * (1 - u * u), 0.0002) for u in [-1 + i / 5 for i in range(11)]], fold, 0.0010)
        nz = self.z(0.232)   # the shade under the nose tip
        put([(-0.0024, nz), (0.0024, nz), (0, nz - 0.0022)], [(0, 1, 2)], fold, 0.0012)
        return shut


# ---- hair ------------------------------------------------------------------------------

EGG, WIDE, FRONT, BACK, TALL = Vector((0, 0.010, 1.600)), 0.1270, 0.1270, 0.1390, 0.1500


def egg(deg, up, r=1.0):
    a, e = math.radians(deg), math.radians(up)
    y = -math.cos(a) * math.cos(e)
    return EGG + Vector((WIDE * math.sin(a) * math.cos(e), (FRONT if y < 0 else BACK) * y, TALL * math.sin(e))) * r


def egg_normal(p):
    d = p - EGG
    f = FRONT if d.y < 0 else BACK
    return Vector((d.x / WIDE ** 2, d.y / f ** 2, d.z / TALL ** 2)).normalized()


def egg_share(p):
    d = p - EGG
    return math.sqrt((d.x / WIDE) ** 2 + (d.y / (FRONT if d.y < 0 else BACK)) ** 2 + (d.z / TALL) ** 2)


class Hair:
    """Bold chunks of hair, each a leaf-shaped blade that hugs the head and ends in a point."""

    def __init__(self, mesh, mat, seed=4):
        self.mesh, self.mat, self.luck = mesh, mat, random.Random(seed)

    def cap(self, hairline, r=0.955, shade=0.62):
        rows, around, rings = 16, 72, []
        for i in range(rows + 1):
            rings.append([egg(360 * j / around, lerp(curve(hairline, abs((360 * j / around + 180) % 360 - 180)), 89, i / rows), r if i else r - 0.06) for j in range(around)])
        self.mesh.loft(rings, self.mat, HEAD, (False, True), color=lambda v: (shade, shade * 0.86, shade * 0.92, 0.5), normal=lambda v: (egg_normal(v), 0.7))

    def blade(self, points, width, thick=None, weights=HEAD, root=0.62, dark=0.60, steps=26, taper=(0.30, 1.7), sides=12, twist=0.0):
        """points: (deg, up, share) on the egg, or Vectors in space. Hair above the ears never sinks into the head."""
        thick = thick or width * 0.36
        path = []
        for q in points:
            p = q if isinstance(q, Vector) else egg(*q)
            path.append((*p, 0.0 if isinstance(q, Vector) else q[2]))
        line = []
        for x, y, z, r in spline(path, steps):
            p = Vector((x, y, z))
            have = egg_share(p)
            if r > 0.9 and have < r:
                p = EGG + (p - EGG) * (r / max(have, 0.05))
            line.append(p)
        rings, colors, uvs, normals = [], [], [], []
        jitter = self.luck.random()
        for i, p in enumerate(line):
            v = i / steps
            d = (line[min(i + 1, steps)] - line[max(i - 1, 0)]).normalized()
            out = egg_normal(p)
            out = (out - d * d.dot(out)).normalized()
            side = d.cross(out)
            if twist:
                k = twist * v * v
                out, side = out * math.cos(k) + side * math.sin(k), side * math.cos(k) - out * math.sin(k)
            peak, bend = taper
            size = lerp(root, 1, math.sin(min(v / peak, 1) * math.pi / 2)) if v < peak else max(1 - ((v - peak) / (1 - peak)) ** bend, 0)
            w, h = width * size + 0.0003, thick * size ** 0.8 + 0.0003
            hug = 0.5 / 0.125 * (1 if p.z > 1.5 else 0.5)
            for j in range(sides):
                a = TAU * j / sides
                x, y = math.cos(a), sq(math.sin(a), 1.35)
                rings.append(p + side * w * x + out * (h * (y if y > 0 else y * 0.45) - hug * (w * x) ** 2))
                k = curve([(0, dark), (0.35, lerp(dark, 1, 0.45)), (0.8, 0.96), (1, 1.0)], v) * (1 - 0.13 * abs(x) ** 3) * (0.72 if y < -0.1 else 1)
                colors.append((k, k ** 1.25, k ** 1.10, jitter))
                uvs.append((x * 0.5 + 0.5, v))
                n = (out + side * x * 0.55) if y > -0.1 else -out
                normals.append((n.normalized().lerp(egg_normal(rings[-1]), 0.45).normalized() if y > -0.1 else n, 0.8))
        faces = [(i * sides + j, i * sides + (j + 1) % sides, (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j) for i in range(steps) for j in range(sides)]
        faces += [tuple(range(sides)), tuple(steps * sides + j for j in reversed(range(sides)))]
        self.mesh.add(rings, faces, self.mat, weights, colors, uvs, normals)


def traveler_hair(mesh, mat, tail_weights):
    """Wind-swept, parted over the left eye, long at the sides and tied low at the nape."""
    h = Hair(mesh, mat)
    h.cap([(0, 44), (45, 38), (72, 14), (92, -14), (120, -40), (180, -50)])
    crown = lambda deg: (180 - deg * 0.10, 74, 0.98)
    # back first: three layers, the top one lifting away from the head
    for i in range(9):
        deg = 100 + 160 * i / 8
        a = math.radians(deg)
        base = egg(deg, -50)
        h.blade([(deg, 30, 0.97), (deg, 0, 0.99), (deg, -32, 1.0), Vector((base.x * 1.02, base.y * 1.0, 1.462)), Vector((base.x * 1.18, base.y * 1.10, 1.425 + 0.010 * math.sin(i * 2.1)))], 0.026, dark=0.55)
    for i in range(8):
        deg = 104 + 152 * i / 7
        h.blade([(180 + (deg - 180) * 0.3, 72, 0.99), (deg, 38, 1.02), (deg, 4, 1.05), (deg + 2, -26, 1.08), (deg + 5 * math.sin(i * 1.9), -48 + 5 * math.sin(i * 2.7), 1.24)], 0.036, dark=0.60)
    for i in range(6):
        deg = 98 + 164 * i / 5
        h.blade([(180 + (deg - 180) * 0.2, 76, 1.0), (deg, 50, 1.06), (deg + 3, 22, 1.11), (deg + 6 * math.sin(i * 2.3 + 1), -8 + 5 * math.sin(i * 1.7), 1.24)], 0.042, dark=0.66)
    # sides, framing the face
    for s in (1, -1):
        h.blade([(150 * s, 74, 0.99), (92 * s, 48, 1.03), (92 * s, 14, 1.06), (94 * s, -14, 1.07), Vector((0.128 * s, 0.022, 1.505)), Vector((0.150 * s, 0.030, 1.468))], 0.036, dark=0.62)
        h.blade([(140 * s, 76, 0.99), (72 * s, 50, 1.03), (76 * s, 18, 1.07), (76 * s, -8, 1.08), Vector((0.121 * s, -0.036, 1.508)), Vector((0.109 * s, -0.054, 1.446)), Vector((0.117 * s, -0.062, 1.398))], 0.027, dark=0.62, steps=32)
        h.blade([(66 * s, 20, 1.04), (67 * s, -8, 1.07), Vector((0.112 * s, -0.060, 1.520)), Vector((0.100 * s, -0.076, 1.476)), Vector((0.104 * s, -0.082, 1.448))], 0.012, dark=0.72)
    # fringe
    for pts, w in (
            ([(-170, 78, 0.99), (-58, 54, 1.03), (-62, 24, 1.09), (-62, -4, 1.09), (-56, -28, 1.05)], 0.034),
            ([(170, 78, 0.99), (54, 54, 1.03), (60, 24, 1.09), (62, -4, 1.09), (58, -26, 1.06)], 0.034),
            ([(175, 80, 1.0), (30, 56, 1.05), (40, 30, 1.10), (43, 6, 1.09), (38, -13, 1.05)], 0.036),
            ([(-175, 80, 1.0), (-26, 56, 1.05), (-40, 28, 1.10), (-46, 4, 1.10), (-43, -18, 1.05)], 0.038),
            ([(180, 80, 1.0), (4, 58, 1.06), (-14, 34, 1.12), (-25, 10, 1.12), (-25, -9, 1.06)], 0.040),
            ([(178, 80, 1.0), (16, 60, 1.07), (8, 36, 1.14), (-2, 10, 1.13), (-7, -14, 1.05)], 0.036),
            ([(176, 80, 1.0), (22, 58, 1.06), (24, 34, 1.12), (24, 12, 1.11), (18, -7, 1.06)], 0.033)):
        h.blade(pts, w, dark=0.66)
    for pts, w in (([(8, 50, 1.10), (0, 28, 1.17), (-14, 6, 1.16), (-17, -8, 1.11)], 0.009), ([(34, 44, 1.10), (48, 22, 1.15), (52, -2, 1.13), (47, -17, 1.09)], 0.009), ([(-34, 46, 1.09), (-52, 20, 1.15), (-56, -8, 1.12), (-50, -22, 1.09)], 0.010)):
        h.blade(pts, w, dark=0.8)
    # one strand that never lies flat
    top = egg(170, 82)
    h.blade([top - Vector((0.004, -0.030, 0.006)), top + Vector((0.004, -0.004, 0.010)), top + Vector((0.020, -0.034, 0.024)), top + Vector((0.046, -0.058, 0.018))], 0.013, dark=0.8)
    # the tail
    for dx, w, end, out in ((0, 0.024, 1.13, 0.176), (0.014, 0.017, 1.20, 0.160), (-0.015, 0.017, 1.17, 0.162)):
        h.blade([Vector((dx * 0.3, 0.088, 1.470)), Vector((dx * 0.8, 0.118, 1.440)), Vector((dx * 1.5, 0.146, 1.37)), Vector((dx * 1.6, 0.150, 1.27)), Vector((dx * 0.6 + 0.008, out, end))], w, w * 0.6, tail_weights, dark=0.70, steps=30, taper=(0.35, 1.5))
