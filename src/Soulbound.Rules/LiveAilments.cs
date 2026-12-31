namespace Soulbound.Rules;

/// <summary>
/// Status effects in a played fight, on creatures and on the player alike. <see cref="Ailing"/> knows how they begin and end, spec.status what each does.
/// A creature's body belongs to the caller, so it asks here how fast it may move, whether it can act, and whether it runs.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>The creatures this player did something to that still lasts. What it is belongs to each <see cref="Foe"/> itself.</summary>
    private readonly Dictionary<Foe, Ailing> _ailing = [];
    private readonly Ailing _own = new();
    private readonly object _me = new();
    /// <summary>Whether this player did it.</summary>
    public bool Did(Ailment it) => it.Whose == _me;
    private double _wardLeft, _wardUntil;

    /// <summary>An effect has begun on a foe, or on the player when the foe is null.</summary>
    public event Action<Foe?, string>? Struck;
    /// <summary>An effect hurt a foe again, or the player when the foe is null.</summary>
    public event Action<Foe?, string, double>? Harmed;

    private StatusSpec Status => Spec.Status;
    /// <summary>The time by which creatures suffer. Alone it is the player's own. Several players have one between them.</summary>
    private double FoesTime => Time - (Shared?.Ahead ?? 0);

    // ---- creatures --------------------------------------------------------------------

    /// <summary>The effects on a foe, by when they began.</summary>
    public IReadOnlyCollection<string> Ails(Foe foe) => foe.Ailing is { } a ? a.Running.Keys : [];
    public bool Burning(Foe foe) => Ails(foe).Contains("burn");
    /// <summary>How fast a foe still moves, and how fast it still attacks, against 1.</summary>
    public double Moves(Foe foe) => foe.Ailing is { } a ? a.Moves(Status) : 1;
    public double Acts(Foe foe) => foe.Ailing is { } a ? a.Acts(Status) : 1;
    /// <summary>For how many seconds a foe can't act.</summary>
    public double HelplessFor(Foe foe) => foe.Ailing is { } a ? a.HelplessFor(Status, FoesTime) : 0;
    public bool Flees(Foe foe) => foe.Ailing is { } a && a.Flees(Status);

    /// <summary>Put an effect on a foe. False if it does nothing to this one, or not again so soon.</summary>
    public bool Inflict(Foe foe, string effect, double power = 0, int stacks = 1, double longer = 1, double? seconds = null)
    {
        var def = Status.Effects[effect]; if (!foe.Fights || Fallen || def.NotOn.Contains(foe.Def.Tier)) return false;
        Join(foe); var a = _ailing[foe] = foe.Ailing ??= new Ailing(); var anew = !a.Has(effect);
        if (a.Begin(Status, effect, FoesTime, power, stacks, longer * (def.Control ? Status.ControlOnTier.GetValueOrDefault(foe.Def.Tier, 1) : 1), length: seconds, whose: _me) <= 0) return false;
        if (Shared is not null && anew) a.Running[effect].Since = FoesTime;
        if (def.Helpless) foe.NextAttack = Math.Max(foe.NextAttack, a.Running[effect].Until + (Shared?.Ahead ?? 0));
        if (effect is "poison" or "rot") CountInfected(foe); Struck?.Invoke(foe, effect);
        return true;
    }

    /// <summary>A skill throws a foe off balance. It counts as control, on the same timer. Returns for how many seconds the foe can't strike, or 0 if it stands firm.</summary>
    private double Throw(Foe foe)
    {
        if (!foe.Fights) return 0;
        var held = (_ailing[foe] = foe.Ailing ??= new Ailing()).Stagger(Status, FoesTime, Live.StaggerSeconds); if (held > 0) foe.NextAttack = Math.Max(foe.NextAttack, Time + held);
        return held;
    }

    /// <summary>What a skill does to a foe besides hurting it. <paramref name="power"/> is that of the whole hit.</summary>
    private void Inflict(Foe foe, SkillDef skill, double power) { if (skill.Inflicts is { } i && foe.Fights) Inflict(foe, i.Status, power * i.Share, i.Stacks); }
    /// <summary>How much of a skill's power lands at once.</summary>
    private static double AtOnce(SkillDef skill) => 1 - (skill.Inflicts?.Share ?? 0);

    // ---- the player -------------------------------------------------------------------------

    /// <summary>The effects on the player, with the seconds each still lasts.</summary>
    public IReadOnlyList<(string Effect, double Seconds)> OwnAils => [.. _own.Running.Select(r => (r.Key, Math.Max(0, Status.Effects[r.Key].Harms ? r.Value.Next + r.Value.Left - 1 - Time : r.Value.Until - Time)))];
    /// <summary>The player can't act.</summary>
    public bool Helpless => _own.HelplessFor(Status, Time) > 0;
    /// <summary>The player can't leave the spot.</summary>
    public bool Rooted => _own.Moves(Status) <= 0;
    /// <summary>Fear moves the player away from this creature.</summary>
    public Foe? RunsFrom => _own.Running.Where(r => Status.Effects[r.Key].Flees).Select(r => r.Value.By).FirstOrDefault();
    /// <summary>How fast effects let the player move, whatever else they are doing.</summary>
    public double Freedom => _own.Moves(Status);
    private bool Stuck => Fallen || Helpless;

    /// <summary>Put an effect on the player.</summary>
    public bool Suffer(string effect, double power = 0, int stacks = 1, Foe? by = null, double? seconds = null)
    {
        var fear = Status.Effects[effect].Flees; if (fear && NoFear) return false;
        if (Fallen || Untouchable || NothingHurts || Lasting(effect, by) is not (> 0 and var lasts) || _own.Begin(Status, effect, Time, power * lasts, stacks, length: (seconds ?? Status.Effects[effect].Seconds) * lasts, by: by) <= 0) return false;
        if (Status.Effects[effect].Helpless) LoseHold();
        if (fear) Frightened(); Struck?.Invoke(null, effect);
        return true;
    }

    /// <summary>Whatever the hands were doing is over.</summary>
    private void LoseHold() { StopCasting(); StopTaking(); LowerGuard(); CurrentSwing = null; CurrentTechnique = null; }

    /// <summary>End effects on the player, such as a bleed under a bandage.</summary>
    private void Cure(IEnumerable<string> effects) { foreach (var id in effects) _own.Running.Remove(id); }

    /// <summary>What a creature's blow leaves behind once it has come through. A guard keeps it off.</summary>
    private CreatureInflicts? Leaves(Foe foe, bool melee) => _c.Config.Assumed.LiveCreatures.Inflicts.GetValueOrDefault(foe.Def.Id) is { } i && !(melee && i.OnlySpells) ? i : null;

    /// <summary>A shield of this power takes what comes, for a while. A new one replaces the old if it holds more.</summary>
    public void RaiseWard(double power) { var holds = power * Status.ShieldPerPower * LifeEngine.Derive(Life).AttackScalar; if (holds >= WardLeft) { _wardLeft = holds; _wardUntil = Time + Lasts(Status.ShieldSeconds); } }
    public double WardLeft => Time < _wardUntil ? _wardLeft : 0;
    private double WardTakes(double damage) { var taken = Math.Min(damage, WardLeft); if (taken > 0) _wardLeft -= taken; return taken; }

    /// <summary>Whether a blow goes wide because its striker can't see. The dice are only thrown when it can't.</summary>
    private bool GoesWide(Ailing? a) => a is not null && a.Misses(Status) is > 0 and var chance && _rng.NextDouble() < chance;

    // ---- time -----------------------------------------------------------------------------------

    /// <summary>Something still eats at the player, so the fight isn't over.</summary>
    private bool Hurting => _own.Running.Keys.Any(id => Status.Effects[id].Harms);

    private void AdvanceAilments()
    {
        foreach (var foe in _ailing.Keys.ToList())
        {
            if (foe.Ailing is not { } a) { _ailing.Remove(foe); continue; }
            a.Fade(Status, FoesTime);
            foreach (var id in a.Running.Keys.ToList())
                while (foe.Alive && !Fallen && a.Running.GetValueOrDefault(id) is { Left: > 0 } it && Did(it) && FoesTime >= it.Next)
                {
                    if (it.Left <= 1) a.Running.Remove(id); else { it.Left--; it.Next++; }
                    var damage = Deal(foe, it.Power * it.Stacks, 0, physical: Status.Effects[id].Physical, blow: false, lingers: true); Harmed?.Invoke(foe, id, damage);
                }
            if (!foe.Alive || foe.Marks?.Forgettable(a, FoesTime) == true) foe.Marks = null;
            if (!foe.Alive || foe.Marks is null && a.Forgettable(Status, FoesTime)) { _ailing.Remove(foe); foe.ShakesOff(); }
        }
        _own.Fade(Status, Time);
        foreach (var id in _own.Running.Keys.ToList())
            while (!Fallen && _own.Running.GetValueOrDefault(id) is { Left: > 0 } it && Time >= it.Next)
            {
                if (it.Left <= 1) _own.Running.Remove(id); else { it.Left--; it.Next++; }
                Linger(id, it);
            }
        Outlives(); if (Fallen) _own.Running.Clear();
    }

    /// <summary>An effect hurts the player again. It can kill, but only in a fight.</summary>
    private void Linger(string id, Ailment it) => Linger(id, it.Power * it.Stacks, it.By);
    private void Linger(string id, double power, Foe? by)
    {
        var stats = LifeEngine.Derive(Life); var damage = Formulas.Damage(Spec.Combat, power, by?.Lf ?? 1, Formulas.Mitigation(Spec.Combat, stats.Armor + BoostOf("armor") * stats.AttackScalar, stats.LevelFactor)) * Variance();
        damage = GiftSuffers(id, Resisted(damage, by, TagsOf(id), !Status.Effects[id].Physical)); if (NothingHurts) return;
        damage -= WardTakes(damage); _meldedUntil = 0; Wake();
        damage = GiftLeaves(id, damage); Life.Hp = Math.Max(!InFight || by is not null && KeepsStanding(by, damage) ? 1 : 0, Life.Hp - damage); ThrownOff(); Harmed?.Invoke(null, id, damage);
        if (!InFight) return;
        _lastBlow = Time; _result.DamageTaken += damage; if (id == "burn") _result.FireDamage += damage; if (id == "poison") _result.PoisonDamage += damage; _result.MinHpFraction = Math.Min(_result.MinHpFraction, Life.Hp / stats.MaxHp);
        if (Fallen) Falls(by);
    }

    /// <summary>Any harm would wake it.</summary>
    public bool Sleeps(Foe foe) => foe.Ailing is { } a && a.Running.Keys.Any(id => Status.Effects[id].EndsWhenHurt);
    private void Wake() => Wake(Status, _own, Time);
    /// <summary>Damage wakes a creature, and it acts again at once: its next blow no longer waits for the end of a sleep that is over.</summary>
    private void Wake(Foe foe)
    {
        if (foe.Ailing is not { } a || !Wake(Status, a, FoesTime) || HelplessFor(foe) > 0) return;
        foe.NextAttack = Math.Min(foe.NextAttack, Time); Shared?.Woken.Add(foe);
    }
    internal static bool Wake(StatusSpec s, Ailing a, double now) { var woke = false; foreach (var id in a.Running.Keys.Where(id => s.Effects[id].EndsWhenHurt).ToList()) { a.Running.Remove(id); a.ControlEnds = Math.Min(a.ControlEnds, now); woke = true; } return woke; }

    /// <summary>This fight is over, and what it did goes with it. Others may still be fighting the same creature: sleep or a slow lasts its time for them, but nothing goes on hurting it in the name of a player who has left.</summary>
    private void AilmentsAfterFight()
    {
        foreach (var foe in _ailing.Keys) if (Shared is null) { foe.ShakesOff(); foe.Marks = null; } else if (foe.Ailing is { } a) foreach (var id in a.Running.Where(r => Did(r.Value) && Status.Effects[r.Key].Harms).Select(r => r.Key).ToList()) a.Running.Remove(id);
        _ailing.Clear();
    }
}
