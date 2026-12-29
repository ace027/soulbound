using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// The finer look of Dawnwick's square, and of nothing else: tinted shade, rim light on characters, distinct materials, dark contact with the ground, air in the distance, a calm lawn and one color grade.
/// Every setting is in the first block. Things look different by where they stand; the air and the grade come and go with the eye.
/// </summary>
public sealed partial class SquareLook : Node3D
{
    // ---- the look ------------------------------------------------------------------
    // Tints multiply what is there, so they follow the hour and the weather. 1 changes nothing.

    /// <summary>Shade beside the light, and shade on faces turned right away from it.</summary>
    private static readonly Vector3 ShadeNear = new(1.24f, 0.98f, 1.04f), ShadeFar = new(0.86f, 0.80f, 1.10f);
    /// <summary>The thin line where light turns into shade, and the warmth the sunny paving throws up under eaves and arches.</summary>
    private static readonly Vector3 Edge = new(1.06f, 0.86f, 0.74f), Bounce = new(1.30f, 1.06f, 0.88f);
    /// <summary>Light along a character's outline: from the sun on one side, from the sky on the other.</summary>
    private static readonly Vector3 RimSun = new(1.00f, 0.64f, 0.30f), RimSky = new(0.05f, 0.13f, 0.32f);
    /// <summary>What a surface is multiplied by where something meets the ground.</summary>
    private static readonly Vector3 Contact = new(0.24f, 0.15f, 0.22f);
    /// <summary>The green the lawn is pulled toward, and how far.</summary>
    private static readonly Color Lawn = new("86a45c");
    private const float LawnCalm = 0.72f;
    /// <summary>Air in the distance: metres that stay clear, how fast it thickens after that, and the most it ever covers.</summary>
    private const float AirStart = 62, AirThickness = 0.0050f, AirMost = 0.68f;
    /// <summary>The same outside the square, only with the soul light look: blue by day, deep blue at night.</summary>
    private const float WideStart = 80, WideThickness = 0.0034f, WideMost = 0.50f, WideMostNight = 0.36f;
    private static readonly Color WideDay = new(0.30f, 0.62f, 0.98f), WideNight = new(0.05f, 0.08f, 0.24f);

    /// <summary>Whether the soul light look is on: brighter shade, blue distance, cleaner clouds and greener woods. It is on trial, so it is off unless the game is started with "--soul-light".</summary>
    public static bool Wide { get => _wide; set { _wide = value; Set("soul_look", value ? 1f : 0f); } }
    private static bool _wide;

    /// <summary>The grade. Colors are as seen on screen, from 0 to 1.</summary>
    private static Vector3 Grade(Vector3 c)
    {
        var light = c.X * 0.30f + c.Y * 0.59f + c.Z * 0.11f;
        var strong = Math.Max(c.X, Math.Max(c.Y, c.Z)) - Math.Min(c.X, Math.Min(c.Y, c.Z));
        c = new Vector3(light, light, light).Lerp(c, 1.02f - 0.20f * strong * strong);                                  // the loudest colors give way
        c += new Vector3(0.020f, 0.004f, 0.034f) * MathF.Pow(1 - light, 3);                                             // violet in the darks
        c *= new Vector3(1, 1, 1).Lerp(new Vector3(1.026f, 1.004f, 0.970f), Mathf.SmoothStep(0.35f, 0.95f, light));     // cream in the lights
        Vector3 Curve(Vector3 v) => v * v * (new Vector3(3, 3, 3) - 2 * v);
        var held = c.Clamp(Vector3.Zero, Vector3.One); return held.Lerp(Curve(held), 0.14f);                            // a little more depth
    }

    // ---- where it is ----------------------------------------------------------------

    /// <summary>From the middle of the plaza on to the temple, and this far to each side. The shaders add the same fade.</summary>
    private const float Radius = 33, Fade = 9, North = 44, Texel = 0.125f;
    /// <summary>The eye is inside up to here, and quite out of it this much farther on.</summary>
    private const float EyeRadius = 27, EyeFade = 14;

    public static readonly bool Off = Array.IndexOf(OS.GetCmdlineUserArgs(), "--plain-square") >= 0;
    private ShaderMaterial _air = null!;
    private MeshInstance3D _sheet = null!;
    private ImageTexture3D? _grade;
    private float _shown = -1;

    private static float Gap(Vector2 p) { var q = p - Land.Town; q.Y -= Mathf.Clamp(q.Y, 0, North); return q.Length(); }

    /// <summary>Call once everything in the town stands.</summary>
    public void Setup(World world, Node3D town, IEnumerable<Node3D> more)
    {
        if (Off) return;
        Set("square", new Vector4(Land.Town.X, Land.Town.Y, North, Radius));
        Set("square_shade_near", ShadeNear); Set("square_shade_far", ShadeFar); Set("square_edge", Edge); Set("square_bounce", Bounce); Set("square_contact_tint", Contact);
        Set("square_rim_sun", RimSun); Set("square_rim_sky", RimSky); var lawn = Lawn.SrgbToLinear(); Set("square_lawn", new Vector3(lawn.R, lawn.G, lawn.B)); Set("square_lawn_calm", LawnCalm);
        Set("square_contact", _touching ??= Touching(world, [.. Standing(town), .. more]));   // the town is the same in every world, and this takes a second
        _air = Look.Of("haze", ("start", AirStart), ("thickness", AirThickness), ("most", AirMost)); _air.RenderPriority = -100;
        AddChild(_sheet = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _air, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f), IgnoreOcclusionCulling = true, Visible = false });
    }

    private static Texture2D? _touching;
    private static void Set(string name, Variant value) => RenderingServer.GlobalShaderParameterSet(Names.Of(name), value);

    /// <summary>The air and the grade for an eye at this place. The colors of the air are the sky's own.</summary>
    public void Show(Vector3 eye, Godot.Environment view, Color high, Color low, float night, Color daylight, float overcast)
    {
        if (Off) return;
        var share = eye.Y < -20 ? 0 : 1 - Mathf.SmoothStep(EyeRadius, EyeRadius + EyeFade, Gap(new Vector2(eye.X, eye.Z)));
        _sheet.Visible = share > 0.004f || Wide && eye.Y > -20;
        if (_sheet.Visible)
        {
            var blue = WideDay.Lerp(WideNight, night) * Colors.White.Lerp(daylight, 0.7f); blue = blue.Lerp(low, 0.8f * overcast); var own = Wide ? share : 1;   // how much of the air is the square's own
            _air.SetShaderParameter(Names.Of("amount"), Wide ? 1 : share);
            _air.SetShaderParameter(Names.Of("near_air"), Of(blue.Lerp(low, 0.10f).Lerp(high, own))); _air.SetShaderParameter(Names.Of("far_air"), Of(blue.Lerp(low, 0.55f).Lerp(low, own)));
            _air.SetShaderParameter(Names.Of("start"), Mathf.Lerp(WideStart, AirStart, own)); _air.SetShaderParameter(Names.Of("thickness"), Mathf.Lerp(WideThickness, AirThickness, own)); _air.SetShaderParameter(Names.Of("most"), Mathf.Lerp(Mathf.Lerp(WideMost, WideMostNight, night), AirMost, own));
        }
        var step = MathF.Round(share * 48) / 48; if (step == _shown) return;
        _shown = step; if (step <= 0) { view.AdjustmentColorCorrection = null; return; }
        var table = Table(step); if (_grade is null) { _grade = new ImageTexture3D(); _grade.Create(Image.Format.Rgbah, Side, Side, Side, false, table); } else _grade.Update(table);
        view.AdjustmentColorCorrection = _grade;
    }

    private static Vector3 Of(Color c) => new(c.R, c.G, c.B);

    private const int Side = 17;

    /// <summary>The grade as a cube of colors, part of the way from no change.</summary>
    private static Godot.Collections.Array<Image> Table(float share)
    {
        var all = new Godot.Collections.Array<Image>();
        for (var b = 0; b < Side; b++)
        {
            var bytes = new byte[Side * Side * 8]; var k = 0;
            for (var g = 0; g < Side; g++)
                for (var r = 0; r < Side; r++)
                {
                    var c = new Vector3(r, g, b) / (Side - 1); c = c.Lerp(Grade(c), share);
                    foreach (var v in new[] { c.X, c.Y, c.Z, 1 }) { BitConverter.TryWriteBytes(bytes.AsSpan(k), (Half)v); k += 2; }
                }
            all.Add(Image.CreateFromData(Side, Side, false, Image.Format.Rgbah, bytes));
        }
        return all;
    }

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
