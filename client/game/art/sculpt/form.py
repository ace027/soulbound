"""Curves and small helpers every sculpted part uses. All arrays are numpy; metres; faces look to -Y; +X is the character's left."""
import numpy as np


def ease(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def ramp(x, a, b):
    """0 at a, 1 at b, smooth between; a may be larger than b."""
    return ease((np.asarray(x, float) - a) / (b - a))


def bump(d2):
    return np.exp(-d2)


def pchip(xs, ys, x):
    """Smooth curve through points that never overshoots them. ys may hold several columns."""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float)
    x = np.clip(np.asarray(x, float), xs[0], xs[-1])
    flat = ys.ndim == 1
    if flat:
        ys = ys[:, None]
    h = np.diff(xs)[:, None]
    d = np.diff(ys, axis=0) / h
    m = np.zeros_like(ys)
    m[0], m[-1] = d[0], d[-1]
    if len(xs) > 2:
        w1, w2 = 2 * h[1:] + h[:-1], h[1:] + 2 * h[:-1]
        same = d[:-1] * d[1:] > 0
        with np.errstate(divide="ignore", invalid="ignore"):
            hm = (w1 + w2) / (w1 / d[:-1] + w2 / d[1:])
        m[1:-1] = np.where(same, hm, 0)
    i = np.clip(np.searchsorted(xs, x, side="right") - 1, 0, len(xs) - 2)
    t = ((x - xs[i]) / h[i, 0])[..., None]
    hh = h[i, 0][..., None]
    a, b = ys[i], ys[i + 1]
    r = (1 + 2 * t) * (1 - t) ** 2 * a + t * (1 - t) ** 2 * hh * m[i] + t * t * (3 - 2 * t) * b + t * t * (t - 1) * hh * m[i + 1]
    return r[..., 0] if flat else r


def spline(points, n, closed=False):
    """n points along a soft curve through the given ones, evenly spaced."""
    p = np.asarray(points, float)
    k = len(p)
    if closed:
        q = np.vstack([p[-1], p, p[0], p[1]])
        spans = k
    else:
        q = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
        spans = k - 1
    out = []
    for i in range(spans):
        a, b, c, d = q[i:i + 4]
        # centripetal spacing keeps uneven points from looping
        t0 = 0
        t1 = t0 + max(np.linalg.norm(b - a), 1e-9) ** 0.5
        t2 = t1 + max(np.linalg.norm(c - b), 1e-9) ** 0.5
        t3 = t2 + max(np.linalg.norm(d - c), 1e-9) ** 0.5
        t = np.linspace(t1, t2, 24, endpoint=False)[:, None]
        a1 = (t1 - t) / (t1 - t0) * a + (t - t0) / (t1 - t0) * b
        a2 = (t2 - t) / (t2 - t1) * b + (t - t1) / (t2 - t1) * c
        a3 = (t3 - t) / (t3 - t2) * c + (t - t2) / (t3 - t2) * d
        b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
        b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
        out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    out = np.vstack(out + [p[:1] if closed else p[-1:]])
    s = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(out, axis=0), axis=1))])
    at = np.linspace(0, s[-1], n + 1)[:-1] if closed else np.linspace(0, s[-1], n)
    return np.stack([np.interp(at, s, out[:, j]) for j in range(p.shape[1])], 1)


def inside(poly, x, y):
    """Which points lie in a polygon."""
    r = np.zeros(np.broadcast(x, y).shape, bool)
    for (x0, y0), (x1, y1) in zip(poly, np.roll(poly, -1, 0)):
        if y0 != y1:
            r ^= ((y0 > y) != (y1 > y)) & (x < (x1 - x0) * (y - y0) / (y1 - y0) + x0)
    return r


def away(line, x, y, closed=False):
    """Distance from points to a line of segments in the plane."""
    x, y = np.asarray(x, float), np.asarray(y, float)
    best = np.full(np.broadcast(x, y).shape, 1e9)
    seq = zip(line, np.roll(line, -1, 0)) if closed else zip(line[:-1], line[1:])
    for (x0, y0), (x1, y1) in seq:
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((x - x0) * dx + (y - y0) * dy) / max(dx * dx + dy * dy, 1e-18), 0, 1)
        best = np.minimum(best, np.hypot(x - x0 - t * dx, y - y0 - t * dy))
    return best


def rgb(hexcode):
    return np.array([int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def mix(a, b, t):
    t = np.asarray(t, float)
    if np.ndim(a) and np.ndim(t) and np.ndim(t) != np.ndim(a) or (np.ndim(t) and np.ndim(b) == 1):
        t = t[..., None]
    return a + (b - a) * t


class Part:
    """One piece of the model under one material: points, faces, a place in its picture, and where each point goes when the eyes close. line: how much of the ink line each point gets, 0 to 1."""

    def __init__(self, name, verts, faces, uv, picture=None, normals=None, blink=None, weights=None, line=None):
        self.name, self.verts, self.faces = name, np.asarray(verts, float), [tuple(int(i) for i in f) for f in faces]
        self.uv = np.asarray(uv, float)
        self.picture, self.normals, self.blink, self.weights = picture, normals, blink, weights
        self.line = line

    def mirrored(self):
        flip = np.array([-1, 1, 1])
        return Part(self.name, self.verts * flip, [f[::-1] for f in self.faces], self.uv, self.picture,
                    None if self.normals is None else self.normals * flip, None if self.blink is None else self.blink * flip, self.weights, self.line)


def grid_faces(rows, cols, wrap=False, base=0):
    """Quads between points laid out row by row."""
    out = []
    for i in range(rows - 1):
        for j in range(cols if wrap else cols - 1):
            k = (j + 1) % cols
            out.append((base + i * cols + j, base + i * cols + k, base + (i + 1) * cols + k, base + (i + 1) * cols + j))
    return out
