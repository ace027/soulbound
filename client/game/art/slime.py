"""The Slime a player wakes as: a clear drop with a spark of soul inside. blender -b -P slime.py -- <slime.glb> [preview folder]

It has no limbs. It strikes and guards by stretching a part of its skin, which hangs on the bone the Human holds the sword with.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

out = args()
reset()
jelly, core, halo = material("slime_body", "35C9C2"), material("slime_core", "FFF0B8"), material("slime_halo", "FFC95C")
eye, iris, shine, line = material("slime_eye", "123A52"), material("slime_iris", "39D6D0"), material("slime_shine", "FFFFFF"), material("slime_line", "14566A")
bubble = material("slime_bubble", "D6FFF6")

# Height, radius, and how far the middle has swung back: a round drop with a curled tip.
SHAPE = [(0.0, (0.255, 0.0)), (0.018, (0.312, 0.0)), (0.055, (0.345, 0.0)), (0.12, (0.352, 0.0)), (0.19, (0.338, 0.0)), (0.26, (0.300, 0.0)), (0.33, (0.236, 0.004)), (0.39, (0.170, 0.014)),
         (0.45, (0.110, 0.026)), (0.51, (0.068, 0.046)), (0.565, (0.041, 0.076)), (0.605, (0.024, 0.116)), (0.625, (0.012, 0.150)), (0.630, (0.003, 0.176))]


def smooth(t):
    """The outline at a share of its length, as (height, radius, swing), through every point of SHAPE."""
    p = [Vector((z, r, y)) for z, (r, y) in SHAPE]
    x = t * (len(p) - 1)
    i = min(int(x), len(p) - 2)
    k, a, b, c, d = x - i, p[max(i - 1, 0)], p[i], p[i + 1], p[min(i + 2, len(p) - 1)]
    return 0.5 * (2 * b + (c - a) * k + (2 * a - 5 * b + 4 * c - d) * k * k + (3 * b - a - 3 * c + d) * k ** 3)


RINGS, SIDES = 64, 56
outline = [smooth(i / RINGS) for i in range(RINGS + 1)]
below = [p for p in outline if p.y > 0.1]   # where the face and the hand lie: one radius for each height


def skin(x, z, lift=0.0):
    """The point of the front that lies at x and z, pushed out a little."""
    for a, b in zip(below, below[1:]):
        if z <= b.x:
            k = max((z - a.x) / (b.x - a.x), 0)
            r, y, slope = lerp(a.y, b.y, k), lerp(a.z, b.z, k), (b.y - a.y) / (b.x - a.x)
            break
    p = Vector((x, y - math.sqrt(max(r * r - x * x, 0)), z))
    n = Vector((p.x, p.y - y, -slope * r)).normalized()
    return p + n * lift


HAND = skin(-0.23, 0.17)
bones = {"body": (None, (0, 0, 0), (0, 0, 0.2)), "top": ("body", (0, 0, 0.24), (0, 0.01, 0.40)), "tip": ("top", (0, 0.016, 0.40), (0, 0.05, 0.52)), "curl": ("tip", (0, 0.05, 0.52), (0, 0.17, 0.63)),
         "hand_R": ("body", tuple(HAND), tuple(HAND + Vector((-0.03, -0.06, 0)))), "heart": ("body", (0, 0, 0.20), (0, 0, 0.27))}
rig = make_rig("slime", bones)
spine = chain([("body", (0, 0, 0.0)), ("top", (0, 0, 0.24)), ("tip", (0, 0.016, 0.40)), ("curl", (0, 0.05, 0.52))], 0.07)


def held(v):
    k = min(max(((v - HAND).length - 0.105) / 0.125, 0), 1)
    foot = min(max((v.z - 0.02) / 0.11, 0), 1)   # the foot stays on the ground
    pull = (1 - k * k * (3 - 2 * k)) * foot * foot * (3 - 2 * foot)
    w = {b: x * (1 - pull) for b, x in spine(v).items()}
    if pull > 0.001:
        w["hand_R"] = pull
    return w


body = Mesh("jelly")
body.loft([[Vector((p.y * math.cos(TAU * j / SIDES), p.z - p.y * math.sin(TAU * j / SIDES), p.x)) for j in range(SIDES)] for p in outline], jelly, held, (False, True))   # open below, where it sits on the ground
body.build(rig)


def ball(m, c, r, mat, w, n=16, tall=1.0):
    m.loft([[Vector(c) + Vector((r * math.sin(math.pi * i / n) * math.cos(TAU * j / n), r * math.sin(math.pi * i / n) * math.sin(TAU * j / n), -r * tall * math.cos(math.pi * i / n))) for j in range(n)] for i in range(1, n)], mat, w)


# ---- the spark inside, and a few bubbles ------------------------------------------------------
heart = Mesh("heart")
C = Vector((0, 0.03, 0.215))
rays = []
for i, (r, z) in enumerate(((0.012, -0.095), (0.030, -0.035), (0.058, 0.0), (0.030, 0.035), (0.012, 0.095))):   # a four-pointed star
    rays.append([C + Vector((math.cos(TAU * j / 8) * r * (1.0 if j % 2 == 0 else 0.48), math.sin(TAU * j / 8) * r * (1.0 if j % 2 == 0 else 0.48), z)) for j in range(8)])
heart.loft(rays, core, {"heart": 1})
heart.build(rig)
bubbles = Mesh("bubbles")
for c, r in (((0.17, 0.06, 0.15), 0.020), ((0.13, 0.12, 0.27), 0.014), ((-0.14, 0.10, 0.24), 0.018), ((-0.19, 0.05, 0.12), 0.012), ((0.04, 0.05, 0.37), 0.013)):
    ball(bubbles, c, r, bubble, {"heart": 1}, 10)
bubbles.build(rig)

# ---- the face ---------------------------------------------------------------------------------
face = Mesh("face")
shut = {}   # where each point of an eye goes when it closes


def patch(cx, cz, w, h, mat, lift, lean=0.0, power=2.2, rings=5, n=28, blink=True, cut=None):
    """A flat shape laid on the skin. cut keeps only what is below that share of its height."""
    pts = []
    for i in range(rings + 1):
        for j in range(n):
            a, k = TAU * j / n, i / rings
            x, z = w * k * sq(math.cos(a), power), h * k * sq(math.sin(a), power)
            if cut is not None:
                z = min(z, cut * h - 0.25 * h * (x / w) ** 2)
            pts.append((cx + x + z * lean, cz + z))
    faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(rings) for j in range(n)]
    at = [skin(x, z, lift) for x, z in pts]
    base = face.add(at, faces, mat, lambda v: spine(v))
    if blink:
        for i, (x, z), p in zip(base, pts, at):
            side = (x - (0.108 if x > 0 else -0.108)) / 0.05
            shut[i] = skin(x, 0.196 - 0.012 * (1 - side * side) + (z - 0.21) * 0.07, lift) if mat is eye else skin(x, 0.19, -0.02)


EYE = 0.212
for s in (-1, 1):
    patch(s * 0.108, EYE, 0.046, 0.066, eye, 0.007, power=2.3)
    patch(s * 0.108, EYE - 0.012, 0.036, 0.046, iris, 0.0085, cut=0.15)
    patch(s * 0.108 + 0.013, EYE + 0.030, 0.017, 0.020, shine, 0.010, rings=3)
    patch(s * 0.108 - 0.016, EYE - 0.030, 0.008, 0.009, shine, 0.010, rings=3)
smile = [skin(0.030 * t, 0.158 - 0.012 * (1 - t * t), 0.003) for t in (i / 6 - 1 for i in range(13))]
face.cord(smile, lambda t: 0.0045 * (1 - 0.6 * abs(2 * t - 1)), line, lambda v: spine(v), 6)
front = face.build(rig)
front.shape_key_add(name="Basis")
blink = front.shape_key_add(name="blink")
for i, p in shut.items():
    blink.data[i].co = p

gleam = Mesh("gleam")   # light caught on the wet skin, high on one side
face, was = gleam, face
patch(0.135, 0.352, 0.013, 0.036, shine, 0.002, lean=-0.95, blink=False)
patch(0.190, 0.292, 0.010, 0.012, shine, 0.002, lean=-0.6, blink=False)
gleam.build(rig)


# ---- clips ------------------------------------------------------------------------------------
def clip(name, seconds, keys, loop=False):
    """keys: [(share, {tall, wide, lean, off, top, tip, curl, hand, grip, heart})]. What a key leaves out is at rest. wide follows from tall, so the slime keeps its volume."""
    act = bpy.data.actions.new(name)
    rig.animation_data_create()
    rig.animation_data.action = act
    if loop:
        keys = keys + [(1.0, keys[0][1])]
    for t, k in keys:
        frame, tall = 1 + t * seconds * FPS, k.get("tall", 1.0)
        wide = k.get("wide", tall ** -0.5)
        wide = wide if isinstance(wide, tuple) else (wide, wide)
        for b, turned, moved, size in (("body", k.get("lean"), k.get("off"), (wide[0], wide[1], tall)), ("top", k.get("top"), None, None), ("tip", k.get("tip"), None, None), ("curl", k.get("curl"), None, None),
                                       ("hand_R", None, k.get("hand"), (k.get("grip", 1.0),) * 3), ("heart", None, k.get("heart"), None)):
            pb, rest = rig.pose.bones[b], rig.data.bones[b].matrix_local.to_3x3()
            pb.rotation_quaternion = (rest.inverted() @ turn(*(turned or (0, 0, 0))) @ rest).to_quaternion()
            pb.location = rest.inverted() @ Vector(moved or (0, 0, 0))
            if size:   # the bone points along another axis than the body does
                m = rest.inverted() @ Matrix.Diagonal(size) @ rest
                pb.scale = (m[0][0], m[1][1], m[2][2])
            for what in ("rotation_quaternion", "location", "scale"):
                pb.keyframe_insert(what, frame=frame)
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 1, act).name = name
    track.mute = True
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion, pb.location, pb.scale = (1, 0, 0, 0), (0, 0, 0), (1, 1, 1)


REST = {}
UP = {"heart": (0, 0, 0.012)}
clip("idle", 3.2, [(0, REST), (0.25, {"tall": 1.05, "tip": (0, 5, 0), "curl": (6, 8, 0), **UP}), (0.5, {"tall": 0.97, "curl": (-6, 0, 0)}), (0.75, {"tall": 1.04, "tip": (0, -5, 0), "curl": (6, -8, 0), **UP})], True)
clip("ready", 1.8, [(0, {"tall": 0.90, "lean": (5, 0, 0), "tip": (-8, 0, 0), "hand": (-0.03, -0.05, 0.03)}), (0.25, {"tall": 0.98, "lean": (7, 3, 0), "tip": (-12, 6, 0), "curl": (-6, 0, 0), "hand": (-0.04, -0.07, 0.05)}),
                    (0.5, {"tall": 0.90, "lean": (5, 0, 0), "tip": (-8, 0, 0), "hand": (-0.03, -0.05, 0.03)}), (0.75, {"tall": 0.98, "lean": (7, -3, 0), "tip": (-12, -6, 0), "curl": (-6, 0, 0), "hand": (-0.04, -0.07, 0.05)})], True)
clip("walk", 1.0, [(0, {"tall": 0.86, "wide": (1.02, 1.16), "tip": (-10, 0, 0)}), (0.25, {"tall": 1.02, "lean": (8, 3, 0), "tip": (-16, 0, 0), "curl": (-10, 0, 0)}),
                   (0.5, {"tall": 0.86, "wide": (1.02, 1.16), "tip": (-10, 0, 0)}), (0.75, {"tall": 1.02, "lean": (8, -3, 0), "tip": (-16, 0, 0), "curl": (-10, 0, 0)})], True)
clip("run", 0.6, [(0, {"tall": 0.72, "lean": (6, 0, 0), "tip": (14, 0, 0), "curl": (16, 0, 0)}), (0.22, {"tall": 1.18, "lean": (14, 0, 0), "off": (0, 0, 0.07), "tip": (-20, 0, 0), "curl": (-14, 0, 0)}),
                  (0.5, {"tall": 1.02, "lean": (8, 0, 0), "off": (0, 0, 0.16), "tip": (-12, 0, 0)}), (0.8, {"tall": 1.12, "lean": (0, 0, 0), "off": (0, 0, 0.05), "tip": (-4, 0, 0)})], True)
clip("sprint", 0.5, [(0, {"tall": 0.62, "wide": (1.12, 1.38), "lean": (6, 0, 0), "tip": (10, 0, 0)}), (0.25, {"tall": 0.98, "wide": (0.88, 1.24), "lean": (24, 0, 0), "off": (0, 0, 0.10), "tip": (-34, 0, 0), "curl": (-16, 0, 0)}),
                     (0.55, {"tall": 0.90, "wide": (0.90, 1.26), "lean": (10, 0, 0), "off": (0, 0, 0.17), "tip": (-26, 0, 0), "curl": (-10, 0, 0)}), (0.82, {"tall": 1.0, "wide": (0.94, 1.1), "lean": (-6, 0, 0), "off": (0, 0, 0.06), "tip": (-10, 0, 0)})], True)
clip("jump", 0.5, [(0, {"tall": 0.62}), (0.2, {"tall": 1.38, "tip": (-10, 0, 0)}), (0.6, {"tall": 1.16, "tip": (8, 0, 0)}), (1, {"tall": 1.05})])
clip("fall", 0.8, [(0, {"tall": 1.10, "tip": (-4, 0, 0), "curl": (-30, 0, 0)}), (0.5, {"tall": 1.16, "tip": (-8, 4, 0), "curl": (-40, 0, 0)})], True)
clip("land", 0.28, [(0, {"tall": 1.05}), (0.3, {"tall": 0.52, "tip": (16, 0, 0)}), (0.7, {"tall": 1.12}), (1, REST)])

BACK, AHEAD, OVER = (-0.28, 0.16, 0.06), (0.12, -0.92, 0.06), (0.74, -0.42, 0.04)
clip("swing1", 0.45, [(0, {"tall": 0.86, "lean": (0, 0, -16), "hand": BACK, "grip": 1.1}), (0.24, {"tall": 0.92, "lean": (12, 0, -6), "hand": (-0.42, -0.62, 0.08), "grip": 1.25}), (0.40, {"tall": 0.92, "lean": (14, 0, 6), "hand": AHEAD, "grip": 1.3}),
                      (0.60, {"tall": 0.94, "lean": (6, 0, 14), "hand": OVER, "grip": 1.15}), (1, {"tall": 0.96, "lean": (4, 0, 8), "hand": (0.24, -0.22, 0.02)})])
clip("swing2", 0.45, [(0, {"tall": 0.88, "lean": (4, 0, 16), "hand": (0.52, -0.30, 0.04), "grip": 1.1}), (0.24, {"tall": 0.92, "lean": (10, 0, 10), "hand": (0.62, -0.62, 0.10), "grip": 1.25}), (0.40, {"tall": 0.92, "lean": (14, 0, 0), "hand": (0.12, -0.92, 0.14), "grip": 1.3}),
                      (0.60, {"tall": 0.94, "lean": (6, 0, -12), "hand": (-0.52, -0.52, 0.16), "grip": 1.15}), (1, {"tall": 0.96, "hand": (-0.08, -0.06, 0.04)})])
clip("swing3", 0.7, [(0, {"tall": 0.74, "hand": (0.02, 0, 0.05)}), (0.26, {"tall": 1.22, "lean": (-14, 0, 0), "off": (0, 0, 0.16), "hand": (0.10, 0.10, 0.62), "grip": 1.45}), (0.44, {"tall": 0.80, "lean": (20, 0, 0), "off": (0, 0, 0.02), "hand": (0.22, -0.95, -0.06), "grip": 1.65}),
                     (0.60, {"tall": 0.76, "lean": (14, 0, 0), "hand": (0.22, -0.92, -0.09), "grip": 1.6}), (0.8, {"tall": 1.08, "hand": (0.10, -0.30, 0)}), (1, REST)])
WALL = {"tall": 1.10, "wide": (1.22, 0.80), "lean": (-6, 0, 0), "top": (8, 0, 0), "tip": (22, 0, 0), "curl": (20, 0, 0)}   # it spreads into a shield
clip("guard", 1.2, [(0, WALL), (0.5, {**WALL, "tall": 1.06, "wide": (1.25, 0.82)})], True)
clip("parry", 0.35, [(0, WALL), (0.25, {"tall": 1.0, "wide": (1.30, 1.05), "lean": (16, 0, 0), "tip": (-20, 0, 0)}), (1, WALL)])
clip("blocked", 0.3, [(0, WALL), (0.3, {**WALL, "tall": 0.86, "wide": (1.34, 0.72), "lean": (-14, 0, 0)}), (1, WALL)])
clip("dodge", 0.45, [(0, {"tall": 0.7}), (0.2, {"tall": 0.40, "wide": (1.15, 1.65), "tip": (-40, 0, 0), "curl": (-20, 0, 0)}), (0.6, {"tall": 0.50, "wide": (1.12, 1.5), "tip": (-34, 0, 0), "curl": (-20, 0, 0)}), (0.85, {"tall": 1.12}), (1, REST)])
clip("hurt", 0.35, [(0, {"tall": 0.9}), (0.25, {"tall": 0.78, "wide": (1.24, 0.98), "lean": (-18, 6, 0), "tip": (26, 10, 0), "curl": (20, 0, 0)}), (0.6, {"tall": 1.08, "lean": (6, 0, 0), "tip": (-10, 0, 0)}), (1, REST)])
PUDDLE = {"tall": 0.26, "wide": 1.55, "tip": (-30, 18, 0), "curl": (-30, 20, 0), "heart": (0, 0, -0.03)}
clip("down", 1.1, [(0, {"tall": 0.9, "lean": (-10, 0, 0)}), (0.25, {"tall": 1.18, "lean": (-8, 8, 0), "tip": (16, 0, 0)}), (0.6, {**PUDDLE, "tall": 0.34, "wide": 1.45}), (0.75, {**PUDDLE, "tall": 0.24, "wide": 1.60}), (1, PUDDLE)])
clip("rise", 1.6, [(0, PUDDLE), (0.3, {**PUDDLE, "tall": 0.34, "wide": 1.42}), (0.55, {"tall": 1.22}), (0.68, {"tall": 0.84}), (0.80, {"tall": 1.08}), (0.9, {"tall": 0.97}), (1, REST)])

if out:
    export(out[0])
if len(out) > 1:
    sheet(os.path.join(out[1], "sheet.png"), [("idle", 0), ("walk", 0.25), ("run", 0), ("run", 0.13), ("sprint", 0.13), ("jump", 0.1), ("swing1", 0.0), ("swing1", 0.11), ("swing1", 0.18), ("swing1", 0.27), ("swing3", 0.18), ("swing3", 0.31), ("guard", 0), ("dodge", 0.1), ("hurt", 0.09), ("down", 1.1), ("rise", 0.88), ("ready", 0.45)], 6, target=(0, -0.1, 0.32), distance=3.2, yaw=35, height=0.3)
