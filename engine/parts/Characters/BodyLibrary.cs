using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters;

/// <summary>A vertex as the graphics card gets it: 32 bytes instead of 40, with the part number added.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PackedVertex
{
    public Vector3 Position;
    public short NormalX, NormalY, NormalZ, Part;
    public Half U, V;
    public uint Bones, Weights;

    public PackedVertex(in BodyVertex v, int part)
    {
        Position = v.Position;
        (NormalX, NormalY, NormalZ) = (Short(v.Normal.X), Short(v.Normal.Y), Short(v.Normal.Z));
        Part = (short)part;
        (U, V) = ((Half)v.Uv.X, (Half)v.Uv.Y);
        (Bones, Weights) = (v.Bones, v.Weights);
    }

    private static short Short(float f) => (short)MathF.Round(Math.Clamp(f, -1, 1) * short.MaxValue);
}

/// <summary>Matches Bone in pose.comp.hlsl.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PackedBone
{
    /// <summary>From the parent's joint to this one.</summary>
    public Vector3 Offset;
    /// <summary>-1 for the root.</summary>
    public int Parent;
    public Vector3 Joint;
    /// <summary>1 if Attack and Cast move this bone on a player, plus 2 for each step away from the root.</summary>
    public uint Flags;
}

/// <summary>One detail level of one body: one draw in each step.</summary>
internal readonly record struct Batch(Body Body, int FirstIndex, int Indices, float Error);

/// <summary>Where a body's data starts in the shared lists, and how much room it takes when it moves.</summary>
internal sealed record BodyEntry(int FirstBatch, int Levels, float Middle, float Reach, float RestReach);

/// <summary>Where a skeleton's bones and keys start.</summary>
internal sealed record RigEntry(int FirstBone, int Bones, int Depth, Vector4[] Clips);

/// <summary>All bodies packed into one set of lists, so a step binds its buffers once.</summary>
internal sealed class BodyLibrary
{
    /// <summary>Matches MaxBones in pose.comp.hlsl.</summary>
    public const int MaxBones = 128;

    public readonly List<PackedVertex> Vertices = [];
    public readonly List<uint> Indices = [];
    public readonly List<PackedBone> Bones = [];
    /// <summary>For each clip frame: every bone's rotation, then how far the root moved.</summary>
    public readonly List<Vector4> Keys = [];
    public readonly List<Batch> Batches = [];
    /// <summary>By <see cref="Body"/>.</summary>
    public readonly BodyEntry[] Bodies;
    /// <summary>By <see cref="CharacterKind"/>. Stand-ins use the soldier's.</summary>
    public readonly RigEntry[] Rigs;

    public BodyLibrary(SceneAssets scene)
    {
        BodyAsset player = scene.PlayerBody, soldier = scene.SoldierBody, standIn = scene.StandInBody;
        if (standIn.Skeleton.Count != soldier.Skeleton.Count) throw new ArgumentException("The stand-in must use the soldier's skeleton.");
        Rigs = [AddRig(player), AddRig(soldier)];
        // A stand-in with fewer parts takes the soldier's last colors, because the first is skin.
        Bodies = [AddBody(Body.Player, player, player, 0), AddBody(Body.Soldier, soldier, soldier, 0),
            AddBody(Body.StandIn, standIn, soldier, Math.Max(0, soldier.Parts.Count - standIn.Parts.Count))];
    }

    private RigEntry AddRig(BodyAsset body)
    {
        var s = body.Skeleton;
        if (s.Count > MaxBones) throw new ArgumentException($"{body.Name} has {s.Count} bones. The most is {MaxBones}.");
        int firstBone = Bones.Count, deepest = 0;
        var depth = new int[s.Count];
        for (int b = 0; b < s.Count; b++)
        {
            int parent = s.Parents[b];
            if (parent >= b) throw new ArgumentException($"{body.Name}: bone {s.Names[b]} comes before its parent.");
            depth[b] = parent < 0 ? 0 : depth[parent] + 1;
            deepest = Math.Max(deepest, depth[b]);
            Bones.Add(new PackedBone
            {
                Offset = parent < 0 ? s.Joints[b] : s.Joints[b] - s.Joints[parent], Parent = parent, Joint = s.Joints[b],
                Flags = (s.UpperBody[b] ? 1u : 0) + 2 * (uint)depth[b],
            });
        }
        var clips = new Vector4[Clips.Count];
        foreach (var c in body.Clips)
        {
            clips[(int)c.Clip] = new Vector4(Keys.Count, c.Frames - 1, c.Length, 0);
            for (int f = 0; f < c.Frames; f++)
            {
                for (int b = 0; b < s.Count; b++) Keys.Add(c.Rotations[f * s.Count + b].AsVector4());
                Keys.Add(new Vector4(c.RootOffsets[f], 0));
            }
        }
        if (body.Clips.Select(c => c.Clip).Distinct().Count() != Clips.Count) throw new ArgumentException($"{body.Name} needs each of the {Clips.Count} clips once.");
        return new RigEntry(firstBone, s.Count, deepest, clips);
    }

    private BodyEntry AddBody(Body which, BodyAsset body, BodyAsset mover, int firstPart)
    {
        var vertices = body.Parts.SelectMany(p => p.Vertices).ToArray();
        var parts = body.Parts.SelectMany((p, i) => Enumerable.Repeat(i + firstPart, p.Vertices.Length)).ToArray();
        var indices = new List<uint>();
        uint first = 0;
        foreach (var p in body.Parts)
        {
            foreach (uint i in p.Indices) indices.Add(i + first);
            first += (uint)p.Vertices.Length;
        }

        int firstBatch = Batches.Count;
        uint start = (uint)Vertices.Count;
        for (int v = 0; v < vertices.Length; v++) Vertices.Add(new PackedVertex(vertices[v], parts[v]));
        foreach (var level in MeshDetail.Levels(vertices, parts, [.. indices]))
        {
            Batches.Add(new Batch(which, Indices.Count, level.Indices.Length, level.Error));
            foreach (uint i in level.Indices) Indices.Add(i + start);
        }

        float middle = (vertices.Min(v => v.Position.Y) + vertices.Max(v => v.Position.Y)) / 2;
        var center = new Vector3(0, middle, 0);
        return new BodyEntry(firstBatch, Batches.Count - firstBatch, middle, Reach(vertices, mover, center), vertices.Max(v => Vector3.Distance(v.Position, center)));
    }

    /// <summary>The furthest any vertex gets from the center in any clip, with a little room for blends and the outline.</summary>
    private static float Reach(BodyVertex[] vertices, BodyAsset mover, Vector3 center)
    {
        var s = mover.Skeleton;
        var around = new float[s.Count];
        foreach (var v in vertices)
            for (int i = 0; i < 32; i += 8)
            {
                if (((v.Weights >> i) & 255) == 0) continue;
                int bone = (int)((v.Bones >> i) & 255);
                around[bone] = Math.Max(around[bone], Vector3.Distance(v.Position, s.Joints[bone]));
            }
        float reach = 0;
        var rotations = new Quaternion[s.Count];
        var places = new Vector3[s.Count];
        foreach (var c in mover.Clips)
            for (int f = 0; f < c.Frames; f++)
                for (int b = 0; b < s.Count; b++)
                {
                    int parent = s.Parents[b];
                    var turn = c.Rotations[f * s.Count + b];
                    rotations[b] = parent < 0 ? turn : rotations[parent] * turn;
                    places[b] = parent < 0 ? s.Joints[b] + c.RootOffsets[f] : places[parent] + Vector3.Transform(s.Joints[b] - s.Joints[parent], rotations[parent]);
                    if (around[b] > 0) reach = Math.Max(reach, Vector3.Distance(places[b], center) + around[b]);
                }
        return reach * 1.05f + 0.05f;
    }
}
