using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters.Tests;

/// <summary>Made-up bodies with many bones, so nothing works by luck because a skeleton is small or straight.</summary>
internal static class TestBodies
{
    public static BodyAsset Make(string name, int bones, int parts, int seed)
    {
        var random = new Random(seed);
        float Near(float size) => (random.NextSingle() - 0.5f) * 2 * size;
        var parents = new int[bones];
        var joints = new Vector3[bones];
        for (int b = 0; b < bones; b++)
        {
            parents[b] = b == 0 ? -1 : Math.Max(0, b - 1 - random.Next(3));
            joints[b] = b == 0 ? new Vector3(0, 1, 0) : joints[parents[b]] + new Vector3(Near(0.1f), Near(0.1f), Near(0.1f));
        }
        var skeleton = new SkeletonAsset([.. Enumerable.Range(0, bones).Select(b => $"bone {b}")], parents, joints, [.. Enumerable.Range(0, bones).Select(b => b % 3 != 0)]);
        var clips = Enum.GetValues<Clip>().Select(clip =>
        {
            int frames = 7 + (int)clip;
            var turns = Enumerable.Range(0, frames * bones).Select(_ => Quaternion.CreateFromYawPitchRoll(Near(0.5f), Near(0.5f), Near(0.5f))).ToArray();
            return new ClipAsset(clip, 0.4f + 0.2f * (int)clip, 10, turns, [.. Enumerable.Range(0, frames).Select(_ => new Vector3(Near(0.2f), Near(0.2f), Near(0.2f)))]);
        });
        return new BodyAsset(name, skeleton, [.. Enumerable.Range(0, parts).Select(p => Tube($"part {p}", p, 24, 20))], [.. clips]);
    }

    /// <summary>A closed tube 60 cm long. Its pattern starts again along one line, so vertices are doubled there.</summary>
    public static BodyPart Tube(string name, int bone, int rings, int sides)
    {
        var vertices = new List<BodyVertex>();
        var indices = new List<uint>();
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= sides; s++)
            {
                float along = r / (float)rings;
                var (sin, cos) = MathF.SinCos(s % sides * MathF.Tau / sides);
                float radius = 0.1f * MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(2 * along - 1, 6)));
                uint second = (uint)Math.Max(0, 128 - r * 16);
                vertices.Add(new BodyVertex
                {
                    Position = new Vector3(cos * radius, 0.7f + 0.6f * along, sin * radius), Normal = new Vector3(cos, 0, sin),
                    Uv = new Vector2(s / (float)sides, along), Bones = (uint)(bone + 1) | (uint)bone << 8, Weights = 255 - second | second << 8,
                });
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                uint i = (uint)(r * (sides + 1) + s), j = i + (uint)sides + 1;
                indices.AddRange([i, i + 1, j, i + 1, j + 1, j]);
            }
        return new BodyPart(name, [.. vertices], [.. indices]);
    }
}
