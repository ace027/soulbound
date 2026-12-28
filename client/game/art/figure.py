"""What the races made in VRoid Studio share: reading its VRoid Studio export, the painted materials, the game's skeleton, the sword and every move.

human.py and elf.py call these in order: load, close_fingers, their own paint and shapes, skeleton, take, face, finish.
A change here changes all of them, so build each one again.
"""
import math
import os
from types import SimpleNamespace

import numpy as np

from kit import *

SIDES = (("_L", 1), ("_R", -1))
J = {}       # VRoid's joints, at the game's size
parts = {}   # VRoid's three objects: Body, Face, Hair
who = SimpleNamespace(race="", scale=1.0, src=None, fist=None, settle=lambda c: c, bones={}, bone_of=lambda name: None, closed={})


def load(race, path, scale, settle=None):
    """settle: a last move of every point and joint, for example to lower a heel."""
    reset()
    who.race, who.scale, who.settle = race, scale, settle or who.settle
    bpy.ops.import_scene.gltf(filepath=path)
    who.src = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    parts.update({n: bpy.data.objects[n] for n in ("Body", "Face", "Hair")})
    J.update({b.name: who.settle((who.src.matrix_world @ b.head_local) * scale) for b in who.src.data.bones})


def bend(name, axis, deg):
    pb = who.src.pose.bones[name]
    bpy.context.view_layer.update()
    m = pb.matrix.copy()
    at = Matrix.Translation(m.translation)
    pb.matrix = at @ Matrix.Rotation(math.radians(deg), 4, axis) @ at.inverted() @ m


def close_fingers():
    """Closed around a grip on the sword hand, relaxed on the other."""
    src = who.src
    bpy.context.view_layer.objects.active = src
    bpy.ops.object.mode_set(mode="POSE")
    for n, s in SIDES:
        for f in ("Index", "Middle", "Ring", "Little"):
            for j, (grip, rest) in enumerate(((62, 20), (78, 28), (52, 20)), 1):
                bend(f"J_Bip{n}_{f}{j}", "Y", s * (grip if s < 0 else rest + (4 if f in ("Ring", "Little") else 0)))
        for j, (grip, rest) in enumerate(((24, 8), (20, 8), (24, 10)), 1):
            bend(f"J_Bip{n}_Thumb{j}", "Y", s * grip if s < 0 else s * rest)
    bpy.context.view_layer.update()
    who.fist = who.settle(sum((src.matrix_world @ src.pose.bones[f"J_Bip_R_{f}{j}"].head for f in ("Index", "Middle", "Ring", "Little") for j in (1, 2, 3)), Vector()) / 12 * who.scale)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---- paint ---------------------------------------------------------------------------------


def image_of(m):
    return next(x.image for x in m.node_tree.nodes if x.type == "TEX_IMAGE" and x.image and x.image.colorspace_settings.name == "sRGB")


def source(part, key):
    return next(m for m in parts[part].data.materials if key in m.name)


def pixels(i):
    w, h = i.size
    return np.array(i.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1].copy()


def store(i, x):
    i.pixels[:] = x[::-1].ravel()
    i.update()
    i.pack()


def inside(shape, pts):
    """The pixels inside a polygon."""
    yy, xx = np.mgrid[0:shape[0], 0:shape[1]]
    r = np.zeros(shape, bool)
    for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
        if y0 != y1:
            r ^= ((y0 > yy) != (y1 > yy)) & (xx < (x1 - x0) * (yy - y0) / (y1 - y0) + x0)
    return r


def painted(part, im, limit=None):
    """A material the game knows by name, carrying its painted texture."""
    name = f"{who.race}_{part}"
    m = material(name, "FFFFFF")
    if limit and max(im.size) > limit:
        k = limit / max(im.size)
        im.scale(int(im.size[0] * k), int(im.size[1] * k))
        im.pack()
    im.name = name
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = im
    b = m.node_tree.nodes["Principled BSDF"]
    m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    m.node_tree.links.new(t.outputs[1], b.inputs["Alpha"])
    return m



# ---- the game's skeleton, and VRoid's parts moved onto it --------------------------------------


def skeleton():
    leg = J["J_Bip_L_UpperLeg"].z - J["J_Bip_L_Foot"].z
    STRIDE["hips"] = 1.11 * leg / (0.995 - 0.088)
    bones = who.bones
    bones.update({
        "hips": (None, J["J_Bip_C_Hips"], J["J_Bip_C_Spine"]),
        "spine": ("hips", J["J_Bip_C_Spine"], J["J_Bip_C_Chest"]),
        "chest": ("spine", J["J_Bip_C_Chest"], J["J_Bip_C_Neck"]),
        "neck": ("chest", J["J_Bip_C_Neck"], J["J_Bip_C_Head"]),
        "head": ("neck", J["J_Bip_C_Head"], J["J_Bip_C_Head"] + Vector((0, 0, 0.24))),
        "tail": ("head", J["J_Bip_C_Head"] + Vector((0, 0.075, 0.04)), J["J_Bip_C_Head"] + Vector((0, 0.12, -0.09))),   # the long hair at the neck
    })
    old_arm = 22   # the moves are written for arms resting this far from straight down; VRoid's rest level with the ground
    FROM.update({b + n: Matrix.Rotation(math.radians((90 - old_arm) * s), 3, "Y") for b in ("arm", "forearm", "hand") for n, s in SIDES})
    REST.update(arm_L=turn(ry=-18), arm_R=turn(ry=18))
    for n, s in SIDES:
        j = lambda k: J[f"J_Bip{n}_{k}"]
        bones["shoulder" + n] = ("chest", j("Shoulder"), j("UpperArm"))
        bones["arm" + n] = ("shoulder" + n, j("UpperArm"), j("LowerArm"))
        bones["forearm" + n] = ("arm" + n, j("LowerArm"), j("Hand"))
        bones["hand" + n] = ("forearm" + n, j("Hand"), j("Hand") + Vector((0.09 * s, 0, 0)))
        bones["leg" + n] = ("hips", j("UpperLeg"), j("LowerLeg"))
        bones["shin" + n] = ("leg" + n, j("LowerLeg"), j("Foot"))
        bones["foot" + n] = ("shin" + n, j("Foot"), j("ToeBase"))
        bones["coat" + n] = ("hips", (0.075 * s * who.scale, 0.10, J["J_Bip_C_Spine"].z), (0.10 * s * who.scale, 0.16, J["J_Bip_C_Spine"].z - 0.40))


NAMES = {"Hips": "hips", "Spine": "spine", "Chest": "chest", "UpperChest": "chest", "Neck": "neck", "Head": "head", "Shoulder": "shoulder", "UpperArm": "arm", "LowerArm": "forearm", "UpperLeg": "leg", "LowerLeg": "shin", "Foot": "foot", "ToeBase": "foot"}



def bone_for(name):
    """The game's bone for one of VRoid's. A race's own cloth goes first, through who.bone_of."""
    own = who.bone_of(name)
    if own:
        return own
    kind, side_, rest = name.split("_", 3)[1:4] if name.count("_") > 2 else (name.split("_") + ["", "", ""])[1:4]
    if kind == "Bip":
        return NAMES.get(rest, "hand") + ("" if side_ == "C" else "_" + side_)
    if "Hair" in name or "Eye" in name:
        return "head"
    if "Bust" in name:
        return "chest"
    return "hips"


MESHES = {n: Mesh(n) for n in ("body", "face", "hair", "clothes")}
OWN = {n: {} for n in MESHES}   # vertex normals that must survive


def take(part, key, into, mat, keep=lambda c, w: True, weigh=None, move=None, normal=None, closed=None, faces_of=None):
    """Copy one VRoid material's faces, posed as they stand now, with their weights renamed."""
    o = parts[part]
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    base, to = o.data, o.matrix_world
    index = next(i for i, m in enumerate(base.materials) if key in m.name)
    names = {g.index: bone_for(g.name) for g in o.vertex_groups}
    uv = base.uv_layers.active.data
    mesh = MESHES[into]
    blink = base.shape_keys.key_blocks["Fcl_EYE_Close"].data if closed is not None else None
    slot = mesh.slot(mat)
    made = {}
    for p in base.polygons:
        if p.material_index != index or (faces_of and not faces_of(p.index)):
            continue
        w0 = {}
        for g in base.vertices[p.vertices[0]].groups:
            w0[names[g.group]] = w0.get(names[g.group], 0) + g.weight
        if not keep(who.settle(to @ p.center * who.scale), w0):
            continue
        face = []
        for li in p.loop_indices:
            vi = base.loops[li].vertex_index
            k = (vi, round(uv[li].uv[0], 5), round(uv[li].uv[1], 5))
            if k not in made:
                c = who.settle(to @ ev.vertices[vi].co * who.scale)
                w = {}
                for g in base.vertices[vi].groups:
                    w[names[g.group]] = w.get(names[g.group], 0) + g.weight
                if weigh:
                    w = weigh(c, w)
                total = sum(w.values()) or 1
                n_ = (to.to_3x3() @ ev.corner_normals[li].vector).normalized()
                if normal:
                    n_ = normal(c, n_).normalized()
                if move:
                    c = move(c)
                made[k] = i = len(mesh.verts)
                mesh.verts.append(c)
                mesh.weights.append({b: a / total for b, a in w.items() if a / total > 0.004})
                mesh.colors.append((1, 1, 1, 1))
                mesh.uvs.append(tuple(uv[li].uv))
                OWN[into][i] = n_
                if closed is not None:
                    closed[i] = c + (to.to_3x3() @ (blink[vi].co - base.vertices[vi].co)) * who.scale
            face.append(made[k])
        if len(set(face)) > 2:
            mesh.faces.append(face)
            mesh.face_mats.append(slot)


def shows_hand(c, w):
    """The skin past the cuff."""
    return sum(a for b, a in w.items() if b.startswith("hand")) > 0.3 or (sum(a for b, a in w.items() if b.startswith("forearm")) > 0.5 and abs(c.x) > J["J_Bip_L_Hand"].x - 0.05)


def skins():
    """The skin's and the face's materials, made first so every race lists them in the same order."""
    skin_image, face_image = image_of(source("Body", "Body_00_SKIN")), image_of(source("Face", "Face_00_SKIN"))
    return painted("skin", skin_image, 1024), painted("face", face_image, 1024)


def face(skin):
    """A face is lit as if it were a smooth ball, so no nose or cheek breaks the edge of the shade."""
    ball = J["J_Bip_C_Head"] + Vector((0, 0.01, 0.075))
    round_ = lambda c, n: Vector(((c.x - ball.x) * 1.0, (c.y - ball.y) * 1.0, (c.z - ball.z) * 0.45)).normalized() * 0.85 + n * 0.15
    take("Face", "Face_00_SKIN", "face", skin, normal=round_, closed=who.closed)
    for key, name, limit in (("EyeWhite", "eye_white", 512), ("EyeIris", "eye_iris", 512), ("EyeHighlight", "eye_shine", 512), ("FaceEyeline", "eye_line", 1024), ("FaceBrow", "brow", 1024), ("FaceMouth", "mouth", 512)):
        take("Face", key, "face", painted(name, image_of(source("Face", key)), limit), closed=who.closed)


def make_sword():
    """Modelled at the origin and then moved into the right hand."""
    gold, red = material("metal_gold", "F0C765"), material("cloth_red", "DC3540")
    steel, leather = material("metal_steel", "D5E0EA"), material("leather_black", "46404C")
    sword = Mesh("sword")
    ONE = {"hand_R": 1}
    rows = []
    for y, w in ((-0.05, 0.021), (-0.08, 0.024), (-0.30, 0.021), (-0.62, 0.021), (-0.70, 0.026), (-0.86, 0.001)):   # leaf-tipped blade
        t = 0.0055 if y > -0.8 else 0.001
        rows.append([Vector((0, y, w)), Vector((t, y, 0)), Vector((0, y, -w)), Vector((-t, y, 0))])
    sword.loft(rows, steel, ONE)
    sword.tube([(0, 0.10, 0), (0, -0.03, 0)], [0.0115, 0.0125], leather, ONE, 12, up=(0, 0, 1), steps=4)
    sword.tube([(0, -0.045, -0.075), (0, -0.030, -0.045), (0, -0.034, 0), (0, -0.030, 0.045), (0, -0.045, 0.075)], [0.004, 0.009, 0.013, 0.009, 0.004], gold, ONE, 10, up=(1, 0, 0), steps=12)
    sword.tube([(0, 0.098, 0), (0, 0.112, 0), (0, 0.128, 0)], [0.010, 0.017, 0.006], gold, ONE, 12, up=(0, 0, 1), steps=5)
    sword.tube([(-0.0125, -0.034, 0), (0.0125, -0.034, 0)], [0.009, 0.009], red, ONE, 8, up=(0, 0, 1))
    sword.verts = [who.fist + FROM["hand_R"].inverted() @ v for v in sword.verts]
    return sword


# ---- clips ----------------------------------------------------------------------------


def both(name, l, r=None):
    """A pose for a left and right pair. The right side mirrors the left unless given."""
    r = r if r is not None else (l[0], -l[1], -l[2])
    return {name + "_L": l, name + "_R": r}


STAND = {**both("arm", (6, 27, 0)), **both("forearm", (-16, 0, 0)), **both("leg", (0, -2, 0))}
READY = {"hips": (4, 0, -22), "spine": (4, 0, 4), "chest": (4, 0, 8), "neck": (0, 0, 5), "head": (-6, 0, 6),
         "arm_R": (-26, -14, -8), "forearm_R": (-52, 0, 14), "hand_R": (-8, 0, 0), "arm_L": (8, 18, 0), "forearm_L": (-48, 0, 10),
         "leg_L": (-24, -5, 0), "shin_L": (30, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (16, 7, 0), "shin_R": (24, 0, 0), "foot_R": (-24, 0, 0)}
LOW = (0, 0, -0.055)


plain_clip = make_clip


def make_clip(rig, name, seconds, keys, base=None, loop=False):
    """The coat tails are driven by the legs: each is pushed back by its own leg, hangs straight when the body leans, and lifts with speed."""
    flare = {"walk": 5, "run": 16, "sprint": 26, "jump": 12, "fall": 38, "dodge": 22}.get(name, 3)
    out = []
    for key in keys:
        p = {**(base or {}), **key[1]}
        lean = p.get("hips", (0, 0, 0))[0]
        tails = {}
        for n, s in (("_L", 1), ("_R", -1)):
            leg = p.get("leg" + n, (0, 0, 0))[0]
            tails["coat" + n] = (max(leg * 0.95 + 4, min(-lean, 0) * 0.4 + flare), -3 * s, 0)
        out.append((key[0], {**key[1], **tails}, *key[2:]))
    plain_clip(rig, name, seconds, out, base, loop)


def gait(rig, name, seconds, lean, swing, knee, lift, arm, elbow, bounce, twist):
    def step(l, r, sl, sr, fl, fr, a, z, y=0):
        return ({"hips": (lean * 0.4, y, a * twist), "spine": (lean * 0.3, 0, -a * twist * 0.7), "chest": (lean * 0.3, 0, -a * twist * 1.1), "neck": (-lean * 0.3, 0, a * twist * 0.4), "head": (-lean * 0.45, 0, a * twist * 0.4),
                 "arm_L": (a * arm + 6, 24, 0), "arm_R": (-a * arm + 6, -24, 0), "forearm_L": (-elbow + min(a, 0) * elbow * 0.35, 0, 8), "forearm_R": (-elbow - max(a, 0) * elbow * 0.35, 0, -8),
                 "leg_L": (l, -1, 0), "leg_R": (r, 1, 0), "shin_L": (sl, 0, 0), "shin_R": (sr, 0, 0), "foot_L": (fl, 0, 0), "foot_R": (fr, 0, 0), "tail": (-lean * 1.2 - z * 120, 0, 0)}, (0, 0, z))
    half = [(-swing, swing * 0.85, knee * 0.18, knee * 0.45, -12, 26, 1, -bounce), (-swing * 0.45, swing * 0.35, knee * 0.38, knee, 0, 20, 0.6, -bounce * 1.6),
            (swing * 0.25, -swing * 0.55, knee * 0.15, knee * 0.95, 4, 5, -0.2, lift * 0.4), (swing * 0.8, -swing * 1.0, knee * 0.2, knee * 0.45, 24, -4, -0.85, lift)]
    keys = []
    for i, (l, r, sl, sr, fl, fr, a, z) in enumerate(half):
        keys.append((i / 8, *step(l, r, sl, sr, fl, fr, a, z)))
    for i, (l, r, sl, sr, fl, fr, a, z) in enumerate(half):
        keys.append((0.5 + i / 8, *step(r, l, sr, sl, fr, fl, -a, z)))
    make_clip(rig, name, seconds, keys, loop=True)


def make_moves(rig):
    make_clip(rig, "idle", 3.2, [
        (0.0, {}), (0.5, {"spine": (-1, 0, 0), "chest": (-2.5, 0, 0), "head": (2, 0, 2), **both("arm", (7, 25, 0)), **both("forearm", (-19, 0, 0)), "tail": (3, 0, 0)}, (0, 0, -0.004))], STAND, loop=True)
    make_clip(rig, "ready", 1.8, [(0.0, {}, LOW), (0.5, {"chest": (7, 0, 8), "arm_R": (-29, -14, -8), "forearm_L": (-52, 0, 10)}, (0, 0, -0.066))], READY, loop=True)
    gait(rig, "walk", 1.0, 4, 24, 42, 0.004, 20, 18, 0.014, 6)
    gait(rig, "run", 0.62, 15, 42, 92, 0.030, 40, 78, 0.030, 10)
    gait(rig, "sprint", 0.50, 27, 54, 112, 0.045, 58, 88, 0.034, 13)

    make_clip(rig, "jump", 0.5, [(0, {**both("leg", (-20, -2, 0)), **both("shin", (40, 0, 0)), **both("arm", (30, 30, 0)), "chest": (12, 0, 0)}, (0, 0, -0.06)),
                                 (0.4, {"leg_L": (-46, -2, 0), "shin_L": (70, 0, 0), "leg_R": (14, 2, 0), "shin_R": (30, 0, 0), **both("foot", (28, 0, 0)), **both("arm", (-30, 2, 0)), "chest": (-4, 0, 0)}),
                                 (1, {"leg_L": (-38, -4, 0), "shin_L": (62, 0, 0), "leg_R": (8, 4, 0), "shin_R": (34, 0, 0), **both("foot", (24, 0, 0)), **both("arm", (4, -22, 0)), "head": (6, 0, 0)})], STAND)
    make_clip(rig, "fall", 0.8, [(0, {"leg_L": (-34, -5, 0), "shin_L": (52, 0, 0), "leg_R": (4, 5, 0), "shin_R": (30, 0, 0), **both("foot", (20, 0, 0)), **both("arm", (6, -30, 0)), "head": (10, 0, 0), "tail": (45, 0, 0)}),
                                 (0.5, {"leg_L": (-30, -6, 0), "shin_L": (46, 0, 0), "leg_R": (0, 6, 0), "shin_R": (36, 0, 0), **both("foot", (20, 0, 0)), **both("arm", (10, -36, 0)), "head": (10, 0, 0), "tail": (52, 0, 0)})], STAND, loop=True)
    make_clip(rig, "land", 0.28, [(0, {**both("leg", (-46, -6, 0)), **both("shin", (80, 0, 0)), **both("foot", (-34, 0, 0)), "chest": (18, 0, 0), "head": (-10, 0, 0), **both("arm", (20, 6, 0))}, (0, 0, -0.17)), (1, {})], STAND)

    # Three swings: down from the right, back up from the left, then a full turn of the body into a heavy downward cut.
    S1 = {"hips": (6, 0, 34), "spine": (4, 0, 12), "chest": (6, 0, 24), "head": (-6, 0, -44)}
    make_clip(rig, "swing1", 0.45, [
        (0.0, {"hips": (2, 0, -34), "spine": (0, 0, -12), "chest": (-4, -4, -26), "head": (-2, 0, 48), "arm_R": (-128, -30, -52), "forearm_R": (-62, 0, 0), "hand_R": (-10, 0, 0)}, LOW),
        (0.22, {"hips": (4, 0, -26), "spine": (0, 0, -14), "chest": (-6, -4, -30), "head": (-2, 0, 46), "arm_R": (-142, -34, -46), "forearm_R": (-74, 0, 0), "hand_R": (-22, 0, 0)}, (0, 0.01, -0.05)),
        (0.48, {**S1, "arm_R": (-62, 10, 46), "forearm_R": (-14, 0, 0), "hand_R": (28, 0, 0), "leg_L": (-40, -5, 0), "shin_L": (44, 0, 0), "leg_R": (30, 7, 0), "shin_R": (18, 0, 0)}, (0, -0.06, -0.10)),
        (0.72, {**S1, "arm_R": (-34, 30, 58), "forearm_R": (-26, 0, 0), "hand_R": (30, 0, 0), "leg_L": (-40, -5, 0), "shin_L": (46, 0, 0), "leg_R": (30, 7, 0), "shin_R": (18, 0, 0)}, (0, -0.06, -0.11)),
        (1.0, {**S1, "arm_R": (-36, 30, 52), "forearm_R": (-34, 0, 0), "hand_R": (22, 0, 0), "leg_L": (-36, -5, 0), "shin_L": (42, 0, 0), "leg_R": (26, 7, 0)}, (0, -0.04, -0.09))], READY)
    S2 = {"hips": (2, 0, -38), "spine": (-2, 0, -14), "chest": (-4, 0, -30), "head": (-4, 0, 58)}
    make_clip(rig, "swing2", 0.45, [
        (0.0, {**S1, "arm_R": (-36, 32, 58), "forearm_R": (-40, 0, 0), "hand_R": (20, 0, 0)}, (0, -0.04, -0.09)),
        (0.2, {**S1, "hips": (8, 0, 40), "arm_R": (-38, 36, 66), "forearm_R": (-52, 0, 0), "hand_R": (14, 0, 0)}, (0, -0.04, -0.11)),
        (0.46, {**S2, "arm_R": (-84, -20, -44), "forearm_R": (-10, 0, 0), "hand_R": (10, 0, 0), "leg_L": (12, -6, 0), "shin_L": (22, 0, 0), "leg_R": (-32, 8, 0), "shin_R": (36, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.07, -0.07)),
        (0.7, {**S2, "arm_R": (-104, -40, -70), "forearm_R": (-22, 0, 0), "hand_R": (-4, 0, 0), "leg_L": (12, -6, 0), "shin_L": (22, 0, 0), "leg_R": (-32, 8, 0), "shin_R": (36, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.07, -0.07)),
        (1.0, {**S2, "arm_R": (-104, -38, -60), "forearm_R": (-40, 0, 0), "hand_R": (-10, 0, 0), "leg_L": (8, -6, 0), "shin_L": (26, 0, 0), "leg_R": (-26, 8, 0), "shin_R": (32, 0, 0), "foot_R": (-6, 0, 0)}, (0, -0.05, -0.06))], READY)
    TWO = {"arm_L": (-128, 20, 26), "forearm_L": (-60, 0, 20)}
    make_clip(rig, "swing3", 0.7, [
        (0.0, {**S2, "arm_R": (-110, -34, -50), "forearm_R": (-46, 0, 0)}, (0, -0.04, -0.07)),
        (0.30, {"hips": (-10, 0, -14), "spine": (-8, 0, -4), "chest": (-14, 0, -8), "head": (18, 0, 22), "arm_R": (-172, -12, -10), "forearm_R": (-66, 0, 0), "hand_R": (-26, 0, 0), **TWO, "leg_L": (-52, -4, 0), "shin_L": (74, 0, 0), "leg_R": (8, 6, 0), "shin_R": (14, 0, 0), "foot_R": (14, 0, 0)}, (0, 0, 0.09)),
        (0.52, {"hips": (24, 0, 6), "spine": (14, 0, 2), "chest": (20, 0, 4), "head": (-34, 0, -10), "arm_R": (-58, 6, 14), "forearm_R": (-10, 0, 0), "hand_R": (34, 0, 0), "arm_L": (24, 10, 0), "forearm_L": (-30, 0, 0), "leg_L": (-62, -6, 0), "shin_L": (70, 0, 0), "foot_L": (-10, 0, 0), "leg_R": (34, 8, 0), "shin_R": (40, 0, 0)}, (0, -0.12, -0.21)),
        (0.78, {"hips": (24, 0, 6), "spine": (12, 0, 2), "chest": (18, 0, 4), "head": (-32, 0, -10), "arm_R": (-52, 8, 14), "forearm_R": (-14, 0, 0), "hand_R": (36, 0, 0), "arm_L": (26, 10, 0), "forearm_L": (-30, 0, 0), "leg_L": (-62, -6, 0), "shin_L": (72, 0, 0), "foot_L": (-10, 0, 0), "leg_R": (34, 8, 0), "shin_R": (42, 0, 0)}, (0, -0.12, -0.22)),
        (1.0, {}, LOW)], READY)

    GUARD = {"hips": (6, 0, -30), "spine": (4, 0, 8), "chest": (4, 0, 14), "head": (-4, 0, 12), "arm_R": (-70, 8, 24), "forearm_R": (-78, 0, 34), "hand_R": (-6, -58, 0), "arm_L": (-58, 6, -26), "forearm_L": (-84, 0, -20),
             "leg_L": (-34, -6, 0), "shin_L": (44, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (24, 9, 0), "shin_R": (28, 0, 0), "foot_R": (-26, 0, 0)}
    make_clip(rig, "guard", 1.2, [(0, {}, (0, 0, -0.10)), (0.5, {"chest": (6, 0, 14)}, (0, 0, -0.106))], GUARD, loop=True)
    make_clip(rig, "parry", 0.35, [(0, {}, (0, 0, -0.10)), (0.25, {"arm_R": (-92, -20, -10), "forearm_R": (-40, 0, 20), "chest": (-6, 0, -10), "hips": (2, 0, -16)}, (0, -0.05, -0.08)), (1, {}, (0, 0, -0.10))], GUARD)
    make_clip(rig, "blocked", 0.3, [(0, {}, (0, 0, -0.10)), (0.3, {"chest": (-10, 0, 10), "spine": (-6, 0, 8), "head": (8, 0, 10)}, (0, 0.07, -0.13)), (1, {}, (0, 0, -0.10))], GUARD)
    make_clip(rig, "dodge", 0.45, [
        (0, {"hips": (24, 0, 0), "chest": (22, 0, 0), "head": (-24, 0, 0), **both("leg", (-40, -4, 0)), **both("shin", (74, 0, 0)), **both("arm", (30, 20, 0)), **both("forearm", (-60, 0, 0))}, (0, 0, -0.16)),
        (0.35, {"hips": (44, 0, 0), "chest": (22, 0, 0), "head": (-46, 0, 0), "leg_L": (-74, -4, 0), "shin_L": (66, 0, 0), "leg_R": (26, 4, 0), "shin_R": (46, 0, 0), "foot_R": (24, 0, 0), **both("arm", (62, 14, 0)), **both("forearm", (-24, 0, 0)), "tail": (-40, 0, 0)}, (0, 0, -0.24)),
        (0.75, {"hips": (30, 0, 0), "chest": (20, 0, 0), "head": (-34, 0, 0), "leg_L": (-66, -4, 0), "shin_L": (88, 0, 0), "leg_R": (22, 4, 0), "shin_R": (52, 0, 0), **both("arm", (40, 16, 0)), **both("forearm", (-40, 0, 0))}, (0, 0, -0.22)),
        (1, {}, LOW)], READY)
    make_clip(rig, "hurt", 0.35, [(0, {}, LOW), (0.25, {"hips": (-10, 0, -8), "spine": (-10, 0, 0), "chest": (-18, 0, -14), "head": (16, 0, 0), **both("arm", (-24, -4, 0))}, (0, 0.10, -0.08)), (1, {}, LOW)], READY)
    DOWN = {"hips": (84, 0, 0), "spine": (6, 0, 6), "chest": (4, 0, 6), "head": (-10, 0, 52), "arm_L": (-150, -10, 0), "forearm_L": (-40, 0, 0), "arm_R": (-20, -10, 0), "forearm_R": (-30, 0, 0), "leg_L": (6, -8, 0), "shin_L": (14, 0, 0), "leg_R": (-16, 10, 0), "shin_R": (36, 0, 0), **both("foot", (50, 0, 0))}
    make_clip(rig, "down", 1.1, [(0, {}, LOW), (0.35, {"hips": (12, 0, 0), "chest": (20, 0, 0), "head": (24, 0, 0), **both("leg", (-36, -4, 0)), **both("shin", (118, 0, 0)), **both("foot", (40, 0, 0)), **both("arm", (10, 22, 0))}, (0, 0.0, -0.40)), (0.75, DOWN, (0, -0.42, -0.80)), (1, DOWN, (0, -0.42, -0.80))], READY)
    KNEEL = {"hips": (4, 0, 0), "chest": (8, 0, 0), "head": (14, 0, 0), "leg_L": (-84, -4, 0), "shin_L": (92, 0, 0), "foot_L": (-8, 0, 0), "leg_R": (2, 6, 0), "shin_R": (88, 0, 0), "foot_R": (52, 0, 0), "arm_L": (-44, 16, 0), "forearm_L": (-50, 0, 0), "arm_R": (6, -18, 0)}
    make_clip(rig, "rise", 1.6, [(0, KNEEL, (0, 0, -0.44)), (0.45, {**KNEEL, "head": (-6, 0, 0)}, (0, 0, -0.43)), (1, {})], STAND)


# ---- build -------------------------------------------------------------------------------


def finish(out, preview=None):
    """The rig, the sword, every move, and the file. With a preview folder also a picture of the moves."""
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    rig = make_rig(who.race, who.bones)
    sword = make_sword()
    make_moves(rig)
    for n, mesh in MESHES.items():
        o = mesh.build(rig, turned=True)
        me = o.data
        if n != "hair":
            normals = [tuple(OWN[n].get(l.vertex_index, me.vertices[l.vertex_index].normal)) for l in me.loops]
            me.normals_split_custom_set(normals)
        if n == "face":
            o.shape_key_add(name="Basis")
            k = o.shape_key_add(name="blink")
            k.value = 0
            for i, p in who.closed.items():
                k.data[i].co = p
    sword.build(rig)
    if preview:
        sheet(os.path.join(preview, f"{who.race}-moves.png"), [("idle", 0), ("ready", 0), ("walk", 0.12), ("run", 0), ("run", 0.15), ("sprint", 0.12), ("jump", 0.2), ("fall", 0.2), ("land", 0), ("dodge", 0.16),
              ("swing1", 0.1), ("swing1", 0.2), ("swing2", 0.09), ("swing2", 0.2), ("swing3", 0.21), ("swing3", 0.36), ("guard", 0), ("parry", 0.09), ("down", 1.1), ("rise", 0)], 7,
              yaw=-40, target=(0, -0.05, 0.95), distance=5.2, height=0.15)
    for o in list(bpy.data.objects):
        o.select_set(False)
        if o.type == "CAMERA":
            bpy.data.objects.remove(o)
    export(out)
