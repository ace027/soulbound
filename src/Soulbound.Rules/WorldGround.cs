namespace Soulbound.Rules;

public enum PlaceKind { Haven, Works, Wilds, Dungeon, Boss, Wellspring, Outpost, CaveMouth, Caves }

/// <summary>Somewhere to go, on level ground of its own. X runs east and Z south, in meters from the northwest corner of the map.</summary>
/// <param name="Land">The land it lies in, or "the_wellspring".</param>
/// <param name="Radius">How far the level ground reaches.</param>
public sealed record WorldPlace(string Id, PlaceKind Kind, string Land, int Tier, double X, double Z, double Radius)
{
    public double Height { get; internal set; }
}

/// <summary>A point on a road, a trail or a river. For a river the height is that of its water, and the width half of what it is from bank to bank.</summary>
public readonly record struct WayPoint(double X, double Z, double Height, double Width);

/// <summary>A road between towns, or a trail from a town to a place in its land.</summary>
public sealed record WorldWay(string From, string To, bool Road, IReadOnlyList<WayPoint> Line);

/// <summary>Where a way meets a river. The direction is that of the way, and the height that of the way as it reaches the banks.</summary>
public sealed record Ford(double X, double Z, double AlongX, double AlongZ, double Water, double Height, double RiverWidth, bool Road);

/// <summary>
/// A world's map as ground to walk on, in meters: hills, water, roads, trails and the places they lead to. The same seed gives the same ground on every machine, so it uses only + - * / and square roots, like the map.
/// It is made for the surface. Heights are above the sea, and the seabed is below 0.
/// </summary>
public sealed class WorldGround
{
    // How the picture looks. What is a rule stands in data/lands.json, under ground.
    private const double RoadHalf = 2.4, TrailHalf = 1.4, Shoulder = 34, Bank = .95, Ankle = .85, Dry = .3, Valley = 34, Reach = 48;

    private readonly SeededWorld _world; private readonly GroundRules _rules; private readonly MapGrid _grid; private readonly int _w, _h;
    private readonly double[] _base, _rough; private readonly bool[] _land; private readonly byte[] _nearest;
    private readonly Dictionary<int, double> _level = [], _wide = [];
    private readonly Dictionary<(int, int), List<Stretch>> _near = [];
    private readonly Dictionary<int, (double X, double Z)> _stands = []; private readonly ulong _seed; private readonly List<int[]> _waters;

    private readonly record struct Stretch(double Ax, double Az, double Bx, double Bz, double Ha, double Hb, double Wa, double Wb, bool Water, bool Road);

    public SeededWorld World => _world;
    /// <summary>Meters from one cell of the map to the next.</summary>
    public double Cell { get; }
    public double Width => _w * Cell;
    public double Depth => _h * Cell;
    public IReadOnlyList<WorldPlace> Places { get; }
    public IReadOnlyList<WorldWay> Ways { get; }
    public IReadOnlyList<IReadOnlyList<WayPoint>> Rivers { get; }
    public IReadOnlyList<Ford> Fords { get; }
    /// <summary>The ground that was made by hand. The map keeps its rivers and ways out of it.</summary>
    public WorldPlace Patch { get; }

    public WorldGround(LandSet set, SeededWorld world)
    {
        _world = world; _rules = set.Rules.Ground; _w = world.Width; _h = world.Height; _grid = new(_w, _h); _seed = SeedDraw.Bits(world.Facts.Seed, "ground", 0);
        Cell = world.MinutesPerCell * _rules.MetersPerMinute;
        _land = [.. world.LandOf.Select(l => l != SeededWorld.NoLand)]; var shore = _grid.Distance(i => _land[i]);
        _base = new double[_grid.Cells]; _rough = new double[_grid.Cells];
        for (var i = 0; i < _base.Length; i++)
        {
            _base[i] = _land[i] ? world.Ground[i] * _rules.PeakMeters : -Math.Min(40, 4 + 5 * shore[i]);
            var t = world.LandOf[i] < world.Heart ? set[world.Lands[world.LandOf[i]].Id].Terrain : new LandTerrain();
            _rough[i] = !_land[i] ? 2 : (5 + 45 * t.Peaks + 60 * t.Hills + 26 * world.Range[i]) * (1 - .8 * t.Flat);
        }
        _nearest = Nearest();

        var home = world[_rules.Patch.Land].Haven; var (hx, hz) = Middle(home);
        Patch = new("patch", PlaceKind.Haven, _rules.Patch.Land, 1, hx, hz, _rules.Patch.Radius) { Height = Math.Max(_rules.Patch.LeastHeight, Smooth(_base, hx, hz)) };
        var rivers = _waters = LetRiversRun(); foreach (var line in rivers) Lay([.. Curve(line, _level, _wide)], true, false);
        Rivers = [.. rivers.Select(r => (IReadOnlyList<WayPoint>)Curve(r, _level, _wide))];

        var places = new List<WorldPlace>(); var tiers = set.Rules;
        foreach (var land in world.Lands.Where(l => !l.Below)) foreach (var a in land.Areas) places.Add(Settle(a.Id, (PlaceKind)a.Kind, land.Id, a.Tier, a.At, a.Kind switch { AreaKind.Haven => 60, AreaKind.Works => 36, AreaKind.Wilds => 14, AreaKind.Dungeon => 22, _ => 42 }));
        places.Add(Settle(LandSet.Wellspring, PlaceKind.Wellspring, LandSet.Wellspring, tiers.WellspringTier, world.Wellspring, 60));
        foreach (var o in world.Outposts) places.Add(Settle(o.Id, PlaceKind.Outpost, o.Land, set[o.Copies].Tiers[(int)AreaKind.Wilds], o.At, 34));
        for (var i = 0; i < world.Mouths.Count; i++) places.Add(Settle($"cave_mouth.{i + 1}", PlaceKind.CaveMouth, world.Mouths[i].Land, set[world.Mouths[i].Land].Tiers[(int)AreaKind.Wilds], world.Mouths[i].Mouth, 12));
        for (var i = 0; i < world.Caves.Count; i++) if (!world.Outposts.Any(o => o.At == world.Caves[i].Mouth)) places.Add(Settle($"caves.{i + 1}", PlaceKind.Caves, world.Caves[i].Land, set[world.Caves[i].Land].Tiers[(int)AreaKind.Wilds], world.Caves[i].Mouth, 9));
        Places = places;

        Ways = LayWays(); Fords = FindFords();
    }

    // ---- asking about a spot --------------------------------------------------

    /// <summary>The middle of a map cell.</summary>
    public (double X, double Z) Middle(MapSpot at) => ((at.X + .5) * Cell, (at.Y + .5) * Cell);
    /// <summary>Where a road, trail or river passes through a cell. Never quite the middle, or they would all run along eight directions.</summary>
    private (double X, double Z) Middle(int cell) => _stands.TryGetValue(cell, out var place) ? place : ((cell % _w + .5 + .56 * (SeedDraw.Share(_world.Facts.Seed, "ground.x", cell) - .5)) * Cell, (cell / _w + .5 + .56 * (SeedDraw.Share(_world.Facts.Seed, "ground.z", cell) - .5)) * Cell);
    public MapSpot SpotAt(double x, double z) => new(Math.Clamp((int)(x / Cell), 0, _w - 1), Math.Clamp((int)(z / Cell), 0, _h - 1));

    /// <summary>How high the ground lies above the sea, riverbeds and seabed included.</summary>
    public double Height(double x, double z)
    {
        var ground = Smooth(_base, x, z); var h = ground + Math.Min(Smooth(_rough, x, z), 1 + .6 * Math.Abs(ground)) * Bumps(x, z);
        // the patch's own hills stand on this; it only has to meet the land around it
        if (Off(Patch.X - x, Patch.Z - z) is var gap && gap < _rules.Patch.Fades) h = Mix(Patch.Height + 3 * Bumps(x, z), h, Ease(Patch.Radius, _rules.Patch.Fades, gap));
        foreach (var p in Places) if (Off(p.X - x, p.Z - z) is var d && d < p.Radius * 2.4 + 30) h = Mix(p.Height, h, Ease(p.Radius, p.Radius * 2.4 + 30, d));
        if (!_near.TryGetValue(Square(x, z), out var here)) return h;
        double most = 0, sum = 0, weight = 0, river = double.MaxValue, level = 0, half = 0;   // land first, then the valley, the way through it, and last the water that cuts the way
        foreach (var s in here)
        {
            var (d, t) = From(s, x, z);
            if (s.Water) { if (d - (s.Wa + (s.Wb - s.Wa) * t) < river - half) { river = d; half = s.Wa + (s.Wb - s.Wa) * t; level = s.Ha + (s.Hb - s.Ha) * t; } continue; }
            var on = s.Road ? RoadHalf : TrailHalf; var share = 1 - Ease(on + 1, on + Shoulder, d); if (share <= 0) continue;
            var w = share / ((d + .5) * (d + .5)); sum += w * (s.Ha + (s.Hb - s.Ha) * t); weight += w; most = Math.Max(most, share);
        }
        if (river < half + Valley) h = Mix(level + Bank, h, Ease(half + 3, half + Valley, river));
        if (weight > 0) h = Mix(h, sum / weight, most); if (river < half + 14) h = Math.Max(h, level + Dry);
        if (river < half + 2) h = Mix(level - Ankle, h, Ease(half - 2, half + 2, river));
        return h;
    }

    /// <summary>How high the water stands here: a river's own level, 0 at sea, and nothing on dry ground.</summary>
    public double? Water(double x, double z)
    {
        double? found = null; var best = 2.0;
        if (_near.TryGetValue(Square(x, z), out var here)) foreach (var s in here) if (s.Water) { var (d, t) = From(s, x, z); d -= s.Wa + (s.Wb - s.Wa) * t; if (d < best) { best = d; found = s.Ha + (s.Hb - s.Ha) * t; } }
        var ground = Height(x, z); return found > ground ? found : ground < 0 ? 0 : null;
    }

    /// <summary>The land here, "the_wellspring", or the nearest land when this is water. Borders wander a little, so they don't follow the squares of the map.</summary>
    public string LandAt(double x, double z)
    {
        var spot = SpotAt(x + 22 * Bump(x / 70, z / 70, 11), z + 22 * Bump(x / 70, z / 70, 12)); var n = _nearest[spot.Y * _w + spot.X]; return n == _world.Heart ? LandSet.Wellspring : _world.Lands[n].Id;
    }

    /// <summary>The area this spot belongs to, or nothing at the Wellspring.</summary>
    public MapArea? AreaAt(double x, double z) => LandAt(x, z) is var land && land == LandSet.Wellspring ? null : _world.AreaAt(land, SpotAt(x, z));

    /// <summary>Meters to the middle of the nearest road or trail, or null when none is this near.</summary>
    public double? WayGap(double x, double z, double within = Reach)
    {
        var best = Gap(x, z, false); if (within <= Reach) return best < within ? best : null;
        // a line is noted in every square from which it is less than one reach away, so looking around one reach further finds it up to two
        foreach (var (dx, dz) in ((double, double)[])[(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)]) if (_near.TryGetValue(Square(x + dx * Reach, z + dz * Reach), out var here)) foreach (var s in here) if (!s.Water && From(s, x, z).Far is var d && !(d >= best)) best = d;
        return best < within ? best : null;
    }
    /// <summary>Meters to the bank of the nearest river, 0 in its water, or null when none is within about 48 m.</summary>
    public double? RiverGap(double x, double z) => Gap(x, z, true);

    private double? Gap(double x, double z, bool water)
    {
        double? best = null; if (!_near.TryGetValue(Square(x, z), out var here)) return null;
        foreach (var s in here) if (s.Water == water) { var (d, t) = From(s, x, z); if (water) d = Math.Max(0, d - (s.Wa + (s.Wb - s.Wa) * t)); if (d < Reach && !(d >= best)) best = d; }
        return best;
    }

    /// <summary>Whether a body can stand here: on dry ground that isn't too steep.</summary>
    public bool Standable(double x, double z, double width = 1)
    {
        var h = Height(x, z); return h > .3 && Water(x, z) is null && Math.Abs(Height(x + width, z) - Height(x - width, z)) < 1.4 * width && Math.Abs(Height(x, z + width) - Height(x, z - width)) < 1.4 * width;
    }

    // ---- water ----------------------------------------------------------------

    /// <summary>The map's rivers, always running down. Those that would cross the hand-made patch give way to its own river, which goes on from the patch to the next river or the sea.</summary>
    private List<int[]> LetRiversRun()
    {
        bool Within(int i, double far) { var (x, z) = Middle(i); return Off(x - Patch.X, z - Patch.Z) < far; }
        bool Inside(int i) => Within(i, _rules.Patch.Fades + 20);
        var lines = new List<int[]>();
        foreach (var r in _world.Rivers) { var cells = r.Select(s => s.Y * _w + s.X).ToArray(); var last = Array.FindLastIndex(cells, Inside); if (last < cells.Length - 1) lines.Add(cells[(last + 1)..]); else if (last < 0) lines.Add(cells); }
        lines = [.. lines.Where(l => l.Length > 3)];
        while (true)
        {
            var wet = new Dictionary<int, int>(); foreach (var l in lines) foreach (var c in l) wet[c] = wet.GetValueOrDefault(c) + 1;
            if (lines.RemoveAll(l => _land[l[^1]] && wet[l[^1]] < 2) == 0) break;   // it ran into the patch, or into one that did
        }
        double outX = _rules.Patch.RiverOut[0], outZ = _rules.Patch.RiverOut[1]; var from = Index(SpotAt(Patch.X + outX, Patch.Z + outZ)); var (nearX, nearZ) = Middle(from); var start = Math.Min(Off(outX, outZ), Off(nearX - Patch.X, nearZ - Patch.Z)) - 1.5 * Cell; _stands[from] = (Patch.X + outX, Patch.Z + outZ);   // at the rim of the map its cell is nearer than itself
        var used = lines.SelectMany(l => l).ToHashSet(); int[] own = [];
        {
            var cost = new double[_grid.Cells]; for (var i = 0; i < cost.Length; i++) cost[i] = Within(i, start) && i != from ? 0 : !_land[i] ? 1 : 1 + 60 * _world.Ground[i];
            var ways = _grid.Cheapest(cost, [from]); var to = -1; for (var i = 0; i < cost.Length; i++) if ((!_land[i] || used.Contains(i)) && !Inside(i) && double.IsFinite(ways.Far[i]) && (to < 0 || ways.Far[i] < ways.Far[to])) to = i;
            if (to >= 0) lines.Add(own = ways.To(to));
        }
        foreach (var l in lines) for (var k = 0; k < l.Length; k++) { var (x, z) = Middle(l[k]); _level[l[k]] = l == own && Inside(l[k]) ? Patch.Height - _rules.Patch.RiverDrop : _land[l[k]] ? Math.Max(.2, Smooth(_base, x, z) - 1.5) : 0; _wide[l[k]] = Math.Max(_wide.GetValueOrDefault(l[k]), 2.5 + Math.Min(4, .05 * k)); }
        if (own.Length > 0) _wide[own[0]] = _rules.Patch.RiverWidth;
        for (var moved = true; moved;)
        {
            moved = false;
            foreach (var l in lines) for (var k = 1; k < l.Length; k++) { if (_level[l[k]] > _level[l[k - 1]]) { _level[l[k]] = _level[l[k - 1]]; moved = true; } if (_wide[l[k]] < _wide[l[k - 1]]) { _wide[l[k]] = _wide[l[k - 1]]; moved = true; } }
        }
        return lines;
    }

    // ---- places and the ways to them --------------------------------------------

    /// <summary>A place stands beside the river, not in it, outside the hand-made patch, and lies as high as the land there.</summary>
    private WorldPlace Settle(string id, PlaceKind kind, string land, int tier, MapSpot at, double radius)
    {
        var (x, z) = Middle(at); if (kind == PlaceKind.Haven && land == Patch.Land) return new(id, kind, land, tier, x, z, radius) { Height = Patch.Height };
        var best = (X: x, Z: z); var least = double.MaxValue; var clear = Patch.Radius + radius + 40; var far = Off(x - Patch.X, z - Patch.Z) < clear ? 50 : 14;
        for (var i = -far; i <= far; i++) for (var j = -far; j <= far; j++)
            {
                double px = x + i * 22, pz = z + j * 22, off = Off(px - x, pz - z), wet = 0; if (off >= least || Off(px - Patch.X, pz - Patch.Z) < clear || kind != PlaceKind.Boss && !_land[Index(SpotAt(px, pz))]) continue;
                foreach (var (dx, dz) in ((double, double)[])[(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1), (.7, .7), (-.7, .7), (.7, -.7), (-.7, -.7), (.6, 0), (-.6, 0), (0, .6), (0, -.6), (.42, .42), (-.42, .42), (.42, -.42), (-.42, -.42), (.3, 0), (-.3, 0), (0, .3), (0, -.3)]) if (RiverGap(px + dx * radius, pz + dz * radius) is { } gap) wet = Math.Max(wet, 14 - gap);
                if (off + 60 * wet < least) { least = off + 60 * wet; best = (px, pz); }
            }
        return new(id, kind, land, tier, best.X, best.Z, radius) { Height = _land[Index(at)] ? Math.Max(3, Smooth(_base, best.X, best.Z)) : 1.5 };
    }

    private int Index(MapSpot at) => at.Y * _w + at.X;

    /// <summary>The map's roads, and a trail from each town to everything in its land. A new way goes along one that is there already.</summary>
    private List<WorldWay> LayWays()
    {
        var cost = new double[_grid.Cells]; var dry = _grid.Distance(i => _land[i]); var ground = _world.Ground;
        for (var i = 0; i < cost.Length; i++)
        {
            int x = i % _w, y = i / _w; double dx = ground[x < _w - 1 ? i + 1 : i] - ground[x > 0 ? i - 1 : i], dy = ground[y < _h - 1 ? i + _w : i] - ground[y > 0 ? i - _w : i], slope = Math.Sqrt(dx * dx + dy * dy) / 2;
            cost[i] = _land[i] ? 1 + 34 * slope + 9 * Math.Max(0, ground[i] - .42) + (_level.ContainsKey(i) ? 8 : 0) : dry[i] < 2 ? 25 : 0;
        }
        var plain = (double[])cost.Clone(); var routes = new List<(string From, string To, bool Road, int[] Cells)>(); var towns = Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Wellspring).ToDictionary(p => p.Land); int At(WorldPlace p) => Index(SpotAt(p.X, p.Z));
        foreach (var p in Places) _stands.TryAdd(At(p), (p.X, p.Z));
        void Route(WorldPlace a, WorldPlace b, bool road, IEnumerable<MapSpot>? along)
        {
            var now = cost; if (along is not null) { now = (double[])cost.Clone(); foreach (var s in along) for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++) if (s.X + dx >= 0 && s.X + dx < _w && s.Y + dy >= 0 && s.Y + dy < _h) { var i = (s.Y + dy) * _w + s.X + dx; now[i] = Math.Min(now[i], plain[i] * .4); } }
            var way = _grid.Cheapest(now, [At(a)], until: [At(b)]).To(At(b)); if (way[0] != At(a)) return; routes.Add((a.Id, b.Id, road, way)); foreach (var i in way) cost[i] = Math.Min(cost[i], plain[i] * .5);
        }
        foreach (var r in _world.Roads.Where(r => !r.Ferry && towns.ContainsKey(r.To))) Route(towns[r.From], towns[r.To], true, r.Way);
        foreach (var p in Places) if (!(p.Kind is PlaceKind.Haven or PlaceKind.Wellspring) && _land[Index(SpotAt(p.X, p.Z))]) Route(towns[p.Land], p, false, null);

        var heights = Grade(routes); foreach (var p in Places) if (heights.TryGetValue(At(p), out var h)) p.Height = h;
        var ends = Places.ToDictionary(p => p.Id); var ways = new List<WorldWay>();
        foreach (var (from, to, road, cells) in routes)
        {
            var line = Curve(cells, heights, null, road ? RoadHalf : TrailHalf); line[0] = line[0] with { X = ends[from].X, Z = ends[from].Z }; line[^1] = line[^1] with { X = ends[to].X, Z = ends[to].Z };
            foreach (var part in OutsideThePatch(line)) { Lay(part, false, road); ways.Add(new(from, to, road, part)); }
        }
        return ways;
    }

    private IEnumerable<WayPoint[]> OutsideThePatch(WayPoint[] line)
    {
        var part = new List<WayPoint>(); foreach (var p in line) { if (Off(p.X - Patch.X, p.Z - Patch.Z) >= Patch.Radius) part.Add(p); else { if (part.Count > 1) yield return [.. part]; part = []; } }
        if (part.Count > 1) yield return [.. part];
    }

    /// <summary>
    /// How high every way lies. It follows the land, but cuts into hills and fills hollows so that it is nowhere steeper than the rule allows. Where it crosses a river it comes down to the banks, and in a town or another place it is level.
    /// Halfway between the highest and the lowest line that keep to the slope is a line that does too, and so is one that is held to both.
    /// </summary>
    private Dictionary<int, double> Grade(List<(string, string, bool, int[] Cells)> routes)
    {
        var cells = routes.SelectMany(r => r.Cells).Distinct().Order().ToArray(); var number = cells.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i); var steep = _rules.SteepestWay * .6;   // some to spare, for what the curves and the river banks add
        var edges = cells.Select(_ => new List<(int To, double Rise)>()).ToArray();
        for (var i = 0; i < cells.Length; i++) foreach (var (dx, dy) in ((int, int)[])[(1, 0), (0, 1), (1, 1), (-1, 1)]) if (cells[i] % _w + dx is >= 0 and var x && x < _w && number.TryGetValue(cells[i] + dx + dy * _w, out var j)) { var (ax, az) = Middle(cells[i]); var (bx, bz) = Middle(cells[j]); var rise = steep * Off(bx - ax, bz - az); edges[i].Add((j, rise)); edges[j].Add((i, rise)); }
        double[] land = new double[cells.Length], fixedAt = new double[cells.Length]; Array.Fill(fixedAt, double.NaN);
        for (var i = 0; i < cells.Length; i++) { var (x, z) = Middle(cells[i]); land[i] = Math.Max(2.5, Smooth(_base, x, z)); if (_level.TryGetValue(cells[i], out var water)) fixedAt[i] = water + Bank; }
        foreach (var r in _waters) for (var k = 1; k < r.Length; k++)
            {
                int a = r[k - 1], b = r[k], c = a / _w * _w + b % _w, d = b / _w * _w + a % _w; if (c == a || c == b) continue;   // a way may slip between two cells of a river that lie corner to corner
                if (number.TryGetValue(c, out var i) && number.TryGetValue(d, out var j)) foreach (var q in (int[])[i, j]) if (double.IsNaN(fixedAt[q])) fixedAt[q] = _level[a] + Bank;
            }
        foreach (var p in Places)
        {
            if (!number.TryGetValue(Index(SpotAt(p.X, p.Z)), out var at)) continue; if (p.Kind == PlaceKind.Haven && p.Land == Patch.Land) land[at] = fixedAt[at] = Patch.Height;
            var level = p.Kind == PlaceKind.Haven && p.Land == Patch.Land ? Patch.Radius + Cell : p.Radius + .7 * Cell;
            for (var i = 0; i < cells.Length; i++) { var (x, z) = Middle(cells[i]); if (i != at && Off(x - p.X, z - p.Z) < level) { land[i] = land[at]; edges[at].Add((i, 0)); edges[i].Add((at, 0)); } }
        }
        double[] Spread(Func<int, double> start, double sign)
        {
            var best = Enumerable.Range(0, cells.Length).Select(start).ToArray(); var open = new PriorityQueue<int, (double, int)>(); for (var i = 0; i < best.Length; i++) if (double.IsFinite(best[i])) open.Enqueue(i, (sign * best[i], i));
            while (open.TryDequeue(out var i, out var key)) { if (key.Item1 > sign * best[i]) continue; foreach (var (j, rise) in edges[i]) if (sign * (best[i] + sign * rise) < sign * best[j]) { best[j] = best[i] + sign * rise; open.Enqueue(j, (sign * best[j], j)); } }
            return best;
        }
        double[] low = Spread(i => land[i], 1), high = Spread(i => land[i], -1), under = Spread(i => double.IsNaN(fixedAt[i]) ? double.PositiveInfinity : fixedAt[i], 1), over = Spread(i => double.IsNaN(fixedAt[i]) ? double.NegativeInfinity : fixedAt[i], -1);
        return Enumerable.Range(0, cells.Length).ToDictionary(i => cells[i], i => Math.Max(over[i], Math.Min(under[i], (low[i] + high[i]) / 2)));
    }

    private List<Ford> FindFords()
    {
        var found = new List<Ford>();
        foreach (var way in Ways) for (var i = 1; i < way.Line.Count; i++)
            {
                var (a, b) = (way.Line[i - 1], way.Line[i]); if (!_near.TryGetValue(Square((a.X + b.X) / 2, (a.Z + b.Z) / 2), out var here)) continue;
                foreach (var s in here)
                {
                    if (!s.Water) continue; double rx = b.X - a.X, rz = b.Z - a.Z, sx = s.Bx - s.Ax, sz = s.Bz - s.Az, cross = rx * sz - rz * sx; if (Math.Abs(cross) < 1e-9) continue;
                    double t = ((s.Ax - a.X) * sz - (s.Az - a.Z) * sx) / cross, u = ((s.Ax - a.X) * rz - (s.Az - a.Z) * rx) / cross; if (t is < 0 or > 1 || u is < 0 or > 1) continue;
                    double x = a.X + rx * t, z = a.Z + rz * t, length = Off(rx, rz); if (found.Exists(f => Off(f.X - x, f.Z - z) < 12)) continue;
                    found.Add(new(x, z, rx / length, rz / length, s.Ha + (s.Hb - s.Ha) * u, Math.Max(a.Height + (b.Height - a.Height) * t, s.Ha + (s.Hb - s.Ha) * u + Dry), s.Wa + (s.Wb - s.Wa) * u, way.Road));
                }
            }
        return found;
    }

    // ---- tools ------------------------------------------------------------------

    /// <summary>A soft line through a row of cells: between the middles of its steps, bent toward each cell.</summary>
    private WayPoint[] Curve(int[] cells, Dictionary<int, double> height, Dictionary<int, double>? width, double wide = 0)
    {
        WayPoint At(int k) { var (x, z) = Middle(cells[k]); return new(x, z, height[cells[k]], width?[cells[k]] ?? wide); }
        if (cells.Length < 2) return [At(0), At(0)]; var line = new List<WayPoint> { At(0) };
        for (var k = 1; k + 1 < cells.Length; k++)
        {
            WayPoint a = Half(At(k - 1), At(k)), b = At(k), c = Half(At(k), At(k + 1));
            var from = line.Count; for (var q = 0; q < 4; q++) { double t = q / 4.0, u = (1 - t) * (1 - t), v = 2 * t * (1 - t), w = t * t; line.Add(new(a.X * u + b.X * v + c.X * w, a.Z * u + b.Z * v + c.Z * w, a.Height * u + b.Height * v + c.Height * w, a.Width * u + b.Width * v + c.Width * w)); }
            if ((b.Height - a.Height) * (c.Height - b.Height) <= 0) continue;   // on a climb the bend is shorter than the corner, so the climb is spread over all of it
            double Step(int q) { var p = line[from + q]; var n = q < 3 ? line[from + q + 1] : c; return Off(n.X - p.X, n.Z - p.Z); }
            double all = Step(0) + Step(1) + Step(2) + Step(3), gone = 0; for (var q = 1; q < 4 && all > 0; q++) { gone += Step(q - 1); line[from + q] = line[from + q] with { Height = a.Height + (c.Height - a.Height) * gone / all }; }
        }
        line.Add(Half(At(cells.Length - 2), At(cells.Length - 1))); line.Add(At(cells.Length - 1)); return [.. line];
        static WayPoint Half(WayPoint a, WayPoint b) => new((a.X + b.X) / 2, (a.Z + b.Z) / 2, (a.Height + b.Height) / 2, (a.Width + b.Width) / 2);
    }

    private static (int, int) Square(double x, double z) => ((int)Math.Floor(x / Reach), (int)Math.Floor(z / Reach));

    /// <summary>Notes a line in every square from which it can be felt.</summary>
    private void Lay(WayPoint[] line, bool water, bool road)
    {
        for (var i = 1; i < line.Length; i++)
        {
            var (a, b) = (line[i - 1], line[i]); var s = new Stretch(a.X, a.Z, b.X, b.Z, a.Height, b.Height, a.Width, b.Width, water, road); var far = Reach + (water ? Math.Max(a.Width, b.Width) : 0);
            var (x0, z0) = Square(Math.Min(a.X, b.X) - far, Math.Min(a.Z, b.Z) - far); var (x1, z1) = Square(Math.Max(a.X, b.X) + far, Math.Max(a.Z, b.Z) + far);
            for (var x = x0; x <= x1; x++) for (var z = z0; z <= z1; z++) { if (!_near.TryGetValue((x, z), out var here)) _near[(x, z)] = here = []; if (!here.Contains(s)) here.Add(s); }
        }
    }

    private static (double Far, double Along) From(in Stretch s, double x, double z)
    {
        double lx = s.Bx - s.Ax, lz = s.Bz - s.Az, l = lx * lx + lz * lz, t = l == 0 ? 0 : Math.Clamp(((x - s.Ax) * lx + (z - s.Az) * lz) / l, 0, 1); return (Off(x - s.Ax - t * lx, z - s.Az - t * lz), t);
    }

    private byte[] Nearest()
    {
        var of = (byte[])_world.LandOf.Clone(); var open = new Queue<int>(); for (var i = 0; i < of.Length; i++) if (_land[i]) open.Enqueue(i);
        while (open.TryDequeue(out var i)) { int x = i % _w; if (x > 0) Take(i - 1, i); if (x < _w - 1) Take(i + 1, i); if (i >= _w) Take(i - _w, i); if (i < of.Length - _w) Take(i + _w, i); }
        return of;
        void Take(int j, int i) { if (of[j] == SeededWorld.NoLand) { of[j] = of[i]; open.Enqueue(j); } }
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private static double Mix(double a, double b, double t) => a + (b - a) * t;
    /// <summary>0 up to the first distance, 1 from the second on, and soft between them.</summary>
    private static double Ease(double from, double to, double at) { var t = Math.Clamp((at - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }

    /// <summary>The map's squares as one soft surface.</summary>
    private double Smooth(double[] of, double x, double z)
    {
        double gx = x / Cell - .5, gz = z / Cell - .5; int i = (int)Math.Floor(gx), j = (int)Math.Floor(gz); Span<double> a = stackalloc double[4], b = stackalloc double[4]; Weights(gx - i, a); Weights(gz - j, b); var sum = 0.0;
        for (var q = 0; q < 4; q++) { var row = Math.Clamp(j + q - 1, 0, _h - 1) * _w; for (var p = 0; p < 4; p++) sum += a[p] * b[q] * of[row + Math.Clamp(i + p - 1, 0, _w - 1)]; }
        return sum;
        static void Weights(double t, Span<double> w) { double t2 = t * t, t3 = t2 * t; w[0] = (1 - 3 * t + 3 * t2 - t3) / 6; w[1] = (4 - 6 * t2 + 3 * t3) / 6; w[2] = (1 + 3 * t + 3 * t2 - 3 * t3) / 6; w[3] = t3 / 6; }
    }

    /// <summary>Hills and hollows from about -1 to 1, the widest 260 m apart and the finest 30.</summary>
    private double Bumps(double x, double z) => Bump(x / 260, z / 260, 1) + .5 * Bump(x / 120, z / 120, 2) + .22 * Bump(x / 55, z / 55, 3) + .08 * Bump(x / 26, z / 26, 4);

    private double Bump(double x, double z, ulong layer)
    {
        double i = Math.Floor(x), j = Math.Floor(z), fx = x - i, fz = z - j, u = fx * fx * fx * (fx * (fx * 6 - 15) + 10), v = fz * fz * fz * (fz * (fz * 6 - 15) + 10);
        return 1.5 * Mix(Mix(Lean(0, 0), Lean(1, 0), u), Mix(Lean(0, 1), Lean(1, 1), u), v);
        double Lean(int a, int b)
        {
            var n = unchecked((ulong)((long)i + a) * 0x9E3779B97F4A7C15UL ^ (ulong)((long)j + b) * 0xC2B2AE3D27D4EB4FUL ^ _seed + layer * 0x165667B19E3779F9UL); n = (n ^ (n >> 29)) * 0xBF58476D1CE4E5B9UL; n ^= n >> 32;
            var (lx, lz) = Leans[n & 15]; return lx * (fx - a) + lz * (fz - b);
        }
    }
    private static readonly (double, double)[] Leans = [(1, 0), (-1, 0), (0, 1), (0, -1), (.6, .8), (-.6, .8), (.6, -.8), (-.6, -.8), (.8, .6), (-.8, .6), (.8, -.6), (-.8, -.6), (.28, .96), (-.28, .96), (.96, -.28), (-.96, -.28)];
}
