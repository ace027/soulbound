namespace Soulbound.Rules;

public enum Zone { Sanctuary, Wilds, Contested }

/// <summary>One fighter in a player-versus-player fight.</summary>
public sealed class DuelSide
{
    public required LifeState Life { get; init; }
    public double WeaponMultiplier { get; init; } = 1;
    /// <summary>Tries to get away once HP falls below this fraction; 1 or more means from the start.</summary>
    public double FleeBelowHp { get; init; }
    /// <summary>An escape tool in hand gives one try at getting away before the first blow.</summary>
    public bool EscapeTool { get; init; }
    /// <summary>A vow-keeper only blocks and runs, so the vow is never broken in the fight.</summary>
    public bool WillNotHarm { get; init; }
}

public sealed record DuelResult(bool AttackerDied, bool DefenderDied, bool AttackerFled, bool DefenderFled, double Seconds, bool ToolUsed, bool AttackerUsedMagic);

/// <summary>Multiplayer and Peaceful Play tabs: zones, protections, player fights, karma and loot.</summary>
public static class Pvp
{
    public static Zone ZoneOf(GameConfig c, RegionDef r, double day, double turningDays)
    {
        if (r.Sanctuary) return Zone.Sanctuary;
        var a = c.Assumed.SharedWorld.Pvp;
        return r.DangerTier >= a.ContestedInDuskMinTier && day >= turningDays - a.DuskDays ? Zone.Contested : Zone.Wilds;
    }

    /// <summary>New Players tab: protected for 5 in-game days, or until life level 10 or the first attack on a player. Every life gets it again. ASSUMED: the 5 days are play time.</summary>
    public static bool IsProtected(GameConfig c, LifeState l)
    {
        if (l.AttackedAPlayer || l.LifeLevel >= c.Spec.Pvp.FledglingEndsAtLifeLevel) return false;
        return l.PlayMinutes < c.Spec.Time.FledglingProtectionInGameDays * c.Spec.Time.InGameDayRealMinutes;
    }

    /// <summary>Multiplayer tab: a much weaker player is 10 or more life levels below the killer.</summary>
    public static bool IsMuchWeaker(GameConfig c, LifeState killer, LifeState victim) => killer.LifeLevel - victim.LifeLevel >= c.Spec.Pvp.MuchWeakerLifeLevels;

    /// <summary>Cruelty added to the killer's soul. Killing a bountied player is never cruel, unless they keep the vow (Multiplayer tab).</summary>
    public static double CrueltyFor(GameConfig c, bool muchWeaker, bool vowKeeper, bool victimHasBounty, Zone zone)
    {
        var k = c.Assumed.SharedWorld.Karma;
        if (vowKeeper) return k.VowKill * (zone == Zone.Contested ? k.ContestedVowMultiplier : 1);
        return muchWeaker && !victimHasBounty ? k.MuchWeakerKill : 0;
    }

    /// <summary>Will, affinity and bounty rewards: none for a much weaker victim or a vow-keeper. A bountied victim always pays (Multiplayer tab).</summary>
    public static bool EarnsRewards(bool muchWeaker, bool vowKeeper, bool victimHasBounty) => !vowKeeper && (victimHasBounty || !muchWeaker);

    /// <summary>Share of the victim's goods the killer may take. A vow-keeper's gear follows the normal zone rules; a much weaker victim yields nothing.</summary>
    public static double LootFraction(GameConfig c, Zone zone, bool muchWeaker, bool victimHasBounty)
    {
        if (muchWeaker && !victimHasBounty) return 0;
        return zone switch { Zone.Contested => c.Spec.Pvp.LootFractionContested, Zone.Wilds => c.Spec.Pvp.LootFractionWilds, _ => 0 };
    }

    /// <summary>How strongly one karma tally pulls, from 0 (no history) toward 1. Mercy and cruelty are separate tallies: mercy never cancels cruelty (Factions tab).</summary>
    public static double KarmaPull(KarmaAssumed k, double tally) => tally / (tally + k.Softening);

    /// <summary>Races tab: mercy leans the draw toward Spirit and Humanoid, cruelty toward Monster and Undead.</summary>
    public static double RaceWeight(GameConfig c, string category, double mercy, double cruelty)
    {
        var k = c.Assumed.SharedWorld.Karma;
        if (c.Spec.Pvp.MercyRaceCategories.Contains(category)) return 1 + c.Spec.Pvp.MaxKarmaTilt * KarmaPull(k, mercy);
        return c.Spec.Pvp.CrueltyRaceCategories.Contains(category) ? 1 + c.Spec.Pvp.MaxKarmaTilt * KarmaPull(k, cruelty) : 1;
    }

    /// <summary>0 below the threshold, then tier 1 to 5 as the kills add up.</summary>
    public static int BountyTier(GameConfig c, int playerKills)
    {
        var a = c.Spec.Pvp;
        return playerKills < a.KillsForBounty ? 0 : Math.Min(5, 1 + (playerKills - a.KillsForBounty) / Math.Max(1, a.KillsPerBountyTier));
    }

    /// <summary>Attack strength from level and form, with no skills or gear.</summary>
    public static double Power(LifeState l) => LifeEngine.Derive(l).AttackScalar;

    private sealed class Fighter
    {
        public required DuelSide Side; public required Stats St; public required List<SkillDef> Actives; public required bool Parry;
        public required double Mit; public SpiritBand? Band;
        public double Hp, Motes, Will, MaxWill, LastFlee;
        public bool UsedMagic;
    }

    private static List<SkillDef> ActivesOf(ContentSet c, LifeState l) =>
        l.Skills.Keys.Select(id => c.Skills[id]).Where(d => d.Category == "active" && d.Power > 0 && d.System is "magic" or "will").OrderByDescending(d => d.Power!.Value).ThenBy(d => d.Id, StringComparer.Ordinal).ToList();

    /// <summary>Resolve a fight between two players with the same formulas as any other fight: damage, mitigation, Will, motes, blocks and retreat checks. The attacker strikes first. Without <paramref name="criticalDice"/> no blow rolls for a critical hit.</summary>
    public static DuelResult Fight(ContentSet c, DuelSide attacker, DuelSide defender, Random rng, Random? criticalDice = null)
    {
        var spec = c.Config.Spec; var asm = c.Config.Assumed; var ac = asm.Combat;
        Fighter Make(DuelSide s)
        {
            var st = LifeEngine.Derive(s.Life);
            return new Fighter
            {
                Side = s, St = st, Actives = ActivesOf(c, s.Life), Parry = s.Life.Skills.ContainsKey("parry"),
                Mit = Formulas.Mitigation(spec.Combat, st.Armor, st.LevelFactor), Band = st.Spirit ? Formulas.SpiritBandFor(spec.Spirit, ac.SpiritFightManifestationPercent) : null,
                Hp = Math.Min(s.Life.Hp, st.MaxHp), Motes = Math.Min(s.Life.Motes, st.MaxMotes), MaxWill = st.Resolve * spec.Will.MeterAtResolve100 / 100.0,
            };
        }
        Fighter a = Make(attacker), d = Make(defender);
        bool aFled = false, dFled = false; var tool = defender.EscapeTool; double t = 0;
        attacker.Life.AttackedAPlayer = true;
        if (tool && rng.NextDouble() < ac.FleeSuccessChance) dFled = true;

        void Strike(Fighter me, Fighter foe)
        {
            if (me.Side.WillNotHarm) return;
            SkillDef? skill = null;
            foreach (var s in me.Actives)
            {
                if (s.System == "will" ? me.Will >= Formulas.WillCost(spec.Will, s.Power!.Value) : me.St.Spirit || me.Motes >= Formulas.MoteCost(spec, asm, s.Power!.Value)) { skill = s; break; }
            }
            var power = skill?.Power ?? ac.BasicAttackPower;
            if (skill?.System == "will") me.Will -= Formulas.WillCost(spec.Will, power);
            else if (skill is not null) { me.UsedMagic = true; if (!me.St.Spirit) me.Motes -= Formulas.MoteCost(spec, asm, power); }
            if (rng.NextDouble() < (foe.Parry ? ac.ParryBlockChance : ac.BlockChance)) { foe.Will = Math.Min(foe.MaxWill, foe.Will + spec.Will.PerfectParryOrDodge); return; }
            var dmg = Formulas.Damage(spec.Combat, power, me.St.AttackScalar, foe.Mit) * me.Side.WeaponMultiplier * c.Config.Spec.Pvp.DamageBetweenPlayers * (1 + (rng.NextDouble() * 2 - 1) * ac.DamageVariance) * Criticals.Roll(c.Config, criticalDice, out _);
            var physical = skill is null || skill.System == "will";
            if (physical && me.Band is { } mb) dmg *= mb.PhysicalDealt;
            if (physical && foe.Band is { } fb) dmg *= fb.PhysicalTaken;
            foe.Hp -= dmg;
            if (me.Side.Life.VowKeeper) BreakVow(me.Side.Life);
            double Low(Fighter f) => f.Hp / f.St.MaxHp < spec.Will.LowHpThreshold ? spec.Will.LowHpMultiplier : 1;
            me.Will = Math.Min(me.MaxWill, me.Will + spec.Will.Hit * Low(me));
            foe.Will = Math.Min(foe.MaxWill, foe.Will + spec.Will.DamagePerFivePercentMaxHp * dmg / (0.05 * foe.St.MaxHp) * Low(foe));
        }

        bool TriesToFlee(Fighter f)
        {
            if (f.Hp <= 0 || f.Hp / f.St.MaxHp >= f.Side.FleeBelowHp && f.Side.FleeBelowHp < 1 || t - f.LastFlee < ac.FleeAttemptIntervalSeconds) return false;
            f.LastFlee = t;
            return rng.NextDouble() < ac.FleeSuccessChance;
        }

        while (!dFled && !aFled && a.Hp > 0 && d.Hp > 0 && t < ac.MaxFightSeconds)
        {
            Strike(a, d);
            if (d.Hp > 0) Strike(d, a);
            t += ac.PlayerAttackIntervalSeconds;
            foreach (var f in new[] { a, d }) if (f.St.Spirit) f.Hp -= Formulas.SpiritDrain(spec.Spirit, ac.SpiritFightManifestationPercent) * ac.PlayerAttackIntervalSeconds;
            foreach (var f in new[] { a, d }) if (!f.St.Spirit) f.Motes = Math.Min(f.St.MaxMotes, f.Motes + spec.Mana.FlowMotesPerSecond * ac.PlayerAttackIntervalSeconds);
            if (a.Hp <= 0 || d.Hp <= 0) break;
            if (TriesToFlee(d)) dFled = true; else if (TriesToFlee(a)) aFled = true;
        }
        attacker.Life.Hp = Math.Max(0, a.Hp); defender.Life.Hp = Math.Max(0, d.Hp);
        attacker.Life.Motes = a.Motes; defender.Life.Motes = d.Motes;
        return new DuelResult(a.Hp <= 0, d.Hp <= 0, aFled, dFled, t, tool, a.UsedMagic);
    }

    /// <summary>Peaceful Play tab: a vow-keeper who deals damage to a player loses the vow and is an oathbreaker for the rest of the life.</summary>
    public static void BreakVow(LifeState l) { l.VowKeeper = false; l.Oathbreaker = true; }

    /// <summary>The attacker's guess: the fraction of max HP it would have left after winning. Zero or less means it expects to lose.</summary>
    public static double PredictHpLeft(ContentSet c, LifeState attacker, LifeState defender)
    {
        var spec = c.Config.Spec; var ac = c.Config.Assumed.Combat;
        double Dps(LifeState x, LifeState y)
        {
            var sx = LifeEngine.Derive(x); var sy = LifeEngine.Derive(y);
            var best = ActivesOf(c, x).Select(s => s.Power!.Value).DefaultIfEmpty(ac.BasicAttackPower).Max();
            var power = ac.PredictionBestPowerWeight * best + (1 - ac.PredictionBestPowerWeight) * ac.BasicAttackPower;
            return Formulas.Damage(spec.Combat, power, sx.AttackScalar, Formulas.Mitigation(spec.Combat, sy.Armor, sy.LevelFactor)) * (1 - ac.BlockChance);
        }
        var seconds = defender.Hp / Dps(attacker, defender);
        return (attacker.Hp - Dps(defender, attacker) * seconds) / LifeEngine.Derive(attacker).MaxHp;
    }
}
