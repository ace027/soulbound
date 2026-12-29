"""Solids described by distance: a function says how far a point is from the skin, negative inside.

Every function takes points as an (n, 3) array and returns n distances in metres. Solids join softly, clothes are the same solid grown a little.
"""
import bpy
import bmesh
import numpy as np

from .form import *

FAR = 0.25


def melt(a, b, k):
    """Join two solids with k metres of softness."""
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def carve(a, b, k=0.004):
    """a without b, with a rounded edge."""
    return -melt(-a, b, k)


def common(a, b, k=0.004):
    return -melt(-a, -b, k)


def mirror(p):
    q = p.copy()
    q[:, 0] = np.abs(q[:, 0])
    return q


def cuts(p, rows):
    """A trunk from level cuts: (z, half width, front, back, middle y, squareness)."""
    rows = np.array(rows, float)
    z = np.clip(p[:, 2], rows[0, 0], rows[-1, 0])
    w, f, b, yc, e = pchip(rows[:, 0], rows[:, 1:], z).T
    x, y = p[:, 0], p[:, 1] - yc
    d = np.where(y < 0, f, b)
    r = np.hypot(x, y)
    k = ((np.abs(x) / w) ** e + (np.abs(y) / d) ** e) ** (1 / e)
    flat = np.where(k > 1e-6, r * (1 - 1 / np.maximum(k, 1e-6)), -np.minimum(w, d))
    over = np.maximum(rows[0, 0] - p[:, 2], p[:, 2] - rows[-1, 0])
    return np.where(over > 0, np.hypot(np.maximum(flat, 0), over) + np.minimum(np.maximum(flat, over), 0), np.maximum(flat, -0.1))


def limb(p, path, rows, up=(0, -1, 0), n=36, reach=0.12):
    """A limb along a soft path. rows: (share of the way, reach sideways, reach to the front, reach to the back[, forward shift]). up: which way its front looks."""
    path = np.array(path, float)
    c = spline(path, n)
    t = np.linspace(0, 1, n)
    rows = np.array(rows, float)
    if rows.shape[1] == 4:
        rows = np.hstack([rows, np.zeros((len(rows), 1))])
    out = np.full(len(p), FAR)
    lo, hi = c.min(0) - reach, c.max(0) + reach
    near = np.where(((p > lo) & (p < hi)).all(1))[0]
    if not len(near):
        return out
    q = p[near]
    a, d = c[:-1], np.diff(c, axis=0)
    best, at = np.full(len(q), 1e9), np.zeros(len(q))
    for i in range(n - 1):
        s = np.clip(((q - a[i]) @ d[i]) / (d[i] @ d[i]), 0, 1)
        e = ((q - a[i] - s[:, None] * d[i]) ** 2).sum(1)
        m = e < best
        best[m], at[m] = e[m], (i + s[m]) / (n - 1)
    mid = np.stack([np.interp(at, t, c[:, j]) for j in range(3)], 1)
    way = np.gradient(c, axis=0)
    way /= np.linalg.norm(way, axis=1, keepdims=True)
    way = np.stack([np.interp(at, t, way[:, j]) for j in range(3)], 1)
    front = np.array(up, float) - way * (way @ np.array(up, float))[:, None]
    front /= np.linalg.norm(front, axis=1, keepdims=True)
    side = np.cross(way, front)
    ws, wf, wb, sh = pchip(rows[:, 0], rows[:, 1:], at).T
    v = q - mid
    y, x, l = (v * front).sum(1) - sh, (v * side).sum(1), (v * way).sum(1)
    dep = np.where(y > 0, wf, wb)
    r = np.sqrt(x * x + y * y + l * l)
    k = np.sqrt((x / ws) ** 2 + (y / dep) ** 2 + (l / np.minimum(ws, dep)) ** 2)
    out[near] = np.where(k > 1e-6, r * (1 - 1 / np.maximum(k, 1e-6)), -np.minimum(ws, dep))
    return out


def ball(p, center, size, turn=None):
    """An egg. size: reach along x, y, z."""
    q = p - np.array(center, float)
    if turn is not None:
        q = q @ turn
    s = np.array(size, float)
    r = np.linalg.norm(q, axis=1)
    k = np.linalg.norm(q / s, axis=1)
    return np.where(k > 1e-6, r * (1 - 1 / np.maximum(k, 1e-6)), -s.min())


def rod(p, a, b, ra, rb):
    """A straight piece with round ends, thicker at one of them."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * d, axis=1) - (ra + (rb - ra) * t)


def below(p, point, way):
    """The half of space behind a plane."""
    w = np.array(way, float)
    return (p - np.array(point, float)) @ (w / np.linalg.norm(w))


# ---- from distance to mesh -------------------------------------------------------------------


def slope(f, p, e=0.0006):
    g = np.stack([f(p + d) - f(p - d) for d in np.eye(3) * e], 1) / (2 * e)
    return g, np.linalg.norm(g, axis=1, keepdims=True)


def mesh(f, lo, hi, cell, faces=None, keep=None):
    """The skin of a solid as triangles. faces: how many to keep. keep: which points to leave (for hidden parts), asked after thinning."""
    import openvdb
    lo, hi = np.array(lo, float), np.array(hi, float)
    n = np.ceil((hi - lo) / cell).astype(int) + 1
    ax = [lo[i] + cell * np.arange(n[i]) for i in range(3)]
    g = np.empty(n, np.float32)
    for i in range(0, n[0], 24):
        xx, yy, zz = np.meshgrid(ax[0][i:i + 24], ax[1], ax[2], indexing="ij")
        g[i:i + 24] = f(np.stack([xx.ravel(), yy.ravel(), zz.ravel()], 1)).reshape(xx.shape)
    band = 3 * cell
    grid = openvdb.FloatGrid(band)
    grid.copyFromArray(np.clip(g, -band, band))
    v, tri, quad = grid.convertToPolygons(isovalue=0.0, adaptivity=0.0)
    v = v * cell + lo
    for _ in range(3):
        s, m = slope(f, v)
        v = v - s / np.maximum(m, 0.2) ** 2 * np.clip(f(v), -cell, cell)[:, None]
    me = bpy.data.meshes.new("tmp")
    me.from_pydata(v.tolist(), [], [tuple(x) for x in tri.tolist()] + [tuple(x) for x in quad.tolist()])
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    if faces and len(me.polygons) > faces:
        bpy.context.view_layer.objects.active = ob
        d = ob.modifiers.new("thin", "DECIMATE")
        d.ratio = faces / len(me.polygons)
        bpy.ops.object.modifier_apply(modifier="thin")
    me = ob.data
    v = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", v)
    v = v.reshape(-1, 3)
    t = np.array([tuple(p.vertices) for p in me.polygons])
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    s, m = slope(f, v)
    v = v - s / np.maximum(m, 0.2) ** 2 * np.clip(f(v), -cell, cell)[:, None] * 0.8
    s, m = slope(f, v, 0.0015)
    nrm = s / np.maximum(m, 1e-9)
    c = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    if (c * nrm[t[:, 0]]).sum() < 0:
        t = t[:, ::-1]
    if keep is not None:
        ok = keep(v[t].mean(1))
        t = t[ok]
        used, inv = np.unique(t, return_inverse=True)
        v, nrm, t = v[used], nrm[used], inv.reshape(-1, 3)
    return v, t, nrm


def unwrap(v, t, nrm, angle=66, gap=0.004):
    """Lay the triangles out flat. Points on a seam are doubled."""
    me = bpy.data.meshes.new("tmp")
    me.from_pydata(v.tolist(), [], t.tolist())
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=np.radians(angle), island_margin=gap)
    bpy.ops.object.mode_set(mode="OBJECT")
    me = ob.data
    uv = np.empty(len(me.loops) * 2)
    me.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    vi = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", vi)
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    key = np.hstack([vi[:, None], np.round(uv * 1e5).astype(int)])
    uniq, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True)
    inv = inv.reshape(-1, 3)
    return v[vi[first]], inv, nrm[vi[first]], uv[first]


def spots(v, t, uv, nrm, size):
    """For every pixel of the picture the place and the normal on the body it shows."""
    pos, nor, hit = np.zeros((size, size, 3)), np.zeros((size, size, 3)), np.zeros((size, size), bool)
    p = np.stack([uv[:, 0] * size - 0.5, (1 - uv[:, 1]) * size - 0.5], 1)
    for a, b, c in t:
        pa, pb, pc = p[a], p[b], p[c]
        x0, y0 = np.floor(np.minimum(np.minimum(pa, pb), pc) - 1).astype(int)
        x1, y1 = np.ceil(np.maximum(np.maximum(pa, pb), pc) + 1).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, size - 1), min(y1, size - 1)
        det = (pb[0] - pa[0]) * (pc[1] - pa[1]) - (pc[0] - pa[0]) * (pb[1] - pa[1])
        if abs(det) < 1e-9 or x1 < x0 or y1 < y0:
            continue
        yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]
        l1 = ((xx - pa[0]) * (pc[1] - pa[1]) - (pc[0] - pa[0]) * (yy - pa[1])) / det
        l2 = ((pb[0] - pa[0]) * (yy - pa[1]) - (xx - pa[0]) * (pb[1] - pa[1])) / det
        l0 = 1 - l1 - l2
        pad = 1.5 / max(np.sqrt(abs(det)), 1.0)
        full = (l0 >= 0) & (l1 >= 0) & (l2 >= 0)
        m = full | ((l0 >= -pad) & (l1 >= -pad) & (l2 >= -pad) & ~hit[y0:y1 + 1, x0:x1 + 1])
        if m.any():
            w = np.stack([l0[m], l1[m], l2[m]], 1)
            pos[yy[m], xx[m]] = w @ v[[a, b, c]]
            nor[yy[m], xx[m]] = w @ nrm[[a, b, c]]
            hit[yy[m], xx[m]] |= full[m]
    seen = np.abs(pos).sum(2) > 0
    return pos, nor / np.maximum(np.linalg.norm(nor, axis=2, keepdims=True), 1e-9), seen


def picture(v, t, uv, nrm, size, paint):
    """paint: a function of places and normals that returns colors."""
    pos, nor, seen = spots(v, t, uv, nrm, size)
    pic = np.ones((size, size, 4), np.float32)
    c = paint(pos[seen], nor[seen])
    pic[..., :3] = c.mean(0)
    pic[seen, :3] = np.clip(c, 0, 1)
    grown = seen.copy()
    for _ in range(4):
        for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            s = np.roll(grown, (dy, dx), (0, 1))
            new = s & ~grown
            pic[new] = np.roll(pic, (dy, dx), (0, 1))[new]
            grown |= new
    return pic


def hollow(f, p, n, reach=0.045, steps=4):
    """How open a spot is: 1 in the open, less in folds and where parts meet."""
    out = np.zeros(len(p))
    total = 0
    for i in range(1, steps + 1):
        h = reach * i / steps
        out += np.clip(f(p + n * h) / h, 0, 1) / i
        total += 1 / i
    return out / total
