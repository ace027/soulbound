"""Other builds from the same person: every bone gets its own length and thickness, and skin, clothes and joints follow together.

Sculpt and dress the person at the base's size first, then call person.build(...). Nothing has to be made to measure again.
"""
import numpy as np

from .form import *

SIDES = (("_L", 1), ("_R", -1))


def bones(person):
    """The skeleton in body space: name -> (parent, start, end)."""
    J, way = person.body.J, person.body.way
    P = lambda *v: np.array(v, float)
    b = {
        "hips": (None, P(0, 0.010, 0.900), P(0, 0.004, 1.000)),
        "spine": ("hips", P(0, 0.004, 1.000), P(0, 0.006, 1.130)),
        "chest": ("spine", P(0, 0.006, 1.130), P(0, 0.026, 1.392)),
        "neck": ("chest", P(0, 0.026, 1.392), P(0, 0.020, 1.475)),
        "head": ("neck", P(0, 0.020, 1.475), P(0, 0.020, 1.700)),
        "tail": ("head", P(0, 0.095, 1.510), P(0, 0.140, 1.390)),
    }
    for n, s in SIDES:
        m = lambda v: np.asarray(v) * [s, 1, 1]
        b["shoulder" + n] = ("chest", P(0.030 * s, 0.018, 1.362), m(J["shoulder"]))
        b["arm" + n] = ("shoulder" + n, m(J["shoulder"]), m(J["elbow"]))
        b["forearm" + n] = ("arm" + n, m(J["elbow"]), m(J["wrist"]))
        b["hand" + n] = ("forearm" + n, m(J["wrist"]), m(J["wrist"] + way * 0.09))
        b["leg" + n] = ("hips", m(J["hip"]), m(J["knee"]))
        b["shin" + n] = ("leg" + n, m(J["knee"]), m(J["ankle"]))
        b["foot" + n] = ("shin" + n, m(J["ankle"]), P(0.106 * s, -0.10, 0.03))
        b["coat" + n] = ("hips", P(0.075 * s, 0.10, 1.0), P(0.10 * s, 0.16, 0.62))
    return b


def sizes(leg=1.0, torso=1.0, arm=1.0, neck=1.0, head=1.0, hand=1.0, foot=1.0, shoulders=1.0, chest=None, belly=1.0, hips=1.0, limb=1.0, depth=None):
    """Per bone: how much it grows (sideways, front to back, along). Every number is a share of the base's own.
    leg, torso, arm, neck: lengths. shoulders, chest, belly, hips: widths. limb: how thick arms and legs are. depth: front to back of the trunk, or None to follow the belly halfway."""
    chest = shoulders if chest is None else chest
    depth = (1 + belly) / 2 if depth is None else depth
    s = {"hips": (hips, depth, torso), "spine": (belly, depth, torso), "chest": (chest, depth, torso), "neck": ((1 + limb) / 2,) * 2 + (neck,), "head": (head,) * 3, "tail": (head,) * 3}
    for n, _ in SIDES:
        s["shoulder" + n] = (shoulders, (1 + limb) / 2, (1 + limb) / 2)
        s["arm" + n] = s["forearm" + n] = (limb, limb, arm)
        s["leg" + n] = s["shin" + n] = (limb, limb, leg)
        s["hand" + n], s["foot" + n], s["coat" + n] = (hand,) * 3, (foot,) * 3, (hips, depth, leg)
    return s


def warp(b, s):
    """Each bone's own stretch, and where every bone ends up. b: bones(). s: sizes()."""
    grow, start, new = {}, {}, {}
    for n, (up, a, e) in b.items():
        x, y, z = s[n]
        if n[:-2] in ("arm", "forearm", "leg", "shin"):
            d = (e - a) / np.linalg.norm(e - a)
            grow[n] = np.eye(3) * x + np.outer(d, d) * (z - x)
        else:
            grow[n] = np.diag([x, y, z])
        start[n] = a if up is None else start[up] + grow[up] @ (a - b[up][1])
        new[n] = (up, start[n], start[n] + grow[n] @ (e - a))
    return grow, new


def follow(p, w, b, grow, new):
    """Points carried along by their bones. w: bone -> share of each point."""
    out = np.zeros_like(p)
    for n, k in w.items():
        out += k[:, None] * (new[n][1] + (p - b[n][1]) @ grow[n].T)
    return out / np.maximum(sum(w.values()), 1e-9)[:, None]


def turned(normals, w, grow):
    out = np.zeros_like(normals)
    for n, k in w.items():
        out += k[:, None] * (normals @ np.linalg.inv(grow[n]))
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)
