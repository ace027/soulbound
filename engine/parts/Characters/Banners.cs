using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters;

/// <summary>A pole and a cloth in the team's color for every squad, the same sizes as in the Godot test.</summary>
internal sealed class Banners
{
    /// <summary>Matches Banner in banner.vert.hlsl.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Banner { public Vector3 Position; private readonly float _pad0; public Vector3 Color; private readonly float _pad1; }

    /// <summary>W is 1 on the cloth, which takes the team's color.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private record struct Point(Vector4 Position, Vector3 Normal);

    private readonly GpuBuffer _vertices, _indices, _banners;
    private readonly GpuPipeline _shadow, _solid;
    private readonly Vector3[] _colors;
    private readonly int _indexCount;

    public Banners(ILoadContext load)
    {
        // The team's color is what its soldiers wear last: their gear, not their skin.
        _colors = [.. load.Scene.Squads.Select(s => load.Scene.Characters.FirstOrDefault(c => c.Kind == CharacterKind.Soldier && c.Team == s.Team)?.PartColors[^1] ?? Vector3.One)];
        var (points, indices) = Shape();
        _indexCount = indices.Length;
        _vertices = load.Gpu.CreateBuffer("banner vertices", BufferUse.Vertex, points.Length * Marshal.SizeOf<Point>());
        _indices = load.Gpu.CreateBuffer("banner indices", BufferUse.Index, indices.Length * sizeof(uint));
        _banners = load.Gpu.CreateBuffer("banners", BufferUse.DrawRead, Math.Max(1, _colors.Length) * Marshal.SizeOf<Banner>());
        load.Uploads.Write<Point>(_vertices, points);
        load.Uploads.Write<uint>(_indices, indices);

        var layout = new VertexBufferDesc(Marshal.SizeOf<Point>(), false,
            new(0, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4, 0), new(1, SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3, 16));
        _shadow = load.Gpu.CreatePipeline(new PipelineDesc("banner shadow", DrawStep.Shadow, load.Shader("banner.vert")) { VertexBuffers = [layout] });
        _solid = load.Gpu.CreatePipeline(new PipelineDesc("banner", DrawStep.Solid, load.Shader("banner.vert")) { Fragment = load.Shader("flat.frag"), VertexBuffers = [layout] });
    }

    private static (Point[], uint[]) Shape()
    {
        const int sides = 8;
        const float radius = 0.03f, height = 3.4f;
        var points = new List<Point>();
        var indices = new List<uint>();
        for (int i = 0; i <= sides; i++)
        {
            var (sin, cos) = MathF.SinCos(i * MathF.Tau / sides);
            foreach (float y in new[] { 0, height }) points.Add(new(new(cos * radius, y, sin * radius, 0), new(cos, 0, sin)));
            if (i == sides) break;
            uint a = (uint)i * 2;
            indices.AddRange([a, a + 2, a + 1, a + 1, a + 2, a + 3]);
        }
        uint top = (uint)points.Count;
        points.Add(new(new(0, height, 0, 0), Vector3.UnitY));
        for (int i = 0; i <= sides; i++) points.Add(points[i * 2 + 1] with { Normal = Vector3.UnitY });
        for (uint i = 1; i <= sides; i++) indices.AddRange([top, top + i, top + i + 1]);

        // Two sides, each lit from its own direction.
        foreach (int face in new[] { 1, -1 })
        {
            uint first = (uint)points.Count;
            foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                points.Add(new(new(0.48f + 0.45f * x, 2.8f + 0.6f * y, 0, 1), new(0, 0, face)));
            indices.AddRange(face > 0 ? [first, first + 1, first + 2, first, first + 2, first + 3] : [first, first + 2, first + 1, first, first + 3, first + 2]);
        }
        return ([.. points], FrontFacesClockwise(points, indices));
    }

    /// <summary>Turns every triangle so that its front is where its normals point.</summary>
    private static uint[] FrontFacesClockwise(List<Point> points, List<uint> indices)
    {
        Vector3 At(int i) => points[(int)indices[i]].Position.AsVector3();
        for (int i = 0; i < indices.Count; i += 3)
            if (Vector3.Dot(Vector3.Cross(At(i + 1) - At(i), At(i + 2) - At(i)), points[(int)indices[i]].Normal) > 0)
                (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
        return [.. indices];
    }

    public void Update(IUpdateContext u)
    {
        var places = u.Frame.Squads.Span;
        var to = u.Uploads.Write<Banner>(_banners, places.Length);
        for (int i = 0; i < places.Length; i++) to[i] = new Banner { Position = places[i], Color = _colors[i] };
    }

    public void Draw(IDrawContext d)
    {
        var pipeline = d.Step switch { DrawStep.Shadow => _shadow, DrawStep.Solid => _solid, _ => null };
        if (pipeline == null) return;
        d.SetPipeline(pipeline);
        d.BindVertexBuffers(0, _vertices);
        d.BindIndexBuffer(_indices);
        d.BindBuffers(Stage.Vertex, 0, _banners);
        d.DrawIndexed(_indexCount, _colors.Length);
    }
}
