using System;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>Turns the shared library's models into Godot's.</summary>
internal static class Meshes
{
    public static Vector3 ToGodot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
    public static Color Linear(System.Numerics.Vector3 srgb) => new Color(srgb.X, srgb.Y, srgb.Z).SrgbToLinear();

    /// <param name="bone">For stand-ins, whose shader reads the bone from each corner and expects linear colors.</param>
    public static ArrayMesh Build(Model model, int bone = -1)
    {
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = model.Vertices.Select(v => ToGodot(v.Position)).ToArray();
        a[(int)Mesh.ArrayType.Normal] = model.Vertices.Select(v => ToGodot(v.Normal)).ToArray();
        a[(int)Mesh.ArrayType.TexUV] = model.Vertices.Select(v => new Vector2(v.Uv.X, v.Uv.Y)).ToArray();
        a[(int)Mesh.ArrayType.Color] = model.Vertices.Select(v => bone < 0 ? new Color(v.Color.X, v.Color.Y, v.Color.Z) : Linear(v.Color)).ToArray();
        if (bone >= 0) a[(int)Mesh.ArrayType.TexUV2] = model.Vertices.Select(_ => new Vector2(bone, 0)).ToArray();
        a[(int)Mesh.ArrayType.Index] = model.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return mesh;
    }

    /// <summary>The corners of every triangle, for a collision shape.</summary>
    public static Vector3[] Faces(Model model) => model.Indices.Select(i => ToGodot(model.Vertices[i].Position)).ToArray();

    /// <summary>Squares without a shape of their own. Their shader finds each corner by its number.</summary>
    public static ArrayMesh Blank(int squares)
    {
        var index = new int[squares * 6];
        ReadOnlySpan<int> corners = [0, 2, 1, 0, 3, 2];
        for (int i = 0; i < index.Length; i++) index[i] = i / 6 * 4 + corners[i % 6];
        var a = new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = new Vector3[squares * 4];
        a[(int)Mesh.ArrayType.Index] = index;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return mesh;
    }
}
