namespace Soulbound.Rules;

/// <summary>data/areas.json: who lives in the areas of a land and what grows there. Lands that aren't in it are not built yet.</summary>
public sealed class AreaSet
{
    public int SchemaVersion { get; set; }
    public AreaRules Rules { get; set; } = new();
    public List<LandLife> Lands { get; set; } = [];
    public LandLife? this[string land] => Lands.Find(l => l.Id == land);
}

public sealed class AreaRules
{
    /// <summary>The lowest and the highest level of the creatures in an area, by its danger tier.</summary>
    public int[][] Levels { get; set; } = [];
    /// <summary>The core of a land's fixed dungeon, by the danger tier it lies in.</summary>
    public Dictionary<int, string> Cores { get; set; } = new();
    /// <summary>The same for the dungeons that grow anywhere else in the land.</summary>
    public Dictionary<int, string> WildCores { get; set; } = new();
    /// <summary>The tiers of creature that live in a dungeon, by its core.</summary>
    public Dictionary<string, string[]> Inside { get; set; } = new();
    /// <summary>The same for the other kinds of area. In a haven's area they live on the land around the walls, never inside.</summary>
    public Dictionary<string, string[]> Living { get; set; } = new();
    /// <summary>The levels of the one Common kind on the land around a haven. It stands far out and always alone.</summary>
    public int[] LonelyLevels { get; set; } = [];
    public WandererRule Wanderer { get; set; } = new();
    public SleeperRule Sleeper { get; set; } = new();
    /// <summary>Creatures that belong to no land's own list although the game has them, such as the Slayers, who go everywhere.</summary>
    public string[] Elsewhere { get; set; } = [];
    public FillRules Fill { get; set; } = new();
    public DungeonRules Dungeon { get; set; } = new();
}

/// <summary>The Young Dragon: one in each world, in the wilds of a dangerous land that the seed picks.</summary>
public sealed class WandererRule { public string Creature { get; set; } = ""; public int FromTier { get; set; } }

/// <summary>The old dragon of the two dragon deeds. Its nest is in the wilds of one land, or in an outpost where a world lacks that land. How soon another settles there is in lands.json.</summary>
public sealed class SleeperRule
{
    public string Creature { get; set; } = "";
    public string Land { get; set; } = "";
    public string Outpost { get; set; } = "";
    /// <summary>In-game days until it gives the same player coin and what is in its body again. It returns sooner than a boss, so this keeps it from paying more.</summary>
    public double PaysAgainAfterDays { get; set; }
}

/// <summary>What is alive in one land.</summary>
public sealed class LandLife
{
    public string Id { get; set; } = "";
    /// <summary>Every kind of the land but its boss.</summary>
    public string[] Creatures { get; set; } = [];
    /// <summary>The Common kind that a new life can find around the haven, or it would have too little to grow on.</summary>
    public string Lonely { get; set; } = "";
    /// <summary>Who lives in one kind of area where the rule by tiers doesn't fit, such as the Old Ruin.</summary>
    public Dictionary<string, string[]> Own { get; set; } = new();
    /// <summary>The levels there, if they aren't those of the danger tier.</summary>
    public Dictionary<string, int[]> Levels { get; set; } = new();
    /// <summary>What can be gathered in each kind of area, in as many spots as the land has room for.</summary>
    public Dictionary<string, string[]> Grows { get; set; } = new();
    /// <summary>What has exactly one spot there.</summary>
    public Dictionary<string, string[]> Single { get; set; } = new();
}

/// <summary>A kind of creature in an area, and how strong it is there.</summary>
public sealed record Dweller(CreatureDef Creature, int Lowest, int Highest)
{
    /// <summary>Its level at a share of the way from the haven's side of the area, 0, to the far side, 1. The land grows harder the farther it is from the town.</summary>
    public int LevelAt(double share) => Lowest + (int)Math.Round((Highest - Lowest) * Math.Clamp(share, 0, 1));
}

/// <summary>One of the areas of a land, wherever the seed puts it.</summary>
public sealed record AreaDef(string Id, LandDef Land, AreaKind Kind)
{
    public int Tier => Land.Tiers[(int)Kind];
}

/// <summary>Questions about an area that the map, the game and the tests ask.</summary>
public static class Areas
{
    /// <summary>All 60 areas, also of lands that aren't built yet.</summary>
    public static IEnumerable<AreaDef> All(ContentSet c) => c.Lands.Lands.SelectMany(l => l.Areas.Select((a, i) => new AreaDef(a, l, (AreaKind)i)));
    public static AreaDef Of(ContentSet c, string area) => All(c).First(a => a.Id == area);
    public static AreaDef Of(ContentSet c, string land, AreaKind kind) => new(c.Lands[land].Areas[(int)kind], c.Lands[land], kind);

    /// <summary>The two hazards that come here. They belong to the land, not to the area.</summary>
    public static RegionHazards HazardsOf(ContentSet c, AreaDef area) => c.Config.Spec.Hazards.Regions[area.Land.Id];
    /// <summary>What <see cref="Hazards"/> has to know about a spot in this area. <paramref name="inside"/> is a town or a dungeon: no hazard comes there, except in dungeons of lands whose own hazards are underground.</summary>
    public static Surroundings Around(ContentSet c, AreaDef area, bool inside = false) => new(area.Land.Id, area.Tier, Safe: inside && !(area.Kind != AreaKind.Haven && c.Config.Spec.Hazards.Underground.Contains(area.Land.Id)));

    /// <summary>The name <see cref="Hazards"/> knows a region by. At the Wellspring those of every land come.</summary>
    public static string HazardsAt(ContentSet c, string region) => region == LandSet.Wellspring ? c.Config.Spec.Hazards.AnyRegion : region;

    /// <summary>A region by its id: one of the 40 of regions.json, or a land of a seeded world as it is in every world. <see cref="Whereabouts"/> knows the lands of one world more closely.</summary>
    public static RegionDef Region(ContentSet c, string id)
    {
        if (id == LandSet.Wellspring) return new() { Id = id, DangerTier = c.Lands.Rules.WellspringTier, Sunlit = true, Aether = LandSet.Aspects.ToDictionary(a => a, _ => c.Lands.Rules.Rich) };
        if (c.Regions.TryGetValue(id, out var small)) return small; var land = c.Lands[id];
        return Region(new AreaDef(land.Areas[0], land, AreaKind.Haven), null, land.Rich.Select(a => (a, c.Lands.Rules.Rich)).Concat(land.Poor.Select(a => (a, c.Lands.Rules.Poor))).ToDictionary(p => p.a, p => p.Item2));
    }
    internal static RegionDef Region(AreaDef area, string? terrain, IReadOnlyDictionary<string, double> aether) => new() { Id = area.Land.Id, DangerTier = area.Tier, Aether = new(aether), Terrain = terrain, Sunlit = !area.Land.Below, HasTown = area.Kind == AreaKind.Haven, HasShrine = area.Kind == AreaKind.Haven };
    /// <summary>Whether there is such a region, small or large.</summary>
    public static bool Knows(ContentSet c, string id) => c.Regions.ContainsKey(id) || id == LandSet.Wellspring || c.Lands.Lands.Exists(l => l.Id == id);
    /// <summary>What a region is called.</summary>
    public static string NameOf(ContentSet c, string id) => c.Name(c.Regions.ContainsKey(id) ? "region" : "land", id);

    /// <summary>The name of an area, a dungeon, an outpost or the Wellspring.</summary>
    public static string PlaceName(ContentSet c, string id) => id == LandSet.Wellspring ? c.Name("land", id) : c.Name(c.Lands.Outposts.Exists(o => o.Id == id) ? "outpost" : c.Lands.Lands.Exists(l => l.Dens.Contains(id)) ? "den" : "area", id);

    /// <summary>The core of the land's fixed dungeon.</summary>
    public static string CoreOf(ContentSet c, LandDef land) => c.Areas.Rules.Cores[land.Tiers[(int)AreaKind.Dungeon]];

    /// <summary>The core of a dungeon in a world: that of the land's own one, or what the danger around the spot makes of it.</summary>
    public static string CoreOf(ContentSet c, WorldPlace p) => c.Lands[p.Land].Dens.Contains(p.Id) ? c.Areas.Rules.WildCores[p.Tier] : CoreOf(c, c.Lands[p.Land]);

    private static readonly string[] AllTiers = ["lesser", "common", "elite", "champion", "calamity"];

    /// <summary>Everyone who lives here, weakest kinds first, and the old dragon where its nest is. The Young Dragon depends on the world, see <see cref="WandererLand"/>.</summary>
    public static IReadOnlyList<Dweller> Living(ContentSet c, AreaDef area)
    {
        if (c.Areas[area.Land.Id] is not { } life) return []; var r = c.Areas.Rules; var kind = area.Kind.ToString().ToLowerInvariant(); var levels = life.Levels.GetValueOrDefault(kind) ?? r.Levels[area.Tier - 1];
        var own = life.Own.GetValueOrDefault(kind); var tiers = own is not null ? AllTiers : area.Kind == AreaKind.Dungeon ? r.Inside[CoreOf(c, area.Land)] : r.Living[kind];
        var found = (own ?? life.Creatures).Select(id => c.Creatures[id]).Where(x => tiers.Contains(x.Tier)).OrderBy(x => Array.IndexOf(AllTiers, x.Tier)).Select(x => new Dweller(x, levels[0], levels[1])).ToList();
        if (area.Kind == AreaKind.Haven) found.Add(new(c.Creatures[life.Lonely], r.LonelyLevels[0], r.LonelyLevels[1]));
        if (area.Kind == AreaKind.Boss) found.Add(new(c.Creatures[area.Land.Boss!], levels[1], levels[1]));
        if (area.Kind == AreaKind.Wilds && area.Land.Id == r.Sleeper.Land) found.Add(new(c.Creatures[r.Sleeper.Creature], levels[1], levels[1]));
        return found;
    }

    /// <summary>Who lives in an outpost: every kind of the wilds it copies. The old dragon is only in its own nest.</summary>
    public static IReadOnlyList<Dweller> Living(ContentSet c, OutpostDef outpost) => [.. Living(c, Of(c, outpost.Copies, AreaKind.Wilds)).Where(d => d.Creature.Id != c.Areas.Rules.Sleeper.Creature || outpost.Id == c.Areas.Rules.Sleeper.Outpost)];

    /// <summary>Who fills the rooms of the land's dungeon: its creatures up to what the core allows. The mimic by the treasure and those who guard doors and cores come on top.</summary>
    public static IReadOnlyList<Dweller> Lairs(ContentSet c, AreaDef area)
    {
        var life = c.Areas[area.Land.Id]!; return Lairs(c, area.Land, CoreOf(c, area.Land), life.Levels.GetValueOrDefault("dungeon") ?? c.Areas.Rules.Levels[area.Tier - 1]);
    }
    /// <summary>The same for a dungeon in a world, which may be one of those that grew later.</summary>
    public static IReadOnlyList<Dweller> Lairs(ContentSet c, WorldPlace p) => c.Lands[p.Land].Dens.Contains(p.Id) ? Lairs(c, c.Lands[p.Land], CoreOf(c, p), c.Areas.Rules.Levels[p.Tier - 1]) : Lairs(c, Of(c, p.Id));

    private static IReadOnlyList<Dweller> Lairs(ContentSet c, LandDef land, string core, int[] levels)
    {
        var life = c.Areas[land.Id]!; var tiers = c.Areas.Rules.Inside[core];
        return [.. life.Creatures.Select(id => c.Creatures[id]).Where(x => tiers.Contains(x.Tier)).OrderBy(x => Array.IndexOf(AllTiers, x.Tier)).Select(x => new Dweller(x, levels[0], levels[1]))];
    }

    /// <summary>The land whose wilds are the home of this world's one Young Dragon.</summary>
    public static LandDef WandererLand(ContentSet c, WorldFacts world)
    {
        var lands = c.Lands.Lands.Where(l => world.Has(l.Id) && l.Tiers[(int)AreaKind.Wilds] >= c.Areas.Rules.Wanderer.FromTier).ToList();
        return lands[(int)(SeedDraw.Share(world.Seed, "wanderer", 0) * lands.Count)];
    }

    /// <summary>The Young Dragon as it stands in its land: always alone, at the level of the wilds.</summary>
    public static Dweller Wanderer(ContentSet c, WorldFacts world)
    {
        var levels = c.Areas.Rules.Levels[WandererLand(c, world).Tiers[(int)AreaKind.Wilds] - 1]; return new(c.Creatures[c.Areas.Rules.Wanderer.Creature], levels[0], levels[1]);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentSet, System.Collections.Concurrent.ConcurrentDictionary<ulong, IReadOnlyDictionary<string, int>>> Highest = [];
    /// <summary>Every kind of foe that is at home in a world, with the highest level it can have there. Without a seed: in all lands there are.</summary>
    public static IReadOnlyDictionary<string, int> HighestLevels(ContentSet c, ulong? seed)
    {
        return seed is { } s ? Highest.GetValue(c, static _ => []).GetOrAdd(s, _ => Of(c.Lands.Facts(s))) : Of(null);
        IReadOnlyDictionary<string, int> Of(WorldFacts? world)
        {
            var all = All(c).Where(a => world?.Has(a.Land.Id) != false).SelectMany(a => a.Kind == AreaKind.Dungeon && c.Areas[a.Land.Id] is not null ? Living(c, a).Concat(Lairs(c, a)) : Living(c, a)); if (world is not null) all = all.Append(Wanderer(c, world));
            return all.GroupBy(d => d.Creature.Id).ToDictionary(g => g.Key, g => g.Max(d => d.Highest));
        }
    }

    /// <summary>What can be gathered here, and whether there is only one spot of it.</summary>
    public static IEnumerable<(MaterialDef What, bool OneSpot)> Growing(ContentSet c, AreaDef area)
    {
        if (c.Areas[area.Land.Id] is not { } life) yield break; var kind = area.Kind.ToString().ToLowerInvariant();
        foreach (var id in life.Grows.GetValueOrDefault(kind, [])) yield return (c.Materials[id], false);
        foreach (var id in life.Single.GetValueOrDefault(kind, [])) yield return (c.Materials[id], true);
    }
}
