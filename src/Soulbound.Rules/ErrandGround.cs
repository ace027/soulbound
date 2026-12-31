namespace Soulbound.Rules;

/// <summary>Where the errands of a world's towns take place. It follows from the land alone, and each town is worked out when somebody first asks. In the meters of <see cref="WorldGround"/>.</summary>
public sealed class ErrandGround
{
    private const double Step = 14, Close = 36;
    private readonly ContentSet _c;
    private readonly WorldGround _g;
    private readonly WorldLife? _life;
    private readonly ErrandReach _r;
    private readonly ulong _seed;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Lazy<Dictionary<string, (double X, double Z)>>> _towns = [];

    public ErrandGround(ContentSet content, WorldGround ground, WorldLife? life) { _c = content; _g = ground; _life = life; _r = content.Quests.Towns.Reach; _seed = ground.World.Facts.Seed; }

    /// <summary>Where a spot of an errand is.</summary>
    public (double X, double Z)? At(TownErrand e, string spot)
    {
        var def = e.Def.Spots[spot]; return Of(e.Town).TryGetValue($"{e.Def.Id}.{def.At}", out var m) ? (m.X + def.X, m.Z + def.Z) : null;
    }

    /// <summary>Whether this town has ground for it. On a small island there can be too little.</summary>
    public bool Has(TownErrand e) => e.Def.Spots.Values.All(s => Of(e.Town).ContainsKey($"{e.Def.Id}.{s.At}"));

    /// <summary>The middle of every place around a town, by the errand and which of its places it is. The first time takes a moment, so a game asks for it beside the play, and then only looks whether it is <see cref="Known"/>.</summary>
    public IReadOnlyDictionary<string, (double X, double Z)> Of(string town) => _towns.GetOrAdd(town, t => new(() => Find(t))).Value;
    public bool Known(string town) => _towns.TryGetValue(town, out var it) && it.IsValueCreated;

    /// <summary>No place of an errand is farther from its town than this.</summary>
    public double Farthest => _r.To * 1.5 + 200;
    /// <summary>Whether the foes of any errand of this town come so near to a place, now or on another day.</summary>
    public bool FoesNear(string town, double x, double z, double within) => _c.Quests.Towns.Errands.Any(e => e.Foes.Select(f => e.Spots[f.At]).Any(s => Of(town).TryGetValue($"{e.Id}.{s.At}", out var m) && Off(m.X + s.X - x, m.Z + s.Z - z) < within));

    private Dictionary<string, (double X, double Z)> Find(string town)
    {
        var found = new Dictionary<string, (double X, double Z)>(); if (_g.Places.FirstOrDefault(p => p.Id == town) is not { } home) return found;
        var most = _r.To * 1.5 + 200; var others = _g.Places.Where(p => p != home && Off(p.X - home.X, p.Z - home.Z) < most + p.Radius).ToList(); var taken = new List<(double X, double Z)>();
        List<(double X, double Z)> wild = _life is null ? [] : [.. _life.Groups.Where(g => Off(g.X - home.X, g.Z - home.Z) < most).Select(g => (g.X, g.Z))], snares = _life is null ? [] : [.. _life.Snares.Where(s => Off(s.X - home.X, s.Z - home.Z) < most).Select(s => (s.X, s.Z))];
        var jetties = _g.Boats.SelectMany(b => new[] { b.A, b.B }).Where(j => Off(j.X - home.X, j.Z - home.Z) < most).Select(j => (j.X, j.Z)).ToList();
        // Every spot that would do, looked at once. What stands beside a road comes first, because there are few of them.
        var spots = new List<(double X, double Z, double Off, double Wild, bool Own)>(); var wide = (int)(_r.To * 1.5 / Step);
        for (var i = -wide; i <= wide; i++) for (var j = -wide; j <= wide; j++)
            {
                double x = home.X + i * Step, z = home.Z + j * Step, off = Off(i * Step, j * Step); if (off < _r.From || off > _r.To * 1.5 || _g.WayGap(x, z, _r.Road) is not { } gap || gap < _r.Near + _r.Room || _g.AreaAt(x, z) is not { } area || !Within(x, z)) continue;
                var clear = wild.Count == 0 ? 999 : wild.Min(o => Off(o.X - x, o.Z - z)); if (clear < Close || !Lies(x, z, 0, null, "out") || !FromRoad(x, z)) continue; spots.Add((x, z, off, clear, area.Id == town));
            }
        foreach (var def in _c.Quests.Towns.Errands)
        {
            if (def.Spots.Count == 0) continue; var stream = SeedDraw.Bits(_seed, $"errand.{town}.{def.Id}", 0); Dictionary<string, (double X, double Z)>? at = null; var fits = spots.Where(p => def.Spots.Values.Where(s => s.At == "out").All(s => _g.Standable(p.X + s.X, p.Z + s.Z))).Select((p, n) => (Spot: p, By: SeedDraw.Bits(stream, "spot", (long)Math.Round((p.X - home.X) / Step) * 1000 + (long)Math.Round((p.Z - home.Z) / Step)))).OrderBy(p => p.By).Select(p => p.Spot).ToList();
            var roles = def.Spots.Values.Select(s => s.At).Where(a => a != "out").Distinct().OrderByDescending(a => a, StringComparer.Ordinal).ToList();
            // On narrow ground they lie closer together, then farther out, then beyond the haven's own area. Where even that leaves nothing, two of them share a place.
            foreach (var (apart, to, own) in ((double, double, bool)[])[(_r.Apart, _r.To, true), (Close, _r.To, true), (Close, _r.To * 1.5, true), (Close, _r.To * 1.5, false), (0, _r.To * 1.5, false)])
            {
                var before = taken; if (apart == 0) taken = [];
                // Where nobody could walk there in two ways is no goal for somebody who has to be brought there.
                foreach (var p in fits.Where(p => p.Off <= to && p.Wild >= apart && (p.Own || !own) && !taken.Exists(o => Off(o.X - p.X, o.Z - p.Z) < apart)).Take(roles.Count == 0 ? 1 : 12))
                {
                    var all = new Dictionary<string, (double X, double Z)> { ["out"] = (p.X, p.Z) }; taken.Add((p.X, p.Z)); foreach (var role in roles) if (OnTheWay(home, (p.X, p.Z), role, def) is { } way) { taken.Add(way); all[role] = way; }
                    if (all.Count > roles.Count) { at = all; break; } taken.RemoveRange(taken.Count - all.Count, all.Count);
                }
                if (apart == 0) taken = [.. before, .. taken];
                if (at is not null) break;
            }
            foreach (var (role, spot) in at ?? []) found[$"{def.Id}.{role}"] = spot;
        }
        return found;

        // With all its ground in the town's own land.
        bool Within(double x, double z) => _g.LandAt(x, z) == home.Land && Around.All(a => _g.LandAt(x + a.X * _r.Room, z + a.Z * _r.Room) == home.Land);

        // Level, dry and with nothing else around it.
        bool Lies(double x, double z, double apart, ErrandDef? def, string role)
        {
            if (taken.Exists(o => Off(o.X - x, o.Z - z) < apart) || wild.Exists(o => Off(o.X - x, o.Z - z) < apart) || snares.Exists(o => Off(o.X - x, o.Z - z) < _r.Room + 14) || jetties.Exists(o => Off(o.X - x, o.Z - z) < 45) || others.Exists(p => Off(p.X - x, p.Z - z) < p.Radius + 30)) return false;
            if (!_g.Standable(x, z)) return false; foreach (var (dx, dz) in Around) if (!_g.Standable(x + dx * _r.Room, z + dz * _r.Room) || !_g.Standable(x + dx * _r.Room / 2, z + dz * _r.Room / 2)) return false;
            return def is null || def.Spots.Values.Where(s => s.At == role).All(s => _g.Standable(x + s.X, z + s.Z));
        }

        // Halfway along the straight line to the goal, or well to the side of that.
        (double X, double Z)? OnTheWay(WorldPlace home, (double X, double Z) goal, string role, ErrandDef def)
        {
            double dx = goal.X - home.X, dz = goal.Z - home.Z, far = Off(dx, dz); dx /= far; dz /= far; var walls = home.Radius + 25; var side = SeedDraw.Share(_seed, $"errand.{town}.{def.Id}.side", 0) < .5 ? 1 : -1; var middle = Math.Max(walls, far * .6); var may = new List<(double Worth, double X, double Z)>();
            for (var along = walls; along <= far - 45; along += 9) for (var over = -20; over <= 20; over++)
                {
                    var off = over * 9.0; if (role == "between" ? Math.Abs(off) > 27 : Math.Abs(off) < 80) continue; var worth = Math.Abs(along - middle) + (role == "between" ? 2 * Math.Abs(off) : Math.Abs(Math.Abs(off) - 100) + (off * side > 0 ? 0 : 60));
                    may.Add((worth, home.X + dx * along - dz * off, home.Z + dz * along + dx * off));
                }
            var tries = 0; foreach (var (_, x, z) in may.OrderBy(m => m.Worth)) if (Within(x, z) && Lies(x, z, Close, def, role)) { if (Joined((x, z), goal)) return (x, z); if (++tries == 20) break; }
            return null;
        }
    }

    private static readonly (double X, double Z)[] Around = [(1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7)];

    /// <summary>Beside a road or trail, and with a straight way there on foot.</summary>
    private bool FromRoad(double x, double z)
    {
        if (_g.WayGap(x, z, _r.Road) is not { } gap || gap < _r.Near + _r.Room) return false;
        for (var i = 0; i < 24; i++) { var (dx, dz) = Turn(i); if (_g.WayGap(x + dx * gap, z + dz * gap) < 4 && Straight(x, z, x + dx * gap, z + dz * gap)) return true; }
        return false;
    }

    // A circle without a sine: 24 directions from the sides of a square.
    private static (double X, double Z) Turn(int i) { double t = i % 6 / 3.0 - 1, l = Math.Sqrt(1 + t * t); return (i / 6) switch { 0 => (1 / l, t / l), 1 => (-t / l, 1 / l), 2 => (-1 / l, -t / l), _ => (t / l, -1 / l) }; }

    private bool Straight(double ax, double az, double bx, double bz) { var parts = (int)Math.Ceiling(Off(bx - ax, bz - az) / 2); for (var i = 0; i <= parts; i++) if (!_g.Standable(ax + (bx - ax) * i / Math.Max(1, parts), az + (bz - az) * i / Math.Max(1, parts))) return false; return true; }

    /// <summary>Whether one can walk from one to the other without a long way around.</summary>
    private bool Joined((double X, double Z) a, (double X, double Z) b)
    {
        const double Step = 6; if (Straight(a.X, a.Z, b.X, b.Z)) return true; var seen = new HashSet<(int, int)> { (0, 0) }; var open = new PriorityQueue<(int X, int Z), (double, int)>(); open.Enqueue((0, 0), (0, 0));
        while (seen.Count < 1500 && open.TryDequeue(out var at, out _)) foreach (var (dx, dz) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                var to = (X: at.X + dx, Z: at.Z + dz); double x = a.X + to.X * Step, z = a.Z + to.Z * Step; if (!seen.Add(to) || !Straight(x - dx * Step, z - dz * Step, x, z)) continue; var left = Off(b.X - x, b.Z - z); if (left < Step * 1.5 && Straight(x, z, b.X, b.Z)) return true; open.Enqueue(to, (left, seen.Count));
            }
        return false;
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
}
