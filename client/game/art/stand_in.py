"""Temporary bodies for the Beastfolk, the Dwarf and the Goblin, until their own looks are made and approved.

blender -b -P stand_in.py -- <out.glb> <export.vrm> <beastfolk|dwarf|goblin> [preview folder]

The bodies are put together in Mazat from the recipes in art/stand_ins. Mazat's people have VRoid's skeleton and part names, so
figure.py gives them the game's skeleton, sword and moves. This script sets each race's height and proportions and adds
what Mazat lacks: a tail, wide ears and small tusks.

Nothing made with this belongs in the repository or in a release. README.md, "Stand-in bodies", says why.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from figure import *

OUT, SOURCE, RACE = args()[:3]
HUMAN = 1.843   # the Human's crown
CROWN = 1.767   # and that of Mazat's people, before any change

# tall: against the Human, as in config.json. legs, arms, head: how much of Mazat's own length stays. sole: how far its boots sink into the ground.
BUILD = {
    "beastfolk": SimpleNamespace(tall=1.06, legs=1.0, arms=1.0, head=1.0, sole=0.017),
    "dwarf": SimpleNamespace(tall=0.76, legs=0.60, arms=0.86, head=1.16, sole=0),
    "goblin": SimpleNamespace(tall=0.66, legs=0.74, arms=1.06, head=1.34, sole=0.017),
}[RACE]
ANKLE, HIP, ELBOW_ROOM, WRIST = 0.20, 0.98, 0.24, 0.66
PIVOT = Vector((0, 0.035, 1.50))


def low(z):
    """Shorter legs. Boots, belt and everything above keep their shape."""
    return z if z < ANKLE else ANKLE + (z - ANKLE) * BUILD.legs if z < HIP else z - (HIP - ANKLE) * (1 - BUILD.legs)


def reach(x):
    a, s = abs(x), 1 if x > 0 else -1
    return x if a < ELBOW_ROOM else s * (ELBOW_ROOM + (a - ELBOW_ROOM) * BUILD.arms) if a < WRIST else s * (a - (WRIST - ELBOW_ROOM) * (1 - BUILD.arms))


def of_body(c):
    return Vector((reach(c.x) if c.z > 1.2 else c.x, c.y, low(c.z) + BUILD.sole))


def of_head(c):
    return of_body(PIVOT) + (c - PIVOT) * BUILD.head


def of_neck(c):
    """Follows the body below and the head above, so neither side opens a gap."""
    k = min(max((c.z - 1.465) / 0.05, 0), 1)
    return of_body(c).lerp(of_head(c), k * k * (3 - 2 * k))


SCALE = BUILD.tall * HUMAN / of_head(Vector((0, 0, CROWN))).z
sized = lambda shape: lambda c: shape(c / SCALE) * SCALE
body_, head_, neck_ = sized(of_body), sized(of_head), sized(of_neck)

load(RACE, SOURCE, SCALE, body_)
rig = who.src
J["J_Bip_C_Head"] = head_((rig.matrix_world @ rig.data.bones["J_Bip_C_Head"].head_local) * SCALE)


def base_image(m):
    """The picture the material shows. Mazat's materials can carry others, so follow the links back from what is drawn."""
    todo = [n for n in m.node_tree.nodes if n.type == "OUTPUT_MATERIAL"]
    while todo:
        n = todo.pop(0)
        if n.type == "TEX_IMAGE" and n.image.colorspace_settings.name == "sRGB":
            return n.image
        todo += [l.from_node for i in n.inputs for l in i.links]
    return image_of(m)


def lighter(o, most):
    """Fewer triangles, for parts far finer than anything else in the game."""
    count = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if count > most:
        bpy.context.view_layer.objects.active = o
        d = o.modifiers.new("lighter", "DECIMATE")
        d.ratio = most / count
        bpy.ops.object.modifier_move_to_index(modifier="lighter", index=0)
        bpy.ops.object.modifier_apply(modifier="lighter")


def split(part):
    """One object per material, each under its material's name."""
    o = parts[part]
    for x in bpy.data.objects:
        x.select_set(x == o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="MATERIAL")
    bpy.ops.object.mode_set(mode="OBJECT")
    out = []
    for x in bpy.context.selected_objects:
        used = {p.material_index for p in x.data.polygons}
        if used:
            name = x.data.materials[used.pop()].name
            parts[name] = x
            out.append(name)
    return sorted(out)


# ---- shapes, still in Mazat's own size -----------------------------------------------------------


def move_points(o, how):
    """Moves a mesh's points and its shape keys by the same amount, or blinking would undo the change."""
    to, back = o.matrix_world, o.matrix_world.inverted()
    shift = [back @ how(to @ v.co) - v.co for v in o.data.vertices]
    for v, d in zip(o.data.vertices, shift):
        v.co += d
    for key in o.data.shape_keys.key_blocks if o.data.shape_keys else []:
        for p, d in zip(key.data, shift):
            p.co = p.co + d


def wide_ear(p):
    """The Goblin's ears: long, sideways, a little up and back, ending in a point."""
    root, tip = 0.084, 0.112
    t = min((abs(p.x) - root) / (tip - root), 1)
    if t <= 0:
        return p
    s, thin = 1 if p.x > 0 else -1, 1.25 * (1 - 0.88 * t ** 1.5)
    return Vector((s * (root + 0.185 * t), 0.022 + (p.y - 0.022) * thin + 0.05 * t, 1.625 + (p.z - 1.625) * thin + 0.055 * t ** 1.3))


def wolf_ear(p):
    """The cat's ears, larger and set wider."""
    s = 1 if p.x > 0 else -1
    root = Vector((s * 0.062, 0.02, 1.715))
    return root + (p - root) * 1.45 + Vector((s * 0.008, 0, -0.008))


if RACE == "goblin":
    move_points(parts["Face"], wide_ear)

close_fingers()
cloth, heads = split("Body"), split("Hair")
for name in cloth + heads:
    if "Mazat" in name and "ears" in name:
        move_points(parts[name], wolf_ear)
    lighter(parts[name], 16000 if "HAIR_" in name else 3500 if name in heads or "SKIN" not in name else 99999)

# ---- gather everything into meshes on the game's own skeleton --------------------------------------

skeleton()
pic = lambda name: base_image(parts[name].data.materials[next(iter({p.material_index for p in parts[name].data.polygons}))])
body_skin = next(n for n in cloth if "Body_00_SKIN" in n)
face_picture = image_of(source("Face", "Face_00_SKIN"))
skin, face_skin = painted("skin", pic(body_skin), 1024), painted("face", face_picture, 1024)
who.settle = neck_
take(body_skin, "Body_00_SKIN", "body", skin)
who.settle = head_
face(face_skin)
for i, p in who.closed.items():   # the lids close as far as this head is large
    at = MESHES["face"].verts[i]
    who.closed[i] = at + (p - at) * BUILD.head

KINDS = {"Tops": "top", "Inner": "shirt", "Bottoms": "legs", "Shoes": "boots", "Arms": "cuffs", "Belts": "belt", "Packs": "pack"}
seen = {}


def named(kind):
    seen[kind] = seen.get(kind, 0) + 1
    return kind + (str(seen[kind]) if seen[kind] > 1 else "")


for name in heads + [n for n in cloth if "HairBack" in n]:
    is_hair = "HAIR" in name
    kind = "hair" if is_hair or "Whiskers" in name else "ears" if "ears" in name else "scarf"
    take(name, name, "hair" if kind != "scarf" else "clothes", painted(named(kind), pic(name), 1024))
who.settle = body_
for name in cloth:
    if name != body_skin and "HairBack" not in name:
        kind = next((k for word, k in KINDS.items() if name.startswith(word)), "cloth")
        take(name, name, "clothes", painted(named(kind), pic(name), 1024))

# ---- what Mazat lacks ----------------------------------------------------------------------------


def grow(mesh, *how, **more):
    """A tube on a mesh whose faces are taken as they are, so it has to be turned to look outward itself."""
    first = len(mesh.faces)
    mesh.tube(*how, **more)
    mesh.faces[first:] = [tuple(reversed(f)) for f in mesh.faces[first:]]


if RACE == "beastfolk":
    fur, pale = material("fur_grey", "77747C"), material("fur_cream", "E6D8BE")
    hips = J["J_Bip_C_Hips"]
    path = [hips + Vector(p) for p in ((0, 0.10, 0.03), (0, 0.21, 0.00), (0, 0.31, -0.12), (0, 0.39, -0.28), (0, 0.50, -0.40), (0, 0.62, -0.42))]
    widths = [0.030, 0.055, 0.085, 0.095, 0.070, 0.006]

    def sway(v):
        """It swings with both coat tails, more toward its tip."""
        k = min(max((v.y - hips.y - 0.12) / 0.30, 0), 1) * 0.8
        return {"hips": 1 - k, "coat_L": k / 2, "coat_R": k / 2}

    grow(MESHES["hair"], path[:5], widths[:5], fur, sway, 14, up=(0, 0, 1), steps=14)
    grow(MESHES["hair"], [path[4] - (path[4] - path[3]) * 0.25, path[4], path[5]], [0.081, 0.071, 0.006], pale, sway, 14, up=(0, 0, 1), steps=8)
if RACE == "goblin":
    ivory = material("bone_tusk", "F2E6C8")
    for s in (1, -1):
        grow(MESHES["face"], [head_(Vector((s * 0.0205, y, z)) * SCALE) for y, z in ((-0.0735, 1.556), (-0.0790, 1.565), (-0.0800, 1.577))], [0.0034 * SCALE, 0.0030 * SCALE, 0.0004], ivory, {"head": 1}, 8, up=(1, 0, 0), steps=5)

triangles = {n: sum(len(f) - 2 for f in m.faces) for n, m in MESHES.items()}
top = max(v.z for v in MESHES["face"].verts)
print(f"STAND-IN {RACE}: crown {top:.3f} m, {top / HUMAN:.3f} of the Human's, {sum(triangles.values())} triangles {triangles}, soles at {min(v.z for v in MESHES['clothes'].verts):.3f}")
finish(OUT, args()[3] if len(args()) > 3 else None)
