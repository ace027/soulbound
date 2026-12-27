using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters.Tests;

public class MeshDetailTests
{
    private static readonly BodyPart Tube = TestBodies.Tube("tube", 0, 48, 40);
    private static readonly List<DetailLevel> Levels = MeshDetail.Levels(Tube.Vertices, new int[Tube.Vertices.Length], Tube.Indices);

    private static IEnumerable<(BodyVertex A, BodyVertex B, BodyVertex C)> Triangles(DetailLevel level) =>
        level.Indices.Chunk(3).Select(t => (Tube.Vertices[t[0]], Tube.Vertices[t[1]], Tube.Vertices[t[2]]));

    [Fact]
    public void EachLevelHasHalfTheTrianglesAndALargerError()
    {
        Assert.InRange(Levels.Count, 5, MeshDetail.MaxLevels);
        Assert.Equal(0, Levels[0].Error);
        for (int i = 1; i < Levels.Count; i++)
        {
            Assert.InRange(Levels[i].Indices.Length, 1, Levels[i - 1].Indices.Length / 2 + 6);
            Assert.True(Levels[i].Error >= Levels[i - 1].Error);
        }
        Assert.True(Levels[1].Error < 0.002f, $"Halving a fine tube moved it {Levels[1].Error} m.");
    }

    [Fact]
    public void OnlyTrianglesWithoutAreaAreDroppedFromTheFullMesh() =>
        // Each end is a ring of zero size, so half of its triangles are only lines.
        Assert.Equal(Tube.Indices.Length - 2 * 40 * 3, Levels[0].Indices.Length);

    [Fact]
    public void TheSurfaceStaysClosedAndFacesOutwards()
    {
        Assert.All(Levels, level =>
        {
            var edges = new Dictionary<(Vector3, Vector3), int>();
            foreach (var (a, b, c) in Triangles(level))
                foreach (var (from, to) in new[] { (a, b), (b, c), (c, a) })
                    edges[(from.Position, to.Position)] = edges.GetValueOrDefault((from.Position, to.Position)) + 1;
            Assert.All(edges, e => Assert.Equal((1, 1), (e.Value, edges.GetValueOrDefault((e.Key.Item2, e.Key.Item1)))));
            // Negative because front faces are clockwise. A whole tube holds about 0.017 cubic metres.
            float volume = -Triangles(level).Sum(t => Vector3.Dot(t.A.Position, Vector3.Cross(t.B.Position, t.C.Position))) / 6;
            Assert.InRange(volume, 0.010f, 0.018f);
        });
    }

    [Fact]
    public void ThePatternNeverSmearsAcrossItsSeam() =>
        // A triangle that joined both sides of the seam would span nearly the whole pattern.
        Assert.All(Levels.Take(4), level => Assert.All(Triangles(level), t =>
        {
            float[] u = [t.A.Uv.X, t.B.Uv.X, t.C.Uv.X];
            Assert.True(u.Max() - u.Min() < 0.6f);
        }));

    [Fact]
    public void PartsStayApart()
    {
        // Two copies in the same place, as armor over skin can be.
        int n = Tube.Vertices.Length;
        var levels = MeshDetail.Levels([.. Tube.Vertices, .. Tube.Vertices], [.. Enumerable.Range(0, 2 * n).Select(i => i / n)], [.. Tube.Indices, .. Tube.Indices.Select(i => i + (uint)n)]);
        Assert.All(levels, level => Assert.All(level.Indices.Chunk(3), t => Assert.True(t.All(i => i < n) || t.All(i => i >= n))));
    }
}
