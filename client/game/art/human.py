"""The slice's Human: a young traveler of the Sunfields. blender -b -P human.py -- <out.glb> [preview folder]"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from head import HEAD, SIDES, Head, Look, traveler_hair

reset()

cream = material("cloth_cream", "FBF1DE")
teal = material("cloth_teal", "2E8C92")
slate = material("cloth_slate", "3A4160")
sash = material("cloth_sash", "EE9A45")
leather = material("leather", "7E4C38")
gold = material("metal_gold", "F0C765")
steel = material("metal_steel", "D5E0EA")
crystal = material("soul_light", "9FF0FF")

# ---- skeleton ------------------------------------------------------------------

ARM = Vector((math.sin(math.radians(22)), 0, -math.cos(math.radians(22))))
REST.update(arm_L=turn(ry=-18), arm_R=turn(ry=18))   # poses are written for arms held 40 degrees out
SHOULDER, UPPER, FORE = Vector((0.145, 0.005, 1.335)), 0.245, 0.225
ELBOW = SHOULDER + ARM * UPPER
WRIST = ELBOW + ARM * FORE
HIP, KNEE, ANKLE = Vector((0.083, 0, 0.90)), Vector((0.088, -0.006, 0.48)), Vector((0.09, 0.008, 0.085))


def side(v, s):
    return Vector((v.x * s, v.y, v.z))


bones = {
    "hips": (None, (0, 0, 0.93), (0, 0, 1.03)),
    "spine": ("hips", (0, 0, 1.03), (0, 0, 1.16)),
    "chest": ("spine", (0, 0, 1.16), (0, 0, 1.37)),
    "neck": ("chest", (0, 0.008, 1.37), (0, 0.005, 1.45)),
    "head": ("neck", (0, 0.005, 1.45), (0, 0.005, 1.70)),
    "tail": ("head", (0, 0.092, 1.465), (0, 0.150, 1.22)),
}
for n, s in SIDES:
    bones["shoulder" + n] = ("chest", (0.03 * s, 0, 1.35), side(SHOULDER, s))
    bones["arm" + n] = ("shoulder" + n, side(SHOULDER, s), side(ELBOW, s))
    bones["forearm" + n] = ("arm" + n, side(ELBOW, s), side(WRIST, s))
    bones["hand" + n] = ("forearm" + n, side(WRIST, s), side(WRIST + ARM * 0.09, s))
    bones["leg" + n] = ("hips", side(HIP, s), side(KNEE, s))
    bones["shin" + n] = ("leg" + n, side(KNEE, s), side(ANKLE, s))
    bones["foot" + n] = ("shin" + n, side(ANKLE, s), side(ANKLE + Vector((0, -0.13, -0.05)), s))
rig = make_rig("human", bones)

SPINE = chain([("hips", (0, 0, 0.9)), ("spine", (0, 0, 1.03)), ("chest", (0, 0, 1.16)), ("neck", (0, 0, 1.385)), ("head", (0, 0, 1.45))], 0.035)


def arm_weights(s):
    return chain([("shoulder" + ("_L" if s > 0 else "_R"), side(SHOULDER - ARM * 0.08, s)), ("arm" + ("_L" if s > 0 else "_R"), side(SHOULDER, s)),
                  ("forearm" + ("_L" if s > 0 else "_R"), side(ELBOW, s)), ("hand" + ("_L" if s > 0 else "_R"), side(WRIST, s))], 0.03)


def leg_weights(s):
    n = "_L" if s > 0 else "_R"
    return chain([("hips", side(HIP + Vector((0, 0, 0.1)), s)), ("leg" + n, side(HIP, s)), ("shin" + n, side(KNEE, s))], 0.04)


# ---- head and hair ---------------------------------------------------------------

look = Look()
base = Head(look)
head, face, locks = Mesh("body"), Mesh("face"), Mesh("hair")
base.skull(head, SPINE)
closed = base.features(face)
traveler_hair(locks, base.hair, chain([("head", (0, 0.07, 1.49)), ("tail", (0, 0.10, 1.455))], 0.014))
locks.tube([(0, 0.094, 1.468), (0, 0.108, 1.452), (0, 0.122, 1.434)], [0.018, 0.021, 0.018], teal, {"tail": 1}, 14, steps=4)

# ---- body and clothes ------------------------------------------------------------

body = Mesh("clothes")


def fade(top, bottom, dark=(0.80, 0.78, 0.86)):
    """Cloth that deepens toward its lower edge."""
    def at(v):
        k = min(max((top - v.z) / (top - bottom), 0), 1) ** 1.5
        return tuple(lerp(1, c, k) for c in dark)
    return at


def dense(rows, steps=18):
    pts = [(r[0], r[1:]) for r in sorted(rows)]
    return [(z, *curve(pts, z)) for z in (lerp(pts[0][0], pts[-1][0], i / steps) for i in range(steps + 1))]


TORSO = [(0.855, 0.092, 0.070, 0.088, 0), (0.90, 0.119, 0.080, 0.102, 0), (0.95, 0.121, 0.079, 0.099, 0), (1.01, 0.103, 0.073, 0.080, 0), (1.06, 0.093, 0.070, 0.070, 0), (1.12, 0.099, 0.076, 0.074, 0),
         (1.20, 0.115, 0.089, 0.083, 0), (1.28, 0.126, 0.089, 0.090, 0), (1.325, 0.124, 0.076, 0.086, 0.003), (1.36, 0.092, 0.058, 0.068, 0.007), (1.385, 0.057, 0.050, 0.054, 0.010), (1.415, 0.046, 0.046, 0.047, 0.010), (1.418, 0.041, 0.041, 0.042, 0.010)]
body.loft([ring((0, cy, z), w, f, b, 2.3, 40) for z, w, f, b, cy in dense(TORSO, 44)], slate, SPINE, (True, False))


def around(deg, z, rows, grow=0.0):
    """A point on a body-shaped shell. Rows: (height, half width, front, back)."""
    w, f, b = curve(rows, z)
    a = math.radians(deg)
    x, y = sq(math.sin(a), 2.3), sq(math.cos(a), 2.3)
    return Vector(((w + grow) * x, -((f if y > 0 else b) + grow) * y, z))


def shell(rows, grow=0.0):
    return [(r[0], (r[1] + grow, r[2] + grow, r[3] + grow)) for r in sorted(rows)]


def cut(rows, z0, z1, deg0, deg1, n=24, m=14, bottom=None):
    """A piece of cloth on a shell from height z0 down to z1, between two edges given as functions of the share of the way down."""
    grid = []
    for i in range(m + 1):
        k, row = i / m, []
        for j in range(n + 1):
            u = j / n
            z = lerp(z0, z1 - (bottom(u) if bottom else 0), k)
            row.append(around(lerp(deg0(k), deg1(k), u), z, rows))
        grid.append(row)
    return grid


def trim(points, mat, weights, r=0.0032, closed=False):
    body.cord(points, r, mat, weights, 6, closed)


# A short open coat over a dark undershirt.
COAT = shell([(r[0], r[1], r[2], r[3]) for r in TORSO], 0.011)
gap = lambda k: curve([(0, 26), (0.25, 17), (0.6, 13), (1, 24)], k)
coat = cut(COAT, 1.366, 1.045, lambda k: gap(k), lambda k: 360 - gap(k), 60, 18)
body.sheet(coat, 0.006, cream, SPINE, teal, cream, fade(1.36, 1.02, (0.90, 0.86, 0.88)))
for edge in ([r[0] for r in coat], [r[-1] for r in coat]):
    trim(edge, gold, SPINE, 0.0034)
# a standing collar, open at the throat
COLLAR = [(1.352, (0.098, 0.066, 0.078)), (1.375, (0.074, 0.062, 0.070)), (1.41, (0.070, 0.066, 0.070)), (1.445, (0.079, 0.074, 0.078))]
collar = cut(COLLAR, 1.440, 1.354, lambda k: lerp(46, 26, k), lambda k: 360 - lerp(46, 26, k), 40, 8)
collar = [[p + Vector((0, 0.006, 0)) for p in r] for r in collar]
body.sheet(collar, 0.005, teal, SPINE, teal, teal)
trim([r[0] for r in reversed(collar)] + collar[0][1:-1] + [r[-1] for r in collar], gold, SPINE, 0.0028)
# seams on the undershirt
trim([around(0, z, shell(TORSO, 0.0015)) for z in [lerp(1.40, 1.07, i / 20) for i in range(21)]], teal, SPINE, 0.0028)


def skirt(v):
    """Hangs from the hips and follows whichever thigh is nearer."""
    k = min(max((0.98 - v.z) / 0.15, 0), 1) * 0.96
    l = min(max(v.x / 0.07 + 0.5, 0), 1)
    return {"hips": 1 - k, "leg_L": k * l, "leg_R": k * (1 - l)}


SKIRT = [(0.48, (0.206, 0.160, 0.215)), (0.62, (0.196, 0.150, 0.190)), (0.80, (0.176, 0.126, 0.155)), (0.95, (0.147, 0.104, 0.126)), (1.05, (0.106, 0.084, 0.084))]


def flap(d0, d1, z1, point, at=0.5, d0b=None, d1b=None):
    """A hanging panel with a pointed end and a gold edge."""
    tip = lambda u: point * (u / at if u < at else (1 - u) / (1 - at))
    g = cut(SKIRT, 1.045, z1, lambda k: lerp(d0, d0b if d0b is not None else d0, k), lambda k: lerp(d1, d1b if d1b is not None else d1, k), 20, 16, tip)
    body.sheet(g, 0.006, cream, skirt, teal, cream, fade(0.95, z1 - point, (0.86, 0.80, 0.86)))
    band = [[lerp(p, q, k) + Vector((p.x, p.y, 0)).normalized() * 0.0015 for p, q in zip(g[-4], g[-2])] for k in (0, 1)]
    body.sheet(band, 0.003, teal, skirt)
    trim([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in reversed(g)], gold, skirt, 0.0030)


flap(30, 84, 0.86, 0.045, 0.35, 34, 92)
flap(330, 276, 0.86, 0.045, 0.35, 326, 268)
flap(97, 177, 0.66, 0.13, 0.42, 106, 170)
flap(263, 183, 0.66, 0.13, 0.42, 254, 190)

# Belt, sash and pouch.
BELT = shell([(r[0], r[1], r[2], r[3]) for r in TORSO], 0.017)
rings = [[around(360 * j / 48, z, BELT, g) for j in range(48)] for z, g in ((1.012, -0.004), (1.014, 0.001), (1.030, 0.002), (1.046, 0.001), (1.048, -0.004))]
body.loft(rings, leather, SPINE, (False, False))
for z in (1.016, 1.044):
    trim([around(360 * j / 48, z, BELT, 0.001) for j in range(48)], gold, SPINE, 0.0024, True)
body.tube([(0, -0.082, 1.030), (0, -0.0945, 1.030), (0, -0.0975, 1.030)], [(0.021, 0.018), (0.021, 0.018), (0.016, 0.013)], gold, SPINE, 4, up=(0, 0, 1), power=1.6)
HIPS = shell([(r[0], r[1], r[2], r[3]) for r in TORSO], 0.019)
sashes = [[around(d, lerp(1.055, 0.985, (1 - math.cos(math.radians(d + 60))) / 2) + dz, HIPS, g) for d in [360 * j / 48 for j in range(48)]] for dz, g in ((-0.017, 0.000), (-0.015, 0.006), (0.0, 0.009), (0.015, 0.006), (0.017, 0.0))]
body.loft(sashes, sash, SPINE, (False, False), color=lambda v: (1, 0.93, 0.9) if int(v.z * 240) % 3 == 0 else (1, 1, 1))
knot = around(62, 1.0, HIPS, 0.010)
body.tube([knot + Vector((-0.012, -0.004, 0.012)), knot + Vector((0.002, -0.004, 0.0)), knot + Vector((0.012, 0.0, -0.014))], [0.012, 0.019, 0.013], sash, {"hips": 1}, 12, steps=8)
for dx, dy, z1, w in ((0.026, -0.010, 0.70, 0.024), (0.048, 0.024, 0.76, 0.020)):   # its loose ends
    g = []
    for i in range(15):
        k = i / 14
        c = Vector((knot.x + dx * k ** 0.8 + 0.006 * math.sin(k * 5), knot.y + dy * k - 0.010 * k, lerp(knot.z - 0.004, z1, k)))
        half = w * lerp(0.35, 1, min(k * 2.2, 1))
        g.append([c + Vector((half * u * 0.55, half * u, -0.022 * k ** 6 * (1 - abs(u)) * -1 - 0.030 * k ** 6 * abs(u))) for u in (-1, -0.5, 0, 0.5, 1)])
    body.sheet(g, 0.003, sash, skirt, sash, sash, fade(1.0, z1, (1, 0.74, 0.70)))
body.tube([(-0.128, 0.030, 1.000), (-0.150, 0.034, 0.985), (-0.156, 0.034, 0.945), (-0.146, 0.032, 0.915)], [(0.026, 0.010), (0.033, 0.021), (0.033, 0.023), (0.024, 0.012)], leather, {"hips": 1}, 14, up=(-1, 0, 0), power=3, steps=8)
body.tube([(-0.166, 0.034, 0.990), (-0.178, 0.034, 0.968), (-0.181, 0.034, 0.952)], [(0.034, 0.004), (0.034, 0.004), (0.026, 0.004)], leather, {"hips": 1}, 10, up=(-1, 0, 0), power=3, steps=5, color=lambda v: (0.8, 0.76, 0.8))
body.tube([(-0.182, 0.034, 0.957), (-0.188, 0.034, 0.956)], [0.006, 0.004], gold, {"hips": 1}, 10)


def cape(v):
    """Rides on the chest, and gives where the left arm lifts it."""
    k = min(max((v.x - 0.09) / 0.09, 0), 1) * 0.9 * min(max((1.42 - v.z) / 0.08, 0), 1)
    return {"chest": 1 - k, "shoulder_L": k * 0.45, "arm_L": k * 0.55}


# A half cape over the left shoulder, pinned with a soul crystal.
CAPE = [(1.02, (0.262, 0.120, 0.196)), (1.12, (0.262, 0.116, 0.176)), (1.22, (0.246, 0.112, 0.150)), (1.30, (0.222, 0.106, 0.128)), (1.345, (0.200, 0.098, 0.112)), (1.376, (0.160, 0.086, 0.098)), (1.394, (0.096, 0.076, 0.086))]
hang = lambda u: 0.055 * math.sin(math.pi * min(u * 1.15, 1)) + 0.16 * math.exp(-((u - 0.76) / 0.17) ** 2) - 0.10 * (1 - min(u / 0.25, 1)) ** 2
g = cut(CAPE, 1.392, 1.13, lambda k: lerp(8, 30, k), lambda k: lerp(214, 188, k), 48, 20, hang)
g = [[p + Vector((p.x, p.y, 0)).normalized() * 0.007 * math.sin(j * 0.85) * (i / 20) ** 1.5 for j, p in enumerate(r)] for i, r in enumerate(g)]   # folds
body.sheet(g, 0.005, teal, cape, slate, teal, fade(1.34, 1.05, (0.66, 0.72, 0.90)))
trim([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in reversed(g)], gold, cape, 0.0042)
band = [[lerp(p, q, k) + Vector((p.x, p.y, 0)).normalized() * 0.002 for p, q in zip(g[-4], g[-3])] for k in (0.2, 0.75)]
body.sheet(band, 0.003, gold, cape)
pin = g[1][2] + Vector((-0.004, -0.008, -0.008))
body.tube([pin + Vector((0, 0.006, 0)), pin + Vector((0, -0.004, 0)), pin + Vector((0, -0.007, 0))], [0.017, 0.017, 0.012], gold, {"chest": 1}, 16, up=(0, 0, 1))
body.tube([pin + Vector((0, -0.005, 0)), pin + Vector((0, -0.011, 0)), pin + Vector((0, -0.016, 0))], [(0.0095, 0.0125), (0.0085, 0.0115), (0.002, 0.003)], crystal, {"chest": 1}, 6, up=(0, 0, 1))

for n, s in SIDES:
    aw, lw = arm_weights(s), leg_weights(s)

    def a(d, off=(0, 0, 0)):
        return side(SHOULDER + ARM * d + Vector(off), s)

    # undersleeve, then the coat's short flared sleeve
    body.tube([a(-0.045), a(-0.01), a(0.05), a(0.12), a(0.20), a(0.245), a(0.30)], [0.030 if s < 0 else 0.016, 0.040 if s < 0 else 0.034, 0.041, 0.037, 0.034, 0.033, 0.035], slate, aw, 20, steps=20)
    outer = [(-0.052, 0.026), (-0.030, 0.043), (0.0, 0.0520), (0.04, 0.0535), (0.09, 0.0540), (0.132, 0.0590)]
    if s > 0:   # lies flat under the cape
        outer = [(-0.030, 0.012), (-0.015, 0.025), (0.0, 0.0360)] + [(d, r - 0.012) for d, r in outer[3:]]
    wide = 0.0 if s < 0 else 0.012
    skin_out = [(a(d), r) for d, r in [(lerp(outer[0][0], outer[-1][0], i / 16), curve(outer, lerp(outer[0][0], outer[-1][0], i / 16))) for i in range(17)]]
    lining = [(a(d), r) for d, r in ((0.130, 0.0540 - wide), (0.08, 0.0480 - wide))]
    body.tube([p for p, _ in skin_out + lining], [r for _, r in skin_out + lining], cream, aw, 24, cap=(True, False))
    t = side(ARM, s)
    e1 = t.orthogonal().normalized()
    e2 = t.cross(e1)

    def hoop(d, r, sides=24):
        return [a(d) + e1 * r * math.cos(TAU * j / sides) + e2 * r * math.sin(TAU * j / sides) for j in range(sides)]
    body.loft([hoop(0.102, 0.0555 - wide), hoop(0.104, 0.0575 - wide), hoop(0.120, 0.0595 - wide), hoop(0.122, 0.0575 - wide)], teal, aw, (False, False))
    trim(hoop(0.132, 0.0580 - wide), gold, aw, 0.0036, True)
    # bracer: a flared cuff, a plate and two straps
    body.tube([a(0.262), a(0.258), a(0.285), a(0.34), a(0.41), a(0.452), a(0.462)], [0.034, 0.0445, 0.0430, 0.0375, 0.0300, 0.0290, 0.024], leather, aw, 22, color=fade(1.15, 0.9, (0.78, 0.74, 0.80)))
    trim(hoop(0.259, 0.0440), gold, aw, 0.0034, True)
    trim(hoop(0.446, 0.0300), gold, aw, 0.0030, True)
    for d, r in ((0.318, 0.0405), (0.385, 0.0335)):
        body.loft([hoop(d - 0.006, r - 0.002), hoop(d - 0.005, r + 0.0015), hoop(d + 0.005, r + 0.0008), hoop(d + 0.006, r - 0.002)], slate, aw, (False, False))
    hand = {"hand" + n: 1}
    fwd, inn = Vector((0, -1, 0)), side(Vector((-ARM.z, 0, ARM.x)), s) * -1   # inn points at the thigh
    wrist = side(WRIST, s)
    arm = side(ARM, s)
    body.tube([wrist - arm * 0.012, wrist + arm * 0.012, wrist + arm * 0.045, wrist + arm * 0.076], [(0.022, 0.019), (0.025, 0.015), (0.033, 0.0155), (0.031, 0.0135)], leather, chain([("forearm" + n, wrist - arm * 0.03), ("hand" + n, wrist)], 0.012), 16, up=tuple(inn), power=2.5, steps=8)
    for i in range(4):   # curled as if around a grip
        k = wrist + arm * (0.074 - 0.003 * abs(i - 1.2)) + fwd * (0.0235 - 0.0157 * i)
        length = (0.92, 1.0, 0.95, 0.80)[i]
        body.tube([k - arm * 0.01, k + arm * 0.020 * length + inn * 0.006, k + arm * 0.030 * length + inn * 0.026, k + arm * 0.016 * length + inn * 0.040, k - arm * 0.002 + inn * 0.040], [0.0086, 0.0086, 0.0078, 0.0072, 0.0052], base.skin, hand, 10, up=tuple(fwd), steps=10)
    k = wrist + arm * 0.026 + fwd * 0.025
    body.tube([k, k + fwd * 0.016 + arm * 0.018 + inn * 0.010, k + fwd * 0.012 + arm * 0.036 + inn * 0.026, k + fwd * 0.002 + arm * 0.044 + inn * 0.038], [0.0105, 0.0098, 0.0085, 0.0058], base.skin, hand, 10, up=tuple(inn), steps=8)

    # trousers
    at = lambda x, y, z: side(Vector((x, y, z)), s)
    body.tube([at(0.060, 0.004, 0.95), at(0.074, 0.004, 0.86), at(0.083, 0.000, 0.76), at(0.087, -0.004, 0.62), at(0.088, -0.008, 0.50), at(0.089, 0.002, 0.40), at(0.089, 0.010, 0.32)],
              [(0.050, 0.074), (0.066, 0.083), (0.066, 0.078), (0.055, 0.062), (0.045, 0.048), (0.043, 0.048), (0.045, 0.052)], slate, lw, 24, steps=30, color=fade(0.9, 0.45, (0.82, 0.80, 0.90)))
    trim([at(curve([(0.50, 0.132), (0.62, 0.1415), (0.76, 0.1485), (0.86, 0.1395)], z), 0, z) for z in (0.86 - 0.02 * i for i in range(18))], teal, lw, 0.0030)   # a stripe down the outside
    # boots: a folded cuff with a point in front, a shaped calf, a real heel and sole
    shin = chain([("leg" + n, side(HIP, s)), ("shin" + n, side(KNEE, s)), ("foot" + n, side(ANKLE, s))], 0.028)
    body.tube([at(0.089, 0.000, 0.445), at(0.089, 0.006, 0.38), at(0.090, 0.012, 0.30), at(0.090, 0.012, 0.20), at(0.090, 0.008, 0.12), at(0.090, 0.004, 0.060)],
              [(0.052, 0.055), (0.055, 0.060), (0.054, 0.061), (0.041, 0.046), (0.034, 0.040), (0.037, 0.048)], leather, shin, 24, steps=22, color=fade(0.42, 0.08, (0.74, 0.70, 0.78)))
    cuff = []
    for i in range(9):
        k = i / 8
        row = []
        for j in range(33):
            d = math.radians(360 * j / 32 + 180)
            drop = 0.052 + 0.052 * max(math.cos(d), 0) ** 3
            r = lerp(0.064, 0.0665, k) - 0.004 * k * k
            row.append(at(0.089, 0.0, 0) + Vector((math.sin(d) * r, -math.cos(d) * (r + 0.003) + 0.006 * k, lerp(0.468, 0.468 - drop, k))))
        cuff.append(row)
    centre = at(0.089, 0, 0)
    flat = [[p - centre for p in r] for r in cuff]
    first = len(body.verts)
    body.sheet(flat, 0.007, cream, HEAD, slate)
    for i in range(first, len(body.verts)):
        body.verts[i] += centre
        body.weights[i] = shin(body.verts[i])
    trim(cuff[-1][:-1], gold, shin, 0.0034, True)
    for z, r in ((0.150, 0.0400), (0.118, 0.0375)):
        c = at(0.090, 0.008, z)
        body.loft([[c + Vector((math.cos(TAU * j / 24) * (r + g), math.sin(TAU * j / 24) * (r + 0.0055 + g), dz + 0.010 * math.cos(TAU * j / 24 + 1.5))) for j in range(24)] for dz, g in ((-0.008, -0.002), (-0.006, 0.003), (0.006, 0.003), (0.008, -0.002))], slate, shin, (False, False))
    c = at(0.090, -0.040, 0.134)
    body.tube([c + Vector((0, 0.003, 0)), c + Vector((0, -0.005, 0))], [0.012, 0.009], gold, shin, 4, up=(0, 0, 1))
    foot = {"foot" + n: 1}
    toe = [at(0.090, 0.056, 0.052), at(0.090, 0.040, 0.060), at(0.090, 0.0, 0.066), at(0.092, -0.05, 0.052), at(0.094, -0.098, 0.040), at(0.095, -0.134, 0.033), at(0.095, -0.150, 0.030)]
    body.tube(toe, [(0.020, 0.026), (0.034, 0.040), (0.038, 0.046), (0.041, 0.036), (0.040, 0.026), (0.029, 0.018), (0.012, 0.010)], leather, foot, 20, up=(0, 0, 1), power=2.4, steps=20)
    outline = [(0.0, -0.155), (0.026, -0.140), (0.043, -0.105), (0.043, -0.055), (0.036, -0.005), (0.036, 0.040), (0.020, 0.060), (-0.020, 0.060), (-0.036, 0.040), (-0.036, -0.005), (-0.043, -0.055), (-0.043, -0.105), (-0.026, -0.140)]
    lift = lambda y: 0.010 * min(max((y + 0.10) / -0.055, 0), 1)
    body.loft([[at(0.093 + x * g, y * g, z + lift(y)) for x, y in outline] for z, g in ((0.002, 0.94), (0.004, 1.0), (0.018, 1.0), (0.020, 0.94))], slate, foot, color=(lambda v: (0.6, 0.55, 0.6)))

# ---- sword, modelled at the origin and then moved into the right hand -------------------------

sword = Mesh("sword")
ONE = {"hand_R": 1}
rows = []
for y, w in ((-0.05, 0.021), (-0.08, 0.024), (-0.30, 0.021), (-0.62, 0.021), (-0.70, 0.026), (-0.86, 0.001)):   # leaf-tipped blade
    t = 0.0055 if y > -0.8 else 0.001
    rows.append([Vector((0, y, w)), Vector((t, y, 0)), Vector((0, y, -w)), Vector((-t, y, 0))])
sword.loft(rows, steel, ONE)
sword.tube([(0, 0.10, 0), (0, -0.03, 0)], [0.0115, 0.0125], leather, ONE, 12, up=(0, 0, 1), steps=4)
sword.tube([(0, -0.045, -0.075), (0, -0.030, -0.045), (0, -0.034, 0), (0, -0.030, 0.045), (0, -0.045, 0.075)], [0.004, 0.009, 0.013, 0.009, 0.004], gold, ONE, 10, up=(1, 0, 0), steps=12)
sword.tube([(0, 0.098, 0), (0, 0.112, 0), (0, 0.128, 0)], [0.010, 0.017, 0.006], gold, ONE, 12, up=(0, 0, 1), steps=5)
sword.tube([(-0.0125, -0.034, 0), (0.0125, -0.034, 0)], [0.009, 0.009], teal, ONE, 8, up=(0, 0, 1))

# ---- clips ----------------------------------------------------------------------------


def both(name, l, r=None):
    """A pose for a left and right pair. The right side mirrors the left unless given."""
    r = r if r is not None else (l[0], -l[1], -l[2])
    return {name + "_L": l, name + "_R": r}


STAND = {**both("arm", (6, 27, 0)), **both("forearm", (-16, 0, 0)), **both("leg", (0, -2, 0))}
READY = {"hips": (4, 0, -22), "spine": (4, 0, 4), "chest": (4, 0, 8), "neck": (0, 0, 5), "head": (-6, 0, 6),
         "arm_R": (-26, -14, -8), "forearm_R": (-52, 0, 14), "hand_R": (-8, 0, 0), "arm_L": (8, 18, 0), "forearm_L": (-48, 0, 10),
         "leg_L": (-24, -5, 0), "shin_L": (30, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (16, 7, 0), "shin_R": (24, 0, 0), "foot_R": (-24, 0, 0)}
LOW = (0, 0, -0.055)


def pose(**k):
    return dict(k)


make_clip(rig, "idle", 3.2, [
    (0.0, {}), (0.5, {"spine": (-1, 0, 0), "chest": (-2.5, 0, 0), "head": (2, 0, 2), **both("arm", (7, 25, 0)), **both("forearm", (-19, 0, 0)), "tail": (3, 0, 0)}, (0, 0, -0.004))], STAND, loop=True)
make_clip(rig, "ready", 1.8, [(0.0, {}, LOW), (0.5, {"chest": (7, 0, 8), "arm_R": (-29, -14, -8), "forearm_L": (-52, 0, 10)}, (0, 0, -0.066))], READY, loop=True)


def gait(name, seconds, lean, swing, knee, lift, arm, elbow, bounce, twist):
    def step(l, r, sl, sr, fl, fr, a, z, y=0):
        return ({"hips": (lean * 0.4, y, a * twist), "spine": (lean * 0.3, 0, -a * twist * 0.7), "chest": (lean * 0.3, 0, -a * twist * 1.1), "neck": (-lean * 0.3, 0, a * twist * 0.4), "head": (-lean * 0.45, 0, a * twist * 0.4),
                 "arm_L": (a * arm + 6, 24, 0), "arm_R": (-a * arm + 6, -24, 0), "forearm_L": (-elbow + min(a, 0) * elbow * 0.35, 0, 8), "forearm_R": (-elbow - max(a, 0) * elbow * 0.35, 0, -8),
                 "leg_L": (l, -1, 0), "leg_R": (r, 1, 0), "shin_L": (sl, 0, 0), "shin_R": (sr, 0, 0), "foot_L": (fl, 0, 0), "foot_R": (fr, 0, 0), "tail": (-lean * 1.2 - z * 120, 0, 0)}, (0, 0, z))
    half = [(-swing, swing * 0.85, knee * 0.18, knee * 0.45, -12, 26, 1, -bounce), (-swing * 0.45, swing * 0.35, knee * 0.38, knee, 0, 20, 0.6, -bounce * 1.6),
            (swing * 0.25, -swing * 0.55, knee * 0.15, knee * 0.95, 4, 5, -0.2, lift * 0.4), (swing * 0.8, -swing * 1.0, knee * 0.2, knee * 0.45, 24, -4, -0.85, lift)]
    keys = []
    for i, (l, r, sl, sr, fl, fr, a, z) in enumerate(half):
        keys.append((i / 8, *step(l, r, sl, sr, fl, fr, a, z)))
    for i, (l, r, sl, sr, fl, fr, a, z) in enumerate(half):
        keys.append((0.5 + i / 8, *step(r, l, sr, sl, fr, fl, -a, z)))
    make_clip(rig, name, seconds, keys, loop=True)


gait("walk", 1.0, 4, 24, 42, 0.004, 20, 18, 0.014, 6)
gait("run", 0.62, 15, 42, 92, 0.030, 40, 78, 0.030, 10)
gait("sprint", 0.50, 27, 54, 112, 0.045, 58, 88, 0.034, 13)

make_clip(rig, "jump", 0.5, [(0, {**both("leg", (-20, -2, 0)), **both("shin", (40, 0, 0)), **both("arm", (30, 30, 0)), "chest": (12, 0, 0)}, (0, 0, -0.06)),
                             (0.4, {"leg_L": (-46, -2, 0), "shin_L": (70, 0, 0), "leg_R": (14, 2, 0), "shin_R": (30, 0, 0), **both("foot", (28, 0, 0)), **both("arm", (-30, 2, 0)), "chest": (-4, 0, 0)}),
                             (1, {"leg_L": (-38, -4, 0), "shin_L": (62, 0, 0), "leg_R": (8, 4, 0), "shin_R": (34, 0, 0), **both("foot", (24, 0, 0)), **both("arm", (4, -22, 0)), "head": (6, 0, 0)})], STAND)
make_clip(rig, "fall", 0.8, [(0, {"leg_L": (-34, -5, 0), "shin_L": (52, 0, 0), "leg_R": (4, 5, 0), "shin_R": (30, 0, 0), **both("foot", (20, 0, 0)), **both("arm", (6, -30, 0)), "head": (10, 0, 0), "tail": (45, 0, 0)}),
                             (0.5, {"leg_L": (-30, -6, 0), "shin_L": (46, 0, 0), "leg_R": (0, 6, 0), "shin_R": (36, 0, 0), **both("foot", (20, 0, 0)), **both("arm", (10, -36, 0)), "head": (10, 0, 0), "tail": (52, 0, 0)})], STAND, loop=True)
make_clip(rig, "land", 0.28, [(0, {**both("leg", (-46, -6, 0)), **both("shin", (80, 0, 0)), **both("foot", (-34, 0, 0)), "chest": (18, 0, 0), "head": (-10, 0, 0), **both("arm", (20, 6, 0))}, (0, 0, -0.17)), (1, {})], STAND)

# Three swings: down from the right, back up from the left, then a full turn of the body into a heavy downward cut.
S1 = {"hips": (6, 0, 34), "spine": (4, 0, 12), "chest": (6, 0, 24), "head": (-6, 0, -44)}
make_clip(rig, "swing1", 0.45, [
    (0.0, {"hips": (2, 0, -34), "spine": (0, 0, -12), "chest": (-4, -4, -26), "head": (-2, 0, 48), "arm_R": (-128, -30, -52), "forearm_R": (-62, 0, 0), "hand_R": (-10, 0, 0)}, LOW),
    (0.22, {"hips": (4, 0, -26), "spine": (0, 0, -14), "chest": (-6, -4, -30), "head": (-2, 0, 46), "arm_R": (-142, -34, -46), "forearm_R": (-74, 0, 0), "hand_R": (-22, 0, 0)}, (0, 0.01, -0.05)),
    (0.48, {**S1, "arm_R": (-62, 10, 46), "forearm_R": (-14, 0, 0), "hand_R": (28, 0, 0), "leg_L": (-40, -5, 0), "shin_L": (44, 0, 0), "leg_R": (30, 7, 0), "shin_R": (18, 0, 0)}, (0, -0.06, -0.10)),
    (0.72, {**S1, "arm_R": (-34, 30, 58), "forearm_R": (-26, 0, 0), "hand_R": (30, 0, 0), "leg_L": (-40, -5, 0), "shin_L": (46, 0, 0), "leg_R": (30, 7, 0), "shin_R": (18, 0, 0)}, (0, -0.06, -0.11)),
    (1.0, {**S1, "arm_R": (-36, 30, 52), "forearm_R": (-34, 0, 0), "hand_R": (22, 0, 0), "leg_L": (-36, -5, 0), "shin_L": (42, 0, 0), "leg_R": (26, 7, 0)}, (0, -0.04, -0.09))], READY)
S2 = {"hips": (2, 0, -38), "spine": (-2, 0, -14), "chest": (-4, 0, -30), "head": (-4, 0, 58)}
make_clip(rig, "swing2", 0.45, [
    (0.0, {**S1, "arm_R": (-36, 32, 58), "forearm_R": (-40, 0, 0), "hand_R": (20, 0, 0)}, (0, -0.04, -0.09)),
    (0.2, {**S1, "hips": (8, 0, 40), "arm_R": (-38, 36, 66), "forearm_R": (-52, 0, 0), "hand_R": (14, 0, 0)}, (0, -0.04, -0.11)),
    (0.46, {**S2, "arm_R": (-84, -20, -44), "forearm_R": (-10, 0, 0), "hand_R": (10, 0, 0), "leg_L": (12, -6, 0), "shin_L": (22, 0, 0), "leg_R": (-32, 8, 0), "shin_R": (36, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.07, -0.07)),
    (0.7, {**S2, "arm_R": (-104, -40, -70), "forearm_R": (-22, 0, 0), "hand_R": (-4, 0, 0), "leg_L": (12, -6, 0), "shin_L": (22, 0, 0), "leg_R": (-32, 8, 0), "shin_R": (36, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.07, -0.07)),
    (1.0, {**S2, "arm_R": (-104, -38, -60), "forearm_R": (-40, 0, 0), "hand_R": (-10, 0, 0), "leg_L": (8, -6, 0), "shin_L": (26, 0, 0), "leg_R": (-26, 8, 0), "shin_R": (32, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.05, -0.06))], READY)
TWO = {"arm_L": (-128, 20, 26), "forearm_L": (-60, 0, 20)}
make_clip(rig, "swing3", 0.7, [
    (0.0, {**S2, "arm_R": (-110, -34, -50), "forearm_R": (-46, 0, 0)}, (0, -0.04, -0.07)),
    (0.30, {"hips": (-10, 0, -14), "spine": (-8, 0, -4), "chest": (-14, 0, -8), "head": (18, 0, 22), "arm_R": (-172, -12, -10), "forearm_R": (-66, 0, 0), "hand_R": (-26, 0, 0), **TWO, "leg_L": (-52, -4, 0), "shin_L": (74, 0, 0), "leg_R": (8, 6, 0), "shin_R": (14, 0, 0), "foot_R": (14, 0, 0)}, (0, 0, 0.09)),
    (0.52, {"hips": (24, 0, 6), "spine": (14, 0, 2), "chest": (20, 0, 4), "head": (-34, 0, -10), "arm_R": (-58, 6, 14), "forearm_R": (-10, 0, 0), "hand_R": (34, 0, 0), "arm_L": (24, 10, 0), "forearm_L": (-30, 0, 0), "leg_L": (-62, -6, 0), "shin_L": (70, 0, 0), "foot_L": (-10, 0, 0), "leg_R": (34, 8, 0), "shin_R": (40, 0, 0)}, (0, -0.12, -0.21)),
    (0.78, {"hips": (24, 0, 6), "spine": (12, 0, 2), "chest": (18, 0, 4), "head": (-32, 0, -10), "arm_R": (-52, 8, 14), "forearm_R": (-14, 0, 0), "hand_R": (36, 0, 0), "arm_L": (26, 10, 0), "forearm_L": (-30, 0, 0), "leg_L": (-62, -6, 0), "shin_L": (72, 0, 0), "foot_L": (-10, 0, 0), "leg_R": (34, 8, 0), "shin_R": (42, 0, 0)}, (0, -0.12, -0.22)),
    (1.0, {}, LOW)], READY)

GUARD = {"hips": (6, 0, -30), "spine": (4, 0, 8), "chest": (4, 0, 14), "head": (-4, 0, 12), "arm_R": (-70, 8, 24), "forearm_R": (-78, 0, 34), "hand_R": (-6, -58, 0), "arm_L": (-58, 6, -26), "forearm_L": (-84, 0, -20),
         "leg_L": (-34, -6, 0), "shin_L": (44, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (24, 9, 0), "shin_R": (28, 0, 0), "foot_R": (-26, 0, 0)}
make_clip(rig, "guard", 1.2, [(0, {}, (0, 0, -0.10)), (0.5, {"chest": (6, 0, 14)}, (0, 0, -0.106))], GUARD, loop=True)
make_clip(rig, "parry", 0.35, [(0, {}, (0, 0, -0.10)), (0.25, {"arm_R": (-92, -20, -10), "forearm_R": (-40, 0, 20), "chest": (-6, 0, -10), "hips": (2, 0, -16)}, (0, -0.05, -0.08)), (1, {}, (0, 0, -0.10))], GUARD)
make_clip(rig, "blocked", 0.3, [(0, {}, (0, 0, -0.10)), (0.3, {"chest": (-10, 0, 10), "spine": (-6, 0, 8), "head": (8, 0, 10)}, (0, 0.07, -0.13)), (1, {}, (0, 0, -0.10))], GUARD)
make_clip(rig, "dodge", 0.45, [
    (0, {"hips": (24, 0, 0), "chest": (22, 0, 0), "head": (-24, 0, 0), **both("leg", (-40, -4, 0)), **both("shin", (74, 0, 0)), **both("arm", (30, 20, 0)), **both("forearm", (-60, 0, 0))}, (0, 0, -0.16)),
    (0.35, {"hips": (44, 0, 0), "chest": (22, 0, 0), "head": (-46, 0, 0), "leg_L": (-74, -4, 0), "shin_L": (66, 0, 0), "leg_R": (26, 4, 0), "shin_R": (46, 0, 0), "foot_R": (24, 0, 0), **both("arm", (62, 14, 0)), **both("forearm", (-24, 0, 0)), "tail": (-40, 0, 0)}, (0, 0, -0.24)),
    (0.75, {"hips": (30, 0, 0), "chest": (20, 0, 0), "head": (-34, 0, 0), "leg_L": (-66, -4, 0), "shin_L": (88, 0, 0), "leg_R": (22, 4, 0), "shin_R": (52, 0, 0), **both("arm", (40, 16, 0)), **both("forearm", (-40, 0, 0))}, (0, 0, -0.22)),
    (1, {}, LOW)], READY)
make_clip(rig, "hurt", 0.35, [(0, {}, LOW), (0.25, {"hips": (-10, 0, -8), "spine": (-10, 0, 0), "chest": (-18, 0, -14), "head": (16, 0, 0), **both("arm", (-24, -4, 0))}, (0, 0.10, -0.08)), (1, {}, LOW)], READY)
DOWN = {"hips": (84, 0, 0), "spine": (6, 0, 6), "chest": (4, 0, 6), "head": (-10, 0, 52), "arm_L": (-150, -10, 0), "forearm_L": (-40, 0, 0), "arm_R": (-20, -10, 0), "forearm_R": (-30, 0, 0), "leg_L": (6, -8, 0), "shin_L": (14, 0, 0), "leg_R": (-16, 10, 0), "shin_R": (36, 0, 0), **both("foot", (50, 0, 0))}
make_clip(rig, "down", 1.1, [(0, {}, LOW), (0.35, {"hips": (12, 0, 0), "chest": (20, 0, 0), "head": (24, 0, 0), **both("leg", (-36, -4, 0)), **both("shin", (118, 0, 0)), **both("foot", (40, 0, 0)), **both("arm", (10, 22, 0))}, (0, 0.0, -0.40)), (0.75, DOWN, (0, -0.42, -0.80)), (1, DOWN, (0, -0.42, -0.80))], READY)
KNEEL = {"hips": (4, 0, 0), "chest": (8, 0, 0), "head": (14, 0, 0), "leg_L": (-84, -4, 0), "shin_L": (92, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (2, 6, 0), "shin_R": (88, 0, 0), "foot_R": (52, 0, 0), "arm_L": (-44, 16, 0), "forearm_L": (-50, 0, 0), "arm_R": (6, -18, 0)}
make_clip(rig, "rise", 1.6, [(0, KNEEL, (0, 0, -0.44)), (0.45, {**KNEEL, "head": (-6, 0, 0)}, (0, 0, -0.43)), (1, {})], STAND)

# ---- build -------------------------------------------------------------------------------

head.build(rig)
f = face.build(rig)
f.shape_key_add(name="Basis")
k = f.shape_key_add(name="blink")
k.value = 0
for i, p in closed.items():
    k.data[i].co = p
locks.build(rig)
body.build(rig)
GRIP = side(WRIST + ARM * 0.074 + Vector((ARM.z, 0, -ARM.x)) * 0.022, -1)
sword.verts = [v + GRIP for v in sword.verts]
sword.build(rig)

out = args()
if len(out) > 1:
    views = [("front", dict(yaw=0)), ("side", dict(yaw=90)), ("back", dict(yaw=160)), ("face", dict(yaw=22, target=(0, 0, 1.57), distance=1.0, size=(900, 900)))]
    for name, v in views:
        shot(os.path.join(out[1], f"human-{name}.png"), clip="idle", **v)
if len(out) > 1:
    sheet(os.path.join(out[1], "human-moves.png"), [("idle", 0), ("ready", 0), ("walk", 0.12), ("run", 0), ("run", 0.15), ("sprint", 0.12), ("jump", 0.2), ("fall", 0.2), ("land", 0), ("dodge", 0.16),
          ("swing1", 0.1), ("swing1", 0.2), ("swing1", 0.32), ("swing2", 0.09), ("swing2", 0.2), ("swing2", 0.31), ("swing3", 0.21), ("swing3", 0.36), ("swing3", 0.55), ("guard", 0), ("parry", 0.09), ("hurt", 0.09), ("down", 1.1), ("rise", 0)], 8,
          yaw=-40, target=(0, -0.05, 0.95), distance=5.2, height=0.15)
if out:
    for o in list(bpy.data.objects):
        o.select_set(False)
        if o.type == "CAMERA":
            bpy.data.objects.remove(o)
    export(out[0])
