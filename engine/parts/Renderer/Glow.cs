using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Renderer;

/// <summary>
/// Light that spills around very bright things, as Godot's glow does by default. The picture is made smaller and
/// blurred four times, each half the size of the one before. The last three are laid over the picture.
/// </summary>
internal sealed class Glow
{
    private const int Sizes = 4;

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BlurConstants(Vector2 SourceTexel, float Threshold, float Pad);

    private readonly GpuTexture[] _across = new GpuTexture[Sizes], _done = new GpuTexture[Sizes];
    private GpuPipeline _shrink = null!, _down = null!;
    private GpuSampler _smooth;

    public void Load(ILoadContext load)
    {
        var gpu = load.Gpu;
        _smooth = gpu.Samplers.Smooth;
        for (int i = 0; i < Sizes; i++)
        {
            int w = Math.Max(1, load.PictureWidth >> (i + 1)), h = Math.Max(1, load.PictureHeight >> (i + 1));
            GpuTexture Make(string name) => gpu.CreateTexture(new TextureDesc($"glow {name} {i}", w, h, StepFormats.SceneColor, TextureUse.ColorTarget | TextureUse.Sample));
            _across[i] = Make("across");
            _done[i] = Make("done");
        }
        var formats = new PassFormats(StepFormats.SceneColor, null, SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1);
        var cover = load.Shader("cover.vert");
        _shrink = gpu.CreatePipeline(new PipelineDesc("glow across", DrawStep.Overlay, cover) { Fragment = load.Shader("glowacross.frag"), Formats = formats });
        _down = gpu.CreatePipeline(new PipelineDesc("glow down", DrawStep.Overlay, cover) { Fragment = load.Shader("glowdown.frag"), Formats = formats });
    }

    /// <summary>The three blurred pictures that <c>tone.frag</c> lays over the scene, largest first.</summary>
    public (TextureBinding, TextureBinding, TextureBinding) Results => (new(_done[1], _smooth), new(_done[2], _smooth), new(_done[3], _smooth));

    public void Render(IRenderContext r, GpuTexture scene)
    {
        for (int i = 0; i < Sizes; i++)
        {
            Blur(r, $"Glow {i + 1} across", _shrink, i == 0 ? scene : _done[i - 1], _across[i], 0);
            // Only light brighter than 1 may glow. That is decided once, after the first blur.
            Blur(r, $"Glow {i + 1} down", _down, _across[i], _done[i], i == 0 ? 1 : 0);
        }
    }

    private void Blur(IRenderContext r, string name, GpuPipeline pipeline, GpuTexture from, GpuTexture to, float threshold)
    {
        using var pass = r.Begin(new PassDesc(name) { Color = to, ClearColor = Vector4.Zero });
        pass.BeginStep(DrawStep.Overlay, Matrix4x4.Identity);
        pass.SetPipeline(pipeline);
        pass.BindTextures(Stage.Fragment, 1, new TextureBinding(from, _smooth));
        pass.SetConstants(Stage.Fragment, 2, new BlurConstants(new Vector2(1f / from.Desc.Width, 1f / from.Desc.Height), threshold, 0));
        pass.Draw(3);
    }
}
