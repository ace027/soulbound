namespace Soulbound.Rules;

public sealed class EncounterSummary
{
    public int Kills { get; set; }
    /// <summary>How many gave up and were let go.</summary>
    public int Spared { get; set; }
    public double Xp { get; set; }
    public int LevelsGained { get; set; }
    public List<string> NewSkills { get; } = [];
    public List<string> EvolvedSkills { get; } = [];
    /// <summary>Skills that are ready to become something else as soon as the player says yes. Told once, in played lives only.</summary>
    public List<NextStep> Offers { get; } = [];
    /// <summary>Titles earned, in played fights only.</summary>
    public List<string> NewTitles { get; } = [];
    /// <summary>What the defeated left, and the part of it that was too heavy to take. Played fights only.</summary>
    public Find Loot { get; set; } = new();
    public Find TooHeavy { get; set; } = new();
}

public static class Encounters
{
    private static readonly string[] Tiers = ["lesser", "common", "elite", "champion", "calamity"];
    private static int TierOf(Foe foe) => Array.IndexOf(Tiers, foe.Def.Tier) + 1;
    /// <summary>It has nothing for this life: a person who meant no harm, or one of a quest's foes that this life has had everything from before.</summary>
    internal static bool Emptied(LifeState l, Foe foe) => foe.Empty || foe.ForQuest is { } mark && l.Quests.Emptied.Contains(mark);

    /// <summary>What a fight adds to the counters that skills and forms read, whoever was killed. A fight still going can ask too, so what the player is shown is what will be banked.</summary>
    internal static IEnumerable<(string Counter, double By)> FightCounts(FightResult res, IReadOnlyCollection<Foe> pack, FightOptions o, SpecConfig spec)
    {
        yield return (Counters.DamageTaken, res.DamageTaken);
        yield return (Counters.FireDamageSurvived, res.FireDamage);
        yield return (Counters.ColdDamageSurvived, res.ColdDamage);
        if (res.PoisonDamage > 0) yield return (Counters.PoisonDamageSurvived, res.PoisonDamage);
        yield return (Counters.BlocksMade, res.Blocks);
        yield return (Counters.RangedHits, res.RangedHits);
        yield return (Counters.TerrorFoesFaced, res.TerrorFaced);
        if (res.MinHpFraction < spec.Affinity.Risk.LowHpThreshold) yield return (Counters.NearDeathFights, 1);
        if (pack.Count >= 2) yield return (Counters.FightsOutnumbered, 1);
        if (res.Won) yield return (Counters.FightsWon, 1);
        if (res is { Won: true, UsedMagic: false, UsedCharge: false, RangedHits: 0 }) yield return (Counters.MeleeFightsWon, 1);
        if (o.Ambush || (o.Ambushed ?? pack.Any(f => f.Def.Behavior == "ambusher"))) yield return (Counters.Ambushes, 1);
    }

    /// <summary>The counters one kill adds to.</summary>
    internal static IEnumerable<string> KillCounts(LifeState l, FightResult res, Foe foe, IReadOnlyCollection<Foe> pack, FightOptions o, SpecConfig spec)
    {
        var tier = TierOf(foe) - 1; var defeat = Defeat(res, o, spec);
        yield return Counters.Kills;
        yield return Counters.FormKills;
        if (tier >= 2 && defeat) yield return Counters.EliteKills;
        if (tier >= 3 && defeat) yield return Counters.ChampionKills;
        if (tier >= 2 && pack.Count == 1 && o.PartySize == 1) yield return Counters.DuelsWon;
        if (l.Race.Kind == "slime") yield return Counters.Absorbs;
        if (l.HasMet(Counters.KillerSet, foe.Def.Id)) yield return Counters.KillerKindKills;
    }

    /// <summary>Numbers tab, 'Defeat': any win in a party of 3 or fewer where the player dealt at least 20% of the damage.</summary>
    private static bool Defeat(FightResult res, FightOptions o, SpecConfig spec) => Defeat(res, o.PartySize, spec);
    internal static bool Defeat(FightResult res, int party, SpecConfig spec) => res.Won && party <= spec.DefeatCondition.MaxPartySize && res.PlayerShare >= spec.DefeatCondition.MinDamageShare;

    /// <summary>Everything that follows a fight: counters, affinity events, XP, mastery, unlocks. Death and revival are the caller's business.</summary>
    public static EncounterSummary Apply(ContentSet c, LifeState l, FightResult res, List<Foe> pack, FightOptions o, double startHpFraction, Random rng)
    {
        var asm = c.Config.Assumed; var spec = c.Config.Spec; var fx = asm.SkillEffects;
        var sum = new EncounterSummary();
        var st = LifeEngine.Derive(l);

        // --- counters that skills and forms read
        foreach (var (counter, by) in FightCounts(res, pack, o, spec)) l.Bump(counter, by);
        foreach (var id in res.HitBy) l.AddDistinct("damage_sources", id);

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
            LifeEngine.PracticeOn(l, skillId, species, o.Region.Id, uses * fx.MasteryPointsPerUse * rank);
        }

        // --- blocks earn defense affinity (Numbers tab); a blow taken without blocking earns none
        foreach (var foe in res.Blocked)
        {
            var risk = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, foe.Level - l.LifeLevel));
            sum.Xp += LifeEngine.AddEvent(l, ["defense"], spec.Affinity.Base["block"], risk, Formulas.Context("block", foe.Def.Id, o.Region.Id), spec.Affinity.Outcome.Success, TierOf(foe)).Xp;
        }

        // --- kills
        var parents = res.SkillUses.Keys.Select(id => c.Skills[id].Weave).OfType<Weave>().SelectMany(w => w.Aspects).ToList();   // a compound feeds the aspects it is made of a little as well
        var usedTags = res.SkillUses.Keys.SelectMany(id => c.Skills[id].Tags).ToList();
        foreach (var foe in res.Killed)
        {
            sum.Kills++; if (Emptied(l, foe)) continue;
            foreach (var counter in KillCounts(l, res, foe, pack, o, spec)) l.Bump(counter);
            l.AddDistinct("species", foe.Def.Id);
            var tierIdx = TierOf(foe) - 1;
            if (tierIdx >= 3 && Defeat(res, o, spec)) l.DeedBonus += asm.Essence.DeedBonuses.GetValueOrDefault("championKill");
            if (l.Race.Kind == "slime" && tierIdx <= 1) l.Hp = Math.Min(st.MaxHp, l.Hp + fx.AbsorbHealFraction * st.MaxHp);
            if (l.Skills.ContainsKey("devourer"))
            {
                l.Hp = Math.Min(st.MaxHp, l.Hp + fx.DevourerHealFraction * st.MaxHp);
                if (foe.Def.Teaches is { } teach && !LifeEngine.Knows(l, teach) && l.CanLearn(teach) && rng.NextDouble() < fx.DevourerSkillChance)
                { l.Skills[teach] = new SkillState { Id = teach, LastUsedMinute = l.ClockMinutes }; l.SkillsUnlocked++; l.EarnedThisLife.Add(teach); l.SoulSkills?.Learned(l, teach); sum.NewSkills.Add(teach); }
            }

            var tags = new List<string>(foe.Def.Tags) { "combat", res.UsedMagic ? "magic" : res.Ranged ? "ranged" : "melee" };
            tags.AddRange(usedTags);
            if (!res.UsedMagic) foreach (var natural in l.Race.NaturalAttackTags) tags.Add(natural == RaceElement.Own ? l.Element ?? "combat" : natural);
            if (l.Race.Kind == "slime") tags.Add("absorb");
            if (l.Race.Id == "mycelium" && foe.Def.Tags.Contains("undead")) tags.Add("decay");   // breaking down the dead
            var risk = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, foe.Level - l.LifeLevel));
            var outcome = res.FinalHp / st.MaxHp < spec.Affinity.Risk.LowHpThreshold ? spec.Affinity.Outcome.NarrowEscape : spec.Affinity.Outcome.Success;
            var ev = LifeEngine.AddEvent(l, tags, spec.Affinity.Base["kill"], risk, Formulas.Context("defeat", foe.Def.Id, o.Region.Id), outcome, tierIdx + 1, parents);

            if (foe.GaveUp && foe.Def.Surrenders && !o.OthersWord.Contains(foe)) Karma.Heartless(l);
            sum.Xp += CreatureXp(foe) + ev.Xp;   // enemy XP, plus the event's own XP from every affinity event (Numbers tab)
        }
        // --- those who gave up and were let go: a fight won without a death (Numbers tab, Sparing and promises)
        foreach (var foe in res.Spared)
        {
            sum.Spared++; if (Emptied(l, foe)) continue; if (o.OthersWord.Contains(foe)) { sum.Xp += CreatureXp(foe); continue; }
            l.Bump(Counters.Spares); if (!o.Daytime) l.Bump(Counters.NightSpares);
            if (foe.Def.Surrenders) Karma.Kindness(l);
            var risk = Formulas.Risk(spec.Affinity.Risk, startHpFraction, pack.Count - 1, Math.Max(0, foe.Level - l.LifeLevel));
            sum.Xp += CreatureXp(foe) + LifeEngine.AddEvent(l, ["mercy"], spec.Affinity.Base["spare"], risk, Formulas.Context("spare", foe.Def.Id, o.Region.Id), spec.Affinity.Outcome.Success, TierOf(foe)).Xp;
        }
        double CreatureXp(Foe foe) => asm.Combat.CreatureTiers[foe.Def.Tier].Xp * (1 + asm.Xp.PerEnemyLevel * (foe.Level - 1));
        if (res.Fled && pack.Count > 0)   // a failed delve still teaches a little
        {
            var fled = LifeEngine.AddEvent(l, new[] { "combat", pack[0].Def.Tags.FirstOrDefault() ?? "combat" }, spec.Affinity.Base["kill"], rank, Formulas.Context("flee", species, o.Region.Id), spec.Affinity.Outcome.Failure, TierOf(pack[0]));
            sum.Xp += fled.Xp;
        }

        sum.LevelsGained = LifeEngine.GainXp(l, sum.Xp);
        sum.NewSkills.AddRange(LifeEngine.CheckUnlocks(l));
        sum.EvolvedSkills.AddRange(LifeEngine.EvolveSkills(l)); if (l.Played) sum.Offers.AddRange(new SkillGrowth(l, l.Growth).NewOffers());
        return sum;
    }
}
