using System.Text.Json;

namespace Soulbound.Rules;

/// <summary>One clause of a rule. A rule is a list of clauses that must all hold.</summary>
public sealed class Clause
{
    public string? Affinity { get; set; }          // with CurrentGte / LifetimeGte
    public double? CurrentGte { get; set; }
    public double? LifetimeGte { get; set; }
    public string? Counter { get; set; }           // with Gte
    public double? Gte { get; set; }
    public string? Distinct { get; set; }          // distinct-context set name, with DistinctGte
    public int? DistinctGte { get; set; }
    public string? Owns { get; set; }
    public string? Race { get; set; }
    public string[]? TopAffinityAny { get; set; }  // top lifetime affinity is one of these
    public double? PacifismGte { get; set; }       // spared ÷ (spared + defeated)
}

public sealed class SkillEvolution { public string To { get; set; } = ""; public int AtMastery { get; set; } = 10; public string Usage { get; set; } = ""; }

public sealed class SkillDef
{
    public string Id { get; set; } = "";
    public int? Number { get; set; }
    public string Tier { get; set; } = "basic";
    public string Category { get; set; } = "active";
    public string System { get; set; } = "none";   // magic | will | astral | none
    public string[] Tags { get; set; } = [];
    public double? Power { get; set; }
    public string? Aspect { get; set; }
    public List<Clause>? Unlock { get; set; }       // null = granted another way (evolution, race)
    public string UnlockText { get; set; } = "";
    public string Effect { get; set; } = "";
    public string Target { get; set; } = "single"; // single | area
    public List<SkillEvolution> Evolves { get; set; } = [];
    public string Source { get; set; } = "designer";
}

public sealed class RaceSkill { public string Id { get; set; } = ""; public int? Number { get; set; } public string Name { get; set; } = ""; }

public sealed class FormDef
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public int Stage { get; set; }
    public string[] From { get; set; } = [];
    public string ConditionText { get; set; } = "";
    public List<Clause>? Rule { get; set; }         // null = needs a system Phase 1 does not simulate; the branch stays locked
    public string Gains { get; set; } = "";
    public string? Source { get; set; }
}

public sealed class RaceDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Kind { get; set; } = "body";       // body | slime | spirit
    public string StartClass { get; set; } = "average";
    public string Rarity { get; set; } = "common";
    public double BaseArmor { get; set; }
    public double FireMultiplier { get; set; } = 1;
    public string[] AffinityBonusTags { get; set; } = [];
    public double AffinityBonus { get; set; }
    public double NoveltyBonus { get; set; }
    public double BasicUnlockSpeedup { get; set; }
    public RaceSkill LockedSkill { get; set; } = new();
    public string HardLimit { get; set; } = "";
    public List<FormDef> Forms { get; set; } = [];
}

public sealed class CreatureDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Name { get; set; } = "";
    public string Family { get; set; } = "";
    public string Tier { get; set; } = "lesser";
    public string Behavior { get; set; } = "";
    public string Power { get; set; } = "will";      // will | magic | astral
    public string[] Tags { get; set; } = [];
    public string[] Regions { get; set; } = [];
    public string? Teaches { get; set; }
    public bool Terror { get; set; }
    public bool Humanoid { get; set; }
}

public sealed class RegionDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Name { get; set; } = "";
    public int DangerTier { get; set; }
    public Dictionary<string, double> Aether { get; set; } = new();
    public string[] Neighbors { get; set; } = [];
    public bool Sunlit { get; set; }
    public bool HasShrine { get; set; }
    public bool HasTown { get; set; }
}

public sealed class ContentSet
{
    public required GameConfig Config { get; init; }
    public required Dictionary<string, RaceDef> Races { get; init; }
    public required Dictionary<string, SkillDef> Skills { get; init; }
    public required Dictionary<string, CreatureDef> Creatures { get; init; }
    public required Dictionary<string, RegionDef> Regions { get; init; }
    public required Dictionary<string, string> Strings { get; init; }
    public required HashSet<string> Tags { get; init; }

    public string Name(string kind, string id) => Strings.TryGetValue($"{kind}.{id}", out var s) ? s : id;

    public static ContentSet Load(string dataDir)
    {
        var opts = GameConfig.JsonOptions;
        T Read<T>(string file, Func<T, int> versionOf)
        {
            var path = Path.Combine(dataDir, file);
            var v = JsonSerializer.Deserialize<T>(File.ReadAllText(path), opts) ?? throw new InvalidDataException($"{file} is empty");
            if (versionOf(v) != 1) throw new InvalidDataException($"{file}: unsupported schemaVersion {versionOf(v)}");
            return v;
        }
        var config = Read<GameConfig>("config.json", c => c.SchemaVersion);
        var races = Read<RacesFile>("races.json", f => f.SchemaVersion);
        var skills = Read<SkillsFile>("skills.json", f => f.SchemaVersion);
        var creatures = Read<CreaturesFile>("creatures.json", f => f.SchemaVersion);
        var regions = Read<RegionsFile>("regions.json", f => f.SchemaVersion);
        var strings = Read<StringsFile>("strings.en.json", f => f.SchemaVersion);
        var tags = Read<TagsFile>("tags.json", f => f.SchemaVersion);
        return new ContentSet
        {
            Config = config,
            Races = races.Races.ToDictionary(r => r.Id),
            Skills = skills.Skills.ToDictionary(s => s.Id),
            Creatures = creatures.Creatures.ToDictionary(c => c.Id),
            Regions = regions.Regions.ToDictionary(r => r.Id),
            Strings = strings.Strings,
            Tags = tags.Families.Values.SelectMany(x => x).ToHashSet(),
        };
    }

    private sealed class RacesFile { public int SchemaVersion { get; set; } public List<RaceDef> Races { get; set; } = []; }
    private sealed class SkillsFile { public int SchemaVersion { get; set; } public List<SkillDef> Skills { get; set; } = []; }
    private sealed class CreaturesFile { public int SchemaVersion { get; set; } public List<CreatureDef> Creatures { get; set; } = []; }
    private sealed class RegionsFile { public int SchemaVersion { get; set; } public List<RegionDef> Regions { get; set; } = []; }
    private sealed class StringsFile { public int SchemaVersion { get; set; } public Dictionary<string, string> Strings { get; set; } = new(); }
    private sealed class TagsFile { public int SchemaVersion { get; set; } public Dictionary<string, string[]> Families { get; set; } = new(); }
}

/// <summary>Counter names the simulator emits. Rules may only reference these (the validator checks).</summary>
public static class Counters
{
    public const string Kills = "kills", EliteKills = "elite_kills", ChampionKills = "champion_kills", FormKills = "form_kills",
        Absorbs = "absorbs", Spares = "spares", Heals = "heals", DamageTaken = "damage_taken", FightsOutnumbered = "fights_outnumbered",
        Ambushes = "ambushes", NearDeathFights = "near_death_fights", FireDamageSurvived = "fire_damage_survived", ColdDamageSurvived = "cold_damage_survived",
        PoisonDamageSurvived = "poison_damage_survived", Discoveries = "discoveries", RegionsVisited = "regions_visited", ShrinesMeditated = "shrines_meditated",
        Meditations = "meditations", Crafts = "crafts", TownsDefended = "towns_defended", PeopleProtected = "people_protected", DuelsWon = "duels_won",
        BlocksMade = "blocks_made", RangedHits = "ranged_hits", StealthKills = "stealth_kills", TerrorFoesFaced = "terror_foes_faced", TrailsFollowed = "trails_followed";

    public static readonly HashSet<string> All = typeof(Counters).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
    public static readonly HashSet<string> DistinctSets = ["species", "damage_sources"];
}

public static class ContentValidator
{
    private static readonly string[] Tiers = ["title", "basic", "advanced", "unique", "mythic", "soul", "unison"];
    private static readonly string[] CreatureTiers = ["lesser", "common", "elite", "champion", "calamity"];

    /// <summary>Returns every problem found; an empty list means the catalog is valid. Hand-written entries pass the same checks generated ones would.</summary>
    public static List<string> Validate(ContentSet c)
    {
        var errs = new List<string>();
        var budgets = c.Config.Spec.PowerBudgets;

        foreach (var s in c.Skills.Values)
        {
            if (!Tiers.Contains(s.Tier)) errs.Add($"skill {s.Id}: unknown tier '{s.Tier}'");
            if (s.Tier == "soul" || s.Tier == "mythic" || s.Tier == "unison" || s.Tier == "title") { /* not used in starter data */ }
            else if (s.Power is { } p && p > budgets.ForTier(s.Tier)) errs.Add($"skill {s.Id}: power {p} exceeds the {s.Tier} budget of {budgets.ForTier(s.Tier)}");
            if (s.Category == "active" && s.Power is null) errs.Add($"skill {s.Id}: active skills need a power");
            if (s.System is not ("magic" or "will" or "astral" or "none")) errs.Add($"skill {s.Id}: unknown system '{s.System}'");
            foreach (var t in s.Tags) if (!c.Tags.Contains(t)) errs.Add($"skill {s.Id}: unknown tag '{t}'");
            foreach (var e in s.Evolves)
            {
                if (!c.Skills.ContainsKey(e.To)) errs.Add($"skill {s.Id}: evolves into unknown skill '{e.To}'");
                if (e.Usage is not ("group" or "single" or "fleeing")) errs.Add($"skill {s.Id}: unknown evolution usage '{e.Usage}'");
            }
            CheckRule(errs, $"skill {s.Id}", s.Unlock, c);
        }

        foreach (var r in c.Races.Values)
        {
            if (!c.Config.Spec.RarityDrawWeights.ContainsKey(r.Rarity)) errs.Add($"race {r.Id}: unknown rarity '{r.Rarity}'");
            if (r.Kind != "spirit") { try { c.Config.Spec.StartStats.ForClass(r.StartClass); } catch (ArgumentException e) { errs.Add($"race {r.Id}: {e.Message}"); } }
            var byId = r.Forms.ToDictionary(f => f.Id);
            if (byId.Count != r.Forms.Count) errs.Add($"race {r.Id}: duplicate form ids");
            foreach (var f in r.Forms)
            {
                if (f.Stage < 2 || f.Stage > 7) errs.Add($"form {f.Id}: stage {f.Stage} out of range");
                foreach (var parent in f.From)
                {
                    var parentStage = parent == r.Id ? 1 : byId.TryGetValue(parent, out var pf) ? pf.Stage : -1;
                    if (parentStage < 0) errs.Add($"form {f.Id}: unknown parent '{parent}'");
                    else if (parentStage != f.Stage - 1) errs.Add($"form {f.Id}: stage {f.Stage} but parent '{parent}' is stage {parentStage}");
                }
                CheckRule(errs, $"form {f.Id}", f.Rule, c);
            }
        }

        foreach (var cr in c.Creatures.Values)
        {
            if (!CreatureTiers.Contains(cr.Tier)) errs.Add($"creature {cr.Id}: unknown tier '{cr.Tier}'");
            if (!c.Config.Assumed.Combat.CreatureTiers.ContainsKey(cr.Tier)) errs.Add($"creature {cr.Id}: no stats for tier '{cr.Tier}'");
            foreach (var rg in cr.Regions) if (!c.Regions.ContainsKey(rg)) errs.Add($"creature {cr.Id}: unknown region '{rg}'");
            if (cr.Teaches is { } t && !c.Skills.ContainsKey(t)) errs.Add($"creature {cr.Id}: teaches unknown skill '{t}'");
            foreach (var t2 in cr.Tags) if (!c.Tags.Contains(t2)) errs.Add($"creature {cr.Id}: unknown tag '{t2}'");
        }

        foreach (var rg in c.Regions.Values)
        {
            foreach (var n in rg.Neighbors)
            {
                if (!c.Regions.TryGetValue(n, out var other)) errs.Add($"region {rg.Id}: unknown neighbor '{n}'");
                else if (!other.Neighbors.Contains(rg.Id)) errs.Add($"region {rg.Id}: neighbor '{n}' does not link back");
            }
            if (!c.Creatures.Values.Any(x => x.Regions.Contains(rg.Id))) errs.Add($"region {rg.Id}: no creature lives here");
        }
        return errs;
    }

    private static void CheckRule(List<string> errs, string owner, List<Clause>? rule, ContentSet c)
    {
        if (rule is null) return;
        foreach (var cl in rule)
        {
            if (cl.Counter is { } ct && !Counters.All.Contains(ct)) errs.Add($"{owner}: rule uses counter '{ct}', which the simulator does not emit");
            if (cl.Distinct is { } d && !Counters.DistinctSets.Contains(d)) errs.Add($"{owner}: rule uses unknown distinct set '{d}'");
            if (cl.Affinity is { } a && !c.Tags.Contains(a)) errs.Add($"{owner}: rule uses unknown tag '{a}'");
            if (cl.TopAffinityAny is { } ta) foreach (var t in ta) if (!c.Tags.Contains(t)) errs.Add($"{owner}: rule uses unknown tag '{t}'");
            if (cl.Owns is { } o && !c.Skills.ContainsKey(o)) errs.Add($"{owner}: rule needs unknown skill '{o}'");
            if (cl.Race is { } r && !c.Races.ContainsKey(r)) errs.Add($"{owner}: rule names unknown race '{r}'");
        }
    }
}
