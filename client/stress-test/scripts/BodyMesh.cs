using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.StressTest;

/// <summary>Builds skinned body parts from rounded tubes placed along the bones.</summary>
public sealed class BodyMesh
{
    private readonly Rig _rig;
    private readonly List<Vector3> _verts = new(), _normals = new();
    private readonly List<Vector2> _uvs = new(), _uv2 = new();
    private readonly List<int> _bones = new(), _index = new();
    private readonly List<float> _weights = new();

    public BodyMesh(Rig rig) => _rig = rig;
    public int Triangles => _index.Count / 3;

    public BodyMesh Tube(string bone, Vector3 to, float r0, float r1, int rings, int segs, float flat = 1f)
    {
        int b = _rig.Index(bone), parent = Math.Max(0, _rig.Parents[b]);
        Vector3 from = _rig.Joints[b], axis = to - from;
        Vector3 dir = axis.Normalized();
        Vector3 side = (MathF.Abs(dir.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(dir).Normalized();
        Vector3 up = dir.Cross(side);
        int start = _verts.Count;
        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            // Rounded ends, and a slight bulge so the surface isn't a plain cylinder.
            float cap = MathF.Sqrt(MathF.Max(0f, 1f - MathF.Pow(MathF.Abs(2f * t - 1f), 6f)));
            float radius = Mathf.Lerp(r0, r1, t) * cap * (1f + 0.08f * MathF.Sin(t * MathF.PI));
            float blend = MathF.Max(0f, 0.5f - t * 2.5f);
            for (int s = 0; s <= segs; s++)
            {
                float a = s / (float)segs * MathF.Tau;
                Vector3 outward = side * MathF.Cos(a) + up * MathF.Sin(a) * flat;
                _verts.Add(from + axis * t + outward * radius);
                _normals.Add((outward + dir * (2f * t - 1f) * (1f - cap)).Normalized());
                _uvs.Add(new Vector2(s / (float)segs, t));
                _uv2.Add(new Vector2(b, 0));
                _bones.AddRange(new[] { b, parent, 0, 0 });
                _weights.AddRange(new[] { 1f - blend, blend, 0f, 0f });
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segs; s++)
            {
                int i = start + r * (segs + 1) + s, j = i + segs + 1;
                _index.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 });
            }
        return this;
    }

    /// <summary>Arms, legs, torso and head. Detail scales the triangle count.</summary>
    public BodyMesh Body(float grow, int rings, int segs, bool head = true)
    {
        Vector3 J(string n) => _rig.Joints[_rig.Index(n)];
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
                var b = _rig.Joints[_rig.Index($"finger{f}b_{s}")];
                Tube($"finger{f}a_{s}", b, 0.010f, 0.009f, rings, segs);
                Tube($"finger{f}b_{s}", b + new Vector3(0, -0.04f, 0), 0.009f, 0.007f, rings, segs);
            }
        return this;
    }

    public BodyMesh Hair(int rings, int segs)
    {
        var head = _rig.Joints[_rig.Index("head")];
        for (int i = 0; i < 14; i++)
        {
            float a = i / 14f * MathF.Tau;
            var root = new Vector3(MathF.Cos(a) * 0.14f, 0.16f, MathF.Sin(a) * 0.13f - 0.03f);
            Tube("head", head + new Vector3(0, 0.28f, 0) + root * 0.6f, 0.13f, 0.03f, rings, segs);
        }
        for (int h = 0; h < 3; h++)
        {
            var b = _rig.Joints[_rig.Index($"hair{h}b")];
            Tube($"hair{h}a", b, 0.05f, 0.05f, rings, segs);
            Tube($"hair{h}b", b + new Vector3(0, -0.2f, -0.03f), 0.05f, 0.015f, rings, segs);
        }
        return this;
    }

    public BodyMesh Cloth(int rings, int segs, bool skirt)
    {
        for (int c = 0; c < 3; c++)
        {
            var from = _rig.Joints[_rig.Index($"cape{c}")];
            Tube($"cape{c}", from + new Vector3(0, -0.38f, -0.04f), 0.20f + 0.04f * c, 0.24f + 0.04f * c, rings, segs, 0.08f);
        }
        if (skirt)
            for (int c = 0; c < 2; c++)
            {
                var from = _rig.Joints[_rig.Index($"skirt{c}")];
                Tube($"skirt{c}", from + new Vector3(0, -0.26f, 0.03f), 0.13f, 0.12f, rings, segs, 0.12f);
            }
        return this;
    }

    public BodyMesh Weapon(int rings, int segs) =>
        Tube("weapon", _rig.Joints[_rig.Index("weapon")] + new Vector3(0, 0.05f, 1.15f), 0.022f, 0.035f, rings, segs, 0.4f);

    /// <summary>A player's five parts, as separate body, armor, hair, cloth and weapon would have.</summary>
    public static BodyMesh[] PlayerParts(Rig rig) => new[]
    {
        new BodyMesh(rig).Body(0, 12, 20).Fingers(5, 8),
        new BodyMesh(rig).Body(0.022f, 9, 18, head: false),
        new BodyMesh(rig).Hair(9, 12),
        new BodyMesh(rig).Cloth(12, 20, true),
        new BodyMesh(rig).Weapon(12, 16),
    };

    /// <summary>A near soldier's skin and gear.</summary>
    public static BodyMesh[] SoldierParts(Rig rig) => new[]
    {
        new BodyMesh(rig).Body(0, 7, 12),
        new BodyMesh(rig).Body(0.02f, 6, 12, head: false).Cloth(6, 12, false).Weapon(8, 10),
    };

    public static BodyMesh StandIn(Rig rig) => new BodyMesh(rig).Body(0.02f, 3, 6).Cloth(2, 5, false).Weapon(2, 4);

    /// <summary>A finished mesh, with automatic detail levels like an imported model.</summary>
    public ArrayMesh Build(bool lods)
    {
        if (!lods)
        {
            var a = Arrays();
            var plain = new ArrayMesh();
            plain.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            return plain;
        }
        return Importer().GetMesh();
    }

    /// <summary>The skinned mesh with its detail levels, before it is packed for drawing.</summary>
    public ImporterMesh Importer()
    {
        var a = Arrays();
        a[(int)Mesh.ArrayType.Bones] = _bones.ToArray();
        a[(int)Mesh.ArrayType.Weights] = _weights.ToArray();
        var importer = new ImporterMesh();
        importer.AddSurface(Mesh.PrimitiveType.Triangles, a);
        importer.GenerateLods(60, 25, new Godot.Collections.Array());
        return importer;
    }

    private Godot.Collections.Array Arrays()
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = _verts.ToArray();
        a[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        a[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
        a[(int)Mesh.ArrayType.Index] = _index.ToArray();
        return a;
    }
}
