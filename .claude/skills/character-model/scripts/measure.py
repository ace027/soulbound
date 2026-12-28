"""Prints what a VRoid export holds: height, joints, and every material with its size, place and bones.

blender -b -P measure.py -- <a.vrm> [<b.vrm> ...]

Run it on the new race and on Human.vrm together, so the numbers can be compared. Sizes are meters.
The cloth bones it lists are the ones the race's script has to answer for in who.bone_of.
"""
import sys
from collections import defaultdict

import bpy

for path in sys.argv[sys.argv.index("--") + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    at = lambda name: [round(v, 3) for v in rig.matrix_world @ rig.data.bones[name].head_local]
    print("\n==", path)
    for n in ("Hips", "Spine", "Chest", "UpperChest", "Neck", "Head"):
        print(n, at("J_Bip_C_" + n))
    for n in ("Shoulder", "UpperArm", "LowerArm", "Hand", "UpperLeg", "LowerLeg", "Foot", "ToeBase"):
        print(n, at("J_Bip_L_" + n))
    for part in ("Face", "Body", "Hair"):
        o = bpy.data.objects[part]
        world = [o.matrix_world @ v.co for v in o.data.vertices]
        print(f"\n{part}: z {min(p.z for p in world):.3f} to {max(p.z for p in world):.3f}, {sum(len(p.vertices) - 2 for p in o.data.polygons)} triangles")
        names = {g.index: g.name for g in o.vertex_groups}
        for i, m in enumerate(o.data.materials):
            used = {v for p in o.data.polygons if p.material_index == i for v in p.vertices}
            if not used:
                continue
            box = "  ".join(f"{a} {min(world[v][k] for v in used):.2f}..{max(world[v][k] for v in used):.2f}" for k, a in enumerate("xyz"))
            print(f"  {m.name}: {len(used)} points, {box}")
            weight = defaultdict(float)
            for v in used:
                for g in o.data.vertices[v].groups:
                    weight[names[g.group]] += g.weight
            cloth = [n for n, w in sorted(weight.items(), key=lambda x: -x[1]) if "Sec" in n and "Hair" not in n and w > 1]
            if cloth:
                print("    cloth bones:", ", ".join(cloth))
