namespace Soulbound.Rules;

/// <summary>What persists across lives: soul depth, banked Essence, and the imprints bought for the next life.</summary>
public sealed class SoulRecord
{
    public int Lives { get; set; }
    public int Depth { get; set; }
    public double EssenceBank { get; set; }
    public double LifetimeEssence { get; set; }
    public Dictionary<string, double> AffinityMemory { get; } = new();
    public List<string> PendingEchoes { get; } = [];
    public string? RaceInfluenceCategory { get; set; }
    public HashSet<string> Codex { get; } = new();
    /// <summary>Karma belongs to the soul and is built from the merciful and cruel deeds of every life: see <see cref="Karma"/>.</summary>
    public double Mercy { get; set; }
    public double Cruelty { get; set; }
    /// <summary>What each faction remembers of this soul from its past lives, for good and for ill (Factions tab, Faction legacy).</summary>
    public Dictionary<string, double> Legacy { get; } = new();
    /// <summary>How much of the soul each way of living has filled, over every life. It only colors its light: see <see cref="SoulLight"/>.</summary>
    public Dictionary<string, double> Ways { get; } = new();

    /// <summary>What the soul told the Chronicle before its first life: the answer to each question.</summary>
    public Dictionary<string, string> FirstWords { get; } = new();
    public string? LastBirthright { get; set; }
    /// <summary>Birthrights held in any life, and those dealt but passed over. The Codex keeps both; only the held ones count as known.</summary>
    public HashSet<string> BirthrightsHeld { get; } = new();
    public HashSet<string> BirthrightsGlimpsed { get; } = new();
    /// <summary>The birthright and the title the next life is born with, bought as imprints.</summary>
    public string? PendingBirthright { get; set; }
    public string? PendingTitle { get; set; }
    /// <summary>How many lives have earned each title. A mark of shame never counts. The soul quest Bloodline has its own count, because very short lives don't count there.</summary>
    public Dictionary<string, int> LivesWithTitle { get; } = new();
    /// <summary>The kind of creature that ended the last life, or null if none did. A Revenant hunts it.</summary>
    public string? LastKiller { get; set; }
    /// <summary>The world of the last life. A Revenant returns to it, and so does Wanderer's Soul; neither is built yet.</summary>
    public LifeWorld? LastWorld { get; set; }
    /// <summary>How often each kind of damage has ended a life.</summary>
    public Dictionary<string, int> DeathsByType { get; } = new();
    /// <summary>What it remembers for its quests and its own skills. See <see cref="SoulQuests"/>.</summary>
    public SoulStory Story { get; } = new();
}

public sealed record Distillation(double Earned, double LifetimeAffinity, double DeedBonus, List<string> Purchases, string? DeathImprint);

/// <summary>The free seed left by how a life ended: a skill at mastery 1, or banked affinity for a tag.</summary>
public sealed record DeathImprint(string? Skill, string? Tag, string Killer)
{
    public override string ToString() => Skill is not null ? $"{Skill} (died to {Killer})" : $"{Tag} affinity (died to {Killer})";
}

public static class SoulEngine
{
    /// <summary>Turn a finished life into Essence and spend it on imprints for the next life.</summary>
    /// <param name="killedBy">The creature that finished the life, or null for a peaceful passing (no death imprint).</param>
    public static Distillation Distill(ContentSet c, SoulRecord soul, LifeState life, string? killedBy = null)
    {
        var cfg = c.Config.Spec.Soul; var asm = c.Config.Assumed.Essence;
        var (earned, affinity, deathImprint) = EndLife(c, soul, life, killedBy);
        var bought = new List<string>();
        foreach (var item in asm.SpendPolicy)
        {
            switch (item)
            {
                case "skillEcho" when soul.EssenceBank >= cfg.ImprintCosts.SkillEcho:
                    var best = life.Skills.Values.Where(s => !s.Echo).OrderByDescending(s => s.Level).ThenByDescending(s => s.Points).FirstOrDefault();
                    if (best is null) break;
                    soul.EssenceBank -= cfg.ImprintCosts.SkillEcho; soul.PendingEchoes.Add(best.Id); bought.Add($"skillEcho:{best.Id}");
                    break;
                case "affinityMemory":
                    foreach (var tag in life.Lifetime.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).Take(2))
                    {
                        if (soul.EssenceBank < cfg.ImprintCosts.AffinityMemory) break;
                        soul.EssenceBank -= cfg.ImprintCosts.AffinityMemory; soul.AffinityMemory[tag] = asm.AffinityMemoryAmount; bought.Add($"affinityMemory:{tag}");
                    }
                    break;
                case "raceInfluence" when soul.EssenceBank >= cfg.ImprintCosts.RaceInfluence:
                    soul.EssenceBank -= cfg.ImprintCosts.RaceInfluence; soul.RaceInfluenceCategory = life.Race.Category; bought.Add($"raceInfluence:{life.Race.Category}");
                    break;
                case "soulDepth":
                    while (soul.Depth < cfg.DepthMax && soul.EssenceBank >= Formulas.SoulDepthCost(cfg, soul.Depth))
                    { soul.EssenceBank -= Formulas.SoulDepthCost(cfg, soul.Depth); soul.Depth++; bought.Add($"soulDepth:{soul.Depth}"); }
                    break;
            }
        }
        return new Distillation(earned, affinity, life.DeedBonus, bought, deathImprint?.ToString());
    }

    /// <summary>What every ended life comes to before anything is bought: Essence banked, deeds and karma remembered, last life's imprints used up, and the free death imprint.</summary>
    internal static (double Earned, double LifetimeAffinity, DeathImprint? Death) EndLife(ContentSet c, SoulRecord soul, LifeState life, string? killedBy)
    {
        var affinity = life.LifetimeAffinityTotal;
        var earned = Formulas.Essence(c.Config.Spec.Soul, life.LifeLevel, affinity, life.DeedBonus);
        soul.Lives++; soul.LastWorld = life.World is { } world ? world with { Skills = null } : soul.LastWorld;
        soul.LifetimeEssence += earned;
        soul.EssenceBank = (c.Config.Assumed.Essence.UnspentEssenceCarriesOver ? soul.EssenceBank : 0) + earned;
        foreach (var id in life.Skills.Keys) if (!WillTechnique.IsBuilt(id)) soul.Codex.Add(id);
        soul.Mercy += life.Mercy; soul.Cruelty += life.Cruelty; Reputation.Remember(soul, life);
        SoulLight.Keep(c, soul, life);
        soul.LastKiller = killedBy is not null && c.Creatures.ContainsKey(killedBy) ? killedBy : null;
        soul.PendingEchoes.Clear(); soul.AffinityMemory.Clear(); soul.RaceInfluenceCategory = null;
        soul.LastBirthright = life.Birthright?.Id; soul.PendingBirthright = null; soul.PendingTitle = null;
        foreach (var title in life.TitlesEarned.Where(t => !c.Titles[t].Negative)) soul.LivesWithTitle[title] = soul.LivesWithTitle.GetValueOrDefault(title) + 1;
        if (killedBy is not null && c.Creatures.TryGetValue(killedBy, out var killer)) { var type = Birthrights.DamageType(killer); soul.DeathsByType[type] = soul.DeathsByType.GetValueOrDefault(type) + 1; }
        return (earned, affinity, SeedDeathImprint(c, soul, killedBy));
    }

    /// <summary>How you died grants a free seed: death by fire seeds fire resistance. Free, so it never touches the Essence bank.</summary>
    private static DeathImprint? SeedDeathImprint(ContentSet c, SoulRecord soul, string? killedBy)
    {
        if (killedBy is null || !c.Creatures.TryGetValue(killedBy, out var killer)) return null;
        foreach (var tag in killer.Tags)
            if (c.Config.Assumed.Essence.DeathImprints.TryGetValue(tag, out var skillId) && c.Skills.ContainsKey(skillId))
            {
                if (!soul.PendingEchoes.Contains(skillId)) soul.PendingEchoes.Add(skillId);
                return new DeathImprint(skillId, null, killedBy);
            }
        var first = killer.Tags.FirstOrDefault();
        if (first is null) return null;
        soul.AffinityMemory[first] = soul.AffinityMemory.GetValueOrDefault(first) + c.Config.Assumed.Essence.AffinityMemoryAmount;
        return new DeathImprint(null, first, killedBy);
    }

    /// <summary>Multiplayer tab: a player killed by a player takes a death imprint from the killer's power. ASSUMED: affinity for the killer's strongest tag.</summary>
    public static string? SeedPlayerDeathImprint(ContentSet c, SoulRecord soul, LifeState killer)
    {
        if (killer.Lifetime.Count == 0) return null;
        var tag = killer.Lifetime.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).First().Key;
        soul.AffinityMemory[tag] = soul.AffinityMemory.GetValueOrDefault(tag) + c.Config.Assumed.Essence.AffinityMemoryAmount;
        return $"{tag} affinity (died to a player)";
    }

    /// <summary>The rarity of a race that is never drawn until a deed unlocks it (Races tab, the Dragonblood; the soul quest Wyrm-Blooded). Then it has the odds of a Rare one.</summary>
    public const string DeedRarity = "deed";
    private static List<RaceDef> Drawable(IEnumerable<RaceDef> pool, IReadOnlySet<string>? unlocked) => pool.Where(r => r.Rarity != DeedRarity || unlocked?.Contains(r.Id) == true).OrderBy(r => r.Number).ToList();
    private static string RarityOf(RaceDef r) => r.Rarity == DeedRarity ? "rare" : r.Rarity;

    /// <summary>Weighted draw at rebirth: rarity weights 50/30/20 across the classes present, even within a class; race influence doubles a category. A new soul's first life is Humanoid. With <paramref name="karma"/> on, mercy and cruelty tilt it too.</summary>
    /// <param name="pool">The races that can be drawn, or null for all of them.</param>
    /// <param name="unlocked">Races that a deed has added to this soul's draw: <see cref="SoulStory.Races"/>.</param>
    public static RaceDef DrawRace(ContentSet c, SoulRecord soul, Random rng, bool karma = false, IEnumerable<RaceDef>? pool = null, IReadOnlySet<string>? unlocked = null)
    {
        var races = Drawable(pool ?? c.Races.Values, unlocked);
        if (soul.Lives == 0) { var humanoids = races.Where(r => r.Category == "humanoid").ToList(); return humanoids[rng.Next(humanoids.Count)]; }
        double Weight(RaceDef r) => RaceWeight(c, races, r, soul, soul.RaceInfluenceCategory, karma);
        var total = races.Sum(Weight);
        var roll = rng.NextDouble() * total;
        foreach (var r in races) { roll -= Weight(r); if (roll <= 0) return r; }
        return races[^1];
    }

    /// <summary>The chance of each race in the draw <see cref="DrawRace"/> would make, if the soul bought this influence.</summary>
    public static List<(RaceDef Race, double Chance)> RaceOdds(ContentSet c, SoulRecord soul, IEnumerable<RaceDef> pool, string? influence, bool karma, IReadOnlySet<string>? unlocked = null)
    {
        var races = Drawable(pool, unlocked);
        var weights = races.Select(r => RaceWeight(c, races, r, soul, influence, karma)).ToList(); var total = weights.Sum();
        return races.Zip(weights, (r, w) => (r, w / total)).ToList();
    }

    private static double RaceWeight(ContentSet c, List<RaceDef> races, RaceDef r, SoulRecord soul, string? influence, bool karma)
    {
        var w = c.Config.Spec.RarityDrawWeights[RarityOf(r)] / races.Count(x => RarityOf(x) == RarityOf(r));
        if (karma) w *= Pvp.RaceWeight(c.Config, r.Category, soul.Mercy, soul.Cruelty);
        return influence == r.Category ? w * 2 : w;
    }
}
