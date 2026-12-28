"""The slice's Elf: tall and slender, in leaf green and cream, with long pale hair over a half cape.

blender -b -P elf.py -- <out.glb> <Elf.vrm> [preview folder]

The body, face, hair and clothes start as a VRoid Studio export. This script recolors the outfit, sharpens the ears, lowers the
boot heels and lays the long hair over the hood. Skeleton, sword and moves are the Human's, from figure.py.
The VRoid files are not in the repository; the README says where they are.
"""
import os
import re
import sys

from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from figure import *

OUT, SOURCE = args()[0], args()[1]
SCALE = 1.017   # the crown stands 1.04 times as high as the Human's, once the heels are lower
HEEL = 0.045    # how much of the boot heel goes


def ease(a, b, v):
    k = min(max((v - a) / (b - a), 0), 1)
    return k * k * (3 - 2 * k)


def lower(c):
    """Everything above the heels sinks, the heel is pressed flatter, and the toes stay on the ground."""
    leg = ease(0.10, 0.26, c.z)
    behind = ease(-0.11, 0.02, c.y)
    return c - Vector((0, 0, HEEL * (behind + (1 - behind) * leg) * min(max(c.z / 0.075, 0), 1)))


def cloth_bone(name):
    """The coat's back swings with the coat tails, the rest of the skirts with the legs, and the cape with the upper arms."""
    side = name[5:7]
    if "Skirt" in name:
        return ("coat" if re.search(r"SkirtBack\d", name) else "leg") + "_" + side[1]
    if "Sleeve" in name:
        return ("arm" if "_Sleeve" in name else "forearm") + "_" + side[1]
    if "Cape" in name or "Hood" in name:
        return "chest"
    return None


load("elf", SOURCE, SCALE, lower)
who.bone_of = cloth_bone

# ---- paint ---------------------------------------------------------------------------------

CREAM, SAGE, LEAF, DEEP, BARK, GOLD = (0.95, 0.91, 0.80), (0.66, 0.83, 0.62), (0.45, 0.66, 0.47), (0.36, 0.41, 0.32), (0.60, 0.43, 0.29), (0.80, 0.66, 0.36)


def dye(x, where, color, low, high, deep):
    """New cloth color. The old cloth's lights and folds become a soft shade between deep and 1."""
    t = np.clip((x[..., :3].max(-1) - low) / (high - low), 0, 1)
    v = (deep + (1.04 - deep) * t)[..., None] * np.array(color, np.float32)
    x[..., :3] = np.where(where[..., None], np.clip(v, 0, 1), x[..., :3])


def repaint(key, how, trim=True):
    """how(picture, everywhere but the gold trim) recolors one material's picture. The trim turns to one pale gold."""
    im = image_of(source("Body", key))
    x = pixels(im)
    r, g, b = x[..., 0].copy(), x[..., 1].copy(), x[..., 2].copy()
    gold = (g > 0.62 * r) & (r - b > 0.10) & (r > 0.32) & trim
    how(x, ~gold)
    x[..., :3] = np.where(gold[..., None], np.clip(np.maximum(np.maximum(r, g), b) * 1.35, 0, 1.1)[..., None] * np.array(GOLD, np.float32), x[..., :3])
    store(im, np.clip(x, 0, 1))
    return im


def paint_coat(x, cloth):
    vest = inside(x.shape[:2], [(a * 2048 / 480, b * 2048 / 480) for a, b in ((210, 157), (240, 163), (270, 157), (263, 192), (260, 215), (270, 250), (240, 276), (210, 250), (219, 215), (216, 192))])
    dye(x, cloth & ~vest, CREAM, 0.20, 0.46, 0.62)
    dye(x, cloth & vest, SAGE, 0.22, 0.55, 0.62)


def paint_hood(x, cloth):
    lining = x[..., 0] > 1.6 * x[..., 1]
    dye(x, ~lining, LEAF, 0.12, 0.20, 0.80)
    dye(x, lining, SAGE, 0.26, 0.36, 0.78)


def paint_cuffs(x, cloth):
    x[..., :3] = np.minimum(x[..., :3], 0.55)   # hides the sprinkles
    dye(x, cloth, BARK, 0.20, 0.55, 0.62)


coat = repaint("N00_002_01_Tops_01_CLOTH", paint_coat)
cape = repaint("N00_013_01_Tops_01_CLOTH", lambda x, cloth: dye(x, cloth, LEAF, 0.05, 0.24, 0.62))
hood = repaint("N00_013_06_Tops_01_CLOTH", paint_hood, trim=False)
skirt = repaint("N00_001_03_Bottoms_01_CLOTH_01", lambda x, cloth: dye(x, cloth, SAGE, 0.16, 0.32, 0.62))
hem = repaint("N00_001_03_Bottoms_01_CLOTH_02", lambda x, cloth: dye(x, cloth, LEAF, 0.04, 0.13, 0.70))
trousers = repaint("N00_001_02_Bottoms_01_CLOTH", lambda x, cloth: dye(x, cloth, DEEP, 0.04, 0.18, 0.72), trim=False)
cuffs = repaint("N00_008_01_Shoes_01_CLOTH_02", paint_cuffs, trim=False)
for part, key in (("Body", "HairBack"), ("Hair", "HAIR")):
    im = image_of(source(part, key))
    x = pixels(im)
    x[..., :3] = np.clip(x[..., :3] * np.array([1.03, 1.03, 1.10]), 0, 1)
    store(im, x)

# ---- shapes, still in VRoid's own size -----------------------------------------------------------

body, head = parts["Body"], parts["Face"]
to, back = body.matrix_world, body.matrix_world.inverted()
bone_z = lambda n: (who.src.matrix_world @ who.src.data.bones[n].head_local).z
neck, nape = bone_z("J_Bip_C_Neck"), bone_z("J_Bip_C_Head")

# The coat's shoulders and sleeves sink below the cape.
slot = next(i for i, m in enumerate(body.data.materials) if "N00_002_01_Tops_01_CLOTH" in m.name)
arm = who.src.matrix_world @ who.src.data.bones["J_Bip_L_LowerArm"].head_local
shoulders = {v: body.data.vertices[v].normal.copy() for p in body.data.polygons if p.material_index == slot for v in p.vertices}
for v, n in shoulders.items():
    c = to @ body.data.vertices[v].co
    if abs(c.x) >= 0.26 and c.z > neck - 0.25:
        slim = 1 - 0.38 * (1 - ease(0.56, 0.66, abs(c.x)))
        body.data.vertices[v].co = back @ Vector((c.x, arm.y + (c.y - arm.y) * slim, arm.z + (c.z - arm.z) * slim))
    if 0.055 < abs(c.x) < 0.26 and c.z > neck - 0.12:
        k = min(1, (abs(c.x) - 0.055) / 0.03)
        body.data.vertices[v].co = back @ (c - (to.to_3x3() @ n).normalized() * 0.022 * k - Vector((0, 0, 0.012 * k)))

# The ears end in a fine tip that rises and leans back.
to_face, from_face = head.matrix_world, head.matrix_world.inverted()
points = [to_face @ v.co for v in head.data.vertices]
ROOT, TIP = 0.082, max(p.x for p in points)
middle = {s: sum((p for p in points if s * p.x > ROOT + 0.02), Vector()) / sum(s * p.x > ROOT + 0.02 for p in points) for s in (1, -1)}


def ear(p):
    s = 1 if p.x > 0 else -1
    t = (abs(p.x) - ROOT) / (TIP - ROOT)
    if t <= 0:
        return p
    thin = 1 - 0.75 * max(0, (t - 0.45) / 0.55) ** 1.3
    m = middle[s]
    return Vector((s * (ROOT + (abs(p.x) - ROOT) * 0.92), m.y + (p.y - m.y) * thin + 0.035 * t ** 1.4, m.z + (p.z - m.z) * thin + 0.050 * t ** 1.4))


moved = [from_face @ ear(p) - from_face @ p for p in points]
for v, d in zip(head.data.vertices, moved):
    v.co += d
for key in head.data.shape_keys.key_blocks:
    for point, d in zip(key.data, moved):
        point.co = point.co + d

# The long hair lies over the hood and the cape as they hang when the arms are down.
bpy.context.view_layer.objects.active = who.src
bpy.ops.object.mode_set(mode="POSE")
lowered = [f"J_Bip{n}_{b}" for n, _ in SIDES for b in ("Shoulder", "UpperArm")]
for n, s in SIDES:
    bend(f"J_Bip{n}_Shoulder", "Y", 6 * s)
    bend(f"J_Bip{n}_UpperArm", "Y", 60 * s)
bpy.context.view_layer.update()
hanging = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
for b in lowered:
    who.src.pose.bones[b].matrix_basis = Matrix.Identity(4)
bpy.ops.object.mode_set(mode="OBJECT")

STEP, WIDE, LOW_END = 0.01, 0.24, nape - 0.55
xs, zs = np.arange(-WIDE, WIDE + STEP, STEP), np.arange(LOW_END, nape + 0.25, STEP)
cloth_y = np.full((len(xs), len(zs)), -1.0)
for i, x in enumerate(xs):
    for k, z in enumerate(zs):
        hit = hanging.ray_cast(back @ Vector((x, 1.0, z)), (back.to_3x3() @ Vector((0, -1, 0))).normalized())[0]
        if hit and z < nape + 0.02:
            cloth_y[i, k] = (to @ hit).y + 0.012
# Hair can't make a step: it leaves the head early and falls away from the hood slowly.
over = np.array([[max((cloth_y[i] - np.where(zs <= z, 0.62, 0.22) * np.abs(zs - z)).max(), -1) for z in zs] for i in range(len(xs))])
over = np.array([(over - 0.7 * np.abs(xs - x)[:, None]).max(0) for x in xs])
hair = parts["Hair"]
to_hair, from_hair = hair.matrix_world, hair.matrix_world.inverted()
for v in hair.data.vertices:
    c = to_hair @ v.co
    behind = ease(0.02, 0.075, c.y)
    if behind <= 0:
        continue
    if c.z < nape - 0.02:
        c.z += (c.z - nape + 0.02) * 0.55 * behind   # longer
    i = min(max((c.x + WIDE) / STEP, 0), len(xs) - 1.001)
    y = lerp(np.interp(c.z, zs, over[int(i)]), np.interp(c.z, zs, over[int(i) + 1]), i % 1) + 0.30 * max(0, c.y - 0.06)
    d = y - c.y
    soft = 0.5 * (d + math.sqrt(d * d + 0.0004))   # like max(d, 0), without a corner
    c.y += soft * behind
    v.co = from_hair @ c

close_fingers()

# ---- gather everything into meshes on the game's own skeleton --------------------------------------

skeleton()
nape = J["J_Bip_C_Head"].z
skin, face_skin = skins()
take("Body", "Body_00_SKIN", "body", skin, shows_hand)
take("Body", "Body_00_SKIN", "body", skin, lambda c, w: abs(c.x) < 0.12 and c.z > J["J_Bip_C_Neck"].z + 0.02)
face(face_skin)


def long_hair(c, w):
    """What lies on the cape stays there when the head turns."""
    k = (1 - ease(nape - 0.10, nape + 0.05, c.z)) * ease(0.03, 0.09, c.y)
    return {"chest": k, "head": 1 - k}


def cape_weights(c, w):
    """A hand can come out from under the cape without dragging all of it along."""
    for n, _ in SIDES:
        loose = 0.6 * w.get("forearm" + n, 0)
        if loose:
            w = {**w, "forearm" + n: w["forearm" + n] - loose, "arm" + n: w.get("arm" + n, 0) + loose}
    return w


take("Hair", "HAIR", "hair", painted("hair", image_of(source("Hair", "HAIR"))), weigh=long_hair)
take("Body", "HairBack", "hair", painted("hair_back", image_of(source("Body", "HairBack")), 512), weigh=long_hair)
take("Body", "N00_002_01_Tops_01_CLOTH", "clothes", painted("coat", coat))
take("Body", "N00_013_01_Tops_01_CLOTH", "clothes", painted("cape", cape, 1024), weigh=cape_weights)
take("Body", "N00_013_06_Tops_01_CLOTH", "clothes", painted("hood", hood, 512))
take("Body", "N00_001_03_Bottoms_01_CLOTH_01", "clothes", painted("skirt", skirt))
take("Body", "N00_001_03_Bottoms_01_CLOTH_02", "clothes", painted("hem", hem))
take("Body", "N00_001_02_Bottoms_01_CLOTH", "clothes", painted("trousers", trousers))
take("Body", "Shoes_01_CLOTH_01", "clothes", painted("boots", image_of(source("Body", "Shoes_01_CLOTH_01"))))
take("Body", "Shoes_01_CLOTH_02", "clothes", painted("cuffs", cuffs))

finish(OUT, args()[2] if len(args()) > 2 else None)
