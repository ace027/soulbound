namespace Soulbound.Rules;

/// <summary>What one use of a technique does, and as which skill it counts.</summary>
/// <param name="Id">The skill it counts for.</param>
/// <param name="Around">It reaches everybody in <see cref="TechniquePlan.Meters"/>, whichever way they stand.</param>
public sealed record FormUse(string Id, TechniquePlan Plan, bool Around = false)
{
    /// <summary>What it does to whoever it hits, besides what its intents do.</summary>
    public IReadOnlyList<PlannedStatus> Statuses { get; init; } = [];
    /// <summary>Its hits are arrows that leave one after another.</summary>
    public bool Shoots { get; init; }
    /// <summary>It throws something out of the bag.</summary>
    public bool Throws { get; init; }
}

/// <summary>
/// Battle Will in the played game: techniques built from a form and intents, stances, Surge, Will in the weapon, pressure, and cutting spells. <see cref="WillArts"/> has the rules, will.json the numbers.
/// The caller says who a technique is aimed at and when the hand gets there, as with every strike. Whoever else it reaches is found here, through <see cref="Ground"/>.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>Another hit of a technique, on its way.</summary>
    private sealed class LaterHit { public Bound With = Bound.Alone; public string Id = ""; public Foe Foe = null!; public double At, Power; }
    /// <summary>A projection on its way.</summary>
    private sealed class WillWave { public string Id = ""; public Bound With = Bound.Alone; public double Leaves, X, Y, Z, WayX, WayZ; public Foe? Aimed; public HashSet<Foe> Met = []; public bool Left; }

    private readonly WillArts _arts;
    private string? _stance;
    private bool _stanceCounted;
    private double _steadyUntil = double.NegativeInfinity, _counterWard;
    private readonly List<LaterHit> _later = [];
    private WillWave? _wave;
    /// <summary>Creatures that run from this player's pressure, and until when by the player's own time.</summary>
    private readonly Dictionary<Foe, double> _cowed = [];

    private WillSet WillNumbers => _c.Will;
    public WillArts Arts => _arts;

    /// <summary>A technique hurt somebody besides the one it was aimed at, or once more. The last number says for how many seconds it threw them off balance, as <see cref="StrikeThrew"/> does.</summary>
    public event Action<Foe, string, double, double>? AlsoHit;
    /// <summary>A projection leaves the hand and flies that way.</summary>
    public event Action<string, (double X, double Z)>? WaveLeft;
    /// <summary>A stance begins, or with null ends.</summary>
    public event Action<string?>? StanceChanged;
    /// <summary>A Surge begins, or goes on for another half.</summary>
    public event Action? Surged;
    public event Action? ImbuedWeapon;
    /// <summary>A creature feels the player's Will.</summary>
    public event Action<Foe, Pressed>? Felt;
    /// <summary>A creature's spell was cut.</summary>
    public event Action<Foe>? SpellCut;
    /// <summary>Something can now be put on the skill bar. True if it already lies there, because a place was free.</summary>
    public event Action<string, bool>? Offers;
    /// <summary>The soul pulls two ways from now on.</summary>
    public event Action? BecameDivided;

    // ---- techniques ---------------------------------------------------------------------------------

    /// <summary>The weapon family that Will flows through. A shield counts only where the weapon doesn't favor the intents.</summary>
    public string WillFamily => Outfit.Unarmed(Life) ? "unarmed" : Life.Belongings is null ? "" : Weapon.Family;
    private string FamilyFor(WillTechnique t) => WillFamily is var own && !WillNumbers.Favors(own, t) && Outfit.Shield(Life) is not null ? "shields" : own;

    /// <summary>What a technique that is made of a form does in this life's hands, or null for every other skill. A skill of the catalog that is one says so here as well, with its own power and reach.</summary>
    public FormUse? FormOf(string id) => WillTechnique.Of(id) is { } t && WillNumbers.Fits(t) ? new(id, PlanOf(t)) : Catalog(id);
    /// <summary>What a technique would do and cost with what is in the hands now.</summary>
    public TechniquePlan PlanOf(WillTechnique t) { var family = FamilyFor(t); return WillNumbers.Plan(Spec.Will, t, family, favorsAll: Powers.FavorsAll(family)); }

    public bool IsStance(string id) => _c.Skills[id].System == "will" && FormOf(id) is { Plan.WillPerSecond: > 0 };
    /// <summary>Whether it flies by itself. The caller only shows it.</summary>
    public bool IsWave(string id) => FormOf(id) is { } f && (f.Shoots || WillNumbers.Forms[f.Plan.Technique.Form].Ranged);
    /// <summary>How far a strike's foe may stand, on top of what any strike may cross.</summary>
    public double StartsFarther(string id) => FormOf(id) is { } f ? f.Plan.Technique.Form == "lunge" ? f.Plan.Meters : IsWave(id) ? Math.Max(0, f.Plan.Meters - Live.StrikeFromMeters) : 0 : 0;
    /// <summary>For how long a skill that needs a block first can still be used after the last one. Forever for every other.</summary>
    public double WindowLeft(string id) => FormOf(id) is { Plan.WithinSeconds: > 0 and var within } ? Math.Max(0, _stoppedAt + within - Time) : double.PositiveInfinity;
    /// <summary>Meters that a strike reaches past an ordinary swing.</summary>
    public double ReachesFarther(string id) => FormOf(id)?.Plan.Reach ?? 0;

    /// <summary>The technique that is being tried out. It has a place of its own on the bar.</summary>
    public string? Trying => Life.Will.Trying;
    public int TimesLanded(string id) => Life.Will.Landed.GetValueOrDefault(id);
    /// <summary>What keeps this life from building a technique, or Ready.</summary>
    public WillUse MayTry(WillTechnique t) => !WillNumbers.Fits(t) || _arts.CanUse(PlanOf(t), double.PositiveInfinity, Time) == WillUse.NoBody ? WillUse.NoBody : WillNumbers.RankFor(t) > _arts.Rank ? WillUse.Rank : WillUse.Ready;
    /// <summary>Take up a technique to try out, or none. Only in peace.</summary>
    public bool Try(WillTechnique? t)
    {
        if (!AtPeace || t is not null && (MayTry(t) != WillUse.Ready || Life.Skills.ContainsKey(t.Id))) return false;
        Life.Will.Trying = t?.Id; return true;
    }

    private SkillUse StartForm(FormUse form, IReadOnlyCollection<Foe> reached)
    {
        var (id, plan) = (form.Id, form.Plan); if (plan.WillPerSecond > 0) return TakeStance(id, plan);
        if (Stuck || Time < _busyUntil || Dodging) return SkillUse.Busy;
        if (plan.WithinSeconds > 0 && Time - _stoppedAt > plan.WithinSeconds) return SkillUse.NoBlock;
        if (Lacks(id) is { } lacks) return lacks;
        if (reached.FirstOrDefault(f => f.Alive) is not { } foe) return SkillUse.NoTarget;
        if (!CanPay(id)) return SkillUse.NotEnoughWill; if (OathStopsStrike(id)) return SkillUse.Oath;
        DoesHarm(); LowerGuard(); Pay(id); CurrentSwing = null; BeginBlow(); if (plan.WithinSeconds > 0) { _stoppedAt = double.NegativeInfinity; _counterWard = plan.Wards; }
        // Swift for free waits for a technique that hasn't got it. One that cuts a spell is as quick as can be already.
        var cuts = plan.CutsSpells && WeaponImbued && foe.Casting && !IsWave(id); var sooner = !cuts && !plan.Technique.Intents.Contains("swift") && _way.FreeSwift() ? 1 - WillNumbers.Intents["swift"].Sooner : 1; if (sooner < 1) GiftStirred?.Invoke("momentum");
        var seconds = Math.Max(0.1, StrikeSeconds(id) - plan.Sooner) * sooner / _own.Acts(Status); _busyUntil = Time + seconds; if (plan.SteadySeconds > 0) _steadyUntil = _busyUntil + plan.SteadySeconds;
        CurrentTechnique = new Technique(id, seconds) { LandsIn = cuts ? WillNumbers.Imbuing.StrikesCastersInSeconds : null, Sooner = sooner };
        if (form.Shoots) Draws(form, foe, seconds);
        else if (IsWave(id))
        {
            var (x, y, z) = Ground?.Me ?? default; var to = Ground?.At(foe) ?? (0, 0, 1); var (wx, wz) = (to.Item1 - x, to.Item3 - z); var far = Math.Max(1e-6, Math.Sqrt(wx * wx + wz * wz));
            _wave = new() { Id = id, Leaves = Time + seconds * Live.WaveLeavesAt, X = x, Y = y, Z = z, WayX = wx / far, WayZ = wz / far, Aimed = foe };
        }
        return SkillUse.Started;
    }

    /// <summary>A technique made of a form reaches the one it was aimed at.</summary>
    private double FormLands(Foe foe, Technique strike, FormUse form, double offFace)
    {
        var plan = form.Plan; List<Foe> all = [foe];
        if ((plan.Everyone || form.Around) && Ground is { } ground)
        {
            var me = ground.Me; var at = ground.At(foe); var meters = (plan.Meters > 0 ? plan.Meters : Live.SwingMeters + Reach) + plan.Reach;
            all.AddRange(Near(me, meters).Where(f => f != foe && (form.Around || Between(at, ground.At(f), me) <= plan.Degrees / 2)));
        }
        var with = Binds(form.Id, plan.Power); if (Fallen) return 0; var damage = Hit(form, foe, true, offFace, out var threw, with, critical: c => strike.Critical = c);
        foreach (var other in all.Skip(1)) { var hurt = Hit(form, other, false, 0, out var off, with); if (hurt > 0) AlsoHit?.Invoke(other, form.Id, hurt, off); }
        for (var i = 1; i < plan.Hits; i++) foreach (var who in all) _later.Add(new() { Id = form.Id, Foe = who, At = Time + i * WillNumbers.Forms[plan.Technique.Form].Seconds, Power = plan.PerHit, With = with });
        LandedOnce(form, foe, !foe.Alive); WearWeapon(strike.Seconds); _result.Ranged = false; StrikeThrew = threw;
        return damage;
    }

    /// <summary>The first hit of a technique on one foe, with all it does besides hurting. Only the <paramref name="first"/> foe gives Will.</summary>
    private double Hit(FormUse form, Foe foe, bool first, double offFace, out double threw, Bound with, Action<bool>? critical = null)
    {
        threw = 0; if (!foe.Alive) return 0; Join(foe); if (GoesWide(_own)) return 0;
        var plan = form.Plan; var casts = foe.Casting; var damage = Deal(foe, plan.PerHit * with.Scale, first ? 1 : 0, pierces: plan.IgnoresArmor, offFace: offFace, shot: form.Shoots, skilled: Skilled, ends: Ends(form.Id, foe)); critical?.Invoke(CriticalBlow); AlsoDoes(form, foe);
        if (plan.Bleeds > 0 && foe.Fights) Inflict(foe, "bleed", plan.Bleeds * with.Scale);
        if (plan.Staggers) threw = Throw(foe);
        if (casts && plan.CutsSpells && foe.Fights && _arts.Cut(plan, _arts.NeedsFor(foe.Def), MetersTo(foe), foe.Ailing ??= new(), Time, FoesTime))
        {
            _ailing[foe] = foe.Ailing; threw = Math.Max(threw, WillNumbers.Imbuing.CutSeconds); foe.Casting = false;
            foe.NextAttack = Math.Max(foe.NextAttack, Time + Assumed.CreatureAttackIntervalSeconds / Acts(foe)); SpellCut?.Invoke(foe); OathCounts(OathCount.WeaveCut);
        }
        if (damage > 0) damage += GiftRepeats(foe, plan.PerHit * with.Scale, plan.IgnoresArmor);   // only the blow comes twice, the spell on it was paid for once
        return damage + SpellLands(foe, with, plan.PerHit / plan.Power, first);
    }

    /// <summary>What Proficiency adds to a technique, in the Skill bucket.</summary>
    private double Skilled => _arts.PowerOf(WillFamily) - 1;
    private double MetersTo(Foe foe) { if (Ground is not { } g) return 0; var (a, b) = (g.Me, g.At(foe)); return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)); }
    /// <summary>The angle between two places, seen from a third.</summary>
    private static double Between((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) from)
    {
        var off = Math.Abs(Math.Atan2(a.X - from.X, a.Z - from.Z) - Math.Atan2(b.X - from.X, b.Z - from.Z)) * 180 / Math.PI; return off > 180 ? 360 - off : off;
    }

    /// <summary>A technique has done its work: it counts for its mastery, wakes the Will that armor holds, and after some uses a built one is a skill to keep.</summary>
    private void LandedOnce(FormUse form, Foe? foe = null, bool finished = false)
    {
        CountUse(form.Id, finished); if (foe is not null) CountImbued(foe); if (_arts.WillFromArmor(form.Plan.Technique) is > 0 and var more) AddWill(more);
        if (!WillTechnique.IsBuilt(form.Id)) return; _arts.Landed(form.Plan.Technique);
        if (Trying != form.Id || TimesLanded(form.Id) < WillNumbers.SavedAfter) return;
        Life.Will.Trying = null; if (!Life.Skills.ContainsKey(form.Id)) Life.Skills[form.Id] = new SkillState { Id = form.Id, LastUsedMinute = Life.ClockMinutes }; Learned?.Invoke([form.Id]);
    }

    // ---- stances ---------------------------------------------------------------------------------------

    /// <summary>The stance the player stands in, or null.</summary>
    public string? Stance => _stance;
    private TechniquePlan? Stands => _stance is { } id ? FormOf(id)?.Plan : null;

    private SkillUse TakeStance(string id, TechniquePlan plan)
    {
        if (Stuck || Dodging) return SkillUse.Busy;
        if (_stance == id) { LeaveStance(); return SkillUse.Started; }
        if (!InFight) return SkillUse.NoTarget;
        if (_arts.CanUse(plan, Will, Time, built: false) != WillUse.Ready) return SkillUse.NotEnoughWill; if (OathStopsTechnique(strikes: false)) return SkillUse.Oath;
        _stance = id; _stanceCounted = false; StanceChanged?.Invoke(id); return SkillUse.Started;
    }
    public void LeaveStance() { if (_stance is null) return; _stance = null; StanceChanged?.Invoke(null); }

    /// <summary>A blow was struck or taken in the stance, so it was of use. It counts once each time it is taken.</summary>
    private void StanceServes() { if (_stance is { } id && !_stanceCounted && FormOf(id) is { } form) { _stanceCounted = true; LandedOnce(form); } }

    /// <summary>What a swing is worth in the stance.</summary>
    private Swing InStance(Swing s)
    {
        if (Stands is not { } t) return s; var all = t.Technique.Intents.Select(i => WillNumbers.Intents[i]); var last = s.Step == Live.SwingSeconds.Length - 1 && !s.Counter && !s.Heavy;
        return s with { Bleeds = Math.Max(s.Bleeds, s.Power * all.Sum(i => i.Bleeds)), Staggers = s.Staggers || last && t.Staggers, Pierces = Math.Max(s.Pierces, t.IgnoresArmor) };
    }

    /// <summary>What a blow is multiplied by, for a stance or a counter that wards. A raised guard doesn't add to it: the better one counts.</summary>
    private double Wards(double guard)
    {
        var ward = Stands?.Wards ?? 0; if (_counterWard > ward) { ward = _counterWard; } _counterWard = 0;
        return Math.Min(guard, 1 - ward);
    }

    /// <summary>Neither thrown off balance nor frightened: in a stance of steel, and for a while after a technique with it.</summary>
    public bool Steady => Time < _steadyUntil || Stands is { SteadySeconds: > 0 };
    private bool NoFear => Steady || _arts.Fearless(Will / MaxWill);

    // ---- Surge, and Will in the weapon ---------------------------------------------------------------------

    public bool Surging => _arts.Surging(Time);
    public double SurgeSecondsLeft => _arts.SurgeSecondsLeft(Time);
    public bool WeaponImbued => _arts.Imbued(Time);
    public double ImbuedSecondsLeft => _arts.ImbuedSecondsLeft(Time);

    /// <summary>A whole Surge from a full meter. From rank 4 half a meter is enough for half of one.</summary>
    private (WillUse Use, double Will, bool Half) SurgeNow() { var (use, will) = _arts.CanSurge(false, Will, MaxWill, Time); if (use == WillUse.Ready) return (use, will, false); var (half, less) = _arts.CanSurge(true, Will, MaxWill, Time); return half is WillUse.Rank ? (use, will, false) : (half, less, true); }

    private SkillUse StartPlace(string id)
    {
        if (Stuck) return SkillUse.Busy;
        if (id == WillPlaces.Imbue) { if (_arts.CanImbue(Will) == WillUse.Ready && OathStopsTechnique(strikes: false)) return SkillUse.Oath; var spent = _arts.Imbue(Will, Time); if (spent <= 0) return SkillUse.NotEnoughWill; Will -= spent; ImbuedWeapon?.Invoke(); return SkillUse.Started; }
        var (use, _, half) = SurgeNow(); if (use != WillUse.Ready) return use == WillUse.Wait ? SkillUse.NotReady : SkillUse.NotEnoughWill; if (OathStopsTechnique(strikes: false)) return SkillUse.Oath;
        Will -= _arts.Surge(half, Will, MaxWill, Time); Life.Motes = Math.Max(Life.Motes, Math.Min(MaxMotes, Life.Motes + _arts.SurgeFillsCore(half) * MaxMotes)); Surged?.Invoke(); return SkillUse.Started;
    }

    private static bool IsPlace(string id) => id is WillPlaces.Surge or WillPlaces.Imbue;
    /// <summary>Whether this life may put it on the bar.</summary>
    private bool HasPlace(string id) => (id == WillPlaces.Surge ? _arts.CanSurge(false, double.PositiveInfinity, 1, double.PositiveInfinity).Use : _arts.CanImbue(double.PositiveInfinity)) == WillUse.Ready;

    /// <summary>What has come within this life's reach is said once, and lies on the bar if a place is free. It never pushes a skill off.</summary>
    private void OffersWill()
    {
        foreach (var id in WillPlaces.All)
            if (HasPlace(id) && Life.Will.Told.Add(id))
            {
                var bar = Usable; var fits = !bar.Contains(id) && bar.Count < Places; if (fits) { var order = bar.ToList(); order.Add(id); Life.BarOrder.Clear(); Life.BarOrder.AddRange(order); }
                Offers?.Invoke(id, fits);
            }
        if (_arts.Divided && Life.Will.Told.Add("divided")) BecameDivided?.Invoke();
    }

    /// <summary>What a skill of Will costs now.</summary>
    private double PriceOfWill(string id) => id switch
    {
        WillPlaces.Surge => SurgeNow().Will, WillPlaces.Imbue => WillNumbers.Imbuing.Will,
        _ when Surging && !IsCry(id) => 0,
        _ => FormOf(id) is { Plan: var p } ? Math.Max(Body.WillAfterParry(p.Will, Time - _parriedAt), p.WillPerSecond) : Body.WillAfterParry(Formulas.WillCost(Spec.Will, _c.Skills[id].Power ?? 0), Time - _parriedAt)
    };

    // ---- pressure -----------------------------------------------------------------------------------------------

    /// <summary>It runs from this pressure and does nothing else.</summary>
    public bool Cowed(Foe foe) => FoesTime < foe.CowedUntil;

    private void Presses()
    {
        if (!InFight || Will <= 0 || !_arts.Presses(Will / MaxWill)) return;
        foreach (var foe in _foes.Where(f => f.Fights && f.Person is null).ToList())
            switch (_arts.On(foe.Def.Tier, foe.Level, foe.Hp / foe.MaxHp, MetersTo(foe), true))
            {
                case Pressed.Hesitates: foe.NextAttack = Math.Max(foe.NextAttack, Time) + WillNumbers.Pressure.HesitateSeconds; Felt?.Invoke(foe, Pressed.Hesitates); break;
                case Pressed.Flees: _cowed[foe] = Time + WillNumbers.Pressure.FleeSeconds; foe.CowedUntil = FoesTime + WillNumbers.Pressure.FleeSeconds; foe.NextAttack = Math.Max(foe.NextAttack, _cowed[foe]); Felt?.Invoke(foe, Pressed.Flees); break;
            }
    }

    // ---- gaining and losing Will ----------------------------------------------------------------------------------

    /// <summary>Will that a fight gives: more or less of it by race and by a soul that pulls two ways.</summary>
    private void GainWill(double amount) { if (amount > 0) AddWill(amount * _arts.Drive); }
    /// <summary>The same, where that is counted already.</summary>
    private void AddWill(double amount)
    {
        var low = Life.Hp / LifeEngine.Derive(Life).MaxHp < Spec.Will.LowHpThreshold ? Spec.Will.LowHpMultiplier : 1;
        Will = Math.Min(MaxWill, Will + amount * low * (LifeEngine.IsDriftTouched(Life) ? Live.DriftTouchedWillMultiplier : 1) * Kindred);
    }

    /// <summary>A fight begins.</summary>
    private void WillWakes() { _arts.BeginFight(); Will = Math.Max(Will, _arts.StartsWith * MaxWill); }

    /// <summary>Fear takes hold of the player.</summary>
    private void Frightened() => Will = Math.Max(0, Will - _arts.LostToFear(Will / MaxWill));

    private double WeaponAffinity => Life.Lifetime.GetValueOrDefault("melee") + Life.Lifetime.GetValueOrDefault("ranged");
    /// <summary>What a fight taught the hands that fought it. <paramref name="before"/> is what they knew when its deeds were counted.</summary>
    private void LearnsWeapon(double before) { if (WillFamily is { Length: > 0 } family) _arts.Learn(family, WeaponAffinity - before); }

    // ---- time ------------------------------------------------------------------------------------------------------

    private void AdvanceWill(double seconds)
    {
        WatchMeters();
        if (_counterWard > 0 && !InFight) _counterWard = 0;
        if (_stance is not null && (!InFight || Fallen)) LeaveStance();
        if (Mirrors) { if (_wave is { } shown && Time >= shown.Leaves) { _wave = null; if (CurrentTechnique?.Id == shown.Id) WaveLeft?.Invoke(shown.Id, (shown.WayX, shown.WayZ)); } ArrowsFly(); return; }   // whom it meets, the region says
        if (Stands is { } stance && !Surging) { Will = Math.Max(0, Will - stance.WillPerSecond * seconds); if (Will <= 0) LeaveStance(); }
        if (Fallen) { _later.Clear(); _arrows.Clear(); _wave = null; return; }
        if (InFight && _arts.WillFrom(_foes.Where(f => f.Fights && f.Person is null && MetersTo(f) <= WillNumbers.Gains.StrongerFoeMeters).Select(f => (f.Def.Tier, f.Level))) is > 0 and var strong) AddWill(strong * seconds);
        for (var i = 0; i < _later.Count; i++)
        {
            var h = _later[i]; if (Time < h.At) continue; _later.RemoveAt(i--); if (!h.Foe.Fights || Helpless || MetersTo(h.Foe) > Math.Max(Live.SwingMeters + Reach, FormOf(h.Id)?.Plan is { Everyone: true } wide ? wide.Meters : 0) + Live.LaterHitSlack) continue;
            var form = FormOf(h.Id)?.Plan; var pierces = form?.IgnoresArmor ?? 0; var damage = Deal(h.Foe, h.Power * h.With.Scale, 0, blow: false, pierces: pierces, skilled: Skilled); if (damage > 0) damage += GiftRepeats(h.Foe, h.Power * h.With.Scale, pierces);
            damage += SpellLands(h.Foe, h.With, form is { } p ? p.PerHit / p.Power : 0, false); if (damage > 0) AlsoHit?.Invoke(h.Foe, h.Id, damage, 0);
        }
        if (_wave is not null) WaveFlies(_wave); ArrowsFly();
        Presses(); foreach (var (foe, until) in _cowed) if (Time >= until || !foe.Alive) Recovers(foe);
    }

    private void Recovers(Foe foe) { _cowed.Remove(foe); if (foe.CowedUntil <= FoesTime || Shared is null) foe.CowedUntil = double.NegativeInfinity; }
    /// <summary>The fight is over, and with it what was still on its way.</summary>
    private void WillRests() { LeaveStance(); _later.Clear(); _arrows.Clear(); _wave = null; _counterWard = 0; foreach (var foe in _cowed.Keys) Recovers(foe); if (!Fallen) OffersWill(); }

    private void WaveFlies(WillWave w)
    {
        if (!w.Left)
        {
            if (Time < w.Leaves) { if (CurrentTechnique?.Id != w.Id) _wave = null; return; }
            w.Left = true; if (FormOf(w.Id) is { } flies) w.With = Binds(w.Id, flies.Plan.Power); if (Fallen) { _wave = null; return; } WaveLeft?.Invoke(w.Id, (w.WayX, w.WayZ)); if (CurrentTechnique is { } strike) strike.Landed = true;
        }
        if (FormOf(w.Id) is not { } form) { _wave = null; return; }
        var def = WillNumbers.Forms[form.Plan.Technique.Form]; var most = def.Meters + form.Plan.Reach; var gone = (Time - w.Leaves) / def.Seconds * def.Meters; var front = Math.Min(gone, most);
        IEnumerable<Foe> met = Ground is { } g ? Near((w.X, w.Y, w.Z), most).Where(f => { var at = g.At(f); var (x, z) = (at.X - w.X, at.Z - w.Z); var along = x * w.WayX + z * w.WayZ; return along >= 0 && along <= front && Math.Abs(x * w.WayZ - z * w.WayX) <= def.Wide / 2 + Live.WaveSlack; }) : w.Aimed is { Fights: true } a ? [a] : [];
        foreach (var foe in met.Where(f => !w.Met.Contains(f)).ToList())
        {
            var first = w.Met.Count == 0; w.Met.Add(foe); var damage = Hit(form, foe, first, 0, out var threw, w.With); _result.Ranged = true; if (first) { _result.RangedHits++; LandedOnce(form, foe, !foe.Alive); WearWeapon(Assumed.PlayerAttackIntervalSeconds); }
            if (damage > 0) AlsoHit?.Invoke(foe, form.Id, damage, threw);
        }
        if (gone >= most) _wave = null;
    }

    /// <summary>A mirror shows what the region says of a Surge, Will in the weapon and the stance.</summary>
    private void ShowWill(Within w)
    {
        _arts.Show(w.Surge > 0 ? Time + w.Surge : Math.Min(_arts.SurgeEnds, Time), Time + w.Imbued);
        if (_stance == w.Stance) return; _stance = w.Stance is { } id && FormOf(id) is not null ? id : null; StanceChanged?.Invoke(_stance);
    }
    private void ReplaceWill(LiveCombat before) { AlsoHit = before.AlsoHit; WaveLeft = before.WaveLeft; ArrowLeft = before.ArrowLeft; ThingLeft = before.ThingLeft; StanceChanged = before.StanceChanged; Surged = before.Surged; ImbuedWeapon = before.ImbuedWeapon; Felt = before.Felt; SpellCut = before.SpellCut; Offers = before.Offers; CarriedOver = before.CarriedOver; BecameDivided = before.BecameDivided; }

    private static Bound Keep(Keeper k, Bound b) => new(k.It(b.Scale), k.It(b.Spell), k.It(b.Times));

    private void KeepWill(Keeper k)
    {
        if (k.Since(26)) _bothFull = k.It(_bothFull);
        _arts.Keep(k); _stance = k.It(_stance); if (k.Loading && _stance is { } s && FormOf(s) is null) throw new UnknownContentException(s);
        _stanceCounted = k.It(_stanceCounted); _steadyUntil = k.It(_steadyUntil); _counterWard = k.It(_counterWard);
        k.All(k.Loading ? _later : [.. _later.Where(h => h.Foe.CalledBy is null)], h => { h ??= new(); h.Id = k.Text(h.Id); h.Foe = k.Who(h.Foe); h.At = k.It(h.At); h.Power = k.It(h.Power); if (k.Since(26)) h.With = Keep(k, h.With); return h; });
        _wave = k.Maybe(_wave, w =>
        {
            w ??= new(); w.Id = k.Text(w.Id); w.Leaves = k.It(w.Leaves); w.X = k.It(w.X); w.Y = k.It(w.Y); w.Z = k.It(w.Z); w.WayX = k.It(w.WayX); w.WayZ = k.It(w.WayZ); w.Aimed = k.It(w.Aimed); k.All(w.Met, k.Who); w.Left = k.It(w.Left); if (k.Since(26)) w.With = Keep(k, w.With); return w;
        });
        k.All(_cowed, k.Who, k.It); if (k.Loading) foreach (var (foe, until) in _cowed) foe.CowedUntil = until;
    }
}
