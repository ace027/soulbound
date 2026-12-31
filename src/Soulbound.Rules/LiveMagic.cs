namespace Soulbound.Rules;

/// <summary>A spell on its way. It hurts nobody twice. Most stop at the first foe they meet.</summary>
public sealed record Bolt(SkillDef Spell)
{
    /// <summary>It flies on through whoever it hits.</summary>
    public bool Through { get; init; }
    /// <summary>Where it lands, it reaches everyone this near.</summary>
    public double AreaMeters { get; init; }
    /// <summary>How far it flies.</summary>
    public double Meters { get; init; }
    /// <summary>It came from an item, so it has the weave's own power and teaches nothing.</summary>
    public bool FromItem { get; init; }
    /// <summary>Whether it went through this one already.</summary>
    public bool Passed(Foe foe) => Met.Contains(foe);
    /// <summary>Spell Thief gave it back.</summary>
    public bool Stolen { get; init; }
    internal HashSet<Foe> Met { get; } = [];
    internal bool Landed { get; set; }
    /// <summary>What an overload makes of its power.</summary>
    internal double Times { get; set; } = 1;
}

/// <summary>
/// Magic in a played fight (Magic tab, and "Mana" in the Numbers tab). Spells are paid for in motes, which flow back at the pace of the region's aether.
/// A first spell is woven by hand: chosen on the Weaving page and cast until it is known. The caller flies the bolts, and says what they meet.
/// </summary>
public sealed partial class LiveCombat
{
    private string? _lastAspect;

    /// <summary>The spell being learned: woven by hand, and slow to cast until it is known.</summary>
    public string? Learning { get => Life.Learning; private set => Life.Learning = value; }
    /// <summary>A finished cast taught something. These are the skills.</summary>
    public event Action<IReadOnlyList<string>>? Learned;

    public double MaxMotes => LifeEngine.Derive(Life).MaxMotes;
    /// <summary>Motes drawn from the field each second. The density is that of the aspect cast last.</summary>
    public double Flow => GiftFlow * Eases * (Outfit.Flow(Life) + Imbuing.Adds(Life, Imbuing.Flow)) * Spec.Mana.FlowMotesPerSecond * (_lastAspect is { } a ? Region.Aether.GetValueOrDefault(a, 1) : 1) * Stillness * Calm;
    /// <summary>A spell is taking shape and hasn't left the hand. A blow or a dodge ends it.</summary>
    public bool Casting => CurrentTechnique is { Landed: false } t && IsWoven(t.Id);

    public bool IsSpell(string id) => _c.Skills[SkillOf(id)].System == "magic";
    /// <summary>A spell that flies.</summary>
    public bool IsBolt(string id) => _c.Skills[SkillOf(id)] is { Category: "active", System: "magic", Weave.Shape: "bolt" } || Grown(id)?.Skill is { Trail: null, Meters: > 0 };
    /// <summary>A spell that takes shape in the hand before it leaves: a bolt, or one its caster keeps.</summary>
    public bool IsWoven(string id) => IsBolt(id) || Mends(id);
    /// <summary>A spell that heals its own caster.</summary>
    public bool Mends(string id) => _c.Skills[SkillOf(id)] is { Category: "active", System: "magic", Weave.Shape: "self", Aspect: "life" };
    /// <summary>What a spell costs: the motes in its weave. Where the spec gives no weave, the simulator's formula stands in.</summary>
    public double MoteCost(string id) => Motes(id);
    /// <summary>Paid for in motes: every spell, and Shadow Meld.</summary>
    public bool TakesMotes(string id) => IsSpell(id) || id is ShadowMeld or ShadowStep;
    /// <summary>What a skill costs, in motes or in Will. An item pays with a charge instead.</summary>
    public double Price(string id) => IsCharge(id) ? 0 : IsSpell(id) ? MoteCost(id) : id == ShadowMeld ? Sneaky.MeldMotes : id == ShadowStep ? General.ById[id].Costs : id == GuardiansVow ? 0 : WillCost(id);
    public bool CanPay(string id) => IsCharge(id) ? ChargeUse(id) == ImbueUse.Ready : (TakesMotes(id) ? Life.Motes : Will) >= Price(id);
    private void Pay(string id) { if (IsSpell(id)) { var motes = MoteCost(id); Life.Motes -= motes; PaidSpell(id, motes); GiftPaid(id); } else if (TakesMotes(id)) Life.Motes -= Price(id); else { Will -= WillCost(id); _parriedAt = double.NegativeInfinity; } }

    /// <summary>The spells that can be woven by hand, those of a higher magic rank included. One that isn't offered yet is left out.</summary>
    public IReadOnlyList<SkillDef> Weavable => [.. _c.Skills.Values.Where(s => s is { GameOnly: true, Offered: true, Weave: not null } && IsWoven(s.Id))];
    /// <summary>The magic rank it takes to weave a spell by hand. A spell that is known already needs none.</summary>
    public int RankToWeave(string id) => _c.Skills[id].Weave is { } w ? _c.Magic.RankToWeave(w) : 1;
    public bool MayWeave(string id) => LifeEngine.Rank(Life, "magic") >= RankToWeave(id);
    public double CastsOf(string id) => Life.Counter(LiveCounters.Casts(id));

    /// <summary>Take up a spell to learn. One at a time, and only in peace; the casts of one laid aside are kept.</summary>
    public bool Weave(string id)
    {
        if (!AtPeace || LifeEngine.Knows(Life, id) || !Weavable.Any(s => s.Id == id) || !MayWeave(id)) return false;
        Learning = id;
        return true;
    }

    private double SecondsToCast(string id, bool fromItem) => fromItem ? Live.CastSeconds : Powers.CastSeconds(Life.Skills.ContainsKey(id) ? Live.CastSeconds : Live.HandWovenCastSeconds, _c.WeaveOf(id)?.Aspects.ToList() ?? []);

    private SkillUse StartWeave(string id, string? charge, bool stolen = false)
    {
        if (Stuck || Time < _busyUntil || Dodging) return SkillUse.Busy;
        if (charge is null && !CanPay(id)) return SkillUse.NotEnoughMotes; if (OathStopsWeave(id)) return SkillUse.Oath;
        // A known spell takes as long as any other attack in all, so it hits no more often. What a hand-woven one takes longer comes on top.
        if (IsBolt(id)) DoesHarm(); LowerGuard(); CurrentSwing = null; var cast = SecondsToCast(id, charge is not null || stolen); var seconds = (Assumed.PlayerAttackIntervalSeconds + cast - Live.CastSeconds) / _own.Acts(Status); cast /= _own.Acts(Status);
        _busyUntil = Time + seconds; CurrentTechnique = new Technique(id, seconds) { ReadyAt = Time + cast, Began = Time, Charge = charge, Stolen = stolen };
        return SkillUse.Started;
    }

    /// <summary>How much of the spell taking shape is done, from 0 to 1.</summary>
    public double CastShare => Casting ? Math.Clamp(1 - (CurrentTechnique!.ReadyAt - Time) * _own.Acts(Status) / SecondsToCast(CurrentTechnique.Id, CurrentTechnique.Charge is not null || CurrentTechnique.Stolen), 0, 1) : 0;

    /// <summary>Let the spell go, once it is ready. Null until then. This is what counts as a finished cast, whether or not it hits anything. A spell the caster keeps does its work at once, and is no bolt.</summary>
    public Bolt? Release()
    {
        if (Fallen || !Casting || Time + 1e-9 < CurrentTechnique!.ReadyAt) return null;
        var id = CurrentTechnique.Id; var charge = CurrentTechnique.Charge; if (charge is not null && SkillOf(charge) != id) { StopCasting(); return null; }   // it changed hands
        var stolen = CurrentTechnique.Stolen; if (stolen && !GivenBack() && !Mirrors) { StopCasting(); return null; }
        CurrentTechnique.Landed = true; if (charge is null) Pay(id); var times = Ends(id, charge); if (times <= 0 || Fallen) return null; OathWeaves(id, charge is null && !stolen); if (charge is null && !stolen) Life.Bump(LiveCounters.Casts(id));
        if (charge is null && !Mirrors && LifeEngine.CheckUnlocks(Life) is { Count: > 0 } learned) { if (Learning is { } was && Life.Skills.ContainsKey(was)) Learning = null; Learned?.Invoke(learned); }
        if (Mends(id)) { MendSelf(_c.Skills[id], times, charge is not null); return null; }
        return Loose(id, times) with { FromItem = charge is not null, Stolen = stolen };
    }

    /// <summary>A bolt meets a foe. Returns the damage.</summary>
    public double BoltLands(Bolt bolt, Foe foe)
    {
        if (Fallen || !foe.Alive || bolt.Landed && !bolt.Through || !bolt.Met.Add(foe)) return 0;
        var first = !bolt.Landed; bolt.Landed = true; Join(foe); var spell = bolt.Spell; if (GoesWide(_own)) return 0;
        var plan = PlanOf(spell); var times = PowerOfSpell(spell, bolt.FromItem) * bolt.Times * (first ? 1 : Grown(spell.Id)!.Behind);
        var damage = Deal(foe, plan.AtOnce * times * plan.Against(foe.Def.Tags), first ? 1 : 0, physical: false); MagicDone(bolt.FromItem); if (first) { Used(spell.Id, bolt.FromItem, !foe.Alive); SpellWorked(spell.Id, bolt.FromItem); }
        if (bolt.AreaMeters > 0 && Ground is { } ground) Spreads(bolt, ground.At(foe), plan, times);
        SpellTouches(foe, plan, times, damage); GiftBoltLands(bolt, foe);
        return damage;
    }

    private void StopCasting() { LowerHeavy(); if (Casting) { if (CurrentTechnique!.Charge is not null) ChargeBreaksOff(); CurrentTechnique = null; _busyUntil = Time; } }
    /// <summary>What becomes of a cast, by hand or from an item.</summary>
    private double Ends(string id, string? charge) => charge is null ? CastEnds(id) : ChargeEnds(charge);

    private void AdvanceMagic(double seconds)
    {
        AdvanceMagicGifts(); AdvanceRest(); ArcsLand(); if (Gifts.Hollow) { Breathes(); return; }
        if (!Fallen) Life.Motes = Math.Clamp(Life.Motes + (Flow - Outfit.Drain(Life)) * seconds, 0, MaxMotes);
    }
}
