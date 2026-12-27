using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>The Godot test's skeleton and clips. A player has 53 bones, a soldier 25. A test compares them with the original.</summary>
internal sealed class Rig
{
    public const int Fps = 30;

    public readonly List<string> Names = [];
    public readonly List<int> Parents = [];
    /// <summary>Joint position in model space. Every rest rotation is zero.</summary>
    public readonly List<Vector3> Joints = [];

    public Rig(bool player)
    {
        Add("hips", "", 0, 1.00f, 0);
        Add("spine", "hips", 0, 1.12f, 0);
        Add("chest", "spine", 0, 1.28f, 0);
        Add("neck", "chest", 0, 1.50f, 0);
        Add("head", "neck", 0, 1.60f, 0);
        foreach (var (s, x) in new[] { ("l", 1f), ("r", -1f) })
        {
            Add("shoulder_" + s, "chest", 0.06f * x, 1.45f, 0);
            Add("arm_" + s, "shoulder_" + s, 0.20f * x, 1.45f, 0);
            Add("forearm_" + s, "arm_" + s, 0.23f * x, 1.18f, 0);
            Add("hand_" + s, "forearm_" + s, 0.25f * x, 0.93f, 0);
            Add("thigh_" + s, "hips", 0.10f * x, 0.96f, 0);
            Add("shin_" + s, "thigh_" + s, 0.11f * x, 0.53f, 0);
            Add("foot_" + s, "shin_" + s, 0.11f * x, 0.10f, 0);
            Add("toe_" + s, "foot_" + s, 0.11f * x, 0.04f, 0.12f);
        }
        Add("weapon", "hand_r", -0.25f, 0.85f, 0.03f);
        Add("cape0", "chest", 0, 1.42f, -0.14f);
        Add("cape1", "cape0", 0, 1.08f, -0.18f);
        Add("cape2", "cape1", 0, 0.74f, -0.22f);
        if (!player) return;

        // Extra bones only player characters carry: fingers, hair and a second cloth chain.
        foreach (var (s, x) in new[] { ("l", 1f), ("r", -1f) })
            for (int f = 0; f < 5; f++)
            {
                float z = -0.04f + 0.02f * f;
                Add($"finger{f}a_{s}", "hand_" + s, 0.25f * x, 0.84f, z);
                Add($"finger{f}b_{s}", $"finger{f}a_{s}", 0.25f * x, 0.80f, z);
            }
        for (int h = 0; h < 3; h++)
        {
            float x = (h - 1) * 0.07f;
            Add($"hair{h}a", "head", x, 1.70f, -0.10f);
            Add($"hair{h}b", $"hair{h}a", x, 1.52f, -0.15f);
        }
        Add("skirt0", "hips", 0, 0.95f, 0.10f);
        Add("skirt1", "skirt0", 0, 0.72f, 0.13f);
    }

    public int Count => Names.Count;
    public int Index(string name) => Names.IndexOf(name);

    private void Add(string name, string parent, float x, float y, float z)
    {
        Parents.Add(parent == "" ? -1 : Names.IndexOf(parent));
        Names.Add(name);
        Joints.Add(new Vector3(x, y, z));
    }

    public static float Length(Clip c) => c switch
    {
        Clip.Idle => 2.0f, Clip.Run => 0.7f, Clip.Attack => 0.9f, Clip.Cast => 1.1f, _ => 1.2f,
    };

    /// <summary>Local rotation of one bone at a point (0 to 1) in a clip.</summary>
    public Quaternion Pose(Clip clip, float t, int bone)
    {
        string n = Names[bone];
        float side = n.EndsWith("_l") ? 1f : -1f;
        float w = t * MathF.Tau;
        float swing = MathF.Sin(w) * side;
        // Attack and cast rise to a peak and return, so they start and end near idle.
        float beat = MathF.Sin(t * MathF.PI);
        float x = 0, y = 0, z = 0;

        if (n.StartsWith("cape") || n.StartsWith("hair") || n.StartsWith("skirt"))
        {
            float lift = clip == Clip.Run ? 0.35f : 0.06f;
            x = (n.StartsWith("skirt") ? -lift : lift) + 0.08f * MathF.Sin(w + bone);
            z = 0.05f * MathF.Sin(w + bone * 2);
        }
        else if (n.StartsWith("finger")) x = -0.5f;
        else if (n.StartsWith("arm")) z = 0.12f * side;

        switch (clip)
        {
            case Clip.Idle:
                if (n is "spine" or "chest") x = 0.03f * MathF.Sin(w);
                else if (n.StartsWith("forearm")) x = -0.35f + 0.03f * MathF.Sin(w);
                break;
            case Clip.Run:
                if (n == "spine") x = 0.18f;
                else if (n == "chest") y = 0.15f * MathF.Sin(w);
                else if (n.StartsWith("thigh")) x = -0.85f * swing;
                else if (n.StartsWith("shin")) x = 0.75f + 0.65f * MathF.Cos(w) * side;
                else if (n.StartsWith("arm")) x = 0.75f * swing;
                else if (n.StartsWith("forearm")) x = -1.1f;
                break;
            case Clip.Attack:
                if (n == "chest") y = 0.7f * MathF.Sin(w);
                else if (n == "spine") x = 0.2f * beat;
                else if (n == "arm_r") x = -2.4f * beat;
                else if (n == "forearm_r") x = -0.35f - 0.6f * MathF.Sin(w);
                else if (n == "arm_l") x = 0.5f * beat;
                else if (n.StartsWith("thigh")) x = -0.4f * beat * side;
                else if (n.StartsWith("shin")) x = 0.3f * beat;
                break;
            case Clip.Cast:
                if (n is "arm_l" or "arm_r") { x = -1.5f * beat; z = 0.12f * side + 0.5f * beat * side; }
                else if (n.StartsWith("forearm")) x = -0.35f - 0.4f * beat;
                else if (n is "spine" or "head") x = -0.15f * beat;
                break;
            case Clip.Fall:
                float down = MathF.Min(1f, t * 1.6f);
                down *= down;
                if (n == "hips") x = -1.5f * down;
                else if (n is "arm_l" or "arm_r") z = (0.12f + 1.0f * down) * side;
                else if (n.StartsWith("shin")) x = 0.5f * MathF.Sin(down * MathF.PI);
                break;
        }
        // Godot turns around Z first, then X, then Y. So does this.
        return Quaternion.CreateFromYawPitchRoll(y, x, z);
    }

    /// <summary>How far the hips drop in the fall, so the body lands on the ground.</summary>
    public static Vector3 HipOffset(Clip clip, float t)
    {
        if (clip == Clip.Run) return new Vector3(0, 0.04f * MathF.Abs(MathF.Sin(t * MathF.Tau)), 0);
        if (clip != Clip.Fall) return Vector3.Zero;
        float down = MathF.Min(1f, t * 1.6f);
        return new Vector3(0, -0.82f * down * down, 0);
    }

    public SkeletonAsset Skeleton() => new([.. Names], [.. Parents], [.. Joints], [.. Names.Select(UpperBody)]);

    private static bool UpperBody(string bone) =>
        !(bone.StartsWith("hips") || bone.StartsWith("thigh") || bone.StartsWith("shin") || bone.StartsWith("foot") || bone.StartsWith("toe"));

    public ClipAsset[] BuildClips() => [.. Enum.GetValues<Clip>().Select(Sample)];

    private ClipAsset Sample(Clip clip)
    {
        int last = (int)MathF.Round(Length(clip) * Fps);
        var rotations = new Quaternion[(last + 1) * Count];
        var offsets = new Vector3[last + 1];
        for (int f = 0; f <= last; f++)
        {
            float t = f / (float)last;
            offsets[f] = HipOffset(clip, t);
            for (int b = 0; b < Count; b++) rotations[f * Count + b] = Pose(clip, t, b);
        }
        return new ClipAsset(clip, Length(clip), Fps, rotations, offsets);
    }
}
