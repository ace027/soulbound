"""The slice's Human: a young traveler of the Sunfields. blender -b -P human.py -- <out.glb> [preview folder]"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from head import HEAD, SIDES, Hair, Head, Look, wild_mane

reset()

black = material("cloth_black", "454250")
jacket = material("cloth_jacket", "4B4959")
charcoal = material("cloth_charcoal", "625F6E")
red = material("cloth_red", "DC3540")
pale = material("cloth_pale", "EFE6DC")
leather = material("leather_black", "46404C")
silver = material("metal_silver", "D3D8E4")
gold = material("metal_gold", "F0C765")
steel = material("metal_steel", "D5E0EA")
crystal = material("soul_light", "9FF0FF")

# ---- skeleton ------------------------------------------------------------------

ARM = Vector((math.sin(math.radians(22)), 0, -math.cos(math.radians(22))))
REST.update(arm_L=turn(ry=-18), arm_R=turn(ry=18))   # poses are written for arms held 40 degrees out
STRIDE["hips"] = 1.11
SHOULDER, UPPER, FORE = Vector((0.166, 0.005, 1.462)), 0.272, 0.248
ELBOW = SHOULDER + ARM * UPPER
WRIST = ELBOW + ARM * FORE
HIP, KNEE, ANKLE = Vector((0.086, 0, 0.995)), Vector((0.094, -0.006, 0.535)), Vector((0.098, 0.008, 0.088))


def side(v, s):
    return Vector((v.x * s, v.y, v.z))


bones = {
    "hips": (None, (0, 0, 1.02), (0, 0, 1.12)),
    "spine": ("hips", (0, 0, 1.12), (0, 0, 1.26)),
    "chest": ("spine", (0, 0, 1.26), (0, 0, 1.50)),
    "neck": ("chest", (0, 0.010, 1.50), (0, 0.006, 1.585)),
    "head": ("neck", (0, 0.006, 1.585), (0, 0.006, 1.83)),
    "tail": ("head", (0, 0.085, 1.605), (0, 0.130, 1.47)),   # the long hair at the neck
}
for n, s in SIDES:
    bones["shoulder" + n] = ("chest", (0.03 * s, 0, 1.475), side(SHOULDER, s))
    bones["arm" + n] = ("shoulder" + n, side(SHOULDER, s), side(ELBOW, s))
    bones["forearm" + n] = ("arm" + n, side(ELBOW, s), side(WRIST, s))
    bones["hand" + n] = ("forearm" + n, side(WRIST, s), side(WRIST + ARM * 0.09, s))
    bones["leg" + n] = ("hips", side(HIP, s), side(KNEE, s))
    bones["shin" + n] = ("leg" + n, side(KNEE, s), side(ANKLE, s))
    bones["foot" + n] = ("shin" + n, side(ANKLE, s), side(ANKLE + Vector((0, -0.14, -0.05)), s))
rig = make_rig("human", bones)

SPINE = chain([("hips", (0, 0, 0.99)), ("spine", (0, 0, 1.12)), ("chest", (0, 0, 1.26)), ("neck", (0, 0, 1.515)), ("head", (0, 0, 1.585))], 0.035)


def arm_weights(s):
    n = "_L" if s > 0 else "_R"
    return chain([("shoulder" + n, side(SHOULDER - ARM * 0.08, s)), ("arm" + n, side(SHOULDER, s)), ("forearm" + n, side(ELBOW, s)), ("hand" + n, side(WRIST, s))], 0.034)


def leg_weights(s):
    n = "_L" if s > 0 else "_R"
    return chain([("hips", side(HIP + Vector((0, 0, 0.1)), s)), ("leg" + n, side(HIP, s)), ("shin" + n, side(KNEE, s))], 0.05)


# ---- head and hair ---------------------------------------------------------------

look = Look()
base = Head(look)
head, face, locks, body = Mesh("body"), Mesh("face"), Mesh("hair"), Mesh("clothes")
base.skull(head)
closed = {i: base.moved(p) for i, p in base.features(face).items()}
wild_mane(Hair(locks, base.hair), base.streak, chain([("head", (0, 0.04, 1.51)), ("tail", (0, 0.07, 1.455))], 0.03))
for m in (head, face, locks):
    m.verts = [base.moved(v) for v in m.verts]
# The neck is always a little in the head's shade.
head.tube([(0, 0.016, 1.47), (0, 0.014, 1.52), (0, 0.012, 1.58), (0, 0.016, 1.625)], [(0.058, 0.054), (0.047, 0.047), (0.046, 0.049), (0.050, 0.054)], base.skin, SPINE, 28, steps=16, color=lambda v: (0.92, 0.76, 0.76))
ear = base.moved(Vector((0.0935, 0.012, base.z(0.38) - 0.031)))   # one long earring on the left, a ring on the right
body.tube([ear + Vector((0.002, 0, 0.004)), ear + Vector((0.003, 0, -0.004))], [0.0036, 0.0036], silver, HEAD, 8, up=(1, 0, 0))
body.cord([ear + Vector((0.003, 0, 0.0)), ear + Vector((0.004, 0.001, -0.018))], 0.0011, silver, HEAD, 5)
body.tube([ear + Vector((0.004, 0.001, -0.014)), ear + Vector((0.004, 0.001, -0.021)), ear + Vector((0.004, 0.001, -0.029))], [0.0012, 0.0058, 0.0012], silver, HEAD, 6, up=(1, 0, 0))
body.tube([ear + Vector((0.004, 0.001, -0.030)), ear + Vector((0.004, 0.001, -0.042)), ear + Vector((0.004, 0.001, -0.066))], [0.0016, 0.0048, 0.0006], red, HEAD, 8, up=(1, 0, 0), steps=6)
for s, dz in ((-1, 0.0), (-1, 0.040), (1, 0.040)):
    c = side(ear, s) + Vector((0.004 * s, 0.006 if dz else 0, dz))
    body.cord([c + Vector((0, math.cos(TAU * j / 12) * 0.0052, math.sin(TAU * j / 12) * 0.0062)) for j in range(12)], 0.0012, silver, HEAD, 5, True)

# ---- body and clothes ------------------------------------------------------------


def fade(top, bottom, dark=(0.80, 0.76, 0.84)):
    """Cloth that deepens toward its lower edge."""
    def at(v):
        k = min(max((top - v.z) / (top - bottom), 0), 1) ** 1.5
        return tuple(lerp(1, c, k) for c in dark)
    return at


def dense(rows, steps=18):
    pts = [(r[0], r[1:]) for r in sorted(rows)]
    return [(z, *curve(pts, z)) for z in (lerp(pts[0][0], pts[-1][0], i / steps) for i in range(steps + 1))]


TORSO = [(0.945, 0.094, 0.074, 0.090, 0), (0.985, 0.120, 0.083, 0.103, 0), (1.04, 0.121, 0.081, 0.099, 0), (1.10, 0.109, 0.077, 0.084, 0), (1.16, 0.104, 0.076, 0.077, 0), (1.24, 0.117, 0.087, 0.083, 0),
         (1.33, 0.136, 0.099, 0.093, 0), (1.41, 0.146, 0.099, 0.100, 0), (1.455, 0.140, 0.085, 0.095, 0.003), (1.492, 0.104, 0.066, 0.078, 0.007), (1.518, 0.066, 0.058, 0.063, 0.011), (1.545, 0.056, 0.055, 0.058, 0.013), (1.578, 0.055, 0.056, 0.058, 0.013), (1.582, 0.049, 0.050, 0.052, 0.013)]
folds = lambda v: (0.80, 0.76, 0.84) if 1.542 < v.z < 1.552 else (1, 1, 1)
rows = dense(TORSO, 60)
for some, mat, ends in (([r for r in rows if r[0] > 1.075], black, (False, False)), ([r for r in rows if r[0] < 1.095], charcoal, (True, False))):
    body.loft([ring((0, cy, z), w, f, b, 2.3, 40) for z, w, f, b, cy in some], mat, SPINE, ends, color=folds)


def around(deg, z, rows, grow=0.0):
    """A point on a body-shaped shell. Rows, lowest first: (height, (half width, front, back))."""
    w, f, b = curve(rows, z)
    a = math.radians(deg)
    x, y = sq(math.sin(a), 2.3), sq(math.cos(a), 2.3)
    return Vector(((w + grow) * x, -((f if y > 0 else b) + grow) * y, z))


def front(x, z, rows, grow=0.0):
    """The point on the front of a shell straight ahead of x."""
    w, f, _ = curve(rows, z)
    return Vector((x, -(f + grow) * max(1 - (abs(x) / (w + grow)) ** 2.3, 0) ** (1 / 2.3), z))


def shell(grow=0.0):
    return [(r[0], (r[1] + grow, r[2] + grow, r[3] + grow)) for r in sorted(TORSO)]


def cut(rows, z0, z1, deg0, deg1, n=24, m=14, bottom=None):
    """A piece of cloth on a shell from height z0 down to z1, between two edges given as functions of the share of the way down."""
    grid = []
    for i in range(m + 1):
        k, row = i / m, []
        for j in range(n + 1):
            u = j / n
            row.append(around(lerp(deg0(k), deg1(k), u), lerp(z0, z1 - (bottom(u) if bottom else 0), k), rows))
        grid.append(row)
    return grid


def trim(points, mat, weights, r=0.0030, closed=False):
    body.cord(points, r, mat, weights, 6, closed)


def out(p, d):
    return p + Vector((p.x, p.y, 0)).normalized() * d


# A red vest, square at the neck, with the broken wheel and a soul at its center.
VEST = shell(0.007)
vest = cut(VEST, 1.392, 1.10, lambda k: -78, lambda k: 78, 40, 20)
vest = [[out(p, 0.010 * math.sin(math.pi * min(max((1.20 - p.z) / 0.10, 0), 1))) for p in r] for r in vest]   # bloused over the belt
body.sheet(vest, 0.005, red, SPINE, black, red, fade(1.38, 1.08, (0.78, 0.62, 0.68)))
trim(vest[0], pale, SPINE, 0.0032)
trim([out(p, 0.0005) for p in vest[1]], jacket, SPINE, 0.0024)
wheel = lambda a, r, z=1.285: front(math.sin(math.radians(a)) * r, z + math.cos(math.radians(a)) * r, VEST, 0.0015)
for a0, a1 in ((22, 158), (202, 338)):
    trim([wheel(lerp(a0, a1, i / 20), 0.042) for i in range(21)], pale, SPINE, 0.0036)
    trim([wheel(lerp(a0 + 14, a1 - 14, i / 14), 0.031) for i in range(15)], pale, SPINE, 0.0018)
for a in (55, 125, 235, 305):
    trim([wheel(a, r) for r in (0.046, 0.054, 0.062)], pale, SPINE, 0.0026)
c = wheel(0, 0)
body.tube([c + Vector((0, 0.002, 0)), c + Vector((0, -0.003, 0)), c + Vector((0, -0.005, 0))], [(0.012, 0.020), (0.012, 0.020), (0.007, 0.012)], pale, SPINE, 4, up=(0, 0, 1))
for s in (1, -1):   # rays that rise to the shoulders and fall to a point
    trim([front(s * x, z, VEST, 0.0015) for x, z in ((0.018, 1.338), (0.040, 1.360), (0.074, 1.380))], pale, SPINE, 0.0026)
    trim([front(s * x, z, VEST, 0.0015) for x, z in ((0.040, 1.228), (0.020, 1.208), (0.0, 1.188))], pale, SPINE, 0.0026)

# A chain with a soul crystal.
links = [front(0.066 * math.sin(math.radians(a)) * 1.0, 1.500 - 0.072 * math.cos(math.radians(a)) ** 1.0, shell(0.0045)) for a in [lerp(-82, 82, i / 22) for i in range(23)]]
for i, p in enumerate(links[1:-1], 1):
    along = (links[i + 1] - links[i - 1]).normalized()
    face_out = Vector((p.x, p.y, 0)).normalized()
    other = face_out if i % 2 else along.cross(face_out)
    body.cord([p + along * 0.0068 * math.cos(TAU * j / 10) + other * 0.0036 * math.sin(TAU * j / 10) for j in range(10)], 0.0015, silver, SPINE, 5, True)
p = links[11] + Vector((0, -0.004, -0.016))
body.tube([p + Vector((0, 0.003, 0)), p + Vector((0, -0.002, 0)), p + Vector((0, -0.003, 0))], [(0.0115, 0.0165), (0.0115, 0.0165), (0.009, 0.013)], silver, SPINE, 4, up=(0, 0, 1))
body.tube([p + Vector((0, -0.002, 0)), p + Vector((0, -0.007, 0))], [(0.0078, 0.0115), (0.003, 0.005)], crystal, SPINE, 4, up=(0, 0, 1))

# The coat: open in front, black outside, red within, a patterned band down each edge.
COAT = [(z, (w + g + 0.004, f + g, b + g)) for z, (w, f, b) in shell() for g in [curve([(1.0, 0.030), (1.16, 0.034), (1.35, 0.024), (1.47, 0.019), (1.52, 0.017)], z)]]
gap = lambda k: curve([(0, 30), (0.25, 31), (0.6, 36), (1, 47)], k)
coat = cut(COAT, 1.500, 1.075, gap, lambda k: 360 - gap(k), 72, 24)
body.sheet(coat, 0.008, jacket, SPINE, red, red, fade(1.45, 1.05, (0.82, 0.80, 0.88)))
for s in (1, -1):
    way = (lambda d: d) if s > 0 else (lambda d: 360 - d)
    band = cut([(z, (w + 0.0035, f + 0.0035, b + 0.0035)) for z, (w, f, b) in COAT], 1.490, 1.077, lambda k: way(gap(k) + 0.5), lambda k: way(gap(k) + 17 - 3 * k), 6, 24)
    body.sheet(band, 0.003, pale, SPINE)
    edges = [[r[0] for r in band], [r[-1] for r in band]]
    trim(edges[0], red, SPINE, 0.0040)
    trim(edges[1], silver, SPINE, 0.0024)
    zig = [out(lerp(band[i][1], band[i][5], 0.0 if (i // 2) % 2 else 1.0), 0.001) for i in range(0, 25, 2)]
    zag = [out(lerp(band[i][5], band[i][1], 0.0 if (i // 2) % 2 else 1.0), 0.001) for i in range(0, 25, 2)]
    for line in (zig, zag):
        trim(line, charcoal, SPINE, 0.0013)
    # a cord and tassel on the chest
    knot = out(around(way(56), 1.372, COAT), 0.004)
    trim([out(around(way(d), 1.372 + 0.002 * math.sin(d), COAT), 0.004) for d in range(44, 66, 3)], silver, SPINE, 0.0024)
    body.tube([knot + Vector((0, 0, -0.002)), knot + Vector((0, -0.002, -0.014)), knot + Vector((0, -0.003, -0.020)), knot + Vector((0, -0.003, -0.056))], [0.003, 0.0062, 0.0045, 0.0085], red, {"chest": 1}, 10, up=(1, 0, 0), steps=9)

# The hood lies in a thick roll around the neck and spills down the back.
roll, size = [], []
for i in range(33):
    d = lerp(-1, 1, i / 32)
    a, e = math.radians(180 - d * 158), abs(d)
    roll.append(Vector((math.sin(a) * lerp(0.108, 0.094, e ** 4), 0.012 - math.cos(a) * (0.092 if abs(a - math.pi) < math.pi / 2 else 0.084), curve([(0, 1.494), (0.45, 1.510), (0.75, 1.498), (1, 1.430)], e))))
    size.append((curve([(0, 0.036), (0.5, 0.032), (0.8, 0.026), (1, 0.006)], e), curve([(0, 0.038), (0.5, 0.032), (0.8, 0.028), (1, 0.010)], e)))
body.tube(roll, size, red, SPINE, 16, up=(0, 0, 1), power=2.3, color=lambda v: (0.72, 0.56, 0.62) if math.hypot(v.x, v.y - 0.012) < 0.082 else (1, 1, 1))
body.tube([(0, 0.085, 1.516), (0, 0.122, 1.480), (0, 0.140, 1.425), (0, 0.136, 1.360), (0, 0.126, 1.325)], [(0.095, 0.020), (0.112, 0.034), (0.098, 0.036), (0.052, 0.026), (0.008, 0.008)], red, {"chest": 1}, 24, steps=16, color=fade(1.50, 1.33, (0.74, 0.60, 0.66)))
trim([Vector((0, 0.158 + 0.018 * math.sin(math.pi * i / 10), lerp(1.488, 1.352, i / 10))) for i in range(11)], jacket, {"chest": 1}, 0.0024)


def skirt(v):
    """Hangs from the hips. The front follows the nearer thigh, the long back only partly."""
    k = min(max((1.07 - v.z) / 0.20, 0), 1) * lerp(0.96, 0.62, min(max((v.y + 0.02) / 0.10, 0), 1))
    l = min(max(v.x / 0.08 + 0.5, 0), 1)
    return {"hips": 1 - k, "leg_L": k * l, "leg_R": k * (1 - l)}


SKIRT = [(0.30, (0.315, 0.200, 0.330)), (0.60, (0.258, 0.176, 0.262)), (0.85, (0.202, 0.146, 0.192)), (1.00, (0.166, 0.122, 0.146)), (1.12, (0.138, 0.110, 0.114))]


def tassel(p, weights, size=1.0):
    trim([p, p + Vector((0, 0, -0.020 * size))], red, weights, 0.0022)
    body.tube([p + Vector((0, 0, -0.016 * size)), p + Vector((0, 0, -0.026 * size)), p + Vector((0, 0, -0.034 * size)), p + Vector((0, 0, -0.082 * size))], [0.003, 0.0085 * size, 0.006 * size, 0.0125 * size], red, weights, 10, steps=9, color=fade(p.z, p.z - 0.09 * size, (0.70, 0.55, 0.60)))


for way in (lambda d: d, lambda d: 360 - d):   # two long tails
    tip = lambda u: 0.13 * (u / 0.45 if u < 0.45 else (1 - u) / 0.55)
    g = cut(SKIRT, 1.10, 0.475, lambda k: way(lerp(84, 92, k)), lambda k: way(lerp(179, 171, k)), 26, 26, tip)
    g = [[out(p, 0.010 * math.sin(j * 0.75) * (i / 26) ** 1.4) for j, p in enumerate(r)] for i, r in enumerate(g)]
    body.sheet(g, 0.007, jacket, skirt, red, red, fade(1.05, 0.40, (0.84, 0.80, 0.90)))
    trim([r[0] for r in g] + g[-1][1:-1] + [r[-1] for r in reversed(g)], red, skirt, 0.0036)
    band = [[out(lerp(p, q, k), 0.002) for p, q in zip(g[-4], g[-2])] for k in (0, 0.5, 1)]
    body.sheet(band, 0.003, pale, skirt)
    trim([out(band[0 if (j // 2) % 2 else 2][j], 0.001) for j in range(0, 27, 2)], charcoal, skirt, 0.0014)
    for j in (0, 12, 26):
        tassel(g[-1][j], skirt, 1.0)

# Belt, hanging strap and a silver chain at the hip.
BELT = shell(0.014)
body.loft([[around(360 * j / 48, z, BELT, g) for j in range(48)] for z, g in ((1.075, -0.004), (1.077, 0.001), (1.093, 0.002), (1.111, 0.001), (1.113, -0.004))], leather, SPINE, (False, False))
buckle = around(0, 1.094, BELT)
body.cord([buckle + Vector((x, -0.004, z)) for x, z in ((-0.020, -0.015), (0.020, -0.015), (0.020, 0.015), (-0.020, 0.015))], 0.0034, silver, SPINE, 6, True)
strap = [[around(d, z, [(z0, (w + 0.012 + g, f + 0.018 + g, b)) for z0, (w, f, b) in shell() for g in [0.02 * max(1.0 - z0, 0)]]) if z > 1.0 else around(d, 1.0, shell(), 0.018) + Vector((0, -0.012 * (1.0 - z), z - 1.0)) for d in (17, 22, 27)] for z in [lerp(1.085, 0.72, i / 16) for i in range(17)]]
body.sheet(strap, 0.004, leather, skirt, leather, leather)
for i in (6, 9, 12, 15):   # chevrons
    a, b, c = (out(strap[i][j], 0.001) for j in range(3))
    trim([a, b + Vector((0, 0, -0.014)), c], red, skirt, 0.0030)
trim([strap[-1][0], strap[-1][1] + Vector((0, 0, -0.018)), strap[-1][2]], silver, skirt, 0.0034)
drape = [around(lerp(-72, -14, i / 18), 1.075 - 0.060 * math.sin(math.pi * i / 18), shell(0.017)) for i in range(19)]
for i, p in enumerate(drape[:-1]):
    along, face_out = (drape[i + 1] - p).normalized(), Vector((p.x, p.y, 0)).normalized()
    other = face_out if i % 2 else along.cross(face_out)
    body.cord([p + along * 0.0072 * math.cos(TAU * j / 8) + other * 0.0042 * math.sin(TAU * j / 8) for j in range(8)], 0.0017, silver, {"hips": 1}, 5, True)

for n, s in SIDES:
    aw, lw = arm_weights(s), leg_weights(s)

    def a(d, off=(0, 0, 0)):
        return side(SHOULDER + ARM * d + Vector(off), s)

    t = side(ARM, s)
    e1 = Vector((0, -1, 0))
    e2 = t.cross(e1)

    def hoop(d, r, sides=24):
        return [a(d) + e1 * r * math.cos(TAU * j / sides) + e2 * r * math.sin(TAU * j / sides) for j in range(sides)]
    # A roomy sleeve, pushed up the forearm, over a red ribbed cuff.
    outer = [(-0.075, 0.020), (-0.050, 0.046), (-0.020, 0.0590), (0.03, 0.0640), (0.10, 0.0620), (0.17, 0.0610), (0.23, 0.0655), (0.285, 0.0700), (0.330, 0.0680), (0.362, 0.0560), (0.368, 0.0460)]
    rings = []
    for i in range(41):
        d = lerp(outer[0][0], outer[-1][0], i / 40)
        crease = 0.0032 * min(max((d - 0.13) / 0.08, 0), 1)
        rings.append([a(d) + (e1 * math.cos(b) + e2 * math.sin(b)) * (curve(outer, d) + crease * math.sin(d * 150 + 1.6 * math.sin(b + s))) for b in (TAU * j / 28 for j in range(28))])
    shade = lambda v: (1, 1, 1) if v.z > SHOULDER.z - 0.13 else (0.93, 0.91, 0.96) if math.sin(v.z * 170) > 0 else (0.80, 0.77, 0.86)
    body.loft(rings, jacket, aw, (True, False), color=shade)
    body.loft([hoop(0.120, 0.0615), hoop(0.121, 0.0645), hoop(0.139, 0.0640), hoop(0.140, 0.0610)], pale, aw, (False, False))
    for d in (0.119, 0.141):
        trim(hoop(d, 0.0635), red, aw, 0.0022, True)
    body.loft([[p for p in hoop(d, r + (0.0012 if i % 2 else -0.0006))] for i, (d, r) in enumerate([(lerp(0.350, 0.402, k / 10), lerp(0.0450, 0.0385, k / 10)) for k in range(11)] + [(0.403, 0.034)])], red, aw, (False, False))
    body.tube([a(0.36), a(0.40), a(0.46), a(0.51), a(0.526)], [(0.036, 0.034), (0.033, 0.031), (0.0265, 0.025), (0.0235, 0.0205), (0.022, 0.0185)], base.skin, aw, 18, steps=12)
    glove = leather if s < 0 else base.skin   # one glove, on the sword hand
    if s < 0:
        body.tube([a(0.462), a(0.470), a(0.505), a(0.528)], [0.0275, 0.0300, 0.0270, 0.0240], leather, aw, 18, steps=8)
        trim(hoop(0.470, 0.0300), red, aw, 0.0022, True)
    else:
        for d, r, m in ((0.478, 0.0268, red), (0.488, 0.0262, leather), (0.497, 0.0256, silver)):
            trim(hoop(d, r), m, aw, 0.0030, True)
    hand = {"hand" + n: 1}
    fwd, inn = Vector((0, -1, 0)), side(Vector((-ARM.z, 0, ARM.x)), s) * -1   # inn points at the thigh
    wrist = side(WRIST, s)
    arm = side(ARM, s)
    body.tube([wrist - arm * 0.012, wrist + arm * 0.012, wrist + arm * 0.045, wrist + arm * 0.080], [(0.0225, 0.019), (0.027, 0.0165), (0.036, 0.0170), (0.034, 0.0145)], glove, chain([("forearm" + n, wrist - arm * 0.03), ("hand" + n, wrist)], 0.012), 16, up=tuple(inn), power=2.5, steps=8)
    for i in range(4):   # curled as if around a grip
        k = wrist + arm * (0.078 - 0.003 * abs(i - 1.2)) + fwd * (0.0255 - 0.0170 * i)
        length = (0.98, 1.08, 1.02, 0.86)[i]
        body.tube([k - arm * 0.01, k + arm * 0.020 * length + inn * 0.006, k + arm * 0.030 * length + inn * 0.026, k + arm * 0.016 * length + inn * 0.040, k - arm * 0.002 + inn * 0.040], [0.0092, 0.0092, 0.0084, 0.0078, 0.0056], base.skin, hand, 10, up=tuple(fwd), steps=10)
    k = wrist + arm * 0.026 + fwd * 0.027
    body.tube([k, k + fwd * 0.017 + arm * 0.018 + inn * 0.010, k + fwd * 0.013 + arm * 0.038 + inn * 0.026, k + fwd * 0.002 + arm * 0.046 + inn * 0.038], [0.0112, 0.0104, 0.0090, 0.0062], base.skin, hand, 10, up=tuple(inn), steps=8)

    # Loose trousers, gathered over the boots.
    at = lambda x, y, z: side(Vector((x, y, z)), s)
    legs = [(1.050, (0.064, 0.004, 0.052, 0.080)), (0.960, (0.078, 0.004, 0.072, 0.092)), (0.840, (0.089, 0.000, 0.077, 0.088)), (0.680, (0.094, -0.004, 0.070, 0.077)), (0.535, (0.095, -0.006, 0.065, 0.069)), (0.400, (0.097, 0.006, 0.066, 0.072)),
            (0.280, (0.098, 0.012, 0.070, 0.076)), (0.215, (0.098, 0.010, 0.073, 0.078)), (0.180, (0.098, 0.008, 0.066, 0.070)), (0.158, (0.098, 0.008, 0.050, 0.054))]
    shin = chain([("hips", at(0.086, 0, 1.095)), ("leg" + n, side(HIP, s)), ("shin" + n, side(KNEE, s)), ("foot" + n, side(ANKLE, s))], 0.045)
    rings, up = [], sorted(legs)
    for i in range(61):
        z = lerp(1.050, 0.158, i / 60)
        x, y, w, d = curve(up, z)
        crease = 0.0050 * max(min((0.40 - z) / 0.12, 1), 0) + 0.0028 * math.exp(-((z - 0.535) / 0.05) ** 2) + 0.0020 * math.exp(-((z - 0.93) / 0.05) ** 2)
        rings.append([at(x, y, z) + Vector((math.cos(b) * w * s, -math.sin(b) * d, 0)) * (1 + crease / w * math.sin(z * 135 + 1.8 * math.sin(b + 0.6))) for b in (TAU * j / 28 for j in range(28))])
    gather = lambda v: (1, 1, 1) if v.z > 0.42 else (0.94, 0.92, 0.97) if math.sin(v.z * 135) > -0.2 else (0.78, 0.75, 0.84)
    body.loft(rings, charcoal, shin, (True, False), color=gather)
    trim([at(0.0, 0, 0) + Vector(((curve(up, z)[0] + curve(up, z)[2] + 0.0005) * s, 0, z)) for z in [lerp(0.95, 0.34, i / 24) for i in range(25)]], black, shin, 0.0022)
    # Black boots with a red tongue.
    body.tube([at(0.098, 0.008, 0.235), at(0.098, 0.008, 0.17), at(0.098, 0.008, 0.115), at(0.098, 0.004, 0.062)], [(0.049, 0.053), (0.045, 0.050), (0.041, 0.048), (0.042, 0.053)], leather, shin, 22, steps=10)
    foot = {"foot" + n: 1}
    toe = [at(0.098, 0.060, 0.056), at(0.098, 0.042, 0.066), at(0.098, 0.0, 0.074), at(0.100, -0.055, 0.058), at(0.102, -0.108, 0.044), at(0.103, -0.148, 0.036), at(0.103, -0.168, 0.032)]
    body.tube(toe, [(0.022, 0.028), (0.037, 0.044), (0.041, 0.050), (0.044, 0.040), (0.043, 0.029), (0.031, 0.020), (0.012, 0.010)], leather, foot, 20, up=(0, 0, 1), power=2.4, steps=20)
    body.sheet([[at(0.100 + x, y, z) for x in (-0.014, 0, 0.014)] for y, z in ((-0.047, 0.118), (-0.060, 0.106), (-0.078, 0.092), (-0.096, 0.080))], 0.005, red, foot)
    for i in range(4):   # laces
        y, z = lerp(-0.052, -0.092, i / 3), lerp(0.116, 0.086, i / 3)
        trim([at(0.100 - 0.022, y + 0.004, z - 0.004), at(0.100, y - 0.002, z + 0.004), at(0.100 + 0.022, y + 0.004, z - 0.004)], silver if i == 0 else black, foot, 0.0026)
    outline = [(0.0, -0.174), (0.028, -0.158), (0.046, -0.116), (0.046, -0.060), (0.039, -0.005), (0.039, 0.044), (0.022, 0.066), (-0.022, 0.066), (-0.039, 0.044), (-0.039, -0.005), (-0.046, -0.060), (-0.046, -0.116), (-0.028, -0.158)]
    lift = lambda y: 0.012 * min(max((y + 0.10) / -0.065, 0), 1)
    body.loft([[at(0.101 + x * g, y * g, z + lift(y)) for x, y in outline] for z, g in ((0.002, 0.94), (0.004, 1.0), (0.022, 1.0), (0.024, 0.94))], leather, foot, color=(lambda v: (0.62, 0.58, 0.64)))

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
sword.tube([(-0.0125, -0.034, 0), (0.0125, -0.034, 0)], [0.009, 0.009], red, ONE, 8, up=(0, 0, 1))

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
