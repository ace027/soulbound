using System.Numerics;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.Effects;

/// <summary>
/// Dust where something broke. The shared library places every puff, so both engines show the same clouds.
/// All puffs have one color, so the order they are drawn in hardly matters.
/// </summary>
internal sealed class Dust
{
    /// <summary>Matches Puff in dust.vert.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Puff { public Vector3 Position; public float Radius; public float Opacity; private readonly float _pad0, _pad1, _pad2; }

    private static readonly Vector3 Color = Colors.Linear(new Vector3(0.62f, 0.55f, 0.46f));
    private readonly GpuPipeline _dust;
    private GpuBuffer _puffs;
    private int _room = 1024, _count;

    public Dust(ILoadContext load)
    {
        _dust = load.Gpu.CreatePipeline(new PipelineDesc("dust", DrawStep.SeeThrough, load.Shader("dust.vert")) { Fragment = load.Shader("dust.frag"), Blend = Blend.Alpha });
        _puffs = Buffer(load.Gpu);
    }

    private GpuBuffer Buffer(IGpu gpu) => gpu.CreateBuffer("dust puffs", BufferUse.DrawRead, _room * Marshal.SizeOf<Puff>());

    public void Update(IUpdateContext u)
    {
        var clouds = u.Frame.World?.Dust ?? [];
        _count = clouds.Count * DustCloud.Puffs;
        if (_count == 0) return;
        if (_count > _room)
        {
            u.Gpu.Release(_puffs);
            _room = (int)BitOperations.RoundUpToPowerOf2((uint)_count);
            _puffs = Buffer(u.Gpu);
        }
        var to = u.Uploads.Write<Puff>(_puffs, _count);
        int n = 0;
        foreach (var (cloud, age) in clouds)
            for (int i = 0; i < DustCloud.Puffs; i++)
            {
                var (position, radius, opacity) = cloud.Puff(i, age);
                to[n++] = new Puff { Position = position, Radius = radius, Opacity = opacity };
            }
    }

    public void Draw(IDrawContext d)
    {
        if (_count == 0) return;
        d.SetPipeline(_dust);
        d.BindBuffers(Stage.Vertex, 0, _puffs);
        d.SetConstants(Stage.Fragment, 2, new Vector4(Color, 0));
        d.Draw(6, _count);
    }
}
