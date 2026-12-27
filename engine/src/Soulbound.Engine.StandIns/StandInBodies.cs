using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.StandIns;

/// <summary>A figure made of seven boxes on seven bones, with all five clips, so animation has something to move.</summary>
internal static class StandInBodies
{
    private static readonly (string Name, int Parent, Vector3 Joint, Vector3 Middle, Vector3 Half, bool Upper)[] Bones =
    [
        ("hips", -1, new(0, 1.0f, 0), new(0, 1.02f, 0), new(0.17f, 0.12f, 0.12f), false),
        ("chest", 0, new(0, 1.12f, 0), new(0, 1.32f, 0), new(0.21f, 0.20f, 0.13f), true),
        ("head", 1, new(0, 1.55f, 0), new(0, 1.68f, 0.01f), new(0.12f, 0.14f, 0.13f), true),
        ("arm_l", 1, new(0.27f, 1.47f, 0), new(0.27f, 1.17f, 0), new(0.055f, 0.32f, 0.06f), true),
        ("arm_r", 1, new(-0.27f, 1.47f, 0), new(-0.27f, 1.17f, 0), new(0.055f, 0.32f, 0.06f), true),
        ("leg_l", 0, new(0.10f, 0.92f, 0), new(0.10f, 0.46f, 0.02f), new(0.08f, 0.46f, 0.09f), false),
        ("leg_r", 0, new(-0.10f, 0.92f, 0), new(-0.10f, 0.46f, 0.02f), new(0.08f, 0.46f, 0.09f), false),
    ];

    public static BodyAsset Make(string name)
    {
        var skeleton = new SkeletonAsset([.. Bones.Select(b => b.Name)], [.. Bones.Select(b => b.Parent)], [.. Bones.Select(b => b.Joint)], [.. Bones.Select(b => b.Upper)]);
        // Two parts, so per-part colors have something to show: skin, then clothes.
        var parts = new[] { Boxes("skin", 2, 3, 4), Boxes("clothes", 0, 1, 5, 6) };
        return new BodyAsset(name, skeleton, parts, [.. Enum.GetValues<Clip>().Select(Sample)]);
    }

    private static BodyPart Boxes(string name, params int[] bones)
    {
        var vertices = new List<BodyVertex>();
        var indices = new List<uint>();
        foreach (int bone in bones)
            foreach (var normal in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var up = MathF.Abs(normal.Y) > 0.5f ? Vector3.UnitZ : Vector3.UnitY;
                var right = Vector3.Cross(up, normal);
                uint first = (uint)vertices.Count;
                foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) })
                    vertices.Add(new BodyVertex
                    {
                        Position = Bones[bone].Middle + (normal + right * x + up * y) * Bones[bone].Half, Normal = normal,
                        Uv = new Vector2(x + 1, 1 - y) / 2, Bones = (uint)bone, Weights = 255,
                    });
                // Clockwise seen from outside.
                indices.AddRange([first, first + 1, first + 2, first, first + 2, first + 3]);
            }
        return new BodyPart(name, [.. vertices], [.. indices]);
    }

    private static ClipAsset Sample(Clip clip)
    {
        const int fps = 30;
        float length = StandInFrameSource.Length(clip);
        int frames = (int)MathF.Round(length * fps) + 1;
        var rotations = new Quaternion[frames * Bones.Length];
        var offsets = new Vector3[frames];
        for (int f = 0; f < frames; f++)
        {
            float t = f / (float)(frames - 1), wave = MathF.Sin(t * MathF.Tau), beat = MathF.Sin(t * MathF.PI), down = MathF.Min(1, t * 1.6f);
            for (int b = 0; b < Bones.Length; b++)
            {
                float x = (clip, Bones[b].Name) switch
                {
                    (Clip.Idle, "chest") => 0.03f * wave,
                    (Clip.Run, "chest") => 0.15f,
                    (Clip.Run, "leg_l" or "arm_r") => -0.8f * wave,
                    (Clip.Run, "leg_r" or "arm_l") => 0.8f * wave,
                    (Clip.Attack, "arm_r") => -2.4f * beat,
                    (Clip.Cast, "arm_l" or "arm_r") => -1.6f * beat,
                    (Clip.Fall, "hips") => -1.5f * down * down,
                    _ => 0,
                };
                rotations[f * Bones.Length + b] = Quaternion.CreateFromAxisAngle(Vector3.UnitX, x);
            }
            offsets[f] = clip == Clip.Fall ? new Vector3(0, -0.85f * down * down, 0) : Vector3.Zero;
        }
        return new ClipAsset(clip, length, fps, rotations, offsets);
    }
}
