using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Renderer;

/// <summary>Sun, sky light, air and shadow slices, with the numbers of the Godot test.</summary>
public static class Sun
{
    public const int ShadowSize = 2048;
    /// <summary>Godot's default split of the test's 120 m: a tenth, a fifth, a half, all.</summary>
    public static readonly Vector4 SliceEnds = new(12, 24, 60, 120);

    /// <summary>Turned 48 degrees down and 35 degrees round, as in the test.</summary>
    public static readonly Vector3 Direction = new(0.38379753f, 0.74314487f, 0.54811966f);
    public static readonly Vector3 Color = Colors.Linear(new Vector3(1, 0.95f, 0.85f)) * 1.1f;
    /// <summary>
    /// Godot fogs the sky completely, so the sky, the fog and the light from the sky all have this one color.
    /// Measured in Godot 4.8: shaded surfaces get exactly this, whichever way they face.
    /// </summary>
    public static readonly Vector3 Air = Colors.Linear(new Vector3(0.518f, 0.553f, 0.608f));

    /// <summary>Metres above the landing point. The burst itself, drawn by Effects, starts lower.</summary>
    public const float SpellLightHeight = 1.2f;

    public static void Fill(FrameView frame, ref FrameConstants c)
    {
        c.SunDirection = Direction;
        c.SunColor = Color;
        c.SkyLight = c.GroundLight = c.FogColor = Air;
        c.FogDensity = 0.0015f;
        c.CascadeEnds = SliceEnds;
        float from = frame.Camera.Near, aspect = c.Picture.X / c.Picture.Y;
        for (int i = 0; i < StepFormats.Cascades; i++)
        {
            c.ShadowViewProjection[i] = Slice(frame.Camera, aspect, c.CameraForward, from, SliceEnds[i]);
            from = SliceEnds[i];
        }
    }

    /// <summary>
    /// A square seen from the sun around one stretch of the camera's view. Its size depends only on the
    /// distances, and it moves in whole texels, so shadow edges don't crawl when the camera moves.
    /// </summary>
    public static Matrix4x4 Slice(in CameraView camera, float aspect, Vector3 forward, float near, float far)
    {
        float tan = MathF.Tan(camera.FieldOfView * MathF.PI / 360), side = MathF.Sqrt(1 + aspect * aspect) * tan;
        // The ball that touches the near and the far corners, or only the far ones when they are wider apart.
        float middle = MathF.Min(far, (near + far) / 2 * (1 + side * side));
        float radius = MathF.Ceiling(MathF.Sqrt((far - middle) * (far - middle) + far * far * side * side));
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, -Direction, Vector3.UnitZ);
        var center = Vector3.Transform(camera.Position + forward * middle, view);
        float texel = 2 * radius / ShadowSize;
        center = new Vector3(MathF.Round(center.X / texel) * texel, MathF.Round(center.Y / texel) * texel, center.Z);
        return view * Matrix4x4.CreateTranslation(-center) * Projection.Orthographic(2 * radius, 2 * radius, -radius - 50, radius + 50);
    }

    /// <summary>
    /// The flash where each spell lands. Lights that can't reach anything in view are left out.
    /// If there are still too many, the newest win, as in the test.
    /// </summary>
    public static void AddSpellLights(FrameView frame, in Matrix4x4 viewProjection, ref LightConstants lights)
    {
        if (!frame.Settings.Spells) return;
        Span<Vector4> view = stackalloc Vector4[6];
        Projection.Planes(viewProjection, view);
        var spells = frame.Spells.Span;
        for (int i = spells.Length - 1; i >= 0; i--)
        {
            float energy = spells[i].LightEnergy(frame.Time);
            var at = spells[i].To + new Vector3(0, SpellLightHeight, 0);
            if (energy > 0 && Culling.Sees(view, at, SpellEvent.LightRange))
                lights.Add(new PointLight { Position = at, Range = SpellEvent.LightRange, Color = Aspects.Color(spells[i].Aspect) * energy });
        }
    }
}
