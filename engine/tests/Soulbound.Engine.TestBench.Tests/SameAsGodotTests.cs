using System.Collections;
using System.Numerics;
using System.Reflection;
using Soulbound.Engine.Contracts;
using Original = Soulbound.StressTest;

namespace Soulbound.Engine.TestBench.Tests;

/// <summary>The engine must play the very battle that Godot played, or the comparison means nothing.</summary>
public class SameAsGodotTests
{
    private static Vector3 Same(Godot.Vector3 v) => new(v.X, v.Y, v.Z);

    [Fact]
    public void TheBattleIsTheSameToTheLastBit()
    {
        var ours = new Battle(80, 48);
        var theirs = new Original.Battle(80, 48, Battle.Seed);
        int casts = 0;
        // Longer than a whole round: 14 s of marching and three shots of 9.5 s.
        for (int tick = 0; tick < 1000; tick++)
        {
            ours.Tick();
            theirs.Tick();
            Assert.Equal(theirs.Time, ours.Time);
            for (int i = 0; i < ours.Count; i++)
            {
                Assert.True(Same(theirs.Now[i]) == ours.Now[i], $"Character {i} stands elsewhere after {tick + 1} updates.");
                Assert.True(theirs.YawNow[i] == ours.YawNow[i] && theirs.Phase[i] == ours.Phase[i] && theirs.Moving[i] == ours.Moving[i]
                    && (int)theirs.Action[i] == (int)ours.Action[i] && theirs.ActionAt[i] == ours.ActionAt[i], $"Character {i} acts differently after {tick + 1} updates.");
            }
            for (int s = 0; s < ours.Squads; s++) Assert.Equal(Same(theirs.SquadCentre(s)), ours.SquadCentre(s));
            Assert.Equal(theirs.Casts.Select(c => new SpellCast(Same(c.From), Same(c.To), c.Aspect, c.Area)), ours.Casts);
            casts += ours.Casts.Count;
            ours.Casts.Clear();
            theirs.Casts.Clear();
        }
        Assert.InRange(casts, 1000, 2000);
    }

    [Theory]
    [InlineData(true, 53)]
    [InlineData(false, 25)]
    public void SkeletonsAndPosesAreTheSame(bool player, int bones)
    {
        var ours = new Rig(player);
        var theirs = new Original.Rig(player);
        Assert.Equal(bones, ours.Count);
        Assert.Equal(theirs.Names, ours.Names);
        Assert.Equal(theirs.Parents, ours.Parents);
        Assert.Equal(theirs.Joints.Select(Same), ours.Joints);
        foreach (var clip in ours.BuildClips())
        {
            var original = (Original.Clip)(int)clip.Clip;
            Assert.Equal(Original.Rig.Length(original), clip.Length);
            Assert.Equal(Original.Rig.Frames(original) + 1, clip.Frames);
            for (int f = 0; f < clip.Frames; f++)
                for (int b = 0; b < bones; b++)
                {
                    var q = theirs.Pose(original, f / (float)(clip.Frames - 1), b);
                    float alike = Quaternion.Dot(new Quaternion(q.X, q.Y, q.Z, q.W), clip.Rotations[f * bones + b]);
                    Assert.True(MathF.Abs(alike) > 0.999999f, $"{clip.Clip}, frame {f}, {ours.Names[b]}: {q}");
                }
        }
        Assert.Equal(-0.82f, ours.BuildClips()[(int)Clip.Fall].RootOffsets[^1].Y, 5);
    }

    [Fact]
    public void BodiesAreTheSame()
    {
        var p = new Original.Rig(true);
        var s = new Original.Rig(false);
        // The recipes in Crowd.cs.
        Compare(Scene.PlayerBody(), 53,
            new Original.BodyMesh(p).Body(0, 12, 20).Fingers(5, 8), new Original.BodyMesh(p).Body(0.022f, 9, 18, head: false), new Original.BodyMesh(p).Hair(9, 12),
            new Original.BodyMesh(p).Cloth(12, 20, true), new Original.BodyMesh(p).Weapon(12, 16));
        Compare(Scene.SoldierBody(), 25, new Original.BodyMesh(s).Body(0, 7, 12),
            new Original.BodyMesh(s).Body(0.02f, 6, 12, head: false).Cloth(6, 12, false).Weapon(8, 10));
        Compare(Scene.StandInBody(), 25, new Original.BodyMesh(s).Body(0.02f, 3, 6).Cloth(2, 5, false).Weapon(2, 4));
    }

    private static void Compare(BodyAsset ours, int bones, params Original.BodyMesh[] theirs)
    {
        Assert.Equal(theirs.Length, ours.Parts.Count);
        Assert.Equal(theirs.Sum(t => t.Triangles), ours.Triangles);
        foreach (var (part, original) in ours.Parts.Zip(theirs))
        {
            var positions = Hidden<Godot.Vector3>(original, "_verts");
            var normals = Hidden<Godot.Vector3>(original, "_normals");
            var uvs = Hidden<Godot.Vector2>(original, "_uvs");
            var boneList = Hidden<int>(original, "_bones");
            var weights = Hidden<float>(original, "_weights");
            Assert.Equal(Hidden<int>(original, "_index"), part.Indices.Select(i => (int)i));
            Assert.Equal(positions.Count, part.Vertices.Length);
            for (int i = 0; i < positions.Count; i++)
            {
                var v = part.Vertices[i];
                Assert.True(Vector3.Distance(Same(positions[i]), v.Position) < 1e-5f, $"{ours.Name} {part.Name}, vertex {i}");
                Assert.True(Vector3.Distance(Same(normals[i]), v.Normal) < 1e-4f, $"{ours.Name} {part.Name}, normal {i}");
                Assert.Equal(new Vector2(uvs[i].X, uvs[i].Y), v.Uv);
                Assert.Equal(boneList[i * 4], (int)(v.Bones & 255));
                Assert.Equal(255u, (v.Weights & 255) + (v.Weights >> 8 & 255));
                Assert.True((v.Bones >> 8 & 255) < bones);
                if (ours.Name == "stand-in") { Assert.Equal(255u, v.Weights); continue; }
                Assert.Equal(boneList[i * 4 + 1], (int)(v.Bones >> 8 & 255));
                Assert.Equal(weights[i * 4], (v.Weights & 255) / 255f, 0.003f);
            }
        }
    }

    private static List<T> Hidden<T>(Original.BodyMesh mesh, string field) =>
        [.. ((IEnumerable)typeof(Original.BodyMesh).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(mesh)!).Cast<T>()];

    [Fact]
    public void AspectColorsAreTheSame()
    {
        for (int a = 0; a < Aspects.Count; a++)
        {
            var c = Original.Effects.Aspects[a].SrgbToLinear();
            Assert.True(Vector3.Distance(new(c.R, c.G, c.B), Aspects.Color((Aspect)a)) < 1e-4f, $"{(Aspect)a}");
        }
        // The people take their colors from the same conversion.
        var scene = Scene.Build(new Battle(3, 1));
        var hair = Godot.Color.FromHsv(2 * 0.618f % 1f, 0.7f, 0.8f).SrgbToLinear();
        Assert.True(Vector3.Distance(new(hair.R, hair.G, hair.B), scene.Characters[2].PartColors[2]) < 1e-4f);
    }

    [Fact]
    public void SurfacePatternsAreTheSameToTheLastByte()
    {
        // MD5 of what Godot 4.8 returned for FastNoiseLite { Seed = 100 to 107, Frequency = 0.02 }.GetSeamlessImage(1024, 1024).
        string[] godot =
        [
            "1B9E4791291BCAC88D69B93DEBC9B5CE", "2FEC25BA373B105511A374DC85E481BF",
            "594D8FFB39D64FAC1CE1B27C93BBFFF0", "B04DD1ADE986AB9F2B10DFDA37C552A2",
            "51B827159C505FF7180DC2DC2ADA209E", "CE88B176770773353C6686F8B7A21506",
            "FB80DB5BBDF2BBFA4EF5FC758976C24F", "A2F8524226B66B38F6F7957E0E76A1B3",
        ];
        var details = Scene.Build(new Battle(1, 0)).Details;
        Assert.Equal(godot, details.Select(d => Convert.ToHexString(System.Security.Cryptography.MD5.HashData([.. d.Pixels.Where((_, i) => i % 4 == 0)]))));
        Assert.All(details, d => Assert.True(d.Pixels.Chunk(4).All(p => p[0] == p[1] && p[1] == p[2] && p[3] == 255)));
    }
}
