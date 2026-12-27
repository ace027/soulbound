"""The Dire Boar: a big, front-heavy beast with a ridge of bristles. blender -b -P boar.py -- <out.glb> [preview folder]"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

SIDES = (("_L", 1), ("_R", -1))
reset()
hide = material("boar_hide", "95664F")
belly = material("boar_belly", "C79B7A")
mane = material("boar_mane", "54394A")
snout = material("boar_snout", "D49A85")
tusk = material("boar_tusk", "F7EBCB")
hoof = material("boar_hoof", "2F2530")
eye = material("boar_eye", "FFB23E")
dark = material("boar_dark", "2A1A22")

bones = {
    "hips": (None, (0, 0.50, 0.80), (0, 0.15, 0.84)),
    "chest": ("hips", (0, 0.15, 0.84), (0, -0.40, 0.88)),
    "neck": ("chest", (0, -0.40, 0.90), (0, -0.62, 0.86)),
    "head": ("neck", (0, -0.62, 0.86), (0, -1.10, 0.66)),
    "jaw": ("head", (0, -0.72, 0.66), (0, -1.06, 0.56)),
    "tail": ("hips", (0, 0.80, 0.90), (0, 0.98, 0.72)),
}
FRONT, BACK = (Vector((0.20, -0.30, 0.66)), Vector((0.205, -0.27, 0.36)), Vector((0.205, -0.30, 0.09))), (Vector((0.18, 0.56, 0.68)), Vector((0.185, 0.50, 0.38)), Vector((0.185, 0.60, 0.09)))
for n, s in SIDES:
    m = lambda v: Vector((v.x * s, v.y, v.z))
    bones["ear" + n] = ("head", (0.13 * s, -0.66, 1.00), (0.21 * s, -0.63, 1.13))
    for name, (a, b, c), parent in (("fore", FRONT, "chest"), ("hind", BACK, "hips")):
        bones[name + n] = (parent, m(a), m(b))
        bones[name + "shin" + n] = (name + n, m(b), m(c))
rig = make_rig("boar", bones)
SPINE = chain([("hips", (0, 0.5, 0.8)), ("chest", (0, 0.15, 0.84)), ("neck", (0, -0.42, 0.9)), ("head", (0, -0.62, 0.86))], 0.10)

# ---- body: rings from tail to snout ---------------------------------------------------
BODY = [  # y: (center height, half width, up, down)
    (0.86, (0.86, 0.05, 0.05, 0.06)), (0.78, (0.83, 0.17, 0.17, 0.19)), (0.60, (0.82, 0.25, 0.25, 0.26)), (0.30, (0.83, 0.29, 0.29, 0.30)), (0.00, (0.86, 0.31, 0.35, 0.33)),
    (-0.25, (0.89, 0.32, 0.41, 0.34)), (-0.45, (0.89, 0.29, 0.37, 0.31)), (-0.60, (0.87, 0.24, 0.28, 0.26)), (-0.72, (0.83, 0.20, 0.21, 0.21)), (-0.84, (0.77, 0.145, 0.15, 0.15)), (-0.96, (0.71, 0.105, 0.105, 0.105)), (-1.08, (0.675, 0.09, 0.09, 0.085)), (-1.12, (0.67, 0.085, 0.085, 0.08))]
UP = sorted((y, v) for y, v in BODY)


def skin_at(y, deg, lift=0.0):
    """A point on the hide. 0 degrees is the spine, 90 the left side."""
    cz, w, u, d = curve(UP, y)
    a = math.radians(deg)
    return Vector(((w + lift) * math.sin(a), y, cz + ((u if math.cos(a) > 0 else d) + lift) * math.cos(a)))


body = Mesh("boar_body")
rings = [[skin_at(lerp(0.86, -1.12, i / 44), 360 * j / 28) for j in range(28)] for i in range(45)]
body.loft(rings, hide, SPINE)
low = [[skin_at(lerp(0.70, -0.70, i / 24), lerp(118, 242, j / 12), 0.004) for j in range(13)] for i in range(25)]
body.loft(low, belly, SPINE, (False, False), closed=False)
HEAD = {"head": 1}
body.tube([(0, -1.10, 0.672), (0, -1.135, 0.668), (0, -1.15, 0.666)], [(0.088, 0.086), (0.100, 0.090), (0.080, 0.070)], snout, HEAD, 20, up=(0, 0, 1), power=2.4, steps=6)
for s in (1, -1):
    body.tube([(0.034 * s, -1.140, 0.672), (0.034 * s, -1.156, 0.670)], [(0.014, 0.024), (0.012, 0.021)], dark, HEAD, 10, up=(0, 0, 1))
    body.tube([(0.060 * s, -0.95, 0.625), (0.125 * s, -1.02, 0.625), (0.158 * s, -1.08, 0.70), (0.150 * s, -1.11, 0.80), (0.128 * s, -1.10, 0.88)], [0.030, 0.034, 0.029, 0.019, 0.002], tusk, HEAD, 12, steps=14)
    # a fierce flat eye under a heavy brow
    p, q = skin_at(-0.79, 62 * s, 0.004), skin_at(-0.80, 62 * s, 0.03)
    out = (q - p).normalized()
    fwd = Vector((0, -1, -0.45)).normalized()
    upv = -out.cross(fwd).normalized() * s
    pts = [p + fwd * x + upv * z for x, z in ((-0.045, 0.012), (-0.02, 0.020), (0.02, 0.008), (0.045, -0.010), (0.02, -0.018), (-0.02, -0.012))]
    body.loft([[c - out * 0.02 for c in pts], [c + out * 0.006 for c in pts]], eye, HEAD)
    iris = [p + fwd * (0.008 * math.cos(a) + 0.006) + upv * 0.014 * math.sin(a) for a in (TAU * i / 10 for i in range(10))]
    body.loft([iris, [c + out * 0.010 for c in iris]], dark, HEAD)
    body.tube([p - fwd * 0.07 + upv * 0.036 + out * 0.004, p + upv * 0.032 + out * 0.016, p + fwd * 0.065 + upv * 0.002 + out * 0.008], [0.013, 0.021, 0.008], mane, HEAD, 8, up=tuple(out), steps=8)
    n = "_L" if s > 0 else "_R"
    body.tube([(0.115 * s, -0.655, 1.00), (0.165 * s, -0.655, 1.07), (0.215 * s, -0.63, 1.13), (0.245 * s, -0.60, 1.18)], [(0.045, 0.020), (0.062, 0.018), (0.042, 0.013), (0.003, 0.003)], hide, chain([("head", (0.1 * s, -0.66, 0.98)), ("ear" + n, (0.13 * s, -0.66, 1.02))], 0.02), 12, steps=10)
    body.tube([(0.150 * s, -0.672, 1.05), (0.180 * s, -0.670, 1.09), (0.218 * s, -0.645, 1.135)], [(0.026, 0.006), (0.036, 0.006), (0.010, 0.004)], snout, {"ear" + n: 1}, 10, steps=6)
JAW = {"jaw": 1}
body.tube([(0, -0.70, 0.64), (0, -0.85, 0.615), (0, -1.00, 0.585), (0, -1.07, 0.580)], [(0.12, 0.05), (0.095, 0.045), (0.072, 0.034), (0.035, 0.020)], belly, JAW, 14, up=(0, 0, 1), steps=10)

for n, s in SIDES:
    m = lambda v: Vector((v.x * s, v.y, v.z))
    for name, (a, b, c), parent, top in (("fore", FRONT, "chest", (0.12, 0.19)), ("hind", BACK, "hips", (0.12, 0.21))):
        w = chain([(parent, m(a + Vector((0, 0, 0.16)))), (name + n, m(a)), (name + "shin" + n, m(b))], 0.05)
        body.tube([m(a + Vector((-0.02, 0, 0.16))), m(a), m(lerp(a, b, 0.55)), m(b), m(lerp(b, c, 0.6)), m(c)], [(0.09, 0.15), top, (0.095, 0.125), (0.068, 0.078), (0.056, 0.060), (0.064, 0.070)], hide, w, 16, steps=18)
        sh = {name + "shin" + n: 1}
        body.tube([m(c + Vector((0, 0, 0.03))), m(c + Vector((0, -0.012, -0.02))), m(c + Vector((0, -0.03, -0.09)))], [(0.062, 0.068), (0.072, 0.080), (0.080, 0.100)], hoof, sh, 14, steps=6)
body.tube([(0, 0.82, 0.90), (0, 0.92, 0.86), (0, 0.97, 0.76), (0, 0.96, 0.68)], [0.026, 0.017, 0.015, 0.014], hide, {"tail": 1}, 10, steps=10)
body.tube([(0, 0.96, 0.71), (0, 0.975, 0.64), (0, 0.95, 0.54)], [0.018, 0.036, 0.002], mane, {"tail": 1}, 10, steps=8)

# ---- bristles: big swept tufts along the spine, smaller ones down the shoulders --------------
hairs = Mesh("boar_mane")
for deg, y0, y1, count, size in ((0, -0.72, 0.55, 13, 1.0), (24, -0.66, 0.30, 10, 0.85), (-24, -0.66, 0.30, 10, 0.85), (50, -0.56, -0.02, 6, 0.72), (-50, -0.56, -0.02, 6, 0.72)):
    for i in range(count):
        t = i / (count - 1)
        y = lerp(y0, y1, t)
        big = size * (0.35 + 0.65 * math.sin(math.pi * min(t * 0.85 + 0.22, 1)))
        p, q = skin_at(y, deg, -0.03), skin_at(y, deg, 0.10)
        out = (q - p).normalized()
        jag = 1 + 0.14 * math.sin(i * 2.7 + deg)
        hairs.tube([p, p + out * 0.09 * big + Vector((0, 0.05 * big, 0)), p + out * 0.17 * big * jag + Vector((0, 0.15 * big, 0)), p + out * 0.20 * big * jag + Vector((0, 0.29 * big, -0.01))],
                   [(0.050 * big, 0.085 * big), (0.052 * big, 0.080 * big), (0.032 * big, 0.050 * big), (0.002, 0.002)], mane, SPINE, 8, up=(0, -1, 0), steps=8)
for s in (1, -1):   # cheek tufts
    for i in range(3):
        p = skin_at(-0.66 + 0.05 * i, (112 + 16 * i) * s, -0.02)
        hairs.tube([p, p + Vector((0.05 * s, 0.05, -0.03)), p + Vector((0.075 * s, 0.14, -0.08))], [0.034, 0.028, 0.002], mane, {"neck": 0.5, "head": 0.5}, 8, steps=6)


# ---- clips ----------------------------------------------------------------------------------
def legs(fl, fr, hl, hr):
    """Each leg: (swing, shin)."""
    out = {}
    for n, (a, b) in (("fore_L", fl), ("fore_R", fr), ("hind_L", hl), ("hind_R", hr)):
        out[n], out[n.replace("_", "shin_")] = (a, 0, 0), (b, 0, 0)
    return out


make_clip(rig, "idle", 2.6, [(0, {}), (0.3, {"chest": (1.5, 0, 0), "head": (5, 0, 5), "ear_L": (0, 0, 14), "tail": (0, 0, 24)}, (0, 0, -0.012)), (0.42, {"head": (7, 0, 5), "ear_L": (0, 0, -8), "tail": (0, 0, -18)}, (0, 0, -0.014)), (0.7, {"head": (3, 0, -5), "ear_R": (0, 0, -14), "tail": (0, 0, 14)}, (0, 0, -0.004))], loop=True)
make_clip(rig, "graze", 3.0, [(0, {"neck": (24, 0, 0), "head": (28, 0, 0), "chest": (6, 0, 0), "jaw": (0, 0, 0)}), (0.25, {"neck": (26, 0, 6), "head": (32, 0, 5), "chest": (6, 0, 0), "jaw": (12, 0, 0), "tail": (0, 0, 20)}), (0.5, {"neck": (23, 0, 0), "head": (26, 0, -4), "chest": (6, 0, 0)}), (0.75, {"neck": (26, 0, -6), "head": (33, 0, -5), "chest": (6, 0, 0), "jaw": (12, 0, 0), "tail": (0, 0, -20)})], loop=True)
A, B = 20, 34
make_clip(rig, "walk", 0.95, [(0, {**legs((-A, 6), (A, 10), (A, 6), (-A, 4)), "head": (2, 0, 2), "hips": (0, 2, 0)}, (0, 0, -0.01)), (0.25, {**legs((0, 0), (-2, B), (-2, B), (0, 0)), "head": (6, 0, 0)}, (0, 0, 0.012)),
                              (0.5, {**legs((A, 10), (-A, 6), (-A, 4), (A, 6)), "head": (2, 0, -2), "hips": (0, -2, 0)}, (0, 0, -0.01)), (0.75, {**legs((-2, B), (0, 0), (0, 0), (-2, B)), "head": (6, 0, 0)}, (0, 0, 0.012))], loop=True)
make_clip(rig, "charge", 0.42, [(0, {**legs((-52, 10), (-42, 16), (44, 10), (52, 14)), "hips": (-5, 0, 0), "neck": (14, 0, 0), "head": (16, 0, 0), "ear_L": (-30, 0, 0), "ear_R": (-30, 0, 0), "tail": (50, 0, 0)}, (0, 0, 0.05)),
                                (0.25, {**legs((0, 0), (8, 0), (-6, 56), (4, 60)), "hips": (3, 0, 0), "neck": (18, 0, 0), "head": (14, 0, 0), "ear_L": (-24, 0, 0), "ear_R": (-24, 0, 0), "tail": (40, 0, 0)}, (0, 0, -0.03)),
                                (0.5, {**legs((40, 34), (46, 44), (-48, 24), (-40, 20)), "hips": (7, 0, 0), "chest": (-6, 0, 0), "neck": (16, 0, 0), "head": (12, 0, 0), "ear_L": (-30, 0, 0), "ear_R": (-30, 0, 0), "tail": (55, 0, 0)}, (0, 0, 0.02)),
                                (0.75, {**legs((-14, 70), (-6, 66), (0, 6), (6, 4)), "hips": (-4, 0, 0), "neck": (12, 0, 0), "head": (14, 0, 0), "ear_L": (-24, 0, 0), "ear_R": (-24, 0, 0), "tail": (44, 0, 0)}, (0, 0, 0.0))], loop=True)
COIL = {"hips": (-3, 0, 0), "chest": (6, 0, 0), "neck": (22, 0, 8), "head": (26, 0, 10), "ear_L": (-34, 0, 0), "ear_R": (-34, 0, 0), "tail": (44, 0, 0), **legs((-16, 34), (-22, 46), (-24, 34), (-24, 34))}
make_clip(rig, "windup", 0.7, [(0, {}), (0.45, {**COIL}, (0, 0.14, -0.10)), (0.7, {**COIL, **legs((-16, 34), (-46, 70), (-24, 34), (-24, 34))}, (0, 0.17, -0.11)), (1, COIL, (0, 0.18, -0.12))])
make_clip(rig, "gore", 0.6, [(0, COIL, (0, 0.18, -0.12)), (0.18, {"hips": (4, 0, 0), "neck": (12, 0, 0), "head": (10, 0, 0), "ear_L": (-34, 0, 0), "ear_R": (-34, 0, 0), **legs((-36, 6), (-30, 8), (40, 4), (36, 6)), "tail": (50, 0, 0)}, (0, -0.30, -0.02)),
                             (0.36, {"hips": (-8, 0, 0), "chest": (-10, 0, 0), "neck": (-26, 0, -8), "head": (-30, 0, -12), "jaw": (16, 0, 0), **legs((-10, 30), (-4, 36), (30, 6), (28, 8)), "tail": (20, 0, 0)}, (0, -0.36, 0.05)), (1, {})])
make_clip(rig, "hurt", 0.35, [(0, {}), (0.3, {"hips": (0, 0, 6), "chest": (-4, 0, -8), "neck": (-10, 0, -12), "head": (-12, 0, -16), "jaw": (18, 0, 0), "ear_L": (-30, 0, 0), "ear_R": (-30, 0, 0)}, (0, 0.08, -0.03)), (1, {})])
DAZED = {"hips": (4, 5, 0), "chest": (4, 0, 0), "neck": (16, 0, 0), "head": (12, 10, 0), "jaw": (14, 0, 0), "ear_L": (20, 0, 0), "ear_R": (20, 0, 0), **legs((-24, 34), (18, 22), (-16, 24), (14, 16))}
make_clip(rig, "stagger", 1.2, [(0, {"neck": (-26, 0, 10), "head": (-34, 0, 14), "chest": (-10, 0, 0), "jaw": (22, 0, 0)}, (0, 0.20, 0.02)), (0.22, DAZED, (0.03, 0.26, -0.10)), (0.45, {**DAZED, "head": (12, -12, 12), "hips": (4, -5, 0)}, (-0.03, 0.26, -0.09)), (0.7, {**DAZED, "head": (12, 12, -10)}, (0.03, 0.24, -0.10)), (1, {})])
DEAD = {"hips": (0, 84, 0), "neck": (10, 0, 0), "head": (6, 0, -8), "jaw": (12, 0, 0), "tail": (-20, 0, 0), **legs((-22, 30), (14, 24), (-10, 26), (20, 20))}
make_clip(rig, "down", 0.9, [(0, {}), (0.25, {"hips": (0, -8, 0), "head": (-18, 0, 0), "jaw": (20, 0, 0), **legs((-14, 40), (-10, 46), (0, 10), (0, 10))}, (0, 0, -0.10)), (0.7, DEAD, (0.10, 0, -0.50)), (0.82, {**DEAD, "hips": (0, 80, 0)}, (0.10, 0, -0.46)), (1, DEAD, (0.10, 0, -0.50))])

body.build(rig)
hairs.build(rig)
out = args()
if len(out) > 1:
    look = dict(target=(0, 0, 0.7), distance=5.0, lens=55, size=(1000, 750))
    shot(os.path.join(out[1], "boar-front.png"), clip="idle", yaw=38, **look)
    shot(os.path.join(out[1], "boar-side.png"), clip="idle", yaw=88, height=0.05, target=(0, 0, 0.7), distance=5.0, lens=55, size=(1000, 750))
    sheet(os.path.join(out[1], "boar-moves.png"), [("graze", 0.7), ("walk", 0.24), ("charge", 0), ("charge", 0.21), ("windup", 0.5), ("windup", 0.7), ("gore", 0.11), ("gore", 0.22), ("hurt", 0.1), ("stagger", 0.3), ("down", 0.23), ("down", 0.9)], 4, size=(420, 320), yaw=50, target=(0, 0, 0.65), distance=5.6, lens=55)
if out:
    for o in list(bpy.data.objects):
        if o.type == "CAMERA":
            bpy.data.objects.remove(o)
    export(out[0])
