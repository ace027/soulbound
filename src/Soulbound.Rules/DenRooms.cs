using System.Text.Json.Serialization;

namespace Soulbound.Rules;

/// <summary>Lines across a room that burst out in the core's aspect, one after another.</summary>
public sealed class GauntletRules
{
    public int Lines { get; set; }
    /// <summary>Seconds that a line is seen before it bursts, that it hurts, and that it rests.</summary>
    public double Warning { get; set; }
    public double Danger { get; set; }
    public double Rest { get; set; }
    /// <summary>What it takes, as a share of maximum health.</summary>
    public double Share { get; set; }
    /// <summary>How many of the dungeons that have a single floor get one.</summary>
    public double OnOneFloor { get; set; }
    /// <summary>What a burst of each aspect counts as, for the skills that resist it.</summary>
    public Dictionary<string, string[]> Counts { get; set; } = new();
    public double Round => Warning + Danger + Rest;
}

/// <summary>What the core's aspect does to the rooms around it.</summary>
public sealed class ThemeRules
{
    /// <summary>The share of chambers and halls that show it, and of the groups that are of it.</summary>
    public double Rooms { get; set; }
    public double Groups { get; set; }
    /// <summary>What each aspect does.</summary>
    public Dictionary<string, DenSight> Sights { get; set; } = new();
    /// <summary>The creatures of each aspect. An aspect without any leaves the land's.</summary>
    public Dictionary<string, string[]> Creatures { get; set; } = new();
    /// <summary>How fast one wades, as a share of the usual pace.</summary>
    public double Wading { get; set; }
    public double GustEvery { get; set; }
    public double GustWarning { get; set; }
    public double GustMeters { get; set; }
    /// <summary>What spores take each second, as a share of maximum health.</summary>
    public double SporesPerSecond { get; set; }
    /// <summary>How fast mana comes back where it is still, as a share of the usual flow.</summary>
    public double StillFlow { get; set; }
}

/// <summary>What the core's aspect does to a room: Flame, Tide, Stone, Gale, Vita, Radiance, Umbra and Null.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DenSight { Lava, Shallows, Pillars, Gusts, Spores, Bright, Unlit, Still }

/// <summary>A round spot on the floor of a room.</summary>
public readonly record struct DenSpot(double X, double Z, double Radius) { public bool Holds(double x, double z, double more = 0) => (x - X) * (x - X) + (z - Z) * (z - Z) < (Radius + more) * (Radius + more); }

/// <summary>What the core's aspect does to one room, and where. Without spots it does so everywhere in it.</summary>
public sealed record DenTheme(int Room, DenSight Sight, IReadOnlyList<DenSpot> Spots);

public enum BurstPhase { Rests, Warns, Bursts }

/// <summary>
/// A room with lines across the way from one door to the other. Nobody lives in it. Each line reaches from wall to wall, so whoever goes through has to pass all of them.
/// </summary>
/// <param name="X">Where the way through begins, and <paramref name="VX"/>, <paramref name="VZ"/> its direction.</param>
/// <param name="Along">How far along the way each line lies.</param>
public sealed record DenGauntlet(DenRoom Room, double X, double Z, double VX, double VZ, IReadOnlyList<double> Along, double Width)
{
    /// <summary>The line somebody stands on, or -1.</summary>
    public int LineAt(double x, double z, double body = 0) { if (!Room.Holds(x, z)) return -1; var far = (x - X) * VX + (z - Z) * VZ; for (var i = 0; i < Along.Count; i++) if (Math.Abs(far - Along[i]) < Width / 2 + body) return i; return -1; }

    /// <summary>What a line does at a moment, and how far that has come, from 0 to 1. They follow one another, so that there is always one that rests.</summary>
    public (BurstPhase Phase, double Share, long Round) At(GauntletRules r, int line, double seconds)
    {
        var t = seconds - line * r.Round / Along.Count; var round = (long)Math.Floor(t / r.Round); t -= round * r.Round;
        return t < r.Warning ? (BurstPhase.Warns, t / r.Warning, round) : t < r.Warning + r.Danger ? (BurstPhase.Bursts, (t - r.Warning) / r.Danger, round) : (BurstPhase.Rests, (t - r.Warning - r.Danger) / r.Rest, round);
    }
}

public sealed partial class DungeonPlan
{
    private readonly List<DenGauntlet> _gauntlets = []; private readonly List<DenTheme> _themes = [];
    public IReadOnlyList<DenGauntlet> Gauntlets => _gauntlets;
    public IReadOnlyList<DenTheme> Themes => _themes;
    public DenGauntlet? GauntletIn(int room) => _gauntlets.Find(g => g.Room.Number == room);
    public DenTheme? ThemeIn(int room) => _themes.Find(t => t.Room == room);

    /// <summary>One on every floor but the last, in the ordinary room with the longest way through it. A dungeon of one floor may have one too.</summary>
    private void SetGauntlets(GauntletRules r)
    {
        if (r.Lines == 0) return; var last = _rooms[^1].Floor; var way = new HashSet<int>(); for (var at = CoreRoom!.Number; at >= 0; at = _rooms[at].Before) way.Add(at);
        for (var f = 0; f <= last; f++)
        {
            if (last == 0 ? Draw("den.gauntlet", 0) >= r.OnOneFloor : f == last) continue; DenGauntlet? best = null; var longest = 0.0;
            foreach (var room in _rooms.Where(q => q.Floor == f && way.Contains(q.Number) && Ordinary(q)))
            {
                var into = Between(room.Before, room.Number); var on = _halls.Find(h => h.From == room.Number && way.Contains(h.To))!; double vx = on.AX - into.BX, vz = on.AZ - into.BZ, far = Math.Sqrt(vx * vx + vz * vz); if (far <= longest) continue;
                longest = far; var lines = Math.Clamp((int)(far / 2.2) - 1, 2, r.Lines); var apart = far / (lines + 1);   // where the way is short, two lines leave more room to stand than three
                best = new(room, into.BX, into.BZ, vx / far, vz / far, [.. Enumerable.Range(1, lines).Select(i => i * apart)], Math.Min(1.4, apart * .45));
            }
            if (best is not null) _gauntlets.Add(best);
        }
    }

    private static bool Ordinary(DenRoom r) => r.Kind is DenRoomKind.Chamber or DenRoomKind.Hall or DenRoomKind.Ambush;

    /// <summary>Show the core's aspect in some of the chambers and halls, always beside the ways between the doors and away from whoever stands there.</summary>
    private void Theme(ThemeRules r)
    {
        if (!r.Sights.TryGetValue(Aspect!, out var sight)) return;
        foreach (var room in _rooms.Where(q => q.Kind is DenRoomKind.Chamber or DenRoomKind.Hall && GauntletIn(q.Number) is null))
        {
            if (Draw("den.theme", room.Number) >= r.Rooms) continue; if (sight is DenSight.Gusts or DenSight.Bright or DenSight.Unlit or DenSight.Still) { _themes.Add(new(room.Number, sight, [])); continue; }
            var (radius, most) = sight switch { DenSight.Lava => (1.8, 2), DenSight.Shallows => (2.6, 2), DenSight.Spores => (2.2, 2), _ => (.6, 4) }; var spots = new List<DenSpot>();
            double w = room.Wide / 2, d = room.Deep / 2; var doors = _halls.Where(h => h.From == room.Number || h.To == room.Number).Select(h => h.From == room.Number ? (X: h.AX, Z: h.AZ) : (X: h.BX, Z: h.BZ)).ToList();
            // Pools and clouds lie along the walls, pillars stand free, so that there is always a way around.
            var where = sight == DenSight.Pillars ? from sx in (int[])[-1, 1] from sz in (int[])[-1, 1] select (X: sx * w * .5, Z: sz * d * .5) : from sx in (int[])[-1, 1] from z in (double[])[-d + radius, -d / 2, 0, d / 2, d - radius] select (X: sx * (w - radius), Z: z); var n = 0;
            foreach (var (x, z) in where.Select(s => (s.X, s.Z, By: Draw("den.theme.spot", room.Number * 20 + n++))).OrderBy(s => s.By).Select(s => (room.X + s.X, room.Z + s.Z)))
            {
                if (spots.Count == most) break; var clear = radius + 1; var spot = new DenSpot(x, z, radius); if (spots.Exists(s => spot.Holds(s.X, s.Z, s.Radius + 1.5))) continue;
                if (doors.Exists(a => Near(spot, a.X, a.Z, room.X, room.Z) < clear || doors.Exists(b => Near(spot, a.X, a.Z, b.X, b.Z) < clear))) continue;
                if (_groups.Exists(g => g.Room == room.Number && g.Spots.Any(s => spot.Holds(s.X, s.Z, 1))) || _finds.Exists(f => f.Room == room.Number && spot.Holds(f.X, f.Z, 1.2))) continue; spots.Add(spot);
            }
            if (spots.Count > 0) _themes.Add(new(room.Number, sight, spots));
        }
    }

    /// <summary>How near a straight way comes to the middle of a spot.</summary>
    private static double Near(DenSpot s, double ax, double az, double bx, double bz) { double vx = bx - ax, vz = bz - az, far = vx * vx + vz * vz, t = far < .01 ? 0 : Math.Clamp(((s.X - ax) * vx + (s.Z - az) * vz) / far, 0, 1), dx = ax + vx * t - s.X, dz = az + vz * t - s.Z; return Math.Sqrt(dx * dx + dz * dz); }

    /// <summary>The group of a room, if it is one of the core's aspect.</summary>
    private Dweller? OfAspect(ContentSet c, ThemeRules r, int room, IReadOnlyList<Dweller> living)
    {
        if (Draw("den.of", room) >= r.Groups || !r.Creatures.TryGetValue(Aspect!, out var ids)) return null; var tiers = c.Areas.Rules.Inside[Core!];
        var kinds = ids.Select(id => c.Creatures[id]).Where(x => tiers.Contains(x.Tier)).Select(x => new Dweller(x, living[0].Lowest, living[0].Highest)).ToList(); return kinds.Count == 0 ? null : Pick(c, kinds, Draw("den.kind", room));
    }

    /// <summary>What nobody walks through in a room: the core's stand, the stones of a puzzle, pillars, pools and clouds. Water is only wet, so nobody minds it.</summary>
    private IReadOnlyList<DenSpot> InTheWay(int room) => _rooms[room].Kind == DenRoomKind.Core ? [new(_rooms[room].X, _rooms[room].Z, 1.4)] : PuzzleIn(room) is { Kind: PuzzleKind.Stones } puzzle ? [.. puzzle.Spots.Select(s => new DenSpot(s.X, s.Z, .45))] : ThemeIn(room) is { Sight: not DenSight.Shallows } theme ? theme.Spots : [];

    /// <summary>The next step of the shortest way across a room, around whatever is in it.</summary>
    private (double X, double Z) Around(int room, double x, double z, double toX, double toZ)
    {
        const double Close = .4, Past = .9; const int Points = 8; var r = _rooms[room]; var there = InTheWay(room); if (there.Count == 0) return (toX, toZ);
        // Whoever stands in one of them, or has to get to somebody who does, takes no notice of it.
        var spots = there.Where(s => !s.Holds(x, z, Close) && !s.Holds(toX, toZ, Close)).ToList(); bool Clear(double ax, double az, double bx, double bz) => !spots.Exists(s => Near(s, ax, az, bx, bz) < s.Radius + Close); if (Clear(x, z, toX, toZ)) return (toX, toZ);
        List<(double X, double Z)> at = [(toX, toZ)]; foreach (var s in spots) for (var i = 0; i < Points; i++) { var (sin, cos) = Eighth(i); double px = s.X + cos * (s.Radius + Past), pz = s.Z + sin * (s.Radius + Past); if (r.Holds(px, pz, .5) && !spots.Exists(o => o.Holds(px, pz, Close))) at.Add((px, pz)); }
        // From the goal back to where one stands, so that the last step found is the first one to take.
        var far = new double[at.Count]; var after = new int[at.Count]; var done = new bool[at.Count]; Array.Fill(far, double.MaxValue); far[0] = 0; var next = -1; var least = double.MaxValue;
        for (var n = 0; n < at.Count; n++)
        {
            var i = -1; for (var j = 0; j < at.Count; j++) if (!done[j] && far[j] < double.MaxValue && (i < 0 || far[j] < far[i])) i = j; if (i < 0) break; done[i] = true;
            var here = far[i] + Off(at[i], (x, z)); if (here < least && Clear(at[i].X, at[i].Z, x, z)) { least = here; next = i; }
            for (var j = 0; j < at.Count; j++) if (!done[j] && far[i] + Off(at[i], at[j]) is var sum && sum < far[j] && Clear(at[i].X, at[i].Z, at[j].X, at[j].Z)) { far[j] = sum; after[j] = i; }
        }
        // Whoever is as good as there goes for the one after it, or they would stop.
        return next < 0 ? (toX, toZ) : Off(at[next], (x, z)) < .35 ? at[after[next]] : at[next];
        static double Off((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        static (double Sin, double Cos) Eighth(int i) { const double Half = 0.70710678118654752; return i switch { 0 => (0, 1), 1 => (Half, Half), 2 => (1, 0), 3 => (Half, -Half), 4 => (0, -1), 5 => (-Half, -Half), 6 => (-1, 0), _ => (-Half, Half) }; }
    }
}
