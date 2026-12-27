namespace Soulbound.Rules;

/// <summary>Pure functions for every formula in the spec's Numbers tab. No state, no randomness.</summary>
public static class Formulas
{
    // ---- Levels and XP ------------------------------------------------------

    /// <summary>XP to go from form level L to L+1: 50 × L^1.6.</summary>
    public static double XpToNextLevel(LevelsConfig c, int formLevel) => c.XpBase * Math.Pow(formLevel, c.XpExponent);

    /// <summary>XP to climb from form level 1 up to <paramref name="level"/> within one form.</summary>
    public static double XpToReachFormLevel(LevelsConfig c, int level)
    {
        double sum = 0;
        for (var l = 1; l < level; l++) sum += XpToNextLevel(c, l);
        return sum;
    }

    /// <summary>Total XP earned when each of the first <paramref name="stagesCompleted"/> gates (stage 2, 3, ...) has been met. Form levels reset at each evolution.</summary>
    public static double TotalXpThroughStage(LevelsConfig c, int stage, int apexFormLevel = 1)
    {
        double total = 0;
        for (var s = 2; s <= Math.Min(stage, c.StageGates.Length + 1); s++) total += XpToReachFormLevel(c, c.StageGates[s - 2]);
        if (stage >= c.StageGates.Length + 1) total += XpToReachFormLevel(c, apexFormLevel);   // levels already earned inside the apex form
        return total;
    }

    /// <summary>Life level = 1 + every level gained in any form. Reaching stage N means every earlier gate was cleared.</summary>
    public static int LifeLevelAtStage(LevelsConfig c, int stage, int apexFormLevel = 1)
    {
        var level = 1;
        for (var s = 2; s <= Math.Min(stage, c.StageGates.Length + 1); s++) level += c.StageGates[s - 2] - 1;
        if (stage >= c.StageGates.Length + 1) level += apexFormLevel - 1;
        return level;
    }

    /// <summary>The life-level cap: every gate cleared plus the apex form at its own cap (124 with the spec's numbers).</summary>
    public static int LifeLevelCap(LevelsConfig c) => LifeLevelAtStage(c, c.StageGates.Length + 1, c.ApexLevelCap);

    /// <summary>The gate (form levels) required before leaving <paramref name="stage"/>. Null at the apex.</summary>
    public static int? GateToLeaveStage(LevelsConfig c, int stage) =>
        stage >= 1 && stage <= c.StageGates.Length ? c.StageGates[stage - 1] : null;

    /// <summary>1 + 0.035 × (life level − 1). HP and damage both scale by it.</summary>
    public static double LevelFactor(LevelsConfig c, int lifeLevel) => 1 + c.StatGrowthPerLifeLevel * (lifeLevel - 1);

    public static double FormMultiplier(SpecConfig s, int stage) => s.FormMultipliers[Math.Clamp(stage, 1, s.FormMultipliers.Length) - 1];

    public static double CoreAt(LevelsConfig c, double startCore, int lifeLevel) => startCore + c.CoreGainPerLifeLevel * (lifeLevel - 1);
    public static double ResolveAt(LevelsConfig c, double startResolve, int lifeLevel) => startResolve + (lifeLevel - 1) / c.ResolveGainEveryLifeLevels;

    // ---- Combat -------------------------------------------------------------

    /// <summary>Armor ÷ (Armor + 100 × level factor), capped at 75%. The level factor is the defender's.</summary>
    public static double Mitigation(CombatSpec c, double armor, double defenderLevelFactor)
    {
        if (armor <= 0) return 0;
        return Math.Min(c.MitigationCap, armor / (armor + c.MitigationLevelFactorScale * defenderLevelFactor));
    }

    /// <summary>Power × 4 × the attacker's level factor × (1 − mitigation).</summary>
    public static double Damage(CombatSpec c, double power, double attackerLevelFactor, double mitigation) =>
        power * c.DamagePowerMultiplier * attackerLevelFactor * (1 - mitigation);

    /// <summary>Will cost = 6 + power × 0.7.</summary>
    public static double WillCost(WillConfig w, double power) => w.TechniqueCostBase + power * w.TechniqueCostPerPower;

    /// <summary>How much Will the meter holds: 100 at Resolve 100.</summary>
    public static double MaxWill(WillConfig w, double resolve) => resolve * w.MeterAtResolve100 / 100;

    /// <summary>Will gained from taking damage: 1 for every 5% of max HP, twice that when the hit leaves you below 25% HP.</summary>
    public static double WillFromDamage(WillConfig w, double damage, double maxHp, double hpFractionAfter) =>
        damage / maxHp / 0.05 * w.DamagePerFivePercentMaxHp * (hpFractionAfter < w.LowHpThreshold ? w.LowHpMultiplier : 1);

    /// <summary>Weaves cost 4–10 motes; this maps power onto that range (assumed formula, spec range).</summary>
    public static double MoteCost(SpecConfig s, AssumedConfig a, double power) =>
        Math.Clamp(Math.Round(a.Combat.MoteCostFormula.Base + power * a.Combat.MoteCostFormula.PerPower), s.Mana.WeaveCostMotes[0], s.Mana.WeaveCostMotes[1]);

    /// <summary>Resonance drain per second at a given Manifestation (percent): 0.5 at 30%, rising evenly to 2 at 100%, none at or below 30%.</summary>
    public static double SpiritDrain(SpiritConfig c, double manifestationPercent)
    {
        if (manifestationPercent <= c.DrainStartsAbovePercent) return 0;
        var t = (Math.Min(manifestationPercent, 100) - c.DrainStartsAbovePercent) / (100 - c.DrainStartsAbovePercent);
        return c.DrainAt30Percent + t * (c.DrainAt100Percent - c.DrainAt30Percent);
    }

    public static SpiritBand SpiritBandFor(SpiritConfig c, double manifestationPercent) =>
        c.Bands.Values.First(b => manifestationPercent >= b.Min && manifestationPercent <= b.Max + 0.999);

    // ---- Affinity -----------------------------------------------------------

    /// <summary>1 ÷ (1 + times this exact context has happened this life).</summary>
    public static double Novelty(int timesSeen) => 1.0 / (1 + timesSeen);

    /// <summary>×2 below 25% HP, +0.25 per extra foe, +0.5 per level the foe is above you, capped ×3.</summary>
    public static double Risk(RiskConfig c, double hpFraction, int extraFoes, double levelsFoeAboveYou)
    {
        var r = hpFraction < c.LowHpThreshold ? c.LowHpMultiplier : 1.0;
        r += c.PerExtraFoe * Math.Max(0, extraFoes) + c.PerLevelAboveYou * Math.Max(0, levelsFoeAboveYou);
        return Math.Min(c.Cap, r);
    }

    /// <summary>Peaceful work in a region whose danger tier is above your stage: 1 + 0.5 per tier above, capped (Numbers tab, "Tier for peaceful actions").</summary>
    public static double WorkRisk(RiskConfig c, int regionTier, int stage) =>
        Math.Min(c.Cap, 1.0 + c.PerTierRegionAboveStage * Math.Max(0, regionTier - stage));

    public static double EventWeight(double baseWeight, double risk, double novelty, double outcome) => baseWeight * risk * novelty * outcome;

    /// <summary>XP = event weight × 10 × tier multiplier (tiers 1 to 5 → ×1, 2, 4, 8, 16). The ×10 is assumed; the multipliers are spec.</summary>
    public static double EventXp(AffinityConfig spec, XpAssumed xp, double eventWeight, int tier) =>
        eventWeight * xp.AffinityEventXpFactor * spec.TierXpMultipliers[Math.Clamp(tier, 1, spec.TierXpMultipliers.Length) - 1];

    /// <summary>Novelty context: the action, what it was done to, and the region (Numbers tab, "What counts as a context").</summary>
    public static string Context(string action, string target, string region) => $"{action}:{target}:{region}";

    public static double Decay(double value, double elapsedMinutes, double halfLifeMinutes) =>
        value * Math.Pow(0.5, elapsedMinutes / halfLifeMinutes);

    // ---- Mastery and ranks --------------------------------------------------

    /// <summary>Mastery level 1–10 from accumulated points (cumulative thresholds 10/25/45/70/100/140/190/250/320).</summary>
    public static int MasteryLevel(MasteryConfig c, double points)
    {
        var level = 1;
        foreach (var t in c.CumulativePointsForLevel2To10) { if (points >= t) level++; else break; }
        return level;
    }

    /// <summary>Rank 1–5 from rank points (total mastery of every owned skill in the system). Rank 5 also needs a rank-5 deed.</summary>
    public static int Rank(RanksConfig c, double rankPoints, bool rank5Deed = false)
    {
        var rank = 0;
        for (var i = 0; i < c.PointsForRank1To5.Length; i++)
            if (rankPoints >= c.PointsForRank1To5[i] && (i < 4 || rank5Deed)) rank = i + 1;
        return rank;
    }

    // ---- The soul -----------------------------------------------------------

    /// <summary>Soul Essence per life = life level × 7 + lifetime affinity ÷ 100 + deed bonuses.</summary>
    public static double Essence(SoulConfig c, int lifeLevel, double lifetimeAffinity, double deedBonus) =>
        lifeLevel * c.EssencePerLifeLevel + lifetimeAffinity / c.LifetimeAffinityDivisor + deedBonus;

    /// <summary>+1 Soul depth costs 300 × (current depth + 1).</summary>
    public static double SoulDepthCost(SoulConfig c, int currentDepth) => c.ImprintCosts.SoulDepthBase * (currentDepth + 1);

    /// <summary>Soul depth gives +5% mastery and affinity gain per point.</summary>
    public static double DepthMultiplier(SoulConfig c, int depth) => 1 + c.DepthGainPerPoint * Math.Min(depth, c.DepthMax);
}
