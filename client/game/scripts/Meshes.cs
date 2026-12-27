using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>Small shapes built in code: grass, flowers, sparks and the flat shapes effects are drawn on.</summary>
public static class Meshes
{
    public static ArrayMesh Of(Vector3[] v, Vector3[]? n, Color[]? c, Vector2[]? uv, int[] index)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = v; a[(int)Mesh.ArrayType.Index] = index;
        if (n is not null) a[(int)Mesh.ArrayType.Normal] = n;
        if (c is not null) a[(int)Mesh.ArrayType.Color] = c;
        if (uv is not null) a[(int)Mesh.ArrayType.TexUV] = uv;
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
        return m;
    }

    public static ArrayMesh Surface(Mesh mesh, int surface)
    {
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, mesh.SurfaceGetArrays(surface));
        return m;
    }

    /// <summary>Bending blades from one root. Wide ones stand in for many when seen from afar.</summary>
    public static ArrayMesh Tuft(RandomNumberGenerator rng, int blades = 5, float wide = 1, float high = 1)
    {
        var v = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        for (var b = 0; b < blades; b++)
        {
            var turn = b * Mathf.Tau / blades + rng.RandfRange(-0.4f, 0.4f); var tall = rng.RandfRange(0.30f, 0.50f) * high; var lean = rng.RandfRange(0.08f, 0.20f); var tone = rng.Randf();
            var outward = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)); var across = new Vector3(-outward.Z, 0, outward.X) * 0.026f * wide; var root = outward * rng.RandfRange(0.02f, 0.13f) * wide;
            var first = v.Count;
            foreach (var (t, w) in new[] { (0f, 1f), (0.45f, 0.85f) })
            {
                var p = root + outward * lean * t * t + Vector3.Up * tall * t;
                v.Add(p - across * w); v.Add(p + across * w); c.Add(new Color(t, tone, 0)); c.Add(new Color(t, tone, 0));
            }
            v.Add(root + outward * lean + Vector3.Up * tall); c.Add(new Color(1, tone, 0));
            idx.AddRange([first, first + 1, first + 2, first + 1, first + 3, first + 2, first + 2, first + 3, first + 4]);
        }
        var n = new Vector3[v.Count]; Array.Fill(n, Vector3.Up);
        return Of(v.ToArray(), n, c.ToArray(), null, idx.ToArray());
    }

    /// <summary>Stalks of ripe wheat: a thin stem, a drooping leaf and a full ear. COLOR.b marks the ears.</summary>
    public static ArrayMesh Wheat(RandomNumberGenerator rng, int stalks, float wide)
    {
        var v = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        void Tri(int a, int b, int d) => idx.AddRange([a, b, d]);
        for (var i = 0; i < stalks; i++)
        {
            var turn = i * Mathf.Tau / stalks + rng.RandfRange(-0.6f, 0.6f); var tone = rng.Randf(); var tall = rng.RandfRange(0.72f, 0.92f);
            var outward = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn)); var across = new Vector3(-outward.Z, 0, outward.X) * wide; var root = outward * rng.RandfRange(0.03f, 0.17f) * wide; var tip = root + outward * 0.07f + Vector3.Up * tall;
            var k = v.Count; void P(Vector3 p, float t, float ear) { v.Add(p); c.Add(new Color(t, tone, ear)); }
            P(root - across * 0.011f, 0, 0); P(root + across * 0.011f, 0, 0); P(tip - across * 0.008f, 0.82f, 0); P(tip + across * 0.008f, 0.82f, 0);
            Tri(k, k + 1, k + 2); Tri(k + 1, k + 3, k + 2);
            var nod = outward * 0.05f; P(tip, 0.82f, 0.4f); P(tip + nod * 0.5f + Vector3.Up * 0.07f - across * 0.030f, 0.9f, 1); P(tip + nod * 0.5f + Vector3.Up * 0.07f + across * 0.030f, 0.9f, 1); P(tip + nod + Vector3.Up * 0.21f, 1, 1);
            Tri(k + 4, k + 6, k + 5); Tri(k + 5, k + 6, k + 7);
            var low = root + Vector3.Up * tall * 0.42f; P(low, 0.42f, 0); P(low + across * 0.10f + Vector3.Up * 0.10f, 0.5f, 0); P(low + across * 0.24f - Vector3.Up * 0.03f, 0.4f, 0); Tri(k + 8, k + 9, k + 10);
        }
        var n = new Vector3[v.Count]; Array.Fill(n, Vector3.Up);
        return Of(v.ToArray(), n, c.ToArray(), null, idx.ToArray());
    }

    /// <summary>Three small open flowers on thin stems. COLOR.b marks the petals.</summary>
    public static ArrayMesh Flower(RandomNumberGenerator rng)
    {
        var v = new List<Vector3>(); var c = new List<Color>(); var idx = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var root = new Vector3(rng.RandfRange(-0.2f, 0.2f), 0, rng.RandfRange(-0.2f, 0.2f)); var head = root + new Vector3(rng.RandfRange(-0.05f, 0.05f), rng.RandfRange(0.30f, 0.46f), rng.RandfRange(-0.05f, 0.05f)); var k = v.Count;
            v.AddRange([root - Vector3.Right * 0.008f, root + Vector3.Right * 0.008f, head]); c.AddRange([new Color(0, 0.5f, 0), new Color(0, 0.5f, 0), new Color(0.9f, 0.5f, 0)]); idx.AddRange([k, k + 1, k + 2]);
            for (var p = 0; p < 5; p++)
            {
                var a = p * Mathf.Tau / 5 + i; var d = new Vector3(MathF.Cos(a), 0.45f, MathF.Sin(a)); var s = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)); k = v.Count;
                v.AddRange([head, head + d * 0.045f - s * 0.026f, head + d * 0.045f + s * 0.026f, head + d * 0.075f]); for (var q = 0; q < 4; q++) c.Add(new Color(0.9f, 0.5f, 1)); idx.AddRange([k, k + 1, k + 2, k + 1, k + 3, k + 2]);
            }
        }
        var n = new Vector3[v.Count]; Array.Fill(n, Vector3.Up);
        return Of(v.ToArray(), n, c.ToArray(), null, idx.ToArray());
    }

    public static ArrayMesh Diamond(float r, Material material)
    {
        Vector3[] v = [new(0, r * 1.7f, 0), new(r, 0, 0), new(0, 0, r), new(-r, 0, 0), new(0, 0, -r), new(0, -r * 1.7f, 0)];
        var n = Array.ConvertAll(v, p => p.Normalized());
        var m = Of(v, n, null, null, [0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4]);
        m.SurfaceSetMaterial(0, material);
        return m;
    }

    public static CurveTexture Swell()
    {
        var c = new Curve(); c.AddPoint(new Vector2(0, 0)); c.AddPoint(new Vector2(0.3f, 1)); c.AddPoint(new Vector2(1, 0));
        return new CurveTexture { Curve = c };
    }

    public static CurveTexture Shrink()
    {
        var c = new Curve(); c.AddPoint(new Vector2(0, 1)); c.AddPoint(new Vector2(1, 0));
        return new CurveTexture { Curve = c };
    }

    // The sunbloom looks up along +Z, a little tilted to the sky.
    private static readonly Vector3 Head = new(0, 1.05f, 0.06f);
    private static readonly Basis Tilt = new(Vector3.Right, -0.45f);

    public static ArrayMesh BloomStem()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var idx = new List<int>();
        void Strip(Vector3 a, Vector3 b, Vector3 side, float w0, float w1)
        {
            var k = v.Count; v.AddRange([a - side * w0, a + side * w0, b - side * w1, b + side * w1]); for (var i = 0; i < 4; i++) n.Add(Vector3.Up * 0.5f + side * 0.2f);
            idx.AddRange([k, k + 1, k + 2, k + 1, k + 3, k + 2]);
        }
        foreach (var s in new[] { Vector3.Right, Vector3.Back }) { Strip(Vector3.Zero, new Vector3(0, 0.6f, -0.02f), s, 0.020f, 0.016f); Strip(new Vector3(0, 0.6f, -0.02f), Head, s, 0.016f, 0.012f); }
        foreach (var (y, a) in new[] { (0.35f, 0.6f), (0.5f, 2.9f), (0.66f, 4.6f) })
        {
            var d = new Vector3(MathF.Cos(a), 0.35f, MathF.Sin(a)); var side = new Vector3(-MathF.Sin(a), 0, MathF.Cos(a)); var root = new Vector3(0, y, 0);
            Strip(root, root + d * 0.12f, side, 0.01f, 0.065f); Strip(root + d * 0.12f, root + d * 0.24f - Vector3.Up * 0.05f, side, 0.065f, 0.002f);
        }
        return Of(v.ToArray(), n.ToArray(), null, null, idx.ToArray());
    }

    public static ArrayMesh BloomPetals()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var idx = new List<int>();
        for (var row = 0; row < 2; row++)
            for (var i = 0; i < 11; i++)
            {
                var a = Mathf.Tau * (i + row * 0.5f) / 11; var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0); var s = new Vector3(-d.Y, d.X, 0); var r = row == 0 ? 0.235f : 0.195f; var lift = row * 0.018f;
                var k = v.Count;
                v.AddRange([Head + Tilt * (d * 0.06f + Vector3.Back * lift), Head + Tilt * (d * r * 0.62f - s * 0.036f + Vector3.Back * (lift + 0.03f)), Head + Tilt * (d * r * 0.62f + s * 0.036f + Vector3.Back * (lift + 0.03f)), Head + Tilt * (d * r + Vector3.Back * (lift + 0.012f))]);
                for (var q = 0; q < 4; q++) n.Add((Tilt * (Vector3.Back + d * 0.25f) + Vector3.Up * 0.25f * row).Normalized());
                idx.AddRange([k, k + 1, k + 2, k + 1, k + 3, k + 2]);
            }
        return Of(v.ToArray(), n.ToArray(), null, null, idx.ToArray());
    }

    public static ArrayMesh BloomHeart()
    {
        var v = new List<Vector3> { Head + Tilt * new Vector3(0, 0, 0.055f) }; var n = new List<Vector3> { Tilt * Vector3.Back }; var idx = new List<int>();
        for (var i = 0; i < 12; i++) { var d = new Vector3(MathF.Cos(Mathf.Tau * i / 12), MathF.Sin(Mathf.Tau * i / 12), 0); v.Add(Head + Tilt * (d * 0.085f + Vector3.Back * 0.02f)); n.Add(Tilt * (d + Vector3.Back).Normalized()); idx.AddRange([0, 1 + i, 1 + (i + 1) % 12]); }
        return Of(v.ToArray(), n.ToArray(), null, null, idx.ToArray());
    }

    /// <summary>A round head inside a ring of open leaves.</summary>
    public static ArrayMesh Cabbage()
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var idx = new List<int>();
        for (var i = 0; i <= 4; i++) for (var j = 0; j < 8; j++) { var a = Mathf.Pi * 0.55f * i / 4; var b = Mathf.Tau * j / 8; var d = new Vector3(MathF.Sin(a) * MathF.Cos(b), MathF.Cos(a), MathF.Sin(a) * MathF.Sin(b)); v.Add(d * 0.20f + Vector3.Up * 0.14f); n.Add(d); }
        for (var i = 0; i < 4; i++) for (var j = 0; j < 8; j++) { int a = i * 8 + j, b = i * 8 + (j + 1) % 8; idx.AddRange([a, b, a + 8, b, b + 8, a + 8]); }
        for (var j = 0; j < 7; j++) { var b = Mathf.Tau * j / 7; var d = new Vector3(MathF.Cos(b), 0, MathF.Sin(b)); var s = new Vector3(-d.Z, 0, d.X); var k = v.Count; v.AddRange([d * 0.10f + Vector3.Up * 0.04f, d * 0.30f + s * 0.16f + Vector3.Up * 0.16f, d * 0.30f - s * 0.16f + Vector3.Up * 0.16f, d * 0.42f + Vector3.Up * 0.20f]); for (var q = 0; q < 4; q++) n.Add((Vector3.Up + d * 0.6f).Normalized()); idx.AddRange([k, k + 1, k + 2, k + 1, k + 3, k + 2]); }
        return Of(v.ToArray(), n.ToArray(), null, null, idx.ToArray());
    }

    /// <summary>A crescent for a swing: an arc around the hand, UV.x along the swing and UV.y out to the tip.</summary>
    public static ArrayMesh Crescent(float inner, float outer, float degrees)
    {
        const int steps = 28; var v = new Vector3[(steps + 1) * 2]; var uv = new Vector2[v.Length]; var idx = new int[steps * 6];
        for (var i = 0; i <= steps; i++)
        {
            var t = i / (float)steps; var a = Mathf.DegToRad((t - 0.5f) * degrees); var d = new Vector3(MathF.Sin(a), 0, MathF.Cos(a));
            v[i * 2] = d * inner; v[i * 2 + 1] = d * outer; uv[i * 2] = new Vector2(t, 0); uv[i * 2 + 1] = new Vector2(t, 1);
        }
        for (var i = 0; i < steps; i++) { var k = i * 2; var q = i * 6; idx[q] = k; idx[q + 1] = k + 1; idx[q + 2] = k + 2; idx[q + 3] = k + 1; idx[q + 4] = k + 3; idx[q + 5] = k + 2; }
        return Of(v, null, null, uv, idx);
    }
}
