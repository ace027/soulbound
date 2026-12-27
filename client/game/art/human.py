"""The slice's Human: a young traveler of the Sunfields. blender -b -P human.py -- <out.glb> [preview folder]"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

SIDES = (("_L", 1), ("_R", -1))
reset()

skin = material("skin", "FFE3D0")
hair = material("hair", "B9523A")
cream = material("cloth_cream", "F6EAD3")
teal = material("cloth_teal", "2F8289")
slate = material("cloth_slate", "3E4660")
sash = material("cloth_sash", "D9893B")
leather = material("leather", "7A4B35")
gold = material("metal_gold", "E9BE5B")
steel = material("metal_steel", "D5E0EA")
white = material("eye_white", "FDFBFA")
iris_dark = material("eye_dark", "16505A")
iris_light = material("eye_light", "56C9B8")
pupil = material("eye_pupil", "10262F")
shine = material("eye_shine", "FFFFFF")
line = material("face_line", "5A2A28")
blush = material("face_blush", "FDCDBB")
lip = material("face_lip", "C9665C")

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
    "tail": ("head", (0, 0.115, 1.56), (0, 0.17, 1.32)),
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


# ---- head ----------------------------------------------------------------------

CHIN, TOP = 1.442, 1.705
PROFILE = [  # share of head height: half width, front depth, back depth
    (0.00, (0.012, 0.080, -0.055)), (0.035, (0.030, 0.090, -0.030)), (0.10, (0.051, 0.0945, 0.000)), (0.20, (0.071, 0.0960, 0.045)),
    (0.32, (0.086, 0.0965, 0.080)), (0.45, (0.0945, 0.0970, 0.100)), (0.60, (0.099, 0.0995, 0.110)), (0.74, (0.097, 0.0980, 0.108)),
    (0.86, (0.083, 0.0840, 0.092)), (0.95, (0.055, 0.0560, 0.062)), (1.00, (0.012, 0.0120, 0.014))]
POWER = 2.25


def face_y(x, z):
    """Where the front of the face is."""
    w, f, _ = curve(PROFILE, (z - CHIN) / (TOP - CHIN))
    y = -f * max(1 - min(abs(x) / w, 1) ** POWER, 0) ** (1 / POWER)
    return y - 0.0105 * math.exp(-(x / 0.0065) ** 2 - ((z - 1.504) / 0.0085) ** 2) - 0.003 * math.exp(-(x / 0.006) ** 2 - ((z - 1.522) / 0.014) ** 2)


HEAD = {"head": 1}
head = Mesh("body")
rings = []
for i in range(41):
    t = i / 40
    t = t * t * (3 - 2 * t) * 0.35 + t * 0.65
    z = CHIN + (TOP - CHIN) * t
    w, f, b = curve(PROFILE, t)
    r = ring((0, 0, z), w, f, b, POWER, 56)
    for p in r:
        if p.y < -0.05 and abs(p.x) < 0.03:
            p.y = face_y(p.x, z)
    rings.append(r)
head.loft(rings, skin, HEAD)
for s in (1, -1):   # ears
    head.tube([(0.088 * s, 0.012, 1.508), (0.098 * s, 0.018, 1.528), (0.104 * s, 0.026, 1.552), (0.100 * s, 0.028, 1.566)],
              [(0.007, 0.004), (0.014, 0.006), (0.016, 0.006), (0.006, 0.003)], skin, HEAD, 10, up=(s, 0, 0), steps=8)
head.tube([(0, 0.012, 1.34), (0, 0.010, 1.40), (0, 0.004, 1.455), (0, 0.0, 1.49)], [(0.052, 0.048), (0.040, 0.041), (0.040, 0.043), (0.045, 0.05)], skin, SPINE, 24, steps=10)

# ---- face, as thin shapes lying on the head --------------------------------------

face = Mesh("face")
closed = {}   # vertex -> where it goes when the eyes shut


def decal(outline, mat, lift, center=None, shut=None):
    cx, cz = center or (sum(p[0] for p in outline) / len(outline), sum(p[1] for p in outline) / len(outline))
    n, layers = len(outline), 4
    flat = [(lerp(cx, x, k / layers), lerp(cz, z, k / layers)) for k in range(1, layers + 1) for x, z in outline] + [(cx, cz)]
    faces = [(len(flat) - 1, j, (j + 1) % n) for j in range(n)]
    for k in range(layers - 1):
        faces += [(k * n + j, (k + 1) * n + j, (k + 1) * n + (j + 1) % n, k * n + (j + 1) % n) for j in range(n)]
    ids = face.add([(x, face_y(x, z) - lift, z) for x, z in flat], faces, mat, HEAD)
    if shut:
        for i, (x, z) in zip(ids, flat):
            zz = shut(x, z)
            closed[i] = Vector((x, face_y(x, zz) - lift, zz))


EYE_X, EYE_Z, EYE_W, EYE_H = 0.0435, 1.546, 0.0245, 0.0215


def upper(u):
    return EYE_Z + EYE_H * (0.98 * (1 - abs(u) ** 2.6) + 0.10 * u - 0.10)


def lower(u):
    return EYE_Z - EYE_H * (0.90 * (1 - abs(u) ** 3.0) - 0.10 * u + 0.10)


for s in (1, -1):
    def at(u, s=s):
        return s * (EYE_X + u * EYE_W)

    def u_of(x, s=s):
        return max(-1, min(1, (x * s - EYE_X) / EYE_W))

    def lid(x, z):   # everything inside the eye folds onto the lower lid
        return lower(u_of(x)) + 0.002

    us = [-1 + 2 * i / 16 for i in range(17)]
    decal([(at(u), upper(u)) for u in us] + [(at(u), lower(u)) for u in us[-2:0:-1]], white, 0.0006, shut=lid)

    def disc(cu, cz, rx, rz, mat, lift, a0=0.0, n=28, clip=True):
        pts = []
        for i in range(n):
            a = TAU * i / n + a0
            x, z = at(cu) + rx * math.cos(a), cz + rz * math.sin(a)
            if clip:
                z = min(max(z, lower(u_of(x)) + 0.0004), upper(u_of(x)))
            pts.append((x, z))
        decal(pts, mat, lift, shut=lid)

    disc(-0.06, EYE_Z - 0.0005, 0.0148, 0.0205, iris_dark, 0.0011)
    disc(-0.06, EYE_Z - 0.0075, 0.0118, 0.0112, iris_light, 0.0015)
    disc(-0.06, EYE_Z + 0.0005, 0.0058, 0.0088, pupil, 0.0019)
    disc(-0.06 - 0.28 * s, EYE_Z + 0.0085, 0.0044, 0.0052, shine, 0.0025)
    disc(-0.06 + 0.30 * s, EYE_Z - 0.0090, 0.0023, 0.0026, shine, 0.0025)

    def lash(x, z):
        return lower(u_of(x)) + 0.0015 + (z - upper(u_of(x))) * 0.75

    top = [(at(u * 1.03), upper(u) + 0.0012 + 0.0042 * (0.45 + 0.55 * (u + 1) / 2) * (1 - abs(u) ** 6)) for u in us]
    under = [(at(u), upper(u) - 0.0014 * (1 - u * u)) for u in us]
    # a strip, not a fan: the shape is long and bent
    strip = [(x, z) for pair in zip(top, under) for x, z in pair]
    wing = (at(1.24), upper(1) + 0.0062)
    strip += [wing, (at(1.05), upper(1) - 0.0018)]
    ids = face.add([(x, face_y(x, z) - 0.0030, z) for x, z in strip], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(strip) // 2 - 1)], line, HEAD)
    for i, (x, z) in zip(ids, strip):
        zz = lash(x, z)
        closed[i] = Vector((x, face_y(x, zz) - 0.0030, zz))
    low = [(at(u), lower(u) - 0.0002) for u in us[7:]]
    strip = [p for x, z in low for p in ((x, z + 0.0005), (x, z - 0.0009))]
    face.add([(x, face_y(x, z) - 0.0024, z) for x, z in strip], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(strip) // 2 - 1)], line, HEAD)

    brow = [(-0.95, 0.0325, 0.0016), (-0.3, 0.0365, 0.0030), (0.4, 0.0372, 0.0026), (1.2, 0.0315, 0.0006)]
    strip = [p for i in range(13) for u in [-0.95 + 2.15 * i / 12] for c in [curve([(b[0], (b[1], b[2])) for b in brow], u)]
             for p in ((at(u), EYE_Z + c[0] + c[1]), (at(u), EYE_Z + c[0] - c[1]))]
    face.add([(x, face_y(x, z) - 0.0016, z) for x, z in strip], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(12)], hair, HEAD)
    decal([(s * 0.060 + 0.0110 * math.cos(TAU * i / 20), 1.5085 + 0.0042 * math.sin(TAU * i / 20)) for i in range(20)], blush, 0.0005)

strip = [p for i in range(13) for u in [-1 + i / 6] for z in [1.4785 + 0.0022 * u * u] for h in [0.0011 * (1 - abs(u) ** 3) + 0.0002] for p in ((u * 0.0125, z + h), (u * 0.0125, z - h))]
face.add([(x, face_y(x, z) - 0.0010, z) for x, z in strip], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(12)], lip, HEAD)

# ---- hair ------------------------------------------------------------------------

locks = Mesh("hair")


def scalp(deg, t, off=0.0):
    a = math.radians(deg)
    w, f, b = curve(PROFILE, t)
    d = Vector((math.sin(a), -math.cos(a), 0))
    p = Vector((w * d.x, (f if d.y < 0 else b) * d.y, CHIN + (TOP - CHIN) * t))
    out = Vector((d.x, d.y, max(0, (t - 0.55)) * 2.4)).normalized()
    return p + out * off


cap = []
for i in range(15):
    t = 0.42 + 0.58 * i / 14
    row = []
    for j in range(48):
        deg = 360 * j / 48
        off = abs((deg + 180) % 360 - 180)               # 0 in front, 180 behind
        low = curve([(0, 0.80), (50, 0.77), (75, 0.60), (100, 0.40), (180, 0.16)], off)
        row.append(scalp(deg, lerp(low, 1.0, i / 14), 0.013 if i else 0.004))
    cap.append(row)
locks.loft(cap, hair, HEAD, cap=(False, True))


def lock(path, width, depth, weights=HEAD, tip=0.0):
    c = scalp(0, 0.6)
    mid = Vector(path[len(path) // 2]) - Vector((0, 0.01, 1.58))
    shape = [(0, 0.5), (0.25, 0.95), (0.5, 1.0), (0.72, 0.74), (0.88, 0.36), (1, tip)]
    n = len(path)
    locks.tube(path, [(width * curve(shape, i / (n - 1)) + 0.0004, depth * curve(shape, i / (n - 1)) + 0.0004) for i in range(n)],
               hair, weights, 10, up=tuple(mid.normalized()), power=1.7, steps=14)


def fringe(d0, d1, t1, width, lift=0.020, depth=0.009, t0=0.97):
    lock([scalp(d0 * 0.6, t0, 0.010), scalp(lerp(d0, d1, 0.25), 0.88, 0.017), scalp(lerp(d0, d1, 0.6), lerp(0.88, t1, 0.5), lift), scalp(lerp(d0, d1, 0.9), lerp(0.88, t1, 0.85), lift), scalp(d1, t1, lift * 0.75)], width, depth)


# The fringe parts over the left eye and sweeps to the right.
fringe(16, 3, 0.47, 0.021, 0.024)
fringe(4, -22, 0.45, 0.026, 0.027)
fringe(-10, -40, 0.47, 0.022, 0.023)
fringe(-22, -56, 0.40, 0.026, 0.024)
fringe(24, 30, 0.475, 0.022, 0.024)
fringe(32, 55, 0.40, 0.026, 0.023)
fringe(10, 15, 0.50, 0.013, 0.030)
fringe(-2, -8, 0.52, 0.014, 0.031)
for s in (1, -1):
    fringe(44 * s, 70 * s, 0.30, 0.024, 0.017)
for s in (1, -1):   # long locks in front of the ears
    lock([scalp(58 * s, 0.86, 0.012), scalp(72 * s, 0.66, 0.018), scalp(77 * s, 0.42, 0.018), Vector((0.094 * s, -0.036, 1.488)), Vector((0.086 * s, -0.050, 1.432)), Vector((0.078 * s, -0.052, 1.400))], 0.017, 0.011)
    lock([scalp(66 * s, 0.86, 0.012), scalp(88 * s, 0.66, 0.019), scalp(94 * s, 0.42, 0.021), Vector((0.104 * s, 0.002, 1.490)), Vector((0.101 * s, -0.008, 1.452))], 0.018, 0.011)

for row, (t0, tip_z, flare, count, width) in enumerate([(0.98, 1.475, 0.030, 9, 0.026), (0.90, 1.435, 0.022, 9, 0.026), (0.72, 1.405, 0.006, 7, 0.024)]):
    for i in range(count):
        deg = 98 + (164 * (i + (0.5 if row % 2 else 0.0)) / (count - 1 + (1 if row % 2 else 0)))
        jag = 0.018 * math.sin(i * 2.4 + row)
        a = math.radians(deg)
        out = Vector((math.sin(a), -math.cos(a), 0))
        base = scalp(deg, 0.24, 0.018)
        lock([scalp(deg, t0, 0.010), scalp(deg, lerp(t0, 0.5, 0.45), 0.021), scalp(deg + 3, 0.45, 0.024 + 0.003 * row), Vector((base.x, base.y, 1.50)) + out * flare * 0.5, Vector((base.x, base.y, tip_z + jag)) + out * flare], width, 0.013)
p = scalp(150, 0.97, 0.010)   # one that won't lie flat
lock([p, p + Vector((0.004, -0.004, 0.022)), p + Vector((0.014, -0.018, 0.040)), p + Vector((0.030, -0.040, 0.046)), p + Vector((0.044, -0.062, 0.036))], 0.009, 0.006)

tail_w = chain([("head", (0, 0.10, 1.575)), ("tail", (0, 0.13, 1.545))], 0.012)
for dx, width, end in ((0, 0.024, 1.225), (0.016, 0.018, 1.275), (-0.017, 0.018, 1.255)):   # a thin tail tied at the nape
    lock([(dx * 0.3, 0.060, 1.490), (dx * 0.6, 0.098, 1.462), (dx, 0.122, 1.40), (dx * 1.3, 0.134, 1.32), (dx * 1.1, 0.146, end)], width, 0.015, tail_w)
locks.tube([(0, 0.092, 1.462), (0, 0.112, 1.438)], [0.021, 0.021], teal, {"tail": 1}, 14)

# ---- body and clothes ------------------------------------------------------------

body = Mesh("clothes")


def torso(rows, mat, weights, power=2.4, n=36, grow=0.0, cap=(True, True)):
    body.loft([ring((0, cy, z), w + grow, f + grow, b + grow, power, n) for z, w, f, b, cy in rows], mat, weights, cap)


def dense(rows, steps=18):
    pts = [(r[0], r[1:]) for r in sorted(rows)]
    return [(z, *curve(pts, z)) for z in (lerp(pts[0][0], pts[-1][0], i / steps) for i in range(steps + 1))]


TORSO = dense([(0.86, 0.118, 0.082, 0.098, 0), (0.93, 0.128, 0.084, 0.102, 0), (1.03, 0.103, 0.076, 0.080, 0), (1.10, 0.106, 0.080, 0.078, 0), (1.20, 0.128, 0.096, 0.088, 0),
               (1.28, 0.140, 0.094, 0.092, 0), (1.335, 0.132, 0.076, 0.086, 0.004), (1.37, 0.085, 0.056, 0.064, 0.008), (1.395, 0.058, 0.050, 0.052, 0.010)], 26)
torso(TORSO, cream, SPINE)


def skirt(v):
    """Hangs from the hips and follows whichever thigh is nearer."""
    k = min(max((0.93 - v.z) / 0.20, 0), 1) * 0.90
    l = min(max(v.x / 0.10 + 0.5, 0), 1)
    return {"hips": 1 - k, "leg_L": k * l, "leg_R": k * (1 - l)}


def panel(deg0, deg1, rows, mat, grow=0.0, n=14, tip=0.0):
    """An open piece of cloth around the body between two directions. Rows: (height, half width, front, back)."""
    pts, out = [(r[0], r[1:]) for r in sorted(rows)], []
    zs = [lerp(pts[-1][0], pts[0][0], i / 10) for i in range(11)]
    for i, z in enumerate(zs):
        w, f, b = curve(pts, z)
        row = []
        for j in range(n + 1):
            u = j / n
            a = math.radians(lerp(deg0, deg1, u))
            d = Vector((math.sin(a), -math.cos(a), 0))
            drop = tip * (1 - abs(2 * u - 1)) * (i / 10) ** 2
            row.append(Vector(((w + grow) * d.x, ((f if d.y < 0 else b) + grow) * d.y, z - drop)))
        out.append(row)
    return out


SKIRT = [(1.035, 0.110, 0.083, 0.087), (0.93, 0.150, 0.106, 0.118), (0.80, 0.186, 0.140, 0.150), (0.69, 0.208, 0.160, 0.172)]
cloth = Mesh("cloth")   # thin pieces, given thickness when built
for a, b, tip in ((8, 88, 0.035), (92, 268, 0.05), (272, 352, 0.035)):
    cloth.loft(panel(a, b, SKIRT, cream, tip=tip, n=18), cream, skirt, (False, False), closed=False)
    hem = [r for r in panel(a, b, SKIRT, cream, 0.003, tip=tip, n=18)[-2:]]
    cloth.loft([[lerp(p, q, 0.45) for p, q in zip(*hem)], hem[1]], teal, skirt, (False, False), closed=False)


def cape(v):
    """Rides on the chest, and gives a little where the arms lift it."""
    k = min(max((abs(v.x) - 0.10) / 0.10, 0), 1) * 0.85
    return {"chest": 1 - k, ("shoulder_L" if v.x > 0 else "shoulder_R"): k * 0.35, ("arm_L" if v.x > 0 else "arm_R"): k * 0.65}


CAPE = [(1.405, 0.062, 0.058, 0.060), (1.392, 0.120, 0.078, 0.084), (1.378, 0.176, 0.094, 0.102), (1.335, 0.216, 0.108, 0.116), (1.25, 0.240, 0.124, 0.132), (1.16, 0.272, 0.134, 0.152)]
cloth.loft(panel(38, 322, CAPE, teal, n=40, tip=0.10), teal, cape, (False, False), closed=False)
hem = panel(38, 322, CAPE, teal, 0.003, n=40, tip=0.10)[-2:]
cloth.loft([[lerp(p, q, 0.55) for p, q in zip(*hem)], hem[1]], gold, cape, (False, False), closed=False)

COLLAR = [ring((0, 0.008, z), w, f, b, 2.2, 36) for z, w, f, b in ((1.372, 0.080, 0.064, 0.068), (1.395, 0.063, 0.060, 0.061), (1.422, 0.058, 0.058, 0.057), (1.424, 0.053, 0.053, 0.052), (1.40, 0.048, 0.047, 0.047))]
body.loft(COLLAR, teal, SPINE, (False, False))
torso(dense([(0.985, 0.119, 0.088, 0.096, 0), (1.01, 0.115, 0.089, 0.093, 0), (1.045, 0.110, 0.086, 0.089, 0), (1.065, 0.106, 0.081, 0.085, 0)], 6), sash, SPINE, cap=(False, False), grow=0.004)
body.tube([(0, -0.094, 1.022), (0, -0.101, 1.022)], [(0.022, 0.017), (0.018, 0.013)], gold, SPINE, 6, up=(0, 0, 1))
for dx, z1 in ((0.030, 0.80), (0.052, 0.84)):   # the sash's loose ends
    cloth.loft([[Vector((dx + w * u, y, z)) for u in (-1, 0, 1)] for z, y, w in ((1.01, -0.098, 0.011), (0.95, -0.112, 0.015), (0.88, -0.124, 0.017), (z1, -0.133, 0.020))], sash, skirt, (False, False), closed=False)
body.tube([(0, -0.050, 1.385), (0, -0.066, 1.383)], [0.013, 0.009], gold, {"chest": 1}, 12, up=(0, 0, 1))
body.tube([(-0.122, 0.055, 0.985), (-0.150, 0.062, 0.965), (-0.153, 0.062, 0.920), (-0.140, 0.060, 0.895)], [(0.030, 0.012), (0.036, 0.024), (0.036, 0.026), (0.026, 0.014)], leather, {"hips": 1}, 14, up=(-1, 0, 0), power=3, steps=8)

for n, s in SIDES:
    aw, lw = arm_weights(s), leg_weights(s)

    def a(d, off=(0, 0, 0)):
        return side(SHOULDER + ARM * d + Vector(off), s)

    # sleeve, bracer, glove
    body.tube([a(-0.035), a(0.0), a(0.06), a(0.14), a(0.215), a(0.262), a(0.285)], [0.030, 0.046, 0.049, 0.046, 0.053, 0.050, 0.036], cream, aw, 18, steps=18)
    body.tube([a(0.262), a(0.275), a(0.292)], [0.041, 0.044, 0.040], teal, aw, 18, steps=4)
    body.tube([a(0.27), a(0.31), a(0.40), a(0.455), a(0.462)], [0.034, 0.038, 0.031, 0.032, 0.026], leather, aw, 18, steps=12)
    for d, r in ((0.305, 0.0395), (0.445, 0.0340)):
        body.tube([a(d - 0.006), a(d), a(d + 0.006)], [r - 0.002, r + 0.0015, r - 0.002], gold, aw, 18)
    hand = {"hand" + n: 1}
    fwd, inn = Vector((0, -1, 0)), side(Vector((-ARM.z, 0, ARM.x)), s) * -1   # inn points at the thigh
    wrist = side(WRIST, s)
    arm = side(ARM, s)
    body.tube([wrist - arm * 0.012, wrist + arm * 0.012, wrist + arm * 0.045, wrist + arm * 0.078], [(0.022, 0.019), (0.027, 0.016), (0.036, 0.016), (0.034, 0.014)], leather, chain([("forearm" + n, wrist - arm * 0.03), ("hand" + n, wrist)], 0.012), 14, up=tuple(inn), power=2.6, steps=8)
    for i in range(4):   # curled as if around a grip
        k = wrist + arm * (0.076 - 0.003 * abs(i - 1.2)) + fwd * (0.0255 - 0.017 * i)
        length = (0.92, 1.0, 0.95, 0.80)[i]
        body.tube([k - arm * 0.01, k + arm * 0.020 * length + inn * 0.006, k + arm * 0.030 * length + inn * 0.026, k + arm * 0.016 * length + inn * 0.040, k - arm * 0.002 + inn * 0.040], [0.0092, 0.0092, 0.0084, 0.0080, 0.0062], skin, hand, 9, up=tuple(fwd), steps=9)
    k = wrist + arm * 0.026 + fwd * 0.027
    body.tube([k, k + fwd * 0.016 + arm * 0.018 + inn * 0.010, k + fwd * 0.012 + arm * 0.036 + inn * 0.026, k + fwd * 0.002 + arm * 0.044 + inn * 0.038], [0.011, 0.0105, 0.0092, 0.0066], skin, hand, 9, up=tuple(inn), steps=8)

    # trousers, boot
    body.tube([side(HIP + Vector((-0.012, 0, 0.05)), s), side(HIP + Vector((0, 0, -0.05)), s), side(Vector((0.086, 0, 0.68)), s), side(KNEE, s), side(Vector((0.089, 0.006, 0.38)), s)],
              [(0.056, 0.076), (0.066, 0.082), (0.063, 0.068), (0.050, 0.052), (0.050, 0.054)], slate, lw, 20, steps=20)
    shin = chain([("leg" + n, side(HIP, s)), ("shin" + n, side(KNEE, s)), ("foot" + n, side(ANKLE, s))], 0.028)
    body.tube([side(Vector((0.089, -0.002, 0.435)), s), side(Vector((0.089, 0.006, 0.36)), s), side(Vector((0.090, 0.012, 0.22)), s), side(Vector((0.090, 0.008, 0.11)), s), side(Vector((0.090, 0.004, 0.055)), s)],
              [(0.059, 0.060), (0.060, 0.064), (0.047, 0.051), (0.041, 0.046), (0.042, 0.050)], leather, shin, 20, steps=16)
    body.tube([side(Vector((0.089, -0.003, 0.452)), s), side(Vector((0.089, -0.002, 0.435)), s), side(Vector((0.089, 0.001, 0.392)), s)], [(0.061, 0.062), (0.066, 0.067), (0.062, 0.064)], cream, shin, 20, steps=5)
    body.tube([side(Vector((0.090, 0.004, 0.128)), s), side(Vector((0.090, 0.004, 0.115)), s), side(Vector((0.090, 0.003, 0.102)), s)], [(0.043, 0.049), (0.048, 0.053), (0.045, 0.051)], gold, shin, 20)
    foot = {"foot" + n: 1}
    body.tube([side(Vector((0.090, 0.058, 0.046)), s), side(Vector((0.090, 0.040, 0.052)), s), side(Vector((0.090, 0.0, 0.054)), s), side(Vector((0.092, -0.06, 0.044)), s), side(Vector((0.094, -0.115, 0.036)), s), side(Vector((0.093, -0.148, 0.030)), s)],
              [(0.018, 0.026), (0.036, 0.042), (0.041, 0.046), (0.046, 0.036), (0.041, 0.028), (0.016, 0.014)], leather, foot, 18, up=(0, 0, 1), power=2.6, steps=14)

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

# An anime head is larger than life. Everything above the jaw grows about the top of the neck.
BIG, PIVOT = 1.13, Vector((0, 0.004, 1.448))


def grown(v, all_of_it=False):
    k = 1 if all_of_it else min(max((v.z - 1.425) / 0.02, 0), 1)
    return PIVOT + (v - PIVOT) * lerp(1, BIG, k)


head.verts = [grown(v) for v in head.verts]
face.verts = [grown(v, True) for v in face.verts]
closed = {i: grown(p, True) for i, p in closed.items()}
locks.verts = [grown(v) for v in locks.verts]

head.build(rig)
f = face.build(rig)
f.shape_key_add(name="Basis")
k = f.shape_key_add(name="blink")
k.value = 0
for i, p in closed.items():
    k.data[i].co = p
locks.build(rig)
body.build(rig)
cloth.build(rig, subdivide=1, solidify=0.004)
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
