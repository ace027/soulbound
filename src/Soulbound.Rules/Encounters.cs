namespace Soulbound.Rules;

public sealed class EncounterSummary
{
    public int Kills { get; set; }
    public double Xp { get; set; }
    public int LevelsGained { get; set; }
    public List<string> NewSkills { get; } = [];
    public List<string> EvolvedSkills { get; } = [];
    /// <summary>Titles earned, in played fights only.</summary>
    public List<string> NewTitles { get; } = [];
}

public static class Encounters
{
    private static readonly string[] Tiers = ["lesser", "common", "elite", "champion", "calamity"];
    private static int TierOf(Foe foe) => Array.IndexOf(Tiers, foe.Def.Tier) + 1;

    /// <summary>Everything that follows a fight: counters, affinity events, XP, mastery, unlocks. Death and revival are the caller's business.</summary>
    public static EncounterSummary Apply(ContentSet c, LifeState l, FightResult res, List<Foe> pack, FightOptions o, double startHpFraction, Random rng)
    {
        var asm = c.Config.Assumed; var spec = c.Config.Spec; var fx = asm.SkillEffects;
        var sum = new EncounterSummary();
        var st = LifeEngine.Derive(l);

        // --- counters that skills and forms read
        l.Bump(Counters.DamageTaken, res.DamageTaken);
        l.Bump(Counters.FireDamageSurvived, res.FireDamage);
        l.Bump(Counters.ColdDamageSurvived, res.ColdDamage);
        l.Bump(Counters.BlocksMade, res.Blocks);
        l.Bump(Counters.RangedHits, res.RangedHits);
        l.Bump(Counters.TerrorFoesFaced, res.TerrorFaced);
        foreach (var id in res.HitBy) l.AddDistinct("damage_sources", id);
        if (res.MinHpFraction < spec.Affinity.Risk.LowHpThreshold) l.Bump(Counters.NearDeathFights);
        if (pack.Count >= 2) l.Bump(Counters.FightsOutnumbered);
        if (o.Ambush || pack.Any(f => f.Def.Behavior == "ambusher")) l.Bump(Counters.Ambushes);

        // --- passives count as used when something triggers them
        if (res.DamageTaken > 0) foreach (var id in new[] { "stone_skin", "pain_tolerance", "endurance" }) LifeEngine.Touch(l, id);
        if (res.FireDamage > 0) LifeEngine.Touch(l, "fire_resistance");
        if (res.ColdDamage > 0) LifeEngine.Touch(l, "cold_resistance");
        if (res.TerrorFaced > 0) LifeEngine.Touch(l, "fear_resistance");
        if (o.Ambush) LifeEngine.Touch(l, "danger_sense");
        if (res.RangedHits > 0) LifeEngine.Touch(l, "steady_aim");

        // --- mastery for skills used, weighted by risk and novelty like affinity
        var species = pack[0].Def.Id;
        var rank = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, pack[0].Level - l.LifeLevel));
        foreach (var (skillId, uses) in res.SkillUses)
        {
            var key = $"skill:{skillId}:{species}";
            l.ContextsSeen.TryGetValue(key, out var seen); l.ContextsSeen[key] = seen + 1;
            LifeEngine.Practice(l, skillId, uses * fx.MasteryPointsPerUse * rank * Formulas.Novelty(seen));
        }

        // --- blocks earn defense affinity (Numbers tab); a blow taken without blocking earns none
        foreach (var foe in res.Blocked)
        {
            var risk = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, foe.Level - l.LifeLevel));
            sum.Xp += LifeEngine.AddEvent(l, ["defense"], spec.Affinity.Base["block"], risk, Formulas.Context("block", foe.Def.Id, o.Region.Id), spec.Affinity.Outcome.Success, TierOf(foe)).Xp;
        }

        // --- kills
        // Numbers tab, 'Defeat': any win in a party of 3 or fewer where the player dealt at least 20% of the damage.
        var dc = spec.DefeatCondition;
        var defeat = res.Won && o.PartySize <= dc.MaxPartySize && res.PlayerShare >= dc.MinDamageShare;
        var usedTags = res.SkillUses.Keys.SelectMany(id => c.Skills[id].Tags).ToList();
        foreach (var foe in res.Killed)
        {
            sum.Kills++;
            l.Bump(Counters.Kills); l.Bump(Counters.FormKills); l.AddDistinct("species", foe.Def.Id);
            var tierIdx = TierOf(foe) - 1;
            if (tierIdx >= 2 && defeat) l.Bump(Counters.EliteKills);
            if (tierIdx >= 3 && defeat) { l.Bump(Counters.ChampionKills); l.DeedBonus += asm.Essence.DeedBonuses.GetValueOrDefault("championKill"); }
            if (tierIdx >= 2 && pack.Count == 1 && o.PartySize == 1) l.Bump(Counters.DuelsWon);
            if (l.Race.Kind == "slime")
            {
                l.Bump(Counters.Absorbs);
                if (tierIdx <= 1) l.Hp = Math.Min(st.MaxHp, l.Hp + fx.AbsorbHealFraction * st.MaxHp);
            }
            if (l.Skills.ContainsKey("devourer"))
            {
                l.Hp = Math.Min(st.MaxHp, l.Hp + fx.DevourerHealFraction * st.MaxHp);
                if (foe.Def.Teaches is { } teach && !l.Skills.ContainsKey(teach) && rng.NextDouble() < fx.DevourerSkillChance)
                { l.Skills[teach] = new SkillState { Id = teach, LastUsedMinute = l.ClockMinutes }; l.SkillsUnlocked++; l.EarnedThisLife.Add(teach); sum.NewSkills.Add(teach); }
            }

            var tags = new List<string>(foe.Def.Tags) { "combat", res.UsedMagic ? "magic" : "melee" };
            tags.AddRange(usedTags);
            if (l.Race.Kind == "slime") tags.Add("absorb");
            if (l.Race.Id == "mycelium" && foe.Def.Tags.Contains("undead")) tags.Add("decay");   // breaking down the dead
            var risk = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, foe.Level - l.LifeLevel));
            var outcome = res.FinalHp / st.MaxHp < spec.Affinity.Risk.LowHpThreshold ? spec.Affinity.Outcome.NarrowEscape : spec.Affinity.Outcome.Success;
            var ev = LifeEngine.AddEvent(l, tags, spec.Affinity.Base["kill"], risk, Formulas.Context("defeat", foe.Def.Id, o.Region.Id), outcome, tierIdx + 1);

            var ts = asm.Combat.CreatureTiers[foe.Def.Tier];
            var xp = ts.Xp * (1 + asm.Xp.PerEnemyLevel * (foe.Level - 1));
            sum.Xp += xp + ev.Xp;   // enemy XP, plus the event's own XP from every affinity event (Numbers tab)
        }
        if (res.Fled && pack.Count > 0)   // a failed delve still teaches a little
        {
            var fled = LifeEngine.AddEvent(l, new[] { "combat", pack[0].Def.Tags.FirstOrDefault() ?? "combat" }, spec.Affinity.Base["kill"], rank, Formulas.Context("flee", species, o.Region.Id), spec.Affinity.Outcome.Failure, TierOf(pack[0]));
            sum.Xp += fled.Xp;
        }

        sum.LevelsGained = LifeEngine.GainXp(l, sum.Xp);
        sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(l));
        sum.EvolvedSkills.AddRange(LifeEngine.EvolveSkills(l));
        return sum;
    }
}
