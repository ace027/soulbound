namespace Soulbound.Rules;

public sealed class SkillState
{
    public required string Id { get; init; }
    public double Points { get; set; }
    public int Level { get; set; } = 1;
    public double LastUsedMinute { get; set; }
    public int UsesGroup { get; set; }
    public int UsesSingle { get; set; }
    public int UsesFleeing { get; set; }
    public bool Echo { get; init; }
}

public sealed record Stats(double MaxHp, double MaxMotes, double Resolve, double AttackScalar, double Armor, double LevelFactor, bool Spirit);

/// <summary>Everything about one life. Pure data; <see cref="LifeEngine"/> holds the rules.</summary>
public sealed class LifeState
{
    public required ContentSet Content { get; init; }
    public required RaceDef Race { get; init; }
    public string FormId { get; set; } = "";
    /// <summary>Where it is lived. Null in the simulator and in a world that belongs to a server.</summary>
    public LifeWorld? World { get; set; }
    public int Stage { get; set; } = 1;
    public int FormLevel { get; set; } = 1;
    public double FormXp { get; set; }
    public int LifeLevel { get; set; } = 1;
    /// <summary>The body's own time. In a shared world it runs only while the body is there: hunger, food, skills that fall asleep, a lesson, being touched by the Drift.</summary>
    public double ClockMinutes { get; set; }
    /// <summary>Minutes that passed in the world without this body. Stays 0 in the game played alone, where the world waits.</summary>
    public double AwayMinutes { get; set; }
    /// <summary>The world's time, for everything that goes on without the body: mourning, news, a fine's day outside the gate, and whatever is allowed once a day.</summary>
    public double WorldMinutes => ClockMinutes + AwayMinutes;
    /// <summary>The nights it has slept through, in minutes of the world. Nothing that pays, heals, grows or comes back counts them: only the hour, news and mourning do. See <see cref="Sleeping"/>.</summary>
    public double SleptMinutes { get; internal set; }
    /// <summary>The minute of play at which it last woke.</summary>
    public double? WokeAt { get; internal set; }
    /// <summary>The last nights: when, in <see cref="WorldMinutes"/>, and how long.</summary>
    internal List<SleptNight> Nights { get; } = [];
    /// <summary>How long ago something was by the world's calendar, slept nights included. <paramref name="until"/>: up to when, if not now.</summary>
    public double Since(double minute, double? until = null) { var end = until ?? WorldMinutes; var sum = end - minute; foreach (var n in Nights) if (n.At >= minute && n.At <= end) sum += n.Minutes; return sum; }
    public double PlayMinutes { get; set; }
    public double BornClockMinutes { get; set; }
    public Tally Current { get; } = new();
    public Tally Lifetime { get; } = new();
    /// <summary>Affinity earned since the last evolution; cleared on evolving. Race evolution's "top affinity" reads this tally.</summary>
    public Tally Form { get; } = new();
    public Dictionary<string, int> ContextsSeen { get; } = new();
    public Tally Counters { get; } = new();
    private readonly Dictionary<string, HashSet<string>> _distinct = new();
    internal Dictionary<string, HashSet<string>> Distinct => _distinct;
    internal HashSet<string> DistinctChanged { get; } = new();
    public Tracked<SkillState> Skills { get; } = new();
    internal UnlockTracker Unlocks { get; } = new();
    internal (IReadOnlySet<string> Tags, int FormVersion, int TopN)? TopAffinitiesCache { get; set; }
    public HashSet<string> VisitedRegions { get; } = new();
    public Dictionary<string, int> SitesFound { get; } = new();
    /// <summary>Whether this life has found a place.</summary>
    public bool HasFound(Findable place) => ContextsSeen.ContainsKey(Formulas.Context("discover", place.Id, place.Land));
    public double Hp { get; set; }
    public double Motes { get; set; }
    /// <summary>The spell being learned by casting it over and over. Only the played game teaches spells this way.</summary>
    public string? Learning { get; set; }
    /// <summary>What its skills grew into, and which ones it put to sleep. <see cref="SkillGrowth"/> has the rules.</summary>
    public GrowthRecord Growth { get; } = new();
    /// <summary>The golems it has built.</summary>
    public GolemRecord GolemRecord { get; } = new();
    /// <summary>What its race's and general skills have to remember.</summary>
    public RaceRecord SkillRecord { get; } = new();
    /// <summary>It is in a world that others play in too, or a mirror of one. Never saved: whoever plays this life says so. What only works alone rests here.</summary>
    public bool AmongOthers { get; internal set; }
    /// <summary>What it has sworn, and what became of it. See <see cref="Oaths"/>.</summary>
    public OathRecord OathRecord { get; } = new();
    /// <summary>The same, with what it forbids and gives. The soul may have carried one over from the last life.</summary>
    public Oaths Vows => _vows ??= new(this, OathRecord, SoulSkills);
    private Oaths? _vows;
    /// <summary>What its birthright has to remember. See <see cref="GiftAwakening"/>.</summary>
    public GiftRecord GiftRecord { get; } = new();
    /// <summary>The day of its own play on which a skill that works by itself last learned from having done something.</summary>
    public Dictionary<string, int> LearnedOn { get; } = [];
    /// <summary>What it needs to count the deeds of its forms right.</summary>
    public DeedRecord Deeds { get; } = new();
    /// <summary>Its camp and its home, where it is lived alone.</summary>
    public HomeRecord Homes => _homes ??= new(Content);
    private HomeRecord? _homes;
    private GeneralPowers? _powers;
    /// <summary>What its race's and general skills do for it.</summary>
    /// <summary>What it has learned of Battle Will. <see cref="WillArts"/> has the rules.</summary>
    public WillRecord Will { get; } = new();
    public GeneralPowers Powers => _powers ??= new(this, Growth, new RacePowers(this, SkillRecord) { Lived = true, FromTheSoul = SoulSkills?.Kept ?? [] });
    /// <summary>The soul that lives this life, and what its own skills do for it. It isn't saved with the life: whoever reads both back joins them again with <see cref="BelongTo"/>. Null in the simulator.</summary>
    public SoulRecord? Soul { get; private set; }
    public SoulSkills? SoulSkills { get; private set; }
    /// <summary>Join a life to its soul. Do it before anything asks for <see cref="Powers"/>, such as a fight.</summary>
    public void BelongTo(SoulRecord soul) { Soul = soul; SoulSkills = new(Content, soul.Story); _powers = null; _vows = null; }
    /// <summary>It is played, so its skills grow by <see cref="SkillGrowth"/>. The simulator keeps its own simpler rule until the others are measured.</summary>
    public bool Played { get; internal set; }
    /// <summary>In the simulator: the minutes of play at which a skill first grew into another. Not saved.</summary>
    public double? GrewAtMinutes { get; internal set; }
    /// <summary>Minutes of play until the first skill reached mastery 7 and 10. Only the simulator asks.</summary>
    public double? Mastery7AtMinutes { get; internal set; }
    public double? Mastery10AtMinutes { get; internal set; }
    /// <summary>The order the player put their active skills in. Empty until they do: then it is the order they were earned in.</summary>
    public List<string> BarOrder { get; } = [];
    /// <summary>The other bars they laid out, and which skills they have looked at.</summary>
    public SavedBars Bars { get; } = new();
    /// <summary>The share of max HP a hazard that caught this character unprepared takes each time it hurts again (0 = nothing lingers), and the play-seconds since it last did.</summary>
    public double LingeringDamage { get; set; }
    public double LingeringSeconds { get; set; }
    public double DriftTouchedUntilMinute { get; set; } = -1;
    public double DepthMultiplier { get; set; } = 1;
    public double DeedBonus { get; set; }
    public int Evolutions { get; set; }
    /// <summary>Every form this life has evolved into, in order. A form's skill stays when the next one is taken.</summary>
    public List<string> FormsTaken { get; } = [];
    public int SkillsUnlocked { get; set; }
    public List<string> EarnedThisLife { get; } = [];   // skills earned in this life (never echoes), including ones that later evolved
    public int RaceSkills { get; set; } = 1;   // the locked skill is granted at birth
    public List<StageReach> StageLog { get; } = [];
    public string CurrentRegion { get; set; } = "";
    /// <summary>The same region with the numbers it has in this world, while the life is played. Not saved: whoever runs the world says where the life is.</summary>
    internal RegionDef? Here { get; set; }
    public bool VowKeeper { get; set; }
    /// <summary>The Peaceful Vow was taken while somebody hunted this life. It gives no shelter from guards and patrols until that is over.</summary>
    public bool VowUnderHunt { get; set; }
    public bool Oathbreaker { get; set; }
    public bool AttackedAPlayer { get; set; }
    public int PlayerKills { get; set; }
    /// <summary>The Unique skill this life was born holding. Null for lives that never chose one, such as the simulator's.</summary>
    public BirthrightState? Birthright { get; set; }
    /// <summary>Every title this life owns; the ones it earned itself, not carried from the last life; and the one the player picked to show. See <see cref="Rules.Titles"/>.</summary>
    public List<string> Titles { get; } = [];
    public List<string> TitlesEarned { get; } = [];
    public string? ChosenTitle { get; set; }
    /// <summary>What this life carries and wears. Null for lives without items, such as the simulator's and those begun before there were any.</summary>
    public Belongings? Belongings { get; set; }
    /// <summary>What the last dish still does, and the minute of play this life last ate in. See <see cref="Food"/>.</summary>
    public Meal? Meal { get; set; }
    /// <summary>What was drunk against the dangers of the land, and until which played minute it helps.</summary>
    public Dictionary<string, double> Prepared { get; } = [];
    public double AteAtMinute { get; set; }
    /// <summary>Work that was begun and not finished, by recipe, with the seconds put into it. Its materials are spent.</summary>
    public Dictionary<string, double> Begun { get; } = [];
    /// <summary>What has passed between this life and the people it has met. They know the life, not the soul: the next one starts as a stranger.</summary>
    public Dictionary<string, Acquaintance> People { get; } = [];
    /// <summary>Where this life stands with each faction. See <see cref="Reputation"/>.</summary>
    public Dictionary<string, Standing> Standings { get; } = [];
    /// <summary>What this life has done to people and not made right, the oldest first. See <see cref="Amends"/>.</summary>
    public List<Wrong> Wrongs { get; } = [];
    /// <summary>The places and pockets that were emptied, by their id.</summary>
    public Dictionary<string, Taken> Thefts { get; } = [];
    /// <summary>The town's gate is shut for this life until this minute, because it wouldn't pay a fine.</summary>
    public double OutsideUntil { get; set; }
    /// <summary>The raid on a town on this day is over for this life.</summary>
    internal void Raided(string town, int day) { if (town == Rules.People.TownHome) Quests.LastRaid = day; else Towns.Raided[town] = day; }
    /// <summary>The same for the towns of the seed, and who lives in them.</summary>
    public LifeTowns Towns { get; } = new();
    /// <summary>The named people who have died, by id. They stay dead in this world. See <see cref="Losses"/>.</summary>
    public Dictionary<string, Death> Dead { get; } = [];
    /// <summary>Those who are out for the bounty on this life, and the day of the world the last of them came.</summary>
    public Patrol? Patrol { get; set; }
    public int LastPatrol { get; set; } = -1;
    /// <summary>The quests this life holds and has done. See <see cref="Rules.Quests"/>.</summary>
    public QuestBook Quests { get; } = new();
    /// <summary>The beasts that are friends of this life or follow it.</summary>
    public Pack Pack => _pack ??= new Pack(this);
    private Pack? _pack;
    /// <summary>The lesson this life is taking, and what earlier ones added to deeds, "skill:counter". See <see cref="Lessons"/>.</summary>
    public Lesson? Lesson { get; set; }
    public Dictionary<string, double> LessonsLearned { get; } = [];
    /// <summary>The merciful and cruel deeds of this life, and the days of the last everyday mercy and of the last killing of someone who had surrendered. They join the soul's own tallies when the life ends: see <see cref="Karma"/>.</summary>
    public double Mercy { get; set; }
    public double Cruelty { get; set; }
    public int KindDay { get; set; } = -1;
    public int HeartlessDay { get; set; } = -1;

    /// <summary>All XP this life has earned, whatever it was spent on (a diagnostic; levels spend it).</summary>
    public double XpEarned { get; set; }
    public double Counter(string name) => Counters.GetValueOrDefault(name);
    public void Bump(string name, double by = 1) => Counters[name] = Counter(name) + by;
    /// <summary>The different things met so far in a set such as "species", or null when there are none yet.</summary>
    public IReadOnlySet<string>? DistinctItems(string set) => _distinct.GetValueOrDefault(set);
    public bool HasMet(string set, string item) => _distinct.TryGetValue(set, out var s) && s.Contains(item);
    public int DistinctCount(string set) => _distinct.TryGetValue(set, out var s) ? s.Count : 0;
    public void AddDistinct(string set, string item)
    {
        if (!_distinct.TryGetValue(set, out var s)) _distinct[set] = s = new HashSet<string>();
        if (s.Add(item)) DistinctChanged.Add(set);
    }
    /// <summary>The element this life was born with, for races that have one. Kept among the sets of things met, so a saved life carries it.</summary>
    public string? Element => Race.Elements.Length == 0 ? null : _distinct.GetValueOrDefault(Rules.Counters.ElementSet)?.FirstOrDefault();
    /// <summary>How much harder than usual a blow with these tags hits this life.</summary>
    public double DamageTakenFrom(string[] tags)
    {
        if (Race.DamageTaken.Count == 0) return 1;
        var element = Element; var times = 1.0;
        foreach (var tag in tags)
        {
            if (Race.DamageTaken.TryGetValue(tag, out var by)) times *= by;
            if (element is null) continue;
            if (tag == element && Race.DamageTaken.TryGetValue(RaceElement.Own, out by)) times *= by;
            if (tag == Weave.OppositeOf(element) && Race.DamageTaken.TryGetValue(RaceElement.Opposite, out by)) times *= by;
        }
        return times;
    }
    public double LifetimeAffinityTotal => Lifetime.Values.Sum();
}

public sealed record StageReach(int Stage, double PlayMinutes, double ClockMinutes, int LifeLevel);

public static class LifeEngine
{
    public static LifeState Create(ContentSet c, RaceDef race, double clockMinutes, SoulRecord? soul = null)
    {
        var life = new LifeState { Content = c, Race = race, FormId = race.Id, ClockMinutes = clockMinutes, BornClockMinutes = clockMinutes };
        life.StageLog.Add(new StageReach(1, 0, clockMinutes, 1));
        if (soul is not null)
        {
            life.DepthMultiplier = Formulas.DepthMultiplier(c.Config.Spec.Soul, soul.Depth);
            foreach (var (tag, amount) in soul.AffinityMemory) { life.Current[tag] = amount; }
            foreach (var skillId in soul.PendingEchoes)
                if (c.Skills.ContainsKey(skillId) && !life.Skills.ContainsKey(skillId))
                    life.Skills[skillId] = new SkillState { Id = skillId, Echo = true, LastUsedMinute = clockMinutes };
            if (soul.PendingBirthright is { } kept) life.Birthright = new BirthrightState { Id = kept, Echo = true };
            if (race.LockedSkill.Id == "grudge" && soul.LastKiller is { } killer) life.AddDistinct(Counters.KillerSet, killer);
            if (soul.PendingTitle is { } title) { life.Titles.Add(title); life.ChosenTitle = title; }
        }
        Reputation.Begin(life, soul);
        var st = Derive(life);
        life.Hp = st.MaxHp; life.Motes = st.MaxMotes;
        return life;
    }

    // ---- environmental dangers (Numbers tab) --------------------------------

    /// <summary>A hazard strikes. If it caught the character unprepared it goes on hurting: see <see cref="PassHazardTime"/>.</summary>
    public static void HazardHits(LifeState l, double damageFraction, bool prepared)
    {
        l.Hp -= damageFraction * Derive(l).MaxHp;
        if (prepared || l.Content.Config.Spec.EnvironmentalDangers.UnpreparedRepeatMinutes <= 0) return;
        l.LingeringDamage = Math.Max(l.LingeringDamage, damageFraction); l.LingeringSeconds = 0;
    }

    /// <summary>The seconds after which a hazard that lingers hurts this life again.</summary>
    public static double HazardRepeats(LifeState l) => l.Content.Config.Spec.EnvironmentalDangers.UnpreparedRepeatMinutes * 60 * l.Powers.LingersLater;

    /// <summary>Play time passes with a hazard lingering: it takes the same share of max HP each time its interval is up. Stops as soon as HP runs out.</summary>
    public static void PassHazardTime(LifeState l, double seconds)
    {
        var interval = HazardRepeats(l);
        if (l.LingeringDamage <= 0 || interval <= 0) return;
        for (l.LingeringSeconds += seconds; l.LingeringSeconds >= interval && l.Hp > 0; l.LingeringSeconds -= interval)
            l.Hp -= l.LingeringDamage * Derive(l).MaxHp;
    }

    /// <summary>A town or Sanctuary ends a lingering hazard. Returns whether the character is free of one, and so can rest.</summary>
    public static bool TreatHazard(LifeState l, RegionDef region)
    {
        if (region.Shelter) l.LingeringDamage = 0;
        return l.LingeringDamage <= 0;
    }

    /// <summary>An ally brings a fallen character back, <paramref name="afterMinutes"/> from now: on part of their health, and Drift-touched for a while.</summary>
    public static void Revive(LifeState l, double afterMinutes = 0)
    {
        var rev = l.Content.Config.Assumed.Revival;
        l.DriftTouchedUntilMinute = l.ClockMinutes + afterMinutes + rev.DriftTouchedInGameDays * l.Content.Config.Spec.Time.InGameDayRealMinutes;
        l.Hp = Derive(l).MaxHp * rev.RevivedHpFraction;
        l.LingeringDamage = 0;
    }

    /// <summary>Be born with an element (Elemental, Wyrmling). Once, and only one the race has.</summary>
    public static void ChooseElement(LifeState l, string element)
    {
        if (l.Element is not null || !l.Race.Elements.Contains(element)) throw new ArgumentException($"a {l.Race.Id} can't be born with '{element}' now");
        l.AddDistinct(Counters.ElementSet, element);
    }

    public static bool IsDriftTouched(LifeState l) => l.ClockMinutes < l.DriftTouchedUntilMinute;

    // ---- derived stats ------------------------------------------------------

    public static Stats Derive(LifeState l)
    {
        var spec = l.Content.Config.Spec; var asm = l.Content.Config.Assumed;
        var lf = Formulas.LevelFactor(spec.Levels, l.LifeLevel);
        var fm = Formulas.FormMultiplier(spec, l.Stage);
        var spirit = l.Race.Kind == "spirit";
        double maxHp, core, resolve;
        if (spirit) { maxHp = spec.StartStats.SpiritResonance * fm * lf; core = double.PositiveInfinity; resolve = spec.StartStats.Average.Resolve * fm + (l.LifeLevel - 1.0) / spec.Levels.ResolveGainEveryLifeLevels; }
        else
        {
            var s = spec.StartStats.ForClass(l.Race.StartClass);
            maxHp = s.Hp * fm * lf;
            core = Formulas.CoreAt(spec.Levels, s.Core * fm, l.LifeLevel) * l.Race.CoreMultiplier;
            resolve = Formulas.ResolveAt(spec.Levels, s.Resolve * fm, l.LifeLevel);
        }
        maxHp *= 1 + Food.Adds(l, "health") + Imbuing.Adds(l, Imbuing.Health); if (l.Meal is not null) { core *= 1 + Food.Adds(l, "core"); }
        if (IsActive(l, "endurance")) maxHp *= 1 + asm.SkillEffects.EnduranceHpBonus;
        if (IsDriftTouched(l)) maxHp *= asm.Revival.DriftTouchedHpMultiplier;
        var armor = Imbuing.ArmorValue(l) * lf * fm * (1 + Math.Max(IsActive(l, "stone_skin") ? asm.SkillEffects.StoneSkinArmorBonus : 0, l.Powers.ArmorMore));
        // What its race and forms add. Only a life that is played has them: the simulator leaves them out.
        if (l.Played && l.Powers.Race is { Skills.Count: > 0 } body) { maxHp *= body.Health; core += body.MotesMore; resolve *= body.Resolve(default); armor *= body.Armor; }
        return new Stats(maxHp, core, resolve * (1 + l.Powers.ResolveMore), lf * fm, armor, lf, spirit);
    }

    public static double DormancyMinutes(LifeState l) => l.Content.Config.Spec.Time.SkillDormancyInGameDays * l.Content.Config.Spec.Time.InGameDayRealMinutes;

    /// <summary>Whether it knows how to parry. What Parry grew into does too.</summary>
    public static bool Parries(LifeState l) => l.Skills.ContainsKey("parry") || l.Skills.ContainsKey("perfect_parry");
    /// <summary>A passive is on if owned and used within the dormancy window.</summary>
    /// <remarks>What a skill did by itself goes on as long as the one it grew into is awake.</remarks>
    public static bool IsActive(LifeState l, string skillId) =>
        l.Skills.TryGetValue(skillId, out var s) ? l.ClockMinutes - s.LastUsedMinute <= DormancyMinutes(l) && !l.Growth.Asleep.Contains(skillId) : l.Growth.UsedUp.TryGetValue(skillId, out var used) && IsActive(l, used.Into);

    public static void Touch(LifeState l, string skillId) { if (l.Skills.TryGetValue(skillId, out var s)) { s.LastUsedMinute = l.ClockMinutes; l.Powers.Look(); } }

    // ---- time ---------------------------------------------------------------

    /// <summary>Move the world clock forward. Current affinity decays with a half-life of one in-game day (40 real minutes).</summary>
    public static void Advance(LifeState l, double minutes, bool playing)
    {
        if (minutes <= 0) return;
        var t = l.Content.Config.Spec.Time;
        var halfLife = t.CurrentAffinityHalfLifeInGameDays * t.InGameDayRealMinutes;
        var factor = Math.Pow(0.5, minutes / halfLife);
        l.Current.Decay(factor);
        l.ClockMinutes += minutes;
        if (!playing) return;
        l.PlayMinutes += minutes;
        CountTimeHere(l, minutes);
    }

    /// <summary>Played time in a kind of land, for the races with a deed that asks for it (Numbers tab, days in deeds: "alongside").</summary>
    private static void CountTimeHere(LifeState l, double minutes)
    {
        if (!l.Race.CountsTimeInPlaces || (l.Here?.Id == l.CurrentRegion ? l.Here : l.Content.Regions.GetValueOrDefault(l.CurrentRegion)) is not { } here) return;
        if (here.Terrain == "tundra") l.Bump(Counters.MinutesInTundra, minutes);
        if (l.Element is { } e && here.Aether.GetValueOrDefault(e, 1) > 1) l.Bump(Counters.MinutesInElement, minutes);
    }

    // ---- affinity -----------------------------------------------------------

    /// <summary>What one affinity event came to: its weight (base × risk × novelty × outcome) and the XP it grants.</summary>
    public readonly record struct EventResult(double Weight, double Xp);

    /// <summary>Log one affinity event. The weight feeds the three tallies once per tag; the XP is per event, not per tag, and the caller grants it.</summary>
    public static EventResult AddEvent(LifeState l, IEnumerable<string> tags, double baseWeight, double risk, string contextKey, double outcome, int tier, IEnumerable<string>? partly = null)
    {
        var race = l.Race; var cfg = l.Content.Config;
        l.ContextsSeen.TryGetValue(contextKey, out var seen);
        l.ContextsSeen[contextKey] = seen + 1;
        var novelty = Formulas.Novelty(seen) * (1 + race.NoveltyBonus);
        var weight = Formulas.EventWeight(baseWeight, risk, novelty, outcome) * race.AffinityGain;   // so a Dragonkin's XP from the event is lower too
        var gained = weight * l.DepthMultiplier;
        var element = l.Element;
        var whole = tags.Distinct().ToList(); var boosted = l.Vows.Boosting;   // affinity only, never experience
        foreach (var (tag, share) in whole.Select(t => (t, 1.0)).Concat((partly ?? []).Except(whole).Select(t => (t, l.Content.Magic.ParentShare))))
        {
            var w = (RaceElement.Covers(race.AffinityBonusTags, tag, element) ? gained * (1 + race.AffinityBonus) : gained) * share * (boosted ? l.Vows.Affinity(tag) : 1);
            l.Current[tag] = l.Current.GetValueOrDefault(tag) + w;
            l.Lifetime[tag] = l.Lifetime.GetValueOrDefault(tag) + w;
            l.Form[tag] = l.Form.GetValueOrDefault(tag) + w;
        }
        return new EventResult(weight, Formulas.EventXp(cfg.Spec.Affinity, cfg.Assumed.Xp, cfg.Assumed.Trials.SlowAffinityKeepsXp ? weight / race.AffinityGain : weight, tier));
    }

    /// <summary>The tags among the top N Form tallies (N = spec.affinity.branchTopN, 3), ties at the cut-off included. Empty before any affinity is earned in this form.</summary>
    public static IReadOnlySet<string> TopAffinities(LifeState l)
    {
        var n = Math.Max(1, l.Content.Config.Spec.Affinity.BranchTopN);
        if (l.TopAffinitiesCache is { } known && known.FormVersion == l.Form.Version && known.TopN == n) return known.Tags;
        var tags = FindTopAffinities(l, n);
        l.TopAffinitiesCache = (tags, l.Form.Version, n);
        return tags;
    }

    private static HashSet<string> FindTopAffinities(LifeState l, int n)
    {
        var pos = l.Form.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ToList();
        if (pos.Count == 0) return [];
        var cut = pos[Math.Min(n, pos.Count) - 1].Value;
        return pos.Where(kv => kv.Value >= cut - 1e-9).Select(kv => kv.Key).ToHashSet();
    }

    public static string? TopAffinity(LifeState l) => l.Form.Count == 0 ? null : l.Form.MaxBy(kv => kv.Value).Key;

    // ---- discoveries --------------------------------------------------------

    /// <summary>One more site of a region found: what every discovery counts toward, whoever finds it. Each site is found once per life, so revisits never add up.</summary>
    /// <param name="night">Whether it was found at night.</param>
    public static void CountDiscovery(LifeState l, RegionDef region, bool night = false)
    {
        var found = l.SitesFound.GetValueOrDefault(region.Id);
        l.SitesFound[region.Id] = found + 1;
        l.Bump(Counters.Discoveries);
        if (night) l.Bump(Counters.NightDiscoveries);
        if (found < region.Caves) l.Bump(Counters.CavesExplored);
        l.DeedBonus += l.Content.Config.Assumed.Essence.DeedBonuses.GetValueOrDefault("discoveryPer10") / 10.0;
    }

    // ---- absorbing plants, ores and objects ----------------------------------

    /// <summary>A Slime absorbs what it gathers: each new kind counts once, and every rare piece and every piece of ore or gem counts. A Clay Golem takes in metal: ASSUMED, each piece of ore counts as one. Other races gain nothing from this.</summary>
    public static void AbsorbMaterial(LifeState l, string kind, int tier, bool ore = false)
    {
        if (ore && l.Race.Id == "clay_golem") l.Bump(Counters.MetalAbsorbed);
        if (l.Race.Kind != "slime") return;
        l.AddDistinct("materials", kind);
        if (tier >= l.Content.Config.Assumed.World.RareMaterialMinTier) l.Bump(Counters.RareMaterials);
        if (ore) l.Bump(Counters.OreAbsorbs);
    }

    // ---- rules --------------------------------------------------------------

    public static bool Holds(LifeState l, Clause c, SkillDef? forSkill = null)
    {
        var less = l.OathRecord.Sworn.Count > 0 && forSkill is not null ? l.Vows.Share(forSkill.Id) : 1;   // an oath may ask for half the deed
        if (c.Affinity is { } tag)
        {
            var speed = forSkill is { Tier: "basic" } ? 1 - l.Race.BasicUnlockSpeedup : 1;
            if (c.CurrentGte is { } cg && l.Current.GetValueOrDefault(tag) + Lessons.MoreAffinity(l, forSkill, tag) < cg * speed * less) return false;
            if (c.LifetimeGte is { } lg && LifetimeOf(l, tag) < lg * less) return false;
        }
        if (c.Counter is { } ct && l.Counter(ct) + Lessons.More(l, forSkill, ct) < (c.Gte ?? 0) * less) return false;
        if (c.Distinct is { } ds && l.DistinctCount(ds) < (c.DistinctGte ?? 0) * less) return false;
        if (c.Owns is { } o && !Knows(l, o)) return false;
        if (c.Race is { } r && l.Race.Id != r) return false;
        if (c.TopAffinityAny is { } any && !TopAffinities(l).Overlaps(any)) return false;
        if (c.PacifismGte is { } p)
        {
            var spared = l.Counter(Counters.Spares); var total = spared + l.Counter(Counters.Kills);
            if (total <= 0 || spared / total < p) return false;
        }
        return c.AnyOf is not { } alternatives || AnyHolds(l, alternatives, forSkill);
    }

    /// <summary>Lifetime affinity for a tag, or for the element a word stands for: its own, or the strongest of the others the race knows.</summary>
    private static double LifetimeOf(LifeState l, string tag)
    {
        if (tag == RaceElement.Own) return l.Element is { } own ? l.Lifetime.GetValueOrDefault(own) : 0;
        if (tag != RaceElement.Another) return l.Lifetime.GetValueOrDefault(tag);
        var most = 0.0; var mine = l.Element;
        foreach (var e in l.Race.Elements) if (e != mine) most = Math.Max(most, l.Lifetime.GetValueOrDefault(e));
        return most;
    }

    // Plain loops here and in RuleHolds: a lambda would allocate on every call, and the server makes thousands a second.
    private static bool AnyHolds(LifeState l, List<Clause> alternatives, SkillDef? forSkill)
    {
        foreach (var a in alternatives) if (Holds(l, a, forSkill)) return true;
        return false;
    }

    public static bool RuleHolds(LifeState l, List<Clause>? rule, SkillDef? forSkill = null)
    {
        if (rule is null) return false;
        foreach (var c in rule) if (!Holds(l, c, forSkill)) return false;
        return true;
    }

    /// <summary>Grant every skill earned since the last check. Looks only at skills whose rule reads something that changed; the result is the same as scanning the whole catalog.</summary>
    public static List<string> CheckUnlocks(LifeState l) => l.Content.UnlockCheckForTests is { } check ? check(l) : l.OathRecord.Sworn.Count == 0 ? l.Unlocks.Check(l) : [.. l.Unlocks.Check(l), .. OfOaths(l)];

    /// <summary>The skills that a kept oath has opened. No rule of the catalog earns them.</summary>
    private static List<string> OfOaths(LifeState l)
    {
        var made = l.Vows.Opened().Where(id => l.Content.Skills.ContainsKey(id) && l.Content.GeneralSkills.ById.GetValueOrDefault(id)?.Oath is not null && !Knows(l, id)).ToList();
        foreach (var id in made) { l.Skills[id] = new SkillState { Id = id, LastUsedMinute = l.ClockMinutes }; l.SkillsUnlocked++; l.EarnedThisLife.Add(id); l.SoulSkills?.Learned(l, id); }
        return made;
    }

    // ---- mastery ------------------------------------------------------------

    /// <summary>Practice on somebody: worth less each time with the same skill on the same kind in the same region, as every other deed is (Numbers tab, "What counts as a context").</summary>
    public static void PracticeOn(LifeState l, string skillId, string kind, string region, double points)
    {
        var key = l.Content.Config.Assumed.Trials.MasteryForgetsRegion ? $"skill:{skillId}:{kind}" : Formulas.Context($"skill:{skillId}", kind, region);
        l.ContextsSeen.TryGetValue(key, out var seen); l.ContextsSeen[key] = seen + 1; Practice(l, skillId, points * Formulas.Novelty(seen));
    }

    public static void Practice(LifeState l, string skillId, double points)
    {
        if (!l.Skills.TryGetValue(skillId, out var s)) return;
        s.Points += points * l.DepthMultiplier * l.Vows.Mastery(skillId);
        s.Level = Formulas.MasteryLevel(l.Content.Config.Spec.Mastery, s.Points);
        s.LastUsedMinute = l.ClockMinutes; l.Powers.Look(); if (s.Level >= 7) l.Mastery7AtMinutes ??= l.PlayMinutes; if (s.Level >= 10) { l.Mastery10AtMinutes ??= l.PlayMinutes; if (l.Played) l.AddDistinct(FormDeeds.SkillsMastered, skillId); }
    }

    /// <summary>What some skills add to a rank. Of the techniques that a player built only the three best count, so that collecting many easy ones is no way up.</summary>
    internal static int Masteries(IEnumerable<SkillState> skills)
    {
        var sum = 0; int a = 0, b = 0, c = 0;
        foreach (var s in skills) if (!WillTechnique.IsBuilt(s.Id)) sum += s.Level; else if (s.Level > a) (a, b, c) = (s.Level, a, b); else if (s.Level > b) (b, c) = (s.Level, b); else if (s.Level > c) c = s.Level;
        return sum + a + b + c;
    }

    /// <summary>Total mastery of every owned skill in a system; feeds ranks.</summary>
    public static int RankPoints(LifeState l, string system) =>
        Masteries(l.Skills.Values.Where(s => l.Content.Skills[s.Id].System == system)) + l.Growth.UsedUp.Where(u => l.Content.Skills[u.Key].System == system).Sum(u => u.Value.Mastery);
    /// <summary>Whether a life has a skill, or one that it grew into. Whoever only asks whether something was learned asks this. Only a skill that is still held can be used.</summary>
    public static bool Knows(LifeState l, string id) => l.Skills.ContainsKey(id) || l.Growth.UsedUp.ContainsKey(id);

    public static int Rank(LifeState l, string system) => OfSoul(l, system, Formulas.Rank(l.Content.Config.Spec.Ranks, RankPoints(l, system)));
    /// <summary>What Twin Soul makes of a rank. A spirit has neither a Core nor Battle Will, so nothing opens for it.</summary>
    internal static int OfSoul(LifeState l, string system, int rank) => l.SoulSkills?.Rank(system, rank, l.Race.Kind != "spirit") ?? rank;

    /// <summary>At max mastery a skill evolves along the branch its usage log matches.</summary>
    public static List<string> EvolveSkills(LifeState l)
    {
        if (l.Played) return new SkillGrowth(l, l.Growth).Evolve();
        var made = new List<string>(); var trials = l.Content.Config.Assumed.Trials;
        foreach (var s in l.Skills.Values.ToList())
        {
            var def = l.Content.Skills[s.Id];
            if (def.Evolves.Count == 0 || s.Level < def.Evolves[0].AtMastery) continue;
            var total = s.UsesGroup + s.UsesSingle + s.UsesFleeing;
            if (total == 0) continue;
            double Share(string usage) => usage switch { "group" => s.UsesGroup, "single" => s.UsesSingle, "fleeing" => s.UsesFleeing, _ => 0 } / (double)total;
            if (def.Evolves.Where(e => l.CanLearn(e.To)).MaxBy(e => Share(e.Usage)) is not { } best) continue;   // a branch this world doesn't know is closed
            if (trials.GrowthNeedsRank && l.Content.Skills[best.To] is { System: "magic" or "will" or "astral" } next && Rank(l, next.System) < l.Content.Magic.RankForTier(next.Tier)) continue;
            if (trials.GrowthKeepsRank) l.Growth.UsedUp[s.Id] = new(s.Level, best.To);
            l.Skills.Remove(s.Id);
            l.Skills[best.To] = new SkillState { Id = best.To, LastUsedMinute = l.ClockMinutes };
            l.SkillsUnlocked++; l.EarnedThisLife.Add(best.To); l.SoulSkills?.Learned(l, best.To); made.Add(best.To); l.GrewAtMinutes ??= l.PlayMinutes;
        }
        return made;
    }

    // ---- XP, levels, evolution ---------------------------------------------

    public static int GainXp(LifeState l, double xp)
    {
        var lv = l.Content.Config.Spec.Levels;
        l.FormXp += xp; l.XpEarned += xp;
        var gained = 0;
        while (true)
        {
            if (l.LifeLevel >= Formulas.LifeLevelCap(lv) || (l.Stage >= 7 && l.FormLevel >= lv.ApexLevelCap)) { l.FormXp = 0; break; }
            var need = Formulas.XpToNextLevel(lv, l.FormLevel);
            if (l.FormXp + 1e-9 < need) break;   // tolerance for float drift when XP lands exactly on a level
            l.FormXp -= need; l.FormLevel++; l.LifeLevel++; gained++;
        }
        return gained;
    }

    public static bool AtGate(LifeState l) =>
        Formulas.GateToLeaveStage(l.Content.Config.Spec.Levels, l.Stage) is { } gate && l.FormLevel >= gate;

    public static List<FormDef> EvolutionCandidates(LifeState l)
    {
        if (!AtGate(l)) return [];
        return l.Race.Forms.Where(f => f.Stage == l.Stage + 1 && f.From.Contains(l.FormId) && RuleHolds(l, f.Rule)).ToList();
    }

    public static FormDef? Evolve(LifeState l, Func<List<FormDef>, FormDef>? choose = null)
    {
        var options = EvolutionCandidates(l);
        if (options.Count == 0) return null;
        var form = choose is null ? options[0] : choose(options);
        l.Stage = form.Stage; l.FormId = form.Id; l.FormLevel = 1; l.FormXp = 0; l.Form.Clear();
        l.Counters[Counters.FormKills] = 0;
        l.Evolutions++; l.RaceSkills++; l.FormsTaken.Add(form.Id); Reputation.Took(l, form.Id);
        l.DeedBonus += l.Content.Config.Assumed.Essence.DeedBonuses.GetValueOrDefault("evolution");
        l.StageLog.Add(new StageReach(form.Stage, l.PlayMinutes, l.ClockMinutes, l.LifeLevel));
        var st = Derive(l); l.Hp = st.MaxHp; l.LingeringDamage = 0; // evolving fully heals
        return form;
    }
}
