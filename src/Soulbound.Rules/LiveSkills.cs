namespace Soulbound.Rules;

/// <summary>What asking for a skill came to.</summary>
public enum SkillUse { Started, NotKnown, Busy, NotEnoughWill, NoTarget, NotEnoughMotes, NotReady, CameApart, InFight, TooBright, InWater, NoCharge, ItemBroken, NoBlock, OutOfBreath, Oath, NoShield, NoBow, NothingToThrow, NoWound }

/// <summary>A strike in the making. It is paid for when it starts and lands once. A spell is only paid for once it leaves the hand.</summary>
public sealed record Technique(string Id, double Seconds)
{
    internal bool Landed { get; set; }
    internal double ReadyAt { get; init; }
    internal double Began { get; init; }
    /// <summary>The place on the bar of the item it comes from, or null for a skill of the player's own.</summary>
    public string? Charge { get; internal init; }
    /// <summary>It was begun against a spell that a foe is casting, so it lands after this many seconds, or null for its usual time.</summary>
    public double? LandsIn { get; internal set; }
    /// <summary>What an overload makes of a spell's power.</summary>
    internal double Times { get; set; } = 1;
    /// <summary>How much of its usual time it takes. The Swift intent makes it land sooner.</summary>
    public double Sooner { get; init; } = 1;
    /// <summary>Spell Thief gives it back.</summary>
    public bool Stolen { get; init; }
    /// <summary>It landed as a critical hit.</summary>
    public bool Critical { get; internal set; }
}

/// <summary>
/// The active skills a player uses by hand. Power and cost follow the same formulas as in <see cref="Combat.Fight"/>; what the spec leaves open is in assumed.liveCombat.
/// Parry isn't here: it works through the guard, and a guard never takes a slot.
/// </summary>
public sealed partial class LiveCombat
{
    public const int SkillSlots = 8;   // two sets of four
    private const string BattleCry = "battle_cry", LightFlare = "light_flare";
    /// <summary>The creatures this player shook, and until when by the player's own time.</summary>
    private readonly Dictionary<Foe, double> _shaken = [];
    private double _cryUntil;

    /// <summary>The active skills within reach in a fight. A spell still being learned always has the last place, so it can be practised. An item that holds a weave is among them only where the player put it.</summary>
    public IReadOnlyList<string> SkillBar => [.. Usable.Take(Places), .. Learning is { } id ? [id] : Array.Empty<string>(), .. Trying is { } t ? [t] : Array.Empty<string>()];

    /// <summary>Every active skill this life can use, the ones on the bar first: in the order the player chose, then in the order they were earned.</summary>
    public IReadOnlyList<string> Usable => [.. Life.BarOrder.Where(id => IsCharge(id) ? HoldsWeave(id) : IsPlace(id) ? HasPlace(id) : Life.Skills.ContainsKey(id) && WorksHere(id) && !Asleep(id)), .. Life.Skills.Keys.Where(id => WorksHere(id) && !Asleep(id) && !Life.BarOrder.Contains(id))];
    /// <summary>The places the player can fill.</summary>
    public int Places => SkillSlots - (Learning is null ? 0 : 1) - (Trying is null ? 0 : 1);

    /// <summary>Put a skill in a place on the bar, from 0. What was there takes the place it came from, on the bar or off it. Only in peace.</summary>
    public bool Arrange(string id, int place)
    {
        var order = Usable.ToList(); if (Unplaced.Contains(id)) order.Add(id); var from = order.IndexOf(id);
        if (!AtPeace || from < 0 || place < 0 || place >= Math.Min(Places, order.Count)) return false;
        (order[from], order[place]) = (order[place], order[from]);
        for (var i = order.Count - 1; i >= Places; i--) if (IsCharge(order[i]) || IsPlace(order[i])) order.RemoveAt(i);   // an item off the bar waits until it is put there again
        Life.BarOrder.Clear(); Life.BarOrder.AddRange(order);
        return true;
    }

    /// <summary>Take an item's spell, a Surge or imbuing off the bar. What comes after it moves up. Only in peace.</summary>
    public bool TakeOff(string charge) => AtPeace && (IsCharge(charge) || IsPlace(charge)) && Life.BarOrder.Remove(charge);

    /// <summary>The strike the player is making, if any.</summary>
    public Technique? CurrentTechnique { get; private set; }
    /// <summary>How long the last cry still lifts the player.</summary>
    public double CrySecondsLeft => Math.Max(0, Math.Max(_cryUntil, _warUntil) - Time);
    /// <summary>A foe that lost its nerve to a Battle Cry hits softer until the cry fades.</summary>
    public bool Shaken(Foe foe) => foe.ShakenUntil > FoesTime;

    private bool WorksHere(string id) => IsStrike(id) || Treats(id) || IsWoven(id) || IsFlare(id) || LeavesTrail(id) || IsStance(id) || IsCry(id) || IsShout(id) || IsBarrier(id) || id is TacticalRetreat or GustStep or WindWalker or ManaShield or ShadowMeld or ShadowStep or GuardiansVow;
    /// <summary>A blow by hand: a technique, or a spell that works by touch.</summary>
    private bool IsStrike(string id) => _c.Skills[id] is { Category: "active", Power: > 0, Target: not "area" } s && (s.System == "will" || s.System == "magic" && s.Tags.Contains("melee")) && !Treats(id);
    public double WillCost(string id) => PriceOfWill(id);

    /// <summary>Use a skill. <paramref name="reached"/> is who a strike is meant for, or who can hear a cry: the caller knows what stands in between. Nothing is spent unless it starts.</summary>
    public SkillUse StartSkill(string id, IReadOnlyCollection<Foe> reached)
    {
        if (IsCharge(id)) return StartCharge(id, reached); if (IsPlace(id)) return HasPlace(id) ? StartPlace(id) : SkillUse.NotKnown;
        return !Life.Skills.ContainsKey(id) && id != Learning && id != Trying || !WorksHere(id) || Asleep(id) ? SkillUse.NotKnown : Begin(id, reached, null);
    }

    /// <param name="charge">The place on the bar of the item that this comes from. It costs a charge, and nothing else.</param>
    private SkillUse Begin(string id, IReadOnlyCollection<Foe> reached, string? charge)
    {
        if (IsWoven(id)) return StartWeave(id, charge);
        if (Deep && (LeapMeters(id) > 0 || WeaponUseless && _c.Skills[id].System == "will" && IsStrike(id))) return SkillUse.InWater;   // a leap needs ground under the feet
        if (Treats(id)) return Treat(id);
        if (id == TacticalRetreat) return Retreat();
        if (id is GustStep or WindWalker) return Gust(id);
        if (id == ShadowStep) return StepsThrough();
        if (IsBarrier(id)) return RaiseBarrier(id, charge);
        if (id == ManaShield) return RaiseShield();
        if (id == ShadowMeld) return Meld();
        if (id == GuardiansVow) return SpeakVow();
        if (LeavesTrail(id)) return LayTrail(id, charge);
        if (FormOf(id) is { } form) return StartForm(form, reached);
        if (Stuck || Time < _busyUntil || Dodging) return SkillUse.Busy;
        // A cry shakes those already fighting. It never wakes anyone. A shout is for whoever would attack, and works on each of them once.
        var shout = IsShout(id);
        var foes = reached.Where(f => f.Alive && (id == Taunt ? Tauntable(f) : !IsCry(id) || _foes.Contains(f)) && (!shout || Cows(id, f))).ToList();
        if (foes.Count == 0) return SkillUse.NoTarget;
        if (charge is null && !CanPay(id)) return IsSpell(id) ? SkillUse.NotEnoughMotes : SkillUse.NotEnoughWill;
        if (IsSpell(id) ? OathStopsWeave(id) : IsCry(id) || shout ? OathStopsTechnique(strikes: false) : OathStopsStrike(id)) return SkillUse.Oath;

        DoesHarm(); LowerGuard(); if (charge is null) Pay(id); CurrentSwing = null; BeginBlow(); var times = Ends(id, charge); if (times <= 0 || Fallen) return SkillUse.CameApart; if (IsSpell(id)) OathWeaves(id, charge is null);
        var strikes = !IsCry(id) && !shout && !IsFlare(id); var sooner = charge is null && strikes && !IsSpell(id) && _way.FreeSwift() ? 1 - (_c.Will.Intents["swift"].Sooner) : 1; if (sooner < 1) GiftStirred?.Invoke("momentum");
        var seconds = (IsCry(id) || shout ? Live.BattleCrySeconds : StrikeSeconds(id)) * sooner / _own.Acts(Status);
        _busyUntil = Time + seconds;
        if (IsCry(id)) { Cries(id, foes); CountUse(id); }
        else if (shout) Shouts(id, foes);
        else if (IsFlare(id)) Flare(id, foes, times, charge is not null);
        else CurrentTechnique = new Technique(id, seconds) { Times = times, Charge = charge, Sooner = sooner };
        return SkillUse.Started;
    }

    /// <summary>For how many seconds the strike that landed last threw its foe off balance. 0 if it didn't, or if the foe had been held too often of late.</summary>
    public double StrikeThrew { get; private set; }

    /// <summary>The strike reaches its foe. Returns the damage. If <see cref="StrikeThrew"/> says so, the foe can't strike for a moment, and the caller stops the blow it was making. <paramref name="offFace"/> is as in <see cref="SwingLands"/>.</summary>
    public double TechniqueLands(Foe foe, double offFace = 0)
    {
        if (Fallen || !foe.Alive || CurrentTechnique is not { Landed: false } strike || IsWoven(strike.Id) || Time > _busyUntil) return 0;
        if (IsWave(strike.Id)) return 0;   // it flies, and meets whom it meets
        strike.Landed = true; StrikeThrew = 0; if (FormOf(strike.Id) is { } form) return FormLands(foe, strike, form, offFace); Join(foe); if (GoesWide(_own)) return 0;
        var fromItem = strike.Charge is not null; var skill = _c.Skills[strike.Id]; var with = IsSpell(strike.Id) ? Bound.Alone : Binds(strike.Id, skill.Power!.Value); if (Fallen) return 0; var spell = IsSpell(strike.Id); var power = skill.Power!.Value * (spell ? PowerOfSpell(skill, fromItem) * strike.Times : with.Scale); var critical = CriticalFrom(strike.Id, offFace); strike.Critical = critical > 1;
        var damage = Deal(foe, power * AtOnce(skill) * critical, 1, physical: !spell, pierces: IgnoresArmor(strike.Id) ? 1 : 0, offFace: offFace, critical: strike.Critical, skilled: spell ? 0 : Skilled); strike.Critical = CriticalBlow;
        Used(strike.Id, fromItem, !foe.Alive); if (spell) SpellTouches(foe, SkillPlans.Of(_c, skill)!, power / skill.Power!.Value, damage); else Inflict(foe, skill, power); if (!spell) { WearWeapon(strike.Seconds); _result.Ranged = false; }
        if (spell) { MagicDone(fromItem); SpellWorked(strike.Id, fromItem); } if (Staggers(strike.Id)) StrikeThrew = Throw(foe); if (!spell && WillNumbers.Skills.TryGetValue(strike.Id, out var made) && _arts.WillFromArmor(PlanOf(made)) is > 0 and var more) AddWill(more); if (!spell) CountImbued(foe);
        return damage + (spell ? 0 : GiftRepeats(foe, power * AtOnce(skill) * critical, IgnoresArmor(strike.Id) ? 1 : 0)) + SpellLands(foe, with, 1, true);
    }

    /// <summary>Light bursts from the player over everyone near.</summary>
    private void Flare(string id, IReadOnlyList<Foe> foes, double times, bool fromItem)
    {
        var skill = _c.Skills[id]; times *= PowerOfSpell(skill, fromItem); var plan = PlanOf(skill); var each = Grown(id) is null ? skill.Power!.Value : plan.AtOnce; Used(id, fromItem); if (Mirrors) return; if (foes.Count > 0) SpellWorked(id, fromItem);
        foreach (var foe in foes) { Join(foe); MagicDone(fromItem); if (GoesWide(_own)) continue; var damage = Deal(foe, each * times * plan.Against(foe.Def.Tags), foe == foes[0] ? 1 : 0, physical: false); Flared?.Invoke(foe, damage); SpellTouches(foe, plan, times, damage); }
    }
    /// <summary>A flare hurt a foe.</summary>
    public event Action<Foe, double>? Flared;
    /// <summary>How far from the player a flare or a cry reaches.</summary>
    public double ReachOf(string id) => SkillOf(id) switch { BattleCry => Live.BattleCryMeters, WarCry => War.Rallies!.Meters, Taunt => Taunting.Meters, LightFlare => Live.LightFlareMeters, _ => IsFlare(id) ? Grown(id)!.Skill.AreaMeters : Powers.Shout(SkillOf(id))?.Frightens?.Meters ?? 0 };

    /// <summary>All the Will the meter holds, for the tests.</summary>
    public void FillWill() => Will = MaxWill;

    /// <param name="finished">It ended a foe. Such a use counts by itself, not as one on a group, on one foe or in flight.</param>
    private void CountUse(string id, bool finished = false)
    {
        _result.SkillUses[id] = _result.SkillUses.GetValueOrDefault(id) + 1;
        if (!Life.Skills.TryGetValue(id, out var s)) return;   // still being learned
        if (finished) Life.Growth.Finishers[id] = Life.Growth.Finishers.GetValueOrDefault(id) + 1; else if (_foes.Count(f => f.Alive) > 1) s.UsesGroup++; else if (Life.Hp / LifeEngine.Derive(Life).MaxHp < Assumed.FleeingUsageHpFraction) s.UsesFleeing++; else s.UsesSingle++;
    }

    private double MoraleDealt => CryDealt + _arts.Damage(Time) - 1;
    private double MoraleTaken(Foe foe) => Math.Min(Shaken(foe) ? Live.BattleCryFoeDamage : 1, foe.WarShakenUntil > FoesTime ? 1 - War.FoesDealLess : 1);

    /// <summary>A heavy attack that lands counts toward Power Strike, once for each foe it hits.</summary>
    private void CountHeavy(Foe foe) { Life.Bump(LiveCounters.HeavyHits); Life.AddDistinct(LiveCounters.HeavyTargets, foe.Def.Id); }

    /// <summary>The skills closest to being earned, the closest first. Only those with a deed to count, and only once a tenth of the way is done, or with Long Memory anything at all. Skills of a past life come sooner with Echo of Ancestors, and Lucid Mind sees those about affinity too.</summary>
    public IReadOnlyList<(SkillDef Skill, double Have, double Need)> NearlyEarned(int most) =>
        [.. _c.Skills.Values.Where(s => !LifeEngine.Knows(Life, s.Id) && Life.CanLearn(s) && (Learns(s) || s.Unlock?.Any(c => Counts(c) || SeesCounts && Feeling(c)) == true))   // meeting many kinds of foes is no deed to chase by itself
            .Select(s => { var (have, need) = Toward(s); return (Skill: s, Have: have, Need: need); }).Where(n => n.Need > 0 && (Learns(n.Skill) || (SeesCounts ? n.Have > 0 : Gifts.Hints(n.Have, n.Need, TellsFrom(n.Skill))))).OrderByDescending(n => Learns(n.Skill) ? 2 : n.Have / n.Need).Take(most)];

    /// <summary>Whether the player is taking a lesson in it. How far that skill is, is always shown.</summary>
    public bool Learns(SkillDef s) => Life.Lesson?.Skill == s.Id;

    private static bool Counts(Clause c) => c.Counter is not null || c.AnyOf?.Any(Counts) == true;
    private static bool Feeling(Clause c) => c is { Affinity: not null, CurrentGte: > 0 } || c.AnyOf?.Any(Feeling) == true;

    /// <summary>How far this life is toward a skill: the part of its rule that is furthest behind. What the fight still going adds is counted already, though it is only banked when it ends. Need is 0 for a rule that isn't about deeds.</summary>
    public (double Have, double Need) Toward(SkillDef skill)
    {
        (double Have, double Need) worst = (0, 0);
        foreach (var clause in skill.Unlock ?? [])
        {
            var part = Toward(clause, skill);
            if (part.Need <= 0) { if (LifeEngine.Holds(Life, clause, skill)) continue; return (0, 0); }
            if (worst.Need <= 0 || part.Have / part.Need < worst.Have / worst.Need) worst = part;
        }
        return worst;
    }

    private (double Have, double Need) Toward(Clause clause, SkillDef skill)
    {
        if (clause.AnyOf is { } ways) return ways.Select(w => Toward(w, skill)).MaxBy(p => p.Need <= 0 ? 0 : p.Have / p.Need);
        if (clause is { Counter: { } counter, Gte: { } gte }) return (Math.Min(gte, Life.Counter(counter) + Lessons.More(Life, skill, counter) + ThisFight(counter)), gte);
        if ((Learns(skill) || SeesCounts) && clause is { Affinity: { } tag, CurrentGte: { } most }) { var need = most * (skill.Tier == "basic" ? 1 - Life.Race.BasicUnlockSpeedup : 1); return (Math.Min(need, Life.Current.GetValueOrDefault(tag) + Lessons.MoreAffinity(Life, skill, tag)), need); }
        return clause is { Distinct: { } set, DistinctGte: { } kinds } ? (Math.Min(kinds, Life.DistinctCount(set) + NewThisFight(set)), kinds) : (0, 0);
    }

    /// <summary>What the fight still going will add to a counter if it ends now.</summary>
    private double ThisFight(string counter)
    {
        if (!InFight) return 0;
        var o = new FightOptions { Region = Region, Ambushed = _ambushed };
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
