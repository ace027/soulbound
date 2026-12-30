namespace Soulbound.Rules;

public enum MarkKind { Town, Area, Dungeon, Outpost, Wellspring }

/// <summary>A place on the map of a life, in meters of the world.</summary>
public sealed record MapMark(string Id, MarkKind Kind, string Land, double X, double Z);

/// <summary>What people in a town say about the next one by road: its name, where it lies and how long the walk is. Its land stays blank until the player goes there.</summary>
/// <param name="East">Which way to go, with <paramref name="South"/>: together they are one long.</param>
/// <param name="Minutes">On foot, along the road.</param>
/// <param name="Past">The road leads through the Wellspring, which is no town, so people name the one behind it too.</param>
/// <param name="Boat">A ferry goes there. The way to go is the one to its jetty, and the minutes are the walks at both ends with the ride.</param>
public sealed record Signpost(MapMark From, string To, string Land, double East, double South, double Minutes, bool Past = false, bool Boat = false);

/// <summary>
/// What a life has on its map. A land appears when one first walks into it, and names, roads and dungeons once they are found. Bosses' lairs, rifts, secrets and the one rare spot of an area are never on it.
/// It asks the life and keeps nothing, so the next life begins with an empty map.
/// </summary>
public sealed class LifeMap
{
    public const string KnowsAll = "main_network";
    private readonly WorldGround _g; private readonly List<MapMark> _marks = []; private readonly List<Signpost> _signs = []; private readonly HashSet<string> _hidden = [];
    private readonly Dictionary<WorldWay, Findable[]> _along = [];

    /// <summary>The land that every life is born in.</summary>
    public string Home { get; }

    public LifeMap(ContentSet content, WorldGround ground, Whereabouts where)
    {
        _g = ground; var patch = content.Lands.Rules.Ground.Patch; Home = patch.Land;
        foreach (var p in ground.Places)
        {
            MarkKind? kind = p.Kind switch { PlaceKind.Haven => MarkKind.Town, PlaceKind.Works or PlaceKind.Wilds => MarkKind.Area, PlaceKind.Dungeon => MarkKind.Dungeon, PlaceKind.Outpost => MarkKind.Outpost, PlaceKind.Wellspring => MarkKind.Wellspring, _ => null };
            if (p.Kind == PlaceKind.Jetty) continue; if (kind is not { } k) { _hidden.Add(p.Id); continue; } var home = k == MarkKind.Town && p.Land == Home; _marks.Add(new(p.Id, k, p.Land, home ? ground.Patch.X + patch.Town[0] : p.X, home ? ground.Patch.Z + patch.Town[1] : p.Z));
        }
        var towns = _marks.Where(m => m.Kind is MarkKind.Town or MarkKind.Wellspring).ToDictionary(m => m.Id);
        var trails = new Dictionary<string, double>();
        foreach (var way in ground.Ways)
        {
            _along[way] = [.. way.Line.Select(p => { var area = where.AreaAt(p.X, p.Z); return area is null ? new Findable(LandSet.Wellspring, LandSet.Wellspring) : new Findable(area, where.At(p.X, p.Z).Id); })];
            var far = way.Line.Zip(way.Line.Skip(1), (a, b) => Off(a.X - b.X, a.Z - b.Z)).Sum() / content.Lands.Rules.Ground.MetersPerMinute; if (!way.Road) { trails[way.To] = trails.GetValueOrDefault(way.To) + far; continue; }
            _signs.Add(Sign(towns[way.From], towns[way.To], far)); _signs.Add(Sign(towns[way.To], towns[way.From], far));
        }
        // No road leads beneath the map, but the towns at both ends of a way down know of each other.
        foreach (var down in ground.Places.Where(p => p.Kind == PlaceKind.CaveMouth && !ground.IsDeep(p.Z)))
        {
            var up = DungeonPlan.OtherEnd(ground, down); var below = towns.Values.First(m => m.Land == ground.LandAt(up.X, up.Z)); if (towns.Values.FirstOrDefault(m => m.Land == down.Land) is not { } above) continue;
            var far = trails.GetValueOrDefault(down.Id) + trails.GetValueOrDefault(up.Id) + DungeonPlan.Of(content, ground, down).Length / content.Lands.Rules.Ground.MetersPerMinute; _signs.Add(Sign(above, below, down, far)); _signs.Add(Sign(below, above, up, far));
        }
        foreach (var boat in ground.Boats.Where(b => !b.Lair))
        {
            if (towns.GetValueOrDefault(boat.From) is not { } a || towns.GetValueOrDefault(boat.To) is not { } b) continue; var far = trails.GetValueOrDefault(boat.A.Place) + trails.GetValueOrDefault(boat.B.Place) + content.Config.Spec.Boats.Seconds / 60;
            _signs.Add(Aboard(a, b, boat.A)); _signs.Add(Aboard(b, a, boat.B)); Signpost Aboard(MapMark from, MapMark to, BoatLanding at) => Sign(from, new(to.Id, to.Kind, to.Land, at.X, at.Z), far) with { Boat = true };
        }
        var heart = _signs.Where(s => s.From.Kind == MarkKind.Wellspring).ToList();
        foreach (var from in heart) foreach (var to in heart) if (from.To != to.To && !_signs.Exists(s => s.From.Id == from.To && s.To == to.To)) _signs.Add(Sign(towns[from.To], towns[to.To], from.Minutes + to.Minutes, true));
    }

    private static Signpost Sign(MapMark a, MapMark b, double minutes, bool past = false) { double dx = b.X - a.X, dz = b.Z - a.Z, off = Math.Max(1, Off(dx, dz)); return new(a, b.Id, b.Land, dx / off, dz / off, minutes, past); }
    private static Signpost Sign(MapMark a, MapMark b, WorldPlace through, double minutes) => Sign(a, new(b.Id, b.Kind, b.Land, through.X, through.Z), minutes);
    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);

    /// <summary>Whether this land is on the map, with its coast, mountains and rivers. A Mycelium knows every one from birth.</summary>
    public bool Knows(LifeState l, string land) => land == Home || l.VisitedRegions.Contains(land) || l.Race.LockedSkill.Id == KnowsAll;

    private bool Found(LifeState l, MapMark m) => m.Kind == MarkKind.Town && m.Land == Home || l.HasFound(new(m.Id, m.Land));
    /// <summary>The places this life has found, and the town it was born beside.</summary>
    public IEnumerable<MapMark> Marks(LifeState l) => _marks.Where(m => Found(l, m));
    /// <summary>What the towns this life has reached say about those it hasn't.</summary>
    public IEnumerable<Signpost> Signs(LifeState l) => _signs.Where(s => Found(l, s.From) && !_marks.Exists(m => m.Id == s.To && Found(l, m)));

    /// <summary>Whether the map shows a road or trail between a point of its line and the next: where it crosses an area that was found. The trail to a boss's lair would give it away, so it is never there.</summary>
    public bool Shows(LifeState l, WorldWay way, int point)
    {
        if (_hidden.Contains(way.To) || _hidden.Contains(way.From)) return false; var along = _along[way]; return Has(along[point]) && Has(along[Math.Min(point + 1, along.Length - 1)]); bool Has(Findable a) => l.HasFound(a) || a.Land == Home && a.Id == HomeTown;
    }
    private string HomeTown => _marks.Find(m => m.Kind == MarkKind.Town && m.Land == Home)!.Id;

    private static readonly string[] Points = ["n", "ne", "e", "se", "s", "sw", "w", "nw"];
    /// <summary>One of the eight points of the compass. North is where the map has its top.</summary>
    public static string Compass(double east, double south) => Points[((int)Math.Round(Math.Atan2(east, -south) / (Math.PI / 4)) + 8) % 8];
}
