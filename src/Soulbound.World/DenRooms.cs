using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What the gauntlets, the rooms of the core's aspect and the puzzles of a den are in space: who stands in what, and what stands in the way. While the core is broken none of it does anything, only the pillars and the stones stay.</summary>
public sealed partial class DenGround
{
    /// <summary>How high a line of a gauntlet bursts.</summary>
    public const float BurstHigh = 2.6f;
    /// <summary>The post that carries a stone of a puzzle.</summary>
    public const float StoneRadius = 0.36f, StoneHigh = 1.5f;

    private float Above(Vector3 p, int room) => p.Y - (Origin.Y - (float)Plan.Rooms[room].Down);

    /// <summary>What the core's aspect does to the room somebody is in, or null.</summary>
    public DenSight? SightAt(Vector3 p) => Plan.ThemeIn(Room(p))?.Sight;

    /// <summary>Whether somebody stands in a pool or a cloud. A jump gets over a pool.</summary>
    public bool InSpot(Vector3 p) { if (Plan.ThemeIn(Room(p)) is not { } t) return false; var (x, z) = Spot(p); return Above(p, t.Room) < (t.Sight == DenSight.Spores ? 2 : 0.3f) && t.Spots.Any(s => s.Holds(x, z)); }

    /// <summary>The line of a gauntlet that has hold of somebody at a moment, and which of its bursts that is.</summary>
    public (int Room, int Line, long Round)? Caught(Vector3 p, GauntletRules r, double time)
    {
        if (Plan.GauntletIn(Room(p)) is not { } g) return null; var (x, z) = Spot(p); var line = g.LineAt(x, z, 0.2); if (line < 0 || Above(p, g.Room.Number) > BurstHigh) return null; var (phase, _, round) = g.At(r, line, time); return phase == BurstPhase.Bursts ? (g.Room.Number, line, round) : null;
    }

    /// <summary>Which gust comes next through a room, and in how many seconds.</summary>
    public static (long Round, double Left) Gust(int room, ThemeRules r, double time) { var t = time + room * 1.7; var round = (long)Math.Floor(t / r.GustEvery); return (round, (round + 1) * r.GustEvery - t); }
    /// <summary>The wind comes from another side each time.</summary>
    public static Vector3 GustWay(int room, long round) => ((room * 3 + round) % 4) switch { 0 => Vector3.UnitX, 1 => Vector3.UnitZ, 2 => -Vector3.UnitX, _ => -Vector3.UnitZ };

    /// <summary>What stands in the rooms and is round: a foot, how thick and how tall.</summary>
    public IEnumerable<Solids.Trunk> Posts()
    {
        if (Core is { } core) yield return new(core - Vector3.UnitY * CoreFloats, StandRadius, StandHigh);
        foreach (var t in Plan.Themes.Where(t => t.Sight == DenSight.Pillars)) foreach (var s in t.Spots) yield return new(At(s.X, s.Z, Plan.Rooms[t.Room].Down), (float)s.Radius, High);
        foreach (var p in Plan.Puzzles.Where(p => p.Kind == PuzzleKind.Stones)) foreach (var (x, z) in p.Spots) yield return new(At(x, z, p.Room.Down), StoneRadius, StoneHigh);
    }

    /// <summary>The chests of the puzzles, and which way each looks.</summary>
    public IEnumerable<(Vector3 At, float Yaw)> Riddles => Plan.Puzzles.Select(p => (At(p.Chest.X, p.Chest.Z, p.Room.Down), MathF.Atan2((float)p.VX, (float)p.VZ) + MathF.PI));
}
