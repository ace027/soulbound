"""The town, farms and landmarks of the Sunfields. blender -b -P town.py -- <out folder> [preview folder] [only these names, comma separated]

Everything is built from a few parts: bevelled blocks, posts, curved roofs and windows. Fronts face -Y, which is +Z in the game.
The look (roof tiles, stone courses, planks, lit windows at night) is painted by the game's "painted" shader from the material names.
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

NONE = {}
OUT = args()
ONLY = OUT[2].split(",") if len(OUT) > 2 else None
WOOD = ("timber", "plank", "door", "shutter")


def mats():
    names = dict(plaster="F6E9D2", plaster_warm="F3D9B4", timber="8A5A3E", plank="B98A5C", roof="E0704F", roof_blue="4F78B8", roof_straw="E3BC62", stone="B9AFA6", stone_pale="E9DFCB",
                 window="FFE2A0", shutter="3F8F8C", door="7A4632", trim_gold="E7B64B", iron="5A5566", cloth_red="E2604C", cloth_cream="FFF1D6", cloth_teal="3E9C9A", leaf="78B04A", petal="FF8FA0", petal_gold="FFC83E",
                 hay="EBC660", soil="8A5F46", water="7FD8E6", fruit="F08A3C", lamp="FFDD8A")
    return {k: material("t_" + k, v) for k, v in names.items()}


class Kit(Mesh):
    """Parts with crisp corners. Points can be placed through a frame, so a whole wing or dormer turns as one."""

    def __init__(self, name="body"):
        super().__init__(name)
        self.m = mats()
        self.frame = Matrix.Identity(4)
        self.pieces = 0

    def put(self, verts, faces, mat, uv=None):
        self.add([self.frame @ Vector(v) for v in verts], faces, self.m[mat], NONE, uv=uv)

    def grain(self, corners, size, mat):
        """Which way the wood runs in a beam or a slat: metres along its longest side, and metres across. Every piece starts elsewhere, so no two look alike.
        Broad panels have none; the shader draws upright boards on them. Only the finer look of the town square uses this."""
        if mat not in WOOD or sorted(size)[1] > 0.42:
            return None
        self.pieces += 1
        long = max(range(3), key=lambda i: size[i])
        wide, thin = [i for i in range(3) if i != long]
        start = (self.pieces * 7.13) % 48 + 8
        return [(start + c[long] * size[long], start * 0.37 + c[wide] * size[wide] + c[thin] * size[thin]) for c in corners]

    def at(self, x=0, y=0, z=0, turn=0):
        return Placed(self, Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.radians(turn), 4, "Z"))

    def block(self, c, s, mat, taper=1.0, tilt=(0, 0, 0)):
        """A box by its middle and full sizes. Taper narrows the top."""
        r = turn(*tilt)
        v, corners = [], []
        for z, k in ((-0.5, 1.0), (0.5, taper)):
            for x, y in ((-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)):
                corners.append((x, y, z))
                v.append(Vector(c) + r @ Vector((x * s[0] * k, y * s[1] * k, z * s[2])))
        self.put(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat, self.grain(corners, s, mat))

    def beam(self, a, b, w, d, mat):
        """A squared timber from a to b, d deep along the wall's normal."""
        a, b = Vector(a), Vector(b)
        u = (b - a).normalized()
        n = Vector((0, -1, 0)) if abs(u.y) < 0.9 else Vector((1, 0, 0))
        n = (n - u * n.dot(u)).normalized()
        s = u.cross(n)
        v = [p + s * w * x * 0.5 + n * d * y * 0.5 for p in (a, b) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        corners = [(x / 2, y / 2, z) for z in (-0.5, 0.5) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        self.put(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat, self.grain(corners, (w, d, (b - a).length), mat))

    def lathe(self, c, rows, mat, n=20, scallop=0.0, lobes=8):
        """A turned shape from (z, radius) rows."""
        v, f = [], []
        for z, r in rows:
            for j in range(n):
                a = TAU * (j + 0.5) / n
                rr = r * (1 + scallop * math.cos(lobes * a))
                v.append(Vector(c) + Vector((rr * math.cos(a), rr * math.sin(a), z)))
        for i in range(len(rows) - 1):
            for j in range(n):
                k = (j + 1) % n
                f.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
        f.append(tuple(range(n - 1, -1, -1)))
        f.append(tuple((len(rows) - 1) * n + j for j in range(n)))
        self.put(v, f, mat)

    def roof(self, w, l, z, rise, mat, over=0.45, ends=0.5, thick=0.16, flare=0.22, lift=0.10, beams=True):
        """A gable roof whose ridge runs along Y. The slopes sag a little and flare at the eaves; the ridge lifts at both ends."""
        half = w / 2
        prof = []
        for i in range(7):   # from the ridge to the eave
            t = i / 6
            x = t * (half + over)
            drop = rise * (x / half)
            prof.append((x, rise - drop + flare * (t ** 3) - 0.10 * rise * math.sin(math.pi * min(t * 1.05, 1)) * 0.6))
        rows = 6
        for s in (1, -1):
            v, f = [], []
            for k in range(rows + 1):
                y = lerp(-l / 2 - ends, l / 2 + ends, k / rows)
                up = lift * (abs(2 * k / rows - 1) ** 2.2)
                for lay in (0, -thick):
                    for x, h in prof:
                        v.append(Vector((s * x, y, z + h + lay + up)))
            n = len(prof)
            for k in range(rows):
                for lay in (0, 1):
                    for i in range(n - 1):
                        a = k * 2 * n + lay * n + i
                        q = (a, a + 1, a + 2 * n + 1, a + 2 * n)
                        f.append(q if (lay == 0) == (s > 0) else q[::-1])
                a = k * 2 * n + n - 1
                f.append((a, a + n, a + 3 * n, a + 2 * n) if s > 0 else (a, a + 2 * n, a + 3 * n, a + n))
            for k in (0, rows):
                for i in range(n - 1):
                    a = k * 2 * n + i
                    f.append((a, a + n, a + n + 1, a + 1))
            self.put(v, f, mat)
        # The ridge cap and the barge boards on the gable ends.
        self.put_strip([(0, lerp(-l / 2 - ends - 0.04, l / 2 + ends + 0.04, k / rows), z + rise + 0.05 + lift * (abs(2 * k / rows - 1) ** 2.2)) for k in range(rows + 1)], 0.24, 0.16, mat)
        if beams:
            for y in (-l / 2 - ends - 0.02, l / 2 + ends + 0.02):
                for s in (1, -1):
                    for (x0, h0), (x1, h1) in zip(prof, prof[1:]):
                        self.beam((s * x0, y, z + h0 - 0.10 + lift), (s * x1 * 1.002, y, z + h1 - 0.10 + lift), 0.26, 0.10, "timber" if mat != "roof_blue" else "trim_gold")

    def put_strip(self, path, w, h, mat):
        for a, b in zip(path, path[1:]):
            a, b = Vector(a), Vector(b)
            v = [p + Vector((x * w / 2, 0, y * h / 2)) for p in (a, b) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            self.put(v, [(0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0), (4, 5, 6, 7)], mat)

    def gable(self, w, l, z, rise, mat, over=0.45):
        """The wall under a gable roof. It follows the roof's sag, a little below the tiles."""
        half, side = w / 2, []
        for i in range(7):
            x = half * i / 6
            side.append((x, max(0.0, rise * (1 - i / 6) - 0.06 * rise * math.sin(math.pi * min(1.05 * x / (half + over), 1)) - 0.10)))
        edge = [(x, h) for x, h in side[:-1]] + [(half, 0.0), (-half, 0.0)] + [(-x, h) for x, h in side[-2:0:-1]]
        n = len(edge)
        v = [(x, y, z + h) for y in (-l / 2, l / 2) for x, h in edge]
        self.put(v, [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(j, j + n, (j + 1) % n + n, (j + 1) % n) for j in range(n)], mat)

    # ---- windows and doors. Each stands on a wall facing -Y at the frame's origin ----

    def window(self, w=0.8, h=1.1, arched=False, shutters=None, flowers=None, rng=None, frame="timber"):
        self.block((0, 0.0, 0), (w, 0.10, h), "window")
        t = 0.10
        for s in (-1, 1):
            self.block((s * (w / 2 + t / 2 - 0.01), -0.03, 0), (t, 0.18, h + 0.02), frame)
        self.block((0, -0.05, -h / 2 - 0.05), (w + 0.34, 0.26, 0.11), frame)
        self.block((0, -0.04, h / 2 + 0.05), (w + 0.26, 0.21, 0.13), frame)
        self.block((0, -0.035, 0.02), (0.05, 0.10, h), frame)
        self.block((0, -0.035, h * 0.12), (w, 0.10, 0.05), frame)
        if shutters:
            for s in (-1, 1):
                self.block((s * (w / 2 + 0.13 + w * 0.24), -0.05, 0), (w * 0.46, 0.07, h), shutters)
                for z in (-h * 0.28, h * 0.28):
                    self.block((s * (w / 2 + 0.13 + w * 0.24), -0.095, z), (w * 0.40, 0.04, 0.08), shutters)
        if flowers:
            self.block((0, -0.24, -h / 2 - 0.02), (w + 0.1, 0.24, 0.20), "plank")
            for i in range(7):
                x = lerp(-w / 2, w / 2, i / 6)
                self.lathe((x, -0.25 + rng.uniform(-0.05, 0.05), -h / 2 + 0.06), [(0, 0.09), (0.09, 0.12), (0.17, 0.05)], "leaf", 6)
                self.lathe((x + rng.uniform(-0.04, 0.04), -0.29 + rng.uniform(-0.05, 0.05), -h / 2 + 0.17), [(0, 0.05), (0.04, 0.075), (0.09, 0.03)], flowers, 6)

    def door(self, w=1.05, h=2.1, mat="door", step=True):
        self.block((0, 0, h / 2), (w, 0.12, h), mat)
        for s in (-1, 1):
            self.block((s * (w / 2 + 0.07), -0.04, h / 2), (0.15, 0.24, h), "timber")
            self.block((s * w * 0.24, -0.075, h * 0.5), (w * 0.05, 0.03, h * 0.94), "timber")
        self.block((0, -0.06, h + 0.07), (w + 0.42, 0.30, 0.17), "timber")
        self.block((w * 0.34, -0.10, h * 0.48), (0.07, 0.09, 0.07), "trim_gold")
        for z in (0.22, 0.78):
            self.block((0, -0.08, h * z), (w * 0.9, 0.03, 0.07), "iron")
        if step:
            self.block((0, -0.45, 0.06), (w + 0.7, 0.9, 0.24), "stone")

    def sun(self, r, depth, mat="trim_gold", rays=12):
        """The sign of the Sunfields: a disc with alternating rays."""
        n, v, f = 24, [], []
        for y in (0, -depth):
            for j in range(n):
                a = TAU * j / n
                v.append((r * 0.55 * math.cos(a), y, r * 0.55 * math.sin(a)))
        f += [tuple(range(n, 2 * n)), tuple(range(n - 1, -1, -1))] + [(j, (j + 1) % n, n + (j + 1) % n, n + j) for j in range(n)]
        self.put(v, f, mat)
        for i in range(rays):
            a = TAU * i / rays
            d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
            far = r * (1.0 if i % 2 == 0 else 0.82)
            p = [d * r * 0.62 - s * r * 0.10, d * r * 0.62 + s * r * 0.10, d * far]
            self.put([q for y in (0, -depth * 0.8) for q in (Vector((q.x, y, q.z)) for q in p)], [(0, 1, 2), (5, 4, 3), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], mat)

    def done(self, bevel=0.035):
        ob = self.build()
        me = ob.data
        me.set_sharp_from_angle(angle=math.radians(38))
        bpy.context.view_layer.objects.active = ob
        if bevel:
            b = ob.modifiers.new("edges", "BEVEL")
            b.width, b.segments, b.limit_method, b.angle_limit, b.harden_normals, b.use_clamp_overlap = bevel, 1, "ANGLE", math.radians(38), True, True
            for e in me.edges:
                e.use_edge_sharp = False
            bpy.ops.object.modifier_apply(modifier="edges")
        return ob


class Placed:
    def __init__(self, kit, frame):
        self.kit, self.frame = kit, frame

    def __enter__(self):
        self.old = self.kit.frame
        self.kit.frame = self.old @ self.frame
        return self.kit

    def __exit__(self, *_):
        self.kit.frame = self.old


def scene(name):
    def wrap(build):
        if ONLY and name not in ONLY:
            return
        reset()
        build(random.Random(name))
        if len(OUT) > 1 and OUT[1]:
            box = [o.matrix_world @ Vector(c) for o in bpy.data.objects if o.type == "MESH" for c in o.bound_box]
            z = max(p.z for p in box)
            wide = max(max(abs(p.x), abs(p.y)) for p in box)
            shot(os.path.join(OUT[1], f"{name}.png"), target=(0, 0, z * 0.45), distance=max(z, wide * 1.6, 1.0) * 2.5, yaw=32, height=0.32, size=(620, 620))
            for o in list(bpy.data.objects):
                if o.type == "CAMERA":
                    bpy.data.objects.remove(o)
        export(os.path.join(OUT[0], f"{name}.glb"))
        print("made", name, sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH"), "faces")
    return wrap


# ---- houses -------------------------------------------------------------------

def frame_wall(k, w, z0, z1, posts, braces=True, d=0.10):
    """Timber framing on a wall facing -Y, centred on the frame's origin."""
    for i in range(posts + 1):
        x = lerp(-w / 2, w / 2, i / posts)
        k.beam((x, 0, z0), (x, 0, z1), 0.17, d, "timber")
    k.beam((-w / 2 - 0.08, -0.01, z0), (w / 2 + 0.08, -0.01, z0), 0.20, d + 0.04, "timber")
    k.beam((-w / 2 - 0.08, -0.01, z1), (w / 2 + 0.08, -0.01, z1), 0.20, d + 0.04, "timber")
    if braces:
        step = w / posts
        for s in (-1, 1):
            k.beam((s * w / 2, 0.005, z0 + (z1 - z0) * 0.55), (s * (w / 2 - step * 0.55), 0.005, z0 + 0.05), 0.13, d - 0.02, "timber")


def house(k, rng, w=6.0, l=7.0, h1=2.9, h2=2.5, jetty=0.35, rise=2.9, roof="roof", wall="plaster", shut="shutter", flowers="petal", posts=4, chimney=True, dormer=True):
    """Stone below, timber and plaster above, gable to the street."""
    k.block((0, 0, 0.1), (w + 0.3, l + 0.3, 1.0), "stone")
    k.block((0, 0, h1 / 2 + 0.3), (w, l, h1 - 0.1), "stone_pale")
    for sx in (-1, 1):   # corner stones
        for sy in (-1, 1):
            for i in range(4):
                k.block((sx * w / 2, sy * l / 2, 0.85 + i * 0.62), (0.62 if i % 2 else 0.42, 0.42 if i % 2 else 0.62, 0.36), "stone")
    W, L, z = w + jetty * 2, l + jetty * 2, h1 + 0.25
    k.block((0, 0, z), (W + 0.12, L + 0.12, 0.26), "timber")
    if jetty > 0:
        for i in range(posts + 1):
            x = lerp(-w / 2 + 0.1, w / 2 - 0.1, i / posts)
            for s in (-1, 1):
                k.beam((x, s * (l / 2 - 0.1), z - 0.62), (x, s * (L / 2 - 0.02), z - 0.08), 0.18, 0.18, "timber")
    k.block((0, 0, z + h2 / 2), (W, L, h2), wall)
    top = z + h2
    k.gable(W, L, top - 0.02, rise * 0.96, wall)
    k.roof(W, L, top, rise, roof)
    for t, span in ((0, W), (180, W)):
        with k.at(turn=t):
            with k.at(y=-L / 2 - 0.02):
                frame_wall(k, span, z + 0.15, top, posts)
                k.beam((0, 0, top), (0, 0, top + rise * 0.86), 0.17, 0.10, "timber")
                k.beam((-W * 0.24, 0, top + rise * 0.46), (W * 0.24, 0, top + rise * 0.46), 0.17, 0.11, "timber")
                for s in (-1, 1):
                    k.beam((s * W * 0.36, 0.005, top + 0.05), (s * W * 0.07, 0.005, top + rise * 0.44), 0.13, 0.08, "timber")
    for t in (90, -90):
        with k.at(turn=t):
            with k.at(y=-W / 2 - 0.02):
                n = max(3, round(L / 1.6))
                frame_wall(k, L, z + 0.15, top - 0.12, n)
                for i in range(1, n - 1, 2 if n > 4 else 1):
                    x = lerp(-L / 2, L / 2, (i + 0.5) / n)
                    with k.at(x=x, z=z + h2 * 0.55):
                        k.window(0.72, 1.05, shutters=None)
            with k.at(y=-w / 2 - 0.02):
                for x in (-l * 0.25, l * 0.25):
                    with k.at(x=x, z=1.95):
                        k.window(0.85, 1.1, shutters=shut)
    # The street front.
    with k.at(y=-l / 2 - 0.03):
        with k.at(x=-w * 0.22, z=0.42):
            k.door()
        with k.at(x=w * 0.22, z=1.95):
            k.window(1.15, 1.2, shutters=shut, flowers=flowers, rng=rng)
        with k.at(x=-w * 0.22, y=-0.55, z=2.86):   # a little roof over the door
            k.block((0, 0.12, 0), (1.9, 1.05, 0.12), roof, tilt=(16, 0, 0))
            for s in (-1, 1):
                k.beam((s * 0.75, 0.5, -0.62), (s * 0.75, -0.2, -0.14), 0.11, 0.11, "timber")
        with k.at(x=-w * 0.22 + 0.95, y=-0.22, z=2.15):
            k.block((0, 0.1, 0.24), (0.06, 0.3, 0.06), "iron")
            k.lathe((0, -0.02, -0.12), [(0, 0.09), (0.04, 0.12), (0.26, 0.10)], "lamp", 6)
            k.lathe((0, -0.02, 0.13), [(0, 0.16), (0.10, 0.04)], "iron", 6)
    with k.at(y=-L / 2 - 0.03, z=z + h2 * 0.55):
        for s in (-1, 1):
            with k.at(x=s * W * 0.235):
                k.window(0.95, 1.2, shutters=shut, flowers=flowers if s > 0 else None, rng=rng)
    with k.at(y=-L / 2 - 0.03, z=top + rise * 0.24):
        k.window(0.6, 0.75)
    if dormer:
        for s, y in ((1, -0.6), (-1, 0.9)):
            with k.at(x=s * W * 0.27, y=y, z=top + rise * 0.30, turn=90 * s):
                k.block((0, 0.45, 0.35), (1.25, 1.5, 1.1), wall)
                with k.at(y=-0.31, z=0.40):
                    k.window(0.66, 0.72)
                with k.at(y=0.55):
                    k.gable(1.25, 1.7, 0.88, 0.66, wall)
                    k.roof(1.25, 1.7, 0.88, 0.72, roof, over=0.24, ends=0.2, thick=0.10, flare=0.08, lift=0.03)
    if chimney:
        x, y = W * 0.26, L * 0.27
        k.block((x, y, top + rise * 0.78), (0.85, 0.85, rise * 1.05), "stone")
        k.block((x, y, top + rise * 1.31), (1.05, 1.05, 0.22), "stone_pale")
        k.block((x, y, top + rise * 1.40), (0.5, 0.5, 0.25), "iron")


@scene("house_a")
def _(rng):
    k = Kit()
    house(k, rng)
    k.done()


@scene("house_b")
def _(rng):   # low and wide, with a wing
    k = Kit()
    house(k, rng, w=5.4, l=9.0, h2=2.2, jetty=0.25, rise=2.6, wall="plaster_warm", shut="cloth_red", flowers="petal_gold", posts=4)
    with k.at(x=4.6, y=1.6, turn=90):
        k.block((0, 0, 0.1), (4.4, 5.2, 1.0), "stone")
        k.block((0, 0, 1.7), (4.2, 5.0, 2.8), "plaster_warm")
        k.gable(4.2, 5.0, 3.08, 1.9, "plaster_warm")
        k.roof(4.2, 5.0, 3.1, 2.0, "roof")
        with k.at(y=2.52, turn=180):
            frame_wall(k, 4.2, 0.65, 3.05, 3)
            with k.at(z=1.95):
                k.window(1.0, 1.15, shutters="cloth_red", flowers="petal_gold", rng=rng)
    k.done()


@scene("house_c")
def _(rng):   # tall and narrow, three floors and a balcony
    k = Kit()
    house(k, rng, w=4.8, l=6.0, h1=3.1, h2=4.6, jetty=0.3, rise=3.1, shut="cloth_teal", flowers="petal", posts=3, dormer=False)
    with k.at(y=-3.3, z=5.6):
        k.block((0, -0.55, 0), (3.6, 1.15, 0.16), "plank")
        for i in range(10):
            k.block((lerp(-1.7, 1.7, i / 9), -1.05, 0.48), (0.08, 0.08, 0.85), "timber")
        k.block((0, -1.05, 0.93), (3.7, 0.15, 0.12), "timber")
        for s in (-1, 1):
            k.block((s * 1.72, -0.55, 0.93), (0.12, 1.1, 0.12), "timber")
            k.beam((s * 1.3, 0.0, -0.75), (s * 1.3, -0.95, -0.08), 0.15, 0.15, "timber")
        for i in range(8):
            k.lathe((lerp(-1.6, 1.6, i / 7), -1.12, 0.98), [(0, 0.12), (0.12, 0.17), (0.24, 0.05)], "leaf" if i % 2 else "petal", 7)
    k.done()


@scene("inn")
def _(rng):   # the big house on the plaza
    k = Kit()
    house(k, rng, w=9.0, l=9.5, h1=3.3, h2=3.0, jetty=0.45, rise=4.1, wall="plaster", shut="shutter", flowers="petal_gold", posts=6)
    with k.at(x=2.9, y=-5.9, z=4.6):   # the hanging sign: a sun over a cup
        k.block((0, 0.4, 0.55), (0.12, 1.6, 0.12), "iron")
        k.block((0, -0.1, -0.1), (0.10, 1.0, 1.0), "plank")
        with k.at(x=0.06, y=-0.1, z=0.05, turn=90):
            k.sun(0.36, 0.05)
        with k.at(x=-0.06, y=-0.1, z=0.05, turn=-90):
            k.sun(0.36, 0.05)
    for x, y in ((3.2, -6.6), (5.4, -5.6)):   # tables outside
        k.lathe((x, y, 0), [(0, 0.35), (0.08, 0.12), (0.7, 0.10), (0.72, 0.62), (0.80, 0.62)], "plank", 14)
        for a in (0.4, 2.5, 4.6):
            k.lathe((x + math.cos(a), y + math.sin(a), 0), [(0, 0.20), (0.42, 0.17), (0.46, 0.22), (0.50, 0.22)], "timber", 10)
    k.done()


@scene("shop")
def _(rng):
    k = Kit()
    house(k, rng, w=6.4, l=6.0, h1=3.2, h2=2.4, rise=2.7, wall="plaster_warm", shut="cloth_teal", flowers="petal", posts=4, chimney=False)
    with k.at(y=-3.05, z=2.75):   # a striped awning over a counter
        for i in range(8):
            x = lerp(-0.35, 3.25, (i + 0.5) / 8)
            k.block((x, -0.85, -0.10), (0.452, 1.9, 0.07), "cloth_red" if i % 2 else "cloth_cream", tilt=(16, 0, 0))
            k.lathe((x, -1.78, -0.46), [(0, 0.10), (0.10, 0.225)], "cloth_red" if i % 2 else "cloth_cream", 10)
        for x in (-0.3, 3.2):
            k.beam((x, -1.7, -2.7), (x, -1.7, -0.3), 0.11, 0.11, "timber")
    k.block((1.5, -4.3, 0.55), (3.0, 0.8, 0.9), "plank")
    for i in range(3):
        k.block((0.55 + i * 0.95, -4.35, 1.10), (0.8, 0.62, 0.22), "timber")
        for j in range(9):
            k.lathe((0.30 + i * 0.95 + (j % 3) * 0.24, -4.52 + (j // 3) * 0.17, 1.17), [(0, 0.06), (0.06, 0.10), (0.15, 0.04)], ("fruit", "leaf", "petal_gold")[i], 6)
    k.done()


# ---- the Temple of the Dawn ------------------------------------------------------

@scene("temple")
def _(rng):
    k = Kit()
    W, L = 13.0, 20.0   # the nave; the front faces -Y
    for i in range(6):   # broad steps on three sides
        k.block((0, 0, 0.12 + i * 0.24 - 0.45), (W + 9.0 - i * 0.9, L + 9.0 - i * 0.9, 1.15), "stone_pale" if i % 2 else "stone")
    z = 1.56
    k.block((0, 1.0, z + 3.6), (W - 3.0, L - 4.0, 7.2), "stone_pale")
    for sx in (-1, 1):   # side aisles
        k.block((sx * (W / 2 - 1.0), 1.0, z + 2.0), (2.4, L - 5.0, 4.0), "stone_pale")
        k.block((sx * (W / 2 - 1.05), 1.0, z + 4.35), (2.9, L - 4.6, 0.30), "roof_blue", tilt=(0, sx * 14, 0))
        for i in range(5):
            y = lerp(-6.0, 8.0, i / 4)
            k.block((sx * (W / 2 + 0.35), y, z + 1.9), (0.7, 0.8, 3.8), "stone", taper=0.8)
            k.block((sx * (W / 2 + 0.35), y, z + 3.9), (0.9, 1.0, 0.25), "trim_gold")
            if i < 4:
                with k.at(x=sx * (W / 2 + 0.20), y=y + 1.75, z=z + 2.1, turn=90 * sx):
                    k.window(0.95, 2.3, frame="stone")
                with k.at(x=sx * (W / 2 - 1.48), y=y + 1.75, z=z + 5.9, turn=90 * sx):
                    k.window(0.9, 1.5, frame="stone")
    with k.at(y=1.0):
        k.gable(W - 3.0, L - 4.0, z + 7.15, 3.7, "stone_pale")
        k.roof(W - 3.0, L - 4.0, z + 7.2, 3.9, "roof_blue", over=0.7, ends=0.5, flare=0.35, lift=0.25)
    # The porch: four columns under a gable with the sun on it.
    for x in (-4.4, -1.75, 1.75, 4.4):
        k.lathe((x, -L / 2 + 0.6, z - 0.05), [(0, 0.62), (0.22, 0.62), (0.32, 0.46), (2.4, 0.43), (4.9, 0.36), (5.0, 0.46), (5.15, 0.56), (5.35, 0.60), (5.45, 0.60)], "stone_pale", 18)
        k.lathe((x, -L / 2 + 0.6, z + 0.34), [(0, 0.50), (0.12, 0.50)], "trim_gold", 18)
        k.lathe((x, -L / 2 + 0.6, z + 4.75), [(0, 0.44), (0.14, 0.46)], "trim_gold", 18)
    with k.at(y=-L / 2 + 1.7):
        k.block((0, 0, z + 5.65), (10.6, 4.4, 0.55), "stone_pale")
        k.block((0, -2.2, z + 5.70), (10.7, 0.14, 0.16), "trim_gold")
        k.gable(10.4, 4.0, z + 5.9, 2.7, "stone_pale")
        k.roof(10.4, 4.0, z + 5.92, 2.85, "roof_blue", over=0.45, ends=0.35, lift=0.05)
        with k.at(y=-2.02, z=z + 7.0):
            k.sun(1.05, 0.16)
    with k.at(y=-L / 2 + 2.95, z=z):   # the doors
        k.block((0, 0, 2.0), (3.1, 0.3, 4.0), "door")
        for s in (-1, 1):
            k.block((s * 1.75, -0.1, 2.05), (0.42, 0.55, 4.1), "stone")
            k.block((s * 0.14, -0.22, 2.0), (0.09, 0.09, 0.8), "trim_gold")
            for h in (0.7, 2.0, 3.3):
                k.block((s * 0.80, -0.18, h), (1.35, 0.08, 0.12), "trim_gold")
        k.block((0, -0.1, 4.25), (4.1, 0.60, 0.45), "stone")
    # The bell tower over the crossing, with a gold dome and a rising sun.
    with k.at(y=4.0, z=z):
        k.block((0, 0, 10.0), (5.2, 5.2, 9.0), "stone_pale")
        k.block((0, 0, 14.6), (5.9, 5.9, 0.45), "stone")
        for t in (0, 90, 180, 270):
            with k.at(turn=t):
                with k.at(y=-2.64, z=12.4):
                    k.window(1.2, 2.4, frame="stone")
        for sx in (-1, 1):
            for sy in (-1, 1):
                k.block((sx * 2.25, sy * 2.25, 16.3), (0.75, 0.75, 3.2), "stone_pale")
                k.lathe((sx * 2.55, sy * 2.55, 18.4), [(0, 0.34), (0.25, 0.40), (1.0, 0.02)], "trim_gold", 8)
        k.lathe((0, 0, 15.3), [(0, 0.95), (0.12, 0.90), (0.5, 0.62), (1.2, 0.50), (1.45, 0.22)], "trim_gold", 18)   # the bell
        k.beam((-2.2, 0, 17.0), (2.2, 0, 17.0), 0.2, 0.2, "timber")
        k.block((0, 0, 18.1), (6.1, 6.1, 0.55), "stone_pale")
        k.lathe((0, 0, 18.35), [(0, 2.65), (0.5, 2.72), (0.55, 2.6)], "stone_pale", 28)
        k.lathe((0, 0, 18.9), [(3.0 * math.sin(t) * 1.0 + 0.0, 2.55 * math.cos(t)) for t in (i * math.pi / 2 / 9 for i in range(9))] + [(3.05, 0.35)], "roof_blue", 28)
        for i in range(8):   # ribs
            a = TAU * i / 8
            pts = [Vector((2.62 * math.cos(t) * math.cos(a), 2.62 * math.cos(t) * math.sin(a), 18.9 + 3.07 * math.sin(t))) for t in (j * math.pi / 2 / 6 for j in range(6))]
            for p, q in zip(pts, pts[1:]):
                k.beam(p, q, 0.16, 0.16, "trim_gold")
        k.lathe((0, 0, 21.9), [(0, 0.45), (0.2, 0.5), (0.5, 0.25), (1.5, 0.08)], "trim_gold", 12)
        with k.at(z=24.1):
            k.sun(1.0, 0.14)
    k.done(0.05)


# ---- working buildings --------------------------------------------------------------

@scene("windmill")
def _(rng):
    k = Kit()
    k.lathe((0, 0, -0.6), [(0, 3.7), (1.5, 3.5), (1.52, 3.75), (1.8, 3.75)], "stone", 16)
    k.lathe((0, 0, 1.0), [(0, 3.25), (4.0, 2.75), (8.6, 2.25)], "plaster", 16)
    for z in (1.25, 5.0, 9.4):
        r = lerp(3.30, 2.25, (z - 1.0) / 8.6)
        k.lathe((0, 0, z), [(0, r + 0.10), (0.24, r + 0.08)], "timber", 16)
    for i in range(8):
        a = TAU * (i + 0.5) / 8
        d = Vector((math.cos(a), math.sin(a), 0))
        k.beam(d * 3.26 + Vector((0, 0, 1.3)), d * 2.30 + Vector((0, 0, 9.4)), 0.17, 0.17, "timber")
    k.lathe((0, 0, 9.6), [(0, 2.95), (0.14, 2.98), (0.9, 2.25), (2.0, 1.35), (3.0, 0.62), (3.7, 0.12)], "roof", 18)
    k.lathe((0, 0, 13.2), [(0, 0.16), (0.3, 0.20), (0.9, 0.02)], "trim_gold", 8)
    with k.at(y=-3.30, z=1.15):
        with k.at(turn=0):
            k.door(1.2, 2.2)
    for t, z in ((0, 6.6), (90, 3.6), (-90, 6.0), (180, 4.6)):
        r = lerp(3.25, 2.25, (z - 1.0) / 8.6)
        with k.at(turn=t):
            with k.at(y=-r - 0.02, z=z):
                k.window(0.75, 1.0, shutters="shutter")
    k.beam((0, -1.2, 9.0), (0, -3.6, 9.05), 0.34, 0.34, "timber")
    k.done()
    s = Kit("sails")   # its own object, so the game can turn it. The axle is at its origin
    s.lathe((0, 0, 0), [(-0.25, 0.32), (0.25, 0.32)], "timber", 10)
    for i in range(4):
        a = TAU * i / 4
        d, q = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        s.beam(d * 0.2, d * 6.4, 0.20, 0.18, "timber")
        for j in range(8):
            p = d * lerp(1.3, 6.2, j / 7)
            s.beam(p - q * 0.10, p + q * 1.45, 0.07, 0.08, "timber")
        for w in (0.72, 1.45):
            s.beam(d * 1.2 + q * w, d * 6.3 + q * w, 0.07, 0.08, "timber")
        a0, a1 = d * 1.35 + q * 0.12, d * 6.15 + q * 0.12
        v = [a0, a1, a1 + q * 1.28, a0 + q * 1.28]
        v = [p + Vector((0, 0.05, 0)) for p in v] + [p + Vector((0, 0.08, 0)) for p in v]
        s.put(v, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)], "cloth_cream" if i % 2 else "cloth_red")
    o = s.done(0.02)
    o.location = (0, -3.75, 9.05)


@scene("barn")
def _(rng):
    k = Kit()
    W, L = 8.0, 11.0
    k.block((0, 0, 0.1), (W + 0.3, L + 0.3, 0.9), "stone")
    k.block((0, 0, 2.3), (W, L, 3.8), "plank")
    k.gable(W, L, 4.18, 3.1, "plank")
    k.roof(W, L, 4.2, 3.2, "roof_straw", over=0.7, ends=0.7, thick=0.34, flare=0.25, lift=0.14, beams=False)
    for t in (0, 180):
        with k.at(turn=t):
            with k.at(y=-L / 2 - 0.02):
                frame_wall(k, W, 0.6, 4.2, 4, braces=False)
                k.beam((-W * 0.25, 0, 5.7), (W * 0.25, 0, 5.7), 0.18, 0.1, "timber")
    with k.at(y=-L / 2 - 0.05, z=0.5):
        k.block((0, 0, 1.6), (3.4, 0.16, 3.2), "cloth_red")
        for s in (-1, 1):
            k.beam((s * 0.08, -0.12, 0.1), (s * 1.62, -0.12, 3.1), 0.16, 0.06, "cloth_cream")
            k.beam((s * 0.08, -0.12, 3.1), (s * 1.62, -0.12, 0.1), 0.16, 0.06, "cloth_cream")
            for x in (0.07, 1.66):
                k.beam((s * x, -0.12, 0.02), (s * x, -0.12, 3.2), 0.14, 0.07, "cloth_cream")
        for z in (0.05, 3.18):
            k.beam((-1.75, -0.13, z), (1.75, -0.13, z), 0.16, 0.08, "cloth_cream")
        with k.at(z=5.2):
            k.block((0, 0, 0), (1.3, 0.14, 1.3), "timber")
    k.done()


@scene("tower")
def _(rng):   # one side of the town gate
    k = Kit()
    k.block((0, 0, 3.3), (3.6, 3.6, 7.6), "stone_pale", taper=0.92)
    k.block((0, 0, 0.3), (4.1, 4.1, 1.6), "stone")
    k.block((0, 0, 7.2), (4.2, 4.2, 0.5), "stone")
    for sx in (-1, 0, 1):
        for sy in (-1, 0, 1):
            if sx or sy:
                k.block((sx * 1.75, sy * 1.75, 7.85), (0.75, 0.75, 0.85), "stone_pale")
    k.lathe((0, 0, 7.4), [(0, 1.45), (1.7, 1.45)], "stone_pale", 8)
    k.lathe((0, 0, 9.1), [(0, 2.15), (0.12, 2.18), (0.9, 1.45), (2.2, 0.62), (3.4, 0.10)], "roof", 8)
    k.lathe((0, 0, 12.4), [(0, 0.12), (0.2, 0.18), (0.8, 0.02)], "trim_gold", 8)
    for t in (0, 90, 180, 270):
        with k.at(turn=t):
            with k.at(y=-1.74, z=4.6):
                k.window(0.6, 1.3, frame="stone")
    with k.at(y=-1.95, z=5.6):
        k.block((0, 0, 0.05), (1.5, 0.12, 0.12), "timber")
        k.block((0, -0.02, -1.35), (1.2, 0.05, 2.7), "cloth_teal")
        with k.at(y=-0.04, z=-1.0):
            k.sun(0.46, 0.03)
    k.done(0.05)


@scene("arch")
def _(rng):   # the span between two gate towers
    k = Kit()
    n, r = 13, 3.0
    for i in range(n):
        a = math.pi * (i + 0.5) / n
        k.block((3.25 * math.cos(a), 0, 2.7 + 3.25 * math.sin(a)), (0.76, 1.7, 0.72), "stone" if i % 2 else "stone_pale", tilt=(0, 90 - math.degrees(a), 0))
    v, f = [], []
    for i in range(17):   # the wall around the opening
        a = math.pi * i / 16
        x, h = r * math.cos(a), 2.7 + r * math.sin(a)
        v += [(x, y, zz) for y in (-0.65, 0.65) for zz in (h, 6.2)]
    for i in range(16):
        a = i * 4
        f += [(a, a + 1, a + 5, a + 4), (a + 2, a + 6, a + 7, a + 3), (a, a + 4, a + 6, a + 2), (a + 1, a + 3, a + 7, a + 5)]
    k.put(v, f, "stone_pale")
    k.block((0, 0, 6.6), (7.6, 1.5, 1.3), "stone_pale")
    k.block((0, 0, 7.35), (7.8, 1.9, 0.3), "stone")
    for i in range(5):
        for s in (-1, 1):
            k.block((lerp(-3.0, 3.0, i / 4), s * 0.72, 7.85), (0.8, 0.36, 0.75), "stone_pale")
    with k.at(y=-0.76, z=6.55):
        k.sun(0.85, 0.14)
    with k.at(y=0.76, z=6.55, turn=180):
        k.sun(0.85, 0.14)
    k.done(0.05)


@scene("wall")
def _(rng):   # eight metres of town wall
    k = Kit()
    k.block((0, 0, 1.0), (8.1, 0.95, 3.6), "stone_pale")
    k.block((0, 0, 0.0), (8.15, 1.25, 1.6), "stone")
    k.block((0, 0, 2.9), (8.15, 1.25, 0.28), "stone")
    for i in range(5):
        k.block((lerp(-3.2, 3.2, i / 4), 0, 3.3), (0.95, 0.9, 0.6), "stone_pale")
    k.done(0.05)


@scene("bridge")
def _(rng):   # three stone arches, 30 m from bank to bank, running along Y. The deck rises 1.1 m in the middle
    k = Kit()
    L, W, n = 30.0, 6.0, 30

    def deck(y):
        return 1.15 * (1 - (2 * y / L) ** 2) + 0.10

    under = []
    for i in range(n * 2 + 1):
        y = lerp(-L / 2, L / 2, i / (n * 2))
        low = -3.4
        for c, r in ((0, 3.9), (-9.2, 3.1), (9.2, 3.1)):
            if abs(y - c) < r:
                low = max(low, -2.7 + (3.1 if c == 0 else 2.55) * math.sqrt(1 - ((y - c) / r) ** 2))
        under.append((y, low))
    v, f = [], []
    for y, low in under:
        v += [(-W / 2, y, deck(y)), (W / 2, y, deck(y)), (W / 2, y, low), (-W / 2, y, low)]
    for i in range(len(under) - 1):
        a = i * 4
        f += [(a, a + 1, a + 5, a + 4), (a + 1, a + 2, a + 6, a + 5), (a + 2, a + 3, a + 7, a + 6), (a + 3, a, a + 4, a + 7)]
    f += [(3, 2, 1, 0), (len(v) - 4, len(v) - 3, len(v) - 2, len(v) - 1)]
    k.put(v, f, "stone_pale")
    for s in (-1, 1):   # parapets, with posts and lamps
        for i in range(n):
            y0, y1 = lerp(-L / 2, L / 2, i / n), lerp(-L / 2, L / 2, (i + 1) / n)
            k.beam((s * (W / 2 - 0.22), y0, deck(y0) + 0.40), (s * (W / 2 - 0.22), y1, deck(y1) + 0.40), 0.75, 0.36, "stone_pale")
            k.beam((s * (W / 2 - 0.22), y0, deck(y0) + 0.84), (s * (W / 2 - 0.22), y1, deck(y1) + 0.84), 0.16, 0.56, "stone")
        for y in (-14.8, -5.0, 5.0, 14.8):
            k.block((s * (W / 2 - 0.2), y, deck(y) + 0.55), (0.78, 0.78, 1.5), "stone")
            k.block((s * (W / 2 - 0.2), y, deck(y) + 1.36), (0.95, 0.95, 0.16), "trim_gold")
            k.lathe((s * (W / 2 - 0.2), y, deck(y) + 1.44), [(0, 0.16), (0.08, 0.24), (0.46, 0.20)], "lamp", 8)
            k.lathe((s * (W / 2 - 0.2), y, deck(y) + 1.90), [(0, 0.34), (0.26, 0.05)], "iron", 8)
        for c in (-5.0, 5.0):   # cutwaters
            k.block((s * (W / 2 + 0.25), c, -1.7), (1.3, 1.5, 3.2), "stone", taper=0.72)
    k.done(0.04)


# ---- small things --------------------------------------------------------------------

@scene("fountain")
def _(rng):
    k = Kit()
    k.lathe((0, 0, -0.3), [(0, 3.5), (0.5, 3.5), (0.52, 3.3)], "stone", 24)
    k.lathe((0, 0, 0.2), [(0, 2.9), (0.55, 2.8), (0.60, 2.98), (0.78, 2.98), (0.78, 2.55), (0.35, 2.50)], "stone_pale", 24)
    k.lathe((0, 0, 0.55), [(0, 2.56), (0.17, 2.56)], "water", 24)
    k.lathe((0, 0, 0.3), [(0, 0.8), (0.5, 0.55), (1.4, 0.38), (1.6, 0.6), (1.7, 1.35), (1.85, 1.42), (1.85, 1.2), (1.72, 1.1)], "stone_pale", 18)
    k.lathe((0, 0, 1.95), [(0, 1.18), (0.10, 1.18)], "water", 18)
    k.lathe((0, 0, 2.0), [(0, 0.3), (0.7, 0.18), (0.9, 0.3), (1.0, 0.30)], "stone_pale", 12)
    with k.at(z=3.75):
        k.sun(0.85, 0.16)
    k.done(0.03)


def market_stall(cloth, goods):
    k = Kit()
    for x in (-1.5, 1.5):
        k.beam((x, -0.9, 0), (x, -0.9, 2.3), 0.12, 0.12, "timber")
        k.beam((x, 0.9, 0), (x, 0.9, 2.8), 0.12, 0.12, "timber")
    for i in range(8):
        x = lerp(-1.75, 1.75, (i + 0.5) / 8)
        k.block((x, 0, 2.62), (0.44, 2.5, 0.06), cloth if i % 2 else "cloth_cream", tilt=(15, 0, 0))
        k.lathe((x, -1.22, 2.10), [(0, 0.08), (0.12, 0.218)], cloth if i % 2 else "cloth_cream", 10)
    k.block((0, -0.5, 0.45), (3.1, 0.9, 0.9), "plank")
    k.block((0, -0.5, 0.93), (3.3, 1.05, 0.10), "timber")
    for i in range(3):
        k.block((lerp(-1, 1, i / 2), -0.5, 1.08), (0.85, 0.75, 0.22), "plank")
        for j in range(12):
            k.lathe((lerp(-1, 1, i / 2) - 0.28 + (j % 4) * 0.19, -0.72 + (j // 4) * 0.21, 1.15), [(0, 0.06), (0.06, 0.10), (0.16, 0.04)], goods[i], 6)
    k.done(0.02)


@scene("stall_a")
def _(rng):
    market_stall("cloth_red", ("fruit", "leaf", "petal_gold"))


@scene("stall_b")
def _(rng):
    market_stall("cloth_teal", ("petal", "hay", "cloth_cream"))


@scene("lamp_post")
def _(rng):
    k = Kit()
    k.lathe((0, 0, -0.1), [(0, 0.24), (0.3, 0.22), (0.4, 0.09), (2.6, 0.06), (2.7, 0.12)], "iron", 10)
    k.lathe((0, 0, 2.7), [(0, 0.10), (0.06, 0.18), (0.46, 0.22)], "lamp", 8)
    k.lathe((0, 0, 3.17), [(0, 0.32), (0.10, 0.26), (0.30, 0.05), (0.42, 0.03)], "iron", 8)
    k.lathe((0, 0, 3.55), [(0, 0.05), (0.08, 0.07), (0.2, 0.01)], "trim_gold", 6)
    k.done(0.015)


@scene("fence")
def _(rng):   # four metres of split rail
    k = Kit()
    for x in (-2.0, 0.0):
        k.block((x, 0, 0.45), (0.17, 0.17, 1.25), "plank", taper=0.8, tilt=(rng.uniform(-3, 3), rng.uniform(-3, 3), 0))
    for z in (0.45, 0.85):
        k.beam((-2.1, -0.09, z + rng.uniform(-0.04, 0.04)), (0.1, -0.09, z + rng.uniform(-0.04, 0.04)), 0.12, 0.08, "plank")
        k.beam((-0.1, 0.09, z + rng.uniform(-0.04, 0.04)), (2.1, 0.09, z + rng.uniform(-0.04, 0.04)), 0.12, 0.08, "plank")
    k.done(0.02)


@scene("hay")
def _(rng):
    k = Kit()
    n, v, f = 20, [], []
    for x, r in ((-0.75, 0.70), (-0.70, 0.80), (0.70, 0.80), (0.75, 0.70)):
        for j in range(n):
            a = TAU * j / n
            v.append((x, r * math.cos(a), 0.78 + r * math.sin(a)))
    for i in range(3):
        for j in range(n):
            q = (j + 1) % n
            f.append((i * n + j, i * n + q, (i + 1) * n + q, (i + 1) * n + j))
    f += [tuple(range(n - 1, -1, -1)), tuple(3 * n + j for j in range(n))]
    k.put(v, f, "hay")
    k.done(0)


@scene("cart")
def _(rng):
    k = Kit()
    k.block((0, 0, 0.85), (1.5, 2.6, 0.12), "plank")
    for s in (-1, 1):
        k.block((s * 0.78, 0, 1.15), (0.09, 2.6, 0.55), "plank", tilt=(0, s * 9, 0))
        k.block((0, s * 1.3, 1.10), (1.5, 0.09, 0.45), "plank")
        k.beam((s * 0.45, -1.2, 0.80), (s * 0.40, -3.1, 0.55), 0.10, 0.10, "timber")
        with k.at(x=s * 1.0, z=0.62, turn=90):
            for i in range(14):
                a = TAU * i / 14
                b = TAU * (i + 1) / 14
                k.beam((0.6 * math.cos(a), 0, 0.6 * math.sin(a)), (0.6 * math.cos(b), 0, 0.6 * math.sin(b)), 0.12, 0.12, "timber")
            for i in range(4):
                a = math.pi * i / 4
                k.beam((-0.58 * math.cos(a), 0, -0.58 * math.sin(a)), (0.58 * math.cos(a), 0, 0.58 * math.sin(a)), 0.07, 0.07, "plank")
    for i in range(16):
        k.lathe((rng.uniform(-0.5, 0.5), rng.uniform(-1.0, 1.0), 0.95), [(0, 0.2), (0.16, 0.26), (0.34, 0.08)], "petal_gold" if i % 3 else "leaf", 8)
    k.done(0.02)


@scene("crates")
def _(rng):
    k = Kit()

    def crate(x, y, z, s, t):
        with k.at(x, y, z, t):
            k.block((0, 0, s / 2), (s * 0.94, s * 0.94, s * 0.94), "plank")
            for zz in (0.05, s - 0.05):
                for q in (-1, 1):
                    k.block((0, q * s * 0.47, zz), (s, 0.09, 0.10), "timber")
                    k.block((q * s * 0.47, 0, zz), (0.09, s, 0.10), "timber")
            for a in (-1, 1):
                for b in (-1, 1):
                    k.block((a * s * 0.47, b * s * 0.47, s / 2), (0.10, 0.10, s), "timber")
    crate(0, 0, 0, 0.9, 8)
    crate(0.95, 0.15, 0, 0.75, -14)
    crate(0.1, 0.02, 0.9, 0.65, 25)
    for x, y in ((-0.85, 0.2), (-0.65, -0.65)):
        k.lathe((x, y, 0), [(0, 0.28), (0.25, 0.35), (0.5, 0.37), (0.75, 0.35), (1.0, 0.28)], "plank", 14)
        for z in (0.14, 0.80):
            k.lathe((x, y, z), [(0, 0.345), (0.08, 0.355)], "iron", 14)
    k.done(0.02)


@scene("board")
def _(rng):   # the notice board
    k = Kit()
    for s in (-1, 1):
        k.beam((s * 1.0, 0, -0.2), (s * 1.0, 0, 2.2), 0.15, 0.15, "timber")
    k.block((0, 0, 1.35), (1.95, 0.10, 1.2), "plank")
    with k.at(turn=90):
        k.roof(0.7, 2.2, 2.1, 0.34, "roof", over=0.12, ends=0.1, thick=0.08, flare=0.04, lift=0.03, beams=False)
    for x, z, w, h, t in ((-0.55, 1.5, 0.45, 0.6, 4), (0.05, 1.35, 0.5, 0.42, -5), (0.6, 1.55, 0.4, 0.5, 3), (0.55, 1.0, 0.45, 0.32, -3), (-0.35, 0.95, 0.4, 0.3, 6)):
        k.block((x, -0.07, z), (w, 0.02, h), "cloth_cream", tilt=(0, t, 0))
    k.done(0.015)


@scene("bench")
def _(rng):
    k = Kit()
    for s in (-1, 1):
        k.block((s * 0.72, 0, 0.21), (0.12, 0.42, 0.44), "iron")
        k.beam((s * 0.72, 0.20, 0.42), (s * 0.72, 0.32, 0.92), 0.08, 0.08, "iron")
    for i in range(3):
        k.block((0, -0.15 + i * 0.15, 0.46), (1.8, 0.12, 0.06), "plank")
    for i in range(2):
        k.block((0, 0.24 + i * 0.05, 0.64 + i * 0.2), (1.8, 0.05, 0.14), "plank")
    k.done(0.015)


@scene("planter")
def _(rng):   # a stone tub of flowers
    k = Kit()
    k.lathe((0, 0, 0), [(0, 0.52), (0.1, 0.55), (0.42, 0.68), (0.5, 0.74), (0.58, 0.74), (0.58, 0.62), (0.52, 0.60)], "stone_pale", 14)
    for i in range(16):
        a, r = i * 2.4, 0.13 * math.sqrt(i)
        c = (r * math.cos(a), r * math.sin(a))
        k.lathe((*c, 0.5), [(0, 0.12), (0.14, 0.17), (0.28, 0.08)], "leaf", 6)
        k.lathe((c[0], c[1], 0.72 + rng.uniform(0, 0.08)), [(0, 0.05), (0.05, 0.10), (0.12, 0.04)], ("petal", "petal_gold", "cloth_cream")[i % 3], 6)
    k.done(0.02)


@scene("bunting")
def _(rng):   # a line of flags, nine metres from post to post
    k = Kit()
    n = 18
    pts = [Vector((lerp(-4.5, 4.5, i / n), 0, -1.0 * (1 - (2 * i / n - 1) ** 2))) for i in range(n + 1)]
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        k.beam(a, b, 0.03, 0.03, "timber")
        m = ("cloth_red", "cloth_cream", "cloth_teal", "petal_gold")[i % 4]
        v = [a + Vector((0.05, y, 0)) for y in (-0.01, 0.01)] + [b + Vector((-0.05, y, 0)) for y in (-0.01, 0.01)] + [(a + b) / 2 + Vector((0, y, -0.48)) for y in (-0.01, 0.01)]
        k.put(v, [(0, 2, 4), (1, 5, 3), (0, 1, 3, 2), (2, 3, 5, 4), (4, 5, 1, 0)], m)
    k.done(0)


@scene("scarecrow")
def _(rng):
    k = Kit()
    k.beam((0, 0, -0.2), (0, 0, 1.7), 0.10, 0.10, "timber")
    k.beam((-0.85, 0, 1.35), (0.85, 0, 1.35), 0.08, 0.08, "timber")
    k.block((0, 0, 1.15), (0.55, 0.30, 0.75), "cloth_teal", taper=0.8)
    for s in (-1, 1):
        k.block((s * 0.48, 0, 1.33), (0.55, 0.22, 0.24), "cloth_teal")
        k.lathe((s * 0.86, 0, 1.26), [(0, 0.05), (0.08, 0.10), (0.16, 0.05)], "hay", 7)
    k.lathe((0, 0, 1.58), [(0, 0.12), (0.12, 0.21), (0.28, 0.20), (0.40, 0.10)], "cloth_cream", 12)
    k.lathe((0, 0, 1.88), [(0, 0.46), (0.04, 0.45), (0.06, 0.22), (0.34, 0.06)], "hay", 14)
    k.done(0.02)


@scene("ruin")
def _(rng):   # where the old stones stand: broken columns around a sunken door. The dungeon will open here
    k = Kit()
    k.lathe((0, 0, -0.6), [(0, 9.4), (0.72, 9.4), (0.73, 9.0), (0.9, 9.0), (0.92, 8.7)], "stone", 24)
    for i in range(7):
        a = TAU * (i + 0.5) / 8 + math.pi / 2
        h = (4.6, 2.2, 5.2, 3.4, 5.2, 1.4, 4.0)[i]
        c = (7.4 * math.cos(a), 7.4 * math.sin(a), 0.25)
        k.lathe(c, [(0, 0.95), (0.35, 0.95), (0.45, 0.66), (h, 0.58)], "stone_pale", 10)
        if h > 4.4:
            k.lathe((c[0], c[1], h), [(0, 0.7), (0.4, 0.98), (0.75, 0.98)], "stone", 10)
    for x, y, t, l in ((5.2, -4.6, 35, 2.6), (-3.4, -6.4, -20, 1.8)):   # fallen drums
        with k.at(x, y, 0.62, t):
            k.beam((-l / 2, 0, 0), (l / 2, 0, 0), 1.1, 1.1, "stone_pale")
    with k.at(y=4.4):   # the sealed door
        k.block((0, 1.6, 1.9), (7.4, 3.6, 4.2), "stone", taper=0.86)
        for s in (-1, 1):
            k.block((s * 1.95, -0.35, 2.0), (0.9, 1.0, 4.2), "stone_pale", taper=0.92)
        k.block((0, -0.35, 4.35), (5.4, 1.15, 0.8), "stone_pale")
        k.block((0, 0.0, 1.9), (3.1, 0.5, 3.9), "iron")
        with k.at(y=-0.26, z=2.4):
            k.sun(1.05, 0.12)
    k.done(0.06)


# ---- the dungeon under the old ruin -------------------------------------------------
# Game coordinates: the entrance is at z = 0 and the rooms run toward +z. The same numbers are in the game's Dungeon.cs.
ROOMS = [(-8, 0, 8, 14, 5.6), (-10, 20, 10, 38, 6.4), (-32, 20, -16, 38, 5.0), (16, 22, 30, 36, 5.4), (-12, 44, 12, 68, 9.0)]
LAMPS = [(-3, 1.4), (3, 1.4), (-6.8, 7.2), (6.8, 7.2), (-8.8, 29 - 4.6), (8.8, 29 + 4.6), (-3.4, 36.8), (3.4, 36.8), (-18, 25), (-24, 36.8), (24.4, 25), (24.4, 33), (-5, 45.2), (5, 45.2), (-5, 66.6), (5, 66.6)]
HALLS = [(-2, 14, 2, 20), (-16, 27, -10, 31), (10, 27, 16, 31), (-2, 38, 2, 44)]


@scene("dungeon")
def _(rng):
    k = Kit()
    glow = Kit("crystals")
    glow.m["gem"] = material("aether_core", "FFD25A")
    THICK, DOOR = 1.0, 3.9

    def box(x0, y0, z0, x1, y1, z1, mat, taper=1.0):   # corners in game coordinates
        k.block(((x0 + x1) / 2, -(z0 + z1) / 2, (y0 + y1) / 2), (abs(x1 - x0), abs(z1 - z0), abs(y1 - y0)), mat, taper)

    def run(along, at, a, b, h, side, gaps):
        """A wall from a to b. It stands outside the room, with an opening where a hall begins."""
        lo, hi = (at, at + THICK) if side > 0 else (at - THICK, at)

        def part(p, q, y0, y1, mat, out=0.0):
            f, g = (lo - out, hi) if side > 0 else (lo, hi + out)
            if along == "x":
                box(p, y0, f, q, y1, g, mat)
            else:
                box(f, y0, p, g, y1, q, mat)
        edges = [a] + [e for c in gaps for e in (c - 2, c + 2)] + [b]
        for p, q in zip(edges[::2], edges[1::2]):
            part(p, q, -0.2, h, "stone")
            part(p, q, -0.2, 0.42, "stone_pale", 0.14)
            part(p, q, h - 0.55, h - 0.15, "stone_pale", 0.18)
            n = max(1, round((q - p) / 4.4))
            for i in range(n + 1):   # flat pillars along the wall
                c = lerp(p + 0.4, q - 0.4, i / n)
                part(c - 0.4, c + 0.4, 0, h - 0.5, "stone_pale", 0.26)
        for c in gaps:   # the arch over an opening
            part(c - 2, c + 2, DOOR, h, "stone")
            part(c - 2.5, c + 2.5, DOOR - 0.05, DOOR + 0.55, "stone_pale", 0.30)
            part(c - 0.35, c + 0.35, DOOR - 0.15, DOOR + 0.70, "trim_gold", 0.38)
            for s in (-1, 1):
                part(c + s * 2.25 - 0.25, c + s * 2.25 + 0.25, 0, DOOR, "stone_pale", 0.30)

    for i, (x0, z0, x1, z1, h) in enumerate(ROOMS):
        box(x0 - 1, -0.6, z0 - 1, x1 + 1, 0, z1 + 1, "stone")
        box(x0 - 1, h, z0 - 1, x1 + 1, h + 0.6, z1 + 1, "stone")
        gap = lambda axis, v: [((hx0 + hx1) / 2 if axis == "z" else (hz0 + hz1) / 2) for hx0, hz0, hx1, hz1 in HALLS if (v in (hz0, hz1) and x0 < hx1 and hx0 < x1 and hx1 - hx0 == 4 if axis == "z" else v in (hx0, hx1) and z0 < hz1 and hz0 < z1 and hz1 - hz0 == 4 and hx1 - hx0 == 6)]
        run("x", z0, x0 - 1, x1 + 1, h, -1, gap("z", z0))
        run("x", z1, x0 - 1, x1 + 1, h, 1, gap("z", z1))
        run("z", x0, z0, z1, h, -1, gap("x", x0))
        run("z", x1, z0, z1, h, 1, gap("x", x1))
        n = round((z1 - z0) / 4.5)
        for j in range(1, n):   # ribs under the ceiling
            z = lerp(z0, z1, j / n)
            box(x0, h - 0.35, z - 0.25, x1, h, z + 0.25, "timber" if i == 2 else "stone_pale")
    for x0, z0, x1, z1 in HALLS:
        box(x0 - 1, -0.6, z0, x1 + 1, 0, z1, "stone")
        long = z1 - z0 > x1 - x0
        if long:
            box(x0 - 1, 4.2, z0, x1 + 1, 4.8, z1, "stone")
            for s, x in ((-1, x0), (1, x1)):
                box(x, 0, z0 + 1, x + s, 4.4, z1 - 1, "stone")
        else:
            box(x0, 4.2, z0 - 1, x1, 4.8, z1 + 1, "stone")
            for s, z in ((-1, z0), (1, z1)):
                box(x0 + 1, 0, z, x1 - 1, 4.4, z + s, "stone")
        # a pale path that leads the eye onward
    for x0, z0, x1, z1 in ((-1.1, 0.5, 1.1, 24.6), (-1.1, 33.4, 1.1, 51.5), (-20, 27.9, -4.4, 30.1), (4.4, 27.9, 20, 30.1)):
        box(x0, -0.1, z0, x1, 0.035, z1, "stone_pale")

    def column(x, z, h, r=0.55, broken=0.0):
        top = h - 0.35 if not broken else broken
        k.lathe((x, -z, 0), [(0, r * 1.6), (0.35, r * 1.6), (0.5, r * 1.12), (top * 0.5, r * 1.02), (top, r * 0.92)], "stone_pale", 12)
        if not broken:
            k.lathe((x, -z, h - 0.95), [(0, r * 0.95), (0.35, r * 1.5), (0.6, r * 1.5)], "stone", 12)
            k.lathe((x, -z, h - 1.05), [(0, r * 1.02), (0.12, r * 1.02)], "trim_gold", 12)

    def crystal(x, z, size, n=5, y=0.0):
        for i in range(n):
            a = TAU * i / n + rng.uniform(-0.3, 0.3)
            lean = 0 if i == 0 else rng.uniform(0.25, 0.6)
            tall = size * (1 if i == 0 else rng.uniform(0.45, 0.75))
            r, d = tall * 0.17, Vector((math.cos(a) * lean, math.sin(a) * lean, 1)).normalized()
            base = Vector((x, -z, y - 0.08)) + Vector((math.cos(a), math.sin(a), 0)) * (0 if i == 0 else size * 0.16)
            side = d.cross(Vector((0.3, 1, 0.1))).normalized()
            up = d.cross(side)
            rings = [[base + d * tall * t + (side * math.cos(TAU * j / 6) + up * math.sin(TAU * j / 6)) * r * w for j in range(6)] for t, w in ((0, 0.8), (0.7, 1.0), (1.0, 0.02))]
            v = [p for q in rings for p in q]
            f = [(6 * q + j, 6 * q + (j + 1) % 6, 6 * q + 6 + (j + 1) % 6, 6 * q + 6 + j) for q in range(2) for j in range(6)]
            glow.put(v, f, "gem")

    def rubble(x, z, n, r):
        for _ in range(n):
            a, d, s = rng.uniform(0, TAU), rng.uniform(0, r), rng.uniform(0.18, 0.62)
            k.block((x + math.cos(a) * d, -z + math.sin(a) * d, s * 0.28), (s * 1.3, s, s * 0.8), rng.choice(["stone", "stone_pale"]), 0.85, (rng.uniform(-12, 12), rng.uniform(-12, 12), rng.uniform(0, 90)))

    def lampstand(x, z):   # a bowl of light on a post. Dungeon.cs puts a light over each one
        k.lathe((x, -z, 0), [(0, 0.34), (0.10, 0.34), (0.18, 0.10), (1.30, 0.08), (1.42, 0.30), (1.62, 0.40), (1.66, 0.34)], "iron", 10)
        k.lathe((x, -z, 1.56), [(0, 0.30), (0.14, 0.26), (0.34, 0.13), (0.52, 0.02)], "lamp", 8)

    # the entrance: the door back up, between two lamps
    with k.at(0, -0.02, 0, 0):
        k.block((0, 0.1, 1.9), (3.1, 0.5, 3.9), "iron")
        k.block((0, 0.0, 4.15), (4.6, 0.9, 0.7), "stone_pale")
        for s in (-1, 1):
            k.block((s * 1.9, 0.0, 2.0), (0.7, 0.9, 4.1), "stone_pale", 0.94)
        with k.at(y=-0.16, z=2.4):
            k.sun(1.0, 0.12)
    for x, z in ((-5.2, 4), (5.2, 4), (-5.2, 10.4), (5.2, 10.4)):
        column(x, z, 5.6, broken=2.1 if (x, z) == (5.2, 10.4) else 0)
    rubble(5.6, 11.4, 9, 1.6)
    crystal(-7.1, 12.9, 1.3)
    # the hall of the old guard: a sun set in the floor, columns, fallen stones
    k.lathe((0, -29, -0.05), [(0, 4.1), (0.10, 4.1), (0.12, 3.9)], "stone_pale", 32)
    with k.at(0, -29, 0.055):
        old = k.frame
        k.frame = old @ Matrix.Rotation(math.radians(-90), 4, "X")
        k.sun(3.5, 0.03, rays=16)
        k.frame = old
    for x, z in ((-6.6, 23.6), (6.6, 23.6), (-6.6, 34.4), (6.6, 34.4)):
        column(x, z, 6.4, 0.6, 1.5 if (x, z) == (-6.6, 34.4) else 0)
    rubble(-7.6, 35.6, 10, 1.7)
    for x, z in ((8.6, 21.5), (-8.8, 21.2)):
        crystal(x, z, 1.1, 4)
    # the den: straw, bones of furniture and a collapsed corner
    for x, z, r in ((-28.6, 23.6, 1.9), (-27.6, 34.4, 2.2), (-20.6, 35.2, 1.5)):
        k.lathe((x, -z, -0.05), [(0, r), (0.16, r * 0.98), (0.30, r * 0.72), (0.22, r * 0.45)], "hay", 14, 0.06, 7)
    rubble(-30, 29.4, 16, 2.0)
    column(-20, 23, 5.0, 0.5, 1.2)
    crystal(-30.8, 36.8, 1.7, 6)
    # the treasury
    k.block((26.6, -29, 0.12), (5.2, 8.6, 0.24), "stone_pale")
    for z in (23.6, 34.4):
        for x in (18.5, 22.5):
            k.lathe((x, -z, 0), [(0, 0.22), (0.12, 0.36), (0.42, 0.44), (0.72, 0.26), (0.80, 0.18), (0.92, 0.25)], "cloth_teal" if (x + z) % 2 < 1 else "roof", 12)
    for x, z, r in ((28.6, 24.0, 0.9), (28.8, 34.2, 1.1), (24.2, 34.6, 0.6)):
        k.lathe((x, -z, 0), [(0, r), (0.12, r * 0.86), (0.30, r * 0.5), (0.42, r * 0.12)], "trim_gold", 14, 0.05, 9)
    with k.at(30, -29, 3.0, -90):
        k.sun(1.3, 0.14)
    crystal(28.9, 22.9, 1.2, 4)
    # the heart: eight columns around the core's stand
    for i in range(8):
        a = TAU * (i + 0.5) / 8
        column(9.4 * math.cos(a), 56 + 9.4 * math.sin(a), 9.0, 0.62)
    k.lathe((0, -56, -0.05), [(0, 3.7), (0.20, 3.7), (0.21, 3.0), (0.42, 3.0), (0.43, 2.3), (0.64, 2.3)], "stone_pale", 28)
    k.lathe((0, -56, 0.55), [(0, 1.0), (0.12, 1.0), (0.3, 0.7), (0.5, 0.95), (0.62, 0.95)], "trim_gold", 16)
    with k.at(0, -67.9, 5.4):
        k.sun(2.6, 0.2, rays=16)
    for x, z, s in ((-10.6, 45.6, 2.0), (10.7, 45.4, 1.6), (-10.4, 66.4, 2.6), (10.5, 66.5, 2.2), (-11.2, 56, 1.4), (11.2, 56, 1.5)):
        crystal(x, z, s, 6)
    for x, z in LAMPS:
        lampstand(x, z)
    k.done(0.045)
    glow.build()


@scene("core")
def _(rng):   # the dungeon's living core: a great cut crystal inside a turning ring of rays
    k = Kit("ring")
    n = 16
    for i in range(n):
        a0, a1 = TAU * (i + 0.1) / n, TAU * (i + 0.9) / n
        p = lambda a, r, z: (r * math.cos(a), r * math.sin(a), z)
        v = [p(a, r, z) for a in (a0, a1) for r, z in ((1.12, -0.05), (1.24, -0.05), (1.24, 0.05), (1.12, 0.05))]
        k.put(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "trim_gold")
        a, far = TAU * i / n, 1.75 if i % 2 == 0 else 1.5
        d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        q = [d * 1.28 - s * 0.10, d * 1.28 + s * 0.10, d * far]
        k.put([w + Vector((0, 0, z)) for z in (-0.04, 0.04) for w in q], [(2, 1, 0), (3, 4, 5), (1, 4, 3, 0), (2, 5, 4, 1), (0, 3, 5, 2)], "trim_gold")
    k.done(0.012)
    g = Kit("heart")
    g.m["gem"] = material("aether_core", "FFD25A")
    rows = [(-1.15, 0.02), (-0.55, 0.46), (0.05, 0.66), (0.60, 0.50), (1.30, 0.02)]
    v = [Vector((r * math.cos(TAU * (j + 0.5 * (i % 2)) / 7), r * math.sin(TAU * (j + 0.5 * (i % 2)) / 7), z)) for i, (z, r) in enumerate(rows) for j in range(7)]
    f = []
    for i in range(len(rows) - 1):
        for j in range(7):
            a, b, c, d = i * 7 + j, i * 7 + (j + 1) % 7, i * 7 + 7 + j, i * 7 + 7 + (j + 1) % 7
            f += [(a, b, c), (b, d, c)] if i % 2 == 0 else [(a, b, d), (a, d, c)]
    g.put(v, f, "gem")
    g.build()
