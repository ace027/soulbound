"""Trees, rocks, flowers and the shrine of the Sunfields. blender -b -P scenery.py -- <out folder> [preview folder]"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from mathutils import noise

NONE = {}


def leaves(blobs, count, size, rng, name, mat):
    """A canopy of single leaves lying on soft blobs. Each leaf is lit like the blob under it, so the canopy shades as one soft mass."""
    verts, faces, normals = [], [], []
    area = sum(r[0] * r[0] for _, r in blobs)
    middle = sum((Vector(c) for c, _ in blobs), Vector()) / len(blobs)
    for c, r in blobs:
        c, r = Vector(c), Vector(r)
        n = int(count * r.x * r.x / area)
        for i in range(n):
            z = 1 - 2 * (i + 0.5) / n
            a = i * 2.399963 + rng.uniform(-0.2, 0.2)
            d = Vector((math.sqrt(1 - z * z) * math.cos(a), math.sqrt(1 - z * z) * math.sin(a), z))
            p = c + Vector((d.x * r.x, d.y * r.y, d.z * r.z)) * rng.uniform(0.86, 1.06)
            if any(((p - Vector(c2)).x / r2[0]) ** 2 + ((p - Vector(c2)).y / r2[1]) ** 2 + ((p - Vector(c2)).z / r2[2]) ** 2 < 0.55 for c2, r2 in blobs):
                continue
            nrm = (d * 0.65 + (p - middle).normalized() * 0.35).normalized()
            tilt = (d + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.75).normalized()
            side = tilt.cross(Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))).normalized()
            up = tilt.cross(side).normalized()
            s = size * rng.uniform(0.7, 1.25)
            b = len(verts)
            verts += [p - up * s, p + side * s * 0.62 - up * s * 0.05 + tilt * s * 0.12, p + up * s, p - side * s * 0.62 - up * s * 0.05 + tilt * s * 0.12]
            faces += [(b, b + 1, b + 2), (b, b + 2, b + 3)]
            normals += [nrm] * 4
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.materials.append(mat)
    me.polygons.foreach_set("use_smooth", [True] * len(faces))
    me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)


def tree(rng, height, spread, blobs, count, leaf_mat, bark, leaf=1.0, thick=1.0):
    """Fewer, larger leaves (leaf above 1) make the version seen from afar."""
    t = Mesh("trunk")
    lean = Vector((rng.uniform(-0.25, 0.25), rng.uniform(-0.25, 0.25), 0))
    path = [Vector((0, 0, -0.3)), Vector((0, 0, 0.12)), lean * 0.4 + Vector((0, 0, height * 0.3)), lean + Vector((0, 0, height * 0.62)), lean * 1.3 + Vector((0, 0, height * 0.9))]
    r = height * 0.045 * thick
    t.tube(path, [r * 2.1, r * 1.5, r, r * 0.8, r * 0.3], bark, NONE, 12, up=(0, -1, 0), steps=14)
    for i in range(5):   # roots
        a = TAU * i / 5 + rng.uniform(-0.3, 0.3)
        d = Vector((math.cos(a), math.sin(a), 0))
        t.tube([d * r * 0.5 + Vector((0, 0, r * 2.4)), d * r * 1.6 + Vector((0, 0, r * 0.7)), d * r * 3.4 + Vector((0, 0, -0.10))], [r * 0.55, r * 0.55, r * 0.15], bark, NONE, 8, up=(0, 0, 1), steps=7)
    for c, rad in blobs:
        c = Vector(c)
        start = lean * 0.7 + Vector((0, 0, height * rng.uniform(0.42, 0.62)))
        t.tube([start, start.lerp(c, 0.5) + Vector((0, 0, -0.12 * spread)), c], [r * 0.6, r * 0.42, r * 0.1], bark, NONE, 8, up=(0, -1, 0), steps=8)
    t.build()
    leaves(blobs, count, 0.16 * leaf * height / 5, rng, "leaves", leaf_mat)


def rock(rng, size, seed, stone):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=1)
    ob = bpy.context.object
    ob.name = "rock"
    planes = []
    for _ in range(15):   # cut flat faces into a ball, then roughen it a little
        d = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.5, 1))).normalized()
        planes.append((d, rng.uniform(0.60, 0.90)))
    for v in ob.data.vertices:
        p = v.co.copy()
        for d, k in planes:
            over = p.dot(d) - k
            if over > 0:
                p -= d * over * 0.93
        p *= 1 + 0.05 * noise.noise(p * 2.5 + Vector((seed, 0, 0)))
        v.co = Vector((p.x * size[0], p.y * size[1], p.z * size[2]))
    ob.data.materials.append(stone)
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    bpy.context.view_layer.objects.active = ob
    m = ob.modifiers.new("edges", "WEIGHTED_NORMAL")
    m.keep_sharp = False
    bpy.ops.object.modifier_apply(modifier="edges")
    bpy.ops.object.transform_apply()


def finish(name):
    out = args()
    if len(out) > 1:
        z = max((o.matrix_world @ Vector(c)).z for o in bpy.data.objects if o.type == "MESH" for c in o.bound_box)
        shot(os.path.join(out[1], f"{name}.png"), target=(0, 0, z * 0.5), distance=max(z, 1.0) * 2.6, yaw=28, height=0.18, size=(520, 520))
        for o in list(bpy.data.objects):
            if o.type == "CAMERA":
                bpy.data.objects.remove(o)
    export(os.path.join(out[0], f"{name}.glb"))


rng = random.Random(7)
reset()
tree(rng, 6.4, 3.0, [((0, 0, 5.9), (1.9, 1.9, 1.35)), ((1.7, 0.4, 5.0), (1.5, 1.4, 1.0)), ((-1.6, 0.7, 4.8), (1.55, 1.45, 1.0)), ((0.3, -1.6, 4.9), (1.5, 1.4, 1.0)), ((-0.6, 1.5, 5.3), (1.4, 1.3, 1.0))], 3400, material("leaf_green", "7DB24A"), material("bark", "6E4B3C"))
finish("tree_green")
reset()
tree(rng, 5.4, 2.4, [((0, 0, 5.2), (1.5, 1.5, 1.3)), ((1.15, -0.4, 4.2), (1.2, 1.1, 0.85)), ((-1.1, 0.5, 4.1), (1.2, 1.2, 0.85)), ((-0.2, -1.1, 4.4), (1.1, 1.1, 0.8))], 2600, material("leaf_gold", "F0B540"), material("bark_pale", "BFA48C"))
finish("tree_gold")
reset()
leaves([((0, 0, 0.42), (0.75, 0.7, 0.55)), ((0.55, 0.2, 0.30), (0.5, 0.5, 0.38)), ((-0.5, -0.2, 0.32), (0.5, 0.5, 0.4))], 620, 0.13, rng, "leaves", material("leaf_green", "7DB24A"))
finish("bush")
for i, size in enumerate(((1.5, 1.1, 1.0), (0.8, 0.95, 1.5), (0.65, 0.5, 0.42))):
    reset()
    rock(rng, size, i * 9.0, material("stone", "A79C98"))
    finish(f"rock_{'abc'[i]}")

# ---- the shrine: a round dais, two broken arcs of stone, and a soul light held between them ------------
reset()
stone, trim, light = material("stone_pale", "C9BCA6"), material("shrine_gold", "E3B451"), material("soul_light", "9BF3FF")
m = Mesh("shrine")


def drum(z0, z1, r, mat, bevel=0.05, n=48, scallop=0.0):
    rows = [(z0, r), (z1 - bevel, r), (z1, r - bevel)]
    m.loft([[Vector(((rr + scallop * math.cos(8 * TAU * j / n)) * math.cos(TAU * j / n), (rr + scallop * math.cos(8 * TAU * j / n)) * math.sin(TAU * j / n), z)) for j in range(n)] for z, rr in rows], mat, NONE)


drum(-0.5, 0.16, 2.35, stone)
drum(0.10, 0.34, 1.75, stone)
drum(0.30, 0.38, 1.38, trim, 0.02)
drum(0.30, 0.42, 1.28, stone, 0.03)
drum(0.40, 0.90, 0.34, stone, 0.06, 32, 0.02)
drum(0.86, 0.98, 0.46, stone, 0.05, 32)
drum(0.97, 1.02, 0.36, trim, 0.02, 32)
for s, end in ((1, 78), (-1, 62)):   # the arcs
    pts, rad = [], []
    for i in range(15):
        a = math.radians(lerp(-52, end, i / 14))
        pts.append((s * 1.42 * math.cos(a), 0, 1.72 + 1.52 * math.sin(a)))
        rad.append((lerp(0.24, 0.10, (i / 14) ** 1.3), lerp(0.20, 0.09, (i / 14) ** 1.3)))
    m.tube(pts, rad, stone, NONE, 16, up=(0, -1, 0), power=4.5, steps=26)
    for k in (3, 7, 11):
        p, q = Vector(pts[k]), Vector(pts[k + 1])
        d = (q - p).normalized() * 0.035
        w = rad[k][0] + 0.018, rad[k][1] + 0.018
        m.tube([p - d, p + d], [w, w], trim, NONE, 16, up=(0, -1, 0), power=4.5)
for i in range(6):   # low markers around the edge
    a = TAU * (i + 0.5) / 6
    c = Vector((2.02 * math.cos(a), 2.02 * math.sin(a), 0))
    h = (0.62, 0.48, 0.70, 0.40, 0.58, 0.66)[i]
    m.tube([c + Vector((0, 0, 0.1)), c + Vector((0, 0, h * 0.7)), c + Vector((0, 0, h)), c + Vector((0, 0, h + 0.10))], [0.12, 0.10, 0.09, 0.01], stone, NONE, 6, up=(0, -1, 0), power=3)
m.build()
g = Mesh("soul")   # its own object, so the game can float and turn it
rows = [(-0.34, 0.002), (-0.05, 0.155), (0.06, 0.155), (0.42, 0.002)]
g.loft([[Vector((r * math.cos(TAU * j / 6), r * math.sin(TAU * j / 6), z)) for j in range(6)] for z, r in rows], light, NONE)
o = g.build()
o.location = (0, 0, 1.72)
finish("shrine")

# ---- far versions, and the poplars that line the roads -------------------------------------------------
GREEN = [((0, 0, 5.9), (1.9, 1.9, 1.35)), ((1.7, 0.4, 5.0), (1.5, 1.4, 1.0)), ((-1.6, 0.7, 4.8), (1.55, 1.45, 1.0)), ((0.3, -1.6, 4.9), (1.5, 1.4, 1.0)), ((-0.6, 1.5, 5.3), (1.4, 1.3, 1.0))]
GOLD = [((0, 0, 5.2), (1.5, 1.5, 1.3)), ((1.15, -0.4, 4.2), (1.2, 1.1, 0.85)), ((-1.1, 0.5, 4.1), (1.2, 1.2, 0.85)), ((-0.2, -1.1, 4.4), (1.1, 1.1, 0.8))]
POPLAR = [((0, 0, 2.6), (0.95, 0.95, 1.5)), ((0.1, 0.1, 4.6), (1.05, 1.05, 1.8)), ((-0.05, 0, 6.8), (0.85, 0.85, 1.7)), ((0, 0.05, 8.6), (0.5, 0.5, 1.3))]
rng = random.Random(8)
for name, height, spread, blobs, count, leaf, bark in (("tree_green_far", 6.4, 3.0, GREEN, 420, "leaf_green", ("bark_far", "6E4B3C")), ("tree_gold_far", 5.4, 2.4, GOLD, 340, "leaf_gold", ("bark_pale_far", "BFA48C")),
                                                       ("poplar", 7.6, 0.6, POPLAR, 2300, "leaf_poplar", ("bark", "6E4B3C")), ("poplar_far", 7.6, 0.6, POPLAR, 300, "leaf_poplar", ("bark_far", "6E4B3C"))):
    reset()
    tree(rng, height, spread, blobs, count, material(leaf, {"leaf_gold": "F0B540"}.get(leaf, "7DB24A")), material(*bark), 2.6 if name.endswith("far") else 1.0, 0.5 if name.startswith("poplar") else 1.0)
    finish(name)
