"""Hands a sculpted person to the game: its skeleton, its materials, the sword and every move from figure.py."""
import math

import numpy as np

import figure
import kit
from kit import FROM, REST, STRIDE, Matrix, Vector, material, turn

from .view import image

FACE = {"face", "eye_white", "eye_iris", "eye_line", "eye_shine", "brow", "mouth"}


def skeleton(person):
    k, own = person.k, person.bones
    b = figure.who.bones
    # how long the legs are decides how long the steps are
    STRIDE["hips"] = 1.11 * (own["leg_L"][1][2] - own["foot_L"][1][2]) * k / (0.995 - 0.088)
    b.clear()
    b.update({n: (up, Vector(s * k), Vector(e * k)) for n, (up, s, e) in own.items()})
    arm = own["arm_L"][2] - own["arm_L"][1]
    rest = math.degrees(math.atan2(arm[0], -arm[2]))   # how far the arms rest from straight down; the moves are written for 22
    for n, s in (("_L", 1), ("_R", -1)):
        FROM.update({p + n: Matrix.Rotation(math.radians((rest - 22) * s), 3, "Y") for p in ("arm", "forearm", "hand")})
    REST.update(arm_L=turn(ry=-18), arm_R=turn(ry=18))


def painted(name, pic):
    m = material(name, "FFFFFF")
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = image(name, pic)
    b = m.node_tree.nodes["Principled BSDF"]
    m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    m.node_tree.links.new(t.outputs[1], b.inputs["Alpha"])
    return m


def export(person, out, preview=None):
    who = figure.who
    who.race, who.scale = person.race, person.k
    skeleton(person)
    who.fist = Vector(person.fist * person.k)
    who.closed = {}
    mats = {}
    for p in person.parts:
        if p.name not in mats:
            mats[p.name] = painted(f"{person.race}_{p.name}", p.picture)
        into = "face" if p.name in FACE else "body" if p.name.startswith(("skin", "hair")) else "clothes"
        mesh = figure.MESHES[into]
        base, slot = len(mesh.verts), mesh.slot(mats[p.name])
        w = np.stack(list(p.weights.values()), 1)
        names = list(p.weights)
        keep = np.argsort(-w, 1)[:, :4]
        for i, v in enumerate(p.verts * person.k):
            mesh.verts.append(Vector(v))
            ws = {names[j]: float(w[i, j]) for j in keep[i] if w[i, j] > 0.004}
            t = sum(ws.values()) or 1
            mesh.weights.append({b: a / t for b, a in ws.items()} or {"hips": 1.0})
            ink = 1.0 if p.line is None else float(p.line[i])
            mesh.colors.append((ink, ink, ink, 1))
            mesh.uvs.append((float(p.uv[i, 0]), float(p.uv[i, 1])))
            if p.normals is not None:
                figure.OWN[into][base + i] = Vector(p.normals[i])
            if into == "face":
                who.closed[base + i] = Vector((p.blink if p.blink is not None else p.verts)[i] * person.k)
        for f in p.faces:
            if len(set(f)) > 2:
                mesh.faces.append(tuple(base + j for j in f))
                mesh.face_mats.append(slot)
    figure.finish(out, preview)
