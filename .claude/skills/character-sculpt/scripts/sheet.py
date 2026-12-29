"""Reads a drawn character sheet and checks a sculpt against it.

blender -b --python-exit-code 1 -P sheet.py -- split <sheet.png> <folder>
    Finds every figure on the sheet's plain ground. For each one, from left to right and top to bottom, it writes N.png (cut out),
    N-ruled.png (with a ruler: a line every 5% of the height, a stronger one every 10%) and N.txt (its outline as numbers).
blender -b --python-exit-code 1 -P sheet.py -- compare <N.png> <view.png> <out.png>
    Lays a sculpt's flat view over a cut-out figure, both scaled to one height, and says at which heights the outlines differ.
    In the picture, blue is only in the drawing, red is only in the sculpt.

Heights are shares of the figure's own height, 0 at the bottom and 1 at the top. Widths are shares of that same height.
"""
import os
import sys

import bpy
import numpy as np

FONT = {c: [int(r) for r in rows] for c, rows in zip("0123456789", ("75557", "26227", "71747", "71717", "55711", "74717", "74757", "71222", "75757", "75717"))}


def load(path, most=1600):
    im = bpy.data.images.load(os.path.abspath(path), check_existing=False)
    im.colorspace_settings.name = "Non-Color"   # keep the painted values
    w, h = im.size
    if max(w, h) > most:
        k = most / max(w, h)
        im.scale(round(w * k), round(h * k))
        w, h = im.size
    x = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(x)
    return x.reshape(h, w, 4)[::-1].copy()


def save(path, x):
    x = np.concatenate([x[..., :3], np.ones(x.shape[:2] + (1,)) if x.shape[2] == 3 else x[..., 3:4]], 2)
    im = bpy.data.images.new("out", x.shape[1], x.shape[0], alpha=True)
    im.colorspace_settings.name = "Non-Color"
    im.pixels.foreach_set(x[::-1].astype(np.float32).ravel())
    im.filepath_raw, im.file_format = os.path.abspath(path), "PNG"
    im.save()


def soft(x, r):
    """A box blur."""
    for axis in (0, 1):
        p = np.pad(x, [(r + 1, r) if a == axis else (0, 0) for a in range(2)], mode="edge")
        c = np.cumsum(p, axis, dtype=np.float64)
        n = x.shape[axis]
        x = (np.take(c, range(2 * r + 1, 2 * r + 1 + n), axis) - np.take(c, range(n), axis)) / (2 * r + 1)
    return x


def islands(m):
    """Connected areas of a mask: a picture of numbers, and how many pixels each has."""
    up, runs = [], []
    def root(i):
        while up[i] != i:
            up[i] = up[up[i]]
            i = up[i]
        return i
    last = []
    for y in range(m.shape[0]):
        e = np.flatnonzero(np.diff(np.concatenate([[0], m[y].astype(np.int8), [0]])))
        now = []
        for a, b in zip(e[::2], e[1::2]):
            i = len(up)
            up.append(i)
            for c, d, j in last:
                if c < b and a < d:
                    up[root(i)] = root(j)
            now.append((a, b, i))
            runs.append((y, a, b, i))
        last = now
    out, size = np.zeros(m.shape, int), {}
    for y, a, b, i in runs:
        r = root(i) + 1
        out[y, a:b] = r
        size[r] = size.get(r, 0) + b - a
    return out, size


def figure(x):
    """What is not ground. The ground is the color around the edge of the picture, or whatever is clear."""
    if x[..., 3].min() < 0.5:
        m = x[..., 3] > 0.5
    else:
        edge = np.concatenate([x[:6, :, :3].reshape(-1, 3), x[-6:, :, :3].reshape(-1, 3), x[:, :6, :3].reshape(-1, 3), x[:, -6:, :3].reshape(-1, 3)])
        ground = np.median(edge, 0)
        off = np.abs(x[..., :3] - ground).max(2)
        noise = np.percentile(np.abs(edge - ground).max(1), 95)   # paper grain, brush marks, a scan's uneven light
        m = soft(off, 1) > max(0.05, 1.6 * noise)
    # ground that the outside can't reach is part of the figure when it is small: gray cloth, not the gap between arm and body
    n, size = islands(~m)
    rim = set(np.unique(np.concatenate([n[0], n[-1], n[:, 0], n[:, -1]])))
    small = [i for i, s in size.items() if i not in rim and s < 0.0004 * m.size]
    return m | np.isin(n, small)


def box(m):
    y, x = np.flatnonzero(m.any(1)), np.flatnonzero(m.any(0))
    return y[0], y[-1] + 1, x[0], x[-1] + 1


def ruled(x):
    h, w = x.shape[:2]
    k = max(1, round(900 / h))
    x = np.repeat(np.repeat(x[..., :3], k, 0), k, 1)
    h, w = x.shape[:2]
    side = 70
    out = np.ones((h + 20, w + side, 3), np.float32)
    out[10:10 + h, side:] = x
    for i in range(21):
        y = min(10 + round((1 - i / 20) * h), h + 19)
        strong = i % 2 == 0
        out[y, side - (30 if strong else 15):] = out[y, side - (30 if strong else 15):] * 0.4 + np.array([0.9, 0.1, 0.1]) * 0.6 if strong else out[y, side - 15:] * 0.7 + np.array([0.1, 0.3, 0.9]) * 0.3
        if strong:
            text, px = str(i * 5), 3
            for c, ch in enumerate(text):
                for r, bits in enumerate(FONT[ch]):
                    for b in range(3):
                        if bits >> (2 - b) & 1:
                            yy, xx = np.clip(y - 7, 0, h + 5) + r * px, 2 + c * 4 * px + b * px
                            out[yy:yy + px, xx:xx + px] = 0
    return out


def outline(m, rows=41):
    """At even heights: the stretches the figure covers, from left to right, as shares of its height off its middle line."""
    h = m.shape[0]
    mid = middle(m)
    out = []
    for i in range(rows):
        t = i / (rows - 1)
        y = min(int((1 - t) * h), h - 1)
        e = np.flatnonzero(np.diff(np.concatenate([[0], m[y].astype(np.int8), [0]])))
        out.append((t, [((a - mid) / h, (b - mid) / h) for a, b in zip(e[::2], e[1::2]) if b - a > 0.004 * h]))
    return out


def middle(m):
    ys = np.flatnonzero(m.any(1))
    first, last = m.argmax(1)[ys], m.shape[1] - m[:, ::-1].argmax(1)[ys]
    return float(np.median((first + last) / 2))


def split(path, folder):
    os.makedirs(folder, exist_ok=True)
    x = load(path, 4000)
    m = figure(x)
    r = max(1, round(max(m.shape) * 0.004))
    n, size = islands(soft(m.astype(float), r) > 0.02)   # loose hair and drawn marks stay with their figure
    least = 0.08 * max(size.values())
    found = []
    for i, s in size.items():
        if s < least:
            continue
        own = (n == i) & m
        if own.any():
            found.append((box(own), own))
    found.sort(key=lambda f: f[0][0])
    rows = []
    for f in found:   # figures whose middles overlap in height stand in one row
        if rows and f[0][0] < np.mean([g[0][1] + g[0][0] for g in rows[-1]]) / 2:
            rows[-1].append(f)
        else:
            rows.append([f])
    k = 0
    for row in rows:
        for (y0, y1, x0, x1), own in sorted(row, key=lambda f: f[0][2]):
            k += 1
            cut, mine = x[y0:y1, x0:x1].copy(), own[y0:y1, x0:x1]
            cut[..., 3] = mine
            save(f"{folder}/{k}.png", cut)
            save(f"{folder}/{k}-ruled.png", ruled(cut))
            with open(f"{folder}/{k}.txt", "w") as t:
                print("height  covered stretches (left:right off the middle line)", file=t)
                for at, runs in outline(mine):
                    print(f"{at:.3f}   " + "  ".join(f"{a:+.3f}:{b:+.3f}" for a, b in runs), file=t)
            print(f"figure {k}: {x1 - x0} x {y1 - y0} pixels, {(x1 - x0) / (y1 - y0):.3f} as wide as it is tall")


def to_height(x, m, h):
    y0, y1, x0, x1 = box(m)
    k = (y1 - y0) / h
    w = round((x1 - x0) / k)
    yy, xx = np.minimum((y0 + (np.arange(h) + 0.5) * k).astype(int), y1 - 1), np.minimum((x0 + (np.arange(w) + 0.5) * k).astype(int), x1 - 1)
    return x[yy][:, xx], m[yy][:, xx]


def compare(drawn, view, out, h=1000):
    a, b = load(drawn, 4000), load(view, 4000)
    a, ma = to_height(a, figure(a), h)
    b, mb = to_height(b, figure(b), h)
    w = ma.shape[1] + 2 * mb.shape[1]
    A, MA = np.ones((h, w, 3), np.float32) * 0.85, np.zeros((h, w), bool)
    s = mb.shape[1]
    MA[:, s:s + ma.shape[1]] = ma
    A[:, s:s + ma.shape[1]] = np.where(ma[..., None], a[..., :3], 0.85)
    def best(mb_):
        top = (-1, 0)
        rough = [(np.logical_and(MA[::4, d:d + s], mb_[::4]).sum(), d) for d in range(0, w - s, 4)]
        near = max(rough)[1]
        for d in range(max(0, near - 6), min(w - s, near + 7)):
            top = max(top, (int(np.logical_and(MA[:, d:d + s], mb_).sum()), d))
        return top
    here, turned = best(mb), best(mb[:, ::-1])
    if turned[0] > here[0] * 1.03:
        print("The drawing looks the other way: the sculpt's view was mirrored.")
        mb, here = mb[:, ::-1], turned
    MB = np.zeros((h, w), bool)
    MB[:, here[1]:here[1] + s] = mb
    print(f"The outlines share {np.logical_and(MA, MB).sum() / np.logical_or(MA, MB).sum():.1%} of the area they cover together.")
    print("height  left edge  right edge   (sculpt minus drawing, share of the height; + means the sculpt reaches further out)")
    ea, eb = [np.stack([np.where(q.any(1), q.argmax(1), -1), np.where(q.any(1), w - q[:, ::-1].argmax(1), -1)], 1) for q in (MA, MB)]
    for i in range(20, -1, -1):
        y0, y1 = max(0, int((1 - i / 20) * h) - 8), min(h, int((1 - i / 20) * h) + 8)
        ok = (ea[y0:y1, 0] >= 0) & (eb[y0:y1, 0] >= 0)
        if ok.any():
            l, r = np.median((ea - eb)[y0:y1, 0][ok]) / h, np.median((eb - ea)[y0:y1, 1][ok]) / h
            print(f"{i / 20:.2f}    {l:+.3f}{' *' if abs(l) > 0.012 else '  '}   {r:+.3f}{' *' if abs(r) > 0.012 else ''}")
    c = A * 0.55 + 0.45
    c[MA & ~MB] = c[MA & ~MB] * 0.35 + np.array([0.15, 0.35, 1.0]) * 0.65
    c[MB & ~MA] = c[MB & ~MA] * 0.35 + np.array([1.0, 0.2, 0.15]) * 0.65
    y0, y1, x0, x1 = box(MA | MB)
    save(out, c[:, max(0, x0 - 20):x1 + 20])


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    {"split": split, "compare": compare}[a[0]](*a[1:])
