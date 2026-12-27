using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>Everyone's bodies, names and colors, as in the Godot test.</summary>
internal static class Scene
{
    private const int DetailCount = 8, DetailSize = 1024;
    private static readonly Vector3[] Teams = [new(0.35f, 0.5f, 0.95f), new(0.95f, 0.4f, 0.32f)];

    /// <summary>Slow to make and always the same, so once is enough.</summary>
    private static readonly Lazy<ImageAsset[]> AllDetails = new(() => Details(DetailCount, DetailSize));

    public static SceneAssets Build(Battle battle)
    {
        var people = new CharacterInfo[battle.Count];
        for (int i = 0; i < people.Length; i++) people[i] = battle.IsPlayer(i) ? Player(battle, i) : Soldier(battle, i);
        return new SceneAssets
        {
            Characters = people,
            Squads = [.. Enumerable.Range(0, battle.Squads).Select(s => new SquadInfo($"Squad {s + 1}", s % 2))],
            PlayerBody = PlayerBody(), SoldierBody = SoldierBody(), StandInBody = StandInBody(),
            Details = AllDetails.Value,
        };
    }

    private static int Team(Battle b, int i) => b.Side(i) < 0 ? 0 : 1;

    private static CharacterInfo Player(Battle battle, int i)
    {
        float hue = i * 0.618f % 1f;
        Vector3[] colors = [new(0.93f, 0.76f, 0.65f), Teams[Team(battle, i)], Hsv(hue, 0.7f, 0.8f), Hsv((hue + 0.4f) % 1f, 0.6f, 0.6f), new(0.8f, 0.82f, 0.88f)];
        return new CharacterInfo(CharacterKind.Player, Team(battle, i), -1, $"Player {i + 1}", 1 + i % 7,
            [.. colors.Select(Colors.Linear)], [.. colors.Select((_, part) => (i + part) % DetailCount)], (Aspect)(i % Aspects.Count));
    }

    private static CharacterInfo Soldier(Battle battle, int i)
    {
        // Godot tints the whole soldier with the team color, skin too.
        var team = Colors.Linear(Teams[Team(battle, i)]);
        return new CharacterInfo(CharacterKind.Soldier, Team(battle, i), battle.SquadOf(i), "", 0,
            [Colors.Linear(new(0.88f, 0.7f, 0.58f)) * team, team], [0, 1], null);
    }

    public static BodyAsset PlayerBody()
    {
        var rig = new Rig(true);
        return new BodyAsset("player", rig.Skeleton(),
        [
            new BodyMesh(rig).Body(0, 12, 20).Fingers(5, 8).Build("body"),
            new BodyMesh(rig).Body(0.022f, 9, 18, head: false).Build("armor"),
            new BodyMesh(rig).Hair(9, 12).Build("hair"),
            new BodyMesh(rig).Cloth(12, 20, true).Build("cloth"),
            new BodyMesh(rig).Weapon(12, 16).Build("weapon"),
        ], rig.BuildClips());
    }

    public static BodyAsset SoldierBody()
    {
        var rig = new Rig(false);
        return new BodyAsset("soldier", rig.Skeleton(),
        [
            new BodyMesh(rig).Body(0, 7, 12).Build("body"),
            new BodyMesh(rig).Body(0.02f, 6, 12, head: false).Cloth(6, 12, false).Weapon(8, 10).Build("gear"),
        ], rig.BuildClips());
    }

    public static BodyAsset StandInBody()
    {
        var rig = new Rig(false);
        return new BodyAsset("stand-in", rig.Skeleton(), [new BodyMesh(rig).Body(0.02f, 3, 6).Cloth(2, 5, false).Weapon(2, 4).Build("all", rigid: true)], rig.BuildClips());
    }

    private static Vector3 Hsv(float h, float s, float v)
    {
        float Channel(float n)
        {
            float k = (n + h * 6) % 6;
            return v - v * s * Math.Clamp(MathF.Min(k, 4 - k), 0, 1);
        }
        return new Vector3(Channel(5), Channel(3), Channel(1));
    }

    /// <summary>
    /// Cloudy gray patterns that tile. Godot's noise is another kind, so the blotches sit elsewhere,
    /// but size, number of layers and brightness range are the same.
    /// </summary>
    public static ImageAsset[] Details(int count, int size)
    {
        var images = new ImageAsset[count];
        Parallel.For(0, count, i => images[i] = Pattern(100 + i, size));
        return images;
    }

    private static ImageAsset Pattern(int seed, int size)
    {
        const int octaves = 5;
        const float frequency = 0.02f; // Blotches for each pixel, as in Godot.
        int cells = Math.Max(1, (int)MathF.Round(size * frequency));
        var values = new float[size * size];
        float low = float.MaxValue, high = float.MinValue;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float sum = 0, strength = 1;
                for (int o = 0; o < octaves; o++, strength /= 2)
                {
                    int across = cells << o;
                    sum += strength * Noise((x + 0.5f) * across / size, (y + 0.5f) * across / size, across, seed + o * 1000);
                }
                values[y * size + x] = sum;
                low = MathF.Min(low, sum);
                high = MathF.Max(high, sum);
            }
        var pixels = new byte[size * size * 4];
        for (int i = 0; i < values.Length; i++)
        {
            pixels.AsSpan(i * 4, 3).Fill((byte)((values[i] - low) / (high - low) * 255));
            pixels[i * 4 + 3] = 255;
        }
        return new ImageAsset(size, size, pixels);
    }

    /// <summary>Smooth noise that repeats after a whole number of cells.</summary>
    private static float Noise(float x, float y, int repeat, int seed)
    {
        int cx = (int)x, cy = (int)y;
        float fx = x - cx, fy = y - cy;
        float Corner(int ox, int oy)
        {
            uint h = (uint)((cx + ox) % repeat) * 374761393u + (uint)((cy + oy) % repeat) * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            // Eight directions, so nothing here depends on how a computer rounds a sine.
            const float d = 0.70710678f;
            var (gx, gy) = (h & 7) switch { 0 => (1f, 0f), 1 => (-1f, 0f), 2 => (0f, 1f), 3 => (0f, -1f), 4 => (d, d), 5 => (-d, d), 6 => (d, -d), _ => (-d, -d) };
            return gx * (fx - ox) + gy * (fy - oy);
        }
        static float Smooth(float t) => t * t * t * (t * (t * 6 - 15) + 10);
        static float Mix(float a, float b, float t) => a + (b - a) * t;
        float u = Smooth(fx), v = Smooth(fy);
        return Mix(Mix(Corner(0, 0), Corner(1, 0), u), Mix(Corner(0, 1), Corner(1, 1), u), v);
    }
}
