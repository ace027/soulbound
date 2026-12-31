namespace Soulbound.Rules;

/// <summary>What casting and resting are like in the played game. The simulator reads none of this.</summary>
public sealed class CastingAssumed
{
    /// <summary>How many spells of an aspect make it one that the life has used often.</summary>
    public int SpellsPerAspect { get; set; } = 50;
    /// <summary>How often running out of motes counts in an in-game day.</summary>
    public int DryPerDay { get; set; } = 3;
    /// <summary>How long a rest has to last to count, how many count in an in-game day, how far apart two places are at least, and how much faster health and motes come back meanwhile.</summary>
    public double RestSeconds { get; set; } = 20;
    public int RestsPerDay { get; set; } = 4;
    /// <summary>How many rests of an in-game day count for the forms that ask for meditation. For them every one does, at the same place too.</summary>
    public int MeditationsPerDay { get; set; } = 20;
    public double RestApartMeters { get; set; } = 100;
    public double RestTimes { get; set; } = 2;
    /// <summary>How long a chain takes to the next foe.</summary>
    public double ChainSeconds { get; set; } = 0.15;
}

/// <summary>
/// The magic skills of the catalog in a played fight, with the deeds that earn them: Spell Focus, Mana Recovery, Meditation, Elemental Affinity, and what the first spells grow into. general-skills.json says what each does, and <see cref="GeneralPowers"/> puts them together.
/// Resting is here too. It is for everybody. The rest of <see cref="LiveCombat"/> asks in one line each.
/// </summary>
public sealed partial class LiveCombat
{
    private const string WindWalker = "wind_walker", ShadowStep = "shadow_step";
    private CastingAssumed CastRules => _c.Config.Assumed.Casting;

    // ---- the pace and the price of a spell --------------------------------------------------------------

    /// <summary>With Quick Cast the feet go on while a spell takes shape. It is no sprint.</summary>
    public bool CastsWalking => Casting && Powers.WeavesMoving && Shared is null;   // a server checks every step, and doesn't know this one yet

    private double _lastSpellAt = double.NegativeInfinity; private string? _lastWoven;
    /// <summary>The strongest aspect in a spell.</summary>
    private string? LeadsWith(string id) => _c.WeaveOf(id)?.Aspects[0] ?? _c.Skills[id].Aspect;
    /// <summary>What a spell costs with the skills of this life. One of another aspect than the last is cheaper with Elemental Affinity, though never under half of what its weave costs.</summary>
    private double Motes(string id)
    {
        var motes = Woven(id); var own = Outfit.MotesOff(Life, _c.Skills[id].Aspect); if (LeadsWith(id) is not { } aspect) return Math.Max(1, motes - own);
        var since = Time - _lastSpellAt; var with = _c.WeaveOf(id) is { } w ? Gifts.Motes(w, _lastWoven, since) : Powers.Motes(motes, [aspect], _lastWoven, since); return Math.Max(1, Math.Min(motes - own, Math.Max(motes / 2, with - own)));
    }

    /// <summary>A spell was paid for.</summary>
    private void PaidSpell(string id, double motes)
    {
        if (!Mirrors)
        {
            Practised(s => s.CastsFaster > 0 || s.MotesFaster > 0 || s.CoreMore > 0 || s.Combo is not null && _lastWoven is { } last && LeadsWith(id) is { } now && now != last && Time - _lastSpellAt <= s.Combo.Seconds);
            RunsDry();
        }
        _lastAspect = _c.Skills[id].Aspect; _lastWoven = LeadsWith(id); _lastSpellAt = Time;
    }

    // ---- the deeds --------------------------------------------------------------------------------------

    /// <summary>A spell of the player's own did something: it met a foe, healed a hurt body, or stood between the player and a foe. A cast into the air teaches nothing.</summary>
    private void SpellWorked(string id, bool fromItem = false)
    {
        if (fromItem || Mirrors) return; Life.Bump(LiveCounters.SpellsThatWorked);
        if (_c.Skills[id].Aspect is not { } aspect) return; Life.Bump(LiveCounters.SpellsOf(aspect));
        if (Life.Counter(LiveCounters.SpellsOf(aspect)) >= CastRules.SpellsPerAspect) Life.AddDistinct(LiveCounters.AspectsUsed, aspect);
    }

    private bool _dry; private int _dryDay = -1, _dryToday;
    /// <summary>A spell in a fight left less than the cheapest one costs. It counts again only once the Core was more than half full.</summary>
    private void RunsDry()
    {
        if (_dry || !InFight || Gifts.Hollow) return; var least = Life.Skills.Keys.Where(s => IsSpell(s) && !Asleep(s)).Select(MoteCost).DefaultIfEmpty(0).Min(); if (Life.Motes >= least) return;
        _dry = true; if (_dryDay != Today) { _dryDay = Today; _dryToday = 0; } if (_dryToday++ < CastRules.DryPerDay) Life.Bump(LiveCounters.RanDry);
    }

    // ---- rest --------------------------------------------------------------------------------------------

    private double _restsSince = double.NegativeInfinity; private bool _restCounted; private int _restDay = -1, _restsToday; private double _easedAt;
    /// <summary>Where the player has rested today.</summary>
    private readonly List<(double X, double Z)> _restedAt = [];

    /// <summary>The player sits down at a calm place. It gives no safety.</summary>
    public bool Resting() => _restsSince > double.NegativeInfinity;
    /// <summary>How much of a rest that counts is done, from 0 to 1.</summary>
    public double RestShare => Resting() ? Math.Clamp((Time - _restsSince) / CastRules.RestSeconds, 0, 1) : 0;
    /// <summary>Whether this is a calm place: a shrine, a leyline, the player's own house, or the fire of their camp.</summary>
    public bool CalmPlace => OnLeyline || Shrine is not null || RestTimes > 1;
    public bool MayRest => CalmPlace && LeyStill && _leyTo is null && !Resting();
    /// <summary>The rest was long enough. Whether it counted: every place does once in an in-game day, and only a few in all.</summary>
    public event Action<bool>? Rested;

    /// <summary>Sit down and let it all come back. A step or a blow ends it.</summary>
    public bool Rest() { if (!MayRest) return false; LowerGuard(); _restsSince = Time; _restCounted = false; return true; }
    /// <summary>The player got up, or was made to.</summary>
    public void StopResting() => _restsSince = double.NegativeInfinity;

    private void AdvanceRest()
    {
        if (_dry && Life.Motes > MaxMotes / 2) _dry = false;
        if (!InFight && !Mirrors && Time - _easedAt >= 1) { _easedAt = Time; var most = LifeEngine.Derive(Life); if (!Fallen && Powers.Rests > 1 && (Life.Hp < most.MaxHp - 1e-6 || Life.Motes < most.MaxMotes - 1e-6)) Practised(s => s.RestsFaster > 0); }
        if (!Resting()) return; if (!CalmPlace || !LeyStill) { StopResting(); return; }
        if (_restCounted || RestShare < 1) return; _restCounted = true; if (Mirrors) return; if (_restDay != Today) { _restDay = Today; _restsToday = 0; _restedAt.Clear(); }
        var (x, _, z) = Ground?.Me ?? default; var far = CastRules.RestApartMeters; var counts = _restedAt.Count < CastRules.RestsPerDay && !_restedAt.Exists(p => (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z) < far * far);
        if (counts) { _restedAt.Add((x, z)); Life.Bump(LiveCounters.CalmRests); } if (_restsToday++ < CastRules.MeditationsPerDay) Life.Bump(Counters.Meditations);
        if (Shrine is { } shrine && Life.DistinctItems(LiveCounters.ShrinesRestedAt)?.Contains(shrine) != true) { Life.AddDistinct(LiveCounters.ShrinesRestedAt, shrine); Life.Bump(Counters.ShrinesMeditated); }
        Rested?.Invoke(counts); Earns();
    }
    /// <summary>The shrine that the player stands at, or null. The caller sees that, together with <see cref="OnLeyline"/>.</summary>
    public string? Shrine { get; set; }

    /// <summary>How much faster motes and health come back out of a fight.</summary>
    private double Eases => InFight ? 1 : Powers.Rests * (Resting() ? CastRules.RestTimes : 1);
    /// <summary>A house or a camp's fire heals faster by itself. That and sitting down don't multiply: the better counts.</summary>
    private double EasesHealth => Powers.RestsHealth * Math.Max(RestTimes, Resting() ? CastRules.RestTimes : 1);

    // ---- a chain ------------------------------------------------------------------------------------------

    /// <summary>What jumps from one foe to the next, and is on its way.</summary>
    private sealed class Arc { public Foe Foe = null!; public double At, Power, Total; public string Mark = ""; }
    private readonly List<Arc> _arcs = [];
    /// <summary>It jumps from one foe to the next. The caller shows it.</summary>
    public event Action<Foe, Foe>? Arced;

    private void Arcs(Foe from, HitPlan plan, double times)
    {
        if (Ground is not { } ground) return; var struck = new HashSet<Foe> { from };
        for (var i = 0; i < plan.Jumps && Near(ground.At(from), plan.JumpMeters).FirstOrDefault(f => !struck.Contains(f)) is { } next; i++)
        { struck.Add(next); Join(next); _arcs.Add(new() { Foe = next, At = Time + (i + 1) * CastRules.ChainSeconds, Power = plan.AtOnce * times * plan.JumpShare, Total = plan.Total * times * plan.JumpShare, Mark = plan.Mark ?? "" }); Arced?.Invoke(from, next); from = next; }
    }
    /// <summary>The jump arrives. It can set off a reaction, but it jumps no further.</summary>
    private void ArcsLand()
    {
        for (var i = 0; i < _arcs.Count; i++)
        {
            var a = _arcs[i]; if (Time < a.At) continue; _arcs.RemoveAt(i--); if (!a.Foe.Fights || Fallen) continue; Bursts(a.Foe, "chain", a.Power);
            if (a.Foe.Fights && a.Mark != "") MarksIt(a.Foe, a.Mark, a.Total);
        }
    }
    /// <summary>The aspect of a hit meets the mark that is there. Whoever knows Elemental Affinity gets more out of the reaction.</summary>
    private void MarksIt(Foe foe, string? mark, double total)
    {
        if ((foe.Marks ??= new()).Hit(_c, foe.Ailing ??= new(), mark, total, FoesTime) is { } reaction) { React(foe, Powers.Reacts(reaction, total), total); Practised(s => s.Combo is not null); }
        _ailing.TryAdd(foe, foe.Ailing);
    }

    // ---- Mana Barrier -------------------------------------------------------------------------------------

    /// <summary>A shield for everyone near, and not a spell that bursts over foes.</summary>
    public bool IsBarrier(string id) => Grown(id) is { Gives: > 0 };
    /// <summary>A barrier stands. How much health it holds back, and how far it reaches: the caller gives it to whoever is on the player's side there.</summary>
    public event Action<double, double>? Barred;
    /// <summary>What a barrier still holds back for companions and people who are brought along, by who they are.</summary>
    private readonly Dictionary<string, (double Left, double Until)> _covered = [];

    private SkillUse RaiseBarrier(string id, string? charge)
    {
        if (Stuck || Dodging || Time < _busyUntil) return SkillUse.Busy;
        if (charge is null && !CanPay(id)) return SkillUse.NotEnoughMotes; if (OathStopsWeave(id)) return SkillUse.Oath;
        LowerGuard(); if (charge is null) Pay(id); CurrentSwing = null; var times = Ends(id, charge); if (times <= 0 || Fallen) return SkillUse.CameApart; OathWeaves(id, charge is null); Used(id, charge is not null); if (InFight) SpellWorked(id, charge is not null);
        _busyUntil = Time + Number(ManaShield, "seconds"); var plan = Grown(id)!; var holds = plan.Gives * times * PowerOfSpell(_c.Skills[id], charge is not null, heals: true) * Status.ShieldPerPower * LifeEngine.Derive(Life).AttackScalar;
        Covered(holds); Barred?.Invoke(holds, plan.Skill.AreaMeters); return SkillUse.Started;
    }
    /// <summary>A barrier covers the player, their own or an ally's. Two never add up: the stronger holds.</summary>
    public void Covered(double holds) { if (Fallen || holds < WardLeft) return; _wardLeft = holds; _wardUntil = Time + Lasts(Status.ShieldSeconds); Warded?.Invoke(); }
    /// <summary>A barrier covers the player from now on, whoever raised it.</summary>
    public event Action? Warded;
    /// <summary>The same for a companion.</summary>
    public void Cover(Follower beast, double holds) => Cover(beast.Who, holds);
    /// <summary>The same for somebody the player brings along.</summary>
    public void Cover(HeldQuest quest, double holds) => Cover($"quest:{quest.Id}", holds);
    private void Cover(string who, double holds) { if (!_covered.TryGetValue(who, out var has) || has.Until <= Time || holds >= has.Left) _covered[who] = (holds, Time + Lasts(Status.ShieldSeconds)); }
    /// <summary>What is left of a blow on one of them.</summary>
    private double PastCover(string who, double damage)
    {
        if (!_covered.TryGetValue(who, out var has)) return damage; var taken = has.Until <= Time ? 0 : Math.Min(damage, has.Left);
        if (has.Left - taken <= 1e-9 || has.Until <= Time) _covered.Remove(who); else _covered[who] = has with { Left = has.Left - taken }; return damage - taken;
    }

    // ---- Wind Walker --------------------------------------------------------------------------------------

    private GeneralDash Wind => General.ById[WindWalker].Dash!;
    private bool _dashedInAir; private double _glidesUntil = double.NegativeInfinity;
    /// <summary>The body is in the air. The caller says so before a skill is used, and when it lands.</summary>
    public bool Aloft { get => _aloft; set { _aloft = value; if (!value) { _dashedInAir = false; _glidesUntil = double.NegativeInfinity; } } }
    private bool _aloft;
    /// <summary>Whether a skill can be used in the air.</summary>
    public bool WorksAloft(string id) => id == WindWalker && !_dashedInAir && Shared is null;
    /// <summary>How fast a body comes down after a dash in the air, with the jump key held, or null.</summary>
    private double? WindFalls => Time < _glidesUntil ? Wind.Glides.Down / Wind.GlideSeconds : null;
    /// <summary>How fast it goes forward meanwhile, or null where it goes as fast as ever.</summary>
    public double? GlideMeters => _way.GlideFalls is null && Time < _glidesUntil ? Wind.Glides.Forward / Wind.GlideSeconds : null;
    private void Dashed(string id) { if (id != WindWalker || !Aloft) return; _dashedInAir = true; _glidesUntil = Time + LeapSeconds(id) + Wind.GlideSeconds; }

    // ---- Shadow Step ---------------------------------------------------------------------------------------

    private double _stepReadyAt = double.NegativeInfinity;
    /// <summary>The dim place that the player looks at, in plain sight and near enough, or null. The caller knows the ground and says so before the skill is used.</summary>
    public (double X, double Y, double Z)? ShadowAt { get; set; }
    public double StepMeters => General.ById[ShadowStep].Steps!.Meters;
    /// <summary>Whether there is somewhere to step to from here at all, so that the caller need not look for it in vain.</summary>
    public bool StepsNow => Shared is null && Dim && Time >= _stepReadyAt && !Deep && !Fallen && Life.Skills.ContainsKey(ShadowStep) && !Asleep(ShadowStep) && CanPay(ShadowStep);
    /// <summary>The player stands in another place. The caller puts them there.</summary>
    public event Action<(double X, double Y, double Z)>? Stepped;
    private SkillUse StepsThrough()
    {
        if (Stuck || Rooted || Dodging || Time < _busyUntil) return SkillUse.Busy; if (Deep) return SkillUse.InWater;
        if (Time < _stepReadyAt) return SkillUse.NotReady; if (!Dim || ShadowAt is not { } to) return SkillUse.TooBright; if (!CanPay(ShadowStep)) return SkillUse.NotEnoughMotes;
        LowerGuard(); Pay(ShadowStep); CurrentSwing = null; if (ComesApart(ShadowStep)) return SkillUse.CameApart; CountUse(ShadowStep);
        _busyUntil = Time + Number(ShadowMeld, "seconds"); _stepReadyAt = Time + Number(TacticalRetreat, "againSeconds"); ShadowAt = null; Stepped?.Invoke(to); return SkillUse.Started;
    }

    private void ReplaceCasting(LiveCombat before) { Rested = before.Rested; Arced = before.Arced; Barred = before.Barred; Warded = before.Warded; Stepped = before.Stepped; }

    private void KeepCasting(Keeper k)
    {
        _lastSpellAt = k.It(_lastSpellAt); _lastWoven = k.It(_lastWoven); _dry = k.It(_dry); _dryDay = k.It(_dryDay); _dryToday = k.It(_dryToday); _restsSince = k.It(_restsSince); _restCounted = k.It(_restCounted); _restDay = k.It(_restDay); _easedAt = k.It(_easedAt); Shrine = k.It(Shrine); _restsToday = k.It(_restsToday);
        k.All(_restedAt, p => (k.It(p.X), k.It(p.Z))); k.All(k.Loading ? _arcs : [.. _arcs.Where(a => a.Foe.CalledBy is null)], a => { a ??= new(); a.Foe = k.Who(a.Foe); a.At = k.It(a.At); a.Power = k.It(a.Power); a.Total = k.It(a.Total); a.Mark = k.Text(a.Mark); return a; });
        k.All(_covered, k.Text, v => (k.It(v.Left), k.It(v.Until))); _aloft = k.It(_aloft); _dashedInAir = k.It(_dashedInAir); _glidesUntil = k.It(_glidesUntil); _stepReadyAt = k.It(_stepReadyAt);
    }
}
