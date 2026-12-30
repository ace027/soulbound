namespace Soulbound.Rules;

/// <summary>One end of a boat's way: a jetty that begins at a spot on the shore and leads out over the water.</summary>
/// <param name="FaceX">Out to sea.</param>
/// <param name="Height">How high its planks lie.</param>
/// <param name="Level">How far out they stay that high.</param>
public sealed record BoatLanding(string Place, double X, double Z, double FaceX, double FaceZ, double Height, double Length, double Level = 12)
{
    /// <summary>Where the boat lies, at the end of the jetty.</summary>
    public (double X, double Z) Berth => (X + FaceX * (Length + 3), Z + FaceZ * (Length + 3));
    /// <summary>How high the boat's deck lies, and so the last planks.</summary>
    public const double Deck = 1.5;
    /// <summary>How high the planks lie so many meters out. After the level ones they lead down to the boat.</summary>
    public double Planks(double along) => Height + (Deck - Height) * Math.Clamp((along - Level) / (Length - 4 - Level), 0, 1);
    /// <summary>A spot on the planks, so many meters out.</summary>
    public (double X, double Z) On(double along) => (X + FaceX * along, Z + FaceZ * along);
}

/// <summary>A boat that goes to and fro: one of the world's ferries between two towns, or the one from Gullhaven to the lair in the sea.</summary>
/// <param name="From">The place the first landing belongs to.</param>
/// <param name="Line">The way over the water, from one berth to the other. It keeps clear of the land.</param>
public sealed record BoatWay(string Id, string From, string To, BoatLanding A, BoatLanding B, IReadOnlyList<(double X, double Z)> Line, bool Lair)
{
    public double Meters { get; } = Line.Zip(Line.Skip(1), (a, b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z))).Sum();
}

/// <summary>A rock of the ring around a lair in the sea, or a wreck that lies in it.</summary>
public readonly record struct LairRock(double X, double Z, double Radius, double Top);

// Where boats land and how they go, and the ring of rocks around a lair in open water.
public sealed partial class WorldGround
{
    public const string Jetty = "jetty.";
    private const double JettyRadius = 7, JettyHeight = 2.2, Quiet = 2.6;   // the last is how many map cells lie between a jetty and any other place
    private readonly List<(string Id, WorldPlace From, WorldPlace To, WorldPlace A, WorldPlace? B, int[] Water)> _drafts = [];

    private readonly List<(WorldPlace At, double X, double Z)> _seaward = [];
    private const double HighestJetty = 10; private const int Elsewhere = 5;   // meters, and how many cells away from such a cliff to look
    private readonly List<int> _cliffs;

    /// <summary>The cells of the shore whose jetties lie too high, because the trail there can't come down far enough from a river's bridge or a mountain.</summary>
    private List<int> OnCliffs() => [.. Boats.SelectMany(b => b.Lair ? new[] { b.A } : [b.A, b.B]).Where(j => j.Height > HighestJetty).Select(j => Index(SpotAt(j.X, j.Z)))];

    /// <summary>The world's boats. Every jetty has a trail to its town.</summary>
    public IReadOnlyList<BoatWay> Boats { get; private set; } = [];

    // ---- the lair in the sea ----------------------------------------------------------

    /// <summary>How deep the water inside the ring is, and how far the ring lies from the middle.</summary>
    public const double LairDepth = 7, LairWater = 20, LairRing = 32;
    private const double Shallow = .5, LairOut = 39, LairFades = 72; private const int Rocks = 9;
    private WorldPlace? _lair;

    /// <summary>The rocks of the ring. The first is the largest, and the boat lands there. One can walk from each to the next through shallow water, so nobody has to swim.</summary>
    public IReadOnlyList<LairRock> LairRocks { get; private set; } = [];
    /// <summary>Where three wrecks lie, along the inner edge of the ring, so that one can walk past them from rock to rock.</summary>
    public IReadOnlyList<LairRock> LairWrecks { get; private set; } = [];

    private void RingLair(WorldPlace lair, double towardX, double towardZ)
    {
        double dx = towardX - lair.X, dz = towardZ - lair.Z, way = Math.Max(1, Off(dx, dz)); dx /= way; dz /= way; double Share(string what, int n) => SeedDraw.Share(_world.Facts.Seed, what, n);
        // a turn of 20 degrees at a time and a small one after it need no sine, so every machine gets the same ring
        LairRock At(int steps, double lean, double far, double radius, double top)
        {
            double x = dx, z = dz; for (var i = 0; i < steps; i++) (x, z) = (x * .93969262 - z * .34202014, x * .34202014 + z * .93969262);
            double c = (1 - lean * lean) / (1 + lean * lean), s = 2 * lean / (1 + lean * lean); return new(lair.X + (x * c - z * s) * far, lair.Z + (x * s + z * c) * far, radius, top);
        }
        LairRocks = [.. Enumerable.Range(0, Rocks).Select(n => n == 0 ? At(0, 0, LairRing + 3, 9, 1.4) : At(2 * n, .1 * (Share("lair.turn", n) - .5), LairRing + 2 + 1.5 * Share("lair.far", n), 5.5 + 2 * Share("lair.size", n), 1 + .6 * Share("lair.top", n)))];
        LairWrecks = [.. new[] { 5, 9, 13 }.Select(n => At(n, 0, LairRing - 5, 5, 1.8))]; _lair = lair;
    }

    /// <summary>The seabed around the lair: deep in the middle, a ring of shallow water with rocks in it, and the open sea.</summary>
    private double Ring(double x, double z, double off, double h)
    {
        var floor = Mix(Mix(-LairDepth, -Shallow, Ease(LairWater - 1, LairWater + 5, off)), h, Ease(LairOut, LairFades, off));
        foreach (var r in LairRocks) if (Off(x - r.X, z - r.Z) is var d && d < r.Radius * 1.2) floor = Math.Max(floor, Mix(r.Top, floor, Ease(r.Radius * .6, r.Radius * 1.2, d)));
        return floor;
    }

    /// <summary>Before a jetty the shore falls to deep water, so that a boat can lie there.</summary>
    private static double Beach(double along, double off, double h, double height) => along <= 0 || off > 90 ? h : Math.Min(h, Mix(Mix(height - .3 * Math.Max(0, along - 9), -4, Ease(10, 34, along)), h, Ease(55, 90, off)));

    // ---- the boats --------------------------------------------------------------------

    /// <summary>Find a shore for every boat, before the ways are laid, so that each jetty gets a trail.</summary>
    private void PlanBoats(List<WorldPlace> places)
    {
        var towns = places.Where(p => p.Kind == PlaceKind.Haven).ToDictionary(p => p.Land); var shore = _grid.Distance(i => _land[i]); var bodies = Bodies();
        var sail = new double[_grid.Cells]; for (var i = 0; i < sail.Length; i++) sail[i] = _land[i] ? 0 : 1 + 30 * Math.Max(0, 3 - shore[i]);
        // the ground of a place on the shore reaches out into the water, and so do that of the hand-made patch and the rocks of the lair
        foreach (var p in places.Append(Patch))
        {
            var reaches = (p == Patch ? _rules.Patch.Fades : p.Radius * 2.4 + 30) + .5 * Cell; var at = SpotAt(p.X, p.Z); var cells = (int)(reaches / Cell) + 1;
            for (var y = Math.Max(0, at.Y - cells); y <= Math.Min(_h - 1, at.Y + cells); y++) for (var x = Math.Max(0, at.X - cells); x <= Math.Min(_w - 1, at.X + cells); x++) if (y * _w + x is var i && !_land[i] && Middle(i) is var (cx, cz) && Off(cx - p.X, cz - p.Z) is var off && off < reaches) sail[i] += 160 - 120 * off / reaches;
        }
        // where a river runs out into the sea it lies between banks of its own
        foreach (var i in _level.Keys) for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++) if (!_land[i] && i % _w + dx is >= 0 and var x && x < _w && i / _w + dy is >= 0 and var y && y < _h && !_land[y * _w + x]) sail[y * _w + x] += 40;
        var walk = new double[_grid.Cells]; for (var i = 0; i < walk.Length; i++) { var (x, z) = Middle(i); walk[i] = !_land[i] ? 0 : 1 + 20 * _world.Ground[i]; }

        var hill = new double[_grid.Cells]; for (var i = 0; i < hill.Length; i++) if (_land[i]) for (var dy = -2; dy <= 2; dy++) for (var dx = -2; dx <= 2; dx++) if (i % _w + dx is >= 0 and var x && x < _w && i / _w + dy is >= 0 and var y && y < _h) hill[i] = Math.Max(hill[i], Math.Max(0, _base[y * _w + x] - 4));
        // a trail can only come down so fast from the bridges over a high river
        var high = new double[_grid.Cells]; foreach (var (i, water) in _level) high[i] = water; var falls = _rules.SteepestWay * .5 * Cell;
        for (var round = 0; round < 2; round++) for (var k = 0; k < high.Length; k++) { var i = round == 0 ? k : high.Length - 1 - k; var back = round == 0 ? -1 : 1; if (i % _w + back is >= 0 and var x && x < _w) high[i] = Math.Max(high[i], high[i + back] - falls); if (i + back * _w is >= 0 and var y && y < high.Length) high[i] = Math.Max(high[i], high[y] - falls); }
        for (var i = 0; i < hill.Length; i++) hill[i] += 6 * Math.Max(0, high[i] - 1.5);

        /// The shore cell that is a short walk from the town and near to where the boat is bound for, and the water before it.
        (int Dry, int Wet)? Shore(WorldPlace town, int body, int wanted, double pull)
        {
            var far = _grid.Cheapest(walk, [Index(SpotAt(town.X, town.Z))]).Far; var over = _grid.Cheapest(sail, [wanted]).Far; (int, int)? best = null; var least = double.MaxValue;
            for (var i = 0; i < walk.Length; i++)
            {
                if (!_land[i] || !double.IsFinite(far[i])) continue; int x = i % _w, y = i / _w; if (x < 2 || y < 2 || x >= _w - 2 || y >= _h - 2) continue; var cost = far[i] + hill[i]; if (cost >= least) continue;   // rather a flat beach than a cliff
                var wet = -1; foreach (var j in (int[])[i - 1, i + 1, i - _w, i + _w]) if (!_land[j] && bodies[j] == body && (wet < 0 || shore[j] > shore[wet] || shore[j] == shore[wet] && Cells(j, wanted) < Cells(wet, wanted))) wet = j; if (wet < 0 || (cost += pull * over[wet]) >= least || _level.ContainsKey(i) || ((int[])[i - 1, i + 1, i - _w, i + _w]).Any(_level.ContainsKey)) continue;
                var (px, pz) = Middle(i); if (Off(px - Patch.X, pz - Patch.Z) < _rules.Patch.Fades + 20 || places.Exists(p => Off(p.X - px, p.Z - pz) < p.Radius + Quiet * Cell) || _cliffs.Exists(c => Cells(c, i) < Elsewhere)) continue; least = cost; best = (i, wet);
            }
            return best;
        }
        double Cells(int a, int b) => Off(a % _w - b % _w, a / _w - b / _w);
        WorldPlace Land(string id, WorldPlace town, int cell, int wet) { var (x, z) = Middle(cell); var p = new WorldPlace(id, PlaceKind.Jetty, town.Land, 1, x, z, JettyRadius) { Height = JettyHeight }; places.Add(p); var (wx, wz) = Middle(wet); var far = Off(wx - x, wz - z); _seaward.Add((p, (wx - x) / far, (wz - z) / far)); return p; }

        var n = 0;
        foreach (var r in _world.Roads.Where(r => r.Ferry))
        {
            n++; if (!towns.TryGetValue(r.From, out var from) || !towns.TryGetValue(r.To, out var to)) continue;
            var wet = r.Way.Select(Index).Where(i => !_land[i]).ToList(); if (wet.Count == 0) continue; var body = wet.GroupBy(i => bodies[i]).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key; wet = [.. wet.Where(i => bodies[i] == body)];
            if (Shore(from, body, wet[wet.Count / 2], .3) is not { } a || Shore(to, body, wet[wet.Count / 2], .3) is not { } b) continue; var water = _grid.Cheapest(sail, [a.Wet], until: [b.Wet]).To(b.Wet); if (water[0] != a.Wet) continue;
            _drafts.Add(($"ferry.{n}", from, to, Land($"{Jetty}{n}.a", from, a.Dry, a.Wet), Land($"{Jetty}{n}.b", to, b.Dry, b.Wet), water));
        }
        if (_lair is { } lair && towns.GetValueOrDefault(lair.Land) is { } harbor)
        {
            var end = Index(SpotAt(lair.X, lair.Z)); if (Shore(harbor, bodies[end], end, .3) is not { } a) return; var water = _grid.Cheapest(sail, [a.Wet], until: [end]).To(end);
            if (water[0] != a.Wet) return; var (hx, hz) = water.Select(Middle).Last(p => Off(p.X - lair.X, p.Z - lair.Z) > LairFades); RingLair(lair, hx, hz);   // the large rock is on the side from which the boat comes
            _drafts.Add(("boat.lair", harbor, lair, Land($"{Jetty}lair", harbor, a.Dry, a.Wet), null, water));
        }
    }

    /// <summary>Which cells of water belong together.</summary>
    private int[] Bodies()
    {
        var body = new int[_grid.Cells]; var open = new Stack<int>(); var next = 0;
        for (var i = 0; i < body.Length; i++)
        {
            if (_land[i] || body[i] != 0) continue; body[i] = ++next; open.Push(i);
            while (open.TryPop(out var c)) foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) if (c % _w + dx is >= 0 and var x && x < _w && c / _w + dy is >= 0 and var y && y < _h && y * _w + x is var j && !_land[j] && body[j] == 0) { body[j] = next; open.Push(j); }
        }
        return body;
    }

    /// <summary>Once the land lies as it does: how long each jetty is, and the line of each boat.</summary>
    private void Moor()
    {
        var boats = new List<BoatWay>();
        foreach (var (id, from, to, a, b, water) in _drafts)
        {
            var first = Moored(a, water); BoatLanding last;
            if (b is not null) last = Moored(b, [.. water.Reverse()]);
            else { var r = LairRocks[0]; double dx = r.X - to.X, dz = r.Z - to.Z, d = Off(dx, dz); last = Reaching(to.Id, r.X, r.Z, dx / d, dz / d, r.Top); }
            var ends = (first.Berth, last.Berth); var line = new List<(double X, double Z)> { ends.Item1 };
            line.AddRange(water.Select(Middle).Where(p => Off(p.X - ends.Item1.X, p.Z - ends.Item1.Z) > 45 && Off(p.X - ends.Item2.X, p.Z - ends.Item2.Z) > 45 && (b is not null || Off(p.X - to.X, p.Z - to.Z) > LairFades))); line.Add(ends.Item2);
            for (var round = 0; round < 3; round++) { var soft = new List<(double X, double Z)> { line[0] }; for (var i = 1; i < line.Count; i++) { var (p, q) = (line[i - 1], line[i]); soft.Add((p.X * .75 + q.X * .25, p.Z * .75 + q.Z * .25)); soft.Add((p.X * .25 + q.X * .75, p.Z * .25 + q.Z * .75)); } soft.Add(line[^1]); line = soft; }
            boats.Add(new(id, from.Id, to.Id, first, last, line, b is null));
        }
        Boats = boats;
    }

    /// <summary>A jetty points to where the water gets deep soonest, and rather toward where the boat goes.</summary>
    private BoatLanding Moored(WorldPlace at, int[] water)
    {
        var (gx, gz) = Middle(water[Math.Min(4, water.Length - 1)]); double wx = gx - at.X, wz = gz - at.Z, w = Math.Max(1, Off(wx, wz)); var best = (X: wx / w, Z: wz / w); var least = double.MaxValue;
        var (_, sx, sz) = _seaward.Find(s => ReferenceEquals(s.At, at)); foreach (var (x, z) in Around16) if (x * sx + z * sz > .6) { var score = Height(at.X + x * 22, at.Z + z * 22) + Height(at.X + x * 40, at.Z + z * 40) + Height(at.X + x * 55, at.Z + z * 55) - 6 * (x * wx + z * wz) / w; if (score < least) (least, best) = (score, (x, z)); }
        return Reaching(at.Id, at.X, at.Z, best.X, best.Z, at.Height);
    }
    private static readonly (double X, double Z)[] Around16 = [.. new[] { (1.0, 0.0), (.92387953, .38268343), (.70710678, .70710678), (.38268343, .92387953) }.SelectMany(v => new[] { v, (-v.Item2, v.Item1), (-v.Item1, -v.Item2), (v.Item2, -v.Item1) })];

    private BoatLanding Reaching(string place, double x, double z, double fx, double fz, double high)
    {
        var length = 12.0; while (length < 70 && Height(x + fx * length, z + fz * length) > -2.4) length++; for (var d = 0; d < 20; d += 2) high = Math.Max(high, Height(x + fx * d, z + fz * d)); var way = new BoatLanding(place, x, z, fx, fz, Math.Max(high, 1.2) + .1, length + 1);
        for (; way.Level < 40 && Buried(way); way = way with { Level = way.Level + 2, Length = Math.Max(way.Length, way.Level + 6 + (way.Height - BoatLanding.Deck) / .6) }) { }
        return way;
        bool Buried(BoatLanding w) { for (var d = 0.0; d <= w.Length; d++) if (Height(x + fx * d, z + fz * d) > w.Planks(d) + .2) return true; return false; }
    }
}
