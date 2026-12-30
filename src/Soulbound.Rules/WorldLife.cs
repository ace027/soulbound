namespace Soulbound.Rules;

/// <summary>How the land outside towns and dungeons is filled. Distances are in meters.</summary>
public sealed class FillRules
{
    /// <summary>The land is divided into squares this wide, and each holds one group or none.</summary>
    public double GroupSquare { get; set; }
    /// <summary>The share of squares with a group, around a haven and everywhere else.</summary>
    public double HeldAtHaven { get; set; }
    public double Held { get; set; }
    /// <summary>How often each tier is met. The kinds of one tier share it.</summary>
    public Dictionary<string, double> Weights { get; set; } = new();
    /// <summary>How many stand together: kinds that come as a swarm, and other Lesser and Common kinds. All others are alone.</summary>
    public int[] Swarm { get; set; } = [1, 1];
    public int[] Pack { get; set; } = [1, 1];
    public double FromWay { get; set; }
    /// <summary>The same for Elites and Champions, so nobody meets one by surprise on the way.</summary>
    public double StrongFromWay { get; set; }
    public double FromWalls { get; set; }
    /// <summary>Real minutes until a beaten group stands there again, by the tier of its kind.</summary>
    public Dictionary<string, double> ReturnMinutes { get; set; } = new();
    /// <summary>With more players in an area than this, the time is divided by how many times more they are.</summary>
    public double Crowd { get; set; }
    /// <summary>But it is never shorter than this.</summary>
    public Dictionary<string, double> ReturnMinutesAtLeast { get; set; } = new();
    /// <summary>But never while a player is this near.</summary>
    public double ReturnsUnseen { get; set; }
    /// <summary>One spot to gather for each square this wide.</summary>
    public double FindSquare { get; set; }
    /// <summary>A spot this far from every group can be gathered in peace.</summary>
    public double PeacefulFind { get; set; }
    /// <summary>Fish of the sea. All others live in rivers.</summary>
    public string[] SeaFish { get; set; } = [];
    public ShoreRules Shore { get; set; } = new();
    public SnareRules Snares { get; set; } = new();
    /// <summary>The groups on the hand-made ground around Dawnwick, the same in every world. The seed puts none there.</summary>
    public List<HomeGroup> AroundHome { get; set; } = [];
}

/// <summary>A group on the hand-made ground. Its place is in meters from the middle of that ground.</summary>
public sealed record HomeGroup(string Creature, int Level, int Count, double X, double Z);

/// <summary>Creatures of the sea, which live where it begins and never go far inland. Distances are in meters.</summary>
public sealed class ShoreRules
{
    /// <summary>They live nowhere else.</summary>
    public string[] Always { get; set; } = [];
    /// <summary>They live there where the coast is near, and inland elsewhere.</summary>
    public string[] Near { get; set; } = [];
    /// <summary>They stand at most this far from the water.</summary>
    public double Home { get; set; }
    /// <summary>And go no farther from it than this.</summary>
    public double Farthest { get; set; }
}

/// <summary>Whose camps have snares around them. Distances are in meters.</summary>
public sealed class SnareRules
{
    public string Creature { get; set; } = "";
    /// <summary>So many together are a camp. Fewer have no snares.</summary>
    public int Least { get; set; }
    public int[] Count { get; set; } = [0, 0];
    /// <summary>How far from the middle of the camp they lie.</summary>
    public double[] Around { get; set; } = [0, 0];
    public double Apart { get; set; }
    public double FromWay { get; set; }
}

/// <summary>Creatures of one kind that stand together. The number is the same for the same seed on every machine.</summary>
/// <param name="Area">The area of the land, or the outpost they live in.</param>
public sealed record WorldGroup(int Number, string Creature, int Level, int Count, string Land, string Area, double X, double Z)
{
    /// <summary>It lives by the sea and stays there, see <see cref="ShoreRules"/>.</summary>
    public bool Shore { get; init; }
}

/// <summary>A spot where something can be gathered.</summary>
/// <param name="OneSpot">Its area has no other spot of it.</param>
public sealed record WorldFind(int Number, string Material, bool OneSpot, string Land, string Area, double X, double Z);

/// <summary>A snare around the camp of a <see cref="WorldGroup"/>.</summary>
/// <param name="Nth">Which of that camp's it is, from 0.</param>
public sealed record WorldSnare(int Group, int Nth, double X, double Z);

/// <summary>Who stands where in a world and what grows where, above ground. Towns, dungeons and the hand-made patch have their own people and things, so nothing is put there, and a boss has its lair to itself.</summary>
public sealed class WorldLife
{
    /// <summary>What lives and grows in the Underdeep has numbers from this one on.</summary>
    public const int DeepNumbers = 10_000_000;
    /// <summary>And the groups on the hand-made ground from this one on.</summary>
    public const int HomeNumbers = 3_000_000;
    private const int Tries = 10, Extra = 1_000_000, Lairs = 2_000_000;
    private const double Climb = .7;   // what a body walks up, in meters for each meter

    private readonly ContentSet _c; private readonly WorldGround _g; private readonly FillRules _r; private readonly ulong _seed;
    private readonly Dictionary<string, List<MapSpot>> _cells = []; private readonly Dictionary<string, (double Near, double Far)> _span = [];
    private readonly List<BoatLanding> _jetties;
    private readonly List<WorldGroup> _groups = []; private readonly List<WorldFind> _finds = []; private readonly List<WorldSnare> _snares = [];
    private int _extra = Extra;

    public IReadOnlyList<WorldGroup> Groups => _groups;
    public IReadOnlyList<WorldFind> Finds => _finds;
    /// <summary>The snares of all camps, in the order of <see cref="Groups"/>. None is on a road, at a gate or by a shrine.</summary>
    public IReadOnlyList<WorldSnare> Snares => _snares;

    /// <summary>How long a beaten group stays away. Everything that brings one back asks here.</summary>
    public static double ReturnsAfterMinutes(ContentSet c, string creature)
    {
        var tier = c.Creatures[creature].Tier; if (tier != "calamity") return c.Areas.Rules.Fill.ReturnMinutes[tier]; var nest = c.Areas.Rules.Sleeper; var lands = c.Lands;
        return (creature == nest.Creature ? lands.Outposts.First(o => o.Id == nest.Outpost).ReturnsAfterDays ?? lands.Rules.BossReturnsAfterDays : lands.Rules.BossReturnsAfterDays) * c.Config.Assumed.LiveWorld.DayMinutes;
    }

    /// <summary>How long after a beaten one has given its coin and body the next gives the same player none. Zero for whatever stays away that long anyway.</summary>
    public static double PaysAgainAfterMinutes(ContentSet c, string creature) => c.Areas.Rules.Sleeper is var nest && creature == nest.Creature ? nest.PaysAgainAfterDays * c.Config.Assumed.LiveWorld.DayMinutes : 0;
    /// <summary>How many times faster it comes back while so many players are in its area. A boss takes its time.</summary>
    public static double ReturnsFaster(ContentSet c, string creature, int players) { var r = c.Areas.Rules.Fill; var tier = c.Creatures[creature].Tier; if (tier == "calamity") return 1; return Math.Clamp(players / r.Crowd, 1, r.ReturnMinutes[tier] / r.ReturnMinutesAtLeast[tier]); }

    public WorldLife(ContentSet content, WorldGround ground)
    {
        _jetties = [.. ground.Boats.SelectMany(b => new[] { b.A, b.B })]; _c = content; _g = ground; _r = content.Areas.Rules.Fill; _seed = ground.World.Facts.Seed; var world = ground.World;
        foreach (var land in world.Lands.Where(l => !l.Below)) foreach (var a in land.Areas) _cells[a.Id] = [];
        for (var i = 0; i < world.LandOf.Length; i++)
        {
            if (world.LandOf[i] >= world.Heart) continue; var land = world.Lands[world.LandOf[i]]; var spot = new MapSpot(i % world.Width, i / world.Width); var area = world.AreaAt(land.Id, spot).Id; var far = WorldGenerator.Far(land.Haven, spot);
            _cells[area].Add(spot); _span[area] = _span.TryGetValue(area, out var s) ? (Math.Min(s.Near, far), Math.Max(s.Far, far)) : (far, far);
        }
        PlaceGroups(); PlaceFinds(); PlaceSnares(); PlaceAroundHome(); if (ground.Deep is not { } deep) return;
        var below = new WorldLife(content, deep); _groups.AddRange(below._groups.Select(g => g with { Number = g.Number + DeepNumbers, Z = g.Z + ground.DeepFrom })); _finds.AddRange(below._finds.Select(f => f with { Number = f.Number + DeepNumbers, Z = f.Z + ground.DeepFrom })); _snares.AddRange(below._snares.Select(s => s with { Group = s.Group + DeepNumbers, Z = s.Z + ground.DeepFrom }));
    }

    private double Draw(string stream, int square, int nth) => SeedDraw.Share(_seed, stream, (long)square * 64 + nth);

    // ---- creatures -------------------------------------------------------------

    private void PlaceGroups()
    {
        var world = _g.World; int wide = (int)(_g.Width / _r.GroupSquare) + 1, deep = (int)(_g.Depth / _r.GroupSquare) + 1; var living = _cells.Keys.ToDictionary(a => a, a => Areas.Living(_c, Areas.Of(_c, a)).Where(d => d.Creature.Tier != "calamity").ToList());
        var beach = new Dictionary<int, List<(double X, double Z)>>(); foreach (var s in Shore()) { var n = (int)(s.Z / _r.GroupSquare) * wide + (int)(s.X / _r.GroupSquare); if (!beach.TryGetValue(n, out var here)) beach[n] = here = []; here.Add(s); }
        for (var n = 0; n < wide * deep; n++) for (var t = 0; t < Tries; t++)
            {
                double x = (n % wide + Draw("group.x", n, t)) * _r.GroupSquare, z = (n / wide + Draw("group.z", n, t)) * _r.GroupSquare; if (AreaOn(x, z) is not { } area) continue;
                if (Draw("group.held", n, 0) >= (area.Kind == AreaKind.Haven ? _r.HeldAtHaven : _r.Held)) break;
                var kinds = living[area.Id]; if (kinds.Count == 0) break; var who = Pick(kinds, Draw("group.kind", n, 0)); var by = false;
                if (_r.Shore.Near.Contains(who.Creature.Id) && beach.TryGetValue(n, out var spots) && spots.Where(s => Free(s, who.Creature, area.Id)).ToList() is { Count: > 0 } free) { (x, z) = free[(int)(Draw("group.shore", n, 0) * free.Count)]; by = true; }
                else if (_r.Shore.Always.Contains(who.Creature.Id)) { if (Nearest(who.Creature, area.Id, x, z) is not { } s) break; (x, z) = s; by = true; }
                else if (!Room(x, z, who.Creature, area)) continue;
                Stand(n, who, area.Id, _g.LandAt(x, z), Out(area, x, z), x, z, by); break;
            }
        // every kind of an area is somewhere in it, and so are the two dragons that a world has once
        foreach (var (id, kinds) in living.OrderBy(k => k.Key, StringComparer.Ordinal)) foreach (var who in kinds) if (!Handmade(id) && !_groups.Exists(g => g.Area == id && g.Creature == who.Creature.Id)) Add(who, id);
        bool Here(string land) => world.Lands.Any(l => l.Id == land && !l.Below);
        var wanderer = Areas.WandererLand(_c, world.Facts); if (Here(wanderer.Id)) Add(Areas.Wanderer(_c, world.Facts), wanderer.Areas[(int)AreaKind.Wilds]);
        var nest = _c.Areas.Rules.Sleeper; if (Here(nest.Land)) { var wilds = Areas.Of(_c, nest.Land, AreaKind.Wilds); Add(Areas.Living(_c, wilds).First(d => d.Creature.Id == nest.Creature), wilds.Id, _c.Bosses.ById[nest.Creature].Lair); }
        foreach (var post in _g.Places.Where(p => p.Kind == PlaceKind.Outpost))
        {
            var kinds = Areas.Living(_c, _c.Lands.Outposts.First(o => o.Id == post.Id));
            for (var i = 0; i < kinds.Count; i++)
            {
                var number = _extra++; if (_c.Bosses.ById.ContainsKey(kinds[i].Creature.Id)) { Stand(number, kinds[i], post.Id, post.Land, .5, post.X, post.Z); continue; }   // the old dragon lies in the middle of its nest
                var spots = Enumerable.Range(0, 250).Select(t => (Far: post.Radius + 12 + t, Turn: Lean(number, t))).Select(s => (X: post.X + s.Turn.X * s.Far, Z: post.Z + s.Turn.Z * s.Far));
                var at = spots.Cast<(double X, double Z)?>().FirstOrDefault(s => _g.Standable(s!.Value.X, s.Value.Z) && !(_g.WayGap(s.Value.X, s.Value.Z) < 12) && !_groups.Exists(g => g.Area == post.Id && Off(g.X - s.Value.X, g.Z - s.Value.Z) < 24)); if (at is not { } a) continue;
                Stand(number, kinds[i], post.Id, post.Land, .5, a.X, a.Z);
            }
        }
        // and each Calamity in the middle of its lair, where nobody else lives. Those of the Underdeep come from below
        var lairs = _g.Places.Where(p => p.Kind == PlaceKind.Boss && !_g.IsDeep(p.Z)).ToList(); for (var i = 0; i < lairs.Count; i++) Stand(Lairs + i, Areas.Living(_c, Areas.Of(_c, lairs[i].Id)).First(d => d.Creature.Tier == "calamity"), lairs[i].Id, lairs[i].Land, 1, lairs[i].X, lairs[i].Z);
    }

    /// <summary>Those come last, so that nothing the seed has placed moves for them, and nobody lays snares where new lives begin.</summary>
    private void PlaceAroundHome()
    {
        if (_g.World.IsDepths) return; var all = _r.AroundHome; for (var i = 0; i < all.Count; i++) if (all[i] is var h) _groups.Add(new(HomeNumbers + i, h.Creature, h.Level, h.Count, _g.Patch.Land, _g.World[_g.Patch.Land].Areas[(int)AreaKind.Haven].Id, _g.Patch.X + h.X, _g.Patch.Z + h.Z));
    }

    /// <summary>The haven around the patch, which has all of its kinds there already.</summary>
    private bool Handmade(string area) => _g.World.Lands.FirstOrDefault(l => l.Id == _g.Patch.Land)?.Areas[(int)AreaKind.Haven].Id == area;

    /// <summary>How far out in its area a spot is, from 0 at the side of the haven to 1.</summary>
    private double Out(MapArea area, double x, double z)
    {
        var (near, far) = _span[area.Id]; return far <= near ? 1 : Math.Clamp((WorldGenerator.Far(_g.World[_g.LandAt(x, z)].Haven, _g.SpotAt(x, z)) - near) / (far - near), 0, 1);
    }

    /// <summary>The area here, if this is land outside of every place and of the hand-made patch.</summary>
    private MapArea? AreaOn(double x, double z)
    {
        var spot = _g.SpotAt(x, z); if (_g.World.LandOf[spot.Y * _g.World.Width + spot.X] >= _g.World.Heart || Off(x - _g.Patch.X, z - _g.Patch.Z) < _g.Patch.Radius + 20) return null;
        foreach (var p in _g.Places) if (Off(x - p.X, z - p.Z) < p.Radius + (p.Kind is PlaceKind.Haven or PlaceKind.Wellspring ? _r.FromWalls : p.Kind == PlaceKind.Boss ? 50 : 20)) return null;
        return _g.AreaAt(x, z);
    }

    private bool Free((double X, double Z) s, CreatureDef who, string? area) => AreaOn(s.X, s.Z) is { } a && (area is null || a.Id == area) && Room(s.X, s.Z, who, a) && !_groups.Exists(g => Off(g.X - s.X, g.Z - s.Z) < 50);
    /// <summary>The free spot by the sea that is nearest, in its own area if there is one.</summary>
    /// <param name="abroad">Where its land has no free shore at all, the next land's will do. Five of 228 worlds with a Saltmarch need that.</param>
    private (double X, double Z)? Nearest(CreatureDef who, string area, double x, double z, bool abroad = false)
    {
        var land = _g.World.Lands.First(l => l.Areas.Any(a => a.Id == area)).Id; foreach (var own in (string?[])[area, null]) foreach (var s in Shore().OrderBy(s => Off(s.X - x, s.Z - z))) if (_g.LandAt(s.X, s.Z) == land && Free(s, who, own)) return s;
        return !abroad ? null : Shore().OrderBy(s => Off(s.X - x, s.Z - z)).Where(s => Free(s, who, null)).Select(s => ((double, double)?)s).FirstOrDefault();
    }
    private List<(double X, double Z)>? _shore;
    /// <summary>Dry spots just above the water of the sea, about one for each stretch of the coast as long as a cell of the map.</summary>
    private List<(double X, double Z)> Shore()
    {
        if (_shore is not null) return _shore; _shore = []; if (_g.World.IsDepths) return _shore;
        foreach (var (x, z, _) in Shallows())
        {
            (double X, double Z)? best = null; var near = double.MaxValue;
            foreach (var (sin, cos) in Compass) for (var k = 2; k <= 16; k++) if (k * 2 < near && _g.Standable(x + cos * k * 2, z + sin * k * 2)) { near = k * 2; best = (x + cos * near, z + sin * near); }
            if (best is { } b && Compass.Any(c => _g.Height(b.X + c.Item2 * (_r.Shore.Home - 1), b.Z + c.Item1 * (_r.Shore.Home - 1)) < -.1)) _shore.Add(b);
        }
        return _shore;
    }

    /// <summary>In a haven's area the one stronger kind lives only in the outer half.</summary>
    private bool Room(double x, double z, CreatureDef who, MapArea area) => _g.Standable(x, z) && !_jetties.Exists(j => Off(j.X - x, j.Z - z) < 45) && _g.WayGap(x, z, Strong(who) ? _r.StrongFromWay : _r.FromWay) is null && !(area.Kind == AreaKind.Haven && who.Tier != "lesser" && Out(area, x, z) < .5);
    private static bool Strong(CreatureDef who) => who.Tier is "elite" or "champion" or "calamity";

    private Dweller Pick(List<Dweller> kinds, double draw)
    {
        double Weight(Dweller k) => _r.Weights[k.Creature.Tier] / kinds.Count(o => o.Creature.Tier == k.Creature.Tier);
        var sum = kinds.Sum(Weight) * draw; foreach (var k in kinds) if ((sum -= Weight(k)) < 0) return k; return kinds[^1];
    }

    /// <summary>How many of a kind keep together. Swarms are more, and whoever is strong is alone. <paramref name="draw"/> is a share from 0 to 1.</summary>
    public static int HowMany(ContentSet c, CreatureDef who, double draw)
    {
        var r = c.Areas.Rules.Fill; var many = who.Behavior == "swarm" ? r.Swarm : Strong(who) ? [1, 1] : r.Pack; return many[0] + (int)(draw * (many[1] - many[0] + 1));
    }

    private void Stand(int number, Dweller who, string area, string land, double outside, double x, double z, bool shore = false)
    {
        var alone = who.Lowest == _c.Areas.Rules.LonelyLevels[0] && who.Creature.Tier == "common";
        _groups.Add(new(number, who.Creature.Id, who.LevelAt(outside), alone ? 1 : HowMany(_c, who.Creature, Draw("group.many", number, 0)), land, area, x, z) { Shore = shore });
    }

    /// <param name="lair">Meters around it on which it fights. They are dry and as level as its area allows.</param>
    private void Add(Dweller who, string area, double lair = 0)
    {
        var number = _extra++; bool Good(double x, double z, MapArea a) => Room(x, z, who.Creature, a) && !_groups.Exists(g => Off(g.X - x, g.Z - z) < 50);
        (double, double, MapArea)? at = null; if (lair > 0) foreach (var most in (double[])[7, 14, 28]) at ??= Somewhere(number, area, (x, z, a) => Good(x, z, a) && Level(x, z, lair, most));
        if (_r.Shore.Always.Contains(who.Creature.Id)) { var home = _g.Places.First(p => p.Id == area); if (Nearest(who.Creature, area, home.X, home.Z, true) is var (sx, sz) && AreaOn(sx, sz) is { } on) Stand(number, who, area, _g.LandAt(sx, sz), on.Id == area ? Out(on, sx, sz) : 1, sx, sz, true); return; }
        if ((at ?? Somewhere(number, area, Good)) is var (x, z, a)) Stand(number, who, area, _g.LandAt(x, z), a.Id == area ? Out(a, x, z) : 1, x, z);
    }

    /// <summary>Whether all the ground around a spot is dry, and none of it more than so many meters above other ground there.</summary>
    private bool Level(double x, double z, double radius, double most)
    {
        if (_g.RiverGap(x, z) < radius + 2) return false; double low = _g.Height(x, z), high = low;
        for (var far = radius / 3; far < radius * 1.1; far += radius / 3) for (var i = 0; i < 12; i++) { var (sin, cos) = Compass[i]; double px = x + cos * far, pz = z + sin * far, h = _g.Height(px, pz); (low, high) = (Math.Min(low, h), Math.Max(high, h)); if (h < .3 || high - low > most || _g.Water(px, pz) is not null) return false; }
        return true;
    }
    /// <summary>Twelve ways, a twelfth of a turn apart. Written out, so that every machine has the same.</summary>
    private static readonly (double, double)[] Compass = [(0, 1), (.5, .866), (.866, .5), (1, 0), (.866, -.5), (.5, -.866), (0, -1), (-.5, -.866), (-.866, -.5), (-1, 0), (-.866, .5), (-.5, .866)];

    /// <summary>The land nearest to an area's own place, for one that has hardly any land of its own, such as the Leviathan's lair or a small harbor.</summary>
    private List<MapSpot> Around(string area)
    {
        var land = _g.World.Lands.First(l => l.Areas.Any(a => a.Id == area)); var at = land.Areas.First(a => a.Id == area).At; return [.. land.Areas.SelectMany(a => _cells[a.Id]).OrderBy(c => WorldGenerator.Far(c, at)).ThenBy(c => c.Y * _g.World.Width + c.X).Take(700)];
    }

    private (double, double, MapArea)? Somewhere(int number, string area, Func<double, double, MapArea, bool> good)
    {
        foreach (var cells in (List<MapSpot>[])[_cells[area], Around(area)]) for (var t = 0; t < 400 && cells.Count > 0; t++)
        {
            var cell = cells[(int)(SeedDraw.Share(_seed, "extra.cell", (long)number * 1024 + t) * cells.Count)]; double x = (cell.X + SeedDraw.Share(_seed, "extra.x", (long)number * 1024 + t)) * _g.Cell, z = (cell.Y + SeedDraw.Share(_seed, "extra.z", (long)number * 1024 + t)) * _g.Cell;
            if (AreaOn(x, z) is { } a && (a.Id == area || cells != _cells[area]) && good(x, z, a)) return (x, z, a);
        }
        return null;
    }

    private void PlaceSnares()
    {
        var r = _r.Snares; var seen = new Dictionary<(int, int), IReadOnlyList<WorldThing>>(); IReadOnlyList<WorldThing> Things(int i, int j) => seen.TryGetValue((i, j), out var known) ? known : seen[(i, j)] = WorldScenery.In(_g, i, j);
        // between trees and rocks nobody would see it
        bool Open(double x, double z) { int i = (int)Math.Floor((x - _g.Patch.X) / WorldScenery.Square), j = (int)Math.Floor((z - _g.Patch.Z) / WorldScenery.Square); for (var a = i - 1; a <= i + 1; a++) for (var b = j - 1; b <= j + 1; b++) foreach (var t in Things(a, b)) if (t.Solid > 0 && Off(t.X - x, t.Z - z) < t.Solid + 1.2) return false; return true; }
        foreach (var g in _groups.Where(g => g.Creature == r.Creature && g.Count >= r.Least))
        {
            var many = r.Count[0] + (int)(Draw("snare.many", g.Number, 0) * (r.Count[1] - r.Count[0] + 1)); var laid = new List<(double X, double Z)>();
            for (var t = 0; t < 400 && laid.Count < many; t++)
            {
                double Side(string stream) => (SeedDraw.Share(_seed, stream, (long)g.Number * 1024 + t) * 2 - 1) * r.Around[1]; double dx = Side("snare.x"), dz = Side("snare.z"), x = g.X + dx, z = g.Z + dz;
                if (Off(dx, dz) < r.Around[0] || Off(dx, dz) > r.Around[1] || laid.Exists(l => Off(l.X - x, l.Z - z) < r.Apart) || !_g.Standable(x, z) || _g.WayGap(x, z) < r.FromWay || _g.Places.Any(p => Off(p.X - x, p.Z - z) < p.Radius + r.FromWay) || !Open(x, z)) continue;
                _snares.Add(new(g.Number, laid.Count, x, z)); laid.Add((x, z));
            }
        }
    }

    // ---- things to gather --------------------------------------------------------

    private void PlaceFinds()
    {
        int wide = (int)(_g.Width / _r.FindSquare) + 1, deep = (int)(_g.Depth / _r.FindSquare) + 1; var grows = _cells.Keys.ToDictionary(a => a, a => Areas.Growing(_c, Areas.Of(_c, a)).ToList());
        var wet = new Dictionary<int, List<(double X, double Z, bool Sea)>>(); var all = new List<(double X, double Z, bool Sea)>(); int Square(double x, double z) => (int)(z / _r.FindSquare) * wide + (int)(x / _r.FindSquare);
        foreach (var river in _g.Rivers) for (var i = 1; i < river.Count - 1; i += 2) if (river[i].Height > .05) all.Add((river[i].X, river[i].Z, false));
        all.AddRange(Shallows()); foreach (var w in all) { var n = Square(w.X, w.Z); if (!wet.TryGetValue(n, out var here)) wet[n] = here = []; here.Add(w); }
        bool Suits(string fish, bool sea) => _r.SeaFish.Contains(fish) == sea; bool Fish(string id) => _c.Materials[id].Gather == "fish";

        for (var n = 0; n < wide * deep; n++) for (var t = 0; t < Tries; t++)
            {
                double x = (n % wide + Draw("find.x", n, t)) * _r.FindSquare, z = (n / wide + Draw("find.z", n, t)) * _r.FindSquare; if (AreaOn(x, z) is not { } area) continue;
                var water = wet.GetValueOrDefault(n) ?? []; var kinds = grows[area.Id].Where(g => !g.OneSpot && (!Fish(g.What.Id) || water.Exists(w => Suits(g.What.Id, w.Sea)))).Select(g => g.What.Id).ToList(); if (kinds.Count == 0) break;
                var what = kinds[(int)(Draw("find.kind", n, 0) * kinds.Count)];
                if (Fish(what)) { var good = water.Where(w => Suits(what, w.Sea)).ToList(); var calm = good.Where(w => Peaceful(w.X, w.Z)).ToList(); if (Gentle(area)) good = calm; if (good.Count == 0) break; var w = good[(int)(Draw("find.x", n, t) * good.Count)]; (x, z) = (w.X, w.Z); }
                else if (!_g.Standable(x, z) || _g.WayGap(x, z) < 4 || Gentle(area) && !Peaceful(x, z)) continue;
                _finds.Add(new(n, what, false, _g.LandAt(x, z), area.Id, x, z)); break;
            }
        foreach (var (id, kinds) in grows.OrderBy(k => k.Key, StringComparer.Ordinal)) foreach (var (what, one) in kinds)
            {
                if (Handmade(id) || _finds.Exists(f => f.Area == id && f.Material == what.Id)) continue; var number = _extra++;
                if (one) { if (Remotest(id) is var (x, z)) _finds.Add(new(number, what.Id, true, _g.LandAt(x, z), id, x, z)); }
                else if (Fish(what.Id))
                {
                    // an area without water sends its anglers to the nearest there is
                    var home = _g.Places.First(p => p.Id == id); var near = all.Where(w => Suits(what.Id, w.Sea) && !_finds.Exists(f => Off(f.X - w.X, f.Z - w.Z) < 20)).OrderBy(w => Off(w.X - home.X, w.Z - home.Z)).Take(1).ToList();
                    if (near.Count > 0) _finds.Add(new(number, what.Id, false, _g.LandAt(near[0].X, near[0].Z), id, near[0].X, near[0].Z));
                }
                else if (Somewhere(number, id, (x, z, a) => _g.Standable(x, z) && (!Gentle(a) || Peaceful(x, z))) is var (x, z, _)) _finds.Add(new(number, what.Id, false, _g.LandAt(x, z), id, x, z));
            }
    }

    /// <summary>Around havens and in works a peaceful life finds its living, so what grows there keeps away from creatures.</summary>
    private static bool Gentle(MapArea area) => area.Kind is AreaKind.Haven or AreaKind.Works;
    public bool Peaceful(double x, double z) => !_groups.Exists(g => Off(g.X - x, g.Z - z) < _r.PeacefulFind);

    /// <summary>Spots in the sea close to the shore, where one still can stand.</summary>
    private IEnumerable<(double, double, bool)> Shallows()
    {
        var w = _g.World; bool Land(int x, int y) => w.LandOf[y * w.Width + x] != SeededWorld.NoLand;
        for (var y = 1; y < w.Height - 1; y++) for (var x = 1; x < w.Width - 1; x++)
            {
                if (Land(x, y) || !(Land(x - 1, y) || Land(x + 1, y) || Land(x, y - 1) || Land(x, y + 1))) continue; int dx = Land(x - 1, y) ? -1 : Land(x + 1, y) ? 1 : 0, dy = dx != 0 ? 0 : Land(x, y - 1) ? -1 : 1; var (mx, mz) = _g.Middle(new MapSpot(x, y));
                for (var k = 0; k < 12; k++) if (_g.Height(mx + dx * k * 3, mz + dy * k * 3) is var h && h is < -.5 and > -1.6) { yield return (mx + dx * k * 3, mz + dy * k * 3, true); break; }
            }
    }

    /// <summary>The spot of an area farthest from every road and trail that can still be walked to.</summary>
    private (double, double)? Remotest(string area)
    {
        var world = _g.World; var on = new bool[world.LandOf.Length]; foreach (var way in _g.Ways) foreach (var p in way.Line.Where(p => !_g.IsDeep(p.Z))) { var s = _g.SpotAt(p.X, p.Z); on[s.Y * world.Width + s.X] = true; }
        var far = new MapGrid(world.Width, world.Height).Distance(i => !on[i]);
        foreach (var cells in (List<MapSpot>[])[_cells[area], Around(area)]) foreach (var cell in cells.OrderByDescending(c => far[c.Y * world.Width + c.X]).ThenBy(c => c.Y * world.Width + c.X)) { var (x, z) = _g.Middle(cell); if (AreaOn(x, z) is { } a && (a.Id == area || cells != _cells[area]) && _g.Standable(x, z) && Reachable(x, z)) return (x, z); }
        return null;
    }

    /// <summary>Whether one can walk from here to a road or trail without climbing or swimming.</summary>
    public bool Reachable(double x, double z)
    {
        const double step = 9; var seen = new HashSet<(int, int)> { (0, 0) }; var open = new Queue<(int, int, double)>(); open.Enqueue((0, 0, _g.Height(x, z)));
        while (open.TryDequeue(out var at) && seen.Count < 20_000)
        {
            var (i, j, h) = at; if (_g.WayGap(x + i * step, z + j * step) < step) return true;
            foreach (var (a, b) in ((int, int)[])[(i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)])
            {
                if (seen.Contains((a, b))) continue; double px = x + a * step, pz = z + b * step, to = _g.Height(px, pz); if (Math.Abs(to - h) > Climb * step || _g.Water(px, pz) - to > 1) continue;
                seen.Add((a, b)); open.Enqueue((a, b, to));
            }
        }
        return false;
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    /// <summary>A direction, without a sine: a point drawn in the round and pushed to its rim.</summary>
    private (double X, double Z) Lean(int number, int nth)
    {
        for (var k = 0; ; k++) { double x = 2 * SeedDraw.Share(_seed, "lean.x", ((long)number * 256 + nth) * 16 + k) - 1, z = 2 * SeedDraw.Share(_seed, "lean.z", ((long)number * 256 + nth) * 16 + k) - 1, l = Off(x, z); if (l is > .1 and < 1) return (x / l, z / l); }
    }
}
