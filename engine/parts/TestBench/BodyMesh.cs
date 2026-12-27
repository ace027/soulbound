using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>Builds body parts from rounded tubes along the bones, as the Godot test does. A test compares every vertex.</summary>
internal sealed class BodyMesh(Rig rig)
{
    private readonly List<BodyVertex> _vertices = [];
    private readonly List<uint> _indices = [];

    public BodyMesh Tube(string bone, Vector3 to, float r0, float r1, int rings, int segs, float flat = 1f)
    {
        int b = rig.Index(bone), parent = Math.Max(0, rig.Parents[b]);
        Vector3 from = rig.Joints[b], axis = to - from;
        var dir = Vector3.Normalize(axis);
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(dir.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, dir));
        var up = Vector3.Cross(dir, side);
        uint start = (uint)_vertices.Count, row = (uint)segs + 1;
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            // Rounded ends, and a slight bulge so the surface isn't a plain cylinder.
            float cap = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(MathF.Abs(2f * t - 1f), 6f)));
            float radius = (r0 + (r1 - r0) * t) * cap * (1f + 0.08f * MathF.Sin(t * MathF.PI));
            uint toParent = (uint)MathF.Round(MathF.Max(0f, 0.5f - t * 2.5f) * 255);
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * MathF.Tau;
                var outward = side * MathF.Cos(a) + up * MathF.Sin(a) * flat;
                _vertices.Add(new BodyVertex
                {
                    Position = from + axis * t + outward * radius,
                    Normal = Vector3.Normalize(outward + dir * (2f * t - 1f) * (1f - cap)),
                    Uv = new Vector2(s / (float)segs, t),
                    Bones = (uint)b | (uint)parent << 8,
                    Weights = 255 - toParent | toParent << 8,
                });
            }
        }
        for (uint r = 0; r < rings; r++)
            for (uint s = 0; s < segs; s++)
            {
                uint i = start + r * row + s, j = i + row;
                _indices.AddRange([i, j, i + 1, i + 1, j, j + 1]);
            }
        return this;
    }

    /// <summary>Arms, legs, torso and head. Detail scales the triangle count.</summary>
    public BodyMesh Body(float grow, int rings, int segs, bool head = true)
    {
        Vector3 J(string n) => rig.Joints[rig.Index(n)];
        Tube("hips", J("spine") + new Vector3(0, 0.04f, 0), 0.17f + grow, 0.15f + grow, rings, segs, 0.75f);
        Tube("spine", J("chest") + new Vector3(0, 0.05f, 0), 0.15f + grow, 0.17f + grow, rings, segs, 0.75f);
        Tube("chest", J("neck"), 0.18f + grow, 0.14f + grow, rings, segs, 0.75f);
        if (head)
        {
            Tube("neck", J("head") + new Vector3(0, 0.03f, 0), 0.055f, 0.055f, rings, segs);
            Tube("head", J("head") + new Vector3(0, 0.25f, 0.01f), 0.11f, 0.12f, rings * 2, segs);
        }
        foreach (string s in new[] { "l", "r" })
        {
            Tube("arm_" + s, J("forearm_" + s), 0.062f + grow, 0.048f + grow, rings, segs);
            Tube("forearm_" + s, J("hand_" + s), 0.048f + grow, 0.036f + grow, rings, segs);
            Tube("hand_" + s, J("hand_" + s) + new Vector3(0, -0.12f, 0), 0.042f, 0.035f, rings, segs);
            Tube("thigh_" + s, J("shin_" + s), 0.088f + grow, 0.062f + grow, rings, segs);
            Tube("shin_" + s, J("foot_" + s), 0.062f + grow, 0.043f + grow, rings, segs);
            Tube("foot_" + s, J("toe_" + s) + new Vector3(0, 0, 0.06f), 0.05f, 0.04f, rings, segs);
        }
        return this;
    }

    public BodyMesh Fingers(int rings, int segs)
    {
        foreach (string s in new[] { "l", "r" })
            for (int f = 0; f < 5; f++)
            {
                var b = rig.Joints[rig.Index($"finger{f}b_{s}")];
                Tube($"finger{f}a_{s}", b, 0.010f, 0.009f, rings, segs);
                Tube($"finger{f}b_{s}", b + new Vector3(0, -0.04f, 0), 0.009f, 0.007f, rings, segs);
            }
        return this;
    }

    public BodyMesh Hair(int rings, int segs)
    {
        var head = rig.Joints[rig.Index("head")];
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * MathF.Tau;
            var root = new Vector3(MathF.Cos(a) * 0.14f, 0.16f, MathF.Sin(a) * 0.13f - 0.03f);
            Tube("head", head + new Vector3(0, 0.28f, 0) + root * 0.6f, 0.13f, 0.03f, rings, segs);
        }
        for (int h = 0; h < 3; h++)
        {
            var b = rig.Joints[rig.Index($"hair{h}b")];
            Tube($"hair{h}a", b, 0.05f, 0.05f, rings, segs);
            Tube($"hair{h}b", b + new Vector3(0, -0.2f, -0.03f), 0.05f, 0.015f, rings, segs);
        }
        return this;
    }

    public BodyMesh Cloth(int rings, int segs, bool skirt)
    {
        for (int c = 0; c < 3; c++)
        {
            var from = rig.Joints[rig.Index($"cape{c}")];
            Tube($"cape{c}", from + new Vector3(0, -0.38f, -0.04f), 0.20f + 0.04f * c, 0.24f + 0.04f * c, rings, segs, 0.08f);
        }
        if (skirt)
            for (int c = 0; c < 2; c++)
            {
                var from = rig.Joints[rig.Index($"skirt{c}")];
                Tube($"skirt{c}", from + new Vector3(0, -0.26f, 0.03f), 0.13f, 0.12f, rings, segs, 0.12f);
            }
        return this;
    }

    public BodyMesh Weapon(int rings, int segs) =>
        Tube("weapon", rig.Joints[rig.Index("weapon")] + new Vector3(0, 0.05f, 1.15f), 0.022f, 0.035f, rings, segs, 0.4f);

    /// <param name="rigid">Every vertex follows one bone only, as Godot's stand-ins do.</param>
    public BodyPart Build(string name, bool rigid = false) =>
        new(name, [.. rigid ? _vertices.Select(v => v with { Bones = v.Bones & 255, Weights = 255 }) : _vertices], [.. _indices]);
}
