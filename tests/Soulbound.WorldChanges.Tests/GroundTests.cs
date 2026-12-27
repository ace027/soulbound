using System.Numerics;
using Soulbound.WorldChanges;

namespace Soulbound.WorldChanges.Tests;

public class GroundTests
{
    private const int M = Ground.Metre;

    private static GroundChange Ball(GroundKind kind, float x, float y, float z, float radius) =>
        new(kind, (int)(x * M), (int)(y * M), (int)(z * M), (int)(x * M), (int)(y * M), (int)(z * M), (int)(radius * M));

    private static (List<GroundVertex> Vertices, List<int> Indices) Mesh(Ground ground, IEnumerable<ChunkKey> chunks)
    {
        var mesher = new GroundMesher();
        var samples = new sbyte[GroundMesher.CopySize];
        var (vertices, indices) = (new List<GroundVertex>(), new List<int>());
        foreach (var key in chunks)
        {
            ground.CopySamples(key, samples);
            mesher.Build(key, samples);
            indices.AddRange(mesher.Indices.Select(i => i + vertices.Count));
            vertices.AddRange(mesher.Vertices);
        }
        return (vertices, indices);
    }

    private static IEnumerable<ChunkKey> Around(int reach) =>
        from y in Enumerable.Range(-1, 2) from z in Enumerable.Range(-reach, 2 * reach) from x in Enumerable.Range(-reach, 2 * reach) select new ChunkKey(x, y, z);

    [Fact]
    public void UntouchedGroundIsAFlatPlaneFacingUp()
    {
        var (vertices, indices) = Mesh(new Ground(), Around(1));
        Assert.All(vertices, v => Assert.Equal(0, v.Position.Y));
        Assert.All(vertices, v => Assert.Equal(Vector3.UnitY, v.Normal));
        Assert.Equal(4 * 16 * 16 * 2, indices.Count / 3);
        CheckWinding(vertices, indices);
    }

    [Theory]
    [InlineData(GroundKind.Crater, 0.5f, -2f, -1f)]
    [InlineData(GroundKind.Mound, -1f, 0.7f, 1.5f)]
    public void CratersSinkAndMoundsRise(GroundKind kind, float height, float low, float high)
    {
        var ground = new Ground();
        ground.Apply(Ball(kind, 3, height, 3, 2.2f));
        Assert.InRange(ground.StandHeight(3, 3), low, high);
        Assert.Equal(0, ground.StandHeight(8, 3));
        Assert.False(ground.HasGrass(3, 3));
        Assert.True(ground.HasGrass(8, 3));
    }

    [Fact]
    public void ATunnelLeavesTheGroundAboveUntilItCollapses()
    {
        var ground = new Ground();
        var tunnel = new GroundChange(GroundKind.Dig, -4 * M, -15 * M / 4, 0, 4 * M, -15 * M / 4, 0, 3 * M / 2);
        ground.Apply(tunnel);
        Assert.True(ground.Sample(0, -8, 0) < 0, "The tunnel should be hollow.");
        Assert.Equal(0, ground.StandHeight(0, 0));
        ground.Apply(tunnel with { Kind = GroundKind.Collapse });
        Assert.True(ground.Sample(0, -8, 0) >= 0, "The tunnel should be filled.");
        Assert.InRange(ground.StandHeight(0, 0), -0.7f, -0.3f);
    }

    /// <summary>Every edge inside the patch belongs to two triangles, once in each direction: no holes, no cracks between chunks.</summary>
    [Fact]
    public void HeavilyDugGroundHasNoHoles()
    {
        var ground = new Ground();
        foreach (var u in ChangeList.Make(Scenario.WorstCase, 30).Updates)
            foreach (var g in u.Ground) ground.Apply(g);
        // From -96 to 96 m, wider than the battlefield, so the border of the patch is flat.
        var (vertices, indices) = Mesh(ground, Around(12));
        var edges = new Dictionary<(Vector3, Vector3), int>();
        for (int t = 0; t < indices.Count; t += 3)
            for (int i = 0; i < 3; i++)
            {
                var edge = (vertices[indices[t + i]].Position, vertices[indices[t + (i + 1) % 3]].Position);
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }
        int open = edges.Count(e => edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)) != e.Value && MathF.Abs(e.Key.Item1.X) < 95 && MathF.Abs(e.Key.Item1.Z) < 95);
        Assert.Equal(0, open);
        CheckWinding(vertices, indices);
    }

    [Fact]
    public void OnlyTheReportedChunksLookDifferent()
    {
        var ground = new Ground();
        var chunks = (from y in Enumerable.Range(-2, 4) from z in Enumerable.Range(-9, 18) from x in Enumerable.Range(-9, 18) select new ChunkKey(x, y, z)).ToArray();
        var before = chunks.ToDictionary(k => k, _ => new sbyte[GroundMesher.CopySize]);
        foreach (var (key, samples) in before) ground.CopySamples(key, samples);
        var now = new sbyte[GroundMesher.CopySize];
        foreach (var g in ChangeList.Make(Scenario.WorstCase, 8).Updates.SelectMany(u => u.Ground))
        {
            var remesh = new HashSet<ChunkKey>();
            ground.Apply(g, remesh);
            foreach (var key in remesh) ground.CopySamples(key, before[key]);
        }
        // A chunk that changed without being reported still has its old samples here.
        foreach (var key in chunks)
        {
            ground.CopySamples(key, now);
            Assert.True(now.AsSpan().SequenceEqual(before[key]), $"{key} changed without being reported.");
        }
    }

    [Fact]
    public void WitheringAndRegrowingChangeTheLookOnly()
    {
        var ground = new Ground();
        Assert.True(ground.Apply(Ball(GroundKind.Wither, 0, 0, 0, 2)));
        Assert.Equal(-100, ground.Look[(0 - Ground.LookMinZ) * Ground.LookSize + 0 - Ground.LookMinX]);
        Assert.False(ground.HasGrass(0.5f, 0.5f));
        Assert.Empty(ground.Changed);
        Assert.True(ground.Apply(Ball(GroundKind.Regrow, 0, 0, 0, 2)));
        Assert.True(ground.HasGrass(0.5f, 0.5f));
    }

    private static void CheckWinding(List<GroundVertex> vertices, List<int> indices)
    {
        int wrong = 0;
        for (int t = 0; t < indices.Count; t += 3)
        {
            GroundVertex a = vertices[indices[t]], b = vertices[indices[t + 1]], c = vertices[indices[t + 2]];
            // Clockwise seen from the front, so the cross product points into the ground.
            var into = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
            if (Vector3.Dot(into, a.Normal + b.Normal + c.Normal) > 1e-3f) wrong++;
        }
        // Folds at the lip of a hole may turn a sliver over.
        Assert.InRange(wrong, 0, indices.Count / 3 / 200);
    }
}
