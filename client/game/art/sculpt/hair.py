"""Hair: tapering locks laid over the skull, each with its own strip of a shared picture.

A lock follows a few points, given as (angle from the front, height angle, distance off the skull) or as plain x, y, z.
"""
import numpy as np

from .form import *

SIDES = np.array([(-1.0, 0.0), (-0.5, 0.80), (0.0, 1.0), (0.5, 0.80), (1.0, 0.0), (0.0, -0.40)])   # across, out


class Skull:
    """The head without its features, asked by direction."""

    def __init__(self, head, center=(0, 0.010, 0.130)):
        self.c = np.array(center, float)
        uu, vv = np.meshgrid(np.linspace(-np.pi, np.pi, 181), np.linspace(0.02, 0.999, 160))
        p = head.bare(uu, vv).reshape(-1, 3) - self.c
        r = np.linalg.norm(p, axis=1)
        az, el = np.arctan2(p[:, 0], -p[:, 1]), np.arcsin(p[:, 2] / r)
        self.az, self.el = np.radians(np.arange(-180, 181, 5)), np.radians(np.arange(-90, 91, 5))
        self.grid = np.zeros((len(self.el), len(self.az)))
        d = np.stack([np.cos(el) * np.sin(az), -np.cos(el) * np.cos(az), np.sin(el)], 1)
        for i, e in enumerate(self.el):
            for j, a in enumerate(self.az):
                k = np.array([np.cos(e) * np.sin(a), -np.cos(e) * np.cos(a), np.sin(e)])
                w = np.exp((d @ k - 1) * 900)
                self.grid[i, j] = (w * r).sum() / max(w.sum(), 1e-12) if w.sum() > 1e-6 else r[np.argmax(d @ k)]

    def radius(self, d):
        az, el = np.arctan2(d[..., 0], -d[..., 1]), np.arcsin(np.clip(d[..., 2], -1, 1))
        a, e = (np.degrees(az) + 180) / 5, (np.degrees(el) + 90) / 5
        i, j = np.clip(e.astype(int), 0, len(self.el) - 2), np.clip(a.astype(int), 0, len(self.az) - 2)
        fe, fa = e - i, a - j
        g = self.grid
        return (g[i, j] * (1 - fa) + g[i, j + 1] * fa) * (1 - fe) + (g[i + 1, j] * (1 - fa) + g[i + 1, j + 1] * fa) * fe

    def on(self, az, el, lift=0.0):
        a, e = np.radians(az), np.radians(el)
        d = np.stack([np.cos(e) * np.sin(a), -np.cos(e) * np.cos(a), np.sin(e) * np.ones_like(a)], -1)
        return self.c + d * (self.radius(d) + np.asarray(lift))[..., None]

    def off(self, p):
        """How far points stand off the skull."""
        q = p - self.c
        r = np.linalg.norm(q, axis=-1)
        return r - self.radius(q / r[..., None])


class Hair:
    def __init__(self, head, color="4a3340", dark="2a1c2c", light="8a6468", shine="d9b0a4", band=(0.186, 0.013), seed=3, center=None, shade="b8a0c0"):
        self.skull = Skull(head) if center is None else Skull(head, center)
        self.shade = shade   # what the color is multiplied by where no light falls
        self.colors = dict(color=rgb(color), dark=rgb(dark), light=rgb(light), shine=rgb(shine))
        self.band, self.rnd, self.locks = band, np.random.default_rng(seed), []

    def lock(self, path, width, thick=None, taper=None, layer=0, clear=0.004, twist=0.0, steps=12, tip=0.0):
        """path: points as (az, el, lift), or as numpy arrays for plain x, y, z. width: at its widest, in metres. layer: 0 is the top one; deeper ones are painted darker."""
        pts = np.array([p if isinstance(p, np.ndarray) else self.skull.on(*map(float, p)) for p in path])
        c = spline(pts, steps + 1)
        t = np.linspace(0, 1, steps + 1)
        off = self.skull.off(c)
        out = c - self.skull.c
        low = np.clip((self.skull.c[2] - 0.02 - c[:, 2]) / 0.06, 0, 1)[:, None]
        out = out * np.array([1, 1, 1]) * (1 - low) + out * np.array([1, 1, 0.0]) * low
        out /= np.linalg.norm(out, axis=1, keepdims=True)
        need = np.clip(clear - off, 0, None)
        c = c + out * (need * (c[:, 2] > -0.02))[:, None]
        d = np.gradient(c, axis=0)
        d /= np.linalg.norm(d, axis=1, keepdims=True)
        out -= d * (out * d).sum(1, keepdims=True)
        out /= np.linalg.norm(out, axis=1, keepdims=True)
        side = np.cross(d, out)
        if twist:
            a = np.radians(twist) * t[:, None]
            side, out = side * np.cos(a) + out * np.sin(a), out * np.cos(a) - side * np.sin(a)
        w = pchip(*np.array(taper or [(0, 0.40), (0.18, 0.82), (0.40, 1.0), (0.62, 0.86), (0.82, 0.50), (1, tip)]).T, t) * width / 2
        h = np.minimum(w * 0.55, thick or 0.0065)
        v = c[:, None] + side[:, None] * (SIDES[None, :, 0:1] * w[:, None, None]) + out[:, None] * (SIDES[None, :, 1:2] * h[:, None, None])
        self.locks.append(dict(v=v, c=c, side=side, out=out, w=w, h=h, t=t, layer=layer, width=width))
        return self

    def clump(self, path, width, split=2, spread=8.0, short=0.22, sweep=0.0, flick=0.0, **k):
        """One big lock with smaller ones that part from it toward the tip. sweep: degrees the tip drifts round the head. flick: metres the tip turns out."""
        pts = spline(np.array(path, float) * [1, 1, 1000], 11) * [1, 1, 0.001]
        t = np.linspace(0, 1, 11)
        pts[:, 0] += sweep * t ** 2.2
        pts[:, 2] += flick * t ** 3
        self.lock([tuple(p) for p in pts], width, **k)
        for i in range(split):
            s = (-1) ** i * (0.7 + 0.3 * (i // 2 + 1)) * self.rnd.uniform(0.7, 1.2)
            end = 1 - short * self.rnd.uniform(0.3, 1.4)
            q = np.stack([np.interp(t * end, t, pts[:, j]) for j in range(3)], 1)
            q[:, 0] += s * spread * t ** 1.6
            q[:, 2] += (0.0025 if i % 2 else -0.0015) * t ** 0.5
            self.lock([tuple(p) for p in q], width * self.rnd.uniform(0.42, 0.68), **{**k, "layer": k.get("layer", 0) + (0 if i % 2 else 0.5)})
        return self

    # ---- the cap under the locks ------------------------------------------------------------

    def cap(self, line, lift=0.0045):
        """line: (angle from the front, lowest height angle) of the hairline, front to back."""
        n, m = 48, 14
        az = np.linspace(-180, 180, n + 1)
        low = pchip(*np.array(line, float).T, np.abs(az))
        rows = []
        for i in range(m):
            t = (i / (m - 1)) ** 0.8
            el = low + (89.97 - low) * t
            rows.append(self.skull.on(az, el, lift * ramp(t, -0.05, 0.12) + 0.0004))
        self._cap = np.array(rows)
        return self

    # ---- mesh and picture ---------------------------------------------------------------------

    def part(self, size=2048, round_=0.55):
        n, k = len(self.locks), len(SIDES)
        across = int(np.ceil(np.sqrt(n * 6)))
        down = int(np.ceil((n + 1) / across))
        cell = size // across, size // down
        pic = np.zeros((size, size, 4), np.float32)
        pic[..., :3], pic[..., 3] = self.colors["dark"], 1
        verts, faces, uv, normals, line, base = [], [], [], [], [], 0
        for j, l in enumerate(self.locks):
            x0, y0 = (j % across) * cell[0], (j // across) * cell[1]
            m = len(l["t"])
            v = l["v"].copy()
            # flat coordinates: the outer side fills the strip, the inner side reuses it
            s = np.array([0.04, 0.26, 0.5, 0.74, 0.96, 0.5])
            u = (x0 + 1 + s * (cell[0] - 2)) / size
            r = 1 - (y0 + 2 + l["t"] * (cell[1] - 4)) / size
            verts.append(v.reshape(-1, 3))
            uv.append(np.stack(np.broadcast_arrays(u[None, :], r[:, None]), -1).reshape(-1, 2))
            for i in range(m - 1):
                for a in range(k):
                    b = (a + 1) % k
                    faces.append((base + i * k + a, base + i * k + b, base + (i + 1) * k + b, base + (i + 1) * k + a))
            own = l["side"][:, None] * SIDES[None, :, 0:1] * 0.75 + l["out"][:, None] * SIDES[None, :, 1:2]
            own /= np.linalg.norm(own, axis=2, keepdims=True)
            big = v - self.skull.c
            big = big / np.linalg.norm(big, axis=2, keepdims=True)
            nrm = own * (1 - round_) + big * round_
            normals.append((nrm / np.linalg.norm(nrm, axis=2, keepdims=True)).reshape(-1, 3))
            line.append(np.repeat(0.62 * np.clip((l["w"] - 0.0005) / 0.0075, 0, 1), k))
            pic[y0:y0 + cell[1], x0:x0 + cell[0], :3] = self.paint(l, cell, j)
            base += m * k
        x0, y0 = (n % across) * cell[0], (n // across) * cell[1]
        if hasattr(self, "_cap"):
            m, q = self._cap.shape[:2]
            verts.append(self._cap.reshape(-1, 3))
            pic[y0:y0 + cell[1], x0:x0 + cell[0], :3] = self.paint_cap(cell)
            u = (x0 + 1 + np.linspace(0, 1, q) * (cell[0] - 2)) / size
            r = 1 - (y0 + 2 + np.linspace(1, 0, m) * (cell[1] - 4)) / size
            uv.append(np.stack(np.broadcast_arrays(u[None, :], r[:, None]), -1).reshape(-1, 2))
            faces += grid_faces(m, q, False, base)
            line.append(np.zeros(m * q))
            big = self._cap - self.skull.c
            normals.append((big / np.linalg.norm(big, axis=2, keepdims=True)).reshape(-1, 3))
        return Part("hair_" + self.shade, np.vstack(verts), faces, np.vstack(uv), pic, np.vstack(normals), line=np.concatenate(line))

    def paint_cap(self, cell):
        """The hair right on the skull. It shows in the partings, so it is a little darker and has strands of its own."""
        w, h = cell
        c, rnd = self.colors, np.random.default_rng(7)
        s, t = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
        col = np.broadcast_to(mix(c["dark"], c["color"], 0.62), s.shape + (3,)).copy()
        for i in range(90):
            line = np.exp(-((s - rnd.uniform(0, 1)) / rnd.uniform(0.002, 0.007)) ** 2)
            col = mix(col, c["color"] if i % 2 else c["dark"], rnd.uniform(0.2, 0.5) * line)
        return np.clip(col, 0, 1)

    def paint(self, l, cell, j):
        w, h = cell
        c, rnd = self.colors, np.random.default_rng(100 + j)
        s, t = np.meshgrid((np.arange(w) + 0.5) / w * 2 - 1, (np.arange(h) + 0.5) / h)
        z = np.interp(t, l["t"], l["c"][:, 2])
        col = np.broadcast_to(c["color"], s.shape + (3,)).copy()
        col = mix(col, c["dark"], 0.75 * ramp(t, 0.22, 0.0))
        col = mix(col, c["light"], 0.45 * ramp(t, 0.55, 1.0))
        # strands: a few long lines that start and stop
        for i in range(9):
            at, wide = rnd.uniform(-0.9, 0.9), rnd.uniform(0.03, 0.09)
            a, b = rnd.uniform(0.0, 0.35), rnd.uniform(0.6, 1.0)
            line = np.exp(-((s - at * (1 - 0.3 * t)) / wide) ** 2) * ramp(t, a, a + 0.15) * ramp(t, b, b - 0.2)
            col = mix(col, c["light"] if i % 3 == 2 else c["dark"], rnd.uniform(0.15, 0.38) * line)
        # the band of light, ragged like the end of a brush
        n = int(np.clip(l["width"] / 0.0024, 4, 18))
        tips = rnd.uniform(0.0, 1.0, n + 2) ** 1.6
        saw = np.interp((s + 1) / 2 * n, np.arange(n + 2), tips * np.where(np.arange(n + 2) % 2, 1.1, 0.45))
        mid, reach = self.band
        z = z + 0.007 * s * s
        above, below = z - mid, mid - z
        lit = ramp(above, reach * 0.8 * saw + 0.003, reach * 0.8 * saw - 0.001) * ramp(below, reach * 1.7 * saw + 0.005, reach * 1.7 * saw - 0.002)
        gap = ramp(np.abs(s), 0.98, 0.80)
        col = mix(col, c["shine"], 0.55 * lit * gap * (l["layer"] < 1))
        col = mix(col, c["dark"], min(0.30 * l["layer"], 0.7))
        return np.clip(col, 0, 1)
