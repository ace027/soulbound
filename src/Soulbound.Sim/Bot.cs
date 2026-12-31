using Soulbound.Rules;

namespace Soulbound.Sim;

public sealed record LifeRecord(
    int BotId, string Personality, string Schedule, int LifeIndex, string RaceId, string FinalForm, int MaxStage, int LifeLevel,
    double PlayHours, double[] StageHours, double[] StageDay, double BornDay, double EndDay, int CatalogSkills, int RaceSkills,
    double Essence, int Imprints, string End, bool TurningEnded, int Revived, int MaxMastery, List<string> Skills, List<string> Purchases, string? DeathImprint,
    string? TargetBranch, bool TopUp, string TopForm, double DuelsWon, double EliteKills, double ChampionKills, double[] XpAtHours, double? GrewHours = null, double? Mastery7Hours = null, double? Mastery10Hours = null)
{
    /// <summary>How a life that its player ended at a shrine is recorded.</summary>
    public const string Passed = "passed into the Drift";
    public bool Died => !TurningEnded && End != Passed;
}

public sealed class BotAgent
{
    public required int Id { get; init; }
    public required string Personality { get; init; }
    public required string Schedule { get; init; }
    public required double HoursPerDay { get; init; }
    public required Random Rng { get; init; }
    /// <summary>A stream of its own, so critical hits never change what anything else rolls.</summary>
    public Random? CriticalDice { get; init; }
    public required PersonalityConfig P { get; init; }
    public SoulRecord Soul { get; } = new();
    public LifeState Life { get; set; } = null!;
    public string Region { get; set; } = "sunfields";
    public double Clock { get; set; }          // real minutes since the turning opened
    /// <summary>When each strong creature is back in its place, for the trials assumed.trials.eliteReturnMinutes and championReturnMinutes.</summary>
    public Dictionary<(string Region, string Kind), double> BackAt { get; } = [];
    public double BudgetMinutes { get; set; }  // play time left today
    public List<LifeRecord> Lives { get; } = [];
    /// <summary>XP this life had earned when it passed each of <see cref="Simulator.XpHourMarks"/>.</summary>
    public List<double> XpAtHours { get; } = [];
    public int RevivedThisLife { get; set; }
    /// <summary>How long this life goes on after its last evolution before the bot ends it at a shrine (0 = never).</summary>
    public double PassAfterIdleHours { get; set; }
    public int FallsTotal { get; set; }
    public int RevivedTotal { get; set; }
    /// <summary>What this life remembers of its race and of being a spirit, for the Anchor.</summary>
    public (RaceRecord Race, SpiritRecord Spirit) Body { get; set; } = (new(), new());
    public int DispersedThisLife { get; set; }
    public int DispersedTotal { get; set; }
    public int FinishedOffTotal { get; set; }
    /// <summary>Top-up bots exist only to bring a short race up to the minimum lives per race: their first life is forced to that race.</summary>
    public bool TopUp { get; init; }
    public string? ForceFirstRace { get; init; }
    /// <summary>The stage-2 branch picked at birth, and the form this bot is steering toward right now (null when nothing is reachable).</summary>
    public string? TargetBranch { get; set; }
    public string? GoalFormId { get; set; }
    public List<string> GoalActions { get; } = [];
    /// <summary>The kind of action the last step ended up doing (a fallback overrides it), for the outdoor hazard roll.</summary>
    public string? LastAction { get; set; }
    public int HazardHits { get; set; }
    /// <summary>Trial, pressing on while hurt: the play minute of this life when the bot will rest after all (0 = not pressing on).</summary>
    public double PressOnUntil { get; set; }
    public int PartyFights { get; set; }
    public int PartyDefeatWins { get; set; }
    public int PartyWon { get; set; }
    public int PartyFled { get; set; }
    public int PartyDied { get; set; }
    public double PartyShareSum { get; set; }
    public int SoloChampionFights { get; set; }
    /// <summary>Diagnostics by action kind, over the whole run: XP earned, play-seconds spent, affinity events, and how many of those events hit a context already seen at least 3 times (novelty 0.25 or less).</summary>
    public Dictionary<string, double> XpBy { get; } = [];
    public Dictionary<string, double> SecondsBy { get; } = [];
    public Dictionary<string, int> EventsBy { get; } = [];
    public Dictionary<string, int> StaleBy { get; } = [];
    /// <summary>Shared-world state; unused when bots play alone (Phase 1).</summary>
    public WorldState World { get; } = new();
}

/// <summary>Somebody who watches the bots' lives for a report. Bots of the first phase run side by side, so each needs its own notes.</summary>
public interface IOnlooker { void Began(BotAgent bot); void Fought(BotAgent bot, FightResult fight); void Passed(BotAgent bot); void Ended(BotAgent bot); }

/// <summary>Plays one bot through a turning. Bots choose actions; the Rules library decides what happens.</summary>
/// <param name="firstLifeHours">Diagnostic, for comparing races: when above 0, each bot stops when its first life ends or reaches this many play hours.</param>
public sealed class Simulator(ContentSet content, int days, SharedWorld? world = null, double firstLifeHours = 0)
{
    /// <summary>The play hours at which a life's XP is noted, for comparing races at equal age. A life that ends earlier keeps its final XP.</summary>
    public static readonly double[] XpHourMarks = [6, 12, 25];

    /// <summary>Looks on without changing anything: a life began, a fight was over, time has passed, a life ended.</summary>
    public IOnlooker? Onlooker { get; init; }

    private readonly SharedWorld? _world = world;
    private readonly ContentSet _c = content;
    private readonly GameConfig _cfg = content.Config;

    public void Run(BotAgent bot)
    {
        StartLife(bot);
        for (var day = 0; day < days; day++)
        {
            StartDay(bot, day);
            while (bot.BudgetMinutes > 0)
            {
                PlayStep(bot);
                if (firstLifeHours <= 0) continue;
                if (bot.Lives.Count > 0) return;
                if (bot.Life.PlayMinutes >= firstLifeHours * 60) { Record(bot, "stopped", turningEnded: true, SoulEngine.Distill(_c, bot.Soul, bot.Life)); return; }
            }
        }
        Close(bot);
    }

    internal void StartDay(BotAgent bot, int day)
    {
        bot.BudgetMinutes = bot.HoursPerDay * 60;
        bot.Clock = day * 1440.0 + bot.Rng.NextDouble() * (1440 - bot.BudgetMinutes);
        LifeEngine.Advance(bot.Life, Math.Max(0, bot.Clock + bot.Body.Race.Skipped - bot.Life.ClockMinutes), playing: false);
    }

    /// <summary>Take one step and move the bot's clock past it.</summary>
    internal double PlayStep(BotAgent bot)
    {
        var before = bot.Life;
        var seconds = Step(bot);
        Spend(bot, before, seconds); Onlooker?.Passed(bot);
        return seconds;
    }

    /// <summary>Charge time to a bot. <paramref name="before"/> is the life it had when the time began; if that life has ended, the new one is born now.</summary>
    internal void Spend(BotAgent bot, LifeState before, double seconds)
    {
        var minutes = seconds / 60.0;
        if (ReferenceEquals(before, bot.Life))
        {
            LifeEngine.Advance(bot.Life, minutes, playing: true);
            while (bot.XpAtHours.Count < XpHourMarks.Length && bot.Life.PlayMinutes >= XpHourMarks[bot.XpAtHours.Count] * 60) bot.XpAtHours.Add(bot.Life.XpEarned);
        }
        bot.Clock += minutes; bot.BudgetMinutes -= minutes;
        if (!ReferenceEquals(before, bot.Life)) { bot.Life.ClockMinutes = bot.Clock; bot.Life.BornClockMinutes = bot.Clock; bot.Life.StageLog[0] = new StageReach(1, 0, bot.Clock, 1); }
    }

    internal void Close(BotAgent bot)
    {
        // The turning closing is a peaceful passing: everyone still alive is distilled, with no death imprint (World tab).
        Record(bot, "turning ended", turningEnded: true, SoulEngine.Distill(_c, bot.Soul, bot.Life));
    }

    internal void StartLife(BotAgent bot)
    {
        var race = bot.ForceFirstRace is { } forced && bot.Soul.Lives == 0 ? _c.Races[forced] : SoulEngine.DrawRace(_c, bot.Soul, bot.Rng, _world?.On.Karma == true);
        bot.Life = LifeEngine.Create(_c, race, bot.Clock, bot.Soul); bot.Life.Bump(Counters.OathsFulfilled);   // bots swear nothing, so the oath an Ascetic needs is taken as kept
        if (race.Elements.Length > 0) LifeEngine.ChooseElement(bot.Life, race.Elements[bot.Rng.Next(race.Elements.Length)]);   // in the game the player chooses
        bot.Region = Birthplace; bot.Body = (new(), new()); bot.DispersedThisLife = 0; bot.RevivedThisLife = 0; bot.XpAtHours.Clear(); bot.PressOnUntil = 0;
        bot.Life.CurrentRegion = bot.Region; bot.Life.VisitedRegions.Add(bot.Region);
        PickGoal(bot);
        bot.TargetBranch = bot.GoalFormId;   // the branch it picked at birth
        var wait = _cfg.Assumed.Bots.PassAfterIdleHours;
        bot.PassAfterIdleHours = wait[1] > wait[0] ? wait[0] + bot.Rng.NextDouble() * (wait[1] - wait[0]) : wait[0];
        _world?.OnBirth(bot); Onlooker?.Began(bot);
    }

    private void Record(BotAgent bot, string end, bool turningEnded, Distillation d)
    {
        _world?.OnLifeEnd(bot, turningEnded); Onlooker?.Ended(bot);
        var l = bot.Life;
        var stageHours = Enumerable.Repeat(double.NaN, 8).ToArray(); var stageDay = Enumerable.Repeat(double.NaN, 8).ToArray();
        foreach (var s in l.StageLog) { stageHours[s.Stage] = s.PlayMinutes / 60; stageDay[s.Stage] = s.ClockMinutes / 1440; }
        var earned = l.EarnedThisLife.Distinct().ToList();   // earned this life: echoes do not count, an evolved skill counts both steps
        bot.Lives.Add(new LifeRecord(bot.Id, bot.Personality, bot.Schedule, bot.Lives.Count + 1, l.Race.Id, l.FormId, l.Stage, l.LifeLevel,
            l.PlayMinutes / 60, stageHours, stageDay, l.BornClockMinutes / 1440, bot.Clock / 1440, l.SkillsUnlocked, l.RaceSkills,
            d.Earned, d.Purchases.Count, end, turningEnded, bot.RevivedThisLife, l.Skills.Values.Select(s => s.Level).DefaultIfEmpty(0).Max(), earned, d.Purchases, d.DeathImprint, bot.TargetBranch, bot.TopUp,
            string.Join(",", l.Form.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key}:{kv.Value:0}")),
            l.Counter(Counters.DuelsWon), l.Counter(Counters.EliteKills), l.Counter(Counters.ChampionKills),
            XpHourMarks.Select((_, i) => i < bot.XpAtHours.Count ? bot.XpAtHours[i] : l.XpEarned).ToArray(), l.GrewAtMinutes / 60, l.Mastery7AtMinutes / 60, l.Mastery10AtMinutes / 60));
    }

    // ------------------------------------------------------------- one step

    /// <summary>Do one thing; return how many play-seconds it took.</summary>
    private double Step(BotAgent bot)
    {
        var before = bot.Life; var start = _c.Regions[bot.Region];
        bot.LastAction = null;
        var xp0 = before.XpEarned;
        var seconds = StepCore(bot);
        var kind = bot.LastAction ?? "other";
        bot.XpBy[kind] = bot.XpBy.GetValueOrDefault(kind) + before.XpEarned - xp0;
        bot.SecondsBy[kind] = bot.SecondsBy.GetValueOrDefault(kind) + seconds;
        if (!ReferenceEquals(before, bot.Life)) return seconds;   // the life already ended in the action
        LifeEngine.PassHazardTime(before, seconds);
        if (before.Hp <= 0)
        {
            seconds += Fall(bot, "hazard");
            if (!ReferenceEquals(before, bot.Life)) return seconds;
        }
        if (bot.LastAction is { } a && _cfg.Assumed.Hazard.OutdoorActions.Contains(a) && !start.Sanctuary) seconds += OutdoorHazard(bot, start, seconds);
        return seconds;
    }

    /// <summary>Numbers tab, Environmental dangers: a hazard can strike during any outdoor activity, at a per-hour chance by region danger tier, halved when the bot is prepared. One that catches it unprepared goes on hurting until it reaches shelter. Returns extra seconds spent if the hit was fatal.</summary>
    private double OutdoorHazard(BotAgent bot, RegionDef region, double seconds)
    {
        var l = bot.Life; var d = _cfg.Spec.EnvironmentalDangers; var rng = bot.Rng;
        var t = Math.Clamp(region.DangerTier, 1, d.ChancePerHourOutdoors.Length) - 1;
        var prepared = rng.NextDouble() < _cfg.Assumed.Hazard.PreparedChance; var trials = _cfg.Assumed.Trials;
        var perHour = d.ChancePerHourOutdoors[t] * (prepared ? d.PreparationChanceMultiplier : 1);
        if (rng.NextDouble() >= 1 - Math.Pow(1 - perHour, seconds / 3600.0)) return 0;
        if (trials.SuddenHazardsDodged > 0 && rng.NextDouble() < _cfg.Spec.Hazards.SuddenShare * trials.SuddenHazardsDodged) return 0;
        bot.HazardHits++;
        var lethal = trials.LethalHazardShare > 0 && t + 1 >= trials.LethalHazardMinTier && rng.NextDouble() < trials.LethalHazardShare;
        LifeEngine.HazardHits(l, _world?.HazardShare(bot, region, t + 1) ?? d.DamageFractionOfMaxHp[t], prepared);
        if (lethal) l.Hp = 0;
        return l.Hp <= 0 ? Fall(bot, "hazard") : 0;
    }

    /// <summary>The neighbour to walk to from each region without shelter, on a shortest way to one that has it.</summary>
    private readonly Dictionary<string, string> _wayToShelter = WaysToShelter(content);

    private static Dictionary<string, string> WaysToShelter(ContentSet content)
    {
        var way = new Dictionary<string, string>();
        var reached = new Queue<string>(content.Regions.Values.Where(r => r.Shelter).Select(r => r.Id).OrderBy(id => id, StringComparer.Ordinal));
        var seen = reached.ToHashSet();
        while (reached.TryDequeue(out var at))
            foreach (var from in content.Regions.Values.Where(r => r.Neighbors.Contains(at)).Select(r => r.Id).OrderBy(id => id, StringComparer.Ordinal))
                if (seen.Add(from)) { way[from] = at; reached.Enqueue(from); }
        return way;
    }

    /// <summary>Trial: whether a bot hurt enough to rest goes on playing instead.</summary>
    private bool PressesOn(BotAgent bot)
    {
        var trials = _cfg.Assumed.Trials;
        if (trials.PressOnChance <= 0) return false;
        if (bot.PressOnUntil > 0)
        {
            if (bot.Life.PlayMinutes < bot.PressOnUntil) return true;
            bot.PressOnUntil = 0;
            return false;
        }
        if (bot.Rng.NextDouble() >= trials.PressOnChance) return false;
        bot.PressOnUntil = bot.Life.PlayMinutes + trials.PressOnMinutes;
        return true;
    }

    private double StepCore(BotAgent bot)
    {
        var l = bot.Life; var P = bot.P; var rng = bot.Rng;
        var st = LifeEngine.Derive(l);
        if (!LifeEngine.TreatHazard(l, _c.Regions[bot.Region])) return TravelTo(bot, _wayToShelter[bot.Region]);   // ASSUMED: a hurt bot goes straight to the nearest shelter
        if (l.Hp >= P.RestBelowHp * st.MaxHp) bot.PressOnUntil = 0;
        else if (!PressesOn(bot)) return Rest(bot, st);
        var region = _c.Regions[bot.Region];
        if (bot.PassAfterIdleHours > 0 && l.PlayMinutes - l.StageLog[^1].PlayMinutes >= bot.PassAfterIdleHours * 60) return region.HasShrine ? PassIntoTheDrift(bot) : Travel(bot);
        if (l.Race.Id == "mycelium" && region.Sunlit && IsDaytime(bot)) return Travel(bot);   // open sun drains Manifestation
        if (_world?.WantsToStalk(bot) == true) return _world.CanStalk(bot) ? Stalk(bot) : Travel(bot);
        if (_world?.BeastsWanted(bot, CreaturesIn(bot.Region)).Count > 0) return Tame(bot);
        // A bot with a goal does what that goal needs some of the time, and otherwise plays its usual mix.
        if (bot.GoalActions.Count > 0 && rng.NextDouble() < P.SteeringStrength)
        {
            if (P.RoamWhenSteered > 0 && rng.NextDouble() < P.RoamWhenSteered) return Travel(bot);
            var action = bot.GoalActions[rng.Next(bot.GoalActions.Count)];
            if (action != Stay) return Do(bot, action, st, region, steered: true);
            if (!RightPlace(l, region) && WayTo(bot.Region, r => RightPlace(l, r)) is { } way) return TravelTo(bot, way);
            // already where the goal wants it to live: it plays its usual mix there
        }
        var r = rng.NextDouble();
        if ((r -= P.ExploreWeight) < 0) return Explore(bot, steered: false);
        if ((r -= P.MeditateWeight) < 0) return Meditate(bot);
        if ((r -= P.SpareChance) < 0) return Spare(bot);
        if ((r -= P.HealWeight) < 0) return Heal(bot);
        if ((r -= P.PersuadeWeight) < 0) return Persuade(bot);
        if ((r -= P.CraftWeight) < 0) return Craft(bot);
        if ((r -= P.TradeWeight) < 0) return Trade(bot);
        if ((r -= P.TendWeight) < 0) return Tend(bot);
        if ((r -= P.BrewWeight) < 0) return Brew(bot);
        if ((r -= P.GatherWeight) < 0) return Gather(bot, steered: false);
        if ((r -= P.TameWeight) < 0) return Tame(bot);
        if ((r -= P.PerformWeight) < 0) return Perform(bot);
        if ((r -= P.ScoutWeight) < 0) return Scout(bot);
        if (rng.NextDouble() < P.TravelChance) return Travel(bot);
        return P.NeverHunts ? Do(bot, PeacefulFiller[rng.Next(PeacefulFiller.Length)], st, region, steered: false) : Hunt(bot, st, region);
    }

    private static readonly string[] PeacefulFiller = ["heal", "spare", "persuade", "explore", "meditate", "tend", "gather", "scout", "perform"];

    private double Do(BotAgent bot, string action, Stats st, RegionDef region, bool steered) => action switch
    {
        "hunt" => bot.P.NeverHunts ? Heal(bot) : Hunt(bot, st, region),
        "explore" => Explore(bot, steered),
        "travel" => Travel(bot),
        "meditate" => Meditate(bot),
        "spare" => Spare(bot),
        "heal" => Heal(bot),
        "persuade" => Persuade(bot),
        "craft" => Craft(bot),
        "trade" => Trade(bot),
        "tend" => Tend(bot),
        "brew" => Brew(bot),
        "gather" => Gather(bot, steered),
        "tame" => Tame(bot),
        "perform" => Perform(bot),
        "scout" => Scout(bot),
        _ => throw new InvalidOperationException($"unknown bot action '{action}'"),
    };

    /// <summary>A goal of living somewhere for a while. It suits everyone, because a bot does what it likes best there.</summary>
    private const string Stay = "stay";
    private static double Liking(PersonalityConfig p, string action) => action == Stay ? p.BranchAffinity.Values.Max() : p.BranchAffinity.GetValueOrDefault(action);

    /// <summary>Whether time here counts toward a deed of living somewhere that this life's race has.</summary>
    private static bool RightPlace(LifeState l, RegionDef region) => l.Element is { } e ? region.Aether.GetValueOrDefault(e, 1) > 1 : region.Terrain == "tundra";

    /// <summary>A Griefer looks for a player here. The world resolves the meeting right after this step.</summary>
    private double Stalk(BotAgent bot)
    {
        bot.LastAction = "stalk"; bot.World.Stalking = true;
        return _cfg.Assumed.SharedWorld.Pvp.StalkSeconds;
    }

    private bool IsDaytime(BotAgent bot) => bot.Clock % _cfg.Spec.Time.InGameDayRealMinutes < _cfg.Spec.Time.InGameDayRealMinutes / 2;

    private double Rest(BotAgent bot, Stats st)
    {
        bot.LastAction = "rest";
        var l = bot.Life;
        _world?.DrinkPotion(bot, st);
        var seconds = Math.Max(5, (st.MaxHp - l.Hp) / (_cfg.Assumed.Pacing.RestHpRegenPerSecond * st.MaxHp));
        l.Hp = st.MaxHp; l.Motes = st.MaxMotes;
        return seconds;
    }

    /// <summary>Log an affinity event and level on the XP it grants (Numbers tab: XP from every playstyle).</summary>
    private double Event(BotAgent bot, string[] tags, string baseKey, double risk, string context, double outcome, int tier)
    {
        var kind = bot.LastAction ?? "other";
        bot.EventsBy[kind] = bot.EventsBy.GetValueOrDefault(kind) + 1;
        if (bot.Life.ContextsSeen.GetValueOrDefault(context) >= 3) bot.StaleBy[kind] = bot.StaleBy.GetValueOrDefault(kind) + 1;
        var ev = LifeEngine.AddEvent(bot.Life, tags, _cfg.Spec.Affinity.Base[baseKey], risk, context, outcome, tier);
        LifeEngine.GainXp(bot.Life, ev.Xp); return ev.Weight;
    }

    /// <summary>Work that a craft learns from: the same event, and what it teaches the hands.</summary>
    private void Work(BotAgent bot, string craft, string kind, string context, int tier)
    {
        var seen = bot.Life.ContextsSeen.GetValueOrDefault(context); var weight = Event(bot, TagsOf(kind), kind, WorkRisk(bot), context, _cfg.Spec.Affinity.Outcome.Success, tier); _world?.OnWork(bot, craft, weight, seen);   // the event counts without a shared world too
    }

    /// <summary>Numbers tab, "Tier for peaceful actions": working in a region above your stage adds +0.5 risk per tier above.</summary>
    private double WorkRisk(BotAgent bot) => Formulas.WorkRisk(_cfg.Spec.Affinity.Risk, RegionTier(bot.Region), bot.Life.Stage);

    /// <summary>The risk of persuading, sparing and meditating: 1, unless the trial that extends the peaceful work rule to them is on.</summary>
    private double WordsRisk(BotAgent bot) => _cfg.Assumed.Trials.WorkTierCoversWords ? WorkRisk(bot) : 1;

    /// <summary>ASSUMED: the tier of recipe, node or ally number i in a region is the region's tier plus (i mod 3) - 1, within 1..5.</summary>
    private int WorkTier(string region, int index) => Math.Clamp(RegionTier(region) + index % 3 - 1, 1, 5);

    /// <summary>The tier a piece of work counts at: its own (Numbers tab, "Tier for peaceful actions"), or the region's when that rule is switched off for a test.</summary>
    private int WorkEventTier(string region, int index) => _cfg.Spec.Affinity.PeacefulTierByWork ? WorkTier(region, index) : RegionTier(region);

    /// <summary>Choose which recipe, node or ally to work on. With the personality's risk appetite the bot takes the hardest kind (tier + 1); otherwise an even or easier one.</summary>
    private int PickWork(BotAgent bot, int count)
    {
        if (!_cfg.Spec.Affinity.PeacefulTierByWork) return bot.Rng.Next(count);   // without the rule all work is alike
        var rng = bot.Rng; var klass = rng.NextDouble() < bot.P.RiskAppetite ? 2 : rng.Next(2);
        var n = Math.Max(1, (count + 2 - klass) / 3);
        return Math.Min(count - 1, klass + 3 * rng.Next(n));
    }

    private string[] TagsOf(string action) => _cfg.Assumed.Bots.ActionTags[action];
    private int RegionTier(string regionId) => Math.Max(1, _c.Regions[regionId].DangerTier);
    private static int CreatureTier(CreatureDef def) => Array.IndexOf(TierOrder, def.Tier) + 1;
    private readonly Dictionary<string, List<CreatureDef>> _creaturesIn = content.Regions.Keys.ToDictionary(r => r, r => content.SimulatedCreatures.Where(c => c.Regions.Contains(r)).ToList());
    private List<CreatureDef> CreaturesIn(string regionId) => _creaturesIn[regionId];

    private double Explore(BotAgent bot, bool steered)
    {
        bot.LastAction = "explore";
        var l = bot.Life; var rng = bot.Rng;
        var found = l.SitesFound.GetValueOrDefault(bot.Region);
        var s = _cfg.Spec.Affinity; var tier = RegionTier(bot.Region);
        if (steered && SeeksCaves(bot) && found >= _c.Regions[bot.Region].Caves && WayToCaves(l, bot.Region) is { } way) return TravelTo(bot, way);   // ASSUMED: a bot after caves walks the shortest way to ones it has not seen
        if (found >= _cfg.Assumed.World.DiscoverySitesPerRegion && steered) return Travel(bot);   // nothing left to find here: a bot after discoveries moves on
        if (found < _cfg.Assumed.World.DiscoverySitesPerRegion)
        {
            LifeEngine.CountDiscovery(l, _c.Regions[bot.Region], night: !IsDaytime(bot));
            Event(bot, TagsOf("explore"), "discovery", 1, Formulas.Context("discover", $"site{found}", bot.Region), s.Outcome.Success, tier);
        }
        if (rng.NextDouble() < _cfg.Assumed.World.TrailChance) l.Bump(Counters.TrailsFollowed);
        if (rng.NextDouble() < _cfg.Assumed.World.SneakChance) Event(bot, ["stealth", "exploration"], "craft", 1, Formulas.Context("sneak", $"patrol{rng.Next(_cfg.Assumed.Bots.SneakTargetsPerRegion)}", bot.Region), s.Outcome.Success, tier);
        AfterAction(bot);
        return _cfg.Assumed.Pacing.ExploreSecondsPerDiscovery;
    }

    /// <summary>Whether the form this bot steers toward still needs caves.</summary>
    private static bool SeeksCaves(BotAgent bot) =>
        bot.Life.Race.Forms.FirstOrDefault(f => f.Id == bot.GoalFormId)?.Rule?.Any(c => c.Counter == Counters.CavesExplored && bot.Life.Counter(Counters.CavesExplored) < c.Gte) == true;

    /// <summary>The neighbour to walk to for the nearest region with caves this life has not found, or null when none is left.</summary>
    private string? WayToCaves(LifeState l, string from) => WayTo(from, r => l.SitesFound.GetValueOrDefault(r.Id) < r.Caves);

    /// <summary>The neighbour to walk to for the nearest other region of a kind, or null when there is none.</summary>
    private string? WayTo(string from, Func<RegionDef, bool> wanted)
    {
        var first = new Dictionary<string, string>(); var queue = new Queue<string>([from]);
        while (queue.TryDequeue(out var at))
            foreach (var next in _c.Regions[at].Neighbors)
            {
                if (next == from || !first.TryAdd(next, at == from ? next : first[at])) continue;
                if (wanted(_c.Regions[next])) return first[next];
                queue.Enqueue(next);
            }
        return null;
    }

    private double Meditate(BotAgent bot)
    {
        bot.LastAction = "meditate";
        var l = bot.Life; var region = _c.Regions[bot.Region]; var s = _cfg.Spec.Affinity;
        l.Bump(Counters.Meditations);
        if (region.HasShrine) l.Bump(Counters.ShrinesMeditated);
        Event(bot, TagsOf("meditate"), "craft", WordsRisk(bot), Formulas.Context("meditate", region.HasShrine ? "shrine" : "wilds", bot.Region), s.Outcome.Success, RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.MeditationSeconds;
    }

    /// <summary>Spare a creature that could have been fought (mercy). Its tier is the creature's.</summary>
    private double Spare(BotAgent bot)
    {
        bot.LastAction = "spare";
        var l = bot.Life; var s = _cfg.Spec.Affinity;
        var pool = CreaturesIn(bot.Region);
        if (pool.Count == 0) return Travel(bot);
        var target = pool[bot.Rng.Next(pool.Count)];
        l.Bump(Counters.Spares);
        if (!IsDaytime(bot)) l.Bump(Counters.NightSpares);
        if (target.Surrenders) Karma.Kindness(l);   // talked out of a fight
        Event(bot, TagsOf("spare"), "spare", WordsRisk(bot), Formulas.Context("spare", target.Id, bot.Region), s.Outcome.Success, CreatureTier(target));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.HelpSeconds;
    }

    /// <summary>Heal someone in the region (Numbers tab: base weight 3).</summary>
    private double Heal(BotAgent bot)
    {
        bot.LastAction = "heal";
        var l = bot.Life; var s = _cfg.Spec.Affinity;
        l.Bump(Counters.Heals, bot.Rng.Next(1, 4));
        var ally = PickWork(bot, _cfg.Assumed.Bots.NpcsPerRegion);   // the ally's evolution stage sets the tier
        Event(bot, TagsOf("heal"), "heal", WorkRisk(bot), Formulas.Context("heal", $"npc{ally}", bot.Region), s.Outcome.Success, WorkEventTier(bot.Region, ally));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.HelpSeconds;
    }

    private double Persuade(BotAgent bot)
    {
        bot.LastAction = "persuade";
        var s = _cfg.Spec.Affinity;
        var words = _cfg.Assumed.Trials.WorkTierCoversWords;
        var npc = words ? PickWork(bot, _cfg.Assumed.Bots.NpcsPerRegion) : bot.Rng.Next(_cfg.Assumed.Bots.NpcsPerRegion);
        Event(bot, TagsOf("persuade"), "persuade", WordsRisk(bot), Formulas.Context("persuade", $"npc{npc}", bot.Region), s.Outcome.Success, words ? WorkEventTier(bot.Region, npc) : RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.HelpSeconds;
    }

    private double Craft(BotAgent bot)
    {
        if (_world?.TakeCraftInputs(bot) == false) return Gather(bot, steered: false);   // nothing to work with: go and get some
        bot.LastAction = "craft";
        var l = bot.Life;
        l.Bump(Counters.Crafts);
        var recipe = PickWork(bot, _cfg.Assumed.Bots.RecipesPerRegion);
        Work(bot, "smithing", "craft", Formulas.Context("craft", $"recipe{recipe}", bot.Region), WorkEventTier(bot.Region, recipe));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    /// <summary>Sell to a merchant in a town (base weight 2).</summary>
    private double Trade(BotAgent bot)
    {
        bot.LastAction = "trade";
        if (!_c.Regions[bot.Region].HasTown) return Travel(bot);
        var s = _cfg.Spec.Affinity;
        Event(bot, TagsOf("trade"), "trade", WorkRisk(bot), Formulas.Context("trade", $"merchant{bot.Rng.Next(_cfg.Assumed.Bots.NpcsPerRegion)}", bot.Region), s.Outcome.Success, RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    /// <summary>Plant, tend and harvest growing things (base weight 2).</summary>
    private double Tend(BotAgent bot)
    {
        bot.LastAction = "tend";
        Event(bot, TagsOf("tend"), "tend", WorkRisk(bot), Formulas.Context("tend", $"plot{bot.Rng.Next(_cfg.Assumed.Bots.PlotsPerRegion)}", bot.Region), _cfg.Spec.Affinity.Outcome.Success, RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    /// <summary>Brew toxins and acids (poison, acid); base weight 3.</summary>
    private double Brew(BotAgent bot)
    {
        if (_world?.TakeBrewInputs(bot) == false) return Gather(bot, steered: false);
        bot.LastAction = "brew";
        var recipe = PickWork(bot, _cfg.Assumed.Bots.RecipesPerRegion);
        Work(bot, "alchemy", "brew", Formulas.Context("brew", $"recipe{recipe}", bot.Region), WorkEventTier(bot.Region, recipe));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }


    /// <summary>Gather herbs, ore and other resources (base weight 1).</summary>
    private double Gather(BotAgent bot, bool steered)
    {
        bot.LastAction = "gather";
        var wanted = steered ? WantedNodes(bot) : null;
        if (wanted is { Count: 0 }) return Travel(bot);   // nothing here helps the goal: move on, as a steered explorer does
        var node = wanted is null ? PickWork(bot, _cfg.Assumed.Bots.ResourcesPerRegion) : wanted[bot.Rng.Next(wanted.Count)];
        _world?.OnGather(bot, node, IsOre(node));
        LifeEngine.AbsorbMaterial(bot.Life, MaterialKind(bot.Region, node), WorkTier(bot.Region, node), IsOre(node));
        Work(bot, IsOre(node) ? "mining" : "herbalism", "gather", Formulas.Context("gather", $"resource{node}", bot.Region), WorkEventTier(bot.Region, node));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    /// <summary>ASSUMED: every resource node in every region is its own kind of plant, ore or object.</summary>
    private static string MaterialKind(string region, int node) => $"{region}:resource{node}";

    /// <summary>ASSUMED: ore nodes are spread evenly over the node tiers (the tier follows node mod 3, so the row shifts the pick by one).</summary>
    private bool IsOre(int node) => (node + node / 3) % _cfg.Assumed.World.OreEveryNthResource == 0;

    /// <summary>The nodes here that bring a goal about absorbing materials closer, or null when the goal is not about materials.</summary>
    private List<int>? WantedNodes(BotAgent bot)
    {
        var l = bot.Life;
        var clauses = l.Race.Forms.FirstOrDefault(f => f.Id == bot.GoalFormId)?.Rule?.SelectMany(c => c.AnyOf ?? [c]).ToList() ?? [];
        var newKinds = clauses.Any(c => c.Distinct == "materials"); var rare = clauses.Any(c => c.Counter == Counters.RareMaterials); var ore = clauses.Any(c => c.Counter is Counters.OreAbsorbs or Counters.MetalAbsorbed);
        if (!newKinds && !rare && !ore) return null;
        var absorbed = l.DistinctItems("materials");
        return Enumerable.Range(0, _cfg.Assumed.Bots.ResourcesPerRegion)
            .Where(n => (newKinds && absorbed?.Contains(MaterialKind(bot.Region, n)) != true) || (ore && IsOre(n)) || (rare && WorkTier(bot.Region, n) >= _cfg.Assumed.World.RareMaterialMinTier)).ToList();
    }

    /// <summary>Tame a beast (base weight 5). Its tier is the creature's; regions with no beast send the bot elsewhere.</summary>
    private double Tame(BotAgent bot)
    {
        bot.LastAction = "tame";
        var pool = CreaturesIn(bot.Region).Where(c => c.Family == "beast").ToList();
        if (pool.Count == 0) return Travel(bot);
        if (_world?.BeastsWanted(bot, pool) is { Count: > 0 } wanted) pool = wanted;
        var target = pool[bot.Rng.Next(pool.Count)];
        _world?.OnTame(bot, target);
        Event(bot, TagsOf("tame"), "tame", WorkRisk(bot), Formulas.Context("tame", target.Id, bot.Region), _cfg.Spec.Affinity.Outcome.Success, CreatureTier(target));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.HelpSeconds;
    }

    /// <summary>Perform for an audience (base weight 3).</summary>
    private double Perform(BotAgent bot)
    {
        bot.LastAction = "perform";
        Event(bot, TagsOf("perform"), "perform", WorkRisk(bot), Formulas.Context("perform", $"audience{bot.Rng.Next(_cfg.Assumed.Bots.NpcsPerRegion)}", bot.Region), _cfg.Spec.Affinity.Outcome.Success, RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.CraftSeconds;
    }

    private static readonly string[] Weathers = ["clear", "rain", "storm", "fog"];

    /// <summary>Observe a creature family, resource or landmark under conditions not seen before (base weight 2). The conditions are part of the context, so the same subject under night or storm is new.</summary>
    private double Scout(BotAgent bot)
    {
        bot.LastAction = "scout";
        var rng = bot.Rng; var bots = _cfg.Assumed.Bots;
        var families = CreaturesIn(bot.Region).Select(c => c.Family).Distinct().OrderBy(f => f).ToList();
        var kind = rng.Next(3);
        var subject = kind == 0 && families.Count > 0 ? $"family:{families[rng.Next(families.Count)]}"
            : kind == 1 ? $"resource{rng.Next(bots.ResourcesPerRegion)}" : $"landmark{rng.Next(_cfg.Assumed.World.DiscoverySitesPerRegion)}";
        var conditions = $"{(IsDaytime(bot) ? "day" : "night")}-{Weathers[rng.Next(Weathers.Length)]}";
        Event(bot, TagsOf("scout"), "scout", WorkRisk(bot), Formulas.Context("scout", subject, $"{bot.Region}:{conditions}"), _cfg.Spec.Affinity.Outcome.Success, RegionTier(bot.Region));
        AfterAction(bot);
        return _cfg.Assumed.Pacing.ExploreSecondsPerDiscovery;
    }

    private double Travel(BotAgent bot)
    {
        var l = bot.Life; var region = _c.Regions[bot.Region]; var rng = bot.Rng;
        var options = region.Neighbors.ToList();
        var unvisited = options.Where(n => !l.VisitedRegions.Contains(n)).ToList();
        var harder = options.Where(n => _c.Regions[n].DangerTier > _c.Regions[bot.Region].DangerTier).ToList();
        var dest = harder.Count > 0 && bot.P.RiskAppetite > 0 && rng.NextDouble() < bot.P.RiskAppetite * _cfg.Assumed.Bots.TravelHarderFactor ? harder[rng.Next(harder.Count)] : unvisited.Count > 0 && (bot.Personality == "explorer" || rng.NextDouble() < _cfg.Assumed.World.UnvisitedTravelChance) ? unvisited[rng.Next(unvisited.Count)] : options[rng.Next(options.Count)];
        return TravelTo(bot, dest);
    }

    private double TravelTo(BotAgent bot, string dest)
    {
        bot.LastAction = "travel";
        var l = bot.Life;
        bot.Region = dest; l.CurrentRegion = dest;
        if (l.VisitedRegions.Add(dest))
        {
            l.Bump(Counters.RegionsVisited);
            Event(bot, TagsOf("travel"), "discovery", 1, Formulas.Context("arrive", "region", dest), _cfg.Spec.Affinity.Outcome.Success, RegionTier(dest));
        }
        AfterAction(bot);
        return _cfg.Spec.Time.RegionCrossingRealMinutes * 60;
    }

    private void AfterAction(BotAgent bot)
    {
        LifeEngine.CheckUnlocks(bot.Life);
        TryEvolve(bot);
    }

    private void TryEvolve(BotAgent bot)
    {
        if (LifeEngine.Evolve(bot.Life, options => ChooseForm(bot, options)) is not null) PickGoal(bot);
    }

    // ------------------------------------------------------------- goals: a bot reads the tree the way a player does

    private readonly Dictionary<string, HashSet<string>> _huntTags = [];

    /// <summary>The actions that can produce an affinity tag for this race.</summary>
    private List<string> ActionsProducing(string tag, RaceDef race)
    {
        var found = _cfg.Assumed.Bots.ActionTags.Where(kv => kv.Value.Contains(tag)).Select(kv => kv.Key).ToList();
        var hunts = _c.SimulatedCreatures.Any(c => c.Tags.Contains(tag)) || (tag == "absorb" && race.Kind == "slime") || (tag == "decay" && race.Id == "mycelium") || tag == "magic" || race.NaturalAttackTags.Contains(tag)
            || tag is RaceElement.Own or RaceElement.Another && race.Elements.Length > 0;
        if (hunts && !found.Contains("hunt")) found.Add("hunt");
        return found;
    }

    /// <summary>Every action a form's rule asks for, or null when the rule is locked or something in it is out of this bot's reach.</summary>
    private List<string>? FormActions(FormDef f, RaceDef race, PersonalityConfig p)
    {
        if (f.Rule is null) return null;
        var all = new List<string>();
        foreach (var c in f.Rule)
        {
            if (ClauseActions(c, race, p) is not { } acts) return null;
            all.AddRange(acts);
        }
        return all.Distinct().ToList();
    }

    /// <summary>The actions one clause asks for; empty when it asks for none, null when it is out of reach. For "A or B" the bot follows only the alternative it likes best (the first on a tie).</summary>
    private List<string>? ClauseActions(Clause c, RaceDef race, PersonalityConfig p)
    {
        if (c.AnyOf is { } alternatives)
            return alternatives.Select(a => ClauseActions(a, race, p)).OfType<List<string>>().Where(a => a.Count > 0)
                .OrderByDescending(a => a.Max(x => Liking(p, x))).ThenByDescending(a => a.Contains(Stay)).FirstOrDefault();   // living somewhere wins a tie: the bot keeps doing what it likes there
        var bots = _cfg.Assumed.Bots;
        var acts = new List<string>();
        if (c.TopAffinityAny is { } any) foreach (var t in any) acts.AddRange(ActionsProducing(t, race));
        else if (c.Affinity is { } tag) acts.AddRange(ActionsProducing(tag, race));
        else if (c.Counter is { } ct) { if (!bots.CounterActions.TryGetValue(ct, out var a)) return null; acts.Add(a); }
        else if (c.Distinct is { } ds) { if (!bots.DistinctActions.TryGetValue(ds, out var a)) return null; acts.Add(a); }
        else if (c.PacifismGte is not null) acts.Add("spare");
        else return acts;
        if (p.NeverHunts) acts.RemoveAll(a => a == "hunt");
        return acts.Count == 0 ? null : acts;
    }

    /// <summary>How well a form's conditions suit a personality: the mean, over its clauses, of the best-liked action that can meet each.</summary>
    private double Fit(FormDef f, RaceDef race, PersonalityConfig p)
    {
        var fits = new List<double>();
        foreach (var c in f.Rule!)
        {
            var one = new FormDef { Id = f.Id, Stage = f.Stage, From = f.From, Rule = [c] };
            if (FormActions(one, race, p) is { Count: > 0 } acts) fits.Add(acts.Max(a => Liking(p, a)));
        }
        return fits.Count == 0 ? 0 : fits.Average();
    }

    private List<(FormDef Form, double Weight)> ReachableChildren(BotAgent bot)
    {
        var l = bot.Life; var floor = _cfg.Assumed.Bots.BranchFloor;
        return l.Race.Forms.Where(f => f.Stage == l.Stage + 1 && f.From.Contains(l.FormId) && FormActions(f, l.Race, bot.P) is not null)
            .Select(f => (f, floor + Fit(f, l.Race, bot.P))).ToList();
    }

    /// <summary>Pick the next form to steer toward, weighted by how well its conditions suit the personality. Nothing reachable means no goal.</summary>
    private void PickGoal(BotAgent bot)
    {
        bot.GoalActions.Clear(); bot.GoalFormId = null;
        var options = ReachableChildren(bot);
        if (options.Count == 0) return;
        var roll = bot.Rng.NextDouble() * options.Sum(o => o.Weight);
        var chosen = options[^1].Form;
        foreach (var (f, w) in options) { roll -= w; if (roll <= 0) { chosen = f; break; } }
        bot.GoalFormId = chosen.Id;
        bot.GoalActions.AddRange(FormActions(chosen, bot.Life.Race, bot.P)!);
    }

    /// <summary>When several forms are open at once, take the goal, or else the one that best suits the personality.</summary>
    private FormDef ChooseForm(BotAgent bot, List<FormDef> options)
    {
        if (options.FirstOrDefault(f => f.Id == bot.GoalFormId) is { } goal) return goal;
        var l = bot.Life;
        return options.OrderByDescending(f => f.Rule is null ? 0 : Fit(f, l.Race, bot.P)).First();
    }

    // ------------------------------------------------------------- hunting

    private static readonly string[] TierOrder = ["lesser", "common", "elite", "champion", "calamity"];

    /// <summary>Bots group up against the tiers in assumed.party, at the Numbers tab's time-to-kill party size for that tier.</summary>
    private int PartyFor(CreatureDef def) =>
        _cfg.Assumed.Party.GroupUpTiers.Contains(def.Tier) ? Math.Max(1, _cfg.Spec.Combat.TtkPartySize.GetValueOrDefault(def.Tier, 1)) : 1;

    /// <summary>The kind of creature a bot's goal wants killed, or null when its goal is no such hunt or is done.</summary>
    private CreatureDef? Quarry(BotAgent bot) =>
        bot.Life.DistinctItems(Counters.KillerSet) is { } killer && bot.Life.Race.Forms.Find(f => f.Id == bot.GoalFormId)?.Rule?.SelectMany(c => c.AnyOf ?? [c]).Any(c => c.Counter == Counters.KillerKindKills && bot.Life.Counter(Counters.KillerKindKills) < c.Gte) == true
            ? _c.Creatures[killer.First()] : null;

    private double Hunt(BotAgent bot, Stats st, RegionDef region)
    {
        bot.LastAction = "hunt";
        var l = bot.Life; var P = bot.P; var rng = bot.Rng; var asm = _cfg.Assumed;
        var baseLevel = Math.Max(1, l.LifeLevel + P.TargetLevelOffset);
        // Risk appetite (ASSUMED): now and then the bot goes after a foe above its level, and accepts a worse predicted outcome.
        var stretch = P.RiskAppetite > 0 && rng.NextDouble() < P.RiskAppetite;
        var level = stretch ? baseLevel + rng.Next(1, Math.Max(1, P.LevelsAboveMax) + 1) : baseLevel;
        var minHp = stretch ? Math.Min(P.MinHpFractionAfterFight, asm.Bots.StretchMinHpFraction) : P.MinHpFractionAfterFight;
        var candidates = CreaturesIn(region.Id);
        double AwayFor(CreatureDef c) => Array.IndexOf(TierOrder, c.Tier) switch { 2 => asm.Trials.EliteReturnMinutes, > 2 => asm.Trials.ChampionReturnMinutes, _ => 0 };
        bool Away(CreatureDef c) => AwayFor(c) > 0 && bot.BackAt.TryGetValue((region.Id, c.Id), out var back) && bot.Clock < back;
        if (bot.BackAt.Count > 0) candidates = candidates.Where(c => !Away(c)).ToList();
        if (Quarry(bot) is { } quarry && !Away(quarry))   // ASSUMED: a bot after its last life's killer goes where that kind lives, and leaves the rest alone
        {
            if (candidates.Find(c => c.Id == quarry.Id) is { } found) candidates = [found];
            else if (WayTo(bot.Region, r => quarry.Regions.Contains(r.Id)) is { } way) return TravelTo(bot, way);
        }

        // Judge each option; keep the ones the bot is willing to take.
        var weighted = new List<(CreatureDef Def, int Pack, int Party, double Weight)>();
        foreach (var def in candidates)
        {
            var pack = def.Behavior == "swarm" ? rng.Next(asm.Combat.PackSizeBySwarm[0], asm.Combat.PackSizeBySwarm[1] + 1) : 1;
            var party = PartyFor(def);
            var predicted = Combat.PredictHpFraction(_c, l, def, level, pack, def.Behavior == "ambusher", party, _world?.On.Companions == true ? l.Pack : null);
            if (predicted < minHp) continue;
            l.ContextsSeen.TryGetValue(Formulas.Context("defeat", def.Id, region.Id), out var seen);
            var novelty = Math.Pow(1.0 / (1 + seen), P.VarietyPreference);
            var tier = Math.Pow(1 + Array.IndexOf(TierOrder, def.Tier), P.TierPreference * 2);
            weighted.Add((def, pack, party, Math.Max(1e-6, novelty * tier)));
        }
        if (weighted.Count == 0)
        {
            // Nothing here is safe enough: go somewhere else, or recover first.
            if (l.Hp < st.MaxHp * _cfg.Assumed.Pacing.RestUntilHpFraction) return Rest(bot, st);
            return Travel(bot);
        }
        var pick = rng.NextDouble() * weighted.Sum(w => w.Weight);
        var chosen = weighted[^1];
        foreach (var w in weighted) { pick -= w.Weight; if (pick <= 0) { chosen = w; break; } }

        var seek = asm.Pacing.SeekSecondsBetweenEncounters * (LifeEngine.IsActive(l, "scent_tracking") ? asm.SkillEffects.ScentTrackingSeekMultiplier : 1);
        var def2 = chosen.Def; var foeLevel = level; var packSize = chosen.Pack; var ambush = def2.Behavior == "ambusher";
        if (chosen.Party > 1) seek += asm.Party.FormationSeconds;   // gathering the party takes time

        var foes = Enumerable.Range(0, packSize).Select(_ => Combat.MakeFoe(_c, def2, foeLevel)).ToList();
        var opts = new FightOptions
        {
            Region = region, FleeBelowHp = P.FleeBelowHp, RetreatMistakeChance = P.RetreatMistakeChance, LetsGoChance = _cfg.Assumed.Bots.LetsGoChance ?? P.BranchAffinity.GetValueOrDefault("spare"), Ambush = ambush, Daytime = IsDaytime(bot), PartySize = chosen.Party, WeaponMultiplier = _world?.WeaponMultiplier(bot) ?? 1,
            Beasts = _world?.On.Companions == true ? l.Pack : null, CriticalDice = bot.CriticalDice, RangedOpener = bot.Personality != "fighter" && rng.NextDouble() < asm.Bots.RangedOpenerChance,
        };
        var startFrac = l.Hp / st.MaxHp;
        var res = Combat.Fight(_c, l, foes, opts, rng);
        Encounters.Apply(_c, l, res, foes, opts, startFrac, rng);
        if (AwayFor(def2) is > 0 and var away && res.Killed.Count + res.Spared.Count > 0) bot.BackAt[(region.Id, def2.Id)] = bot.Clock + (seek + res.Seconds) / 60 + away;
        Onlooker?.Fought(bot, res);
        _world?.OnFight(bot, res, opts.Beside, st, def2, l.Stage);
        _world?.OnKills(bot, res.Killed, chosen.Party); _world?.OnSpared(bot, res.Spared, chosen.Party);
        if (chosen.Party > 1)
        {
            bot.PartyFights++; bot.PartyWon += res.Won ? 1 : 0; bot.PartyFled += res.Fled ? 1 : 0; bot.PartyDied += res.Died ? 1 : 0; bot.PartyShareSum += res.PlayerShare;
            if (res.Won && chosen.Party <= _cfg.Spec.DefeatCondition.MaxPartySize && res.PlayerShare >= _cfg.Spec.DefeatCondition.MinDamageShare) bot.PartyDefeatWins++;
        }
        else if (def2.Tier is "champion" or "calamity") bot.SoloChampionFights++;

        if (res.Won && region.HasTown && packSize >= 2 && rng.NextDouble() < asm.World.Towns.DefendChancePerPackFightInTown)
        {
            l.Bump(Counters.TownsDefended); _world?.OnTownDefended(bot);
            l.Bump(Counters.PeopleProtected, rng.Next(asm.World.Towns.PeopleProtectedPerDefense[0], asm.World.Towns.PeopleProtectedPerDefense[1] + 1));
            Event(bot, ["combat", "mercy"], "kill", 1, Formulas.Context("defend", "town", region.Id), _cfg.Spec.Affinity.Outcome.Success, RegionTier(region.Id));
        }

        if (res.Died) return seek + res.Seconds + Fall(bot, res.KilledBy ?? def2.Id);
        LifeEngine.CheckUnlocks(l);
        TryEvolve(bot);
        return seek + res.Seconds;
    }

    // ------------------------------------------------------------- death

    /// <summary>World tab, "Passing into the Drift": end a life deliberately at a shrine. Full distillation, no death imprint. Returns seconds spent.</summary>
    private double PassIntoTheDrift(BotAgent bot)
    {
        bot.LastAction = "pass";
        Record(bot, LifeRecord.Passed, turningEnded: false, SoulEngine.Distill(_c, bot.Soul, bot.Life));
        StartLife(bot);
        return _cfg.Assumed.Pacing.MeditationSeconds;
    }

    private const string Birthplace = "sunfields";
    /// <summary>
    /// A spirit without Resonance disperses instead of falling (Magic tab). True if it is back at its Anchor: a day has passed for its body alone. False if that took the last of the Anchor.
    /// ASSUMED: the Anchor stands where the life began, the bot never moves it, and nobody finds it. What the spirit carries stays with it.
    /// </summary>
    private bool Disperses(BotAgent bot)
    {
        var l = bot.Life; bot.DispersedThisLife++; bot.DispersedTotal++;
        if (!new SpiritBody(l, new RacePowers(l, bot.Body.Race), bot.Body.Spirit).Reform()) return false;
        l.LingeringDamage = 0; l.Hp = LifeEngine.Derive(l).MaxHp * _c.RaceSkills.Spirit.ReformsWith; l.CurrentRegion = bot.Region = Birthplace;
        return true;
    }

    /// <summary>The character falls. Allies may revive them within the window; otherwise the life ends and the soul is distilled. Returns seconds spent waiting.</summary>
    internal double Fall(BotAgent bot, string cause, LifeState? killer = null)
    {
        var l = bot.Life; var rev = _cfg.Assumed.Revival; var rng = bot.Rng; var time = _cfg.Spec.Time;
        bot.FallsTotal++;
        var spirit = !_cfg.Assumed.Trials.SpiritsHaveNoAnchor && LifeEngine.Derive(l).Spirit;
        if (spirit && Disperses(bot)) return 0;
        if (!spirit && rng.NextDouble() < rev.AllyRevivalChance)
        {
            var wait = rev.HelpArrivesWithinMinutes[0] + rng.NextDouble() * (rev.HelpArrivesWithinMinutes[1] - rev.HelpArrivesWithinMinutes[0]);
            LifeEngine.Revive(l, wait);
            bot.RevivedThisLife++; bot.RevivedTotal++;
            bot.World.DownUntil = bot.Clock + wait;
            return wait * 60;
        }
        double waited;
        if (spirit) waited = 0;   // nobody can help one whose Anchor is gone
        else if (rng.NextDouble() < rev.LetGoImmediatelyChance) { waited = 0; bot.FinishedOffTotal++; }
        else waited = time.RevivalWindowRealMinutes;
        var distillation = SoulEngine.Distill(_c, bot.Soul, l, cause);
        if (killer is not null) distillation = distillation with { DeathImprint = SoulEngine.SeedPlayerDeathImprint(_c, bot.Soul, killer) };
        bot.World.DownUntil = bot.Clock + waited;
        Record(bot, $"died to {cause}", turningEnded: false, distillation);
        StartLife(bot);
        return waited * 60;   // the new life starts after the wait
    }
}
