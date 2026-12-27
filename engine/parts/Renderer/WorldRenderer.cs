using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Renderer;

/// <summary>The battlefield of the Godot test: sun and shadows, scenery, spell lights, glow and the tone curve.</summary>
[EnginePart(PartSlot.Renderer)]
public sealed class WorldRenderer : IRenderer, IShowsWorld
{
    private readonly Scenery _scenery = new();
    private readonly Glow _glow = new();
    private GpuTexture _color = null!, _resolved = null!, _depth = null!, _shadows = null!;
    private GpuPipeline _tone = null!;
    private GpuSampler _point;

    public void Load(ILoadContext load)
    {
        var gpu = load.Gpu;
        int w = load.PictureWidth, h = load.PictureHeight;
        _point = gpu.Samplers.Point;
        _color = gpu.CreateTexture(new TextureDesc("scene color", w, h, StepFormats.SceneColor, TextureUse.ColorTarget) { Samples = gpu.SceneSamples });
        _depth = gpu.CreateTexture(new TextureDesc("scene depth", w, h, StepFormats.Depth, TextureUse.DepthTarget) { Samples = gpu.SceneSamples });
        _resolved = gpu.CreateTexture(new TextureDesc("scene resolved", w, h, StepFormats.SceneColor, TextureUse.ColorTarget | TextureUse.Sample));
        _shadows = gpu.CreateTexture(new TextureDesc("shadow slices", Sun.ShadowSize, Sun.ShadowSize, StepFormats.Depth, TextureUse.DepthTarget | TextureUse.Sample) { Layers = StepFormats.Cascades });
        _tone = gpu.CreatePipeline(new PipelineDesc("tone", DrawStep.Overlay, load.Shader("cover.vert")) { Fragment = load.Shader("tone.frag") });
        _scenery.Load(load);
        _glow.Load(load);
    }

    public void Prepare(FrameView frame, ref FrameConstants constants, ref LightConstants lights)
    {
        Sun.Fill(frame, ref constants);
        Sun.AddSpellLights(frame, constants.ViewProjection, ref lights);
    }

    public void Update(IUpdateContext update) => _scenery.Update(update);

    public void Compute(IComputeContext compute) => _scenery.Compute(compute);

    public void Show(ShownWorld shown, IReadback read) => _scenery.Show(shown, read);

    public void Render(IRenderContext r)
    {
        ref readonly var c = ref r.Constants;
        var settings = r.Frame.Settings;
        if (settings.Shadows)
            for (int i = 0; i < StepFormats.Cascades; i++)
            {
                using var pass = r.Begin(new PassDesc($"Shadow {i + 1}") { Depth = _shadows, DepthLayer = i, KeepDepth = true });
                pass.BeginStep(DrawStep.Shadow, c.ShadowViewProjection[i], i + 1);
                pass.DrawFeatures();
                _scenery.DrawShadows(pass);
            }

        // The fog hides Godot's sky completely, so the sky is the color of the air.
        var scene = new PassDesc("Scene")
        {
            Color = _color, ResolveTo = _resolved, Depth = _depth, ClearColor = new Vector4(c.FogColor, 1), ShadowMap = settings.Shadows ? _shadows : null,
        };
        using (var pass = r.Begin(scene))
        {
            // Characters go first: they hide much of the field behind them.
            pass.BeginStep(DrawStep.Solid, c.ViewProjection);
            pass.DrawFeatures();
            _scenery.DrawSolid(pass);
            if (settings.Outlines)
            {
                pass.BeginStep(DrawStep.Outline, c.ViewProjection);
                pass.DrawFeatures();
            }
            pass.BeginStep(DrawStep.SeeThrough, c.ViewProjection);
            pass.DrawFeatures();
        }

        _glow.Render(r, _resolved);

        using (var pass = r.Begin(new PassDesc("Tone and overlay") { Color = r.Picture, ClearColor = Vector4.UnitW }))
        {
            var (large, medium, small) = _glow.Results;
            pass.BeginStep(DrawStep.Overlay, Matrix4x4.Identity);
            pass.SetPipeline(_tone);
            pass.BindTextures(Stage.Fragment, 1, new TextureBinding(_resolved, _point), large, medium, small);
            pass.Draw(3);
            pass.DrawFeatures();
        }
    }

    public void Dispose() { }
}
