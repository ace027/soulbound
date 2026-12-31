namespace Soulbound.Rules;

/// <summary>One thing the spec says draws a birthright, as far as the game can measure it. Exactly one part is set.</summary>
public sealed class Draw
{
    public string? Affinity { get; set; }            // among the strongest current affinities when the life ended
    public string? Karma { get; set; }               // "mercy" or "cruelty"
    public string? KillerTag { get; set; }           // the creature that ended the life has this tag
    public string? Counter { get; set; }             // with Gte
    public double Gte { get; set; }
    public double? LivedAtLeastMinutes { get; set; } // and then died, as with the two below
    public double? LivedUnderMinutes { get; set; }
    public string? DiedOf { get; set; }              // "fall", "drowning", or "weather" for heat, cold and storm
    public int? SameDeathTimes { get; set; }         // deaths to the damage type that ended this life, over the soul's whole past
}

public sealed class BirthrightDef
{
    public string Id { get; set; } = "";
    public int Number { get; set; }
    public string Group { get; set; } = "";
    public string Rarity { get; set; } = "common";   // common | rare | fabled
    public bool Active { get; set; }
    /// <summary>The game can do what it says. The others wait for their systems and are never dealt.</summary>
    public bool Playable { get; set; }
    /// <summary>What it needs that doesn't exist. Until then it has no rules and is never dealt, whatever else is connected.</summary>
    public string? Waits { get; set; }
    /// <summary>The kinds of bodies that it does nothing for, by category or by race: a spirit has no Core and no blood. It is never dealt to them.</summary>
    public string[] NothingFor { get; set; } = [];
    /// <summary>Whether it does anything for the body that somebody of this race is born with.</summary>
    public bool Suits(RaceDef race) => !NothingFor.Contains(race.Category) && !NothingFor.Contains(race.Id);
    /// <summary>It does something for other players, or needs them. It is only dealt where others play too.</summary>
    public bool NeedsOthers { get; set; }
    /// <summary>The shared world doesn't know it yet. It is only dealt to whoever plays alone, and rests while its life is among others.</summary>
    public bool AloneOnly { get; set; }
    /// <summary>Whether it is dealt where others play, or where nobody else does.</summary>
    public bool DealtWith(bool others) => others ? !AloneOnly : !NeedsOthers;
    /// <summary>Needs a past life or a bond, so a first life is never dealt it.</summary>
    public bool NeedsPast { get; set; }
    public List<Draw> DrawnBy { get; set; } = [];
    /// <summary>The spec's own numbers for the effect.</summary>
    public Dictionary<string, double> Values { get; set; } = [];
    /// <summary>What awakens it at the highest mastery, and the numbers of its stronger form: see <see cref="GiftAwakening"/>.</summary>
    public GiftDeed Deed { get; set; } = new();
    public Dictionary<string, double> AwakenedValues { get; set; } = [];
    /// <summary>It can't show itself every day, so every day of the life counts for its mastery.</summary>
    public bool EveryDay { get; set; }
}

public sealed class SoulAnswer { public string Id { get; set; } = ""; public string[] Groups { get; set; } = []; }
/// <summary>One of the three questions the Chronicle asks a new soul.</summary>
public sealed class SoulQuestion { public string Id { get; set; } = ""; public List<SoulAnswer> Answers { get; set; } = []; }

/// <summary>The birthright a life holds. A life holds exactly one.</summary>
public sealed class BirthrightState
{
    public required string Id { get; init; }
    public double Points { get; set; }
    public int Level { get; set; } = 1;
    /// <summary>Kept from the last life by a Birthright echo, so it can't be kept again.</summary>
    public bool Echo { get; init; }
    /// <summary>What it can do only once in a life has been done.</summary>
    public bool Spent { get; set; }
}

public sealed record BirthrightOption(BirthrightDef Birthright, bool NeverHeld, bool DrawnByLastLife);

/// <summary>The three birthrights dealt to a soul, and the odds behind them.</summary>
public sealed record BirthrightDeal(IReadOnlyList<BirthrightOption> Options, IReadOnlyList<(string Group, double Chance)> GroupOdds);

/// <summary>What can end a life besides a creature. The third kind is a hazard, under its own id.</summary>
public static class DeathCause { public const string Fall = "fall", Drowning = "drowning", Weave = "weave"; }

/// <summary>What the last life says about the next birthright.</summary>
/// <param name="Life">The life that ended, or null before the first.</param>
/// <param name="Answers">The groups a new soul's answers favor, one entry for each time.</param>
/// <param name="EndedBy">What ended it when no creature did: a <see cref="DeathCause"/> or a hazard's id.</param>
public sealed record PastLife(LifeState? Life, string? KilledBy, IReadOnlyList<string> Answers, string? EndedBy = null, bool Others = false);

/// <summary>How a birthright is chosen (Birthrights tab): weigh, roll a rarity for each option, deal three from different groups, pick one.</summary>
public static class Birthrights
{
    private static readonly string[] Rarities = ["common", "rare", "fabled"];

    public static BirthrightDeal Deal(ContentSet c, SoulRecord soul, RaceDef race, PastLife past, Random rng)
    {
        var pool = Pool(c, soul, race, past).ToList(); var options = new List<BirthrightOption>(); var left = pool.ToList();
        while (options.Count < c.Config.Spec.Birthrights.Options && left.Count > 0)
        {
            var rarity = Rarities[RollRarity(c, race, past, rng)];
            var could = left.Where(b => b.Def.Rarity == Nearest(left, rarity)).ToList();
            var roll = rng.NextDouble() * could.Sum(b => b.Weight); var picked = could[^1];
            foreach (var b in could) if ((roll -= b.Weight) <= 0) { picked = b; break; }
            options.Add(new BirthrightOption(picked.Def, !soul.BirthrightsHeld.Contains(picked.Def.Id), picked.Drawn));
            left.RemoveAll(b => b.Def.Group == picked.Def.Group);   // each option comes from a different group
        }
        return new BirthrightDeal(options, Odds(c, race, past, pool));
    }

    /// <summary>The player picks one. The others were only glimpsed, and stay unknown.</summary>
    public static void Hold(SoulRecord soul, LifeState life, BirthrightDeal deal, string id)
    {
        if (life.Birthright is not null) throw new InvalidOperationException("this life already holds a birthright");
        if (deal.Options.All(o => o.Birthright.Id != id)) throw new ArgumentException($"'{id}' was not dealt");
        foreach (var o in deal.Options) if (o.Birthright.Id != id) soul.BirthrightsGlimpsed.Add(o.Birthright.Id);
        life.Birthright = new BirthrightState { Id = id }; soul.BirthrightsHeld.Add(id);
    }

    /// <summary>What a creature's blows count as: the first element among its tags, or plain force.</summary>
    public static string DamageType(CreatureDef foe) => DamageType(foe.Tags);
    public static string DamageType(IEnumerable<string> tags) => tags.FirstOrDefault(t => t is "fire" or "water" or "earth" or "wind" or "light" or "dark" or "life" or "null" or "lightning" or "ice" or "poison" or "void") ?? "physical";

    private static IEnumerable<(BirthrightDef Def, double Weight, bool Drawn)> Pool(ContentSet c, SoulRecord soul, RaceDef race, PastLife past)
    {
        var asm = c.Config.Assumed.Birthrights; var spec = c.Config.Spec.Birthrights;
        // No playable birthright breaks a race's hard limits: the spell ones, which can, are not playable yet.
        foreach (var b in c.Birthrights.Values.Where(b => b.Playable && b.DealtWith(past.Others) && b.Suits(race) && b.Id != soul.LastBirthright).OrderBy(b => b.Number))
        {
            if (past.Life is null && (b.NeedsPast || b.Rarity == "fabled")) continue;
            var w = past.Answers.Where(g => g == b.Group).Aggregate(1.0, (x, _) => x * spec.AnswerMultiplier); var drawn = false;
            if (past.Life is { } life)
                foreach (var d in b.DrawnBy)
                {
                    var by = d.Karma is { } karma ? 1 + c.Config.Spec.Pvp.MaxKarmaTilt * Karma.Pull(c.Config.Spec.Karma, karma == "mercy" ? soul.Mercy : soul.Cruelty)
                        : Fits(c, soul, life, past, d) ? asm.DrawnByMultiplier : 1;
                    w *= by; drawn |= by > 1.1;   // a trace of karma is not worth telling
                }
            if (!soul.BirthrightsHeld.Contains(b.Id)) w *= spec.UnknownMultiplier;
            yield return (b, w, drawn);
        }
    }

    private static bool Fits(ContentSet c, SoulRecord soul, LifeState life, PastLife past, Draw d)
    {
        var killer = past.KilledBy is null ? null : c.Creatures.GetValueOrDefault(past.KilledBy);
        if (d.Affinity is { } tag) return life.Current.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(c.Config.Assumed.Birthrights.TopAffinities).Any(kv => kv.Key == tag);
        if (d.KillerTag is { } kind) return killer?.Tags.Contains(kind) == true;
        if (d.Counter is { } counter) return life.Counter(counter) >= d.Gte;
        if (d.DiedOf is { } cause) return past.EndedBy == cause || cause == "weather" && past.EndedBy is { } hazard && c.Config.Spec.Hazards.Kinds.TryGetValue(hazard, out var h) && h.Weather;
        if (killer is null && past.EndedBy is null) return false;   // the rest are about how a life was cut off
        if (d.LivedAtLeastMinutes is { } min) return life.PlayMinutes >= min;
        if (d.LivedUnderMinutes is { } max) return life.PlayMinutes < max;
        return killer is not null && d.SameDeathTimes is { } times && soul.DeathsByType.GetValueOrDefault(DamageType(killer)) >= times;
    }

    private static double[] RarityChances(ContentSet c, RaceDef race, PastLife past)
    {
        var odds = Rarities.Select(r => past.Life is null && r == "fabled" ? 0 : c.Config.Spec.Birthrights.RarityOdds[r]).ToArray(); var total = odds.Sum();
        for (var i = 0; i < odds.Length; i++) odds[i] /= total;
        if (!RollsTwice(c, race)) return odds;
        // The better of two rolls: the chance that both are at most this good, less the chance that both are worse.
        var upTo = 0.0; return odds.Select(p => { var was = upTo; upTo += p; return upTo * upTo - was * was; }).ToArray();
    }

    private static bool RollsTwice(ContentSet c, RaceDef race) => c.Config.Spec.Birthrights.RacesThatRollTwice.Contains(race.Id);

    private static int RollRarity(ContentSet c, RaceDef race, PastLife past, Random rng)
    {
        var chances = RarityChances(c, race, past); var roll = rng.NextDouble();
        for (var i = 0; i < chances.Length; i++) if ((roll -= chances[i]) <= 0) return i;
        return Array.FindLastIndex(chances, p => p > 0);
    }

    /// <summary>The rolled rarity, or when none of it can be dealt, the next one down, and then up.</summary>
    private static string Nearest(List<(BirthrightDef Def, double Weight, bool Drawn)> left, string rarity)
    {
        var at = Array.IndexOf(Rarities, rarity);
        return Enumerable.Range(0, at + 1).Reverse().Concat(Enumerable.Range(at + 1, Rarities.Length - at - 1)).Select(i => Rarities[i]).First(r => left.Any(b => b.Def.Rarity == r));
    }

    /// <summary>The chance that a card comes from each group, before any other card has been dealt.</summary>
    private static List<(string, double)> Odds(ContentSet c, RaceDef race, PastLife past, List<(BirthrightDef Def, double Weight, bool Drawn)> pool)
    {
        var chances = RarityChances(c, race, past); var odds = c.Birthrights.Values.OrderBy(b => b.Number).Select(b => b.Group).Distinct().ToDictionary(g => g, _ => 0.0);
        if (pool.Count > 0)
            for (var i = 0; i < chances.Length; i++)
            {
                var could = pool.Where(b => b.Def.Rarity == Nearest(pool, Rarities[i])).ToList(); var total = could.Sum(b => b.Weight);
                foreach (var b in could) odds[b.Def.Group] += chances[i] * b.Weight / total;
            }
        return odds.Where(o => o.Value > 0).Select(o => (o.Key, o.Value)).ToList();
    }
}

/// <summary>A new soul before its first birth: three questions, a race it may choose, and a birthright.</summary>
public sealed class FirstBirth(ContentSet content, SoulRecord soul)
{
    private readonly Dictionary<string, SoulAnswer> _answers = [];

    /// <summary>It will live where others play too.</summary>
    public bool Others { get; init; }
    public IReadOnlyList<SoulQuestion> Questions => content.SoulQuestions;
    /// <summary>The Humanoids that have rules data.</summary>
    public IReadOnlyList<RaceDef> Races { get; } = content.Config.Assumed.Slice.Races.Where(content.Races.ContainsKey).Select(id => content.Races[id]).Where(r => r.Category == "humanoid").ToList();
    /// <summary>The answers given so far, by question.</summary>
    public IReadOnlyDictionary<string, string> Answers => _answers.ToDictionary(a => a.Key, a => a.Value.Id);
    public RaceDef? Race { get; private set; }
    public BirthrightDeal? Deal { get; private set; }

    public bool CanBeDealt(string group) => content.Birthrights.Values.Any(b => b.Group == group && b.Playable && b.DealtWith(Others) && !b.NeedsPast && b.Rarity != "fabled");

    public void Answer(string question, string answer)
    {
        if (Deal is not null) throw new InvalidOperationException("the birthrights have been dealt");
        _answers[question] = Questions.Single(q => q.Id == question).Answers.Single(a => a.Id == answer);
    }

    /// <summary>Choose a body. The birthrights are dealt to fit it.</summary>
    public BirthrightDeal ChooseRace(string race, Random rng)
    {
        if (Deal is not null) throw new InvalidOperationException("the birthrights have been dealt");
        if (_answers.Count < Questions.Count) throw new InvalidOperationException("the Chronicle still has questions");
        Race = Races.Single(r => r.Id == race);
        foreach (var (q, a) in _answers) soul.FirstWords[q] = a.Id;
        return Deal = Birthrights.Deal(content, soul, Race, new PastLife(null, null, _answers.Values.SelectMany(a => a.Groups).ToList(), Others: Others), rng);
    }

    /// <summary>For a game that only shows what a server has dealt.</summary>
    public void Shown(string race, BirthrightDeal deal) { Race = Races.Single(r => r.Id == race); Deal = deal; }

    public LifeState BeBorn(string birthright, double clockMinutes)
    {
        if (Race is null || Deal is null) throw new InvalidOperationException("choose a race first");
        var life = LifeEngine.Create(content, Race, clockMinutes, soul); Birthrights.Hold(soul, life, Deal, birthright); new SoulSkills(content, soul.Story).Begin(life, soul);
        return life;
    }
}

/// <summary>Things only a played life counts. The simulator doesn't emit them, so only the rules of game-only skills may ask for them alone.</summary>
public static class LiveCounters
{
    public const string LongestFightSeconds = "longest_fight_seconds", SprintSeconds = "sprint_seconds", FightsLeft = "fights_left", HeavyHits = "heavy_hits",
        BlocksAnswered = "blocks_answered", Recoveries = "recoveries", BlowsBaited = "blows_baited", ImbuedHits = "imbued_hits", RankInBoth = "rank_in_magic_and_will", WonAtFull = "fights_won_at_full",
        HitsNearDeath = "hits_near_death", KillsNearDeath = "kills_near_death", KillsFromBehind = "kills_from_behind", UnarmedKills = "unarmed_kills", LosingFightsEscaped = "losing_fights_escaped", AttacksDodged = "attacks_dodged", SpellsTaken = "spells_taken", UnseenMinutes = "unseen_minutes", MetersSwum = "meters_swum", NearlyDrowned = "nearly_drowned",
        ItemsForged = "items_forged", GarmentsMade = "garments_made", WoodenMade = "wooden_made", PotionsBrewed = "potions_brewed", PlantsPicked = "plants_picked", OreMined = "ore_mined", BeastsBefriended = "beasts_befriended", LocksOpened = "locks_opened", TargetsTrapped = "targets_trapped",
        FightsOpenedAtRange = "fights_opened_at_range", TwoWeaponFights = "two_weapon_fights", StrikesFromHiding = "strikes_from_hiding", LightningSurvived = "lightning_survived", BleedsSurvived = "bleeds_survived", SleepsWokenFrom = "sleeps_woken_from",
        MindEffectsResisted = "mind_effects_resisted", MinutesOverloaded = "minutes_overloaded", UndeadDestroyed = "undead_destroyed", MetersRun = "meters_run", HarshNights = "harsh_nights", ItemsInfused = "items_infused", RunesCarved = "runes_carved", RunesPracticed = "runes_practiced",
        CriticalHits = "critical_hits", HiddenFoesFound = "hidden_foes_found", SpellsWitnessed = "spells_witnessed", NightsWithoutLight = "nights_without_light",
        HiddenItemsFound = "hidden_items_found", ItemsInspected = "items_inspected", WeatherShiftsMet = "weather_shifts_met", DaysOffTheLand = "days_off_the_land",
        BlocksWithShield = "blocks_with_shield", ThingsThrown = "things_thrown", HitsOnFleeing = "hits_on_fleeing", AttacksDrawn = "attacks_drawn",
        SpellsThatWorked = "spells_that_worked", RanDry = "motes_run_out", CalmRests = "calm_rests",
        TradesMade = "trades_made", RequestsWon = "requests_won", PeopleThreatened = "people_threatened", LiesThatWorked = "lies_that_worked", PeopleBefriended = "people_befriended", GolemsBuilt = "golems_built", WoundsTreated = "wounds_treated";
    public static readonly HashSet<string> All = [LongestFightSeconds, SprintSeconds, FightsLeft, HeavyHits, BlocksAnswered, Recoveries, BlowsBaited, ImbuedHits, RankInBoth, WonAtFull, HitsNearDeath, KillsNearDeath, KillsFromBehind, UnarmedKills, LosingFightsEscaped, AttacksDodged, SpellsTaken, UnseenMinutes, MetersSwum, NearlyDrowned, ItemsForged, GarmentsMade, WoodenMade, PotionsBrewed, PlantsPicked, OreMined, BeastsBefriended, LocksOpened, TargetsTrapped,
        FightsOpenedAtRange, TwoWeaponFights, StrikesFromHiding, LightningSurvived, BleedsSurvived, SleepsWokenFrom, MindEffectsResisted, MinutesOverloaded, UndeadDestroyed, MetersRun, HarshNights, ItemsInfused, RunesCarved, RunesPracticed, CriticalHits, HiddenFoesFound, SpellsWitnessed, NightsWithoutLight, HiddenItemsFound, ItemsInspected, WeatherShiftsMet, DaysOffTheLand,
        TradesMade, RequestsWon, PeopleThreatened, LiesThatWorked, PeopleBefriended, GolemsBuilt, BlocksWithShield, ThingsThrown, HitsOnFleeing, AttacksDrawn, WoundsTreated, SpellsThatWorked, RanDry, CalmRests];
    /// <summary>Whether the player has been told that a skill could become this one.</summary>
    public static string Offered(string skill) => $"offered_{skill}";
    /// <summary>Finished casts of a spell.</summary>
    public static string Casts(string spell) => $"casts_{spell}";
    /// <summary>Spells of an aspect that did something, and the set of aspects of which there were enough.</summary>
    public static string SpellsOf(string aspect) => $"spells_of_{aspect}";
    public const string AspectsUsed = "aspects_used";
    /// <summary>The shrines that a life has rested at.</summary>
    public const string ShrinesRestedAt = "shrines_rested_at";
    /// <summary>The kinds of foes a heavy swing has landed on.</summary>
    public const string HeavyTargets = "heavy_targets";
    /// <summary>The kinds of plants and fish gathered.</summary>
    public const string Plants = "plants", Fish = "fish";
    /// <summary>The kinds of undead destroyed.</summary>
    public const string Undead = "undead_kinds";
    public static readonly HashSet<string> Sets = [HeavyTargets, Crafting.Dishes, Plants, Fish, Undead, AspectsUsed, ShrinesRestedAt];
}
