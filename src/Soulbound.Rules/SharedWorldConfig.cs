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
    /// <summary>Lowest and highest price, as shares of the listed value.</summary>
    public double[] PriceLimits { get; set; } = [0.5, 2];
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
    /// <summary>Numbers tab: players deal this share of normal damage to each other.</summary>
    public double DamageBetweenPlayers { get; set; } = 1;
    /// <summary>A bounty starts at this many player kills, and rises one tier for every KillsPerBountyTier more.</summary>
    public int KillsForBounty { get; set; }
    public int KillsPerBountyTier { get; set; }
    /// <summary>The most that karma adds to the odds of the races it favours: 1 doubles them (Factions tab).</summary>
    public double MaxKarmaTilt { get; set; }
    public double MaxGrieferDeathShare { get; set; }
    public string[] MercyRaceCategories { get; set; } = [];
    public string[] CrueltyRaceCategories { get; set; } = [];
}

public sealed class SharedWorldAssumed
{
    public Dictionary<string, double> MixSpecShares { get; set; } = new();
    public EconomyAssumed Economy { get; set; } = new();
    public GearAssumed Gear { get; set; } = new();
    public PvpAssumed Pvp { get; set; } = new();
    public VowAssumed Vow { get; set; } = new();
}

public sealed class EconomyAssumed
{
    public double MaterialBasePrice { get; set; }
    /// <summary>How sharply the ratio of demand to supply moves a price: 0 not at all, 1 in proportion.</summary>
    public double PriceExponent { get; set; }
    /// <summary>Players list goods at this fraction of the base price, just under what the NPC merchant asks.</summary>
    public double ListingFraction { get; set; }
    /// <summary>How many real days of recent demand the player market will hold before sellers turn to the NPC merchant.</summary>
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

/// <summary>What the simulator has to assume about finding, wearing and making gear. The values of the items themselves are in spec.items, spec.crafting and spec.gathering.</summary>
public sealed class GearAssumed
{
    /// <summary>Simulated creatures that carry gear, because no people live in the simulated regions yet, and what they carry. Kinds are weapons that count as a sword, and light armor.</summary>
    public string[] Wearers { get; set; } = [];
    public string[] Wears { get; set; } = [];
    /// <summary>The share of a fight's seconds in which the weapon wears.</summary>
    public double BlowsThatLand { get; set; }
    /// <summary>Whether found gear is repaired before it is sold, and whether creatures leave meat. Off only for paired tests.</summary>
    public bool RepairFound { get; set; } = true;
    public bool Meat { get; set; } = true;
}

public sealed class PvpAssumed
{
    public double MeetingsPerHourPerPlayer { get; set; }
    public double SpotChance { get; set; }
    public double DangerSenseSpotBonus { get; set; }
    public double AttackMinPredictedHp { get; set; }
    public double ChallengeChance { get; set; }
    public double ChallengePowerBand { get; set; }
    public double StalkChance { get; set; }
    public double StalkSeconds { get; set; }
    public double AttackerFleeBelowHp { get; set; }
    public double DuskDays { get; set; }
    public int ContestedInDuskMinTier { get; set; }
}

/// <summary>Numbers tab, Sparing and promises.</summary>
public sealed class SparingSpec
{
    /// <summary>Whoever can give up does so below this share of their health.</summary>
    public double BelowHp { get; set; }
    /// <summary>The chance that a thinking foe keeps fighting instead. Beasts always do.</summary>
    public double FightsOnChance { get; set; }
    /// <summary>What part of their coin those who surrender hand over.</summary>
    public double CoinShare { get; set; }
    public double StaysAwayDays { get; set; }
    /// <summary>How long whoever did the most damage may choose, when several players hurt it.</summary>
    public double ChoiceSeconds { get; set; }
}

/// <summary>Numbers tab, Karma values.</summary>
public sealed class KarmaSpec
{
    public double Kindness { get; set; }
    public double SurrenderedKill { get; set; }
    /// <summary>Mercy for saving a town from a raid led by a Champion, by somebody who killed none of them.</summary>
    public double TownSavedWithoutKilling { get; set; }
    public double MuchWeakerKill { get; set; }
    /// <summary>Killing somebody who had done nothing.</summary>
    public double PeacefulKill { get; set; }
    public double VowKill { get; set; }
    public double ContestedVowMultiplier { get; set; }
    public double Softening { get; set; }
}

public sealed class VowAssumed
{
    public Dictionary<string, double> TakeChance { get; set; } = new();
    public int EscapeStock { get; set; }
}
