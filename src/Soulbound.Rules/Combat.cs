namespace Soulbound.Rules;

public sealed class Foe
{
    public required CreatureDef Def { get; init; }
    public int Level { get; init; }
    public double Lf { get; init; }
    public double Hp { get; set; }
    public double MaxHp { get; init; }
    public double Armor { get; init; }
    public double NextAttack { get; set; }
    /// <summary>What its spells are made of besides its own nature, for a Core Warden: the aspect of the core it guards. Null for everybody else.</summary>
    public string? Aspect { get; init; }
    /// <summary>What a blow of it is made of.</summary>
    internal string[] Made(bool melee) => melee || Aspect is null || Def.Tags.Contains(Aspect) ? Def.Tags : [.. Def.Tags, Aspect];
    /// <summary>What it suffers from. It belongs to the creature and not to one player's fight, so everybody who fights it finds it asleep, slowed or burning. Null while nothing ails it.</summary>
    public Ailing? Ailing { get; internal set; }
    /// <summary>The aspect that a spell left on it. It is the creature's own as well, so spells of two players react with each other. The clock is that of <see cref="Ailing"/>.</summary>
    public Marks? Marks { get; internal set; }
    /// <summary>Nothing ails it any more.</summary>
    internal void ShakesOff() => Ailing = null;
    /// <summary>It lost its nerve to a Battle Cry and hits everybody softer until then, by the same clock as <see cref="Ailing"/>.</summary>
    public double ShakenUntil { get; internal set; }
    /// <summary>The same for a War Cry, which takes more.</summary>
    public double WarShakenUntil { get; internal set; }
    /// <summary>Nobody can taunt it again before this moment.</summary>
    public double TauntedUntil { get; internal set; } = double.NegativeInfinity;
    /// <summary>It runs: home, from fear or from somebody's Will. Whoever moves it says so.</summary>
    public bool Running { get; set; }
    /// <summary>It stands open after a blow of its own, and nothing holds it up. Whoever runs its mind says so.</summary>
    public bool Open { get; set; }
    /// <summary>It is making a spell that hasn't left it yet, so it can be cut. Whoever runs its mind says so.</summary>
    public bool Casting { get; set; }
    /// <summary>It runs from a player's pressure until then, by the same clock as <see cref="Ailing"/>.</summary>
    public double CowedUntil { get; internal set; } = double.NegativeInfinity;
    /// <summary>How many finishing blows a bruiser has stood firm against since it last staggered. Everybody who fights it adds to it.</summary>
    internal int Withstood { get; set; }
    /// <summary>What bodies like an Acid Slime's have taken of its armor, and what blows on them have cost its own blows, as shares. Both last until its fight is over: <see cref="WornUntil"/>, by the same clock as <see cref="Ailing"/>.</summary>
    internal double Corroded { get; set; }
    internal double Dulled { get; set; }
    internal double WornUntil { get; set; } = double.NegativeInfinity;
    /// <summary>It is about to be worn down. What an earlier fight did is over.</summary>
    internal void Wears(double now) { if (now >= WornUntil) Corroded = Dulled = 0; }
    /// <summary>How much of a spirit is in the material world, 0 to 100. It decides what share of a physical blow lands. Bodies are always whole. The simulator leaves it at 100.</summary>
    public double Manifestation { get; set; } = 100;
    /// <summary>It was nearly beaten and strikes no more. What happens to it is up to the player.</summary>
    public bool GaveUp { get; set; }
    /// <summary>A guard's blow brought it that low, so the player's next one makes it choose. Not saved: after loading it fights on.</summary>
    internal bool StillToChoose { get; set; }
    /// <summary>It gives up every time: whoever a quest is about, because letting them go is one of its ways, and named people.</summary>
    internal bool AlwaysGivesUp => Def.GivesUp is not null && (ForQuest is not null || Person is not null);
    /// <summary>It gave up and was let go, so it is out of the fight alive.</summary>
    public bool Spared { get; set; }
    /// <summary>The place it has in a quest, "quest:foes:number", or null for everything that lives in the world anyway.</summary>
    public string? ForQuest { get; set; }
    /// <summary>The number of the wild group it belongs to, or null for everything else.</summary>
    public int? Herd { get; set; }
    /// <summary>It came with a raid on the town.</summary>
    public bool Raids { get; set; }
    /// <summary>It has given all it had once already, so there is nothing more to gain from it. The same goes for everybody who meant no harm.</summary>
    public bool Empty { get; set; }
    /// <summary>The named person it is, or null.</summary>
    public string? Person { get; set; }
    /// <summary>The boss that called it, or null. It gives nothing and counts for no deed, but damage done to it counts for a player's share of the work.</summary>
    public Foe? CalledBy { get; init; }
    /// <summary>How much more damage it takes right now, because it lies open: 0.5 is half as much again.</summary>
    public double TakesMore { get; set; }
    /// <summary>And how much harder it hits, near a banner of its own side.</summary>
    public double HitsMore { get; set; }
    /// <summary>It is under water, under the sand or up in the clouds, where nothing reaches it.</summary>
    public bool OutOfReach { get; set; }
    /// <summary>It flies, so only arrows and spells reach it.</summary>
    public bool Aloft { get; set; }
    /// <summary>It came for the bounty on the player.</summary>
    public bool Patrol { get; set; }
    /// <summary>Its coin was taken already, so it leaves none.</summary>
    public bool Robbed { get; set; }
    /// <summary>One of its kind gave this player its coin and body not long ago, so now it leaves nothing. It teaches and counts for deeds as ever.</summary>
    public bool Spent { get; set; }
    /// <summary>The faction it serves, where its kind doesn't say so.</summary>
    public string? Side { get; set; }
    public string? Faction => Side ?? Def.Faction;
    /// <summary>Still there to be struck.</summary>
    public bool Alive => Hp > 0 && !Spared;
    /// <summary>Still there, and still fighting.</summary>
    public bool Fights => Alive && !GaveUp;
    /// <summary>Names this very creature in the played world, so a beast that became a friend is known again. Null in the simulator.</summary>
    public string? Who { get; set; }
}

public sealed class FightOptions
{
    public required RegionDef Region { get; init; }
    public double FleeBelowHp { get; init; } = 0.2;
    /// <summary>Chance that a retreat check is skipped (the bot hesitates), so retreats are never perfect.</summary>
    public double RetreatMistakeChance { get; init; }
    /// <summary>How likely the player lets a foe go that has given up.</summary>
    public double LetsGoChance { get; init; }
    public bool Ambush { get; init; }
    /// <summary>Whether an ambusher's first blow was aimed at the player, where a fight is played out and knows it. Null: whoever fights an ambusher was ambushed.</summary>
    public bool? Ambushed { get; init; }
    public bool RangedOpener { get; init; }
    public bool Daytime { get; init; } = true;
    /// <summary>The player plus allies. Allies split the foes' attention and add their own damage.</summary>
    public int PartySize { get; init; } = 1;
    /// <summary>Of those who gave up, the ones whose fate was another player's word, or nobody's. They bring neither karma nor a deed of mercy.</summary>
    public IReadOnlySet<Foe> OthersWord { get; init; } = new HashSet<Foe>();
    /// <summary>Weapon quality or damage (Numbers tab, Items). 1 is a Standard weapon.</summary>
    public double WeaponMultiplier { get; init; } = 1;
    /// <summary>The dice critical hits fall by. Null: no blow rolls for one.</summary>
    public Random? CriticalDice { get; init; }
    /// <summary>The player's companions. Null: nobody fights beside the player.</summary>
    public Pack? Beasts { get; init; }
    /// <summary>What the companions did in this fight: their damage, and how many fell.</summary>
    public CompanionTally Beside { get; } = new();
}

public sealed class CompanionTally { public double Damage { get; set; } public int Fell { get; set; } }

public sealed class FightResult
{
    public bool Won { get; set; }
    public bool Fled { get; set; }
    public bool Died { get; set; }
    public double Seconds { get; set; }
    public double FinalHp { get; set; }
    public double MinHpFraction { get; set; } = 1;
    public double DamageTaken { get; set; }
    /// <summary>Damage the player dealt, and everyone's together (allies included), for the Defeat rule.</summary>
    public double PlayerDamage { get; set; }
    public double TotalDamage { get; set; }
    public double PlayerShare => TotalDamage <= 0 ? 0 : PlayerDamage / TotalDamage;
    public double FireDamage { get; set; }
    public double ColdDamage { get; set; }
    /// <summary>Only the played game counts it.</summary>
    public double PoisonDamage { get; set; }
    /// <summary>Whoever struck each blow the player blocked, once per block.</summary>
    public List<Foe> Blocked { get; } = [];
    public int Blocks => Blocked.Count;
    public int RangedHits { get; set; }
    public bool UsedMagic { get; set; }
    /// <summary>A charge from an item was used. It is no magic of the fighter's own, and the fight wasn't won by blows alone.</summary>
    public bool UsedCharge { get; set; }
    /// <summary>The last blow by hand was an arrow, so the kills count as shot and not as struck. Played fights only.</summary>
    public bool Ranged { get; set; }
    public int TerrorFaced { get; set; }
    public Dictionary<string, int> SkillUses { get; } = new();
    public HashSet<string> HitBy { get; } = new();
    public List<Foe> Killed { get; } = [];
    public List<Foe> Spared { get; } = [];
    public string? KilledBy { get; set; }
}

public static class Combat
{
    /// <param name="by">The boss that calls it.</param>
    /// <param name="health">The share of its kind's health it has.</param>
    public static Foe MakeFoe(ContentSet c, CreatureDef def, int level, string? aspect = null, Foe? by = null, double health = 1)
    {
        var t = c.Config.Assumed.Combat.CreatureTiers[def.Tier];
        var lf = Formulas.LevelFactor(c.Config.Spec.Levels, level);
        return new Foe { Def = def, Level = level, Lf = lf, Hp = t.Hp * lf * health, MaxHp = t.Hp * lf * health, Armor = t.Armor * lf, Aspect = aspect, CalledBy = by, Empty = by is not null };
    }

    /// <summary>What a spirit pays for a spell of this power: as much Resonance as anyone else pays motes.</summary>
    public static double SpiritCost(ContentSet c, double power) => c.Config.Assumed.Trials.SpiritsCastFree ? 0 : Formulas.MoteCost(c.Config.Spec, c.Config.Assumed, power);

    /// <summary>
    /// Whether a spirit pays for this spell. Resonance is its life too, so the last of it can't be spent.
    /// ASSUMED: a bot doesn't cast itself down to where it would run (<paramref name="fleeBelow"/>). One who only wants to get away has no such line.
    /// </summary>
    public static bool SpiritPays(ContentSet c, double power, double resonance, double most, double fleeBelow)
    { var cost = SpiritCost(c, power); return cost <= 0 || resonance - cost > (fleeBelow < 1 ? fleeBelow : 0) * most; }

    /// <summary>Whether to warn this life, on its own, before this foe comes for it. Elites and Champions are made for more than one player, so someone in their first form is warned of any at their own level.</summary>
    public static bool TooStrong(LifeState l, Foe foe) => foe.Level >= l.LifeLevel + l.Content.Config.Assumed.LiveCreatures.TooStrongLevels || l.Stage == 1 && foe.Def.Tier is "elite" or "champion" or "calamity" && foe.Level >= l.LifeLevel;

    private static double Variance(Random rng, double v) => 1 + (rng.NextDouble() * 2 - 1) * v;

    /// <summary>Resolve one fight by formula, with no movement or physics. Bots choose; the math decides.</summary>
    public static FightResult Fight(ContentSet c, LifeState l, List<Foe> foes, FightOptions o, Random rng)
    {
        var spec = c.Config.Spec; var asm = c.Config.Assumed; var ac = asm.Combat; var fx = asm.SkillEffects;
        var st = LifeEngine.Derive(l);
        var res = new FightResult();
        double hp = Math.Min(l.Hp, st.MaxHp), motes = Math.Min(l.Motes, st.MaxMotes), will = 0, t = 0;
        var maxWill = st.Resolve * spec.Will.MeterAtResolve100 / 100.0; var drive = asm.Trials.DriveOfRaces ? c.Will.Races.Drive.GetValueOrDefault(l.Race.Category, 1) : 1;
        SpiritBand? band = null; double drain = 0;
        if (st.Spirit)
        {
            var m = ac.SpiritFightManifestationPercent;
            band = Formulas.SpiritBandFor(spec.Spirit, m); drain = Formulas.SpiritDrain(spec.Spirit, m);
        }
        var actives = l.Skills.Keys.Select(id => c.Skills[id])
            .Where(d => d is { Category: "active", Power: > 0 } && d.System is "magic" or "will").OrderByDescending(d => d.Power!.Value).ToList();
        var aspect = actives.FirstOrDefault(d => d.System == "magic")?.Aspect;
        var density = aspect is null ? 1.0 : o.Region.Aether.GetValueOrDefault(aspect, 1.0);
        var parry = LifeEngine.Parries(l);
        var fearRes = LifeEngine.IsActive(l, "fear_resistance");
        var playerMit = Formulas.Mitigation(spec.Combat, st.Armor, st.LevelFactor);
        var lastFlee = -99.0; var nextPlayer = 0.0; var minHp = hp;

        List<TamedBeast> beside = o.Beasts is { } pack ? pack.Companions.Where(pack.Fights).ToList() : []; var nextBite = beside.Count > 0 ? spec.Taming.BiteSeconds : double.PositiveInfinity;

        var decided = new HashSet<Foe>(); for (var i = 0; i < foes.Count; i++) foes[i].NextAttack = 0.75 + 0.3 * i;
        foreach (var f in foes) if (f.Def.Terror) res.TerrorFaced++;

        void FoeAttack(Foe f)
        {
            if (o.PartySize > 1 && rng.NextDouble() >= 1.0 / o.PartySize) return;   // the blow lands on an ally
            if (beside.Count > 0 && rng.NextDouble() >= 1.0 / (1 + beside.Count))   // ASSUMED: a foe goes for the player as often as for each companion. In the game it takes the nearest.
            {
                var hit = beside[rng.Next(beside.Count)]; o.Beasts!.Hurt(hit, Formulas.Damage(spec.Combat, ac.CreatureTiers[f.Def.Tier].Power, f.Lf, playerMit) * Variance(rng, ac.DamageVariance));
                if (hit.FellAt is not null) { beside.Remove(hit); o.Beside.Fell++; if (beside.Count == 0) nextBite = double.PositiveInfinity; }
                return;
            }
            if (rng.NextDouble() < (parry ? ac.ParryBlockChance : ac.BlockChance))
            { res.Blocked.Add(f); will = Math.Min(maxWill, will + spec.Will.PerfectParryOrDodge * drive); return; }
            var ts = ac.CreatureTiers[f.Def.Tier];
            var dmg = Formulas.Damage(spec.Combat, ts.Power, f.Lf, playerMit) * Variance(rng, ac.DamageVariance);
            if (st.Spirit && f.Def.Power == "will") dmg *= band!.PhysicalTaken;
            dmg *= l.DamageTakenFrom(f.Def.Tags);
            if (f.Def.Tags.Contains("fire")) { if (LifeEngine.IsActive(l, "fire_resistance")) dmg *= 1 - fx.FireResistanceReduction; res.FireDamage += dmg; }
            if (f.Def.Tags.Contains("ice")) { if (LifeEngine.IsActive(l, "cold_resistance")) dmg *= 1 - fx.ColdResistanceReduction; res.ColdDamage += dmg; }
            if (LifeEngine.IsActive(l, "pain_tolerance")) dmg *= 1 - fx.PainToleranceReduction;
            hp -= dmg; res.DamageTaken += dmg; res.HitBy.Add(f.Def.Id);
            var low = hp / st.MaxHp < spec.Will.LowHpThreshold ? spec.Will.LowHpMultiplier : 1;
            will = Math.Min(maxWill, will + dmg / st.MaxHp / 0.05 * spec.Will.DamagePerFivePercentMaxHp * low * drive);
            minHp = Math.Min(minHp, hp);
            if (hp <= 0) res.KilledBy ??= f.Def.Id;
        }

        double PlayerDamage(Foe target, double power, bool physical)
        {
            var mit = Formulas.Mitigation(spec.Combat, target.Armor, target.Lf);
            var d = Formulas.Damage(spec.Combat, power, st.AttackScalar, mit) * o.WeaponMultiplier * Variance(rng, ac.DamageVariance) * Criticals.Roll(c.Config, o.CriticalDice, out _);
            if (st.Spirit && physical) d *= band!.PhysicalDealt;
            if (target.Def.Terror && !fearRes) d *= ac.FearDamageMultiplier;
            return d;
        }

        // Most thinking foes who are nearly beaten stop fighting, and the player lets them go or doesn't. The others made up their minds to fight on.
        void GiveUp()
        {
            foreach (var f in foes)
            {
                if (!f.Fights || !f.Def.Surrenders || f.Hp >= spec.Sparing.BelowHp * f.MaxHp || !decided.Add(f) || rng.NextDouble() < spec.Sparing.FightsOnChance) continue;
                f.GaveUp = true; f.NextAttack = double.PositiveInfinity;
                if (rng.NextDouble() < o.LetsGoChance) { f.Spared = true; res.Spared.Add(f); }
            }
        }
        void CompanionsBite()
        {
            foreach (var _ in beside)
            {
                if (foes.FirstOrDefault(f => f.Fights) is not { } tg) break;   // they leave alone whoever gave up
                if (l.VowKeeper) continue;
                var bite = o.Beasts!.Bite(tg.Armor, tg.Lf) * Variance(rng, ac.DamageVariance); tg.Hp -= bite; o.Beside.Damage += bite; res.PlayerDamage += bite; res.TotalDamage += bite;   // it counts as the player's act
                if (!tg.Alive) res.Killed.Add(tg); GiveUp();
            }
            nextBite += spec.Taming.BiteSeconds;
        }
        Foe? Target() => foes.FirstOrDefault(f => f.Fights) ?? foes.FirstOrDefault(f => f.Alive);

        if (o.RangedOpener && l.Race is { Kind: "body", NoHands: false })
        {
            var shots = 3;
            for (var i = 0; i < shots; i++) { var tgt = Target(); if (tgt is null) break; var shot = PlayerDamage(tgt, ac.BasicAttackPower, true); tgt.Hp -= shot; res.PlayerDamage += shot; res.TotalDamage += shot; res.RangedHits++; GiveUp(); }
            t = shots * ac.PlayerAttackIntervalSeconds; nextPlayer = t;
            foreach (var f in foes) f.NextAttack += t;
            foreach (var f in foes.Where(f => f.Hp <= 0 && !res.Killed.Contains(f))) res.Killed.Add(f);
        }
        if (o.Ambush && !LifeEngine.IsActive(l, "danger_sense"))
            for (var k = 0; k < ac.AmbushFreeAttacks; k++) foreach (var f in foes.Where(f => f.Fights)) FoeAttack(f);

        while (hp > 0 && foes.Any(f => f.Alive) && t < ac.MaxFightSeconds)
        {
            var nextFoe = foes.Where(f => f.Alive).MinBy(f => f.NextAttack)!;
            var bites = nextBite < Math.Min(nextPlayer, nextFoe.NextAttack);
            var next = bites ? nextBite : Math.Min(nextPlayer, nextFoe.NextAttack);
            var dt = Math.Max(0, next - t); t = next;
            if (!st.Spirit) motes = Math.Min(st.MaxMotes, motes + spec.Mana.FlowMotesPerSecond * density * dt);
            if (st.Spirit) hp -= drain * dt;
            var alive = foes.Count(f => f.Fights);
            if (alive > 1) will = Math.Min(maxWill, will + Math.Min(alive - 1, spec.Will.ExtraFoeCap) * spec.Will.ExtraFoePerSecond * dt * drive);

            if (bites) CompanionsBite();
            else if (nextPlayer <= nextFoe.NextAttack)
            {
                SkillDef? skill = null;
                foreach (var d in actives)
                {
                    if (d.System == "will" && will >= Formulas.WillCost(spec.Will, d.Power!.Value)) { skill = d; break; }
                    if (d.System == "magic" && (st.Spirit ? SpiritPays(c, d.Power!.Value, hp, st.MaxHp, o.FleeBelowHp) : motes >= Formulas.MoteCost(spec, asm, d.Power!.Value))) { skill = d; break; }
                }
                var power = skill?.Power ?? ac.BasicAttackPower;
                var physical = skill is null || skill.System == "will";
                var targets = skill is { Target: "area" } ? foes.Where(f => f.Alive).ToList() : [Target()!];
                foreach (var tg in targets) { var dealt = PlayerDamage(tg, power, physical); tg.Hp -= dealt; res.PlayerDamage += dealt; res.TotalDamage += dealt; }
                for (var a = 1; a < o.PartySize; a++)
                {
                    var tg = Target();
                    if (tg is null) break;
                    var ally = PlayerDamage(tg, power, physical) * asm.Party.AllyDamageRatio; tg.Hp -= ally; res.TotalDamage += ally;
                }
                if (skill is not null)
                {
                    if (skill.System == "will") will -= Formulas.WillCost(spec.Will, power);
                    else { res.UsedMagic = true; if (st.Spirit) hp -= SpiritCost(c, power); else motes -= Formulas.MoteCost(spec, asm, power); }
                    res.SkillUses[skill.Id] = res.SkillUses.GetValueOrDefault(skill.Id) + 1;
                    var s = l.Skills[skill.Id];
                    if (alive > 1) s.UsesGroup++; else if (hp / st.MaxHp < ac.FleeingUsageHpFraction) s.UsesFleeing++; else s.UsesSingle++;
                }
                var lowMult = hp / st.MaxHp < spec.Will.LowHpThreshold ? spec.Will.LowHpMultiplier : 1;
                will = Math.Min(maxWill, will + spec.Will.Hit * lowMult * drive);
                foreach (var f in foes.Where(f => f.Hp <= 0 && !res.Killed.Contains(f))) res.Killed.Add(f);
                GiveUp();
                nextPlayer += ac.PlayerAttackIntervalSeconds;
            }
            else
            {
                FoeAttack(nextFoe);
                nextFoe.NextAttack += ac.CreatureAttackIntervalSeconds;
            }

            if (hp > 0 && hp / st.MaxHp < o.FleeBelowHp && t - lastFlee >= ac.FleeAttemptIntervalSeconds && foes.Any(f => f.Fights))
            {
                lastFlee = t;
                var hesitated = o.RetreatMistakeChance > 0 && rng.NextDouble() < o.RetreatMistakeChance;   // no attempt this time
                if (!hesitated && rng.NextDouble() < ac.FleeSuccessChance) { res.Fled = true; break; }
            }
        }

        if (o.Beside.Damage > 0 && spec.Taming.Bonds.Keys.LastOrDefault(l.Skills.ContainsKey) is { } bond) { res.SkillUses[bond] = 1; l.Skills[bond].UsesSingle++; }
        res.Seconds = t;
        res.Died = hp <= 0;
        res.Won = !res.Died && !res.Fled && foes.All(f => !f.Alive);
        res.FinalHp = Math.Max(hp, 0);
        res.MinHpFraction = Math.Max(minHp, 0) / st.MaxHp;
        l.Hp = res.FinalHp; l.Motes = motes;
        return res;
    }

    /// <summary>A bot's judgement before a fight: expected fraction of max HP left after fighting the whole pack. Deterministic, ignores resource limits, so real fights can disagree. A spirit counts what its spells take from its Resonance.</summary>
    public static double PredictHpFraction(ContentSet c, LifeState l, CreatureDef def, int level, int pack, bool ambush = false, int party = 1, Pack? beasts = null)
    {
        var spec = c.Config.Spec; var ac = c.Config.Assumed.Combat;
        var st = LifeEngine.Derive(l);
        var foe = MakeFoe(c, def, level);
        var strongest = l.Skills.Keys.Select(id => c.Skills[id]).Where(d => d is { Category: "active", Power: > 0 } && d.System is "magic" or "will").MaxBy(d => d.Power!.Value);
        var best = strongest?.Power ?? ac.BasicAttackPower;
        var w = ac.PredictionBestPowerWeight;
        var power = w * best + (1 - w) * ac.BasicAttackPower;
        var dealt = Formulas.Damage(spec.Combat, power, st.AttackScalar, Formulas.Mitigation(spec.Combat, foe.Armor, foe.Lf));
        var band = st.Spirit ? Formulas.SpiritBandFor(spec.Spirit, ac.SpiritFightManifestationPercent) : null;
        if (band is not null) dealt *= band.PhysicalDealt;
        var team = 1 + (party - 1) * c.Config.Assumed.Party.AllyDamageRatio;
        var beside = beasts?.Companions.Count(beasts.Fights) ?? 0; var bitten = beside > 0 && !l.VowKeeper ? beside * beasts!.Bite(foe.Armor, foe.Lf) * ac.PlayerAttackIntervalSeconds / spec.Taming.BiteSeconds : 0;
        var tts = foe.MaxHp / Math.Max(0.01, dealt * team + bitten) * ac.PlayerAttackIntervalSeconds;
        var ts = ac.CreatureTiers[def.Tier];
        var taken = Formulas.Damage(spec.Combat, ts.Power, foe.Lf, Formulas.Mitigation(spec.Combat, st.Armor, st.LevelFactor));
        if (band is not null && def.Power == "will") taken *= band.PhysicalTaken;
        taken *= l.DamageTakenFrom(def.Tags);
        var foeDps = taken / ac.CreatureAttackIntervalSeconds * (1 - ac.BlockChance);
        var total = (foeDps * tts * pack * (pack + 1) / 2.0 + (ambush ? taken * ac.AmbushFreeAttacks * pack : 0)) / party / (1 + beside);
        if (st.Spirit && strongest?.System == "magic") total += w * SpiritCost(c, best) * tts * pack / ac.PlayerAttackIntervalSeconds;
        return l.Hp / st.MaxHp - total / st.MaxHp;
    }

    /// <summary>Solo time-to-kill of one creature of a tier at equal level, for checking the Numbers tab's targets. Uses an Ember-Touch-class attack mix.</summary>
    public static double ReferenceTtkSeconds(ContentSet c, string tier, int level, int partySize)
    {
        var spec = c.Config.Spec; var ac = c.Config.Assumed.Combat;
        var ts = ac.CreatureTiers[tier]; var lf = Formulas.LevelFactor(spec.Levels, level);
        var armor = ts.Armor * lf;
        var mit = Formulas.Mitigation(spec.Combat, armor, lf);
        var power = 0.5 * c.Skills["ember_touch"].Power!.Value + 0.5 * ac.BasicAttackPower;
        var dps = Formulas.Damage(spec.Combat, power, lf, mit) / ac.PlayerAttackIntervalSeconds * partySize;
        return ts.Hp * lf / dps;
    }
}
