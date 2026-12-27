using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Renderer;

namespace Soulbound.Engine.Renderer.Tests;

public class WorldTests
{
    private static readonly CameraView Camera = new(new(3, 13, -26), new(0, 0, 0));

    private static void Near(Vector3 expected, Vector3 actual, float by = 1e-4f) =>
        Assert.True(Vector3.Distance(expected, actual) < by, $"Expected {expected}, got {actual}");

    /// <summary>The numbers were printed by the Godot test's own Arena.</summary>
    [Fact]
    public void EverythingStandsWhereItStandsInGodot()
    {
        var f = new Field();
        Near(new(-59.648746f, 2.4f, -77.22883f), f.Trunks[0].Position);
        Near(new(74.139725f, 2.4f, 48.323963f), f.Trunks[^1].Position);
        Near(new(74.139725f, 6, 48.323963f), f.Crowns[^1].Position);
        Assert.Equal(1.2511246f, f.Crowns[^1].Scale, 1e-5f);
        Near(new(-35.893337f, 0, -92.35952f), f.Stones[0].Position);
        Near(new(-64.368965f, 0, 128.17075f), f.Stones[^1].Position);
        Assert.Equal(1.6143589f, f.Stones[^1].Cos * f.Stones[^1].Scale, 1e-5f);
        Assert.Equal(-0.9711132f, f.Stones[^1].Sin * f.Stones[^1].Scale, 1e-5f);
        var blade = f.Blades[^1];
        Near(new(86.28726f, 0, 80.24762f), new(blade.X, 0, blade.Y));
        Assert.Equal(-0.8256551f, blade.Z, 1e-5f);
        Assert.Equal(-0.33757228f, blade.W, 1e-5f);
    }

    [Fact]
    public void ShapesFaceOutwardsAndFitTheirRadius()
    {
        foreach (var s in new[] { Shape.Trunk(0.2f, 0.35f, 5, 10), Shape.Ball(2.2f, 4, 20, 10), Shape.Ball(1, 1.3f, 12, 6) })
        {
            int real = 0;
            for (int i = 0; i < s.Indices.Length; i += 3)
            {
                PropVertex a = s.Vertices[s.Indices[i]], b = s.Vertices[s.Indices[i + 1]], c = s.Vertices[s.Indices[i + 2]];
                var clockwise = -Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                if (clockwise.Length() < 1e-5f) continue; // The tips of a ball have triangles without an area.
                real++;
                Assert.True(Vector3.Dot(clockwise, a.Normal + b.Normal + c.Normal) > 0);
            }
            Assert.True(real > 0);
            Assert.All(s.Vertices, v => Assert.True(v.Position.Length() <= s.Radius + 1e-4f));
            Assert.All(s.Vertices, v => Assert.Equal(1, v.Normal.Length(), 1e-4f));
        }
    }

    private static FrameConstants Constants(in CameraView camera)
    {
        const float aspect = 16 / 9f;
        var view = Projection.View(camera);
        var c = new FrameConstants
        {
            ViewProjection = view * Projection.Perspective(camera, aspect), CameraPosition = camera.Position,
            CameraForward = Vector3.Normalize(camera.Target - camera.Position), Picture = new(1920, 1080, 1 / 1920f, 1 / 1080f),
        };
        Sun.Fill(Frame(camera), ref c);
        return c;
    }

    private static FrameView Frame(in CameraView camera, float time = 10, params SpellEvent[] spells) => new()
    {
        Time = time, Delta = 0, Camera = camera, Settings = new RenderSettings(), Characters = Array.Empty<CharacterState>(), Squads = Array.Empty<Vector3>(), Spells = spells,
    };

    [Fact]
    public void EachShadowSliceHoldsItsWholeStretchOfTheView()
    {
        var c = Constants(Camera);
        Matrix4x4.Invert(Projection.View(Camera), out var toWorld);
        float up = MathF.Tan(Camera.FieldOfView * MathF.PI / 360), from = Camera.Near;
        for (int i = 0; i < StepFormats.Cascades; i++)
        {
            float to = Sun.SliceEnds[i];
            foreach (float z in new[] { from, to })
                foreach (float x in new[] { -1f, 1 })
                    foreach (float y in new[] { -1f, 1 })
                    {
                        var corner = Vector3.Transform(new Vector3(x * up * 16 / 9 * z, y * up * z, -z), toWorld);
                        var p = Vector4.Transform(new Vector4(corner, 1), c.ShadowViewProjection[i]);
                        Assert.True(MathF.Abs(p.X) <= 1 && MathF.Abs(p.Y) <= 1 && p.Z is >= 0 and <= 1, $"Slice {i + 1} misses {corner}: {p}");
                    }
            from = to;
        }
    }

    [Fact]
    public void ShadowsDoNotCrawlWhenTheCameraMoves()
    {
        var before = Constants(Camera);
        var shift = new Vector3(0.37f, 0.05f, 0.81f);
        var after = Constants(Camera with { Position = Camera.Position + shift, Target = Camera.Target + shift });
        for (int i = 0; i < StepFormats.Cascades; i++)
        {
            // The same place must land on the same spot within a texel, whole texels further.
            var a = Vector4.Transform(new Vector4(1, 0, 2, 1), before.ShadowViewProjection[i]) * (Sun.ShadowSize / 2f);
            var b = Vector4.Transform(new Vector4(1, 0, 2, 1), after.ShadowViewProjection[i]) * (Sun.ShadowSize / 2f);
            Assert.Equal(MathF.Round(a.X - b.X), a.X - b.X, 0.02f);
            Assert.Equal(MathF.Round(a.Y - b.Y), a.Y - b.Y, 0.02f);
        }
    }

    private static SpellEvent Landed(int id, Vector3 to, float ago, float now = 10) => new(id, to, to, Aspect.Flame, false, now - ago - SpellEvent.BoltTime);

    private static List<PointLight> Lights(FrameView frame)
    {
        var lights = new LightConstants();
        Sun.AddSpellLights(frame, Constants(frame.Camera).ViewProjection, ref lights);
        return [.. Enumerable.Range(0, lights.Count).Select(i => lights.Lights[i])];
    }

    [Fact]
    public void ASpellLightsUpWhereItLandedAndFades()
    {
        var light = Assert.Single(Lights(Frame(Camera, 10, Landed(1, new(2, 0, 1), 0.25f), Landed(2, new(0, 0, 0), 0.6f), Landed(3, new(0, 0, 0), -0.1f))));
        Near(new(2, 1.2f, 1), light.Position);
        Assert.Equal(7, light.Range);
        Near(Aspects.Color(Aspect.Flame) * 2, light.Color, 1e-3f);
    }

    [Fact]
    public void LightsOutOfViewAreLeftOutAndTheNewestWin()
    {
        Assert.Empty(Lights(Frame(Camera, 10, Landed(1, Camera.Position + new Vector3(0, -13, -20), 0.1f))));
        // Just out of view, but its light still reaches in.
        Assert.Single(Lights(Frame(Camera, 10, Landed(1, new Vector3(Camera.Position.X, 0, Camera.Position.Z + 3), 0.1f))));

        var many = Enumerable.Range(0, 30).Select(i => Landed(i, new(i * 0.1f, 0, 0), 0.4f - i * 0.01f)).ToArray();
        var kept = Lights(Frame(Camera, 10, many));
        Assert.Equal(LightConstants.Max, kept.Count);
        Assert.Equal(0.6f, kept.Min(l => l.Position.X), 1e-4f);
    }

    [Fact]
    public void SpellLightsObeyTheSettings()
    {
        var c = Constants(Camera);
        var lights = new LightConstants();
        var f = new FrameView
        {
            Time = 10, Delta = 0, Camera = Camera, Settings = new RenderSettings { Spells = false }, Characters = Array.Empty<CharacterState>(),
            Squads = Array.Empty<Vector3>(), Spells = new[] { Landed(1, default, 0.1f) },
        };
        Sun.AddSpellLights(f, c.ViewProjection, ref lights);
        Assert.Equal(0, lights.Count);
    }

    [Fact]
    public void ThingsBetweenTheSunAndASliceStillCastShadows()
    {
        var c = Constants(Camera);
        Span<Vector4> planes = stackalloc Vector4[6];
        Culling.SlicePlanes(c.ShadowViewProjection[0], planes);
        var inside = Camera.Position + c.CameraForward * 6;
        Assert.True(Culling.Sees(planes, inside, 0.1f));
        Assert.True(Culling.Sees(planes, inside + Sun.Direction * 300, 0.1f));
        Assert.False(Culling.Sees(planes, inside + Vector3.Normalize(Vector3.Cross(Sun.Direction, Vector3.UnitY)) * 100, 0.1f));
    }
}
