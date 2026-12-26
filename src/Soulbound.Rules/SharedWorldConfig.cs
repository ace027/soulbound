namespace Soulbound.Rules;

// Phase 2 constants. EconomySpec and PvpSpec come from the design spec; SharedWorldAssumed holds what the spec leaves open.

/// <summary>Items tab, "The economy".</summary>
public sealed class EconomySpec
{
    public Dictionary<string, double> CreatureCoin { get; set; } = new();
    /// <summary>NPC faction bounties and quests pay from the first value to the second, by tier.</summary>
    public double[] QuestCoinRange { get; set; } = [50, 300];
    public double SellToNpcFraction { get; set; }
    public double RepairFraction { get; set; }
    public double MarketTax { get; set; }
    /// <summary>Basic potions brewed from one crystal shard.</summary>
    public int PotionsPerBrew { get; set; }
    /// <summary>Items and Auto-Balance tabs: inflation under 30% across the turning.</summary>
    public double MaxInflationPerTurning { get; set; }
    public double[] TargetCoinPerHour { get; set; } = [100, 400];
    /// <summary>Price anchors: a Standard weapon, a basic potion, an aether crystal shard.</summary>
    public Dictionary<string, double> PriceAnchors { get; set; } = new();
}

/// <summary>Multiplayer, Items and Simulation tabs.</summary>
public sealed class PvpSpec
{
    public double LootFractionWilds { get; set; }
    public double LootFractionContested { get; set; }
    public int FledglingEndsAtLifeLevel { get; set; }
    /// <summary>A victim this many life levels below the killer counts as much weaker.</summary>
    public int MuchWeakerLifeLevels { get; set; }
    public double MaxGrieferDeathShare { get; set; }
    public string[] MercyRaceCategories { get; set; } = [];
    public string[] CrueltyRaceCategories { get; set; } = [];
}

public sealed class SharedWorldAssumed
{
    public Dictionary<string, double> MixSpecShares { get; set; } = new();
    public EconomyAssumed Economy { get; set; } = new();
    public PvpAssumed Pvp { get; set; } = new();
    public KarmaAssumed Karma { get; set; } = new();
    public VowAssumed Vow { get; set; } = new();
}

public sealed class EconomyAssumed
{
    public double MaterialBasePrice { get; set; }
    /// <summary>"drift": base prices compound a little each daily step. "banded": they stay inside a band around the anchor.</summary>
    public string PriceRule { get; set; } = "drift";
    public double DriftMaxPerDay { get; set; }
    public double BandExponent { get; set; }
    public double[] BandLimits { get; set; } = [0.5, 2];
    /// <summary>Players list goods at this fraction of the base price, just under what the NPC merchant asks.</summary>
    public double ListingFraction { get; set; }
    /// <summary>How many days of recent demand the player market will hold before sellers turn to the NPC merchant.</summary>
    public double ListingDaysOfDemand { get; set; }
    public int WeaponSteps { get; set; }
    public double MaterialDropChance { get; set; }
    public double ShardDropChance { get; set; }
    public double GatherShardChance { get; set; }
    public double QuestPlayMinutes { get; set; }
    public double WeaponLifeHuntHours { get; set; }
    public double RepairBelowCondition { get; set; }
    public double BrokenWeaponMultiplier { get; set; }
    public int PotionStock { get; set; }
    public double PotionHealFraction { get; set; }
    public double DrinkPotionBelowHp { get; set; }
    public int CrafterMaterialStock { get; set; }
    public int CrafterShardStock { get; set; }
}

public sealed class PvpAssumed
{
    public string FledglingAppliesTo { get; set; } = "firstLife";   // or "everyLife"
    public double MeetingsPerHourPerPlayer { get; set; }
    public double SpotChance { get; set; }
    public double DangerSenseSpotBonus { get; set; }
    public double AttackMinPredictedHp { get; set; }
    public double ChallengeChance { get; set; }
    public double ChallengePowerBand { get; set; }
    public double StalkChance { get; set; }
    public double StalkSeconds { get; set; }
    /// <summary>1 follows the Numbers tab. Lower is a what-if for player fights that end sooner than its 10 to 15 seconds.</summary>
    public double DamageMultiplier { get; set; } = 1;
    public double AttackerFleeBelowHp { get; set; }
    /// <summary>Which kills count toward a bounty: "anyKill", or "cruelKill" for vow-keepers and much weaker players only.</summary>
    public string BountyRule { get; set; } = "anyKill";
    public int KillsForBounty { get; set; }
    public int KillsPerBountyTier { get; set; }
    public double DuskDays { get; set; }
    public int ContestedInDuskMinTier { get; set; }
}

public sealed class KarmaAssumed
{
    public double MuchWeakerKill { get; set; }
    public double VowKill { get; set; }
    public double ContestedVowMultiplier { get; set; }
    public double Softening { get; set; }
    public double MaxRaceTilt { get; set; }
}

public sealed class VowAssumed
{
    public Dictionary<string, double> TakeChance { get; set; } = new();
    public int EscapeStock { get; set; }
}
