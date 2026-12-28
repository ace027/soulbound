using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// The finer look of Dawnwick's square, and of nothing else: deeper shade, distinct materials, dark contact with the ground and a calm lawn, all inside the game's one look (shaders/style.gdshaderinc).
/// Every setting is in the first block. Things look different by where they stand; people look the same everywhere.
/// </summary>
public sealed partial class SquareLook : Node3D
{
    // ---- the look ------------------------------------------------------------------
    // Tints multiply what is there, so they follow the hour and the weather. 1 changes nothing.

    /// <summary>Shade beside the light, and shade on faces turned right away from it.</summary>
    private static readonly Vector3 ShadeNear = new(1.12f, 1.02f, 1.00f), ShadeFar = new(0.82f, 0.84f, 1.02f);
    /// <summary>The warmth the sunny paving throws up under eaves and arches.</summary>
    private static readonly Vector3 Bounce = new(1.30f, 1.06f, 0.88f);
    /// <summary>Light along the outline of things such as the shrine: gold from the sun on one side, blue from the sky on the other.</summary>
    private static readonly Vector3 RimSun = new(1.00f, 0.72f, 0.40f), RimSky = new(0.05f, 0.13f, 0.32f);
    /// <summary>What a surface is multiplied by where something meets the ground.</summary>
    private static readonly Vector3 Contact = new(0.18f, 0.17f, 0.30f);
    /// <summary>The green the lawn is pulled toward, and how far.</summary>
    private static readonly Color Lawn = new("74a57d");
    private const float LawnCalm = 0.72f;

    // ---- where it is ----------------------------------------------------------------

    /// <summary>From the middle of the plaza on to the temple, and this far to each side. The shaders add the same fade.</summary>
    private const float Radius = 33, Fade = 9, North = 44, Texel = 0.125f;

    public static readonly bool Off = Array.IndexOf(OS.GetCmdlineUserArgs(), "--plain-square") >= 0;

    private static float Gap(Vector2 p) { var q = p - Land.Town; q.Y -= Mathf.Clamp(q.Y, 0, North); return q.Length(); }

    /// <summary>Call once everything in the town stands.</summary>
    public void Setup(World world, Node3D town, IEnumerable<Node3D> more)
    {
        if (Off) return;
        Set("square", new Vector4(Land.Town.X, Land.Town.Y, North, Radius));
        Set("square_shade_near", ShadeNear); Set("square_shade_far", ShadeFar); Set("square_bounce", Bounce); Set("square_contact_tint", Contact);
        Set("square_rim_sun", RimSun); Set("square_rim_sky", RimSky); var lawn = Lawn.SrgbToLinear(); Set("square_lawn", new Vector3(lawn.R, lawn.G, lawn.B)); Set("square_lawn_calm", LawnCalm);
        Set("square_contact", Touching(world, [.. Standing(town), .. more]));
    }

    private static void Set(string name, Variant value) => RenderingServer.GlobalShaderParameterSet(name, value);

    // ---- where things touch the ground -------------------------------------------------

    private static IEnumerable<Node3D> Standing(Node3D town) { foreach (var child in town.GetChildren()) if (child is Node3D n) yield return n; }

    /// <summary>
    /// A map of the square from above: how closed in each spot of the floor is by what stands on it, and how high the floor lies. Made once, from the models' own triangles.
    /// The steps and floors of the temple, the shrine and the fountain count as floor too.
    /// </summary>
    private static ImageTexture Touching(World world, List<Node3D> things)
    {
        const float half = Radius + Fade; int wide = (int)(half * 2 / Texel), deep = (int)((half * 2 + North) / Texel); var corner = Land.Town - new Vector2(half, half);
        var floor = new float[wide * deep]; var low = new float[wide * deep]; Array.Fill(low, 99f);
        Parallel.For(0, deep, j => { for (var i = 0; i < wide; i++) floor[j * wide + i] = world.Height(corner.X + (i + 0.5f) * Texel, corner.Y + (j + 0.5f) * Texel); });
        var sets = new List<(Vector3[] Faces, Transform3D At, bool Floor)>();
        foreach (var thing in things)
        {
            if (Gap(new Vector2(thing.Position.X, thing.Position.Z)) > half + 12) continue;
            var name = thing.SceneFilePath; var steps = name.EndsWith("temple.glb") || name.EndsWith("shrine.glb") || name.EndsWith("fountain.glb"); if (name.EndsWith("bunting.glb")) continue;
            foreach (var node in thing.FindChildren("*", "MeshInstance3D", true, false)) if (!node.Name.ToString().StartsWith("soul")) { var part = (MeshInstance3D)node; sets.Add((part.Mesh.GetFaces(), part.GlobalTransform, steps)); }
        }

        // Runs over every spot under a triangle and says how high the triangle is there.
        void Fill(Vector3 a, Vector3 b, Vector3 c, Action<int, float> each)
        {
            Vector2 P(Vector3 v) => (new Vector2(v.X, v.Z) - corner) / Texel - new Vector2(0.5f, 0.5f);
            Vector2 p = P(a), q = P(b), r = P(c); var area = (q - p).Cross(r - p);
            int x0 = Math.Max(0, Mathf.CeilToInt(Math.Min(p.X, Math.Min(q.X, r.X)) - 0.5f)), x1 = Math.Min(wide - 1, Mathf.FloorToInt(Math.Max(p.X, Math.Max(q.X, r.X)) + 0.5f)), y0 = Math.Max(0, Mathf.CeilToInt(Math.Min(p.Y, Math.Min(q.Y, r.Y)) - 0.5f)), y1 = Math.Min(deep - 1, Mathf.FloorToInt(Math.Max(p.Y, Math.Max(q.Y, r.Y)) + 0.5f));
            if (Math.Abs(area) < 0.02f)
            {
                // Seen from above, a wall is only a line: walk along it.
                var (s, e, hs, he) = p.DistanceSquaredTo(q) > p.DistanceSquaredTo(r) ? (p, q, a.Y, b.Y) : (p, r, a.Y, c.Y); if (q.DistanceSquaredTo(r) > s.DistanceSquaredTo(e)) (s, e, hs, he) = (q, r, b.Y, c.Y);
                var n = Mathf.CeilToInt(s.DistanceTo(e)) + 1; var under = Math.Min(a.Y, Math.Min(b.Y, c.Y));
                for (var i = 0; i <= n; i++) { var at = s.Lerp(e, i / (float)n).Round(); if (at.X >= 0 && at.Y >= 0 && at.X < wide && at.Y < deep) each((int)at.Y * wide + (int)at.X, under); }
                return;
            }
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    var o = new Vector2(x, y); float u = (q - o).Cross(r - o) / area, v = (r - o).Cross(p - o) / area, w = 1 - u - v; const float slack = -0.02f;
                    if (u >= slack && v >= slack && w >= slack) each(y * wide + x, u * a.Y + v * b.Y + w * c.Y);
                }
        }

        var ground = (float[])floor.Clone();
        foreach (var (faces, at, steps) in sets)
        {
            if (!steps) continue;
            for (var i = 0; i + 2 < faces.Length; i += 3)
            {
                Vector3 a = at * faces[i], b = at * faces[i + 1], c = at * faces[i + 2]; var n = (c - a).Cross(b - a); if (n.Y < 0.97f * n.Length() || n.Length() < 0.02f) continue;
                Fill(a, b, c, (k, h) => { if (h - ground[k] is > 0 and < 1.75f) floor[k] = Math.Max(floor[k], h); });
            }
        }
        foreach (var (faces, at, _) in sets)
            for (var i = 0; i + 2 < faces.Length; i += 3)
            {
                Vector3 a = at * faces[i], b = at * faces[i + 1], c = at * faces[i + 2];
                Fill(a, b, c, (k, h) => { var up = h - floor[k]; if (up > 0.04f) low[k] = Math.Min(low[k], up); });
            }

        // What hangs low closes the floor in more than what hangs high. Steps darken the tread below them.
        var over = new float[wide * deep]; for (var k = 0; k < over.Length; k++) over[k] = Mathf.Clamp(1.15f - low[k], 0, 1);
        var tight = Blur(over, wide, deep, 2); var loose = Blur(over, wide, deep, 6); var level = Blur(floor, wide, deep, 3);
        var pixels = new byte[wide * deep * 4];
        Parallel.For(0, over.Length, k =>
        {
            var shut = Mathf.SmoothStep(0f, 0.72f, Math.Max(tight[k] * 0.95f, loose[k] * 0.85f)); shut = 1 - (1 - shut) * (1 - Mathf.Clamp((level[k] - floor[k] - 0.02f) * 3.2f, 0, 0.6f));
            BitConverter.TryWriteBytes(pixels.AsSpan(k * 4), (Half)shut); BitConverter.TryWriteBytes(pixels.AsSpan(k * 4 + 2), (Half)floor[k]);
        });
        return ImageTexture.CreateFromImage(Image.CreateFromData(wide, deep, false, Image.Format.Rgh, pixels));
    }

    /// <summary>Three passes of a box each way, which is as good as a soft round brush.</summary>
    private static float[] Blur(float[] from, int wide, int deep, int reach)
    {
        var a = (float[])from.Clone(); var b = new float[a.Length]; var share = 1f / (reach * 2 + 1);
        for (var pass = 0; pass < 3; pass++)
        {
            Parallel.For(0, deep, j => { var sum = 0f; var row = j * wide; for (var i = -reach; i <= reach; i++) sum += a[row + Math.Clamp(i, 0, wide - 1)]; for (var i = 0; i < wide; i++) { b[row + i] = sum * share; sum += a[row + Math.Min(i + reach + 1, wide - 1)] - a[row + Math.Max(i - reach, 0)]; } });
            Parallel.For(0, wide, i => { var sum = 0f; for (var j = -reach; j <= reach; j++) sum += b[Math.Clamp(j, 0, deep - 1) * wide + i]; for (var j = 0; j < deep; j++) { a[j * wide + i] = sum * share; sum += b[Math.Min(j + reach + 1, deep - 1) * wide + i] - b[Math.Max(j - reach, 0) * wide + i]; } });
        }
        return a;
    }
}
