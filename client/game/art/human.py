"""The slice's Human: a young traveler of the Sunfields.

blender -b -P human.py -- <out.glb> <Human.vrm> [preview folder]

The body, face, hair and clothes start as a VRoid Studio export. This script recolors the outfit, splits the coat into tails,
gives the hair spikes and black streaks, moves everything onto the game's skeleton and adds the sword and every move.
The VRoid files are not in the repository; the README says where they are.
"""
import math
import os
import random
import sys

import bmesh

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from figure import *

OUT, SOURCE = args()[0], args()[1]
SCALE = 1.045   # brings the eyes to the height the game's cameras and doors were made for
load("human", SOURCE, SCALE)

# A clean edge where the turtleneck will end.
COLLAR = J["J_Bip_C_Head"].z - 0.014
ob = parts["Body"]
flat = ob.matrix_world.inverted() @ Vector((0, 0, COLLAR / SCALE))
up = (ob.matrix_world.inverted().to_3x3() @ Vector((0, 0, 1))).normalized()
bm = bmesh.new()
bm.from_mesh(ob.data)
skin_at = next(i for i, m in enumerate(ob.data.materials) if "Body_00_SKIN" in m.name)
some = [f for f in bm.faces if f.material_index == skin_at and all(abs((ob.matrix_world @ v.co).x) < 0.12 for v in f.verts)]
bmesh.ops.bisect_plane(bm, geom=some + list({e for f in some for e in f.edges}) + list({v for f in some for v in f.verts}), plane_co=flat, plane_no=up)
bm.to_mesh(ob.data)
bm.free()

close_fingers()

# ---- paint ---------------------------------------------------------------------------------

def tint(x, where, color, gain, power):
    """Recolor grey cloth and keep its painted folds."""
    v = np.clip(x[..., :3].mean(-1) ** power * gain, 0, 1.25)[..., None] * np.array(color, np.float32)
    x[..., :3] = np.where(where[..., None], np.clip(v, 0, 1), x[..., :3])

# The coat's front: black turtleneck, red vest with its buckles left alone, pale patterned lapels.
coat = image_of(source("Body", "N00_007_01_Tops_01_CLOTH"))
x = pixels(coat)
sub = x[360:1310, 600:1450]
size = sub.shape[:2]
lum = sub[..., :3].mean(-1)
shirt = inside(size, [(349, 60), (424, 165), (499, 60), (521, 182), (497, 300), (424, 453), (350, 300), (327, 182)])
shirt[18:62, 160:690] = True
vest = inside(size, [(327, 182), (350, 300), (424, 453), (497, 300), (521, 182), (533, 350), (542, 500), (541, 632), (580, 790), (517, 856), (424, 780), (331, 856), (268, 790), (306, 632), (305, 500), (314, 350)]) & ~shirt
for y0, y1, x0, x1 in ((590, 630, 308, 440), (638, 679, 310, 443), (685, 726, 313, 445)):
    vest[y0:y1, x0:x1] &= (lum[y0:y1, x0:x1] > 0.36) & (lum[y0:y1, x0:x1] < 0.60)
lapel = inside(size, [(236, 62), (349, 60), (327, 182), (314, 350), (303, 500), (306, 632), (262, 560), (222, 460), (196, 340), (208, 200)])
lapel |= lapel[:, ::-1]
PALE = (1.0, 0.93, 0.80)
tint(sub, shirt, (0.17, 0.165, 0.18), 1.0, 1.6)
tint(sub, vest, (0.80, 0.10, 0.12), 1.55, 1.15)
tint(sub, lapel & ~vest & ~shirt, PALE, 1.32, 1.25)
x[360:1310, 600:1450] = sub
collar = np.zeros(x.shape[:2], bool)
collar[405:575, 370:600] = True
collar |= collar[:, ::-1]
tint(x, collar & (x[..., :3].mean(-1) > 0.42), PALE, 1.12, 1.25)
store(coat, x)

# The back: two tails with a pale edge.
CUT = {}
for key, lining in (("Tops_01_CLOTH_02", False), ("Tops_01_CLOTH_03", True)):
    im = image_of(source("Body", key))
    y = pixels(im)
    yy, xx = np.mgrid[0:y.shape[0], 0:y.shape[1]]
    used = np.where((y[..., 3] > 0.5).any(0))[0]
    half = y.shape[1] // 2
    for some, flip in ((used[used < half], False), (used[used >= half], True)):
        lo, hi = some.min(), some.max()
        t = np.clip((xx - lo) / (hi - lo), 0, 1)
        cut = 1080 + 400 * (1 - t if flip else t) ** 0.6
        here = (xx >= lo) & (xx <= hi)
        if lining:
            g = np.clip((yy - 470) / 900, 0, 1)[..., None]
            y[..., :3] = np.where(here[..., None], (1 - g) * np.array([0.30, 0.03, 0.05]) + g * np.array([0.66, 0.08, 0.10]), y[..., :3])
        else:
            y[..., :3] = np.where(here[..., None], np.maximum(y[..., :3], np.array([0.085, 0.082, 0.09])), y[..., :3])
        y[..., :3] = np.where((here & (yy < cut) & (yy > cut - 26))[..., None], np.array([0.80, 0.74, 0.64]), y[..., :3])
        y[..., 3] = np.where(here & (yy >= cut), 0, y[..., 3])
    store(im, y)

# ---- hair: every lock flares into a spike, and a few turn black -----------------------------------

hair = parts["Hair"]
me = hair.data
owner = list(range(len(me.vertices)))

def find(i):
    while owner[i] != i:
        owner[i] = owner[owner[i]]
        i = owner[i]
    return i

seen = {}
for v in me.vertices:
    k = tuple(round(c, 5) for c in v.co)
    if k in seen:
        owner[find(v.index)] = find(seen[k])
    else:
        seen[k] = v.index
for e in me.edges:
    owner[find(e.vertices[0])] = find(e.vertices[1])
groups = {}
for p in me.polygons:
    groups.setdefault(find(p.vertices[0]), []).append(p.index)
world, back = hair.matrix_world, hair.matrix_world.inverted()
locks = []
for faces in groups.values():
    vs = sorted({v for f in faces for v in me.polygons[f].vertices})
    mid = sum((world @ me.vertices[v].co for v in vs), Vector()) / len(vs)
    locks.append((mid.x, mid.z, faces, vs))
locks.sort(key=lambda l: (l[0], l[1]))
rnd = random.Random(5)
middle = J["J_Bip_C_Head"] / SCALE + Vector((0, -0.007, 0.10))
streaked = set()
for i, (_, _, faces, vs) in enumerate(locks):
    if i % 6 == 2:
        streaked.update(faces)
    at = {v: world @ me.vertices[v].co for v in vs}
    top, low = max(c.z for c in at.values()), min(c.z for c in at.values())
    tall = max(top - low, 1e-4)
    ends = [c for c in at.values() if c.z < low + 0.12 * tall]
    tip = sum(ends, Vector()) / len(ends)
    fringe = tip.y < -0.045 and abs(tip.x) < 0.075
    amount = rnd.uniform(0.6, 1.25) * (0.12 if fringe else 1.0) * min(1, (tall / 0.17) ** 1.5)
    way = tip - middle
    way.z = 0
    way.normalize()
    for v, c in at.items():
        t = (top - c.z) / tall
        k = t * t * amount
        me.vertices[v].co = back @ (c + way * 0.075 * k + Vector((0, 0, 0.055 * k + 0.012 * (1 - t) * amount)))

# ---- gather everything into meshes on the game's own skeleton --------------------------------------

skeleton()
neck_z, head_at = J["J_Bip_C_Neck"].z, J["J_Bip_C_Head"]
skin, face_skin = skins()
black = material("cloth_black", "2B2930")

# Only the skin that shows: hands and neck. The turtleneck covers most of the neck.
take("Body", "Body_00_SKIN", "body", skin, shows_hand)
take("Body", "Body_00_SKIN", "body", skin, lambda c, w: abs(c.x) < 0.12 and c.z >= COLLAR)
take("Body", "Body_00_SKIN", "body", black, lambda c, w: abs(c.x) < 0.12 and neck_z - 0.10 < c.z < COLLAR)
face(face_skin)

long_hair = lambda c, w: {"tail": k, "head": 1 - k} if (k := min(max((head_at.z + 0.055 - c.z) / 0.09, 0), 1) * min(max((c.y - 0.02) / 0.05, 0), 1)) > 0.01 else {"head": 1}
red_hair = painted("hair", image_of(source("Hair", "HAIR")))
black_image = image_of(source("Hair", "HAIR")).copy()
y = pixels(black_image)
y[..., :3] = np.clip(y[..., :3].mean(-1, keepdims=True) * np.array([0.42, 0.36, 0.40]), 0, 1)
store(black_image, y)
take("Hair", "HAIR", "hair", red_hair, weigh=long_hair, faces_of=lambda i: i not in streaked)
take("Hair", "HAIR", "hair", painted("hair_streak", black_image), weigh=long_hair, faces_of=lambda i: i in streaked)
take("Body", "HairBack", "hair", painted("hair_back", image_of(source("Body", "HairBack")), 512), weigh=long_hair)

chest_z = J["J_Bip_C_Chest"].z + 0.119 * SCALE

def flat_front(c, n):
    """The cape VRoid draws over this coat hid a ledge in the chest. Light it as if it were not there."""
    k = min(max((c.z - (chest_z - 0.16)) / 0.06, 0), 1) * min(max((0.19 - abs(c.x)) / 0.04, 0), 1) * min(max((chest_z + 0.17 - c.z) / 0.05, 0), 1)
    if n.y < 0.25 and c.y < 0.03 and k > 0:
        return n.lerp(Vector((c.x * 3.2, -0.9, 0.16)).normalized(), k)
    return n

take("Body", "N00_007_01_Tops_01_CLOTH", "clothes", painted("coat", coat), normal=flat_front)

# The tails lie on the back and hang from the waist, one bone each.
spots = [parts["Body"].matrix_world @ parts["Body"].data.vertices[v].co * SCALE for p in parts["Body"].data.polygons if "Tops_01_CLOTH_02" in parts["Body"].data.materials[p.material_index].name for v in p.vertices]
high, low = max(c.z for c in spots), min(c.z for c in spots)
waist = J["J_Bip_C_Spine"].z + 0.05

def lay(c):
    u = (high - c.z) / (high - low)
    return Vector((c.x * (1 - 0.10 * (1 - u)), c.y - (0.050 * max(0, 1 - u / 0.45) + 0.03 * u) * SCALE, c.z - 0.045 * SCALE * max(0, 1 - u / 0.25)))

def hang(c, w):
    k = min(max((waist - c.z) / 0.16, 0), 1)
    k = k * k * (3 - 2 * k)
    left = min(max(c.x / 0.06 * 0.5 + 0.5, 0), 1)
    up = {b: a for b, a in w.items() if b in ("hips", "spine", "chest", "neck", "shoulder_L", "shoulder_R")} or {"hips": 1}
    total = sum(up.values())
    return {**{b: a / total * (1 - k) for b, a in up.items()}, "coat_L": k * left, "coat_R": k * (1 - left)}

shown = lambda c, w: c.z > low + (high - low) * 0.10
take("Body", "Tops_01_CLOTH_02", "clothes", painted("tails", image_of(source("Body", "Tops_01_CLOTH_02")), 1024), shown, hang, lay)
take("Body", "Tops_01_CLOTH_03", "clothes", painted("lining", image_of(source("Body", "Tops_01_CLOTH_03")), 1024), shown, hang, lay)
take("Body", "Onepiece_00_CLOTH", "clothes", painted("trousers", image_of(source("Body", "Onepiece_00_CLOTH")), 1024))
take("Body", "Shoes_01_CLOTH_01", "clothes", painted("boots", image_of(source("Body", "Shoes_01_CLOTH_01"))))
take("Body", "Shoes_01_CLOTH_02", "clothes", painted("cuffs", image_of(source("Body", "Shoes_01_CLOTH_02"))))

# One dangling earring on the left ear.
gold, red, HEAD = material("metal_gold", "F0C765"), material("cloth_red", "DC3540"), {"head": 1}
lobe_x = max(v.x for v, m in ((MESHES["face"].verts[i], 0) for i in range(len(MESHES["face"].verts))))
lobe = min((v for v in MESHES["face"].verts if v.x > lobe_x - 0.019), key=lambda v: v.z) + Vector((0.002, 0, 0))
jewels = MESHES["clothes"]
jewels.tube([lobe + Vector((0, 0, 0.004)), lobe + Vector((0, 0, -0.004))], [0.0042, 0.0042], gold, HEAD, 8, up=(1, 0, 0))
jewels.cord([lobe, lobe + Vector((0, 0, -0.024))], 0.0013, gold, HEAD, 5)
jewels.tube([lobe + Vector((0, 0, -0.022)), lobe + Vector((0, 0, -0.038)), lobe + Vector((0, 0, -0.058))], [0.0016, 0.0082, 0.0014], red, HEAD, 6, up=(1, 0, 0), steps=4)

finish(OUT, args()[2] if len(args()) > 2 else None)
