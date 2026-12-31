namespace Soulbound.Rules;

/// <summary>
/// The dungeon cores of a seeded world over time. Every land opens with a few, and another one grows every week at the next spot where its leylines knot, until all of them have one.
/// A broken core leaves its dungeon dark and still counts, so breaking them makes no new one grow sooner. As its knot unties, the land above gains a little of its aspect for the rest of the turning.
/// How many have grown follows from the world's age alone. Which are broken is told by <see cref="DenState"/>, so nothing here has to be saved.
/// </summary>
public sealed class Cores
{
    private readonly LandRules _r; private readonly double _most; private readonly double _day; private readonly Dictionary<string, int> _nth = [];
    private readonly Dictionary<string, (string Land, string Aspect)> _broken = []; private readonly Dictionary<RegionDef, RegionDef> _lifted = [];

    /// <summary>In a world with others the week is a real one, as is the time until a broken core has grown back there: its turning lasts for months.</summary>
    public const double RealDay = 24 * 60;

    /// <param name="dayMinutes">How long a day is for the cores: of the world, or <see cref="RealDay"/>.</param>
    public Cores(ContentSet c, WorldGround ground, double dayMinutes)
    {
        _r = c.Lands.Rules; _most = c.Areas.Rules.Dungeon.DensityAtMost; _day = dayMinutes * 60; var many = new Dictionary<string, int>();
        foreach (var p in ground.Places.Where(p => p.Kind is PlaceKind.Dungeon or PlaceKind.Knot)) _nth[p.Id] = many[p.Land] = many.GetValueOrDefault(p.Land) + 1;
    }

    /// <summary>How many each land has had by now, broken ones and all.</summary>
    /// <param name="age">How old the world is, in seconds.</param>
    public int Grown(double age) => (int)Math.Min(_r.DungeonsAtMost, _r.DungeonsAtStart + Math.Max(0, Math.Floor(age / _day / _r.DungeonGrowsEveryDays)));
    /// <summary>Whether a dungeon is there by now. Every other place always is.</summary>
    public bool Stands(WorldPlace p, double age) => p.Kind != PlaceKind.Knot || _nth[p.Id] <= Grown(age);

    /// <summary>A core broke. The land has more of its aspect from now on, unless it already has as much as there can be: then this is false.</summary>
    public bool Broke(WorldPlace p, string aspect, RegionDef land) { var before = Lifted(land).Aether.GetValueOrDefault(aspect); _broken[p.Id] = (p.Land, aspect); _lifted.Clear(); return Lifted(land).Aether.GetValueOrDefault(aspect) > before; }
    /// <summary>None is broken: a new life, or one that is about to be read.</summary>
    public void Whole() { _broken.Clear(); _lifted.Clear(); }

    /// <summary>What the rules of a fight have to know about a spot, with what the broken cores of its land have let go.</summary>
    public RegionDef Lifted(RegionDef here)
    {
        if (_broken.Count == 0) return here; if (_lifted.TryGetValue(here, out var known)) return known; var aether = new Dictionary<string, double>(here.Aether);
        foreach (var gone in _broken.Values.Where(b => b.Land == here.Id).GroupBy(b => b.Aspect)) if (aether.TryGetValue(gone.Key, out var was)) aether[gone.Key] = Math.Max(was, Math.Min(_most, was * (1 + _r.BrokenCoreLifts * gone.Count())));
        return _lifted[here] = here.With(aether);
    }
}
