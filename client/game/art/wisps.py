"""The Wisp Swarm: small Radiance spirits that move as one. blender -b -P wisps.py -- <wisp_swarm.glb>

One larger wisp wears a broken halo; five small ones circle it. Their light, and how solid they look, is up to the game's shader.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

reset()
veil, veil2, core, eye, gold = material("wisp_veil", "FFC94A"), material("wisp_tail", "FF9A5A"), material("wisp_core", "FFF6D0"), material("wisp_eye", "7A3B3A"), material("wisp_halo", "FFE48A")
MIDDLE = Vector((0, 0, 1.15))
SMALL = [(Vector((0.62 * math.cos(a), 0.62 * math.sin(a), 1.15 + z)), s, math.degrees(a)) for a, z, s in ((0.3, 0.30, 0.50), (1.6, -0.28, 0.42), (2.7, 0.18, 0.46), (3.9, -0.12, 0.52), (5.2, 0.42, 0.38))]
bones = {"hips": (None, (0, 0, 0.9), tuple(MIDDLE)), "halo": ("hips", tuple(MIDDLE + Vector((0, 0.05, 0))), tuple(MIDDLE + Vector((0, 0.05, 0.3))))}
WISPS = [("lead", MIDDLE, 1.0)] + [(f"w{i + 1}", p, s) for i, (p, s, _) in enumerate(SMALL)]
for n, p, s in WISPS:
    if n != "lead":
        bones["arm_" + n] = ("hips", tuple(MIDDLE), tuple(MIDDLE + Vector((0, 0, 0.1))))   # turning an arm carries its wisp around the middle
    bones[n] = ("hips" if n == "lead" else "arm_" + n, tuple(p), tuple(p + Vector((0, 0, 0.12 * s))))
    prev = n
    for j in range(3):
        a, b = p + Vector((0, 0.02 + 0.05 * j, 0.10 + 0.17 * j)) * s, p + Vector((0, 0.07 + 0.05 * j, 0.27 + 0.17 * j)) * s
        bones[f"{n}_t{j + 1}"] = (prev, tuple(a), tuple(b))
        prev = f"{n}_t{j + 1}"
rig = make_rig("wisps", bones)

for n, p, s in WISPS:
    m = Mesh("wisp_" + n)
    w = chain([(n, p + Vector((0, 0, -0.1)))] + [(f"{n}_t{j + 1}", p + Vector((0, 0.02 + 0.05 * j, 0.10 + 0.17 * j)) * s) for j in range(3)], 0.06 * s)
    P = lambda x, y, z: p + Vector((x, y, z)) * s
    # a drop of light whose flame streams up and curls
    m.tube([P(0, 0, -0.215), P(0, 0, -0.17), P(0, 0, -0.05), P(0, 0.01, 0.10), P(0, 0.05, 0.27), P(0.02, 0.11, 0.44), P(0.0, 0.18, 0.60)], [0.02 * s, 0.13 * s, 0.215 * s, 0.17 * s, 0.10 * s, 0.05 * s, 0.002], veil, w, 18, steps=26)
    for side in (-1, 1):   # two smaller tongues of flame, like ears
        m.tube([P(0.12 * side, 0.02, 0.05), P(0.20 * side, 0.05, 0.17), P(0.20 * side, 0.10, 0.30), P(0.25 * side, 0.15, 0.41)], [0.085 * s, 0.07 * s, 0.04 * s, 0.002], veil2, {n: 0.4, f"{n}_t1": 0.6}, 10, steps=10)
    c = Mesh("core_" + n)
    c.tube([P(0, -0.01, -0.14), P(0, -0.01, -0.10), P(0, -0.01, -0.02), P(0, -0.01, 0.07), P(0, 0, 0.17)], [0.02 * s, 0.09 * s, 0.135 * s, 0.09 * s, 0.002], core, {n: 1}, 14, steps=12)
    f = Mesh("face_" + n)
    for side in (-1, 1):   # sleepy crescents for eyes
        arc = [P(0.075 * side + 0.036 * math.cos(a), -0.216 + 0.02 * abs(math.cos(a)), 0.0 - 0.026 * math.sin(a)) for a in (math.pi * i / 6 for i in range(7))]
        f.tube(arc, [0.004 * s] + [0.011 * s] * 5 + [0.004 * s], eye, {n: 1}, 6)
    m.build(rig)
    c.build(rig)
    f.build(rig)
# the lead wisp's halo: a sun ring broken into rays
h = Mesh("halo")
hc = MIDDLE + Vector((0, 0.10, 0.02))
for i in range(12):
    a0, a1 = TAU * (i + 0.12) / 12, TAU * (i + 0.88) / 12
    ring_ = lambda a, r, y: hc + Vector((r * math.cos(a), y, r * math.sin(a)))
    seg = [[ring_(a, r, y) for r, y in ((0.355, 0.012), (0.385, 0.012), (0.385, -0.012), (0.355, -0.012))] for a in (lerp(a0, a1, k / 3) for k in range(4))]
    h.loft(seg, gold, {"halo": 1})
    a, far = TAU * (i + 0.5) / 12, 0.52 if i % 3 == 0 else 0.45
    d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
    q = [hc + d * 0.405 - s * 0.022, hc + d * 0.405 + s * 0.022, hc + d * far]
    h.add([v + Vector((0, y, 0)) for y in (0.01, -0.01) for v in q], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], gold, {"halo": 1})
h.build(rig)

names = [n for n, _, _ in WISPS]


def sway(t, turn_=0.0, wave=14, pull=0.0, tuck=0.0):
    """All the wisps at one moment of a loop: circling, bobbing, with their flames waving."""
    pose, off = {"halo": (0, 0, 0)}, {}
    for i, n in enumerate(names):
        ph = TAU * (t + i * 0.17)
        if n != "lead":
            pose["arm_" + n] = (0, 0, turn_)
            pose[n] = (0, 0, -turn_)   # keep facing forward while circling
            out_ = SMALL[i - 1][0] - MIDDLE
            off[n] = tuple(Vector((0, 0, 0.07 * math.sin(ph))) - Vector((out_.x, out_.y, out_.z * 0.4)) * pull)
        for j in range(3):
            pose[f"{n}_t{j + 1}"] = (tuck, wave * math.sin(ph * 1 - j * 0.9), 0)
    return pose, off


def moment(share, t, hips=(0, 0, 0), halo=0, **kw):
    pose, off = sway(t, **kw)
    pose["halo"] = (0, halo, 0)
    return (share, pose, hips, off)


make_clip(rig, "drift", 4.0, [moment(i / 12, i / 12, turn_=72 * i / 12, halo=30 * i / 12) for i in range(13)])
make_clip(rig, "gather", 1.5, [moment(0, 0), moment(0.3, 0.2, turn_=70, pull=0.15, halo=-60), moment(0.6, 0.4, (0, 0, 0.10), turn_=210, pull=0.42, halo=-150), moment(0.8, 0.6, (0, 0, 0.16), turn_=330, pull=0.60, halo=-250), moment(1, 0.7, (0, 0, 0.20), turn_=460, pull=0.70, wave=6, halo=-350)])
make_clip(rig, "burst", 0.6, [moment(0, 0.7, (0, 0, 0.20), turn_=100, pull=0.70, wave=6), moment(0.2, 0.8, (0, 0, -0.05), turn_=125, pull=-1.9, wave=30, tuck=-20, halo=45), moment(0.45, 0.9, turn_=140, pull=-1.4, wave=20, halo=60), moment(1, 1.0, turn_=144, pull=0, halo=60)])
make_clip(rig, "hurt", 0.35, [moment(0, 0), moment(0.3, 0.2, (0, 0.12, 0.05), turn_=20, pull=-0.45, wave=34, halo=25), moment(1, 0.3)])
make_clip(rig, "down", 0.9, [moment(0, 0), moment(0.3, 0.2, (0, 0, 0.12), turn_=40, pull=-0.6, wave=30, halo=60), moment(1, 0.6, (0, 0, 0.75), turn_=150, pull=-1.6, wave=40, halo=200)])
if args():
    export(args()[0])
