using System.Numerics;
using Soulbound.WorldChanges;

namespace Soulbound.WorldChanges.Tests;

public class ModelTests
{
    private static IEnumerable<(string Name, Model[] Levels)> Models()
    {
        foreach (var kind in Enum.GetValues<PieceKind>())
            foreach (var state in (PieceState[])[PieceState.Whole, PieceState.Rubble])
                yield return ($"{kind} {state}", [.. Enumerable.Range(0, PieceModels.Levels).Select(l => PieceModels.Of(kind, state, l))]);
        foreach (var part in (Enum[])[HeadPart.Horns, HeadPart.Crown, ShoulderPart.Plates, ShoulderPart.Spikes, BackPart.FeatherWings, BackPart.LeatherWings])
            for (int i = 0; i < PartModels.Of(part, 0).Count; i++)
                yield return ($"{part} {i}", [.. Enumerable.Range(0, PartModels.Levels).Select(l => PartModels.Of(part, l)[i].Model)]);
    }

    [Fact]
    public void EachLevelIsLighterThanTheOneBefore()
    {
        foreach (var (name, levels) in Models())
        {
            Assert.True(levels[0].Triangles > levels[1].Triangles && levels[1].Triangles >= levels[2].Triangles, $"{name}: {string.Join(", ", levels.Select(l => l.Triangles))}");
            Assert.True(levels[0].Triangles <= 1500, $"{name} has {levels[0].Triangles} triangles.");
            Assert.True(levels[2].Triangles <= 80, $"{name} has {levels[2].Triangles} triangles far away.");
        }
    }

    [Fact]
    public void NoLevelChangesTheOutlineMuch()
    {
        foreach (var (name, levels) in Models())
        {
            var (min, max) = Bounds(levels[0]);
            foreach (var level in levels[1..])
            {
                var (lo, hi) = Bounds(level);
                float off = MathF.Max(Largest(Vector3.Abs(lo - min)), Largest(Vector3.Abs(hi - max)));
                Assert.True(off < 0.5f, $"{name} is {off} m off.");
            }
        }
    }

    [Fact]
    public void FacesLookTheWayTheirNormalsPoint()
    {
        foreach (var (name, levels) in Models())
            foreach (var m in levels)
                for (int t = 0; t < m.Indices.Length; t += 3)
                {
                    ModelVertex a = m.Vertices[m.Indices[t]], b = m.Vertices[m.Indices[t + 1]], c = m.Vertices[m.Indices[t + 2]];
                    Assert.Equal(1, a.Normal.Length(), 3);
                    var into = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                    Assert.True(Vector3.Dot(into, a.Normal) <= 1e-6f, $"{name} has a face turned inside out.");
                }
    }

    [Fact]
    public void NothingIsBlack()
    {
        foreach (var (name, levels) in Models())
            foreach (var m in levels) Assert.All(m.Vertices, v => Assert.True(v.Color.Length() > 0.2f, $"{name} has a black face."));
    }

    [Fact]
    public void PiecesFitTheirCell()
    {
        foreach (var kind in Enum.GetValues<PieceKind>().Where(k => k != PieceKind.Thicket))
        {
            var (min, max) = Bounds(PieceModels.Of(kind, PieceState.Whole, 0));
            Assert.InRange(min.X, -1.01f, 0);
            Assert.InRange(max.X, 0, 1.01f);
        }
    }

    [Fact]
    public void PartsFollowBothSkeletons()
    {
        // Bones that the first speed test's players and soldiers both have.
        string[] bones = ["head", "chest", "shoulder_l", "shoulder_r"];
        var all = CharacterStats.Start(0, 80) with { Head = HeadPart.Horns, Shoulders = ShoulderPart.Plates, Back = BackPart.LeatherWings };
        for (int level = 0; level < PartModels.Levels; level++)
        {
            Assert.Equal(bones.Order(), PartModels.Of(all, level).Select(p => p.Bone).Order());
            Assert.Empty(PartModels.Of(CharacterStats.Start(0, 80), level));
        }
    }

    [Fact]
    public void TransformsTurnFromZTowardsX()
    {
        for (byte turn = 0; turn < 4; turn++)
        {
            var m = new Piece(PieceKind.Wall, PieceState.Whole, 150, 20, -300, turn).Transform;
            var wanted = Matrix4x4.CreateRotationY(turn * MathF.PI / 2);
            wanted.Translation = new Vector3(1.5f, 0.2f, -3);
            Assert.True(Vector3.Distance(Vector3.Transform(Vector3.One, m), Vector3.Transform(Vector3.One, wanted)) < 1e-5f);
        }
    }

    private static float Largest(Vector3 v) => MathF.Max(v.X, MathF.Max(v.Y, v.Z));

    private static (Vector3 Min, Vector3 Max) Bounds(Model m) =>
        (m.Vertices.Aggregate(new Vector3(9), (a, v) => Vector3.Min(a, v.Position)), m.Vertices.Aggregate(new Vector3(-9), (a, v) => Vector3.Max(a, v.Position)));
}
