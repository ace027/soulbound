namespace Soulbound.Rules;

// Generated Content tab, "The validation gauntlet", and Skill Interactions tab. Every number is in gauntlet.json. Nothing in the played game or the simulator uses this yet, and nothing here calls an AI.

public sealed class GauntletSet
{
    public int SchemaVersion { get; set; }
    /// <summary>The version of these checks. It is kept with every skill they let in.</summary>
    public int ValidatorVersion { get; set; }
    /// <summary>Whether somebody has played the power bands of <see cref="Sparring"/>. Until then a skill outside its band is a warning, not a failure.</summary>
    public bool BandPlayed { get; set; }
    public HardCaps Caps { get; set; } = new();
    public TriggerRules Triggers { get; set; } = new();
    /// <summary>What was turned into something else can't be turned back for so long.</summary>
    public double ConvertBackSeconds { get; set; }
    public double DeathSaveSeconds { get; set; }
    public ComboRules Interactions { get; set; } = new();
    public SparringRules Sparring { get; set; } = new();
    public PassiveRules Passives { get; set; } = new();
    public UnlockRules Unlocks { get; set; } = new();
    public ProposalRules Proposals { get; set; } = new();

    /// <summary>The tiers from the lowest to the highest, as evolution climbs them.</summary>
    public static readonly string[] Steps = ["basic", "advanced", "unique", "mythic"];

    internal static void Check(ContentSet c, List<string> errs)
    {
        var g = c.Gauntlet; var tiers = c.Config.Spec.PowerBudgets.PassiveBonusCap.Keys;
        if (g.ValidatorVersion < 1) errs.Add("gauntlet: the checks need a version");
        foreach (var t in tiers.Where(t => !g.Sparring.StageOfTier.ContainsKey(t))) errs.Add($"gauntlet: no stage for tier '{t}'");
        foreach (var (stat, family) in g.Passives.Stats) if (family is not null && !Families.All.Contains(family)) errs.Add($"gauntlet: '{stat}' is of the unknown family '{family}'");
        foreach (var stat in g.Passives.Stats.Keys) if (!g.Passives.StatTags.TryGetValue(stat, out var tag) || !c.Tags.Contains(tag)) errs.Add($"gauntlet: '{stat}' needs a known tag");
        if (g.Triggers.GapSeconds < g.Triggers.LeastGapSeconds) errs.Add("gauntlet: a trigger's usual gap is below the least one");
        if (g.Caps.Cost != c.Will.MostOff) errs.Add("gauntlet: the most that comes off a price isn't what will.json says");
        if (g.Unlocks.Advanced < c.Config.Spec.Affinity.BasicUnlockThreshold) errs.Add("gauntlet: an Advanced skill asks for less affinity than a Basic one");
        foreach (var (shape, does) in g.Proposals.Shapes) if (!Weave.Anchors.ContainsKey(shape) || does is not ("single" or "area" or "shield" or "heal")) errs.Add($"gauntlet: unknown shape '{shape}', or nothing does '{does}'");
        foreach (var t in g.Proposals.Tiers.Where(t => !Steps.Contains(t))) errs.Add($"gauntlet: '{t}' is no tier to propose");
    }
}

/// <summary>Skill Interactions, "Hard caps". What armor and all else take off a blow together is capped by <see cref="CombatSpec.MitigationCap"/>.</summary>
public sealed class HardCaps
{
    public double Critical { get; set; }
    public double Cooldown { get; set; }
    public double Cost { get; set; }
    public double LeastCost { get; set; }
    public double Speed { get; set; }
    public double Leech { get; set; }
    public double Avoid { get; set; }
}
public sealed class TriggerRules { public double LeastGapSeconds { get; set; } /// <summary>The gap that a generated trigger gets if it asks for less.</summary>
    public double GapSeconds { get; set; } }
public sealed class ComboRules
{
    /// <summary>What skills may do together, against what one of their tier may.</summary>
    public double MostOverBand { get; set; }
    /// <summary>So many of the strongest pairs are tried in threes.</summary>
    public int StrongestPairs { get; set; }
    public int MostUsed { get; set; }
    /// <summary>A skill that breaks something with more others than this is no exception, it is the problem.</summary>
    public int MostExclusive { get; set; }
}
public sealed class SparringRules
{
    /// <summary>The stage of life at which somebody has a skill of a tier.</summary>
    public Dictionary<string, int> StageOfTier { get; set; } = [];
    /// <summary>Who lives this long alone under a Calamity's blows can't be killed.</summary>
    public double LongestSeconds { get; set; }
    /// <summary>For so long a foe that never falls is kept from acting. From this share of its blows on, control never lets go.</summary>
    public double HoldSeconds { get; set; }
    public double HeldShare { get; set; }
    /// <summary>What a band gives way on either side, because blows come one at a time.</summary>
    public double Tolerance { get; set; }
    /// <summary>A skill that changes no fight by this much does nothing in one.</summary>
    public double NothingBelow { get; set; }
}
public sealed class PassiveRules
{
    public int MostParts { get; set; }
    /// <summary>What a passive bonus can raise, and the family each belongs to. Null: to none.</summary>
    public Dictionary<string, string?> Stats { get; set; } = [];
    public Dictionary<string, string> StatTags { get; set; } = [];
}
public sealed class UnlockRules
{
    /// <summary>The affinity that an Advanced skill asks a life to have now. Those of Basic (now) and Unique (all it ever had) skills stand in config.json.</summary>
    public double Advanced { get; set; }
    /// <summary>In so many different places at least, so that nobody earns it by one thing over and over.</summary>
    public int LeastContexts { get; set; }
    /// <summary>The affinities of the life that inspired it which its rule may ask for: so many of the highest.</summary>
    public int TopAffinities { get; set; }
}
public sealed class ProposalRules
{
    /// <summary>The first try and those after a refusal.</summary>
    public int Tries { get; set; }
    public int MostPerLife { get; set; }
    public string[] Tiers { get; set; } = [];
    /// <summary>What an astral art costs in Resonance, against the motes of the same weave.</summary>
    public double AstralCostTimes { get; set; }
    /// <summary>What a weave of each shape does: "single", "area", "shield" or "heal". A shape that isn't here can't be proposed, because no rule says yet what it does.</summary>
    public Dictionary<string, string> Shapes { get; set; } = [];
    /// <summary>The motes that a proposal may add, each for an effect that needs them.</summary>
    public string[] Modifiers { get; set; } = [];
    public int HottestEnergy { get; set; }
    public int[] NameLetters { get; set; } = [];
    public int FlavorLetters { get; set; }
}
