"""The head: one smooth surface from a small table of outlines, soft brushes for the features, real openings for the eyes.

Local space: the chin's lowest point is z = 0, the face looks to -Y, y = 0 runs through the ears.
"""
import copy

import numpy as np
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt

from .form import *

# Each row is a ring around the head. zf: height at the front, zs: at the side, zb: at the back, yf: front, yb: back, yc: where it is widest,
# w: half width, pf / pb: roundness of the front and the back half (2 is an ellipse, more is boxier).
BASE = {
    "rings": [
        #  t      zf      zs      zb      yf       yb      yc      w       pf    pb
        (0.00,  0.0260, 0.0430, 0.0560, -0.0220, 0.0660, 0.0230, 0.0400, 2.00, 2.0),
        (0.08,  0.0165, 0.0400, 0.0560, -0.0460, 0.0760, 0.0190, 0.0420, 1.80, 2.0),
        (0.15,  0.0085, 0.0385, 0.0580, -0.0662, 0.0830, 0.0160, 0.0500, 1.66, 2.0),
        (0.20,  0.0092, 0.0430, 0.0620, -0.0758, 0.0870, 0.0130, 0.0562, 1.66, 2.0),
        (0.27,  0.0170, 0.0520, 0.0700, -0.0822, 0.0920, 0.0100, 0.0626, 1.76, 2.0),
        (0.34,  0.0295, 0.0620, 0.0790, -0.0842, 0.0960, 0.0085, 0.0678, 1.93, 2.0),
        (0.42,  0.0460, 0.0735, 0.0880, -0.0866, 0.0990, 0.0070, 0.0712, 2.14, 2.0),
        (0.50,  0.0660, 0.0860, 0.0970, -0.0880, 0.1005, 0.0060, 0.0722, 2.36, 2.0),
        (0.58,  0.0880, 0.1000, 0.1070, -0.0882, 0.1020, 0.0060, 0.0735, 2.55, 2.0),
        (0.66,  0.1100, 0.1160, 0.1200, -0.0895, 0.1030, 0.0070, 0.0752, 2.50, 2.0),
        (0.73,  0.1350, 0.1370, 0.1380, -0.0905, 0.1030, 0.0080, 0.0772, 2.32, 2.0),
        (0.80,  0.1620, 0.1620, 0.1620, -0.0870, 0.0990, 0.0090, 0.0775, 2.12, 2.0),
        (0.86,  0.1865, 0.1865, 0.1865, -0.0765, 0.0890, 0.0100, 0.0715, 2.00, 2.0),
        (0.91,  0.2065, 0.2065, 0.2065, -0.0600, 0.0735, 0.0110, 0.0590, 2.00, 2.0),
        (0.95,  0.2205, 0.2205, 0.2205, -0.0410, 0.0560, 0.0110, 0.0430, 2.00, 2.0),
        (0.98,  0.2285, 0.2285, 0.2285, -0.0190, 0.0370, 0.0110, 0.0250, 2.00, 2.0),
        (1.00,  0.2310, 0.2310, 0.2310,  0.0095, 0.0125, 0.0110, 0.0012, 2.00, 2.0),
    ],
    # Soft pushes on the front: (x, z, reach across, reach up, push forward). Off the middle they come in pairs.
    "brushes": [
        (0.034, 0.096, 0.018, 0.012, -0.0030),    # eye sockets
        (0.040, 0.066, 0.017, 0.013, 0.0016),     # cheeks
        (0.000, 0.0415, 0.016, 0.010, 0.0018),    # mouth
        (0.000, 0.0445, 0.007, 0.0026, 0.0010),   # upper lip
        (0.000, 0.0368, 0.007, 0.0028, 0.0010),   # lower lip
        (0.000, 0.0300, 0.012, 0.0036, -0.0010),  # under the lower lip
        (0.000, 0.0170, 0.012, 0.008, 0.0012),    # chin
    ],
    "nose": dict(tip=0.0630, out=0.0112, bridge=0.0032, top=0.106, wide=0.0048, wing=0.0056, under=0.0066),
    "eye": dict(
        # The opening, seen from the front: upper lid from the inner to the outer corner, then the lower lid the same way.
        upper=[(0.0152, 0.0868), (0.0184, 0.0948), (0.0245, 0.1018), (0.0335, 0.1052), (0.0440, 0.1044), (0.0520, 0.0998), (0.0560, 0.0935)],
        lower=[(0.0152, 0.0868), (0.0208, 0.0826), (0.0290, 0.0800), (0.0390, 0.0801), (0.0492, 0.0846), (0.0560, 0.0935)],
        iris=(0.0350, 0.0938), iris_size=(0.0126, 0.0142), depth=0.0042, tilt=0.0,
        lash=[(0, 0.0004), (0.12, 0.0011), (0.45, 0.0025), (0.75, 0.0034), (0.92, 0.0032), (1, 0.0008)], wing=0.0042, wing_up=0.0016,
        colors=dict(dark="16305c", mid="2f74c4", light="8fd8f7", rim="0f1c3a", lash="2b1a22", lash_warm="6a3038"),
    ),
    "brow": dict(line=[(0.0150, 0.1135), (0.0260, 0.1168), (0.0390, 0.1194), (0.0510, 0.1184), (0.0580, 0.1148)], thick=0.0035, color="6a4a3e"),
    "mouth": dict(z=0.0405, half=0.0112, smile=0.0014, dip=0.0005, thick=0.00050, color="a04a48"),
    "skin": dict(base="ffece2", blush="f7a99a", lip="f0a196", shade="f3c0ae"),
}


def shape(**changes):
    """A copy of the base head with some entries replaced. Dicts are merged."""
    s = copy.deepcopy(BASE)
    for k, v in changes.items():
        s[k] = {**s[k], **v} if isinstance(v, dict) else v
    return s


class Head:
    def __init__(self, s):
        self.s = s
        t = np.array(s["rings"], float)
        self.t, self.rows = t[:, 0], t[:, 1:]

    # ---- the surface ------------------------------------------------------------------

    def bare(self, u, v):
        """The head before its features. u: angle from the front, -pi to pi. v: 0 under the jaw, 1 at the crown."""
        u, v = np.broadcast_arrays(np.asarray(u, float), np.asarray(v, float))
        zf, zs, zb, yf, yb, yc, w, pf, pb = np.moveaxis(pchip(self.t, self.rows, v), -1, 0)
        c, s = np.cos(u), np.sin(u)
        p = np.where(c > 0, pf, pb)
        # one power for x and y keeps the outline a superellipse; the two halves meet where it is widest
        k = (np.abs(c) ** p + np.abs(s) ** p + 1e-12) ** (-1 / p)
        x, d = w * s * k, c * k
        y = np.where(c > 0, yc + (yf - yc) * d, yc - (yb - yc) * d)
        a = np.abs(u)
        front = ramp(a, 0.10, np.pi / 2)
        z = np.where(a < np.pi / 2, zf + (zs - zf) * front, zs + (zb - zs) * ramp(a, np.pi / 2, np.pi))
        return np.stack([x, y, z], -1)

    def features(self, p):
        """How far each point of the front moves forward."""
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        out = np.zeros(x.shape)
        for bx, bz, rx, rz, push in self.s["brushes"]:
            out += push * bump(((x - bx) / rx) ** 2 + ((z - bz) / rz) ** 2)
        n = self.s["nose"]
        up = np.clip((z - n["tip"]) / (n["top"] - n["tip"]), 0, 1)
        ridge = n["bridge"] + (n["out"] - n["bridge"]) * (1 - up) ** 1.55
        ridge = ridge * ramp(z, n["top"] + 0.012, n["top"] - 0.012)
        ridge = np.where(z < n["tip"], n["out"] * np.exp(-((n["tip"] - z) / n["under"]) ** 2), ridge)
        wide = n["wide"] * (1 + 0.35 * bump(((z - n["tip"] + 0.001) / 0.006) ** 2)) * (1 + 0.5 * up)
        out += ridge * np.exp(-(x / wide) ** 2 * 0.9)
        out += 0.0018 * bump(((x - n["wing"]) / 0.0030) ** 2 + ((z - n["tip"] + 0.0015) / 0.0034) ** 2)
        return out * ramp(y, -0.015, -0.050)

    def at(self, u, v):
        p = self.bare(u, v)
        p = p.copy()
        p[..., 1] -= self.features(p)
        return p

    def find(self, x, z):
        """The place (u, v) on the front that shows at x, z."""
        x, z = np.asarray(x, float), np.asarray(z, float)
        if not hasattr(self, "_table"):
            uu, vv = np.meshgrid(np.linspace(-1.5, 1.5, 241), np.linspace(0.16, 0.95, 301))
            self._table = uu.ravel(), vv.ravel(), self.bare(uu, vv).reshape(-1, 3)
        uu, vv, p = self._table
        flat = np.stack([x.ravel(), z.ravel()], 1)
        i = np.array([np.argmin((p[:, 0] - a) ** 2 + (p[:, 2] - b) ** 2) for a, b in flat])
        u, v = uu[i].copy(), vv[i].copy()
        for _ in range(12):
            e = 1e-4
            q, qu, qv = self.bare(u, v), self.bare(u + e, v), self.bare(u, v + e)
            a, b = (qu[:, 0] - q[:, 0]) / e, (qv[:, 0] - q[:, 0]) / e
            c, d = (qu[:, 2] - q[:, 2]) / e, (qv[:, 2] - q[:, 2]) / e
            rx, rz = flat[:, 0] - q[:, 0], flat[:, 1] - q[:, 2]
            det = a * d - b * c
            det = np.where(np.abs(det) < 1e-9, 1e-9, det)
            u, v = u + np.clip((d * rx - b * rz) / det, -0.1, 0.1), v + np.clip((a * rz - c * rx) / det, -0.05, 0.05)
        return u.reshape(x.shape), v.reshape(x.shape)

    def front(self, x, z, push=0.0):
        """Points on the face seen at x, z; push moves them forward."""
        p = self.at(*self.find(x, z))
        p = np.stack([np.asarray(x, float), p[..., 1] - push, np.asarray(z, float)], -1)
        return p

    # ---- the eye's outline --------------------------------------------------------------

    def lids(self, n=28):
        e = self.s["eye"]
        up, low = spline(e["upper"], n), spline(e["lower"], n)
        if e["tilt"]:
            c, s = np.cos(e["tilt"]), np.sin(e["tilt"])
            mid = np.array(e["iris"])
            up, low = [(q - mid) @ np.array([[c, s], [-s, c]]) + mid for q in (up, low)]
        return up, low

    def shut(self, p, how=1.0):
        """Where points go when the eyes close: the upper lid comes down to just above the lower one."""
        up, low = self.lids(40)
        x, z = np.abs(p[..., 0]), p[..., 2]
        zu, zl = np.interp(x, up[:, 0], up[:, 1]), np.interp(x, low[:, 0], low[:, 1])
        aim = zl + 0.0012 + 0.10 * (zu - zl)   # both lids meet here
        within = ramp(x, up[0, 0] - 0.003, up[0, 0] + 0.002) * ramp(x, up[-1, 0] + 0.004, up[-1, 0] - 0.001)
        drop = (zu - aim) * np.where(z >= zu - 1e-4, ramp(z, zu + 0.013, zu), np.clip((z - aim) / np.maximum(zu - aim, 1e-6), 0, 1))
        rise = np.where(z <= zl + 1e-4, (aim - zl) * ramp(z, zl - 0.007, zl), 0)
        drop = np.where(z <= zl + 1e-4, -rise, drop)
        q = p.copy()
        q[..., 2] = z - drop * within * how * (p[..., 1] < -0.02)
        return q

    # ---- parts --------------------------------------------------------------------------

    def skin(self, around=58, up=60):
        """The skin with its two openings. Triangles; the picture is laid out by u and v, wider at the front."""
        a = np.linspace(-1, 1, around + 1)
        us = np.sign(a) * np.pi * (0.42 * np.abs(a) + 0.58 * np.abs(a) ** 2.6)
        vs = np.interp(np.linspace(0, 1, up + 1), np.linspace(0, 1, 9), [0, 0.15, 0.24, 0.35, 0.45, 0.55, 0.66, 0.84, 1])
        uu, vv = np.meshgrid(us, vs)
        rim_up, rim_low = self.lids(26)
        rim = np.vstack([rim_up, rim_low[-2:0:-1]])
        mid = rim.mean(0)
        loops = []
        for grow in (0.0, 0.0011, 0.0026):
            d = rim - np.roll(rim, 1, 0)
            nrm = np.stack([d[:, 1], -d[:, 0]], 1)
            nrm = nrm + np.roll(nrm, -1, 0)
            nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-12
            nrm *= np.sign(((rim - mid) * nrm).sum(1, keepdims=True))
            loops.append(rim + nrm * grow)
        pts, edges = [], []
        gx = self.bare(uu, vv)
        near = away(loops[-1], np.abs(gx[..., 0]), gx[..., 2], True) < 0.0014
        near |= inside(loops[-1], np.abs(gx[..., 0]), gx[..., 2])
        near &= gx[..., 1] < -0.02
        for i in range(uu.shape[0]):
            for j in range(uu.shape[1]):
                if not near[i, j]:
                    pts.append((uu[i, j], vv[i, j]))
        holes = []
        for side in (1, -1):
            for k, l in enumerate(loops):
                u, v = self.find(l[:, 0] * side, l[:, 1])
                base = len(pts)
                pts += list(zip(u, v))
                edges += [(base + i, base + (i + 1) % len(l)) for i in range(len(l))]
                if k == 0:
                    holes.append(np.stack([u, v], 1))
        S = 6.0   # u spans more than v; stretch v so triangles come out even
        co, _, tris, *_ = delaunay_2d_cdt([Vector((a, b * S)) for a, b in pts], edges, [], 0, 1e-7)
        uv = np.array([(c.x, c.y / S) for c in co])
        tris = np.array(tris)
        c = uv[tris].mean(1)
        cut = inside(holes[0], c[:, 0], c[:, 1]) | inside(holes[1], c[:, 0], c[:, 1])
        tris = tris[~cut]
        p = self.at(uv[:, 0], uv[:, 1])
        n = np.cross(p[tris[:, 1]] - p[tris[:, 0]], p[tris[:, 2]] - p[tris[:, 0]])
        out = p[tris].mean(1) - np.array([0, 0.01, 0.11])
        if np.median((n * out).sum(1)) < 0:
            tris = tris[:, ::-1]
        return Part("face", p, tris, np.stack([self.across(uv[:, 0]), uv[:, 1]], 1), blink=self.shut(p))

    @staticmethod
    def across(u):
        a = np.abs(u) / np.pi
        return 0.5 + 0.5 * np.sign(u) * a ** 0.6

    def skin_picture(self, size=1024):
        c = self.s["skin"]
        t = (np.arange(size) + 0.5) / size
        a = (t - 0.5) * 2
        u = np.sign(a) * np.pi * np.abs(a) ** (1 / 0.6)
        uu, vv = np.meshgrid(u, t)
        p = self.at(uu, vv)
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        front = ramp(y, -0.02, -0.05)
        col = np.broadcast_to(rgb(c["base"]), x.shape + (3,)).copy()
        e = self.s["eye"]
        ex = e["iris"][0]
        blush = 0.17 * bump(((x - ex - 0.006) / 0.017) ** 2 + ((z - 0.068) / 0.0095) ** 2)
        col = mix(col, rgb(c["blush"]), blush * front)
        n = self.s["nose"]
        col = mix(col, rgb(c["blush"]), 0.20 * bump((x / 0.006) ** 2 + ((z - n["tip"]) / 0.005) ** 2) * front)
        up, low = self.lids(40)
        zu = np.interp(x, up[:, 0], up[:, 1])
        lid = np.exp(-(np.clip(z - zu, 0, 1) / 0.0045) ** 2) * (z > zu - 0.004) * ramp(x, up[0, 0] - 0.002, up[0, 0] + 0.006) * ramp(x, up[-1, 0] + 0.006, up[-1, 0] - 0.002)
        col = mix(col, rgb(c["shade"]), 0.55 * lid * front)
        m = self.s["mouth"]
        lip = bump((x / (m["half"] * 0.62)) ** 4 + ((z - m["z"] + 0.0034) / 0.0024) ** 2)
        col = mix(col, rgb(c["lip"]), 0.42 * lip * front)
        under = ramp(vv, 0.17, 0.10)
        col = mix(col, rgb(c["shade"]), 0.75 * under)
        return np.dstack([np.clip(col, 0, 1), np.ones(x.shape)])[::-1]

    def eye(self):
        """The left eye: white, iris, lashes, crease. Mirror the parts for the right one."""
        e, parts = self.s["eye"], []
        up, low = self.lids(26)
        col = {k: rgb(v) for k, v in e["colors"].items()}
        deep = e["depth"]
        rim = np.vstack([up, low[-2:0:-1]])
        mid = rim.mean(0)
        away_ = lambda p: np.stack([p[:, 0], p[:, 1] - 0.0, p[:, 2]], 1)

        # The white lies in a shallow bowl behind the opening.
        rings, n = [0, 0.35, 0.7, 0.95, 1.12], len(rim)
        v, back = [], []
        for r in rings:
            q = mid + (rim - mid) * r
            p = self.front(q[:, 0], q[:, 1], -(deep + 0.0012 * (1 - min(r, 1) ** 2)))
            v.append(p)
        v = np.vstack(v)
        lo, hi = rim.min(0) - 0.003, rim.max(0) + 0.003
        uv = np.stack([(v[:, 0] - lo[0]) / (hi[0] - lo[0]), (v[:, 2] - lo[1]) / (hi[1] - lo[1])], 1)
        hide = v.copy()
        hide[:, 1] += 0.006
        parts.append(Part("eye_white", v, grid_faces(len(rings), n, True), uv, self.white_picture(lo, hi, up, low, col), blink=hide))

        # The iris is a shallow dish that shows its lower part and tucks under the upper lid.
        ix, iz = e["iris"]
        rx, rz = e["iris_size"]
        a = np.linspace(0, 2 * np.pi, 32, endpoint=False)
        v = []
        for r in (0.0, 0.5, 1.0):
            q = np.stack([ix + rx * r * np.cos(a), iz + rz * r * np.sin(a)], 1)
            v.append(self.front(q[:, 0], q[:, 1], -(deep - 0.0010)))
        v = np.vstack(v)
        uv = np.stack([0.5 + (v[:, 0] - ix) / rx * 0.47, 0.5 + (v[:, 2] - iz) / rz * 0.47], 1)
        hide = v.copy()
        hide[:, 1] += 0.006
        parts.append(Part("eye_iris", v, grid_faces(3, 32, True), uv, self.iris_picture(col), blink=hide))

        # Upper lashes: a thick stroke that swells outward and ends in a short wing.
        k = 34
        line = spline(e["upper"], k)
        t = np.linspace(0, 1, k)
        d = np.gradient(line, axis=0)
        nrm = np.stack([-d[:, 1], d[:, 0]], 1)
        nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
        thick = pchip(*np.array(e["lash"]).T, t)
        inner, outer = line - nrm * 0.0007, line + nrm * thick[:, None]
        tip = line[-1] + np.array([e["wing"], e["wing_up"]])
        w = ramp(t, 0.70, 1.0)[:, None]
        outer = outer + (tip - outer[-1]) * w ** 2
        inner = inner + (tip - inner[-1]) * w ** 3
        a = self.front(inner[:, 0], inner[:, 1], -0.0016)
        b = self.front(inner[:, 0] * 0.4 + outer[:, 0] * 0.6, inner[:, 1] * 0.4 + outer[:, 1] * 0.6, 0.0011)
        c = self.front(outer[:, 0], outer[:, 1], 0.0004)
        v = np.vstack([a, b, c])
        uv = np.vstack([np.stack([t, np.full(k, y)], 1) for y in (0.05, 0.5, 0.95)])
        parts.append(Part("eye_line", v, grid_faces(3, k), uv, self.lash_picture(col), blink=self.lash_shut(v, line)))

        # The crease above the lid, and a light lower lash at the outer half.
        def stroke(pts, width, lo_=0.0, hi_=1.0, push=0.0005):
            q = spline(pts, 40)[int(lo_ * 39):int(hi_ * 39) + 1]
            s = np.linspace(0, 1, len(q))
            dd = np.gradient(q, axis=0)
            nn = np.stack([-dd[:, 1], dd[:, 0]], 1)
            nn /= np.linalg.norm(nn, axis=1, keepdims=True)
            wd = width * np.sin(np.pi * np.clip(s, 0.02, 0.98)) ** 0.6
            p1, p2 = q - nn * wd[:, None] / 2, q + nn * wd[:, None] / 2
            v_ = np.vstack([self.front(p1[:, 0], p1[:, 1], push), self.front(p2[:, 0], p2[:, 1], push)])
            return v_, grid_faces(2, len(q)), np.vstack([np.stack([s, np.full(len(q), y)], 1) for y in (0.1, 0.9)])
        crease = spline(e["upper"], 40) + np.array([0.0005, 0.0060])
        v, f, uv = stroke(crease, 0.0006, 0.22, 0.90)
        parts.append(Part("eye_line", v, f, uv * [1, 0] + [0, 0.05], None, blink=self.shut(v)))
        v, f, uv = stroke(e["lower"], 0.0011, 0.42, 1.0, 0.0006)
        parts.append(Part("eye_line", v, f, uv * [1, 0] + [0, 0.05], None, blink=v.copy()))
        return parts

    def lash_shut(self, v, line):
        """The lashes ride down with the lid's edge."""
        up, low = self.lids(40)
        x = np.clip(v[:, 0], up[0, 0], up[-1, 0])
        zu, zl = np.interp(x, up[:, 0], up[:, 1]), np.interp(x, low[:, 0], low[:, 1])
        q = v.copy()
        q[:, 2] -= (zu - (zl + 0.0012 + 0.10 * (zu - zl)))
        return q

    def white_picture(self, lo, hi, up, low, col, size=256):
        t = (np.arange(size) + 0.5) / size
        x, z = np.meshgrid(lo[0] + t * (hi[0] - lo[0]), lo[1] + t * (hi[1] - lo[1]))
        zu = np.interp(x, up[:, 0], up[:, 1])
        c = np.broadcast_to(rgb("fbf7f6"), x.shape + (3,)).copy()
        shade = ramp(zu - z, 0.0085, 0.0035)
        c = mix(c, rgb("b9b3cc"), 0.85 * shade)
        c = mix(c, rgb("e9b9b0"), 0.5 * ramp(x, up[0, 0] + 0.004, up[0, 0]))
        return np.dstack([np.clip(c, 0, 1), np.ones(x.shape)])[::-1]

    def iris_picture(self, col, size=512):
        t = ((np.arange(size) + 0.5) / size - 0.5) / 0.47
        x, z = np.meshgrid(t, t)
        r, a = np.hypot(x, z), np.arctan2(z, x)
        c = mix(np.broadcast_to(col["mid"], x.shape + (3,)), col["dark"], ramp(z, -0.10, 0.75))
        c = mix(c, col["light"], 0.95 * ramp(z, -0.05, -0.80) * ramp(r, 0.98, 0.70))
        rays = 0.5 + 0.5 * np.sin(a * 34 + 2.0 * np.sin(a * 7)) * np.sin(a * 13 + 1)
        c = mix(c, col["light"], 0.30 * rays * ramp(r, 0.30, 0.55) * ramp(r, 0.90, 0.70) * ramp(z, 0.45, -0.35))
        c = mix(c, col["dark"], 0.35 * (1 - rays) * ramp(r, 0.45, 0.75) * ramp(z, 0.5, -0.3))
        c = mix(c, col["rim"], 0.9 * ramp(r, 0.84, 0.95))
        pr = np.hypot(x / 0.36, (z - 0.02) / 0.42)
        c = mix(c, col["rim"], ramp(pr, 1.10, 0.92))
        c = mix(c, col["mid"], 0.55 * ramp(np.abs(pr - 1.28), 0.13, 0.03) * ramp(z, 0.4, -0.2))
        c = mix(c, col["rim"], 0.55 * ramp(z, 0.42, 0.78))
        big = np.hypot((x + 0.34) / 0.23, (z - 0.40) / 0.20)
        c = mix(c, rgb("ffffff"), ramp(big, 1.06, 0.94))
        small = np.hypot((x - 0.36) / 0.105, (z + 0.42) / 0.105)
        c = mix(c, rgb("ffffff"), 0.92 * ramp(small, 1.10, 0.90))
        alpha = ramp(r, 1.0, 0.965)
        return np.dstack([np.clip(c, 0, 1), alpha])[::-1]

    def lash_picture(self, col, size=128):
        t = (np.arange(size) + 0.5) / size
        x, y = np.meshgrid(t, t)
        c = mix(np.broadcast_to(col["lash"], x.shape + (3,)), col["lash_warm"], 0.75 * ramp(y, 0.62, 1.0) * ramp(np.abs(x - 0.45), 0.5, 0.1))
        return np.dstack([c, np.ones(x.shape)])[::-1]

    def brow(self):
        b = self.s["brow"]
        q = spline(b["line"], 24)
        t = np.linspace(0, 1, 24)
        d = np.gradient(q, axis=0)
        n = np.stack([-d[:, 1], d[:, 0]], 1)
        n /= np.linalg.norm(n, axis=1, keepdims=True)
        w = b["thick"] * pchip([0, 0.06, 0.35, 0.75, 1], [0.35, 0.85, 1.0, 0.65, 0.04], t)
        a, c = q - n * w[:, None] * 0.5, q + n * w[:, None] * 0.5
        v = np.vstack([self.front(a[:, 0], a[:, 1], 0.0009), self.front(c[:, 0], c[:, 1], 0.0009)])
        uv = np.vstack([np.stack([t, np.full(24, y)], 1) for y in (0.1, 0.9)])
        pic = np.broadcast_to(np.append(rgb(b["color"]), 1), (16, 16, 4)).copy()
        return Part("brow", v, grid_faces(2, 24), uv, pic, blink=v.copy())

    def mouth(self):
        m = self.s["mouth"]
        n = 31
        t = np.linspace(-1, 1, n)
        x = t * m["half"]
        z = m["z"] + m["smile"] * np.abs(t) ** 2.4 - m["dip"] * bump((t / 0.22) ** 2) + 0.0004 * bump(((np.abs(t) - 0.35) / 0.2) ** 2)
        w = m["thick"] * (0.55 + 0.45 * bump((t / 0.35) ** 2) + 0.9 * ramp(np.abs(t), 0.80, 0.95)) * ramp(np.abs(t), 1.0, 0.93)
        w = np.maximum(w, 0.00005)
        v = np.vstack([self.front(x, z - w, 0.0006), self.front(x, z + w, 0.0006)])
        uv = np.vstack([np.stack([(t + 1) / 2, np.full(n, y)], 1) for y in (0.1, 0.9)])
        pic = np.broadcast_to(np.append(rgb(m["color"]), 1), (16, 16, 4)).copy()
        return Part("mouth", v, grid_faces(2, n), uv, pic, blink=v.copy())

    def parts(self):
        skin = self.skin()
        skin.picture = self.skin_picture()
        out = [skin, self.mouth()]
        for p in self.eye() + [self.brow()]:
            out += [p, p.mirrored()]
        return out
