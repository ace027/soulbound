using System.Text.Json;

namespace Soulbound.Rules;

/// <summary>Typed view of data/config.json. `Spec` is from the design spec; `Assumed` is invented for the simulator.</summary>
public sealed class GameConfig
{
    public int SchemaVersion { get; set; }
    public SpecConfig Spec { get; set; } = new();
    public AssumedConfig Assumed { get; set; } = new();

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static GameConfig Load(string path) => Parse(File.ReadAllText(path));
    public static GameConfig Parse(string json) =>
        JsonSerializer.Deserialize<GameConfig>(json, JsonOptions) ?? throw new InvalidDataException("config.json is empty");
}

// ---------------------------------------------------------------- spec

public sealed class SpecConfig
{
    public TimeConfig Time { get; set; } = new();
    public LevelsConfig Levels { get; set; } = new();
    public StartStatsConfig StartStats { get; set; } = new();
    public double[] FormMultipliers { get; set; } = [];
    public AffinityConfig Affinity { get; set; } = new();
    public MasteryConfig Mastery { get; set; } = new();
    public RanksConfig Ranks { get; set; } = new();
    public CombatSpec Combat { get; set; } = new();
    public ManaConfig Mana { get; set; } = new();
    public WillConfig Will { get; set; } = new();
    public SpiritConfig Spirit { get; set; } = new();
    public PowerBudgetsConfig PowerBudgets { get; set; } = new();
    public SoulConfig Soul { get; set; } = new();
    public EnvironmentalDangersConfig EnvironmentalDangers { get; set; } = new();
    public HazardsSpec Hazards { get; set; } = new();
    public MovingSpec Moving { get; set; } = new();
    public CriticalSpec Critical { get; set; } = new();
    public StealthSpec Stealth { get; set; } = new();
    public TamingSpec Taming { get; set; } = new();
    public TrapSpec Traps { get; set; } = new();
    public LeylineSpec Leylines { get; set; } = new();
    public BoatSpec Boats { get; set; } = new();
    public SparingSpec Sparing { get; set; } = new();
    public DefeatConditionConfig DefeatCondition { get; set; } = new();
    public Dictionary<string, double> RarityDrawWeights { get; set; } = new();
    public EconomySpec Economy { get; set; } = new();
    public ItemsSpec Items { get; set; } = new();
    public StatusSpec Status { get; set; } = new();
    public HealingSpec Healing { get; set; } = new();
    public CraftingSpec Crafting { get; set; } = new();
    public GatheringSpec Gathering { get; set; } = new();
    public FoodSpec Food { get; set; } = new();
    public KarmaSpec Karma { get; set; } = new();
    public PvpSpec Pvp { get; set; } = new();
    public BirthrightsSpec Birthrights { get; set; } = new();
}

public sealed class TimeConfig
{
    public double InGameDayRealMinutes { get; set; }
    public double TurningRealDays { get; set; }
    public double RevivalWindowRealMinutes { get; set; }
    public double FledglingProtectionInGameDays { get; set; }
    public double CurrentAffinityHalfLifeInGameDays { get; set; }
    public double SkillDormancyInGameDays { get; set; }
    public double RegionCrossingRealMinutes { get; set; }
}

public sealed class LevelsConfig
{
    public double XpBase { get; set; }
    public double XpExponent { get; set; }
    public int[] StageGates { get; set; } = [];
    public int ApexLevelCap { get; set; }
    public double StatGrowthPerLifeLevel { get; set; }
    public double CoreGainPerLifeLevel { get; set; }
    public int ResolveGainEveryLifeLevels { get; set; }
}

public sealed class StartStat { public double Hp { get; set; } public double Core { get; set; } public double Resolve { get; set; } }

public sealed class StartStatsConfig
{
    public StartStat Fragile { get; set; } = new();
    public StartStat Weakest { get; set; } = new();
    public StartStat Weak { get; set; } = new();
    public StartStat Average { get; set; } = new();
    public StartStat Strong { get; set; } = new();
    public double SpiritResonance { get; set; }

    public StartStat ForClass(string startClass) => startClass switch
    {
        "fragile" => Fragile, "weakest" => Weakest, "weak" => Weak, "average" => Average, "strong" => Strong,
        _ => throw new ArgumentException($"unknown start class '{startClass}'"),
    };
}

public sealed class RiskConfig
{
    public double LowHpThreshold { get; set; }
    public double LowHpMultiplier { get; set; }
    public double PerExtraFoe { get; set; }
    public double PerLevelAboveYou { get; set; }
    /// <summary>Numbers tab, "Tier for peaceful actions": +this per tier the region's danger is above your stage.</summary>
    public double PerTierRegionAboveStage { get; set; }
    public double Cap { get; set; }
}

public sealed class OutcomeConfig { public double Success { get; set; } public double NarrowEscape { get; set; } public double Failure { get; set; } }

public sealed class AffinityConfig
{
    public Dictionary<string, double> Base { get; set; } = new();
    public RiskConfig Risk { get; set; } = new();
    public OutcomeConfig Outcome { get; set; } = new();
    public double BasicUnlockThreshold { get; set; }
    public double UniqueLifetimeThreshold { get; set; }
    /// <summary>Numbers tab, "Experience from every playstyle": XP multiplier for tiers 1 to 5.</summary>
    public double[] TierXpMultipliers { get; set; } = [1, 2, 4, 8, 16];
    /// <summary>Numbers tab, "Matching a branch": a branch condition on an affinity holds when it is among this many top Form affinities.</summary>
    public int BranchTopN { get; set; } = 3;
    /// <summary>Numbers tab, "Tier for peaceful actions": a peaceful action takes the tier of the recipe, node or ally. False goes back to the region's tier (for testing the rule on its own).</summary>
    public bool PeacefulTierByWork { get; set; } = true;
}

public sealed class MasteryConfig
{
    public double[] CumulativePointsForLevel2To10 { get; set; } = [];
    /// <summary>What a passive skill or a resistance learns from each in-game day of play in which it did something, beside its uses. Only in the played game.</summary>
    public double PassivePerDay { get; set; }
}
public sealed class RanksConfig { public double[] PointsForRank1To5 { get; set; } = []; }

public sealed class CombatSpec
{
    public double DamagePowerMultiplier { get; set; }
    public double MitigationLevelFactorScale { get; set; }
    public double MitigationCap { get; set; }
    public Dictionary<string, double[]> TtkTargetsSeconds { get; set; } = new();
    public Dictionary<string, int> TtkPartySize { get; set; } = new();
}

public sealed class ManaConfig { public double[] WeaveCostMotes { get; set; } = []; public double FlowMotesPerSecond { get; set; } }

public sealed class WillConfig
{
    public double MeterAtResolve100 { get; set; }
    public double Hit { get; set; }
    public double PerfectParryOrDodge { get; set; }
    public double DamagePerFivePercentMaxHp { get; set; }
    public double ExtraFoePerSecond { get; set; }
    public double ExtraFoeCap { get; set; }
    public double LowHpThreshold { get; set; }
    public double LowHpMultiplier { get; set; }
    public double OutOfCombatDrainPerSecond { get; set; }
    public double OutOfCombatDrainDelaySeconds { get; set; }
    public double TechniqueCostBase { get; set; }
    public double TechniqueCostPerPower { get; set; }
}

public sealed class SpiritBand { public double Min { get; set; } public double Max { get; set; } public double PhysicalTaken { get; set; } public double PhysicalDealt { get; set; } }

public sealed class SpiritConfig
{
    public double DrainAt30Percent { get; set; }
    public double DrainAt100Percent { get; set; }
    public double DrainStartsAbovePercent { get; set; }
    public double ApproachRatePerSecond { get; set; }
    public double SunDrainPerSecond { get; set; }
    public Dictionary<string, SpiritBand> Bands { get; set; } = new();
}

public sealed class PowerBudgetsConfig
{
    public double Title { get; set; }
    public double Basic { get; set; }
    public double Advanced { get; set; }
    public double Unique { get; set; }
    public double Mythic { get; set; }
    public double Unison { get; set; }
    public Dictionary<string, double> PassiveBonusCap { get; set; } = new();

    public double ForTier(string tier) => tier switch
    {
        "title" => Title, "basic" => Basic, "advanced" => Advanced, "unique" => Unique, "mythic" => Mythic, "unison" => Unison,
        "soul" => 0,
        _ => throw new ArgumentException($"unknown tier '{tier}'"),
    };
}

public sealed class ImprintCosts
{
    public double AffinityMemory { get; set; }
    public double TitleInheritance { get; set; }
    public double SkillEcho { get; set; }
    public double RaceInfluence { get; set; }
    public double SoulDepthBase { get; set; }
}

public sealed class SoulConfig
{
    public double EssencePerLifeLevel { get; set; }
    public double LifetimeAffinityDivisor { get; set; }
    public ImprintCosts ImprintCosts { get; set; } = new();
    public double DepthGainPerPoint { get; set; }
    public int DepthMax { get; set; }
    public double AttunementCapPerAspect { get; set; }
    public double FactionLegacyCap { get; set; }
}

// ---------------------------------------------------------------- assumed

public sealed class AssumedConfig
{
    public CombatAssumed Combat { get; set; } = new();
    public LiveCombatAssumed LiveCombat { get; set; } = new();
    public LiveTechniquesAssumed LiveTechniques { get; set; } = new();
    public SliceAssumed Slice { get; set; } = new();
    public FormDeedValues FormDeeds { get; set; } = new();
    public SoulLightAssumed SoulLight { get; set; } = new();
    public BirthrightsAssumed Birthrights { get; set; } = new();
    public LiveWorldAssumed LiveWorld { get; set; } = new();
    public LiveCreaturesAssumed LiveCreatures { get; set; } = new();
    public SensesAssumed Senses { get; set; } = new();
    public WaysAssumed Ways { get; set; } = new();
    public PeopleAssumed People { get; set; } = new();
    public CastingAssumed Casting { get; set; } = new();
    public LiveDangersAssumed LiveDangers { get; set; } = new();
    public XpAssumed Xp { get; set; } = new();
    public PacingAssumed Pacing { get; set; } = new();
    public HazardAssumed Hazard { get; set; } = new();
    public PartyAssumed Party { get; set; } = new();
    public TrialsAssumed Trials { get; set; } = new();
    public RevivalAssumed Revival { get; set; } = new();
    public EssenceAssumed Essence { get; set; } = new();
    public BotsAssumed Bots { get; set; } = new();
    public SkillEffectsAssumed SkillEffects { get; set; } = new();
    public WorldAssumed World { get; set; } = new();
    public SharedWorldAssumed SharedWorld { get; set; } = new();
}

public sealed class CreatureTierStats { public double Hp { get; set; } public double Power { get; set; } public double Armor { get; set; } public double Xp { get; set; } }
public sealed class MoteCostFormula { public double Base { get; set; } public double PerPower { get; set; } }

public sealed class CombatAssumed
{
    public double PlayerAttackIntervalSeconds { get; set; }
    public double CreatureAttackIntervalSeconds { get; set; }
    public double BasicAttackPower { get; set; }
    public double DamageVariance { get; set; }
    public double MaxFightSeconds { get; set; }
    public double FleeSuccessChance { get; set; }
    public bool MitigationUsesDefenderLevelFactor { get; set; } = true;
    public Dictionary<string, double> PlayerBaseArmorByKind { get; set; } = new();
    public MoteCostFormula MoteCostFormula { get; set; } = new();
    public Dictionary<string, CreatureTierStats> CreatureTiers { get; set; } = new();
    public int[] PackSizeBySwarm { get; set; } = [1, 1];
    public double FireWeaknessMultiplier { get; set; } = 2;
    public double BlockChance { get; set; }
    public double ParryBlockChance { get; set; }
    public double FearDamageMultiplier { get; set; } = 1;
    public int AmbushFreeAttacks { get; set; }
    public double SpiritFightManifestationPercent { get; set; } = 45;
    public double FleeAttemptIntervalSeconds { get; set; } = 3;
    public double FleeingUsageHpFraction { get; set; } = 0.35;
    public double PredictionBestPowerWeight { get; set; } = 0.5;
}

/// <summary>Timing for fights played by hand. The simulator does not read it.</summary>
/// <summary>The land's dangers in the client.</summary>
public sealed class LiveDangersAssumed
{
    /// <summary>How far the marked spot of a sudden hazard reaches from its middle.</summary>
    public double SpotMeters { get; set; }
}

public sealed class HeavyAttackAssumed
{
    /// <summary>How long the blow takes once it is let go, and at which share of that it lands.</summary>
    public double Seconds { get; set; } = 1;
    public double LandsAt { get; set; }
    /// <summary>How long a full charge takes before that.</summary>
    public double ChargeSeconds { get; set; } = 1;
    /// <summary>Its power without a charge and with a full one, in full attacks. It grows evenly in between.</summary>
    public double Power { get; set; } = 1;
    public double ChargedPower { get; set; } = 1;
    /// <summary>What it costs, paid when it is let go.</summary>
    public double Stamina { get; set; }
}

public sealed class LiveCombatAssumed
{
    /// <summary>Length of each swing in the basic attack chain.</summary>
    public double[] SwingSeconds { get; set; } = [1];
    public double ChainResetSeconds { get; set; }
    /// <summary>The heavy attack every weapon has. Times are a sword's; other weapons stretch them as they do their swings.</summary>
    public HeavyAttackAssumed Heavy { get; set; } = new();
    /// <summary>How far a hand with a sword reaches, and from how far a strike can be begun. The player's body has the same.</summary>
    public double SwingMeters { get; set; }
    public double StrikeFromMeters { get; set; }
    /// <summary>A projection leaves the hand after this share of the move, and takes in a body this far beside its edge.</summary>
    public double WaveLeavesAt { get; set; }
    public double WaveSlack { get; set; }
    /// <summary>How much farther than a swing a foe may have moved for the later hits of a flurry to land.</summary>
    public double LaterHitSlack { get; set; }
    /// <summary>How soon after one another the arrows of a skill leave the bow.</summary>
    public double ArrowsApartSeconds { get; set; }
    /// <summary>A thing thrown by hand, without a skill: how long the throw takes, how soon there can be another, how far it goes and what it does. And how fast whatever is thrown flies.</summary>
    public double TossSeconds { get; set; }
    public double TossAgainSeconds { get; set; }
    public double TossMeters { get; set; }
    public double TossPower { get; set; }
    public double ThrownMetersPerSecond { get; set; }
    /// <summary>For so long the same foe can't be taunted again. And how soon after the player's blow a foe has to come for them to have been drawn off an ally.</summary>
    public double TauntAgainSeconds { get; set; }
    public double DrawnOffSeconds { get; set; }
    /// <summary>For so long a foe that was shot from farther off than it hunts tries to get there.</summary>
    public double FarShotSeconds { get; set; }
    /// <summary>Share of a blow that gets through a raised guard that was not timed.</summary>
    public double GuardDamageTaken { get; set; } = 1;
    public double PerfectGuardSeconds { get; set; }
    public double PerfectGuardSecondsWithParry { get; set; }
    /// <summary>A guard raised again sooner than this after it was lowered still softens blows, but can't be a timed one.</summary>
    public double GuardResetSeconds { get; set; }
    public double DodgeSeconds { get; set; }
    public double PerfectDodgeSeconds { get; set; }
    public double DodgeCooldownSeconds { get; set; }
    public double StaggerSeconds { get; set; }
    /// <summary>A fight with creatures still standing ends after this long without a blow.</summary>
    public double LeaveFightSeconds { get; set; }
    /// <summary>How long nothing can harm a foe that has just given up. The blow that made it give up is often one of a chain.</summary>
    public double GiveUpGraceSeconds { get; set; }
    /// <summary>How fast Will fills for a while after being revived.</summary>
    public double DriftTouchedWillMultiplier { get; set; } = 1;
    /// <summary>Battle Cry: how long it takes, how far it carries, how long it lasts, and what it does to the damage foes deal and the player deals.</summary>
    public double BattleCrySeconds { get; set; }
    public double BattleCryMeters { get; set; }
    public double LightFlareMeters { get; set; }
    public double BattleCryLastsSeconds { get; set; }
    public double BattleCryFoeDamage { get; set; } = 1;
    public double BattleCryOwnDamage { get; set; } = 1;
    /// <summary>Spells: how long a known one and one woven by hand take to leave the hand, how far a bolt flies and how fast, and how far a push carries.</summary>
    public double CastSeconds { get; set; }
    public double HandWovenCastSeconds { get; set; }
    /// <summary>How far a piece of a trail reaches from its middle, and how far apart the pieces lie.</summary>
    public double TrailMeters { get; set; }
    public double BoltMeters { get; set; }
    public double BoltMetersPerSecond { get; set; } = 1;
    /// <summary>How fast an arrow flies. How far is up to the bow.</summary>
    public double ArrowMetersPerSecond { get; set; } = 1;
    public double PushMeters { get; set; }
}

/// <summary>The numbers of the melee and defense skills only the played game has, by skill and name. The simulator reads none of this. A yes or no is 1 or 0.</summary>
public sealed class LiveTechniquesAssumed { public Dictionary<string, Dictionary<string, double>> Skills { get; set; } = new(); }

/// <summary>Choices for the vertical slice only. The simulator reads none of this.</summary>
public sealed class SliceAssumed
{
    /// <summary>The races a rebirth can draw. Any without rules data yet are skipped.</summary>
    public string[] Races { get; set; } = [];
    /// <summary>How many of a life's strongest affinities can be kept as memories.</summary>
    public int AffinityMemoryChoices { get; set; }
    /// <summary>How big each race's body is. A race that isn't listed is as big as the Human.</summary>
    public Dictionary<string, BodySize> Bodies { get; set; } = new();
    /// <summary>Hunt Frenzy: how much faster a Wildblood moves after a kill, and for how long.</summary>
    public double HuntFrenzySpeed { get; set; } = 1;
    public double HuntFrenzySeconds { get; set; }
    /// <summary>What a life can do here, so the evolution page can say which branches are out of reach.</summary>
    public SliceDeeds Deeds { get; set; } = new();
    public BodySize BodyOf(RaceDef race) => Bodies.GetValueOrDefault(race.Id) ?? new BodySize();
}

/// <summary>What the words in the conditions of the playable races' forms mean. See <see cref="FormDeeds"/>.</summary>
public sealed class FormDeedValues
{
    /// <summary>For how long after a strike from hiding a foe that hasn't struck back dies as the victim of an assassin, and how many of its group must be awake how near for it to have been guarded.</summary>
    public double AssassinationSeconds { get; set; }
    public double GuardMeters { get; set; }
    public int Guards { get; set; }
    /// <summary>What doesn't belong in a forest: kinds, families and tags.</summary>
    public string[] ThreatKinds { get; set; } = [];
    public string[] ThreatFamilies { get; set; } = [];
    public string[] ThreatTags { get; set; } = [];
    /// <summary>The kinds of foes that carry gear.</summary>
    public string[] Geared { get; set; } = [];
    /// <summary>To hold a gate alone: how far from it one may go, and how much of the harm to the Champion must be one's own.</summary>
    public double GateMeters { get; set; }
    public double GateShare { get; set; }
    /// <summary>How many lives a saved town counts at most, and below which share of their health somebody must be for a bandage to save them.</summary>
    public int LivesOfATown { get; set; }
    public double HealedBelow { get; set; }
    /// <summary>How much of a night must be spent under a sky without rain.</summary>
    public double StarryShare { get; set; }
}

/// <summary>The affinities a deed here can feed, the counters something here raises, and how many different things of a set there are to meet.</summary>
public sealed class SliceDeeds
{
    public string[] Affinities { get; set; } = [];
    public string[] Counters { get; set; } = [];
    public Dictionary<string, int> Distinct { get; set; } = new();
}

/// <summary>The color of a soul's light. Looks only, and all test values: nothing a soul can do reads any of this, and neither does the simulator.</summary>
public sealed class SoulLightAssumed
{
    /// <summary>The ways of playing, each with the tags that speak for it. "combat" is left out, because every fight feeds it, also one won with magic.</summary>
    public Dictionary<string, string[]> Ways { get; set; } = new();
    /// <summary>The most one life can move the light of a soul that is already full.</summary>
    public double MostPerLife { get; set; }
    /// <summary>How much the strongest way stands out: the power its lead is raised to. At 3, a second way four fifths as strong makes up a third of the color.</summary>
    public double Sharpness { get; set; } = 1;
    /// <summary>The affinity at which a life has moved the light half as far as it can.</summary>
    public double Softening { get; set; } = 1;
}

/// <summary>Height and breadth against the Human. Looks only: every race moves as fast and reaches as far.</summary>
public sealed class BodySize { public double Tall { get; set; } = 1; public double Wide { get; set; } = 1; }

/// <summary>Birthrights tab: how one is dealt.</summary>
public sealed class BirthrightsSpec
{
    public int Options { get; set; } = 3;
    public Dictionary<string, double> RarityOdds { get; set; } = new();
    /// <summary>How much more a birthright never held in any life weighs, and one in a group that a new soul's answer points to.</summary>
    public double UnknownMultiplier { get; set; } = 1;
    public double AnswerMultiplier { get; set; } = 1;
    public string[] RacesThatRollTwice { get; set; } = [];
}

/// <summary>What the Birthrights tab leaves open. The simulator reads none of this.</summary>
public sealed class BirthrightsAssumed
{
    /// <summary>How much more a birthright weighs for each thing about the last life that draws it.</summary>
    public double DrawnByMultiplier { get; set; } = 1;
    /// <summary>How many of the strongest current affinities can draw one.</summary>
    public int TopAffinities { get; set; } = 3;
    public double EchoCost { get; set; }
    public double ReadTheBladeGuardSeconds { get; set; }
    public double MomentumPerStack { get; set; }
    public Dictionary<string, double> CooldownSeconds { get; set; } = new();
}

/// <summary>Creatures and the dungeon in the played world. The simulator reads none of this.</summary>
public sealed class LiveCreaturesAssumed
{
    /// <summary>Manifestation a spirit creature rests at while it drifts, and rises to before it strikes.</summary>
    public double SpiritDriftPercent { get; set; } = 100;
    public double SpiritStrikePercent { get; set; } = 100;
    /// <summary>The grade of the dungeon's core. It decides what its chest holds and what the core leaves: see spec.items.dungeonLoot.</summary>
    public string CoreGrade { get; set; } = "shard";
    /// <summary>The level of the foes in each room of the dungeon, in the order of its rooms, and of the guardian at its core.</summary>
    public int[] RoomLevels { get; set; } = [];
    public int GuardianLevel { get; set; } = 1;
    /// <summary>A creature this many levels above the player gives a warning that it is too strong.</summary>
    public int TooStrongLevels { get; set; } = 8;
    /// <summary>Which of the finishing blows that would stagger it really does so to a bruiser of this tier: every second, or every third. Tiers that aren't here stagger every time.</summary>
    public Dictionary<string, int> BruiserStaggersEvery { get; set; } = new();
    /// <summary>How much harder a creature hits in a played fight than its tier says, by its id. Tiers were set for simulated fights, where every blow lands.</summary>
    public Dictionary<string, double> BlowPower { get; set; } = new();
    /// <summary>The status effect some creatures' blows leave behind, by their id. The spec says that controllers slow, but not how much.</summary>
    public Dictionary<string, CreatureInflicts> Inflicts { get; set; } = new();
    /// <summary>Creatures of which a blow with a weapon or the body is only partly of their own nature. The total stays the same.</summary>
    public Dictionary<string, PlainBlows> PlainBlows { get; set; } = new();
    /// <summary>How many levels below the player a foe may be so that being hurt by it still teaches the body something.</summary>
    public int TeachesDownTo { get; set; }
}

/// <summary>Time of day and weather in the played world. The simulator reads none of this.</summary>
public sealed class LiveWorldAssumed
{
    public double DayMinutes { get; set; } = 40;
    public double StartHour { get; set; }
    /// <summary>How long one kind of weather holds, and how long the sky takes to turn into the next.</summary>
    public double WeatherSeconds { get; set; } = 1;
    public double WeatherChangeSeconds { get; set; } = 1;
    public Dictionary<string, double> WeatherWeights { get; set; } = [];
}

public sealed class SkillEffectsAssumed
{
    public double StoneSkinArmorBonus { get; set; }
    public double EnduranceHpBonus { get; set; }
    public double FireResistanceReduction { get; set; }
    public double ColdResistanceReduction { get; set; }
    public double PainToleranceReduction { get; set; }
    public double DevourerHealFraction { get; set; }
    public double DevourerSkillChance { get; set; }
    public double ScentTrackingSeekMultiplier { get; set; } = 1;
    public double MasteryPointsPerUse { get; set; }
    public double AbsorbHealFraction { get; set; }
}

public sealed class WorldAssumed
{
    public int DiscoverySitesPerRegion { get; set; }
    public TownAssumed Towns { get; set; } = new();
    public int CreatureLevelBandWidth { get; set; } = 5;
    public double TrailChance { get; set; }
    public double UnvisitedTravelChance { get; set; }
    public double SneakChance { get; set; }
    /// <summary>A plant, ore or object from a node of this tier or higher counts as rare.</summary>
    public int RareMaterialMinTier { get; set; } = 3;
    /// <summary>One resource node in this many holds ore or gems; the rest are plants and objects.</summary>
    public int OreEveryNthResource { get; set; } = 3;
}

public sealed class TownAssumed { public double DefendChancePerPackFightInTown { get; set; } public int[] PeopleProtectedPerDefense { get; set; } = [1, 1]; }

public sealed class XpAssumed
{
    public double PerEnemyLevel { get; set; }
    /// <summary>The ×10 in XP = event weight × 10 × tier multiplier. The spec calls it a starting guess, so it lives under assumed.</summary>
    public double AffinityEventXpFactor { get; set; } = 10;
    /// <summary>No recipes exist yet, so a craft takes its tier from the region it was made in.</summary>
    public string CraftTierProxy { get; set; } = "regionDangerTier";
}

public sealed class PacingAssumed
{
    public double SeekSecondsBetweenEncounters { get; set; }
    public double RestHpRegenPerSecond { get; set; }
    public double ExploreSecondsPerDiscovery { get; set; }
    public double MeditationSeconds { get; set; }
    public double CraftSeconds { get; set; }
    public double HelpSeconds { get; set; }
    public double RestUntilHpFraction { get; set; }
}

public sealed class HazardAssumed { public string[] OutdoorActions { get; set; } = []; public double PreparedChance { get; set; } /* ASSUMED: the land of the design whose hazards each region of the simulator has. */ public Dictionary<string, string[]> Lands { get; set; } = new(); }

/// <summary>Numbers tab, 'Defeat' in conditions.</summary>
public sealed class DefeatConditionConfig { public int MaxPartySize { get; set; } = 3; public double MinDamageShare { get; set; } = 0.2; }

public sealed class PartyAssumed { public string[] GroupUpTiers { get; set; } = []; public double AllyDamageRatio { get; set; } = 0.8; public double FormationSeconds { get; set; } }

/// <summary>Numbers tab, Environmental dangers. Index 0-4 is region danger tier 1-5.</summary>
public sealed class EnvironmentalDangersConfig
{
    public double[] ChancePerHourOutdoors { get; set; } = [];
    public double[] DamageFractionOfMaxHp { get; set; } = [];
    public double PreparationChanceMultiplier { get; set; } = 0.5;
    /// <summary>Minutes of play between repeats of the damage of a hazard that caught the character unprepared. 0 = a hazard hits once.</summary>
    public double UnpreparedRepeatMinutes { get; set; }
}

public sealed class RevivalAssumed
{
    public double AllyRevivalChance { get; set; }
    public double[] HelpArrivesWithinMinutes { get; set; } = [5, 50];
    public double LetGoImmediatelyChance { get; set; }
    public double DriftTouchedHpMultiplier { get; set; }
    public double DriftTouchedInGameDays { get; set; }
    public double RevivedHpFraction { get; set; } = 0.5;
}

public sealed class EssenceAssumed
{
    public Dictionary<string, double> DeedBonuses { get; set; } = new();
    public string[] SpendPolicy { get; set; } = [];
    public bool UnspentEssenceCarriesOver { get; set; } = true;
    public double AffinityMemoryAmount { get; set; }
    public Dictionary<string, string> DeathImprints { get; set; } = new();
}

public sealed class PersonalityConfig
{
    public int TargetLevelOffset { get; set; }
    public double MinHpFractionAfterFight { get; set; }
    public double FleeBelowHp { get; set; }
    public double ExploreWeight { get; set; }
    public double MeditateWeight { get; set; }
    public double SpareChance { get; set; }
    public double RestBelowHp { get; set; }
    public double TravelChance { get; set; }
    public double CraftWeight { get; set; }
    public double VarietyPreference { get; set; }
    public double HazardFleeChance { get; set; }
    public double TierPreference { get; set; }
    public double TendWeight { get; init; }
    public double BrewWeight { get; init; }
    public double GatherWeight { get; init; }
    public double TameWeight { get; init; }
    public double PerformWeight { get; init; }
    public double ScoutWeight { get; init; }
    public double HealWeight { get; set; }
    public double PersuadeWeight { get; set; }
    public double TradeWeight { get; set; }
    public bool NeverHunts { get; set; }
    /// <summary>Chance per step that the bot does something its current goal needs instead of its usual mix.</summary>
    public double SteeringStrength { get; set; }
    /// <summary>ASSUMED, used by Peaceful bots: chance that a steered step is spent moving on to somewhere with fresh contexts instead.</summary>
    public double RoamWhenSteered { get; set; }
    /// <summary>ASSUMED risk appetite: chance per hunt of taking a foe above the bot's level (and, for peaceful work, a harder region or recipe).</summary>
    public double RiskAppetite { get; set; }
    /// <summary>ASSUMED: how many levels above itself an appetite fight can go.</summary>
    public int LevelsAboveMax { get; set; } = 1;
    /// <summary>ASSUMED: chance that a retreat check is skipped, so bots never retreat perfectly.</summary>
    public double RetreatMistakeChance { get; set; }
    /// <summary>How much this personality likes each kind of action; weighs the choice of target branch.</summary>
    public Dictionary<string, double> BranchAffinity { get; set; } = new();
}

/// <summary>Rules under test, all off in the shipped config. None is part of the design; each exists so a batch can measure it before the designer decides.</summary>
public sealed class TrialsAssumed
{
    /// <summary>Persuading, sparing and meditating also take the tier of what is worked on and the +0.5 risk per region tier above your stage.</summary>
    public bool WorkTierCoversWords { get; set; }
    /// <summary>Share of environmental hazards that bring a character down whatever their HP.</summary>
    public double LethalHazardShare { get; set; }
    /// <summary>Share of the sudden hazards that bots step out of. Half of all hazards are sudden.</summary>
    public double SuddenHazardsDodged { get; set; }
    /// <summary>The lowest region danger tier where <see cref="LethalHazardShare"/> applies.</summary>
    public int LethalHazardMinTier { get; set; } = 1;
    /// <summary>Chance that a bot that is hurt enough to rest presses on instead, for <see cref="PressOnMinutes"/> of play. The rules stay as written; only the bot's caution changes.</summary>
    public double PressOnChance { get; set; }
    public double PressOnMinutes { get; set; }
    /// <summary>A race that gains affinity slower (Dragonkin) still gets the full XP of each affinity event.</summary>
    public bool SlowAffinityKeepsXp { get; set; }
    /// <summary>Minutes until an elite wild creature stands in its place again after a bot beat or spared it. 0: the next one is always a short search away. ASSUMED with it: a hunting ground holds one of each strong kind for each bot.</summary>
    public double EliteReturnMinutes { get; set; }
    /// <summary>The same for champions, and for anything stronger.</summary>
    public double ChampionReturnMinutes { get; set; }
    /// <summary>The old fault, for the "before" side of run 36: a spirit's spells cost it nothing.</summary>
    public bool SpiritsCastFree { get; set; }
    /// <summary>Beasts build Will faster and Dragonkin more slowly (Drive, in will.json). On since run 40.</summary>
    public bool DriveOfRaces { get; set; }
    /// <summary>A skill of magic, Will or the astral only grows into one whose tier its rank allows, as in the played game.</summary>
    public bool GrowthNeedsRank { get; set; }
    /// <summary>A skill that grew into another keeps counting for its rank and can't be earned again, as in the played game.</summary>
    public bool GrowthKeepsRank { get; set; }
    /// <summary>The old fault, for the "before" side of run 39: the region didn't count for how new a use of a skill is.</summary>
    public bool MasteryForgetsRegion { get; set; }
    /// <summary>The simulator without the Anchor, for the "before" side of run 37: a spirit without Resonance is dead, or an ally revives it.</summary>
    public bool SpiritsHaveNoAnchor { get; set; }
}

public sealed class BotsAssumed
{
    public Dictionary<string, double> MixRenormalizedPercent { get; set; } = new();
    public Dictionary<string, double> Schedules { get; set; } = new();
    public Dictionary<string, Dictionary<string, double>> ScheduleByPersonality { get; set; } = new();
    public Dictionary<string, PersonalityConfig> Personalities { get; set; } = new();
    public double RangedOpenerChance { get; set; }
    /// <summary>How often a bot lets a foe go that has given up, for a trial. Null, as in the data, means as often as its personality likes to spare.</summary>
    public double? LetsGoChance { get; set; }
    /// <summary>ASSUMED: a risk-appetite fight is accepted when the predicted HP left is at least this fraction (capped at the personality's usual floor).</summary>
    public double StretchMinHpFraction { get; set; } = 0.1;
    /// <summary>ASSUMED: a bot picks a harder-tier neighbour when travelling with chance riskAppetite x this.</summary>
    public double TravelHarderFactor { get; set; } = 0.5;
    /// <summary>World tab, "Passing into the Drift": a bot ends its life at a shrine once it has played this many hours since its last evolution. ASSUMED range [least, most], drawn for each life; [0, 0] = bots never pass.</summary>
    public double[] PassAfterIdleHours { get; set; } = [0, 0];
    public int MinLivesPerRace { get; set; } = 30;
    public double BranchFloor { get; set; } = 0.05;
    /// <summary>Which affinity tags each bot action emits (hunting also emits the creature's own tags).</summary>
    public Dictionary<string, string[]> ActionTags { get; set; } = new();
    /// <summary>Which action advances each counter a form rule can read.</summary>
    public Dictionary<string, string> CounterActions { get; set; } = new();
    public Dictionary<string, string> DistinctActions { get; set; } = new();
    public int NpcsPerRegion { get; set; } = 6;
    public int RecipesPerRegion { get; set; } = 5;
    public int SneakTargetsPerRegion { get; set; } = 3;
    public int PlotsPerRegion { get; set; } = 5;
    public int ResourcesPerRegion { get; set; } = 4;
}
