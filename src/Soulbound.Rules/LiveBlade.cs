namespace Soulbound.Rules;

// Battle Will tab, "The path to Unison": a technique that carries a spell, and the deeds of Spellblade and Unison. The rules are in WillArts; here they meet the fight.

/// <summary>What came of the spell on a technique at the moment it landed.</summary>
/// <param name="Scale">What the technique's own power is multiplied by: the two powers together end at a budget.</param>
/// <param name="Spell">The spell that lands with it, or null if none does.</param>
/// <param name="Times">What the spell's power is multiplied by.</param>
internal readonly record struct Bound(double Scale, string? Spell, double Times) { public static readonly Bound Alone = new(1, null, 1); }

public sealed partial class LiveCombat
{
    /// <summary>In this fight both meters were full at the same moment.</summary>
    private bool _bothFull;

    /// <summary>A spell landed with a technique on this foe.</summary>
    public event Action<Foe, string>? CarriedOver;

    /// <summary>Whether this life can set spells onto techniques.</summary>
    public bool Carries => _arts.MayCarry;
    /// <summary>The spell set onto a technique, or null.</summary>
    public string? CarriedBy(string technique) => Life.Will.Carries.GetValueOrDefault(technique) is { } spell && CanCarry(technique) && CanBeCarried(spell) ? spell : null;
    /// <summary>A technique with a blow of its own can carry one, a stance or a cry can't.</summary>
    public bool CanCarry(string technique) => Carries && _c.Skills.ContainsKey(technique) && _c.Skills[technique].System == "will" && (Life.Skills.ContainsKey(technique) || Trying == technique) && (FormOf(technique) is { } form ? form.Plan.Power > 0 : IsStrike(technique));
    /// <summary>Spells for one foe can be carried: bolts and touches, and what those grew into. Not what lights up, heals, shields or trails.</summary>
    public bool CanBeCarried(string spell) => Life.Skills.ContainsKey(spell) && !Asleep(spell) && IsSpell(spell) && !Mends(spell) && !IsFlare(spell) && !LeavesTrail(spell) && (IsBolt(spell) || IsStrike(spell));

    /// <summary>Set a spell onto a technique, or take it off with null. Only in peace. It stays until it is changed.</summary>
    public bool Carry(string technique, string? spell)
    {
        if (!AtPeace || !CanCarry(technique) || spell is not null && !CanBeCarried(spell)) return false;
        if (spell is null) Life.Will.Carries.Remove(technique); else Life.Will.Carries[technique] = spell; return true;
    }

    /// <summary>The spell that would land with a technique now. Without the motes for it, the technique lands alone.</summary>
    public string? CarriesNow(string technique) => CarriedBy(technique) is { } spell && Life.Motes >= MoteCost(spell) ? spell : null;

    /// <summary>What a technique and the spell on it do together, of the power that both would have alone. They add up to a budget.</summary>
    private double Together(double power, string spell) { var both = power + PlanOf(_c.Skills[spell]).Total; return both <= 0 ? 1 : _arts.Together(both, _c.WeaveOf(spell), Time) / both; }
    /// <summary>For the card of a technique: the power of the blow and of the spell on it.</summary>
    public (double Blow, double Spell) PowerCarried(string technique, string spell) { var own = FormOf(technique)?.Plan.Power ?? _c.Skills[technique].Power ?? 0; var share = Together(own, spell); return (own * share, PlanOf(_c.Skills[spell]).Total * share); }

    /// <summary>The technique lands, so the spell on it is paid and let go. It can go wrong as any cast can. Then the technique lands alone.</summary>
    private Bound Binds(string technique, double power)
    {
        if (CarriesNow(technique) is not { } spell) return Bound.Alone;
        Pay(spell); var lands = CastEnds(spell, carried: true); if (lands <= 0) return Bound.Alone; OathWeaves(spell, true);
        var share = Together(power, spell); return new(share, spell, share * lands);
    }

    /// <summary>The spell on a technique does its part. Only the <paramref name="first"/> foe gets what it does besides hurting. It hits as well as the blow did, so it doesn't draw a critical hit of its own.</summary>
    private double SpellLands(Foe foe, Bound bound, double share, bool first)
    {
        if (bound.Spell is not { } id || !foe.Alive || Fallen) return 0;
        var skill = _c.Skills[id]; var plan = PlanOf(skill); var times = PowerOfSpell(skill) * bound.Times * share; var critical = CriticalBlow;
        var damage = Deal(foe, plan.AtOnce * times * plan.Against(foe.Def.Tags), 0, physical: false, blow: false, critical: true); CriticalBlow = critical; _result.UsedMagic = true;
        if (first) { SpellTouches(foe, plan, times, damage, jumps: false); Used(id, false, !foe.Alive); SpellWorked(id); CarriedOver?.Invoke(foe, id); }
        return damage;
    }

    // ---- the deeds -------------------------------------------------------------------------------------------

    /// <summary>Whether a foe is worth a deed: nobody masters two arts on creatures far below them.</summary>
    private bool Matches(Foe foe) => foe.Level >= Life.LifeLevel - WillNumbers.Hybrid.LevelsBelow;

    /// <summary>A technique landed. With Will in the weapon it counts toward Spellblade, once for each use.</summary>
    private void CountImbued(Foe foe) { if (!Mirrors && _arts.Imbued(Time) && Counts(foe) && Matches(foe)) Life.Bump(LiveCounters.ImbuedHits); }

    private void WatchMeters() { if (!_bothFull && InFight && !Mirrors && Will >= MaxWill - 1e-6 && Life.Motes >= MaxMotes - 1e-6) _bothFull = true; }

    /// <summary>The fight is over, and its deeds are about to be counted.</summary>
    private void CountHybrid(IEnumerable<Foe> pack)
    {
        if (_bothFull && _result.Won && pack.Any(Matches)) Life.Bump(LiveCounters.WonAtFull); _bothFull = false;
        var both = _arts.RankInBoth; var had = Life.Counter(LiveCounters.RankInBoth); if (both > had) Life.Bump(LiveCounters.RankInBoth, both - had);
    }
}
