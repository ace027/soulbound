namespace Soulbound.Rules;

/// <summary>What asking for a skill came to.</summary>
public enum SkillUse { Started, NotKnown, Busy, NotEnoughWill, NoTarget, NotEnoughMotes }

/// <summary>A strike in the making. It is paid for when it starts and lands once. A spell is only paid for once it leaves the hand.</summary>
public sealed record Technique(string Id, double Seconds) { internal bool Landed { get; set; } internal double ReadyAt { get; init; } }

/// <summary>
/// The active skills a player uses by hand. Power and cost follow the same formulas as in <see cref="Combat.Fight"/>; what the spec leaves open is in assumed.liveCombat.
/// Parry isn't here: it works through the guard, and a guard never takes a slot.
/// </summary>
public sealed partial class LiveCombat
{
    public const int SkillSlots = 8;   // two sets of four
    private const string BattleCry = "battle_cry";
    private readonly Dictionary<Foe, double> _shaken = [];
    private double _cryUntil;

    /// <summary>The active skills this life can use in a fight, in the order they were earned.</summary>
    /// <remarks>A spell still being learned comes last, after the ones this life owns.</remarks>
    public IReadOnlyList<string> SkillBar => [.. Life.Skills.Keys.Where(WorksHere).Take(Learning is null ? SkillSlots : SkillSlots - 1), .. Learning is { } id ? [id] : Array.Empty<string>()];

    /// <summary>The strike the player is making, if any.</summary>
    public Technique? CurrentTechnique { get; private set; }
    /// <summary>How long the last Battle Cry still lifts the player.</summary>
    public double CrySecondsLeft => Math.Max(0, _cryUntil - Time);
    /// <summary>A foe that lost its nerve to a Battle Cry hits softer until the cry fades.</summary>
    public bool Shaken(Foe foe) => _shaken.GetValueOrDefault(foe) > Time;

    private bool WorksHere(string id) => IsStrike(id) || IsBolt(id) || id == BattleCry;
    /// <summary>A blow by hand: a technique, or a spell that works by touch.</summary>
    private bool IsStrike(string id) => _c.Skills[id] is { Category: "active", Power: > 0, Target: not "area" } s && (s.System == "will" || s.System == "magic" && s.Tags.Contains("melee"));
    public double WillCost(string id) => Formulas.WillCost(Spec.Will, _c.Skills[id].Power ?? 0);

    /// <summary>Use a skill. <paramref name="reached"/> is who a strike is meant for, or who can hear a cry: the caller knows what stands in between. Nothing is spent unless it starts.</summary>
    public SkillUse StartSkill(string id, IReadOnlyCollection<Foe> reached)
    {
        if (!Life.Skills.ContainsKey(id) && id != Learning || !WorksHere(id)) return SkillUse.NotKnown;
        if (IsBolt(id)) return StartBolt(id);
        if (Fallen || Time < _busyUntil || Dodging) return SkillUse.Busy;
        // A cry shakes those already fighting. It never wakes anyone.
        var foes = reached.Where(f => f.Alive && (id != BattleCry || _foes.Contains(f))).ToList();
        if (foes.Count == 0) return SkillUse.NoTarget;
        if (!CanPay(id)) return IsSpell(id) ? SkillUse.NotEnoughMotes : SkillUse.NotEnoughWill;

        LowerGuard(); Pay(id); CurrentSwing = null;
        var seconds = id == BattleCry ? Live.BattleCrySeconds : Assumed.PlayerAttackIntervalSeconds;   // a strike takes as long as the simulator's one attack
        _busyUntil = Time + seconds;
        if (id == BattleCry) 
        {
            _cryUntil = Time + Live.BattleCryLastsSeconds; foreach (var f in foes) _shaken[f] = _cryUntil;   // again renews it, and never adds up
            CountUse(id);
        }
        else CurrentTechnique = new Technique(id, seconds);
        return SkillUse.Started;
    }

    /// <summary>The strike reaches its foe. Returns the damage. A technique staggers: the foe can't strike for a moment, and the caller stops the blow it was making. A spell's touch doesn't.</summary>
    public double TechniqueLands(Foe foe)
    {
        if (Fallen || !foe.Alive || CurrentTechnique is not { Landed: false } strike || IsBolt(strike.Id) || Time > _busyUntil) return 0;
        strike.Landed = true; Join(foe); var spell = IsSpell(strike.Id);
        var damage = Deal(foe, _c.Skills[strike.Id].Power!.Value, 1, physical: !spell);
        CountUse(strike.Id);
        if (spell) _result.UsedMagic = true; else foe.NextAttack = Math.Max(foe.NextAttack, Time + Live.StaggerSeconds);
        return damage;
    }

    /// <summary>All the Will the meter holds, for the tests.</summary>
    public void FillWill() => Will = MaxWill;

    private void CountUse(string id)
    {
        _result.SkillUses[id] = _result.SkillUses.GetValueOrDefault(id) + 1;
        if (!Life.Skills.TryGetValue(id, out var s)) return;   // still being learned
        if (_foes.Count(f => f.Alive) > 1) s.UsesGroup++; else if (Life.Hp / LifeEngine.Derive(Life).MaxHp < Assumed.FleeingUsageHpFraction) s.UsesFleeing++; else s.UsesSingle++;
    }

    private double MoraleDealt => CrySecondsLeft > 0 ? Live.BattleCryOwnDamage : 1;
    private double MoraleTaken(Foe foe) => Shaken(foe) ? Live.BattleCryFoeDamage : 1;

    /// <summary>A heavy swing that lands counts toward Power Strike, once for each foe it hits.</summary>
    private void CountHeavy(Foe foe) { Life.Bump(LiveCounters.HeavyHits); Life.AddDistinct(LiveCounters.HeavyTargets, foe.Def.Id); }

    /// <summary>The skills closest to being earned, the closest first. Only those with a deed to count, and only once a tenth of the way is done.</summary>
    public IReadOnlyList<(SkillDef Skill, double Have, double Need)> NearlyEarned(int most) =>
        [.. _c.Skills.Values.Where(s => !Life.Skills.ContainsKey(s.Id) && s.Unlock?.Any(Counts) == true)   // meeting many kinds of foes is no deed to chase by itself
            .Select(s => { var (have, need) = Toward(s); return (Skill: s, Have: have, Need: need); }).Where(n => n.Need > 0 && n.Have / n.Need >= 0.1).OrderByDescending(n => n.Have / n.Need).Take(most)];

    private static bool Counts(Clause c) => c.Counter is not null || c.AnyOf?.Any(Counts) == true;

    /// <summary>How far this life is toward a skill: the part of its rule that is furthest behind. What the fight still going adds is counted already, though it is only banked when it ends. Need is 0 for a rule that isn't about deeds.</summary>
    public (double Have, double Need) Toward(SkillDef skill)
    {
        (double Have, double Need) worst = (0, 0);
        foreach (var clause in skill.Unlock ?? [])
        {
            var part = Toward(clause);
            if (part.Need <= 0) { if (LifeEngine.Holds(Life, clause, skill)) continue; return (0, 0); }
            if (worst.Need <= 0 || part.Have / part.Need < worst.Have / worst.Need) worst = part;
        }
        return worst;
    }

    private (double Have, double Need) Toward(Clause clause)
    {
        if (clause.AnyOf is { } ways) return ways.Select(Toward).MaxBy(p => p.Need <= 0 ? 0 : p.Have / p.Need);
        if (clause is { Counter: { } counter, Gte: { } gte }) return (Math.Min(gte, Life.Counter(counter) + ThisFight(counter)), gte);
        return clause is { Distinct: { } set, DistinctGte: { } kinds } ? (Math.Min(kinds, Life.DistinctCount(set) + NewThisFight(set)), kinds) : (0, 0);
    }

    /// <summary>What the fight still going will add to a counter if it ends now.</summary>
    private double ThisFight(string counter)
    {
        if (!InFight) return 0;
        var o = new FightOptions { Region = Region };
        return Encounters.FightCounts(_result, _foes, o, Spec).Where(c => c.Counter == counter).Sum(c => c.By)
            + _result.Killed.Sum(foe => Encounters.KillCounts(Life, _result, foe, _foes, o, Spec).Count(c => c == counter));
    }

    /// <summary>How many new kinds the fight still going will add to a set.</summary>
    private int NewThisFight(string set)
    {
        IEnumerable<string> met = !InFight ? [] : set switch { "species" => _result.Killed.Select(f => f.Def.Id), "damage_sources" => _result.HitBy, _ => [] };
        return met.Distinct().Count(id => !Life.HasMet(set, id));
    }
}
