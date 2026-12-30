namespace Soulbound.Rules;

/// <summary>data/lands.json: the twelve lands a world is made of, and what every world map must keep to.</summary>
public sealed class LandSet
{
    public const string Wellspring = "the_wellspring";
    public static readonly string[] Aspects = ["fire", "water", "earth", "wind", "light", "dark", "life", "null"];
    public int SchemaVersion { get; set; }
    public LandRules Rules { get; set; } = new();
    public List<LandDef> Lands { get; set; } = [];
    public List<LandFaction> Factions { get; set; } = [];
    public List<OutpostDef> Outposts { get; set; } = [];
    public TitanDef Titan { get; set; } = new();
    public BarrenDef Barren { get; set; } = new();
    public List<AnomalyDef> Anomalies { get; set; } = [];

    private Dictionary<string, LandDef>? _byId;
    public LandDef this[string id] => (_byId ??= Lands.ToDictionary(l => l.Id))[id];

    /// <summary>May a world be made of exactly these lands?</summary>
    public bool Allows(IReadOnlyCollection<string> lands) =>
        lands.Count >= Rules.Fewest && lands.Count <= Rules.Most && Rules.Always.All(lands.Contains) && Rules.OneOf.Any(lands.Contains) && Factions.Count(f => f.HasHome(lands)) >= Rules.Factions;

    /// <summary>Every set of lands a world can have, 630 with today's rules. Lands are in the order of the file.</summary>
    public IEnumerable<List<string>> AllSets()
    {
        for (var bits = 0; bits < 1 << Lands.Count; bits++)
        {
            var set = Lands.Where((_, i) => (bits >> i & 1) == 1).Select(l => l.Id).ToList();
            if (Allows(set)) yield return set;
        }
    }

    /// <summary>What a seed says about a world before its map is drawn. This is quick, so the calendar and the Drift can ask for it at any time.</summary>
    public WorldFacts Facts(ulong seed)
    {
        for (var attempt = 0L; ; attempt++)
        {
            var count = Rules.Fewest + (int)(SeedDraw.Share(seed, "lands.count", attempt) * (Rules.Most - Rules.Fewest + 1));
            var picked = Lands.Select((l, i) => (l.Id, Order: Rules.Always.Contains(l.Id) ? -1 : SeedDraw.Share(seed, "lands." + l.Id, attempt), i)).OrderBy(x => x.Order).ThenBy(x => x.i).Take(count).Select(x => x.Id).ToHashSet();
            if (Allows(picked)) return Facts(seed, picked);
        }
    }

    /// <summary>The same for lands that somebody chose, such as a test.</summary>
    public WorldFacts Facts(ulong seed, IReadOnlyCollection<string> lands)
    {
        var set = Lands.Select(l => l.Id).Where(lands.Contains).ToList(); var may = Anomalies.Where(a => a.Needs is null || set.Contains(a.Needs)).ToList();
        var at = SeedDraw.Share(seed, "anomaly", 0) * may.Sum(a => a.Weight); foreach (var a in may) if ((at -= a.Weight) < 0) return new(seed, set, a.Id);
        return new(seed, set, may[^1].Id);
    }

    /// <summary>The small pieces of missing lands that a world gets, so that every race's deeds can be done in it.</summary>
    public IEnumerable<OutpostDef> OutpostsOf(IReadOnlyCollection<string> lands) => Outposts.Where(o => !o.Unless.Any(lands.Contains));

    /// <summary>How dense each aspect is in one land of a world: what the land is like, moved a little by the seed.</summary>
    public Dictionary<string, double> AetherOf(WorldFacts world, string land)
    {
        var def = this[land]; var found = new Dictionary<string, double>();
        for (var i = 0; i < Aspects.Length; i++) found[Aspects[i]] = (def.Rich.Contains(Aspects[i]) ? Rules.Rich : def.Poor.Contains(Aspects[i]) ? Rules.Poor : 1) * (1 + Rules.AetherVariance * (2 * SeedDraw.Share(world.Seed, "aether." + land, i) - 1));
        return found;
    }

    /// <summary>The factions of a world, the lands each holds, and who leads it first. One without a home is absent, unless it keeps an outpost.</summary>
    public IEnumerable<MapFaction> FactionsOf(WorldFacts world)
    {
        foreach (var f in Factions)
        {
            var homes = f.Homes.Where(world.Has).ToList(); var outpost = homes.Count == 0 && f.Outpost is not null; if (outpost) homes.Add(f.Outpost!);
            if (homes.Count > 1) { var seat = (int)(SeedDraw.Share(world.Seed, "seat." + f.Id, 0) * homes.Count); (homes[0], homes[seat]) = (homes[seat], homes[0]); }
            if (homes.Count > 0 || f.Wanders) yield return new(f.Id, homes, outpost, (int)(SeedDraw.Share(world.Seed, "leader." + f.Id, 0) * 3));
        }
    }

    /// <summary>Where a deed about barren land can be done in this world: the lands that count as barren, and the outposts that do.</summary>
    public IEnumerable<string> BarrenOf(IReadOnlyCollection<string> lands) => Lands.Where(l => lands.Contains(l.Id) && l.Poor.Contains(Barren.PoorIn)).Select(l => l.Id).Concat(OutpostsOf(lands).Select(o => o.Id).Where(Barren.Outposts.Contains));

    /// <summary>The boss that counts as the titan-class foe of the Giant and the Behemoth in this world. The Drift shows it when it isn't the Hollow Titan.</summary>
    public string TitanOf(IReadOnlyCollection<string> lands)
    {
        var here = Lands.Where(l => lands.Contains(l.Id)).Select(l => l.Boss).ToHashSet();
        return here.Contains(Titan.Boss) ? Titan.Boss : Titan.ReplacedBy.First(here.Contains);
    }
}

public sealed class LandRules
{
    public int Fewest { get; set; }
    public int Most { get; set; }
    public string[] Always { get; set; } = [];
    /// <summary>At least one of these is in every world.</summary>
    public string[] OneOf { get; set; } = [];
    /// <summary>So many factions, at least, have a home in every world. The one that wanders counts.</summary>
    public int Factions { get; set; }
    /// <summary>Pairs of lands that never share a border.</summary>
    public string[][] Apart { get; set; } = [];
    /// <summary>Minutes on foot across an average land. This sets the scale of the whole map.</summary>
    public double MinutesAcross { get; set; }
    public double LargestToSmallest { get; set; }
    /// <summary>A road crosses this much water at most, in map cells. Anything wider needs a ferry.</summary>
    public int BridgeCells { get; set; }
    public int WellspringTier { get; set; }
    public int CaveMouths { get; set; }
    public int CaveSystems { get; set; }
    /// <summary>The fewest and the most caves in one system.</summary>
    public int[] CavesInSystem { get; set; } = [];
    public int DungeonsAtStart { get; set; }
    public int DungeonsAtMost { get; set; }
    /// <summary>In-game days until another dungeon core grows in each land. See <see cref="Cores"/>.</summary>
    public double DungeonGrowsEveryDays { get; set; }
    /// <summary>How much more of its aspect a broken core gives the whole land, as a share.</summary>
    public double BrokenCoreLifts { get; set; }
    public double Rich { get; set; }
    public double Poor { get; set; }
    /// <summary>The seed moves every density by up to this share, up or down.</summary>
    public double AetherVariance { get; set; }
    /// <summary>Catalog numbers up to this one are general skills. Only they are drawn; race skills, birthrights, titles, Unison and oath skills come another way.</summary>
    public int GeneralSkills { get; set; }
    /// <summary>The share of the general skills that a world awakens.</summary>
    public double AwakeShare { get; set; }
    /// <summary>Whether the draw decides what can be learned. It is for the worlds that begin from then on: a life keeps what its world had when it was born there.</summary>
    public bool DrawCounts { get; set; }
    /// <summary>In-game days until a defeated Calamity boss is back in its lair.</summary>
    public double BossReturnsAfterDays { get; set; }
    public GroundRules Ground { get; set; } = new();
}

/// <summary>How the map becomes ground to walk on. See <see cref="WorldGround"/>.</summary>
public sealed class GroundRules
{
    /// <summary>A minute on foot, at the player's normal pace.</summary>
    public double MetersPerMinute { get; set; }
    /// <summary>Minutes on foot between the two towns farthest apart, at most. A world where it would be more is made smaller.</summary>
    public double LongestWalk { get; set; }
    /// <summary>From the sea to where the map says 1, which is about the highest peak.</summary>
    public double PeakMeters { get; set; }
    /// <summary>The most a road or trail climbs, in meters for each meter. 0.364 is 20 degrees.</summary>
    public double SteepestWay { get; set; }
    public PatchDef Patch { get; set; } = new();
}

/// <summary>The part of one land that was made by hand and lies in the middle of its haven. Distances are in meters from its middle.</summary>
public sealed class PatchDef
{
    public string Land { get; set; } = "";
    /// <summary>Up to here only the patch counts, and from <see cref="Fades"/> on only the seed's land.</summary>
    public double Radius { get; set; }
    public double Fades { get; set; }
    public double LeastHeight { get; set; }
    /// <summary>Where its river leaves it, east and south of the middle.</summary>
    public double[] RiverOut { get; set; } = [];
    public double RiverWidth { get; set; }
    /// <summary>How far below the patch's own ground its water stands there.</summary>
    public double RiverDrop { get; set; }
    /// <summary>Where its town stands, counted from the middle of the patch, and how far the town reaches. The map puts the town of the other lands in the middle.</summary>
    public double[] Town { get; set; } = [];
}

public sealed class LandDef
{
    public string Id { get; set; } = "";
    /// <summary>How much room the land takes next to the others. 1 is average.</summary>
    public double Size { get; set; } = 1;
    /// <summary>0 lies in the hot south, 1 in the cold north.</summary>
    public double Cold { get; set; }
    /// <summary>A night outside here is hard on a body.</summary>
    public bool Harsh { get; set; }
    /// <summary>It is one great forest.</summary>
    public bool Forest { get; set; }
    public string[] Rich { get; set; } = [];
    public string[] Poor { get; set; } = [];
    /// <summary>The land lies beneath the continent.</summary>
    public bool Below { get; set; }
    public LandTerrain Terrain { get; set; } = new();
    /// <summary>The five areas, in the order of <see cref="AreaKind"/>, and the danger tier of each.</summary>
    public string[] Areas { get; set; } = [];
    public int[] Tiers { get; set; } = [];
    /// <summary>What the dungeons that grow beside the land's own one can be called. The seed deals these out to the spots where a core can grow.</summary>
    public string[] Dens { get; set; } = [];
    public string? Boss { get; set; }
}

/// <summary>What kind of ground a land looks for, and what it does to it. All of these are only for the shape of the map.</summary>
public sealed class LandTerrain
{
    /// <summary>Drawn to the mountain range, or away from it when below 0.</summary>
    public double Range { get; set; }
    public double Water { get; set; }
    /// <summary>Drawn away from the Wellspring.</summary>
    public double Far { get; set; }
    public double Hills { get; set; }
    public double Peaks { get; set; }
    public double Plateau { get; set; }
    public double Flat { get; set; }
    /// <summary>Hardly any river starts here.</summary>
    public bool Dry { get; set; }
    /// <summary>Where the boss lives: "high", "volcano" or "sea". Anywhere far from the town otherwise.</summary>
    public string? Lair { get; set; }
}

public sealed class LandFaction
{
    public string Id { get; set; } = "";
    public string[] Homes { get; set; } = [];
    public bool Wanders { get; set; }
    /// <summary>Where it keeps a small outpost when it has no home. Other factions are then absent.</summary>
    public string? Outpost { get; set; }
    public bool HasHome(IReadOnlyCollection<string> lands) => Wanders || Homes.Any(lands.Contains);
}

public sealed class OutpostDef
{
    public string Id { get; set; } = "";
    /// <summary>The land whose creatures, weather and hazards it has.</summary>
    public string Copies { get; set; } = "";
    /// <summary>A world with one of these lands doesn't need the outpost.</summary>
    public string[] Unless { get; set; } = [];
    /// <summary>On the Great Range: "peak", "root", "range", "cave" or "cliff".</summary>
    public string Where { get; set; } = "";
    /// <summary>What race deeds find here, and the forms that need it.</summary>
    public string Offers { get; set; } = "";
    public string[] Forms { get; set; } = [];
    /// <summary>In-game days until the nest of a slain or succeeded old dragon has another.</summary>
    public double? ReturnsAfterDays { get; set; }
}

public sealed class TitanDef
{
    public string Boss { get; set; } = "";
    /// <summary>In a world without that boss, the first of these that is there takes its place in the deeds of the forms below.</summary>
    public string[] ReplacedBy { get; set; } = [];
    public string[] Forms { get; set; } = [];
}

public sealed class BarrenDef
{
    /// <summary>A land that is poor in this aspect is barren.</summary>
    public string PoorIn { get; set; } = "";
    /// <summary>These outposts count as barren too.</summary>
    public string[] Outposts { get; set; } = [];
    public string[] Forms { get; set; } = [];
}

public sealed class AnomalyDef
{
    public string Id { get; set; } = "";
    public double Weight { get; set; }
    /// <summary>Only rolled in worlds that have this land.</summary>
    public string? Needs { get; set; }
}
