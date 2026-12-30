namespace Soulbound.Rules;

/// <summary>A place that a life can find: an area, a town, a dungeon or an outpost.</summary>
/// <param name="Land">The land it lies in, or "the_wellspring".</param>
public readonly record struct Findable(string Id, string Land);

/// <summary>
/// What a spot in a seeded world means for somebody who stands there: which land counts, how dangerous it is, how the aether flows, and what they find by coming here.
/// It keeps nothing of anybody, so one is enough for everyone in a world.
/// </summary>
public sealed class Whereabouts
{
    /// <summary>A town, a dungeon and an outpost are found from this many meters off their edge. The other areas are found by walking into them.</summary>
    public const double FoundWithin = 60;

    private readonly ContentSet _c; private readonly WorldGround _g; private readonly Dictionary<string, RegionDef> _regions = [];
    private readonly List<(Findable What, bool Town, double X, double Z, double Radius, WorldPlace Place)> _places = [];
    private readonly string _home;

    public Whereabouts(ContentSet content, WorldGround ground)
    {
        _c = content; _g = ground; var patch = content.Lands.Rules.Ground.Patch; _home = content.Lands[patch.Land].Areas[(int)AreaKind.Haven];
        foreach (var p in ground.Places.Where(p => p.Kind is PlaceKind.Haven or PlaceKind.Dungeon or PlaceKind.Knot or PlaceKind.Outpost))
            _places.Add(p.Id == _home ? (new(p.Id, p.Land), true, ground.Home.X, ground.Home.Z, ground.Home.Radius, p) : (new(p.Id, p.Land), p.Kind == PlaceKind.Haven, p.X, p.Z, p.Radius, p));
    }

    private static double Off(double x, double z) => Math.Sqrt(x * x + z * z);
    private bool AtHome(double x, double z) => Off(x - _g.Patch.X, z - _g.Patch.Z) < _g.Patch.Radius;

    /// <summary>The area here. The ground made by hand is all the haven's, and the Wellspring has none.</summary>
    public string? AreaAt(double x, double z) => AtHome(x, z) ? _home : _g.AreaAt(x, z)?.Id;

    /// <summary>What the rules of a fight have to know about this spot. The same spot always gives the same one.</summary>
    public RegionDef At(double x, double z)
    {
        var area = AreaAt(x, z) ?? LandSet.Wellspring; if (_regions.TryGetValue(area, out var known)) return known;
        if (area == LandSet.Wellspring) return _regions[area] = Areas.Region(_c, area);
        var def = Areas.Of(_c, area); return _regions[area] = Areas.Region(def, _c.Regions.GetValueOrDefault(def.Land.Id)?.Terrain, _g.World[def.Land.Id].Aether);
    }

    /// <summary>Whether this is dry land. At sea nobody is in a land, although the nearest one lends its name.</summary>
    public bool Ashore(double x, double z) => AtHome(x, z) || _g.Height(x, z) > 0;

    /// <summary>Inside a town no danger of the land comes, and what lingers can be treated.</summary>
    public bool InTown(double x, double z) => _places.Exists(p => p.Town && Off(x - p.X, z - p.Z) < p.Radius);

    private static bool Marked(PlaceKind k) => k is PlaceKind.Haven or PlaceKind.Works or PlaceKind.Wilds or PlaceKind.Dungeon or PlaceKind.Outpost or PlaceKind.Wellspring;
    /// <summary>Whether Pathfinding may show such a place before it is found.</summary>
    public bool Hints(Findable what) => _g.Places.Any(p => p.Id == what.Id && Marked(p.Kind));

    /// <summary>
    /// Places near a spot that a life hasn't found yet, as Pathfinding shows them: where something lies, and never what. Lairs, rifts, secrets and ways down are never among them, as on the map.
    /// </summary>
    public IEnumerable<(double X, double Z)> Around(LifeState life, double x, double z, double meters)
    {
        if (meters <= 0) yield break; var deep = _g.IsDeep(z);
        foreach (var p in _g.Places) if (Marked(p.Kind) && _g.IsDeep(p.Z) == deep && p.Id != _home && Off(x - p.X, z - p.Z) <= meters && !life.HasFound(new(p.Id, p.Land))) yield return (p.X, p.Z);
    }

    /// <summary>What somebody finds by standing here, whether or not they know it already.</summary>
    /// <param name="cores">Which dungeons have grown by now. Without it, only those that a world opens with.</param>
    public IEnumerable<Findable> FoundFrom(double x, double z, Cores? cores = null, double age = 0)
    {
        foreach (var p in _places) if ((p.Place.Kind != PlaceKind.Knot || cores?.Stands(p.Place, age) == true) && Off(x - p.X, z - p.Z) < p.Radius + FoundWithin) yield return p.What;
        if (AtHome(x, z) || !Ashore(x, z)) yield break;
        if (_g.AreaAt(x, z) is not { } area) yield return new(LandSet.Wellspring, LandSet.Wellspring);
        else if (area.Kind is not (AreaKind.Haven or AreaKind.Dungeon)) yield return new(area.Id, _g.LandAt(x, z));
    }
}
