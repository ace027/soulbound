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
}

public sealed record Distillation(double Earned, double LifetimeAffinity, double DeedBonus, List<string> Purchases);

public static class SoulEngine
{
    /// <summary>Turn a finished life into Essence and spend it on imprints for the next life.</summary>
    public static Distillation Distill(ContentSet c, SoulRecord soul, LifeState life)
    {
        var cfg = c.Config.Spec.Soul; var asm = c.Config.Assumed.Essence;
        var affinity = life.LifetimeAffinityTotal;
        var earned = Formulas.Essence(cfg, life.LifeLevel, affinity, life.DeedBonus);
        soul.Lives++;
        soul.LifetimeEssence += earned;
        soul.EssenceBank = (asm.UnspentEssenceCarriesOver ? soul.EssenceBank : 0) + earned;
        foreach (var id in life.Skills.Keys) soul.Codex.Add(id);

        // Last life's imprints were consumed; buy fresh ones.
        soul.PendingEchoes.Clear(); soul.AffinityMemory.Clear(); soul.RaceInfluenceCategory = null;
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
        return new Distillation(earned, affinity, life.DeedBonus, bought);
    }

    /// <summary>Weighted draw at rebirth: rarity weights 50/30/20 across the classes present, even within a class; race influence doubles a category. A new soul's first life is Humanoid.</summary>
    public static RaceDef DrawRace(ContentSet c, SoulRecord soul, Random rng)
    {
        var races = c.Races.Values.OrderBy(r => r.Number).ToList();
        if (soul.Lives == 0) { var humanoids = races.Where(r => r.Category == "humanoid").ToList(); return humanoids[rng.Next(humanoids.Count)]; }
        var weights = c.Config.Spec.RarityDrawWeights;
        double Weight(RaceDef r)
        {
            var sameRarity = races.Count(x => x.Rarity == r.Rarity);
            var w = weights[r.Rarity] / sameRarity;
            return soul.RaceInfluenceCategory == r.Category ? w * 2 : w;
        }
        var total = races.Sum(Weight);
        var roll = rng.NextDouble() * total;
        foreach (var r in races) { roll -= Weight(r); if (roll <= 0) return r; }
        return races[^1];
    }
}
