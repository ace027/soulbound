using System.Text.Json;
using System.Text.Json.Serialization;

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
    public string[]? TopAffinityAny { get; set; }  // the top Form affinity (earned since the last evolution) is one of these
    public double? PacifismGte { get; set; }       // spared ÷ (spared + defeated)
    public List<Clause>? AnyOf { get; set; }       // holds when at least one of these holds ("absorb 50 foes, or 50 kinds of ...")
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
    public string Target { get; set; } = "single"; // single | area
    public List<SkillEvolution> Evolves { get; set; } = [];
    public string Source { get; set; } = "designer";
    /// <summary>The recipe of a spell. Null where the spec gives none.</summary>
    public Weave? Weave { get; set; }
    /// <summary>A beginner can take this spell up on the Weaving page. False for one that is built, but waits.</summary>
    public bool Offered { get; set; } = true;
    /// <summary>A status effect it puts on whoever it hits. Only the played game reads this.</summary>
    public Inflicts? Inflicts { get; set; }
    /// <summary>What its hit does besides hurting. Left out: what its compound does, if it is one. See <see cref="SkillPlans"/>.</summary>
    public List<HitEffect>? Effects { get; set; }
    /// <summary>Only the played game has this skill so far. The simulator can't earn it, so its results don't change.</summary>
    [JsonIgnore] public bool GameOnly { get; internal set; }
}

public sealed class RaceSkill { public string Id { get; set; } = ""; public int? Number { get; set; } }

public sealed class FormDef
{
    public string Id { get; set; } = "";
    public int Stage { get; set; }
    public string[] From { get; set; } = [];
    public List<Clause>? Rule { get; set; }         // null = needs a system Phase 1 does not simulate; the branch stays locked
    public string? Source { get; set; }
    /// <summary>It takes a race's limit away: this form holds and wears gear.</summary>
    public bool HoldsGear { get; set; }
    /// <summary>Light metal armor no longer drains this Elf.</summary>
    public bool WearsLightMetal { get; set; }
    /// <summary>For whoever edits the data: what stands in for what, and when to look again. Nothing reads it.</summary>
    public string? Note { get; set; }
}

/// <summary>Words that stand for the element a life was born with, for races that are born with one. A form's rule can ask for affinity with its <see cref="Own"/> element or with <see cref="Another"/> of the race's elements.</summary>
public static class RaceElement
{
    public const string Own = "own_element", Opposite = "opposite_element", Another = "another_element";
    /// <summary>Whether a list of tags covers one, for a life with this element (or none).</summary>
    public static bool Covers(string[] tags, string tag, string? element) => tags.Contains(tag) || element == tag && tags.Contains(Own);
}

/// <summary>The pace and power of a body's own blows.</summary>
public sealed class OwnBlows
{
    public double Seconds { get; set; }
    public double Power { get; set; }
}

public sealed class RaceDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Category { get; set; } = "";
    public string Kind { get; set; } = "body";       // body | slime | spirit
    public string StartClass { get; set; } = "average";
    public string Rarity { get; set; } = "common";
    public double BaseArmor { get; set; }
    /// <summary>How much harder a foe with a tag hits this race: 2 is double, 0 is immune. Tags not named here change nothing.</summary>
    public Dictionary<string, double> DamageTaken { get; set; } = new();
    /// <summary>The elements a life of this race can be born with, one each. Empty for most races. Lists of tags may then say <see cref="RaceElement.Own"/>, and <see cref="DamageTaken"/> also <see cref="RaceElement.Opposite"/>.</summary>
    public string[] Elements { get; set; } = [];
    /// <summary>What killing with claws, bites and dives feeds besides melee (Numbers tab, natural attacks).</summary>
    public string[] NaturalAttackTags { get; set; } = [];
    /// <summary>It can't hold a weapon, so it never opens a fight at range with one.</summary>
    public bool NoHands { get; set; }
    /// <summary>All affinity gained, times this (Races tab: Dragonkin gain 30% less).</summary>
    public double AffinityGain { get; set; } = 1;
    public double CoreMultiplier { get; set; } = 1;
    public string[] AffinityBonusTags { get; set; } = [];
    public double AffinityBonus { get; set; }
    public double NoveltyBonus { get; set; }
    public double BasicUnlockSpeedup { get; set; }
    public RaceSkill LockedSkill { get; set; } = new();
    /// <summary>A body that can't hold or wear gear. Its own claws and hide get better by stage.</summary>
    public bool NoGear { get; set; }
    /// <summary>It is armor itself, so it wears none. It can hold weapons.</summary>
    public bool OwnArmor { get; set; }
    /// <summary>How this body strikes until it can hold gear, if not as bare hands do.</summary>
    public OwnBlows? OwnBlows { get; set; }
    /// <summary>Metal armor drains this race's motes.</summary>
    public bool MetalDrains { get; set; }
    public List<FormDef> Forms { get; set; } = [];

    private bool? _countsTime;
    /// <summary>Whether a form of this race asks for time spent somewhere, so that other lives needn't keep count.</summary>
    [JsonIgnore] public bool CountsTimeInPlaces => _countsTime ??= Forms.SelectMany(f => f.Rule ?? []).SelectMany(cl => cl.AnyOf ?? [cl]).Any(cl => cl.Counter is Counters.MinutesInTundra or Counters.MinutesInElement);
}

public sealed class CreatureDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Family { get; set; } = "";
    public string Tier { get; set; } = "lesser";
    public string Behavior { get; set; } = "";
    public string Power { get; set; } = "will";      // will | magic | astral
    public string[] Tags { get; set; } = [];
    public string[] Regions { get; set; } = [];
    public string? Teaches { get; set; }
    /// <summary>What only the played game knows it teaches. The simulator has no such skill, and must not throw dice for it.</summary>
    public string? TeachesHere { get; set; }
    public bool Terror { get; set; }
    public bool Humanoid { get; set; }
    /// <summary>Only the played game has this creature so far. The simulator never meets it, so its results don't change.</summary>
    [JsonIgnore] public bool GameOnly { get; internal set; }
    /// <summary>It leaves players alone until one strikes it, unless their race is of a kind it hunts.</summary>
    public bool Provoked { get; set; }
    /// <summary>Race categories it hunts on sight.</summary>
    public string[] Hunts { get; set; } = [];
    /// <summary>It guards a town, so it turns on those the town keeps out.</summary>
    public bool GuardsTown { get; set; }
    /// <summary>The faction it serves, whose people take it amiss when it is hurt. Null for all who serve nobody, such as raiders and bandits.</summary>
    public string? Faction { get; set; }
    /// <summary>What it does when it is nearly beaten: a thinking foe "surrenders", unless it fights on (<see cref="SparingSpec.FightsOnChance"/>). A beast "flees" only where a quest is about it, and otherwise fights to the end. Null for what never gives up: constructs, elementals, mindless undead, leaders, the brave, and guards at their post.</summary>
    public string? GivesUp { get; set; }
    [JsonIgnore] public bool Surrenders => GivesUp == "surrenders";
    /// <summary>A beast that would run if it ever gave up. Its tracks home can be followed.</summary>
    [JsonIgnore] public bool Flees => GivesUp == "flees";
    /// <summary>The material in its body. Null for creatures the played game hasn't got yet.</summary>
    public string? Drops { get; set; }
    /// <summary>The meat a beast always leaves.</summary>
    public string? Meat { get; set; }
    /// <summary>The same for a beast that the simulator meets too. Its bots cook with what they find, so there it leaves none, and the reports stay as they are.</summary>
    [JsonIgnore] public string? PlayedMeat { get; internal set; }
    /// <summary>As strong as a boss, but it counts for no deed that asks for one: the old dragon in its nest.</summary>
    public bool NoBoss { get; set; }
    /// <summary>What a deed means by a boss (Bestiary tab, Unlock terms).</summary>
    [JsonIgnore] public bool IsBoss => Tier == "calamity" && !NoBoss;
    /// <summary>What a person may be wearing. People leave this instead of a material.</summary>
    public string[] Wears { get; set; } = [];

    /// <summary>Whether it goes for this life unprovoked.</summary>
    public bool AttacksFirst(LifeState life) => !Provoked || Hunts.Contains(life.Race.Category) || GuardsTown && !Reputation.TownOpen(life);
}

public sealed class RegionDef
{
    /// <summary>The same region with another aether.</summary>
    internal RegionDef With(Dictionary<string, double> aether) { var other = (RegionDef)MemberwiseClone(); other.Aether = aether; return other; }

    public string Id { get; set; } = "";
    public int Number { get; set; }
    public int DangerTier { get; set; }
    public Dictionary<string, double> Aether { get; set; } = new();
    public string[] Neighbors { get; set; } = [];
    /// <summary>How many of the region's discovery sites are caves. Marked by hand in regions.json, never worked out from names or aether.</summary>
    public int Caves { get; set; }
    /// <summary>The kind of land, where a deed asks for one. Only the tundra is marked so far.</summary>
    public string? Terrain { get; set; }
    public bool Sunlit { get; set; }
    public bool HasShrine { get; set; }
    public bool HasTown { get; set; }
    /// <summary>No environmental hazards strike here (Numbers tab: none in Sanctuary zones).</summary>
    public bool Sanctuary { get; set; }
    /// <summary>Somewhere a lingering hazard can be treated: a town or a Sanctuary.</summary>
    public bool Shelter => HasTown || Sanctuary;
}

public sealed class ContentSet
{
    public required GameConfig Config { get; init; }
    public required Dictionary<string, RaceDef> Races { get; init; }
    public required SkillBook Skills { get; init; }
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SpellPlan?> _grown = new();
    /// <summary>What a spell does that another one grew into. Its numbers stand with the general skills. Null for any other skill.</summary>
    public SpellPlan? GrownSpell(string id) => _grown.GetOrAdd(id, _ => Skills[id] is { Category: "active", System: "magic", Weave: null, Tier: not "basic" } && GeneralSkills.ById.GetValueOrDefault(id) is { Weave: not null } def ? Rules.GeneralSkills.Spell(this, def) : null);
    /// <summary>What a spell is woven from, whether its numbers stand with its skill or with the general skills. Null for one without a weave.</summary>
    public Weave? WeaveOf(string id) => Skills[id].Weave ?? GrownSpell(id)?.Skill.Weave;
    /// <summary>The aspects a skill weaves with, none if it isn't of magic.</summary>
    public IReadOnlyList<string> AspectsOf(string id) => WeaveOf(id) is { } w ? w.Aspects : Skills[id].Aspect is { } one ? [one] : [];
    /// <summary>The skills the simulator and the region server use.</summary>
    public IEnumerable<SkillDef> SimulatedSkills => Skills.Values.Where(s => !s.GameOnly);
    public required Dictionary<string, CreatureDef> Creatures { get; init; }
    /// <summary>The creatures the simulator and the region server use.</summary>
    public IEnumerable<CreatureDef> SimulatedCreatures => Creatures.Values.Where(c => !c.GameOnly);
    public required Dictionary<string, RegionDef> Regions { get; init; }
    public required Dictionary<string, string> Strings { get; init; }
    public required HashSet<string> Tags { get; init; }
    public required Dictionary<string, BirthrightDef> Birthrights { get; init; }
    public required AwakeningRules GiftRules { get; init; }
    public required List<SoulQuestion> SoulQuestions { get; init; }
    public required Dictionary<string, TitleDef> Titles { get; init; }
    public required Dictionary<string, MaterialDef> Materials { get; init; }
    public required Dictionary<string, GearDef> Gear { get; init; }
    internal List<RecipeDef> RecipeDefs { get; init; } = [];
    private Dictionary<string, Recipe>? _recipes;
    /// <summary>Everything that can be made, by id. Worked out from the materials, the gear and the recipes in items.json.</summary>
    public IReadOnlyDictionary<string, Recipe> Recipes => _recipes ??= Crafting.All(this);
    /// <summary>The named people of the played world, and how they judge a soul. The simulator has none.</summary>
    public required PeopleSet People { get; init; }
    /// <summary>The powers of the world, and what deeds are worth to them.</summary>
    public required FactionSet Factions { get; init; }
    /// <summary>What people ask of a soul, and what it is worth.</summary>
    public required QuestSet Quests { get; init; }
    /// <summary>The lands that worlds are made of, and what every world map keeps to. The simulator has its own small regions instead.</summary>
    public required LandSet Lands { get; init; }
    /// <summary>Who lives in each area of a land, and what grows there.</summary>
    public required AreaSet Areas { get; init; }
    /// <summary>One hidden place for each land. Empty in the repository: see <see cref="SecretSet"/>.</summary>
    public required SecretSet Secrets { get; init; }
    /// <summary>Moon, seasons, storms, great events and rifts.</summary>
    public required CalendarSet Calendar { get; init; }

    /// <summary>Compounds, stability, reactions and conflicts.</summary>
    public required MagicSet Magic { get; init; }
    /// <summary>How the general skills grow into each other.</summary>
    public required GrowthSet Growth { get; init; }
    /// <summary>Enchanting and runes.</summary>
    public required ImbuingSet Imbuing { get; init; }
    /// <summary>Techniques, Surge, pressure and the path to Unison.</summary>
    public required WillSet Will { get; init; }
    /// <summary>What golems are built of, and what they can do.</summary>
    public required GolemSet Golems { get; init; }
    /// <summary>How each boss fights.</summary>
    public required BossSet Bosses { get; init; }
    /// <summary>What the skills of races and their forms do.</summary>
    public required RaceSkillSet RaceSkills { get; init; }
    /// <summary>What the general skills do that the game doesn't have yet.</summary>
    public required SoulSet Soul { get; init; }
    public required OathSet Oaths { get; init; }
    /// <summary>Homes, hamlets and towns that players found.</summary>
    public required SettlementSet Settlements { get; init; }
    public required GeneralSkillSet GeneralSkills { get; init; }
    /// <summary>What the checks for new skills go by.</summary>
    public required GauntletSet Gauntlet { get; init; }

    private UnlockIndex? _unlockIndex;
    /// <summary>The skill rules, indexed by what they read. Rebuilt when skills are added; to change the rule of an existing skill, load a new content set.</summary>
    public UnlockIndex UnlockIndex
    {
        get
        {
            var index = _unlockIndex;   // two threads may both build it: the copies are alike, and a life that gets the other one only rechecks every skill once
            return index is not null && index.CatalogSize == Skills.Count ? index : _unlockIndex = new UnlockIndex(Skills.Values);
        }
    }
    /// <summary>Lets the tests play whole runs with the old full scan, to compare it with the indexed check.</summary>
    internal Func<LifeState, List<string>>? UnlockCheckForTests { get; set; }

    /// <summary>Display name for a thing; text lives in strings.en.json so the game can be translated later.</summary>
    public string Name(string kind, string id) => kind == "skill" && WillTechnique.Of(id) is { } t && Will.Fits(t) ? NameOf(t) : Text(kind, id, "name");
    /// <summary>A built technique is called after its parts: Crushing Sweep.</summary>
    private string NameOf(WillTechnique t) => string.Join(' ', t.Intents.Order(StringComparer.Ordinal).Select(i => Text("intent", i, "made")).Append(Text("form_of_will", t.Form, "name")));
    public string Text(string kind, string id, string field) => Strings.TryGetValue($"{kind}.{id}.{field}", out var s) ? s : id;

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
        var skillFiles = Directory.GetFiles(dataDir, "skills.*.json").OrderBy(f => f.EndsWith(".game.json")).ThenBy(f => f, StringComparer.Ordinal).Select(f => (f, Read<SkillsFile>(Path.GetFileName(f), s => s.SchemaVersion))).ToList();
        foreach (var (file, sf) in skillFiles)
            foreach (var s in sf.Skills)
                if ((s.System == "none" ? "general" : s.System) != sf.System) throw new InvalidDataException($"{Path.GetFileName(file)}: skill '{s.Id}' has system '{s.System}'");
                else s.GameOnly = file.EndsWith(".game.json");   // these come last, so the simulator's own skills keep their order
        var creatures = Read<CreaturesFile>("creatures.json", f => f.SchemaVersion);
        var gameOnly = Read<CreaturesFile>("creatures.game.json", f => f.SchemaVersion);
        foreach (var creature in gameOnly.Creatures) creature.GameOnly = true;
        var regions = Read<RegionsFile>("regions.json", f => f.SchemaVersion);
        foreach (var (id, body) in gameOnly.Bodies)
        {
            var one = creatures.Creatures.Find(x => x.Id == id) ?? throw new InvalidDataException($"creatures.game.json: bodies names '{id}', which isn't in creatures.json");
            one.Drops ??= body.Drops; one.PlayedMeat = body.Meat; if (one.Wears.Length == 0) one.Wears = body.Wears;
        }
        var strings = Read<StringsFile>("strings.en.json", f => f.SchemaVersion);
        var tags = Read<TagsFile>("tags.json", f => f.SchemaVersion);
        var birthrights = Read<BirthrightsFile>("birthrights.json", f => f.SchemaVersion);
        var titles = Read<TitlesFile>("titles.json", f => f.SchemaVersion);
        var items = Read<ItemsFile>("items.json", f => f.SchemaVersion); var generalSkills = Read<GeneralSkillSet>("general-skills.json", f => f.SchemaVersion);
        foreach (var (def, name, now) in Crafting.Follow(config, [.. items.Materials], items.Recipes, strings.Strings, generalSkills.Skills.Max(k => k.Mixes)).ToList()) { items.Materials.Add(def); strings.Strings[$"material.{def.Id}.name"] = name; if (now is not null) strings.Strings[$"material.{def.Id}.now"] = now; }
        var people = Read<PeopleSet>("people.json", f => f.SchemaVersion);
        var factions = Read<FactionSet>("factions.json", f => f.SchemaVersion);
        var quests = Read<QuestSet>("quests.json", f => f.SchemaVersion);
        var lands = Read<LandSet>("lands.json", f => f.SchemaVersion);
        var areas = Read<AreaSet>("areas.json", f => f.SchemaVersion);
        var calendar = Read<CalendarSet>("calendar.json", f => f.SchemaVersion);
        var magic = Read<MagicSet>("magic.json", f => f.SchemaVersion);
        var growth = Read<GrowthSet>("growth.json", f => f.SchemaVersion);
        var imbuing = Read<ImbuingSet>("imbuing.json", f => f.SchemaVersion);
        var will = Read<WillSet>("will.json", f => f.SchemaVersion);
        var golems = Read<GolemSet>("golems.json", f => f.SchemaVersion);
        var bosses = Read<BossSet>("bosses.json", f => f.SchemaVersion);
        var raceSkills = Read<RaceSkillSet>("race-skills.json", f => f.SchemaVersion);
        var gauntlet = Read<GauntletSet>("gauntlet.json", f => f.SchemaVersion);
        var soul = Read<SoulSet>("soul.json", f => f.SchemaVersion);
        var oaths = Read<OathSet>("oaths.json", f => f.SchemaVersion);
        var settlements = Read<SettlementSet>("settlements.json", f => f.SchemaVersion);
        return new ContentSet
        {
            Config = config, RecipeDefs = items.Recipes,
            Races = races.Races.ToDictionary(r => r.Id),
            Skills = new SkillBook(skillFiles.SelectMany(f => f.Item2.Skills), will, magic),
            Creatures = creatures.Creatures.Concat(gameOnly.Creatures).ToDictionary(c => c.Id),
            Regions = regions.Regions.ToDictionary(r => r.Id),
            Strings = strings.Strings,
            Tags = tags.Families.Values.SelectMany(x => x).ToHashSet(),
            Birthrights = birthrights.Birthrights.ToDictionary(b => b.Id), GiftRules = birthrights.Awakening,
            SoulQuestions = birthrights.Questions,
            Titles = titles.Titles.ToDictionary(t => t.Id),
            Materials = items.Materials.ToDictionary(m => m.Id),
            Gear = items.Items.ToDictionary(g => g.Id),
            People = people,
            Factions = factions,
            Quests = quests,
            Lands = lands,
            Areas = areas,
            Secrets = SecretSet.Load(Path.Combine(dataDir, SecretSet.File)),
            Calendar = calendar,
            Magic = magic,
            Growth = growth,
            Imbuing = imbuing,
            Will = will,
            Golems = golems,
            Bosses = bosses,
            RaceSkills = raceSkills,
            GeneralSkills = generalSkills,
            Gauntlet = gauntlet,
            Soul = soul,
            Oaths = oaths,
            Settlements = settlements,
        };
    }

    private sealed class RacesFile { public int SchemaVersion { get; set; } public List<RaceDef> Races { get; set; } = []; }
    private sealed class SkillsFile { public int SchemaVersion { get; set; } public string System { get; set; } = ""; public List<SkillDef> Skills { get; set; } = []; }
    private sealed class CreaturesFile { public int SchemaVersion { get; set; } public List<CreatureDef> Creatures { get; set; } = []; public Dictionary<string, BodyDef> Bodies { get; set; } = new(); }
    /// <summary>What the played game finds in the body of a creature that the simulator meets too.</summary>
    private sealed class BodyDef { public string? Drops { get; set; } public string? Meat { get; set; } public string[] Wears { get; set; } = []; }
    private sealed class RegionsFile { public int SchemaVersion { get; set; } public List<RegionDef> Regions { get; set; } = []; }
    private sealed class BirthrightsFile { public int SchemaVersion { get; set; } public AwakeningRules Awakening { get; set; } = new(); public List<SoulQuestion> Questions { get; set; } = []; public List<BirthrightDef> Birthrights { get; set; } = []; }
    private sealed class TitlesFile { public int SchemaVersion { get; set; } public List<TitleDef> Titles { get; set; } = []; }
    private sealed class ItemsFile { public int SchemaVersion { get; set; } public List<MaterialDef> Materials { get; set; } = []; public List<GearDef> Items { get; set; } = []; public List<RecipeDef> Recipes { get; set; } = []; }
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
        BlocksMade = "blocks_made", RangedHits = "ranged_hits", StealthKills = "stealth_kills", TerrorFoesFaced = "terror_foes_faced", TrailsFollowed = "trails_followed",
        RareMaterials = "rare_materials", OreAbsorbs = "ore_absorbs", CavesExplored = "caves_explored",
        NightDiscoveries = "night_discoveries", NightSpares = "night_spares", FightsWon = "fights_won", MeleeFightsWon = "melee_fights_won", MetalAbsorbed = "metal_absorbed",
        KillerKindKills = "killer_kind_kills", MinutesInTundra = "minutes_in_tundra", MinutesInElement = "minutes_in_element",
        QuestsDone = "quests_done", PromisesKept = "promises_kept", LostThingsReturned = "lost_things_returned", PeopleGuided = "people_guided",
        PeopleMadeRight = "people_made_right", FactionsForgave = "factions_forgave", LastWordsTold = "last_words_told",
        TheftsUnseen = "thefts_unseen", OathsFulfilled = "oaths_fulfilled";

    public static readonly HashSet<string> All = typeof(Counters).GetFields().Where(f => f.IsLiteral && !f.Name.EndsWith("Set")).Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
    /// <summary>Two sets that hold one thing each and that no rule reads: the element a life was born with, and the kind of creature that ended the last one.</summary>
    public const string ElementSet = "element", KillerSet = "last_killer", BossesMet = "bosses_met";
    /// <summary>The people who have forgiven this life, so that nobody counts twice.</summary>
    public const string ForgaveSet = "forgave";
    public static readonly HashSet<string> DistinctSets = ["species", "damage_sources", "materials"];
}

public sealed record ValidationResult(List<string> Errors, List<string> Warnings);

/// <summary>
/// The spec's validation gauntlet (Generated Content tab) applied to the hand-written catalog. Designer entries pass the same checks
/// generated ones would. <see cref="Checks"/> says which of the ten are enforced here and which are not yet.
/// </summary>
public static class ContentValidator
{
    private static readonly string[] Tiers = ["title", "basic", "advanced", "unique", "mythic", "soul", "unison"];
    private static readonly string[] CreatureTiers = ["lesser", "common", "elite", "champion", "calamity"];
    internal static readonly Dictionary<string, string[]> AspectTags = new()
    {
        ["fire"] = ["fire"], ["water"] = ["water", "ice"], ["earth"] = ["earth"], ["wind"] = ["wind", "lightning"],
        ["light"] = ["light"], ["dark"] = ["dark"], ["life"] = ["life", "poison"], ["null"] = ["null", "void"],
    };
    /// <summary>Tags that bot actions emit directly, whatever the creatures are.</summary>
    private static readonly string[] BaselineEventTags = ["combat", "melee", "magic", "exploration", "scholarship", "stealth", "meditation", "mercy", "life", "crafting", "absorb", "defense"];

    public static readonly (int Number, string Name, string Status)[] Checks =
    [
        (1, "Schema", "enforced: known tiers, systems, tags, counters, skills, races, creatures and regions; every name has a string"),
        (2, "Laws", "partly: spirits cannot be given Will techniques; a recipe that takes a rank too high for its tier is a warning; opposed magic is halved in play, not refused"),
        (3, "Tags", "enforced: a magic skill's tags must contain its aspect or a compound of it"),
        (4, "Pricing", "enforced: power inside the tier budget; passives carry no power"),
        (5, "Uniqueness", "enforced: no two skills differ in fewer than 2 recipe parts (system, aspect, target, power, tags, effect, unlock rule)"),
        (6, "Unlock rule", "enforced: rules name real tags and counters; a tag nothing can produce is a warning"),
        (7, "Graph fit", "enforced: evolutions step up exactly one tier, no cycles, targets exist; skills with no link are a warning"),
        (8, "Simulation", "only told, never enforced: Gauntlet.Report measures every skill in the same practice fights"),
        (9, "Lore and naming", "partly: names exist and are unique; lore and tone need a human or the LLM"),
        (10, "Interactions", "only told, never enforced: Gauntlet.Report tries every pair for loops, free use, endless control, unkillable users and the band"),
    ];

    public static List<string> Validate(ContentSet c) => Run(c).Errors;

    public static ValidationResult Run(ContentSet c)
    {
        var errs = new List<string>(); var warns = new List<string>();
        CheckSkills(c, errs, warns);
        CheckRaces(c, errs);
        CheckCreaturesAndRegions(c, errs);
        CheckAreas(c, errs);
        CheckBirthrightsAndTitles(c, errs);
        CheckHazards(c, errs);
        CheckItems(c, errs);
        CheckRecipes(c, errs);
        CheckPeople(c, errs);
        CheckFactions(c, errs);
        CheckLands(c, errs);
        CheckQuests(c, errs);
        CheckCalendar(c, errs);
        CheckMagic(c, errs);
        SkillGrowth.Check(c, errs);
        Soulbound.Rules.Imbuing.Check(c, errs);
        WillSet.Check(c, errs);
        Soulbound.Rules.Golems.Check(c, errs);
        BossSet.Check(c, errs);
        Soulbound.Rules.RaceSkills.Check(c, errs);
        Soulbound.Rules.GeneralSkills.Check(c, errs);
        GauntletSet.Check(c, errs);
        SoulQuests.Check(c, errs);
        Soulbound.Rules.Oaths.Check(c, errs); Sleeping.Check(c, errs);
        SettlementBook.Check(c, errs);
        GiftAwakening.Check(c, errs);
        return new ValidationResult(errs, warns);
    }

    private static void CheckSkills(ContentSet c, List<string> errs, List<string> warns)
    {
        var budgets = c.Config.Spec.PowerBudgets;
        var producible = c.SimulatedCreatures.SelectMany(x => x.Tags).Concat(BaselineEventTags).ToHashSet();
        foreach (var (way, tags) in c.Config.Assumed.SoulLight.Ways) foreach (var t in tags) if (!c.Tags.Contains(t)) errs.Add($"soul light {way}: unknown tag '{t}'");
        foreach (var s in c.Skills.Values)
        {
            // 1 Schema
            if (!Tiers.Contains(s.Tier)) errs.Add($"skill {s.Id}: unknown tier '{s.Tier}'");
            if (s.System is not ("magic" or "will" or "astral" or "none")) errs.Add($"skill {s.Id}: unknown system '{s.System}'");
            if (s.Category == "active" && s.Power is null) errs.Add($"skill {s.Id}: active skills need a power");
            foreach (var t in s.Tags) if (!c.Tags.Contains(t)) errs.Add($"skill {s.Id}: unknown tag '{t}'");
            foreach (var e in s.Evolves)
            {
                if (!c.Skills.ContainsKey(e.To)) errs.Add($"skill {s.Id}: evolves into unknown skill '{e.To}'");
                if (e.Usage is not ("group" or "single" or "fleeing")) errs.Add($"skill {s.Id}: unknown evolution usage '{e.Usage}'");
            }
            CheckRule(errs, $"skill {s.Id}", s.Unlock, c, gameOnly: s.GameOnly ? s : null);
            SkillPlans.Check(c, s, errs);
            if (s.Weave is { } weave) CheckWeave(errs, s, weave, c);
            if (!c.Strings.ContainsKey($"skill.{s.Id}.name")) errs.Add($"skill {s.Id}: no name in strings.en.json");

            // 2 Laws
            if (s.System == "will" && s.Unlock?.Any(cl => cl.Race is { } r && c.Races.TryGetValue(r, out var race) && race.Kind == "spirit") == true)
                errs.Add($"skill {s.Id}: spirits cannot use Will techniques");

            // 3 Tags are derived from the recipe
            if (s.Aspect is { } aspect)
            {
                if (!AspectTags.TryGetValue(aspect, out var allowed)) errs.Add($"skill {s.Id}: unknown aspect '{aspect}'");
                else if (!s.Tags.Intersect(allowed).Any() && !(s.Weave is { } woven && Weave.Anchors.ContainsKey(woven.Shape) && s.Tags.All(c.Magic.Feeds(woven).ContainsKey))) errs.Add($"skill {s.Id}: tags [{string.Join(", ", s.Tags)}] do not derive from aspect '{aspect}'");
            }

            // 4 Pricing
            if (s.Tier is "basic" or "advanced" or "unique" or "mythic" or "unison" && s.Power is { } p && p > budgets.ForTier(s.Tier))
                errs.Add($"skill {s.Id}: power {p} exceeds the {s.Tier} budget of {budgets.ForTier(s.Tier)}");
            if (s.Category == "passive" && s.Power is not null) errs.Add($"skill {s.Id}: passives carry no power");

            // 6 Unlock rule: can anything produce the affinities it asks for?
            if (s.Unlock is not null)
                foreach (var cl in s.Unlock.Where(cl => cl.Affinity is not null))
                    if (!producible.Contains(cl.Affinity!) && !c.Skills.Values.Any(o => o.Id != s.Id && o.Tags.Contains(cl.Affinity!)))
                        warns.Add($"skill {s.Id}: nothing in the starter data produces '{cl.Affinity}' affinity, so it cannot be earned yet");
        }

        // 2 Laws: the rank its recipe takes against the one its tier may ask for. Only told, because people may have wanted it so.
        foreach (var (s, rank) in Gauntlet.Ranks(c)) if (Tiers.Contains(s.Tier) && !Gauntlet.RankFits(c, s.Tier, rank)) warns.Add($"skill {s.Id}: its recipe takes rank {rank}, which is too much for the {s.Tier} tier");

        // 5 Uniqueness: near-identical = differs in fewer than 2 recipe parts
        var list = c.Skills.Values.ToList();
        string[] Parts(SkillDef s) =>
        [
            s.System, s.Aspect ?? "", s.Target, s.Power?.ToString("0.##") ?? "", string.Join(",", s.Tags.OrderBy(x => x)), c.Text("skill", s.Id, "effect"),
            s.Unlock is null ? string.Join(",", c.Growth.Evolutions.Where(e => e.To == s.Id).Select(e => e.From)) : System.Text.Json.JsonSerializer.Serialize(s.Unlock),   // meaning: how it is earned, or what it grows from
        ];
        for (var i = 0; i < list.Count; i++)
            for (var j = i + 1; j < list.Count; j++)
            {
                var a = Parts(list[i]); var b = Parts(list[j]);
                if (a.Zip(b).Count(x => x.First != x.Second) < 2) errs.Add($"skills {list[i].Id} and {list[j].Id} are near-identical (differ in fewer than 2 recipe parts)");
            }

        // 7 Graph fit
        var tierIdx = (SkillDef s) => Array.IndexOf(Tiers, s.Tier);
        foreach (var s in list)
            foreach (var e in s.Evolves.Where(e => c.Skills.ContainsKey(e.To)))
                if (tierIdx(c.Skills[e.To]) != tierIdx(s) + 1) errs.Add($"skill {s.Id}: evolves to {e.To}, which is not exactly one tier up");
        foreach (var s in list)
        {
            var seen = new HashSet<string>(); var stack = new Stack<string>(s.Evolves.Select(e => e.To));
            while (stack.Count > 0)
            {
                var id = stack.Pop();
                if (id == s.Id) { errs.Add($"skill {s.Id}: evolution cycle"); break; }
                if (c.Skills.TryGetValue(id, out var n) && seen.Add(id)) foreach (var e in n.Evolves) stack.Push(e.To);
            }
        }
        var linked = list.SelectMany(s => s.Evolves.Select(e => e.To)).Concat(list.Where(s => s.Evolves.Count > 0).Select(s => s.Id)).ToHashSet();
        var isolated = list.Count(s => !linked.Contains(s.Id) && s.Unlock is not null);
        if (isolated > 0) warns.Add($"{isolated} skills have no evolution link (the spec's catalog evolves most Basic skills; the starter set wires only Ember Touch)");

        // 9 Naming
        foreach (var g in list.GroupBy(s => c.Name("skill", s.Id).ToLowerInvariant()).Where(g => g.Count() > 1))
            errs.Add($"skills {string.Join(", ", g.Select(s => s.Id))} share the name '{g.Key}'");
    }

    /// <summary>A spell's power and price follow from its weave (Magic tab), so the data can't say otherwise.</summary>
    internal static void CheckWeave(List<string> errs, SkillDef s, Weave w, ContentSet c)
    {
        var range = c.Config.Spec.Mana.WeaveCostMotes;
        if (!Weave.Anchors.ContainsKey(w.Shape)) { errs.Add($"skill {s.Id}: unknown shape '{w.Shape}'"); return; }
        foreach (var part in w.Core.Where(p => !Weave.Valence.ContainsKey(p.Aspect))) { errs.Add($"skill {s.Id}: unknown aspect '{part.Aspect}' in its weave"); return; }
        if (s.Aspect is not { } aspect || w.Core.All(p => p.Aspect != aspect)) errs.Add($"skill {s.Id}: its aspect isn't in its weave");
        var priced = SkillPlans.EffectsOf(c, s).Sum(e => SkillPlans.PriceOf(c, e, w.Power));
        if (Math.Abs(w.Power - ((s.Power ?? 0) + w.Burn + priced)) > 1e-9) errs.Add($"skill {s.Id}: its weave has power {w.Power}, but it deals {(s.Power ?? 0) + w.Burn} and its effects cost {priced}");
        if (w.Power > c.Config.Spec.PowerBudgets.ForTier(s.Tier)) errs.Add($"skill {s.Id}: power {w.Power} exceeds the {s.Tier} budget");
        if (w.Cost < range[0] || w.Cost > range[1]) errs.Add($"skill {s.Id}: a weave of {w.Cost} motes is outside {range[0]} to {range[1]}");
        if (s.Tier == "basic" && c.Magic.StabilityOf(w) < 1) errs.Add($"skill {s.Id}: a Basic weave has to be stable");
    }

    private static void CheckMagic(ContentSet c, List<string> errs)
    {
        var m = c.Magic; var effects = c.Config.Spec.Status.Effects; bool Aspect(string a) => Weave.Valence.ContainsKey(a);
        foreach (var id in m.StatusPricePerSecond.Keys.Where(id => !effects.ContainsKey(id))) errs.Add($"magic: a price for unknown status '{id}'");
        foreach (var shape in Weave.Anchors.Keys.Where(s => !m.Ranks.Shapes.ContainsKey(s))) errs.Add($"magic: no rank for the shape '{shape}'");
        if (Math.Abs(m.GoingWrong.Fizzle + m.GoingWrong.Backfire + m.GoingWrong.Overload - 1) > 1e-9) errs.Add("magic: the ways a cast goes wrong have to add up to 1");
        foreach (var (id, x) in m.Compounds)
        {
            if (x.Recipe.Length != 2 || !x.Recipe.All(Aspect) || x.Recipe[0] == x.Recipe[1]) errs.Add($"compound {id}: its recipe needs two different aspects");
            foreach (var t in x.Tags.Where(t => !c.Tags.Contains(t))) errs.Add($"compound {id}: unknown tag '{t}'");
            foreach (var e in x.Effects.Concat(x.Advanced ?? [])) SkillPlans.Check(c, $"compound {id}", e, errs);
            if (!c.Strings.ContainsKey($"compound.{id}.name")) errs.Add($"compound.{id}.name is missing");
        }
        foreach (var twice in m.Compounds.GroupBy(x => string.Join("+", x.Value.Recipe.Order())).Where(g => g.Count() > 1)) errs.Add($"compounds {string.Join(", ", twice.Select(x => x.Key))} have the same recipe");
        foreach (var (id, x) in m.Reactions.Kinds)
        {
            if (x.Between.Length != 2 || !Aspect(x.Between[0]) || !(Aspect(x.Between[1]) || x.Between[1] == "any")) errs.Add($"reaction {id}: needs two aspects");
            foreach (var s in new[] { x.Status, x.Also }.OfType<string>().Concat(x.Ends).Where(s => !effects.ContainsKey(s))) errs.Add($"reaction {id}: unknown status '{s}'");
            if (x.Damage + x.Share > m.Reactions.MostOfHit) errs.Add($"reaction {id}: is worth more than {m.Reactions.MostOfHit:0.##} of its hit");
            if (!c.Strings.ContainsKey($"reaction.{id}.name")) errs.Add($"reaction.{id}.name is missing");
        }
        foreach (var x in m.Conflicts) if (x.Between.Length != 2 || !x.Between.All(Aspect) || !c.Growth.ById.ContainsKey(x.LiftedBy)) errs.Add("magic: a conflict needs two aspects and the skill that lifts it");
    }

    private static void CheckPeople(ContentSet c, List<string> errs)
    {
        var set = c.People; var traits = set.Rules.Traits.SelectMany(t => t).ToHashSet(); void Text(string key) { if (!c.Strings.ContainsKey(key)) errs.Add($"people: no text for {key}"); }
        foreach (var twice in set.People.GroupBy(p => p.Id).Where(g => g.Count() > 1)) errs.Add($"two people are called {twice.Key}");
        foreach (var t in traits) { Text($"trait.{t}.name"); Text($"trait.{t}.1"); Text($"trait.{t}.2"); }
        foreach (var p in set.People)
        {
            foreach (var t in p.Traits) if (!traits.Contains(t)) errs.Add($"person {p.Id}: unknown trait '{t}'");
            if (p.Traits.Length != 3 || p.Traits.Distinct().Count() != 3) errs.Add($"person {p.Id}: needs three different traits");
            if (set.Rules.Traits.Any(pair => pair.All(p.Traits.Contains))) errs.Add($"person {p.Id}: has both traits of a pair");
            foreach (var place in (string[])[p.Home, p.Work, p.Evening, p.Night]) if (place == "") errs.Add($"person {p.Id}: has nowhere to be");
            Text($"role.{p.Role}.name"); Text($"faction.{p.Faction}.name"); if (p.OneOf == 0) Text($"person.{p.Id}.name"); for (var n = 1; n <= p.OneOf; n++) Text($"person.{p.Id}.name.{n}");
            foreach (var line in set.Requests.Select(r => r.Id).Concat(["hello", "friend"])) Text($"person.{p.Id}.{line}");
        }
        foreach (var p in set.People) foreach (var id in p.Teaches) if (!c.Skills.TryGetValue(id, out var taught) || taught.Unlock is null) errs.Add($"person {p.Id}: can't teach '{id}'");
        foreach (var p in set.People) foreach (var id in p.Close) if (id == p.Id || !set.ById.TryGetValue(id, out var other) || !other.Close.Contains(p.Id)) errs.Add($"person {p.Id}: '{id}' isn't close to them too");
        var news = set.Rules.Newcomers; for (var n = 1; n <= news.FirstNames; n++) Text($"newcomer.first.{n}"); for (var n = 1; n <= news.LastNames; n++) Text($"newcomer.last.{n}"); if (news.All == 0 || news.Voices.Length == 0) errs.Add("people: nobody can follow the dead");
        foreach (var (voice, n) in news.Voices.Select((v, i) => (v, i + 1)))
        {
            if (voice.Distinct().Count() != 3 || voice.Any(t => !traits.Contains(t)) || set.Rules.Traits.Any(pair => pair.All(voice.Contains))) errs.Add($"newcomer {n}: needs three different traits that go together");
            foreach (var line in set.Requests.Select(r => r.Id).Concat(["hello", "friend"])) Text($"newcomer.voice.{n}.{line}");
        }
        var towns = set.Towns; bool Three(string[] of) => of.Distinct().Count() == 3 && of.All(traits.Contains) && !set.Rules.Traits.Any(pair => pair.All(of.Contains)); bool Grows(int[] sizes, int all) => sizes.Length == towns.Lists && sizes[^1] == all && sizes.Zip(sizes.Skip(1)).All(s => s.First <= s.Second) && sizes[0] > 0;
        foreach (var (id, v) in towns.Voices)
        {
            if (!v.Traits.All(Three)) errs.Add($"voice {id}: everybody needs three different traits that go together"); if (!Grows(v.Size, v.Traits.Length)) errs.Add($"voice {id}: a size for each time the lists grew");
            for (var n = 1; n <= v.Traits.Length; n++) foreach (var line in (string[])["hello", "friend", "self"]) Text($"voice.{id}.{n}.{line}");
        }
        foreach (var (id, l) in towns.Leaders) { if (l.Traits.Length != 3 || !l.Traits.All(Three)) errs.Add($"leaders of {id}: three people with three traits each"); Text($"role.{l.Role}.name"); for (var n = 1; n <= l.Traits.Length; n++) foreach (var line in (string[])["name", "hello", "friend", "self"]) Text($"leader.{id}.{n}.{line}"); }
        foreach (var (id, n) in towns.Names)
        {
            var kind = id == "newcomer" ? "newcomer" : $"names.{id}"; if (!Grows(n.First, n.First.Max()) || !Grows(n.Last, n.Last.Max()) || n.First[0] < towns.Posts.Count) errs.Add($"names {id}: a size for each time the lists grew, and a first name for everybody");
            for (var i = 1; i <= n.First.Max(); i++) Text($"{kind}.first.{i}"); for (var i = 1; i <= n.Last.Max(); i++) Text($"{kind}.last.{i}");
        }
        foreach (var (id, skills) in towns.Teaches) foreach (var s in skills) if (!c.Skills.TryGetValue(s, out var taught) || taught.Unlock is null) errs.Add($"teachers of {id}: can't teach '{s}'");
        foreach (var p in towns.Posts) { if (!towns.Voices.ContainsKey(p.Voice)) errs.Add($"post {p.Id}: nobody could hold it"); if (p.Voice != "worker") Text($"role.{p.Voice}.name"); if (p.Work == "" || p.Evening == "" || p.Night == "") errs.Add($"post {p.Id}: has nowhere to be"); foreach (var id in p.Close) if (id == p.Id || towns.Posts.Find(q => q.Id == id) is not { } other || !other.Close.Contains(p.Id)) errs.Add($"post {p.Id}: '{id}' isn't close to them too"); }
        foreach (var t in towns.Towns)
        {
            if (c.Lands.Lands.Find(l => l.Areas[0] == t.Id) is not { } land) { errs.Add($"town {t.Id}: no land has it"); continue; } for (var n = 1; n <= towns.News.Max(); n++) Text($"news.{land.Id}.{n}");
            if (c.Factions.Factions.TrueForAll(f => f.Id != t.Faction)) errs.Add($"town {t.Id}: unknown faction '{t.Faction}'"); if (!towns.Names.ContainsKey(t.Names)) errs.Add($"town {t.Id}: no names"); if (t.Workers.Length != towns.Posts.Count(p => p.Voice == "worker")) errs.Add($"town {t.Id}: a work for each worker"); foreach (var w in t.Workers) Text($"role.{w}.name");
        }
        if (towns.Lists < 1 || !Grows(towns.News, towns.News.Max())) errs.Add("towns: the lists have no number, or the news no size");
        foreach (var r in set.Requests) { if (!set.Rules.Request.Size.ContainsKey(r.Size)) errs.Add($"request {r.Id}: unknown size '{r.Size}'"); Text($"ui.talk.ask.{r.Id}"); Text($"ui.talk.ask.{r.Id}.again"); }
        foreach (var m in set.Manners)
        {
            foreach (var t in m.Fits.Concat(m.Offends)) if (!traits.Contains(t)) errs.Add($"manner {m.Id}: unknown trait '{t}'");
            foreach (var t in m.Tags) if (!c.Tags.Contains(t)) errs.Add($"manner {m.Id}: unknown tag '{t}'");
            Text($"ui.talk.manner.{m.Id}"); Text($"ui.talk.no.{m.Id}.1"); Text($"ui.talk.no.{m.Id}.2");
        }
    }

    private static void CheckFactions(ContentSet c, List<string> errs)
    {
        var set = c.Factions; var known = set.Factions.Select(f => f.Id).ToHashSet(); if (known.Count != set.Factions.Count) errs.Add("two factions share an id");
        foreach (var f in set.Factions)
        {
            if (!c.Strings.ContainsKey($"faction.{f.Id}.name")) errs.Add($"faction {f.Id}: no name in strings.en.json");
            foreach (var (others, mine) in new[] { (f.Allies, (Func<FactionDef, string[]>)(o => o.Allies)), (f.Feuds, o => o.Feuds) })
                foreach (var id in others) if (set.Factions.Find(o => o.Id == id) is not { } other) errs.Add($"faction {f.Id}: unknown faction '{id}'"); else if (!mine(other).Contains(f.Id)) errs.Add($"faction {f.Id}: '{id}' doesn't feel the same");
        }
        foreach (var (who, by) in set.Starts)
        {
            if (!c.Races.ContainsKey(who) && c.Races.Values.All(r => r.Category != who)) errs.Add($"faction starts: unknown race or category '{who}'");
            foreach (var (id, v) in by) if (!known.Contains(id) || Math.Abs(v) > set.Rules.StartLimit) errs.Add($"faction starts of {who}: '{id}' is unknown or out of range");
        }
        foreach (var r in c.Races.Values) if (!set.Starts.ContainsKey(r.Id) && !set.Starts.ContainsKey(r.Category)) errs.Add($"race {r.Id}: no faction regards it in any way");
        foreach (var p in c.People.People) if (!known.Contains(p.Faction)) errs.Add($"person {p.Id}: unknown faction '{p.Faction}'");
        var hunt = set.Rules.Patrols; foreach (var id in set.Rules.Attacks.Fighters.Keys.Concat([hunt.Soldier, hunt.Leader])) if (!c.Creatures.ContainsKey(id)) errs.Add($"factions: unknown creature '{id}'"); foreach (var id in hunt.Factions) if (!known.Contains(id)) errs.Add($"patrols: unknown faction '{id}'");
        if (hunt.Sizes.Length == 0 || hunt.Sizes.Max(s => s.From) != set.Rules.Hunted || set.Rules.Attacks.Fighters.Values.DefaultIfEmpty(1).Min() != 0) errs.Add("factions: patrols begin where a life is Hunted, and every level needs a fighter");
        var steal = set.Rules.Theft; if (steal.Places.Select(p => p.Id).Distinct().Count() != steal.Places.Count) errs.Add("theft: two places share an id"); if (steal.CoinPerPoint <= 0 || steal.Seconds <= 0 || steal.LockSecondsWithSkill <= 0 || steal.PocketSeconds <= 0) errs.Add("theft: a number that must be above zero is missing");
        if (steal.Town.Select(p => p.Id).Distinct().Count() != steal.Town.Count) errs.Add("theft: two places of a town share an id"); foreach (var p in steal.Town) if (p.Owner is null || c.People.Towns.Posts.Find(x => x.Id == p.Owner) is not { Child: false }) errs.Add($"theft place {p.Id}: nobody in a town owns it"); else if (!TownDay.WaresBy.Contains(p.By)) errs.Add($"theft place {p.Id}: nobody knows where '{p.By}' is");
        foreach (var p in steal.Places.Concat(steal.Town))
        {
            if (p.Owner is { } owner && !steal.Town.Contains(p) && (c.People.People.Find(x => x.Id == owner) is not { } who || who.Child)) errs.Add($"theft place {p.Id}: unknown owner '{owner}', or a child"); if (p.Holds.Length == 0) errs.Add($"theft place {p.Id}: nothing lies there");
            foreach (var g in p.Holds) if (!c.Materials.ContainsKey(g.Id) || g.Count < 1) errs.Add($"theft place {p.Id}: unknown thing '{g.Id}'"); if (!c.Strings.ContainsKey($"theft.{p.Id}")) errs.Add($"theft place {p.Id}: no name in strings.en.json");
        }
        foreach (var cr in c.Creatures.Values) if (cr.Faction is { } side && !known.Contains(side)) errs.Add($"creature {cr.Id}: unknown faction '{side}'");
    }

    private static void CheckLands(ContentSet c, List<string> errs)
    {
        var set = c.Lands; var known = set.Lands.Select(l => l.Id).ToHashSet(); if (known.Count != set.Lands.Count) errs.Add("two lands share an id"); var bosses = set.Lands.Select(l => l.Boss).ToHashSet();
        void Name(string kind, string id) { if (!c.Strings.ContainsKey($"{kind}.{id}.name")) errs.Add($"{kind} {id}: no name in strings.en.json"); }
        void Land(string owner, IEnumerable<string> ids) { foreach (var id in ids) if (!known.Contains(id)) errs.Add($"{owner}: unknown land '{id}'"); }
        void Forms(string owner, IEnumerable<string> ids) { foreach (var id in ids) if (!c.Races.Values.Any(r => r.Forms.Exists(f => f.Id == id))) errs.Add($"{owner}: unknown form '{id}'"); }
        Name("land", LandSet.Wellspring); Land("map rules", [.. set.Rules.Always, .. set.Rules.OneOf, .. set.Rules.Apart.SelectMany(p => p)]); if (set.Rules.Apart.Any(p => p.Length != 2)) errs.Add("map rules: lands are kept apart in pairs");
        foreach (var l in set.Lands)
        {
            Name("land", l.Id); foreach (var a in l.Areas) Name("area", a); foreach (var d in l.Dens) Name("den", d); if (l.Dens.Length < set.Rules.DungeonsAtMost - 1) errs.Add($"land {l.Id}: too few names for its dungeons"); if (l.Boss is { } boss) Name("creature", boss);
            if (l.Areas.Length != 5 || l.Tiers.Length != 5) errs.Add($"land {l.Id}: needs five areas, each with a danger tier"); if (l.Tiers.Any(t => t is < 1 or > 5) || !l.Tiers.SequenceEqual(l.Tiers.Order())) errs.Add($"land {l.Id}: danger never falls on the way from the haven to the boss");
            foreach (var a in l.Rich.Concat(l.Poor)) if (!LandSet.Aspects.Contains(a)) errs.Add($"land {l.Id}: unknown aspect '{a}'"); if (l.Rich.Intersect(l.Poor).Any()) errs.Add($"land {l.Id}: rich and poor in the same aspect");
        }
        if (set.Lands.SelectMany(l => l.Areas.Concat(l.Dens)).Concat(set.Outposts.Select(o => o.Id)).GroupBy(a => a).Any(g => g.Count() > 1)) errs.Add("two areas share an id");
        foreach (var id in set.Factions.Select(f => f.Id).Except(c.Factions.Factions.Select(f => f.Id))) errs.Add($"lands: unknown faction '{id}'"); foreach (var f in c.Factions.Factions) if (set.Factions.Count(x => x.Id == f.Id) != 1) errs.Add($"faction {f.Id}: needs one entry with its homes in lands.json");
        foreach (var f in set.Factions) { Land($"homes of {f.Id}", f.Homes); if (f.Outpost is { } o) { Land($"homes of {f.Id}", [o]); if (!set.Rules.Always.Contains(o)) errs.Add($"homes of {f.Id}: '{o}' isn't in every world"); } }
        foreach (var o in set.Outposts) { Name("outpost", o.Id); Land($"outpost {o.Id}", [o.Copies, .. o.Unless]); Forms($"outpost {o.Id}", o.Forms); if (o.Where is not ("peak" or "root" or "range" or "cave" or "cliff")) errs.Add($"outpost {o.Id}: unknown place '{o.Where}'"); }
        Forms("barren land", set.Barren.Forms); if (!LandSet.Aspects.Contains(set.Barren.PoorIn)) errs.Add($"barren land: unknown aspect '{set.Barren.PoorIn}'"); foreach (var id in set.Barren.Outposts) if (!set.Outposts.Exists(o => o.Id == id)) errs.Add($"barren land: unknown outpost '{id}'");
        Forms("titan", set.Titan.Forms); foreach (var b in set.Titan.ReplacedBy.Append(set.Titan.Boss)) if (!bosses.Contains(b)) errs.Add($"titan: unknown boss '{b}'");
        foreach (var a in set.Anomalies) { Name("anomaly", a.Id); if (a.Needs is { } n) Land($"anomaly {a.Id}", [n]); if (a.Weight <= 0) errs.Add($"anomaly {a.Id}: can never come"); } if (set.Anomalies.All(a => a.Needs is not null)) errs.Add("a world could be left without an anomaly");
    }

    private static readonly string[] QuestKinds = ["hunt", "escort", "retrieve", "investigate", "defend", "deliver", "rescue", "sabotage"], QuestWays = ["beat", "spare", "use", "talk", "hand", "ask", "bring", "raid"];

    private static void CheckCalendar(ContentSet c, List<string> errs)
    {
        var set = c.Calendar; var places = c.Config.Spec.Hazards.Regions.Keys.Concat(set.StandIns.Keys).ToHashSet(); var minutes = c.Config.Assumed.LiveWorld.DayMinutes; var weathers = Enum.GetNames<Weather>().Select(w => w.ToLowerInvariant()).ToArray();
        void Known(string what, IEnumerable<string> ids) { foreach (var id in ids.Where(id => !places.Contains(id))) errs.Add($"calendar, {what}: unknown place '{id}'"); }
        Known("stand-ins", set.StandIns.Values.SelectMany(x => x)); Known("storms", set.Storms.Lands.Keys.Concat(set.Storms.Underground)); Known("rifts", set.Rifts.WithLand.Keys.Append(set.Rifts.OldRift));
        foreach (var (what, days) in new[] { ("the full moon", set.Moon.FullEveryDays), ("the blood moon", set.Moon.FullEveryDays * set.Moon.BloodEvery), ("a season", set.Seasons.Days), ("a year", set.Seasons.Days * 4) })
            if (days < 1 || 1440 % (days * minutes) == 0) errs.Add($"calendar: {what} comes every {days} days, which divides evenly into a real day, so it always falls at the same clock times");
        foreach (var season in Enum.GetNames<Season>().Select(s => s.ToLowerInvariant()))
            if (!set.Seasons.Weather.TryGetValue(season, out var odds) || weathers.Any(w => !odds.ContainsKey(w))) errs.Add($"calendar: {season} needs a factor for every weather");
        if (Math.Abs(set.Seasons.Weather.Values.Sum(o => o.GetValueOrDefault("storm")) - 4) > 1e-9) errs.Add("calendar: the seasons change how often it storms over a whole year");
        foreach (var (id, e) in set.GreatEvents.Kinds)
        {
            Known(id, e.Fits.Concat(e.AlsoOver.Keys).Concat(e.AlsoOver.Values.SelectMany(x => x))); if (e.Sky is { } sky && !weathers.Contains(sky)) errs.Add($"calendar, {id}: unknown weather '{sky}'");
            if (e.Minutes / minutes >= set.GreatEvents.GapDays[0]) errs.Add($"calendar, {id}: lasts into the next one");
        }
        if (!set.GreatEvents.Kinds.ContainsKey(set.Rifts.ElementalWith)) errs.Add($"calendar: unknown great event '{set.Rifts.ElementalWith}'");
        foreach (var id in set.GreatEvents.Kinds.Keys.Concat(["full_moon", "blood_moon", "eclipse", "aurora", "midsummer", "rift", "elemental_rift", "spring", "summer", "autumn", "winter"])) if (!c.Strings.ContainsKey($"calendar.{id}.name")) errs.Add($"calendar.{id}.name is missing");
    }

    private static void CheckQuests(ContentSet c, List<string> errs)
    {
        var set = c.Quests; var r = set.Rules; if (r.Coin.Length != 5 || r.Standing.Length != 5) errs.Add("quests: pay and standing need one value for each of the five tiers");
        foreach (var id in (string[])[r.Raids.Raider, r.Raids.Leader, r.Raids.ChampionRaider, r.Raids.Champion]) if (!c.Creatures.ContainsKey(id)) errs.Add($"raids: unknown creature '{id}'"); foreach (var id in r.Raids.Guards) if (!c.People.ById.ContainsKey(id)) errs.Add($"raids: unknown guard '{id}'"); Raids.Check(c, errs);
        foreach (var twice in set.Quests.GroupBy(q => q.Id).Where(g => g.Count() > 1)) errs.Add($"two quests are called {twice.Key}");
        foreach (var v in set.Voices) if (c.People.ById.ContainsKey(v.Id)) errs.Add($"voice {v.Id}: is a person already");
        // An errand is checked with everything in it, once for each of the towns where it can come up.
        Bounties.Check(c, errs); var before = errs.Count; Errands.Check(c, errs); var errands = errs.Count > before ? [] : c.Lands.Lands.Where(l => c.People.Towns.Towns.Exists(t => t.Id == l.Areas[0])).SelectMany(l => set.Towns.Errands.Where(e => !e.NotIn.Contains(l.Id)).Select(e => Errands.Fill(c, 1, l, e)));
        foreach (var q in set.Quests.Concat(errands))
        {
            void Bad(string why) => errs.Add($"quest {q.Id}: {why}"); void Text(string key) { if (!c.Strings.ContainsKey(q.From is { } from ? $"errand.{from.Def.Id}.{key.Replace(from.Town + ".", "")}" : $"quest.{q.Id}.{key}")) Bad($"no text for {key}"); }
            bool Someone(string id) => c.People.ById.ContainsKey(id) || set.Voices.Exists(v => v.Id == id);
            if (!QuestKinds.Contains(q.Kind)) Bad($"unknown kind '{q.Kind}'"); if (!c.People.ById.ContainsKey(q.Giver)) { Bad($"unknown giver '{q.Giver}'"); continue; } if (q.From is null && !c.Regions.ContainsKey(q.Region)) Bad($"unknown region '{q.Region}'");
            if (q.Steps.Count == 0 || q.Steps.Exists(s => s.Ways.Count == 0)) Bad("a step without a way"); if (q.Endings.Count != (q.Small ? 0 : 2)) Bad(q.Small ? "a small task has no choice" : "needs a choice of two");
            foreach (var f in q.Foes) if (!c.Creatures.ContainsKey(f.Creature) || f.Count < 1 || f.At == "") Bad($"its foes '{f.Id}' make no sense");
            foreach (var w in q.Steps.SelectMany(s => s.Ways))
            {
                if (!QuestWays.Contains(w.Does)) Bad($"unknown way '{w.Does}'"); foreach (var id in (string?[])[w.Foes, w.Rouses]) if (id is not null && !q.Foes.Exists(f => f.Id == id)) Bad($"unknown foes '{id}'");
                if (w.Tags.Length == 0) Bad($"way {w.Id} teaches nothing"); foreach (var t in w.Tags) if (!c.Tags.Contains(t)) Bad($"unknown tag '{t}'"); if (w.Style is not (null or "liked" or "punished")) Bad($"unknown style '{w.Style}'");
                var whole = w.Does switch { "beat" => w.Foes is not null, "spare" => w.Foes is not null && w.Count > 0, "use" => w.At.Length > 0, "talk" => w.With is not null && w.Size is not null && c.People.Rules.Request.Size.ContainsKey(w.Size), "hand" => w.With is not null, "ask" => w.Who.Length > 0, "bring" => w.With is not null && w.At.Length == 1, _ => true };
                if (!whole) Bad($"way {w.Id} lacks something"); foreach (var id in w.Who.Append(w.With)) if (id is not null && !Someone(id)) Bad($"nobody is called '{id}'"); if (w.Manner is { } m && c.People.Manners.All(x => x.Id != m)) Bad($"unknown manner '{m}'");
                if (w.Material is { } stuff && (!c.Materials.ContainsKey(stuff) || w.Count < 1)) Bad($"unknown material '{stuff}'");
                Text($"way.{w.Id}"); foreach (var at in w.At) if (w.Does == "use") Text($"at.{at}"); foreach (var who in w.Who) Text($"says.{who}"); if (w.Does == "talk") { Text($"talk.{w.Id}"); Text($"yes.{w.Id}"); Text($"no.{w.Id}"); } if (w.Does == "hand") { Text($"hand.{w.Id}"); Text($"says.{w.With}"); }
            }
            foreach (var e in q.Endings) { foreach (var t in e.Tags) if (!c.Tags.Contains(t)) Bad($"unknown tag '{t}'"); if (e.With is { } id && !Someone(id)) Bad($"nobody is called '{id}'"); Text($"ending.{e.Id}"); Text($"means.{e.Id}"); Text($"end.{e.Id}"); }
            Text("name"); Text("ask"); if (q.Endings.Count > 0) Text("choice"); else Text("thanks");
        }
    }

    private static void CheckRaces(ContentSet c, List<string> errs)
    {
        foreach (var r in c.Races.Values)
        {
            if (r.Rarity != SoulEngine.DeedRarity && !c.Config.Spec.RarityDrawWeights.ContainsKey(r.Rarity)) errs.Add($"race {r.Id}: unknown rarity '{r.Rarity}'");
            if (r.Kind != "spirit") { try { c.Config.Spec.StartStats.ForClass(r.StartClass); } catch (ArgumentException e) { errs.Add($"race {r.Id}: {e.Message}"); } }
            if (!c.Strings.ContainsKey($"race.{r.Id}.name")) errs.Add($"race {r.Id}: no name in strings.en.json");
            foreach (var e in r.Elements) if (Weave.OppositeOf(e) is null) errs.Add($"race {r.Id}: '{e}' is not an element");
            foreach (var t in r.AffinityBonusTags.Concat(r.NaturalAttackTags).Concat(r.DamageTaken.Keys))
                if (t is RaceElement.Own or RaceElement.Opposite ? r.Elements.Length == 0 : !c.Tags.Contains(t)) errs.Add($"race {r.Id}: unknown tag '{t}'");
            var byId = r.Forms.ToDictionary(f => f.Id);
            if (byId.Count != r.Forms.Count) errs.Add($"race {r.Id}: duplicate form ids");
            foreach (var f in r.Forms)
            {
                if (f.Stage < 2 || f.Stage > 7) errs.Add($"form {f.Id}: stage {f.Stage} out of range");
                if (!c.Strings.ContainsKey($"form.{f.Id}.name")) errs.Add($"form {f.Id}: no name in strings.en.json");
                foreach (var parent in f.From)
                {
                    var parentStage = parent == r.Id ? 1 : byId.TryGetValue(parent, out var pf) ? pf.Stage : -1;
                    if (parentStage < 0) errs.Add($"form {f.Id}: unknown parent '{parent}'");
                    else if (parentStage != f.Stage - 1) errs.Add($"form {f.Id}: stage {f.Stage} but parent '{parent}' is stage {parentStage}");
                }
                CheckRule(errs, $"form {f.Id}", f.Rule, c, elements: r.Elements.Length > 0, played: c.Config.Assumed.Slice.Races.Contains(r.Id));
            }
        }
    }

    private static void CheckCreaturesAndRegions(ContentSet c, List<string> errs)
    {
        foreach (var cr in c.Creatures.Values)
        {
            if (!CreatureTiers.Contains(cr.Tier)) errs.Add($"creature {cr.Id}: unknown tier '{cr.Tier}'");
            if (!c.Config.Assumed.Combat.CreatureTiers.ContainsKey(cr.Tier)) errs.Add($"creature {cr.Id}: no stats for tier '{cr.Tier}'");
            foreach (var rg in cr.Regions) if (!c.Regions.ContainsKey(rg) && !(cr.GameOnly && c.Lands.Lands.Exists(l => l.Id == rg))) errs.Add($"creature {cr.Id}: unknown region '{rg}'");
            if (cr.Teaches is { } t && !c.Skills.ContainsKey(t)) errs.Add($"creature {cr.Id}: teaches unknown skill '{t}'");
            if (cr.TeachesHere is { } here && !c.Skills.ContainsKey(here)) errs.Add($"creature {cr.Id}: teaches unknown skill '{here}'");
            foreach (var t2 in cr.Tags) if (!c.Tags.Contains(t2)) errs.Add($"creature {cr.Id}: unknown tag '{t2}'");
            if (!c.Strings.ContainsKey($"creature.{cr.Id}.name")) errs.Add($"creature {cr.Id}: no name in strings.en.json");
        }
        foreach (var rg in c.Regions.Values)
        {
            if (!c.Strings.ContainsKey($"region.{rg.Id}.name")) errs.Add($"region {rg.Id}: no name in strings.en.json");
            if (rg.Caves < 0 || rg.Caves > c.Config.Assumed.World.DiscoverySitesPerRegion) errs.Add($"region {rg.Id}: {rg.Caves} caves, but a region has {c.Config.Assumed.World.DiscoverySitesPerRegion} discovery sites");
            foreach (var n in rg.Neighbors)
            {
                if (!c.Regions.TryGetValue(n, out var other)) errs.Add($"region {rg.Id}: unknown neighbor '{n}'");
                else if (!other.Neighbors.Contains(rg.Id)) errs.Add($"region {rg.Id}: neighbor '{n}' does not link back");
            }
            if (!c.SimulatedCreatures.Any(x => x.Regions.Contains(rg.Id))) errs.Add($"region {rg.Id}: no creature lives here");
        }
    }

    private static void CheckAreas(ContentSet c, List<string> errs)
    {
        var r = c.Areas.Rules; if (r.Levels.Length != 5 || r.Levels.Any(l => l.Length != 2 || l[0] > l[1]) || r.Levels.Zip(r.Levels.Skip(1)).Any(p => p.Second[0] != p.First[1] + 1)) errs.Add("areas: every danger tier needs its own levels, one after the other");
        foreach (var t in r.Living.Values.Concat(r.Inside.Values).SelectMany(t => t)) if (!CreatureTiers.Contains(t)) errs.Add($"areas: unknown creature tier '{t}'"); if (Enumerable.Range(1, 5).Any(t => !r.WildCores.ContainsKey(t))) errs.Add("areas: a danger tier has no core for its wild dungeons"); foreach (var core in r.Cores.Values.Concat(r.WildCores.Values)) if (!r.Inside.ContainsKey(core)) errs.Add($"areas: nobody lives in a dungeon with the core '{core}'");
        foreach (var a in LandSet.Aspects) if (!r.Dungeon.Gauntlet.Counts.ContainsKey(a) || !r.Dungeon.Theme.Sights.ContainsKey(a)) errs.Add($"areas: a dungeon of {a} has nothing to show");
        foreach (var id in r.Dungeon.Theme.Creatures.Values.SelectMany(x => x)) if (!c.Creatures.ContainsKey(id)) errs.Add($"areas: unknown creature '{id}' in the dungeons");
        if (c.Creatures.GetValueOrDefault(r.Wanderer.Creature) is not { } young) errs.Add($"areas: unknown wanderer '{r.Wanderer.Creature}'"); else if (!young.Regions.Order().SequenceEqual(c.Lands.Lands.Where(l => l.Tiers[(int)AreaKind.Wilds] >= r.Wanderer.FromTier).Select(l => l.Id).Order())) errs.Add($"creature {young.Id}: its regions aren't the lands with wilds of tier {r.Wanderer.FromTier} or higher");
        if (c.Creatures.GetValueOrDefault(r.Sleeper.Creature) is not { Tier: "calamity", IsBoss: false, Provoked: true }) errs.Add($"areas: '{r.Sleeper.Creature}' must be as strong as a boss, count as none and never attack first");
        if (!c.Lands.Outposts.Exists(o => o.Id == r.Sleeper.Outpost && o.Copies == r.Sleeper.Land)) errs.Add($"areas: the nest needs an outpost that copies {r.Sleeper.Land}");
        foreach (var l in c.Areas.Lands)
        {
            if (c.Lands.Lands.Find(x => x.Id == l.Id) is not { } def) { errs.Add($"areas: unknown land '{l.Id}'"); continue; }
            if (def.Boss is not { } boss || c.Creatures.GetValueOrDefault(boss)?.IsBoss != true) errs.Add($"areas of {l.Id}: its boss isn't among the creatures"); if (!r.Cores.ContainsKey(def.Tiers[(int)AreaKind.Dungeon])) errs.Add($"areas of {l.Id}: no core for its dungeon");
            foreach (var id in l.Creatures) if (!c.Creatures.TryGetValue(id, out var cr) || cr.Tier == "calamity") errs.Add($"areas of {l.Id}: unknown creature '{id}'"); if (c.Creatures.GetValueOrDefault(l.Lonely)?.Tier != "common" || !l.Creatures.Contains(l.Lonely)) errs.Add($"areas of {l.Id}: '{l.Lonely}' is no Common creature of this land");
            foreach (var cr in c.Creatures.Values.Where(x => x.GameOnly && x.Tier != "calamity" && x.Id != r.Wanderer.Creature && !r.Elsewhere.Contains(x.Id))) if (cr.Regions.Contains(l.Id) != (l.Creatures.Contains(cr.Id) || l.Own.Values.Any(o => o.Contains(cr.Id)))) errs.Add($"areas of {l.Id}: creature '{cr.Id}' lives there by one file and not by the other");
            foreach (var (kind, ids) in l.Own) if (!Enum.TryParse<AreaKind>(kind, true, out _) || ids.Any(id => c.Creatures.GetValueOrDefault(id) is null or { Tier: "calamity" })) errs.Add($"areas of {l.Id}: unknown area or creature in own.{kind}");
            foreach (var (kind, levels) in l.Levels) if (!Enum.TryParse<AreaKind>(kind, true, out _) || levels.Length != 2 || levels[0] > levels[1]) errs.Add($"areas of {l.Id}: bad levels for '{kind}'");
            foreach (var (kind, ids) in l.Grows.Concat(l.Single)) { if (!Enum.TryParse<AreaKind>(kind, true, out _)) errs.Add($"areas of {l.Id}: unknown kind of area '{kind}'"); foreach (var id in ids) if (c.Materials.GetValueOrDefault(id)?.Gather is null) errs.Add($"areas of {l.Id}: '{id}' can't be gathered"); }
        }
        foreach (var s in c.Secrets.Secrets) if (s.Land != LandSet.Wellspring && !c.Lands.Lands.Exists(l => l.Id == s.Land)) errs.Add("secrets: one names an unknown land"); if (c.Secrets.Secrets.GroupBy(s => s.Land).Any(g => g.Count() > 1)) errs.Add("secrets: a land has only one");
    }

    private static void CheckBirthrightsAndTitles(ContentSet c, List<string> errs)
    {
        void Words(string owner, string kind, string id, params string[] fields) { foreach (var f in fields) if (!c.Strings.ContainsKey($"{kind}.{id}.{f}")) errs.Add($"{owner}: no {f} in strings.en.json"); }
        foreach (var b in c.Birthrights.Values)
        {
            Words($"birthright {b.Id}", "birthright", b.Id, "name", "effect", "awakened");
            foreach (var tag in b.DrawnBy.SelectMany(d => new[] { d.Affinity, d.KillerTag }).OfType<string>()) if (!c.Tags.Contains(tag)) errs.Add($"birthright {b.Id}: unknown tag '{tag}'");
            foreach (var cause in b.DrawnBy.Select(d => d.DiedOf).OfType<string>()) if (cause is not (DeathCause.Fall or DeathCause.Drowning or "weather")) errs.Add($"birthright {b.Id}: unknown cause of death '{cause}'");
            foreach (var counter in b.DrawnBy.Select(d => d.Counter).OfType<string>()) if (!Counters.All.Contains(counter) && !LiveCounters.All.Contains(counter)) errs.Add($"birthright {b.Id}: unknown counter '{counter}'");
            if (b is { Active: true, Playable: true } && b.Id is not ("spell_thief" or "mender") && !b.Values.ContainsKey("waitSeconds") && !b.Values.ContainsKey("perDay") && !c.Config.Assumed.Birthrights.CooldownSeconds.ContainsKey(b.Id)) errs.Add($"birthright {b.Id}: no cooldown");
        }
        foreach (var t in c.Titles.Values)
        {
            Words($"title {t.Id}", "title", t.Id, "name", "earned", "bonus");
            void Bad(string what) => errs.Add($"title {t.Id}: {what}");
            if (t.Negative && t.Bonus is not null) Bad("a negative title has no bonus"); if (!t.Negative && t.Waits is null && t.Bonus is not { Parts: > 0 }) Bad("it gives nothing");
            if ((t.EarnedBy is null) != (t.Waits is not null)) Bad("it needs a rule, or the name of what it waits for"); if (t.Waits is not null && t.Bonus is not null) Bad("what waits has no bonus yet");
            foreach (var tag in new[] { t.EarnedBy?.Tag, t.Bonus?.Against, t.Bonus?.Resists, t.Bonus?.Loot }.OfType<string>()) if (tag is not ("higher_level" or "calamity_dragonkin" or "dragonkin" or "breath") && !c.Tags.Contains(tag)) Bad($"unknown tag '{tag}'");
            if (t.Bonus?.Faster is not (null or "water" or "night")) Bad($"nobody is faster in '{t.Bonus.Faster}'"); if (t.EarnedBy is not { } r) continue;
            if (new[] { r.SoloLevelsAbove is not null, r.Kinds is not null, r.Boss is not null, r.Family is not null, r.HonoredBy is not null, r.By is not null }.Count(x => x) != 1 || (r.Kinds is null) != (r.Tag is null) || (r.Family is null) != (r.Kills is null)) Bad("it needs exactly one way to be earned");
            if (r.Boss is { } boss && c.Creatures.GetValueOrDefault(boss)?.IsBoss != true) Bad($"'{boss}' is no boss"); if (r.Family is { } family && c.Creatures.Values.All(x => x.Family != family)) Bad($"no creature of the family '{family}'"); if (r.By is { } by && !TitleDeed.All.Contains(by)) Bad($"nothing tells of '{by}'");
        }
    }

    private static void CheckHazards(ContentSet c, List<string> errs)
    {
        var h = c.Config.Spec.Hazards;
        foreach (var id in h.Kinds.Keys) if (!c.Strings.ContainsKey($"hazard.{id}.name")) errs.Add($"hazard {id}: no name in strings.en.json");
        var lands = c.Config.Assumed.Hazard.Lands; foreach (var land in lands.Keys) if (!h.Regions.ContainsKey(land)) errs.Add($"assumed.hazard.lands: unknown land '{land}'");
        foreach (var region in c.Regions.Keys) if (lands.Values.Sum(l => l.Count(r => r == region)) != 1) errs.Add($"assumed.hazard.lands: region '{region}' must be like exactly one land");
        foreach (var (region, own) in h.Regions) foreach (var id in new[] { own.Sudden, own.Creeping }) if (!h.Kinds.ContainsKey(id)) errs.Add($"hazards of {region}: unknown hazard '{id}'");
    }

    private static void CheckItems(ContentSet c, List<string> errs)
    {
        var s = c.Config.Spec.Items; string[] kinds = ["metal", "leather", "wood", "cloth", "stone", "dust", "crystal", "potion", "bandage", "herb", "meat", "fish", "plant", "dish", "kit", "practice", "trap", "light", "forage", "rock", "claim"]; var effects = c.Config.Spec.Status.Effects;
        foreach (var sk in c.Skills.Values) if (sk.Inflicts is { } i && !effects.ContainsKey(i.Status)) errs.Add($"skill {sk.Id}: unknown effect '{i.Status}'");
        foreach (var (who, two) in c.Config.Assumed.LiveCreatures.PlainBlows) if (!c.Creatures.TryGetValue(who, out var its) || two.Share is <= 0 or >= 1 || two.Without.Length == 0 || two.Without.Except(its.Tags).Any()) errs.Add($"creature {who}: unknown, or its plain blows take away a tag it doesn't have");
        foreach (var (who, i) in c.Config.Assumed.LiveCreatures.Inflicts) if (!c.Creatures.ContainsKey(who) || !effects.ContainsKey(i.Status)) errs.Add($"creature {who}: unknown, or inflicts an unknown effect '{i.Status}'");
        foreach (var id in c.Config.Spec.Healing.FirstThings.Keys) if (c.Materials.GetValueOrDefault(id)?.Use is null) errs.Add($"a new life begins with '{id}', which can't be used");
        foreach (var m in c.Materials.Values)
        {
            if (!c.Strings.ContainsKey($"material.{m.Id}.name")) errs.Add($"material {m.Id}: no name in strings.en.json");
            if (!s.GradePrices.ContainsKey(m.Grade)) errs.Add($"material {m.Id}: unknown grade '{m.Grade}'"); if (!kinds.Contains(m.Kind)) errs.Add($"material {m.Id}: unknown kind '{m.Kind}'");
            foreach (var e in m.Use?.Ends ?? []) if (!effects.ContainsKey(e)) errs.Add($"material {m.Id}: ends an unknown effect '{e}'");
            if (m.Gather is { } way && way is not ("plant" or "ore" or "fish" or "wood" or "rock")) errs.Add($"material {m.Id}: unknown way to gather it '{way}'");
            foreach (var aspect in m.MotesOff) if (!AspectTags.ContainsKey(aspect)) errs.Add($"material {m.Id}: unknown aspect '{aspect}'");
        }
        foreach (var g in c.Gear.Values)
        {
            if (!c.Strings.ContainsKey($"gear.{g.Id}.name")) errs.Add($"gear {g.Id}: no name in strings.en.json");
            if (g.Slot is not ("weapon" or "shield" or "armor")) errs.Add($"gear {g.Id}: unknown slot '{g.Slot}'");
            // The first kind it can be made of is what merchants sell and new lives begin with; every grade that worn gear is found in needs a material too.
            if (!g.Natural && !c.Materials.Values.Any(m => m.Grade == "common" && m.Kind == g.MadeOf.FirstOrDefault())) errs.Add($"gear {g.Id}: no Common material to make it of");
        }
        foreach (var cr in c.Creatures.Values)
        {
            if (cr.Drops is { } drop && (!c.Materials.TryGetValue(drop, out var m) || m.Grade != s.Loot[cr.Tier].MaterialGrade)) errs.Add($"creature {cr.Id}: '{drop}' is no {s.Loot[cr.Tier].MaterialGrade} material");
            if ((cr.Meat ?? cr.PlayedMeat) is { } meat && c.Materials.GetValueOrDefault(meat)?.Kind != "meat") errs.Add($"creature {cr.Id}: '{meat}' is no meat");
            foreach (var worn in cr.Wears) if (!c.Gear.TryGetValue(worn, out var g) || g.Natural) errs.Add($"creature {cr.Id}: wears unknown gear '{worn}'");
        }
    }

    /// <summary>Everything a recipe names exists, and a consumable costs 1.2 times what goes into it, to the coin.</summary>
    private static void CheckRecipes(ContentSet c, List<string> errs)
    {
        foreach (var r in c.RecipeDefs)
        {
            if (!c.Materials.ContainsKey(r.Makes)) errs.Add($"recipe: makes unknown '{r.Makes}'");
            if (!Crafting.Stations.Contains(r.Station)) errs.Add($"recipe {r.Makes}: unknown station '{r.Station}'"); if (r.Craft is { } craft && !Crafting.Crafts.Contains(craft)) errs.Add($"recipe {r.Makes}: unknown craft '{craft}'");
            foreach (var id in r.Takes.Keys) if (!c.Materials.ContainsKey(id)) errs.Add($"recipe {r.Makes}: takes unknown '{id}'");
            if (r.Takes.Count == 0 == (r.AnyOf is null) || r.Count < 1 || r.Minutes <= 0) errs.Add($"recipe {r.Makes}: takes nothing, makes nothing or needs no time");
        }
        foreach (var r in c.RecipeDefs) if (r.OnlyWithSkill && r.Craft is null) errs.Add($"recipe {r.Makes}: belongs to a skill, but names none");
        foreach (var m in c.Materials.Values) if (m.Use is { Trap: true } != (m.Kind == "trap") || m.Use is { Trap: false, Power: > 0 }) errs.Add($"material {m.Id}: a trap needs the kind, the use, and is the only thing with a power");
        foreach (var (kind, skill) in c.Config.Spec.Gathering.Skills) if (!c.Skills.ContainsKey(skill)) errs.Add($"gathering {kind}: unknown skill '{skill}'");
        foreach (var craft in Crafting.Crafts) if (c.Skills.GetValueOrDefault(craft)?.Category != "craft") errs.Add($"craft {craft}: no such craft skill");
    }

    internal static void CheckRule(List<string> errs, string owner, List<Clause>? rule, ContentSet c, bool choice = false, SkillDef? gameOnly = null, bool elements = false, bool played = false)
    {
        if (rule is null) return;
        foreach (var cl in rule)
        {
            if (cl.AnyOf is { } alts)
            {
                if (alts.Count < 2) errs.Add($"{owner}: anyOf needs at least two alternatives");
                CheckRule(errs, owner, alts, c, choice: true, gameOnly, elements, played);
            }
            // What only a played fight counts may be one way among several, never the only one: the simulator couldn't earn it. A game-only skill is free of that.
            if (cl.Counter is { } ct && !Counters.All.Contains(ct) && !(played && FormDeeds.Knows(ct)) && !((choice || gameOnly is not null) && LiveCounters.All.Contains(ct)) && !(gameOnly is not null && ct == LiveCounters.Casts(gameOnly.Id))) errs.Add($"{owner}: rule uses counter '{ct}', which the simulator does not emit");
            if (cl.Distinct is { } d && !Counters.DistinctSets.Contains(d) && !(played && FormDeeds.Knows(d)) && !((choice || gameOnly is not null) && LiveCounters.Sets.Contains(d))) errs.Add($"{owner}: rule uses unknown distinct set '{d}'");
            if (cl.Affinity is { } a && !c.Tags.Contains(a) && !(a is RaceElement.Own or RaceElement.Another && elements && cl.CurrentGte is null)) errs.Add($"{owner}: rule uses unknown tag '{a}'");
            if (cl.TopAffinityAny is { } ta) foreach (var t in ta) if (!c.Tags.Contains(t)) errs.Add($"{owner}: rule uses unknown tag '{t}'");
            if (cl.Owns is { } o && !c.Skills.ContainsKey(o) && !c.GeneralSkills.ById.ContainsKey(o)) errs.Add($"{owner}: rule needs unknown skill '{o}'");
            if (cl.Race is { } r && !c.Races.ContainsKey(r)) errs.Add($"{owner}: rule names unknown race '{r}'");
        }
    }
}
