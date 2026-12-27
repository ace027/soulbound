using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.StandIns;

/// <summary>Flat ground, a sun with four shadow slices, spell lights and a plain tone curve. Shows the whole pass order.</summary>
[EnginePart(PartSlot.Renderer)]
public sealed class StandInRenderer : IRenderer
{
    private const int ShadowSize = 2048;
    private static readonly float[] Ends = [8, 22, 55, 120];

    private GpuTexture _color = null!, _resolved = null!, _depth = null!, _shadows = null!;
    private GpuPipeline _ground = null!, _tone = null!;
    private GpuTexture _details = null!;
    private IGpu _gpu = null!;

    public void Load(ILoadContext load)
    {
        _gpu = load.Gpu;
        _details = load.Details;
        int w = load.PictureWidth, h = load.PictureHeight;
        _color = _gpu.CreateTexture(new TextureDesc("scene color", w, h, StepFormats.SceneColor, TextureUse.ColorTarget) { Samples = _gpu.SceneSamples });
        _depth = _gpu.CreateTexture(new TextureDesc("scene depth", w, h, StepFormats.Depth, TextureUse.DepthTarget) { Samples = _gpu.SceneSamples });
        _resolved = _gpu.CreateTexture(new TextureDesc("scene resolved", w, h, StepFormats.SceneColor, TextureUse.ColorTarget | TextureUse.Sample));
        _shadows = _gpu.CreateTexture(new TextureDesc("shadow slices", ShadowSize, ShadowSize, StepFormats.Depth, TextureUse.DepthTarget | TextureUse.Sample) { Layers = StepFormats.Cascades });
        _ground = _gpu.CreatePipeline(new PipelineDesc("ground", DrawStep.Solid, load.Shader("ground.vert")) { Fragment = load.Shader("ground.frag") });
        _tone = _gpu.CreatePipeline(new PipelineDesc("tone", DrawStep.Overlay, load.Shader("fullscreen.vert")) { Fragment = load.Shader("tone.frag") });
    }

    public void Prepare(FrameView frame, ref FrameConstants c, ref LightConstants lights)
    {
        c.SunDirection = Vector3.Normalize(new Vector3(0.38f, 0.74f, 0.55f));
        c.SunColor = Colors.Linear(new Vector3(1, 0.95f, 0.85f)) * 1.1f;
        c.SkyLight = new Vector3(0.30f, 0.38f, 0.50f);
        c.GroundLight = new Vector3(0.14f, 0.13f, 0.11f);
        c.FogColor = new Vector3(0.45f, 0.58f, 0.75f);
        c.FogDensity = 0.0015f;
        c.CascadeEnds = new Vector4(Ends[0], Ends[1], Ends[2], Ends[3]);
        float from = frame.Camera.Near, aspect = c.Picture.X / c.Picture.Y;
        for (int i = 0; i < Ends.Length; i++)
        {
            c.ShadowViewProjection[i] = Slice(frame.Camera, aspect, c.CameraForward, c.SunDirection, from, Ends[i]);
            from = Ends[i];
        }
        if (!frame.Settings.Spells) return;
        foreach (var s in frame.Spells.Span)
            if (s.LightEnergy(frame.Time) is > 0 and var energy)
                lights.Add(new PointLight { Position = s.To + new Vector3(0, 1.2f, 0), Range = SpellEvent.LightRange, Color = Aspects.Color(s.Aspect) * energy });
    }

    /// <summary>A square seen from the sun around one stretch of the camera's view. It moves in whole texels, so shadow edges don't crawl.</summary>
    private static Matrix4x4 Slice(in CameraView camera, float aspect, Vector3 forward, Vector3 sun, float near, float far)
    {
        float tan = MathF.Tan(camera.FieldOfView * MathF.PI / 360), side = MathF.Sqrt(1 + aspect * aspect) * tan;
        float middle = MathF.Min(far, (near + far) / 2 * (1 + side * side));
        float radius = MathF.Ceiling(MathF.Sqrt((far - middle) * (far - middle) + far * far * side * side));
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, -sun, Vector3.UnitZ);
        var center = Vector3.Transform(camera.Position + forward * middle, view);
        float texel = 2 * radius / ShadowSize;
        center = new Vector3(MathF.Round(center.X / texel) * texel, MathF.Round(center.Y / texel) * texel, center.Z);
        return view * Matrix4x4.CreateTranslation(-center) * Projection.Orthographic(2 * radius, 2 * radius, -radius - 50, radius + 50);
    }

    public void Update(IUpdateContext update) { }
    public void Compute(IComputeContext compute) { }

    public void Render(IRenderContext r)
    {
        ref readonly var c = ref r.Constants;
        if (r.Frame.Settings.Shadows)
            for (int i = 0; i < StepFormats.Cascades; i++)
            {
                using var pass = r.Begin(new PassDesc($"Shadow {i + 1}") { Depth = _shadows, DepthLayer = i, KeepDepth = true });
                pass.BeginStep(DrawStep.Shadow, c.ShadowViewProjection[i], i + 1);
                pass.DrawFeatures();
            }

        var scene = new PassDesc("Scene")
        {
            Color = _color, ResolveTo = _resolved, Depth = _depth, ClearColor = new Vector4(c.FogColor, 1), ShadowMap = r.Frame.Settings.Shadows ? _shadows : null,
        };
        using (var pass = r.Begin(scene))
        {
            pass.BeginStep(DrawStep.Solid, c.ViewProjection);
            pass.SetPipeline(_ground);
            pass.BindTextures(Stage.Fragment, 1, new TextureBinding(_details, _gpu.Samplers.Surface));
            pass.Draw(6);
            pass.DrawFeatures();
            if (r.Frame.Settings.Outlines)
            {
                pass.BeginStep(DrawStep.Outline, c.ViewProjection);
                pass.DrawFeatures();
            }
            pass.BeginStep(DrawStep.SeeThrough, c.ViewProjection);
            pass.DrawFeatures();
        }

        using (var pass = r.Begin(new PassDesc("Tone and overlay") { Color = r.Picture, ClearColor = Vector4.UnitW }))
        {
            pass.BeginStep(DrawStep.Overlay, Matrix4x4.Identity);
            pass.SetPipeline(_tone);
            pass.BindTextures(Stage.Fragment, 1, new TextureBinding(_resolved, _gpu.Samplers.Point));
            pass.Draw(3);
            pass.DrawFeatures();
        }
    }

    public void Dispose() { }
}
