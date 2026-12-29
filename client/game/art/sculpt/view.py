"""Pictures for judging a sculpt: two-tone light and a thin ink line, close to what the game does. The game itself has the last word."""
import math
import os

import bpy
import numpy as np
from mathutils import Vector

LIFT = {"eye_white": 1, "eye_iris": 2, "eye_line": 4, "mouth": 4, "brow": 5}
SHADE = {"face": "f4d3d6", "skin": "f4d3d6"}


def linear(c):
    c = np.asarray(c, float)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def image(name, pic):
    """pic: rows from the top, colors as painted (sRGB)."""
    h, w = pic.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(np.asarray(pic, np.float32)[::-1].ravel())
    im.pack()
    return im


def toon(name, im, edge=0.05, shade="b3a9d2", unlit=False, light=(-0.45, -0.72, 0.62)):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t, l = m.node_tree.nodes, m.node_tree.links
    t.clear()
    out, em, tex = t.new("ShaderNodeOutputMaterial"), t.new("ShaderNodeEmission"), t.new("ShaderNodeTexImage")
    tex.image = im
    color = tex.outputs[0]
    if not unlit:
        geo, dot, ramp_, mul = t.new("ShaderNodeNewGeometry"), t.new("ShaderNodeVectorMath"), t.new("ShaderNodeMapRange"), t.new("ShaderNodeMix")
        dot.operation = "DOT_PRODUCT"
        dot.inputs[1].default_value = Vector(light).normalized()
        l.new(geo.outputs["Normal"], dot.inputs[0])
        ramp_.inputs[1].default_value, ramp_.inputs[2].default_value = edge - 0.04, edge + 0.04
        l.new(dot.outputs["Value"], ramp_.inputs[0])
        mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
        mul.inputs[0].default_value = 1
        tint = t.new("ShaderNodeMix")
        tint.data_type = "RGBA"
        s = linear([int(shade[i:i + 2], 16) / 255 for i in (0, 2, 4)])
        tint.inputs[6].default_value, tint.inputs[7].default_value = (*s, 1), (1, 1, 1, 1)
        l.new(ramp_.outputs[0], tint.inputs[0])
        l.new(color, mul.inputs[6])
        l.new(tint.outputs[2], mul.inputs[7])
        color = mul.outputs[2]
    l.new(color, em.inputs[0])
    clear, mixer = t.new("ShaderNodeBsdfTransparent"), t.new("ShaderNodeMixShader")
    l.new(tex.outputs[1], mixer.inputs[0])
    l.new(clear.outputs[0], mixer.inputs[1])
    l.new(em.outputs[0], mixer.inputs[2])
    l.new(mixer.outputs[0], out.inputs[0])
    m.surface_render_method = "BLENDED" if unlit else "DITHERED"
    return m


def ink(color=(0.05, 0.02, 0.03)):
    m = bpy.data.materials.get("ink")
    if not m:
        m = bpy.data.materials.new("ink")
        m.use_nodes = True
        t, l = m.node_tree.nodes, m.node_tree.links
        t.clear()
        out, em = t.new("ShaderNodeOutputMaterial"), t.new("ShaderNodeEmission")
        em.inputs[0].default_value = (*color, 1)
        l.new(em.outputs[0], out.inputs[0])
        m.use_backface_culling = True
    return m


def put(part, at=(0, 0, 0), line=0.0009, pictures={}):
    """Add a Part to the scene."""
    key = part.name
    if part.picture is not None:
        pictures[key] = image(key, part.picture)
    me = bpy.data.meshes.new(key)
    v = part.verts + np.asarray(at, float)
    flip = key in LIFT
    if flip:
        v = v.copy()
        v[:, 1] -= 0.0003 * LIFT[key]
    me.from_pydata(v.tolist(), [], part.faces)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    layer = me.uv_layers.new(name="picture")
    idx = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", idx)
    layer.data.foreach_set("uv", part.uv[idx].ravel())
    kind = key.split("_")[0]
    me.materials.append(toon(key, pictures[key], edge=-0.25 if key == "face" else 0.0, shade=key[5:] if kind == "hair" else SHADE.get(kind, "b3a9d2"), unlit=flip))
    if part.normals is not None:
        me.normals_split_custom_set_from_vertices(part.normals.tolist())
    ob = bpy.data.objects.new(key, me)
    bpy.context.scene.collection.objects.link(ob)
    if not flip and line:
        me.materials.append(ink())
        s = ob.modifiers.new("ink", "SOLIDIFY")
        s.thickness, s.offset, s.use_flip_normals, s.material_offset = line, 1, True, 1
        s.use_rim = False
        if part.line is not None:
            g = ob.vertex_groups.new(name="line")
            for i, x in enumerate(part.line):
                g.add([i], float(x), "REPLACE")
            s.vertex_group = "line"
    if part.blink is not None:
        ob.shape_key_add(name="Basis")
        k = ob.shape_key_add(name="blink")
        b = part.blink + np.asarray(at, float)
        if flip:
            b = b.copy()
            b[:, 1] -= 0.0003 * LIFT[key]
        k.data.foreach_set("co", b.ravel())
        k.value = 0
    return ob


def shot(path, target, distance, yaw=0, height=0.0, size=(700, 800), lens=85, back=(0.80, 0.84, 0.88)):
    sc = bpy.context.scene
    cam = bpy.data.objects.get("cam") or bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    a = math.radians(yaw)
    cam.location = Vector(target) + Vector((math.sin(a), -math.cos(a), height)) * distance
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens, cam.data.clip_start = lens, 0.01
    sc.camera = cam
    sc.render.engine = "BLENDER_EEVEE"
    sc.eevee.taa_render_samples = 16
    sc.view_settings.view_transform = "Standard"
    if not sc.world:
        sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (*linear(back), 1)
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(path, check_existing=False)
    px = np.empty(size[0] * size[1] * 4, np.float32)
    im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    return px.reshape(size[1], size[0], 4)[::-1]


def plan(path, yaw, low, high, side):
    """One view without perspective, on a clear ground: square, from height low to height high."""
    sc = bpy.context.scene
    shot(path, (0, 0, (low + high) / 2), 6, yaw, 0, size=(side, side))   # sets up camera and light
    cam = sc.camera
    cam.data.type, cam.data.ortho_scale = "ORTHO", high - low
    sc.render.film_transparent = True
    sc.render.image_settings.color_mode = "RGBA"
    bpy.ops.render.render(write_still=True)
    cam.data.type = "PERSP"
    sc.render.film_transparent = False


def sheet(path, rows):
    """rows: lists of pictures of one height, side by side."""
    out = np.vstack([np.hstack(r) for r in rows])
    im = bpy.data.images.new("sheet", out.shape[1], out.shape[0])
    im.pixels.foreach_set(out[::-1].astype(np.float32).ravel())
    im.filepath_raw, im.file_format = path, "PNG"
    im.save()


def blink(value):
    for o in bpy.data.objects:
        if o.type == "MESH" and o.data.shape_keys:
            o.data.shape_keys.key_blocks["blink"].value = value
