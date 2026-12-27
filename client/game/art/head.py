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
    # share of height: half width, front depth, back depth
    profile: list = field(default_factory=lambda: [
        (0.00, (0.015, 0.0800, -0.060)), (0.03, (0.029, 0.0890, -0.040)), (0.08, (0.0445, 0.0915, -0.010)), (0.15, (0.0610, 0.0900, 0.026)),
        (0.21, (0.0735, 0.0915, 0.048)), (0.30, (0.0850, 0.0930, 0.066)), (0.43, (0.0935, 0.0940, 0.090)), (0.58, (0.1000, 0.0985, 0.106)),
        (0.72, (0.1010, 0.1000, 0.110)), (0.84, (0.0910, 0.0890, 0.098)), (0.93, (0.0680, 0.0670, 0.074)), (0.98, (0.0380, 0.0380, 0.042)), (1.00, (0.010, 0.0100, 0.012))])
    boxy: float = 2.05
    nose: tuple = (0.265, 0.0150, 0.0062)   # height of the tip, how far it stands out, how strong the bridge is
    eye_x: float = 0.0410
    eye_z: float = 1.5440
    eye_w: float = 0.0250
    eye_h: float = 0.0155
    tilt: float = 0.34         # how far the outer corner sits above the inner one
    iris_size: tuple = (0.0122, 0.0158)
    lashes: float = 0.80       # thickness of the upper lash line
    fold: float = 0.0058       # height of the crease above the eye
    brows: list = field(default_factory=lambda: [(-1.08, (0.0150, 0.0014)), (-0.80, (0.0172, 0.0036)), (0.10, (0.0243, 0.0035)), (0.70, (0.0268, 0.0024)), (1.35, (0.0232, 0.0002))])
    mouth: tuple = (0.128, 0.0195, 0.0068)   # height, half width, how far one corner lifts
    blush: float = 0.35
    chin: float = 1.425
    top: float = 1.712
    place: tuple = (1.440, 1.575, 0.90)   # the head is drawn around the first height, then moved to the second and scaled
    skin: str = "F7DAC5"
    hair: str = "F43B40"       # the tips; roots are this, darkened
    streak: str = "3A2630"
    brow: str = "3B1418"
    iris: str = "FFC04A"
    deep: tuple = (0.42, 0.20, 0.16)   # what the iris darkens toward at the top
    line: str = "30141C"


class Head:
    def __init__(self, look):
        self.look = look
        self.skin, self.hair = material("skin", look.skin), material("hair", look.hair)
        self.line, self.brow = material("face_line", look.line), material("face_brow", look.brow)
        self.streak = material("hair_streak", look.streak)

    # ---- skull -------------------------------------------------------------------

    def z(self, t):
        return lerp(self.look.chin, self.look.top, t)

    def face_y(self, x, z):
        """Where the front of the face is."""
        lk = self.look
        w, f, _ = curve(lk.profile, (z - lk.chin) / (lk.top - lk.chin))
        y = -f * max(1 - min(abs(x) / w, 1) ** lk.boxy, 0) ** (1 / lk.boxy)
        t, out, ridge = lk.nose
        tip = self.z(t)
        y -= out * math.exp(-(x / 0.0072) ** 2 - ((z - tip) / (0.0062 if z < tip else 0.0190)) ** 2)
        y -= ridge * math.exp(-(x / 0.0068) ** 2 - ((z - self.z(t + 0.13)) / 0.026) ** 2)
        y -= 0.0022 * math.exp(-(x / 0.020) ** 2 - ((z - self.z(lk.mouth[0])) / 0.014) ** 2)   # lips
        for s in (1, -1):   # shallow sockets, so the eyes sit back under the brow
            y += 0.0030 * math.exp(-((x - s * lk.eye_x) / 0.024) ** 2 - ((z - lk.eye_z) / 0.022) ** 2)
        return y

    def skull(self, mesh):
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
            return (1, 1 - 0.20 * red * lk.blush, 1 - 0.20 * red * lk.blush)

        def smooth(v):   # light falls on the face as if it were an egg: one clean edge of shade, never patches
            n = v - middle
            n = Vector((n.x * 0.95, n.y, n.z * 0.42)).normalized()
            return n, 0.88 if v.y < -0.045 or (v.z > self.z(0.30) and v.y < 0.02) else 0.25
        mesh.loft(rings, self.skin, HEAD, color=tint, normal=smooth)
        for s in (1, -1):   # ears
            x, z = 0.0885, self.z(0.38)
            mesh.tube([(x * s, 0.010, z - 0.030), ((x + 0.006) * s, 0.014, z - 0.014), ((x + 0.016) * s, 0.024, z + 0.008), ((x + 0.016) * s, 0.032, z + 0.026), ((x + 0.006) * s, 0.028, z + 0.034)],
                      [(0.005, 0.003), (0.010, 0.005), (0.016, 0.005), (0.013, 0.005), (0.004, 0.003)], self.skin, HEAD, 12, up=(s, -0.5, 0), steps=12, color=(lambda v: (1, 0.90, 0.89)))
            mesh.tube([((x + 0.013) * s, 0.013, z - 0.014), ((x + 0.0185) * s, 0.021, z + 0.004), ((x + 0.0175) * s, 0.026, z + 0.020)], [(0.004, 0.002), (0.008, 0.003), (0.006, 0.002)], self.skin, HEAD, 10, up=(s, -0.5, 0), steps=6, color=lambda v: (0.86, 0.66, 0.64))

    def moved(self, v):
        z0, z1, k = self.look.place
        return Vector((v.x * k, v.y * k + 0.004, z1 + (v.z - z0) * k))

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

            cx, cz, (rx, rz) = at(-0.06), lk.eye_z + lk.eye_h * 0.02, lk.iris_size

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
                light = curve([(0, 0.0), (0.30, 0.12), (0.55, 0.55), (0.80, 1.0), (1, 1.0)], k)
                low = tuple(lerp(c, 1, light) for c in lk.deep)
                edge = min(max((r - 0.80) / 0.14, 0), 1) * 0.62
                return tuple(lerp(c, d, edge) for c, d in zip(low, (c * 0.7 for c in lk.deep)))
            disc(cx, cz, rx, rz, iris, 0.0011, depth, layers=12, power=2.15)
            disc(cx, cz, rx * 0.34, rz * 0.40, pupil, 0.0019, layers=4)
            disc(cx - rx * 0.36, cz + rz * 0.42, rx * 0.27, rz * 0.24, shine, 0.0025, layers=3)   # both eyes catch the same light
            disc(cx + rx * 0.42, cz - rz * 0.46, rx * 0.13, rz * 0.12, shine, 0.0025, layers=3)

            def follow(x, z):   # the upper lid comes down, and flattens
                return fold_down(x, z) + (z - self.upper(u_of(x))) * 0.7
            lash = []
            for i in range(33):
                u = -1.03 + 2.36 * i / 32
                k = (u + 1.03) / 2.36
                v = min(u, 1)
                z = self.upper(max(v, -1)) + max(u - 1, 0) * lk.eye_h * 0.42   # the wing lifts away from the corner
                thick = curve([(0, 0.0004), (0.12, 0.0022), (0.45, 0.0040), (0.78, 0.0052), (0.88, 0.0036), (1, 0.0002)], k)
                lash.append((at(u), z, thick * lk.lashes, curve([(0, 0.0004), (0.5, 0.0010), (0.86, 0.0012), (1, 0.0001)], k)))
            stroke(lash, self.line, 0.0030, follow)
            stroke([(at(u), self.lower(u), 0.0002, curve([(0.0, 0.0001), (0.6, 0.0013), (1.0, 0.0006)], u)) for u in [0.02 + 0.98 * i / 14 for i in range(15)]], self.line, 0.0024)
            stroke([(at(u), self.upper(u) + lk.fold - 0.0016 * abs(u) ** 2, 0.0006 * (1 - ((u - 0.1) / 0.9) ** 2), 0.0004) for u in [-0.72 + 1.6 * i / 16 for i in range(17)]], fold, 0.0010)
            b0, b1 = lk.brows[0][0], lk.brows[-1][0]
            stroke([(at(u), lk.eye_z + c[0], c[1], c[1]) for u in [lerp(b0, b1, i / 24) for i in range(25)] for c in [curve(lk.brows, u)]], self.brow, 0.0016)

        t, half, lift = lk.mouth
        z = self.z(t)
        smile = lambda u: z + lift * max(u, 0) ** 1.8 + 0.0010 * abs(u) ** 2 - 0.0008 * math.cos(u * 4)
        stroke([(half * u, smile(u), 0.0011 * (1 - abs(u) ** 2.5) + 0.0003, 0.0003) for u in [-1 + i / 12 for i in range(25)]], self.line, 0.0010)
        stroke([(half * lerp(0.98, 1.10, i / 4), smile(1) + lerp(-0.0022, 0.0022, i / 4), 0.0004, 0.0004) for i in range(5)], fold, 0.0010)
        stroke([(0.0075 * u, z - 0.0098, 0.0008 * (1 - u * u), 0.0002) for u in [-1 + i / 5 for i in range(11)]], fold, 0.0010)
        nz = self.z(lk.nose[0]) - 0.0045   # the shade under the nose tip
        put([(-0.0052, nz + 0.0010), (0.0042, nz + 0.0004), (-0.0005, nz - 0.0020)], [(0, 1, 2)], fold, 0.0012)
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

    def blade(self, points, width, thick=None, weights=HEAD, root=0.62, dark=0.60, steps=26, taper=(0.30, 1.7), sides=12, twist=0.0, mat=None):
        """points: (deg, up, share) on the egg, or Vectors in space. Hair above the ears never sinks into the head."""
        thick = thick or width * 0.36
        path = []
        for q in points:
            p = q if isinstance(q, Vector) else egg(*q)
            path.append((*p, egg_share(p) if isinstance(q, Vector) else q[2]))
        line = []
        for x, y, z, r in spline(path, steps):
            p = Vector((x, y, z))
            have = egg_share(p)
            if have < r:
                p = EGG + (p - EGG) * (r / max(have, 0.05))
            line.append(p)
        rings, colors, uvs, normals = [], [], [], []
        jitter, last = self.luck.random(), None
        for i, p in enumerate(line):
            v = i / steps
            d = (line[min(i + 1, steps)] - line[max(i - 1, 0)]).normalized()
            out = egg_normal(p).lerp(Vector((p.x, p.y - EGG.y, 0)).normalized(), min(max((1.55 - p.z) / 0.06, 0), 1))   # below the egg, away from the neck
            out = (out - d * d.dot(out)).normalized()
            if last:   # turn gently, never flip
                last = (last - d * d.dot(last)).normalized()
                out = (out if out.dot(last) > 0 else last).lerp(last, 0.6).normalized()
            last = out.copy()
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
                colors.append((k, k ** 1.5, k ** 1.15, jitter))
                uvs.append((x * 0.5 + 0.5, v))
                n = (out + side * x * 0.55) if y > -0.1 else -out
                normals.append((n.normalized().lerp(egg_normal(rings[-1]), 0.45).normalized() if y > -0.1 else n, 0.8))
        faces = [(i * sides + j, i * sides + (j + 1) % sides, (i + 1) * sides + (j + 1) % sides, (i + 1) * sides + j) for i in range(steps) for j in range(sides)]
        faces += [tuple(range(sides)), tuple(steps * sides + j for j in reversed(range(sides)))]
        self.mesh.add(rings, faces, mat or self.mat, weights, colors, uvs, normals)


def wild_mane(h, dark, tail_weights):
    """Swept back in spikes, loose over the brow, long and ragged at the neck. The ears stay clear. dark is the color of the odd streak."""
    luck = random.Random(11)
    wob = lambda a: luck.uniform(-a, a)
    h.cap([(0, 38), (35, 34), (56, 18), (76, 2), (92, -5), (104, -22), (135, -46), (180, -52)])
    # the neck: long ragged points that kick outward
    for row, (count, z1, out, w) in enumerate(((8, 1.380, 1.75, 0.030), (7, 1.412, 1.95, 0.032))):
        for i in range(count):
            deg = lerp(116, 244, i / (count - 1)) + wob(4)
            a = math.radians(deg)
            d = Vector((math.sin(a), -math.cos(a), 0))
            mid = Vector((d.x * 0.088, d.y * 0.094 + 0.012, 1.462 + 0.016 * row))
            tip = Vector((d.x * 0.076 * out, d.y * 0.082 * out + 0.012, z1 + wob(0.012)))
            h.blade([(deg, 6, 1.0), (deg, -24, 1.05 + 0.03 * row), mid, lerp(mid, tip, 0.5) - d * 0.008 - Vector((0, 0, 0.006)), tip], w, weights=tail_weights, dark=0.58, mat=dark if (row, i) in ((0, 2), (1, 4)) else None)
    # the back of the head, in rows of spikes that overlap like feathers
    for up, count, r, w in ((-24, 6, 1.36, 0.031), (-4, 6, 1.42, 0.035), (18, 5, 1.44, 0.038), (40, 4, 1.40, 0.040)):
        for i in range(count):
            deg = lerp(118, 242, (i + 0.5) / count) + wob(6)
            h.blade([(180 + (deg - 180) * 0.8, up + 34, 1.0), (deg, up + 16, 1.08), (deg + wob(3), up, 1.17), (deg + wob(8), up - 13 + wob(4), r + wob(0.05))], w, dark=0.60, taper=(0.36, 1.35))
    # the sides, combed back from the temples over the ears
    for s in (1, -1):
        for n, (up, end, w) in enumerate(((8, 1.34, 0.020), (20, 1.40, 0.030), (36, 1.42, 0.034), (54, 1.38, 0.036))):
            h.blade([(58 * s, up + 4, 1.00), (80 * s, up + 2, 1.08), (104 * s, up - 7, 1.17), ((128 + wob(5)) * s, up - 15 + wob(4), end)], w, dark=0.62, taper=(0.34, 1.4), mat=dark if (n, s) in ((1, -1), (2, 1)) else None)
        h.blade([(66 * s, 16, 1.02), (72 * s, -8, 1.06), Vector((0.100 * s, -0.046, 1.522)), Vector((0.095 * s, -0.050, 1.484))], 0.012, dark=0.66)
    # the crown stands up
    for deg, up, r, w in ((150, 62, 1.34, 0.034), (212, 58, 1.36, 0.034), (100, 60, 1.30, 0.032), (-98, 62, 1.32, 0.032), (182, 76, 1.30, 0.030)):
        h.blade([(deg * 0.35, 74, 1.0), (deg * 0.75, up + 14, 1.08), (deg, up, 1.18), (deg + wob(8), up - 12, r)], w, dark=0.66, taper=(0.36, 1.35))
    # the brow: parted over the left eye, falling to either side of the face
    for pts, w, streak in (
            ([(-40, 72, 1.0), (-46, 50, 1.16), (-62, 28, 1.25), (-74, 4, 1.30), (-78, -20, 1.36)], 0.030, False),
            ([(60, 72, 1.0), (54, 50, 1.16), (66, 28, 1.25), (76, 4, 1.30), (80, -18, 1.36)], 0.030, False),
            ([(-34, 72, 1.0), (-38, 52, 1.14), (-52, 26, 1.20), (-60, 0, 1.17), (-58, -26, 1.09)], 0.030, False),
            ([(50, 72, 1.0), (46, 52, 1.14), (56, 26, 1.20), (63, 0, 1.16), (60, -22, 1.09)], 0.030, False),
            ([(-20, 76, 1.02), (-20, 56, 1.19), (-32, 32, 1.25), (-43, 6, 1.21), (-46, -18, 1.11)], 0.034, False),
            ([(34, 76, 1.02), (32, 56, 1.19), (41, 32, 1.25), (48, 8, 1.20), (47, -13, 1.10)], 0.031, False),
            ([(2, 76, 1.02), (-2, 58, 1.21), (-14, 36, 1.28), (-26, 12, 1.24), (-32, -9, 1.12)], 0.033, False),
            ([(16, 76, 1.02), (18, 58, 1.20), (27, 36, 1.26), (34, 14, 1.21), (33, -6, 1.11)], 0.030, False),
            ([(22, 74, 1.03), (26, 56, 1.21), (36, 34, 1.28), (43, 14, 1.24), (41, 0, 1.14)], 0.013, True),
            ([(10, 74, 1.04), (8, 56, 1.22), (0, 32, 1.29), (-8, 10, 1.24), (-8, -14, 1.11)], 0.024, False),
            ([(12, 74, 1.04), (14, 56, 1.21), (15, 34, 1.27), (19, 14, 1.21), (17, -4, 1.11)], 0.020, False)):
        h.blade(pts, w, dark=0.66, taper=(0.36, 1.5), mat=dark if streak else None)
    # tufts that break the outline, seen from the front
    for s in (1, -1):
        for up, tip, r, w in ((58, 44, 1.46, 0.030), (40, 24, 1.50, 0.030), (22, 6, 1.50, 0.026)):
            h.blade([(64 * s, up + 12, 1.02), (82 * s, up + 6, 1.13), (94 * s, up - 4, 1.27), ((104 + wob(5)) * s, tip + wob(4), r)], w, dark=0.62, taper=(0.36, 1.35))
    for deg, up, r in ((60, 66, 1.38), (-52, 64, 1.40), (-150, 70, 1.42), (130, 68, 1.40)):
        h.blade([(deg * 0.6, 84, 1.0), (deg * 0.9, up + 10, 1.12), (deg, up, 1.24), (deg * 1.08, up - 8, r)], 0.030, dark=0.70, taper=(0.36, 1.35))
    # one long strand that never lies flat
    top = egg(10, 74)
    h.blade([top, top + Vector((0.004, -0.018, 0.030)), top + Vector((0.020, -0.052, 0.036)), top + Vector((0.038, -0.076, 0.006))], 0.010, dark=0.8)
