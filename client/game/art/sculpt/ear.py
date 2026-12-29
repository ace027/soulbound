"""An ear: a shallow bowl with a rolled rim, from the outline it shows from the side. Long outlines make elf ears."""
import numpy as np

from .form import *

HUMAN = dict(
    # (toward the back, up) around the edge, from the lobe up the front, over the top and down the back
    outline=[(0.004, -0.024), (-0.003, -0.012), (-0.005, 0.004), (-0.002, 0.018), (0.009, 0.029), (0.022, 0.027), (0.029, 0.014), (0.026, -0.002), (0.018, -0.016), (0.011, -0.026)],
    at=(0.0685, 0.004, 0.092), lean=0.55, turn=0.10, bowl=0.0060, thick=0.0045)


def ear(s=None, n=36):
    s = {**HUMAN, **(s or {})}
    e = spline(s["outline"], n, closed=True)
    mid = e.mean(0) * 0.75 + np.array(s["outline"]).mean(0) * 0.25
    rings, hs = [], []
    for r, h in ((0.0, -1.0), (0.30, -0.92), (0.55, -0.62), (0.72, -0.18), (0.80, -0.30), (0.90, 0.10), (1.0, 0.0), (1.0, -0.6), (0.82, -1.3), (0.55, -2.2)):
        rings.append(mid + (e - mid) * r)
        hs.append(np.full(n, h * (s["bowl"] if h > -1.0 or r < 0.5 else s["bowl"] * 0.6) - (s["thick"] if r >= 0.5 and h < -0.5 and h != -0.62 else 0)))
    q, h = np.vstack(rings), np.concatenate(hs)
    front = e[:, 0].min()
    out = (q[:, 0] - front) * s["lean"] + h
    c, k = np.cos(s["turn"]), np.sin(s["turn"])
    y, z = q[:, 0] * c + q[:, 1] * k, q[:, 1] * c - q[:, 0] * k
    v = np.stack([s["at"][0] + out, s["at"][1] + y, s["at"][2] + z], 1)
    f = grid_faces(len(rings), n, True)
    a = v[[f[40][0], f[40][1], f[40][2]]]
    # rows run outward on the bowl; make the bowl look away from the head
    if np.cross(a[1] - a[0], a[2] - a[0])[0] < 0:
        f = [x[::-1] for x in f]
    depth = np.concatenate([np.full(n, d) for d in (0.9, 0.75, 0.40, 0.0, 0.35, 0.0, 0.0, 0.2, 0.5, 0.8)])
    return v, f, depth
