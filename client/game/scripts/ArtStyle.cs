using System;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// Soulbound's look over the finished picture: one color grade and the blue of distance, the same everywhere in the world.
/// The rest of the look, "Stars in the shade", is in shaders/style.gdshaderinc. art/STYLE.md is the guide.
/// </summary>
public static class ArtStyle
{
    /// <summary>The grade. Colors are as seen on screen, from 0 to 1: indigo in the darks, a little warmth in the lights, slightly more depth and color.</summary>
    private static Vector3 Grade(Vector3 c)
    {
        float Light(Vector3 v) => v.Dot(new Vector3(0.30f, 0.55f, 0.15f));
        var light = Light(c);
        c *= new Vector3(0.90f, 0.92f, 1.12f).Lerp(new Vector3(1.05f, 1.01f, 0.94f), Mathf.SmoothStep(0.15f, 0.75f, light));
        c = c.Clamp(Vector3.Zero, Vector3.One); c = c.Lerp(c * c * (new Vector3(3, 3, 3) - 2 * c), 0.20f);
        return new Vector3(light, light, light).Lerp(c, 1.06f).Clamp(Vector3.Zero, Vector3.One);
    }

    private const int Side = 33;
    private static ImageTexture3D? _grade;

    /// <summary>The grade as a cube of colors, for an environment's color correction.</summary>
    public static Texture Grade()
    {
        if (_grade is not null) return _grade;
        var all = new Godot.Collections.Array<Image>();
        for (var b = 0; b < Side; b++)
        {
            var bytes = new byte[Side * Side * 8]; var k = 0;
            for (var g = 0; g < Side; g++)
                for (var r = 0; r < Side; r++)
                {
                    var c = Grade(new Vector3(r, g, b) / (Side - 1));
                    foreach (var v in new[] { c.X, c.Y, c.Z, 1 }) { BitConverter.TryWriteBytes(bytes.AsSpan(k), (Half)v); k += 2; }
                }
            all.Add(Image.CreateFromData(Side, Side, false, Image.Format.Rgbah, bytes));
        }
        _grade = new ImageTexture3D(); _grade.Create(Image.Format.Rgbah, Side, Side, Side, false, all); return _grade;
    }

    /// <summary>A sheet over the whole picture that turns far things blue.</summary>
    public static MeshInstance3D Distance()
    {
        var air = Look.Of("haze"); air.RenderPriority = -100;   // under everything see-through, such as water and the Slime
        return new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = air, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f), IgnoreOcclusionCulling = true };
    }
}
