"""Shared parts for the model scripts: lofted bodies, projected face shapes, rigs, clips and export.

Models face -Y with +Z up, in metres. +X is the character's left. Colors live in materials; the look lives in the game's shader.
"""
import math
import sys

import bpy
from mathutils import Matrix, Vector

TAU = math.tau


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def srgb(hexcode):
    c = [int(hexcode[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c] + [1]


def material(name, hexcode):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        m.diffuse_color = srgb(hexcode)
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = srgb(hexcode)
        b.inputs["Roughness"].default_value = 1
    return m


def lerp(a, b, t):
    return a + (b - a) * t


def curve(points, t):
    """Smooth value through (position, value) pairs. Values are numbers or tuples."""
    if t <= points[0][0]:
        return points[0][1]
    for (a, va), (b, vb) in zip(points, points[1:]):
        if t <= b:
            k = (t - a) / (b - a)
            k = k * k * (3 - 2 * k) * 0.5 + k * 0.5
            return tuple(lerp(x, y, k) for x, y in zip(va, vb)) if isinstance(va, tuple) else lerp(va, vb, k)
    return points[-1][1]


class Mesh:
    """Vertices, faces, bone weights and colors, gathered part by part."""

    def __init__(self, name):
        self.name, self.verts, self.faces, self.weights, self.mats, self.face_mats = name, [], [], [], [], []
        self.colors, self.uvs, self.normals = [], [], []   # one per vertex: tint, (across, along), (direction, how much it wins)

    def slot(self, mat):
        if mat not in self.mats:
            self.mats.append(mat)
        return self.mats.index(mat)

    def add(self, verts, faces, mat, weights, color=None, uv=None, normal=None):
        """color, uv and normal are functions of a vertex, or lists with one entry per vertex."""
        def each(what, default):
            return [default] * len(verts) if what is None else [what(Vector(v)) for v in verts] if callable(what) else list(what)
        base, slot = len(self.verts), self.slot(mat)
        self.colors += [tuple(c) if len(c) == 4 else (*c, 1) for c in each(color, (1, 1, 1, 1))]
        self.uvs += each(uv, (0, 0))
        self.normals += each(normal, None)
        self.verts += [Vector(v) for v in verts]
        self.faces += [tuple(base + i for i in f) for f in faces]
        self.face_mats += [slot] * len(faces)
        self.weights += [weights(Vector(v)) if callable(weights) else dict(weights) for v in verts]
        return range(base, base + len(verts))

    def loft(self, rings, mat, weights, cap=(True, True), closed=True, color=None, normal=None):
        """Join rings of points, each a list of the same length, into a skin."""
        n = len(rings[0])
        verts, faces = [p for r in rings for p in r], []
        for i in range(len(rings) - 1):
            for j in range(n if closed else n - 1):
                k = (j + 1) % n
                faces.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
        for end, i in ((cap[0], 0), (cap[1], len(rings) - 1)):
            if end:
                c = sum((Vector(p) for p in rings[i]), Vector()) / n
                verts.append(c)
                for j in range(n):
                    a, b = i * n + j, i * n + (j + 1) % n
                    faces.append((len(verts) - 1, b, a) if i == 0 else (len(verts) - 1, a, b))
        return self.add(verts, faces, mat, weights, color, None, normal)

    def sheet(self, grid, thick, mat, weights, lining=None, rim=None, color=None):
        """Cloth with a real thickness and its own lining. grid is rows of points, the outside facing away from the body."""
        h, n = len(grid), len(grid[0])
        inner = []
        for i in range(h):
            for j in range(n):
                p = grid[i][j]
                du = grid[i][min(j + 1, n - 1)] - grid[i][max(j - 1, 0)]
                dv = grid[min(i + 1, h - 1)][j] - grid[max(i - 1, 0)][j]
                out = du.cross(dv).normalized()
                if out.dot(Vector((p.x, p.y, 0.02))) < 0:
                    out.negate()
                inner.append(p - out * thick)
        quads = [(i * n + j, i * n + j + 1, (i + 1) * n + j + 1, (i + 1) * n + j) for i in range(h - 1) for j in range(n - 1)]
        edge = [j for j in range(n)] + [i * n + n - 1 for i in range(1, h)] + [(h - 1) * n + j for j in range(n - 2, -1, -1)] + [i * n for i in range(h - 2, 0, -1)]
        m = h * n
        verts = [p for r in grid for p in r] + inner
        ids = self.add(verts, quads, mat, weights, color)
        base = ids[0]
        for more, look in (([(m + a, m + d, m + c, m + b) for a, b, c, d in quads], lining or mat), ([(a, b, m + b, m + a) for a, b in zip(edge, edge[1:] + edge[:1])], rim or mat)):
            self.faces += [tuple(base + i for i in f) for f in more]
            self.face_mats += [self.slot(look)] * len(more)

    def cord(self, path, radius, mat, weights, sides=6, closed=False, color=None):
        """A thin round trim along any path."""
        path = [Vector(p) for p in path]
        n, rings, side = len(path), [], None
        for i, p in enumerate(path):
            a, b = (path[i - 1], path[(i + 1) % n]) if closed else (path[max(i - 1, 0)], path[min(i + 1, n - 1)])
            d = (b - a).normalized()
            side = (side - d * d.dot(side)).normalized() if side else d.orthogonal().normalized()
            r, up = radius(i / (n - 1)) if callable(radius) else radius, d.cross(side)
            rings.append([p + side * r * math.cos(TAU * j / sides) + up * r * math.sin(TAU * j / sides) for j in range(sides)])
        if closed:
            rings.append([v.copy() for v in rings[0]])
        self.loft(rings, mat, weights, (not closed, not closed), color=color)

    def tube(self, path, radii, mat, weights, sides=14, cap=(True, True), up=(0, -1, 0), power=2.0, steps=None, color=None):
        """A tube along a path. Radii are numbers or (side, depth) pairs, one for each path point."""
        path = [Vector(p) for p in path]
        radii = [r if isinstance(r, tuple) else (r, r) for r in radii]
        if steps:
            at = [0]
            for a, b in zip(path, path[1:]):
                at.append(at[-1] + (b - a).length)
            pts, rad = [(s, tuple(p)) for s, p in zip(at, path)], list(zip(at, radii))
            path = [Vector(curve(pts, at[-1] * i / steps)) for i in range(steps + 1)]
            radii = [curve(rad, at[-1] * i / steps) for i in range(steps + 1)]
        rings = []
        for i, (p, (ra, rb)) in enumerate(zip(path, radii)):
            d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            depth = (Vector(up) - d * d.dot(Vector(up))).normalized()
            side = d.cross(depth)
            rings.append([p + side * ra * sq(math.cos(a), power) + depth * rb * sq(math.sin(a), power)
                          for a in (TAU * j / sides for j in range(sides))])
        return self.loft(rings, mat, weights, cap, color=color)

    def build(self, rig=None, subdivide=0, solidify=0.0):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        for m in self.mats:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", self.face_mats)
        me.polygons.foreach_set("use_smooth", [True] * len(self.faces))
        if any(c != (1, 1, 1, 1) for c in self.colors):
            tint = me.color_attributes.new("tint", "FLOAT_COLOR", "POINT")
            tint.data.foreach_set("color", [x for c in self.colors for x in c])
            me.color_attributes.active_color = tint
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        for bone in {b for w in self.weights for b in w}:
            g = ob.vertex_groups.new(name=bone)
            for i, w in enumerate(self.weights):
                if w.get(bone, 0) > 0.001:
                    g.add([i], w[bone], "REPLACE")
        bpy.context.view_layer.objects.active = ob
        ob.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode="OBJECT")
        if solidify:
            s = ob.modifiers.new("thick", "SOLIDIFY")
            s.thickness, s.offset = solidify, 1
            bpy.ops.object.modifier_apply(modifier="thick")
        if subdivide:
            s = ob.modifiers.new("smooth", "SUBSURF")
            s.levels = s.render_levels = subdivide
            bpy.ops.object.modifier_apply(modifier="smooth")
        ob.select_set(False)
        if any(u != (0, 0) for u in self.uvs):
            layer = me.uv_layers.new(name="strand")
            layer.data.foreach_set("uv", [x for l in me.loops for x in self.uvs[l.vertex_index]])
        if any(self.normals):
            own = [v.normal.copy() for v in me.vertices]
            me.normals_split_custom_set_from_vertices([o if b is None else o.lerp(b[0], b[1]).normalized() for o, b in zip(own, self.normals)])
        if rig:
            ob.parent = rig
            ob.modifiers.new("rig", "ARMATURE").object = rig
        return ob


def spline(points, steps):
    """A smooth line through every point, evenly spaced along its length. Points are tuples of any size."""
    p = [tuple(q) for q in points]
    p = [tuple(2 * a - b for a, b in zip(p[0], p[1]))] + p + [tuple(2 * a - b for a, b in zip(p[-1], p[-2]))]
    fine = []
    for i in range(1, len(p) - 2):
        for k in range(24):
            t = k / 24
            fine.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(*p[i - 1:i + 3])))
    fine.append(p[-2])
    at = [0.0]
    for a, b in zip(fine, fine[1:]):
        at.append(at[-1] + math.dist(a[:3], b[:3]))
    out, j = [], 0
    for i in range(steps + 1):
        s = at[-1] * i / steps
        while j < len(at) - 2 and at[j + 1] < s:
            j += 1
        k = (s - at[j]) / max(at[j + 1] - at[j], 1e-9)
        out.append(tuple(lerp(a, b, min(k, 1)) for a, b in zip(fine[j], fine[j + 1])))
    return out


def sq(v, power):
    """Roundness: 2 is an ellipse, higher is boxier."""
    return math.copysign(abs(v) ** (2 / power), v)


def ring(center, w, front, back, power=2.0, n=24):
    """A flat cross-section with its own front and back depth. Point 0 is the left side, a quarter turn on is the front."""
    out = []
    for j in range(n):
        a = TAU * j / n
        c, s = sq(math.cos(a), power), sq(math.sin(a), power)
        out.append(Vector(center) + Vector((w * c, -(front if s > 0 else back) * s, 0)))
    return out


def chain(joints, blend=0.05):
    """Weights along a chain of (bone, start point) joints, blended across each joint."""
    joints = [(b, Vector(p)) for b, p in joints]

    def at(v):
        w, left = {}, 1.0
        for i in range(len(joints) - 1, 0, -1):
            bone, p = joints[i]
            prev = joints[i - 1][1]
            nxt = joints[i + 1][1] if i + 1 < len(joints) else p + (p - prev)
            axis = ((p - prev).normalized() + (nxt - p).normalized()).normalized()
            k = min(max((v - p).dot(axis) / (2 * blend) + 0.5, 0), 1)
            k = k * k * (3 - 2 * k)
            if left * k > 0.001:
                w[bone] = left * k
            left *= 1 - k
        if left > 0.001:
            w[joints[0][0]] = left
        return w
    return at


def make_rig(name, bones):
    """bones: name -> (parent, head, tail)."""
    rig = bpy.data.objects.new(name, bpy.data.armatures.new(name))
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for b, (parent, head, tail) in bones.items():
        e = rig.data.edit_bones.new(b)
        e.head, e.tail = head, tail
        if parent:
            e.parent = rig.data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    return rig


def turn(rx=0, ry=0, rz=0):
    """Degrees about the character's own axes, Y first, then X, then Z."""
    return (Matrix.Rotation(math.radians(rz), 3, "Z") @ Matrix.Rotation(math.radians(rx), 3, "X") @ Matrix.Rotation(math.radians(ry), 3, "Y"))


FPS = 60


STRIDE = {"hips": 1.0}   # how much longer the legs are than the ones the clips were written for
REST = {}   # bone -> a turn applied before every pose, so poses can be written against another rest pose


def make_clip(rig, name, seconds, keys, base=None, loop=False):
    """keys: [(share of the clip, {bone: (rx, ry, rz)}, optional hips offset, optional {bone: offset} that pulls bones away from their parents)]. A bone missing from a key keeps its base pose."""
    act = bpy.data.actions.new(name)
    rig.animation_data_create()
    rig.animation_data.action = act
    if loop:
        keys = keys + [(1.0, *keys[0][1:])]
    base = base or {}
    names = [b.name for b in rig.pose.bones]
    pulled = {b for key in keys if len(key) > 3 for b in key[3]}
    last = {}
    for key in keys:
        t, pose, off = key[0], {**base, **key[1]}, Vector(key[2] if len(key) > 2 else (0, 0, 0)) * STRIDE["hips"]
        frame = 1 + t * seconds * FPS
        for b in names:
            pb, rest = rig.pose.bones[b], rig.data.bones[b].matrix_local.to_3x3()
            q = (rest.inverted() @ turn(*pose.get(b, (0, 0, 0))) @ REST.get(b, Matrix.Identity(3)) @ rest).to_quaternion()
            if b in last and last[b].dot(q) < 0:
                q.negate()
            last[b] = q
            pb.rotation_quaternion = q
            pb.keyframe_insert("rotation_quaternion", frame=frame)
            if rig.data.bones[b].parent is None:
                pb.location = rest.inverted() @ off
                pb.keyframe_insert("location", frame=frame)
            elif b in pulled:
                pb.location = rest.inverted() @ Vector((key[3] if len(key) > 3 else {}).get(b, (0, 0, 0)))
                pb.keyframe_insert("location", frame=frame)
    track = rig.animation_data.nla_tracks.new()
    track.name = name
    track.strips.new(name, 1, act).name = name
    track.mute = True
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_quaternion, pb.location = (1, 0, 0, 0), (0, 0, 0)


def export(path):
    bpy.context.scene.render.fps = FPS
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", export_animation_mode="NLA_TRACKS", export_force_sampling=True,
                              export_vertex_color="ACTIVE", export_all_vertex_colors=False, export_yup=True, export_morph_normal=False)


def shot(path, target=(0, 0, 0.9), distance=4.0, yaw=25, height=0.2, lens=60, size=(900, 1200), clip=None, at=0.0, ink=0.0):
    """A quick flat-lit look at the scene, for checking shapes."""
    sc = bpy.context.scene
    for t in [o for o in bpy.data.objects if o.type == "ARMATURE" and o.animation_data]:
        for tr in t.animation_data.nla_tracks:
            tr.mute = tr.name != clip
    if clip:
        sc.frame_set(int(1 + at * FPS))
    cam = bpy.data.objects.get("cam") or bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    a = math.radians(yaw)
    cam.location = Vector(target) + Vector((math.sin(a), -math.cos(a), height)) * distance
    cam.rotation_euler = (Vector(target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    sc.camera = cam
    sc.render.engine = "BLENDER_WORKBENCH"
    s = sc.display.shading
    s.light, s.color_type, s.show_object_outline, s.show_cavity = "STUDIO", "MATERIAL", True, True
    s.background_type, s.background_color = "VIEWPORT", (0.45, 0.5, 0.55)
    sc.view_settings.view_transform = "Standard"
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def sheet(path, moments, across, size=(260, 330), **view):
    """One picture of many moments: [(clip, seconds)], left to right, top to bottom."""
    import numpy as np
    rows = math.ceil(len(moments) / across)
    out = np.ones((rows * size[1], across * size[0], 4), dtype=np.float32)
    for i, (clip, at) in enumerate(moments):
        shot(path, clip=clip, at=at, size=size, **view)
        img = bpy.data.images.load(path, check_existing=False)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(size[1], size[0], 4)
        y, x = (rows - 1 - i // across) * size[1], (i % across) * size[0]
        out[y:y + size[1], x:x + size[0]] = px
        bpy.data.images.remove(img)
    img = bpy.data.images.new("sheet", across * size[0], rows * size[1])
    img.pixels = out.ravel()
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()


def args():
    return sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
