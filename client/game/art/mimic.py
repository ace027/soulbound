"""The Mimic, and the treasure chest it pretends to be. blender -b -P mimic.py -- <mimic.glb or chest.glb>

Both are the same chest, so nothing about a closed Mimic gives it away except that its lid moves now and then.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

out = args()
ALIVE = not (out and os.path.basename(out[0]).startswith("chest"))
reset()
wood, wood2, inside = material("mimic_wood", "A8623C"), material("mimic_wood_dark", "87492F"), material("mimic_inside", "3A1F3C")
gold, iron = material("metal_gold", "E8B84A"), material("metal_steel", "8E93A8")
tooth, tongue, gum, eye, dark = material("mimic_tooth", "FFF6DC"), material("mimic_tongue", "E0527A"), material("mimic_gum", "8C2F5C"), material("mimic_eye", "FFD23E"), material("mimic_dark", "24101F")
gem = material("aether_light", "7FE8FF")
W, D, H, RISE = 0.60, 0.38, 0.50, 0.30   # half width, half depth, height of the box, height of the lid's arch
BODY, LID = {"body": 1}, {"lid": 1}
HINGE = Vector((0, D, H))

bones = {"body": (None, (0, 0, 0.02), (0, 0, 0.35)), "lid": ("body", tuple(HINGE), (0, -0.1, H + 0.1))}
LICK = [(0, 0.12, 0.36), (0, -0.14, 0.52), (0, -0.44, 0.58), (0, -0.70, 0.46), (0, -0.90, 0.30), (0, -1.08, 0.26)]
for i in range(5):
    bones[f"tongue{i + 1}"] = (f"tongue{i}" if i else "body", LICK[i], LICK[i + 1])
rig = make_rig("mimic", bones) if ALIVE else None


def block(m, c, s, mat, w, tilt=(0, 0, 0)):
    r = turn(*tilt)
    v = [Vector(c) + r @ Vector((x * s[0] / 2, y * s[1] / 2, z * s[2] / 2)) for z in (-1, 1) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    m.add(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat, w)


def arch(deg, grow=0.0):
    """A point on the lid's arch: 0 degrees is the front rim, 180 the back."""
    a = math.radians(deg)
    return Vector((0, -(D + 0.02 + grow) * math.cos(a), H + 0.02 + (RISE + grow) * math.sin(a)))


def finish(m, bevel=0.012):
    ob = m.build()
    bpy.context.view_layer.objects.active = ob
    b = ob.modifiers.new("edges", "BEVEL")
    b.width, b.segments, b.limit_method, b.angle_limit, b.harden_normals, b.use_clamp_overlap = bevel, 2, "ANGLE", math.radians(38), True, True
    bpy.ops.object.modifier_apply(modifier="edges")
    if rig:
        ob.parent = rig
        ob.modifiers.new("rig", "ARMATURE").object = rig
    return ob


# ---- the box ------------------------------------------------------------------------------
box = Mesh("chest_box")
for i in range(3):   # planks around it, a little uneven
    z, tall = 0.13 + i * 0.145, 0.135
    for s in (-1, 1):
        block(box, (0, s * D, z), (2 * W, 0.07, tall), wood if i % 2 == 0 else wood2, BODY)
        block(box, (s * W, 0, z), (0.07, 2 * D, tall), wood2 if i % 2 == 0 else wood, BODY)
block(box, (0, 0, 0.09), (2 * W, 2 * D, 0.06), wood2, BODY)
for z, h in ((0.075, 0.07), (H - 0.015, 0.065)):   # metal bands at the foot and the rim
    for s in (-1, 1):
        block(box, (0, s * (D + 0.012), z), (2 * W + 0.13, 0.085, h), gold, BODY)
        block(box, (s * (W + 0.012), 0, z), (0.085, 2 * D + 0.05, h), gold, BODY)
for x in (-1, 1):
    for y in (-1, 1):
        block(box, (x * (W + 0.005), y * (D + 0.005), 0.29), (0.13, 0.13, 0.46), gold, BODY)
        box.tube([(x * W, y * D, 0.10), (x * (W + 0.05), y * (D + 0.05), 0.04), (x * (W + 0.10), y * (D + 0.09), 0.0)], [0.075, 0.07, 0.03], gold, BODY, 10, steps=5)   # lion-like feet
    block(box, (x * 0.30, -D - 0.022, 0.28), (0.09, 0.06, 0.42), iron, BODY)
    box.tube([(x * (W + 0.06), -0.12, 0.33), (x * (W + 0.13), -0.08, 0.27), (x * (W + 0.13), 0.08, 0.27), (x * (W + 0.06), 0.12, 0.33)], 4 * [0.018], iron, BODY, 8, steps=10)   # handles
finish(box)

# ---- the lid ------------------------------------------------------------------------------
lid = Mesh("chest_lid")
N = 7
for i in range(N):   # staves
    a, b = arch(180 * i / N), arch(180 * (i + 1) / N)
    mid, along = (a + b) / 2, b - a
    block(lid, mid, (2 * W, along.length * 1.03, 0.06), wood if i % 2 == 0 else wood2, LID, (math.degrees(math.atan2(along.z, along.y)), 0, 0))
for x, wide, mat, grow in ((-W, 0.12, gold, 0.022), (W, 0.12, gold, 0.022), (-0.30, 0.09, iron, 0.02), (0.30, 0.09, iron, 0.02)):   # bands over the arch
    for i in range(12):
        a, b = arch(180 * i / 12, grow), arch(180 * (i + 1) / 12, grow)
        mid, along = (a + b) / 2, b - a
        block(lid, (x, mid.y, mid.z), (wide, along.length * 1.06, 0.055), mat, LID, (math.degrees(math.atan2(along.z, along.y)), 0, 0))
for s in (-1, 1):   # the half-moon ends
    edge = [arch(180 * i / 14, -0.02) for i in range(15)]
    lid.loft([[Vector((s * (W - 0.05), p.y, p.z)) for p in edge], [Vector((s * (W + 0.012), p.y, p.z)) for p in edge]], wood2, LID)
    block(lid, (0, s * (D + 0.018), H + 0.045), (2 * W + 0.13, 0.08, 0.06), gold, LID)
    block(lid, (s * (W + 0.018), 0, H + 0.045), (0.08, 2 * D + 0.05, 0.06), gold, LID)
# the lock: a sun, with a crystal for its heart
SUN = Vector((0, -D - 0.075, H + 0.01))
lid.tube([SUN + Vector((0, 0.03, 0)), SUN + Vector((0, -0.012, 0))], [0.105, 0.10], gold, LID, 24, up=(0, 0, 1))
for i in range(12):
    a = TAU * i / 12
    d, far = Vector((math.cos(a), 0, math.sin(a))), 0.175 if i % 2 == 0 else 0.145
    side = Vector((-d.z, 0, d.x)) * 0.024
    p = [SUN + d * 0.10 - side, SUN + d * 0.10 + side, SUN + d * far]
    lid.add([q + Vector((0, y, 0)) for y in (0.02, -0.006) for q in p], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], gold, LID)
finish(lid)
jewel = Mesh("jewel")
jewel.tube([SUN + Vector((0, -0.008, 0)), SUN + Vector((0, -0.045, 0)), SUN + Vector((0, -0.062, 0))], [0.052, 0.040, 0.010], gem, LID, 8, up=(0, 0, 1))
jewel.build(rig)

if ALIVE:
    # ---- the mouth --------------------------------------------------------------------------
    mouth = Mesh("mouth")
    ring_ = lambda w, d, z, n=28: [Vector((w * sq(math.cos(TAU * j / n), 5), d * sq(math.sin(TAU * j / n), 5), z)) for j in range(n)]
    mouth.loft([ring_(W - 0.03, D - 0.03, H - 0.01), ring_(W - 0.10, D - 0.09, H - 0.02), ring_(W - 0.16, D - 0.14, H - 0.12), ring_(W - 0.22, D - 0.2, H - 0.20)], gum, BODY, (False, True))
    mouth.loft([ring_(W - 0.03, D - 0.03, H + 0.035), ring_(W - 0.10, D - 0.09, H + 0.045), ring_(W - 0.15, D - 0.13, H + 0.14), ring_(W - 0.25, D - 0.2, H + 0.20)], inside, LID, (False, True))
    teeth = Mesh("teeth")

    def fang(base, tip, r, w):
        base, tip = Vector(base), Vector(tip)
        bend = (base + tip) / 2 + Vector((0, 0.012, 0))
        teeth.tube([base, bend, tip], [r, r * 0.72, 0.002], tooth, w, 8, steps=5)
    for i in range(9):
        x = lerp(-W + 0.09, W - 0.09, i / 8)
        big = 1.45 if i in (1, 7) else 1.0
        fang((x, -D + 0.075, H + 0.05), (x * 0.99, -D + 0.055, H + 0.05 - 0.115 * big), 0.036 * big ** 0.5, LID)
        if i < 8:
            x += (W - 0.09) / 8
            fang((x, -D + 0.095, H - 0.02), (x, -D + 0.085, H + 0.085 + 0.03 * (i % 2)), 0.032, BODY)
    for s in (-1, 1):
        for i in range(4):
            y = lerp(-D + 0.17, D - 0.14, i / 3)
            fang((s * (W - 0.075), y, H + 0.05), (s * (W - 0.065), y, H - 0.045), 0.03, LID)
            fang((s * (W - 0.09), y + 0.07, H - 0.02), (s * (W - 0.09), y + 0.07, H + 0.075), 0.028, BODY)
    teeth.build(rig)
    mouth.build(rig, subdivide=1)
    eyes = Mesh("eyes")   # they sit in the roof of the mouth and look out when it opens
    for s in (-1, 1):
        c, look = Vector((s * 0.21, -0.02, H + 0.12)), Vector((s * 0.12, -0.55, -0.83)).normalized()
        flat = Vector((1, 0, 0)) - look * look.x
        flat.normalize()
        up = look.cross(flat) * -1
        # an angry almond: high at the outer end, low toward the nose
        almond = [c + flat * s * x + up * z for x, z in ((-0.13, -0.050), (-0.05, 0.030), (0.05, 0.085), (0.13, 0.095), (0.12, 0.010), (0.05, -0.050), (-0.04, -0.075))]
        eyes.loft([[p - look * 0.01 for p in almond], [lerp(c, p, 0.96) + look * 0.05 for p in almond], [lerp(c, p, 0.60) + look * 0.075 for p in almond]], eye, LID)
        slit = [c + look * 0.078 + flat * s * 0.01 + flat * 0.014 * math.cos(a) + up * (0.055 * math.sin(a) + 0.01) for a in (TAU * i / 10 for i in range(10))]
        eyes.loft([slit, [p + look * 0.006 for p in slit]], dark, LID)
    eyes.build(rig)
    lick = Mesh("tongue")
    lick.tube(LICK, [(0.13, 0.05), (0.15, 0.055), (0.145, 0.05), (0.13, 0.045), (0.11, 0.04), (0.03, 0.02)], tongue, chain([(f"tongue{i + 1}", LICK[i]) for i in range(5)], 0.09), 16, up=(0, 0, 1), steps=30, power=2.4)
    lick.tube([Vector(p) + Vector((0, 0, 0.042)) for p in LICK[1:5]], [(0.022, 0.012)] * 4, gum, chain([(f"tongue{i + 1}", LICK[i]) for i in range(5)], 0.09), 8, up=(0, 0, 1), steps=20)
    lick.build(rig)

    # ---- clips ------------------------------------------------------------------------------
    def tip(*t):
        return {f"tongue{i + 1}": v for i, v in enumerate(t)}
    REST_ = tip((0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0), (0, 0, 0))
    AWAKE = {"lid": (-58, 0, 0), **REST_}
    HIDE = tip((60, 0, 0), (40, 0, 0), (60, 0, 0), (40, 0, 0), (30, 0, 0))
    make_clip(rig, "shut", 7.0, [(0, HIDE), (0.80, HIDE), (0.84, {**HIDE, "lid": (-9, 0, 0)}), (0.91, {**HIDE, "lid": (-8, 0, 0)}), (0.93, HIDE)], loop=True)
    make_clip(rig, "ready", 1.6, [(0, {**AWAKE, "body": (-2, 0, 3)}), (0.25, {**AWAKE, "lid": (-50, 0, 0), "body": (2, 0, 0), **tip((0, 0, 8), (-6, 0, 10), (4, 0, 14), (10, 0, 16), (10, 0, 14))}, (0, 0, 0.02)), (0.5, {**AWAKE, "body": (-2, 0, -3)}),
                                  (0.75, {**AWAKE, "lid": (-50, 0, 0), "body": (2, 0, 0), **tip((0, 0, -8), (-6, 0, -10), (4, 0, -14), (10, 0, -16), (10, 0, -14))}, (0, 0, 0.02))], loop=True)
    make_clip(rig, "hop", 0.46, [(0, {"lid": (-34, 0, 0), "body": (7, 0, 0), **tip((0, 0, 0), (-12, 0, 0), (-10, 0, 0), (0, 0, 0), (0, 0, 0))}, (0, 0, 0)), (0.2, {"lid": (-22, 0, 0), "body": (-12, 4, 0), **tip((0, 0, 0), (16, 0, 6), (20, 0, 6), (20, 0, 0), (10, 0, 0))}, (0, 0, 0.16)),
                                 (0.5, {"lid": (-56, 0, 0), "body": (4, 6, 0), **tip((0, 0, 0), (-20, 0, 8), (-26, 0, 8), (-20, 0, 0), (-10, 0, 0))}, (0, 0, 0.30)), (0.8, {"lid": (-64, 0, 0), "body": (14, 0, 0), **tip((0, 0, 0), (-26, 0, 0), (-30, 0, 0), (-20, 0, 0), (-10, 0, 0))}, (0, 0, 0.12))], loop=True)
    COIL = {"lid": (-78, 0, 0), "body": (-20, 0, 0), **tip((-30, 0, 0), (-30, 0, 0), (30, 0, 0), (40, 0, 0), (30, 0, 0))}
    make_clip(rig, "windup", 0.65, [(0, AWAKE), (0.5, COIL, (0, 0.10, 0.06)), (1, {**COIL, "lid": (-84, 0, 0), "body": (-24, 0, 0)}, (0, 0.14, 0.08))])
    make_clip(rig, "bite", 0.70, [(0, COIL, (0, 0.14, 0.08)), (0.12, {"lid": (-70, 0, 0), "body": (14, 0, 0), **HIDE}, (0, -0.25, 0.26)), (0.21, {"lid": (4, 0, 0), "body": (22, 0, 0), **HIDE}, (0, -0.40, 0.16)), (0.45, {"lid": (0, 0, 0), "body": (10, 0, 5), **HIDE}, (0, -0.2, 0)), (0.6, {"lid": (-20, 0, 0), "body": (0, 0, -4), **HIDE}), (1, AWAKE)])
    BACK = {"lid": (-70, 0, 0), "body": (-10, 0, 0), **tip((-20, 0, 0), (-50, 0, 0), (-60, 0, 0), (-50, 0, 0), (-30, 0, 0))}
    make_clip(rig, "windup_lash", 0.80, [(0, AWAKE), (0.4, {**BACK, "body": (-6, 0, 6)}), (0.7, {**BACK, "body": (-8, 0, -6)}), (1, BACK, (0, 0.10, 0))])
    OUTWARD = {"lid": (-66, 0, 0), "body": (8, 0, 0), **tip((12, 0, 0), (14, 0, 0), (-24, 0, 0), (-32, 0, 0), (10, 0, 0))}
    PULL = {f"tongue{i}": (0, -0.95, 0) for i in (2, 3, 4, 5)}
    NONE = {k: (0, 0, 0) for k in PULL}
    make_clip(rig, "lash", 0.75, [(0, BACK, (0, 0.10, 0), NONE), (0.21, OUTWARD, (0, -0.06, 0), PULL), (0.34, OUTWARD, (0, -0.06, 0), PULL), (0.62, {**OUTWARD, "lid": (-40, 0, 0)}, (0, 0, 0), NONE), (1, AWAKE, (0, 0, 0), NONE)])
    make_clip(rig, "hurt", 0.35, [(0, AWAKE), (0.3, {**AWAKE, "lid": (-20, 0, 0), "body": (-14, 6, 8)}, (0, 0.08, 0.03)), (1, AWAKE)])
    DAZED = {**AWAKE, "lid": (-34, 0, 0), "body": (6, 9, 0), **tip((20, 0, 0), (20, 0, 14), (10, 0, 14), (10, 0, 10), (0, 0, 0))}
    make_clip(rig, "stagger", 1.2, [(0, {**AWAKE, "lid": (-92, 0, 0), "body": (-22, 0, 0)}, (0, 0.18, 0.05)), (0.25, DAZED), (0.5, {**DAZED, "body": (4, -9, 0), "lid": (-26, 0, 0)}), (0.75, {**DAZED, "body": (2, 6, 0)}), (1, AWAKE)])
    LIMP = tip((26, 0, 0), (22, 0, 16), (4, 0, 24), (-24, 0, 20), (-12, 0, 10))
    make_clip(rig, "down", 0.9, [(0, AWAKE), (0.25, {**AWAKE, "lid": (-100, 0, 0), "body": (-26, 0, 0)}, (0, 0.10, 0.12)), (0.55, {**AWAKE, "lid": (-8, 0, 0), "body": (8, 0, 0), **LIMP}), (0.68, {**AWAKE, "lid": (-22, 0, 0), "body": (0, 3, 0), **LIMP}), (1, {**AWAKE, "lid": (-14, 0, 0), **LIMP})])
if out:
    export(out[0])
