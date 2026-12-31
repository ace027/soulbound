namespace Soulbound.Rules;

/// <summary>What pressing the birthright button would do right now.</summary>
public enum GiftUse { None, NotReady, NoTarget, Mark, Duel, SetAnchor, ReturnToAnchor, Blink, Swap, Rewind, Hands, Dice, GiveBack, Order, Doors }

/// <summary>What Loaded Dice wait for.</summary>
public enum LuckFor { Nothing, Hit, Drop, Tame }

/// <summary>
/// The birthright in a played fight. Every number comes from birthrights.json or assumed.birthrights.
/// The ones that move the player only say when and how far: the caller knows the ground, and calls <see cref="UseGift"/> once the move has worked.
/// </summary>
public sealed partial class LiveCombat
{
    private const double SampleSeconds = 0.1;
    private readonly HashSet<Foe> _provoked = [];
    private readonly Dictionary<string, int> _hitsByType = [];
    private readonly List<(double Time, double Hp)> _past = [];
    private double _giftReadyAt, _duelUntil, _anchorUntil, _borrowedUntil, _unpractised;
    private int _momentum;
    private bool _secondWindUsed, _borrowedFall;
    private string? _borrowedFrom;   // empty for a fall
    private Foe? _lastStriker, _duel;

    /// <summary>A passive birthright has just done something worth showing.</summary>
    public event Action<string>? GiftStirred;

    public BirthrightDef? Gift => Life.Birthright is { } b ? _c.Birthrights[b.Id] : null;
    public bool Holds(string birthright) => Life.Birthright?.Id == birthright && !Gifts.Rests;
    public double GiftReadyIn => Math.Max(0, (GiftCharges > 1 ? Math.Min(_giftReadyAt, _giftAgainAt) : _giftReadyAt) - Time);
    /// <summary>How often a birthright can be used before it has to rest, and how many of these are ready.</summary>
    public int GiftCharges => Holds("blink") ? _way.BlinkCharges : 1;
    public int GiftChargesReady => (_giftReadyAt <= Time ? 1 : 0) + (GiftCharges > 1 && _giftAgainAt <= Time ? 1 : 0);
    /// <summary>The foe a Grudgebearer has marked.</summary>
    public Foe? Marked { get; private set; }
    public Foe? DuelWith => _duel is { Alive: true } && Time < _duelUntil ? _duel : null;
    public double DuelSecondsLeft => DuelWith is null ? 0 : _duelUntil - Time;
    public double AnchorSecondsLeft => Math.Max(0, _anchorUntil - Time);
    /// <summary>Past the blow that should have ended this life, on Borrowed Time.</summary>
    public bool Borrowing => _borrowedFrom is not null;
    public double BorrowedSecondsLeft => Borrowing ? Math.Max(0, _borrowedUntil - Time) : 0;
    public double SprintMultiplier => (Holds("fleetfoot") ? Value("speedMultiplier") : 1) * Powers.Sprints;
    public int Jumps => Holds("featherstep") ? (int)Value("jumps") : 1;
    public double RevivalWindowSeconds => Spec.Time.RevivalWindowRealMinutes * 60 * (Holds("stubborn_heart") ? Value("windowMultiplier") : 1) * (_borrowedFall ? _c.Birthrights["borrowed_time"].Values["windowMultiplier"] : 1);

    /// <summary>A number of the birthright this life holds.</summary>
    public double Value(string name) => Gift!.Values[name];
    private BirthrightsAssumed Test => _c.Config.Assumed.Birthrights;

    /// <summary>Wild beasts leave a Beast Friend alone until it strikes them. One that was befriended stays a friend, whatever happens.</summary>
    public bool LeavesAlone(Foe foe) => IsFriend(foe) || !_provoked.Contains(foe) && (Holds("beast_friend") && foe.Def.Tags.Contains("beast") || KinTo(foe));

    // ---- the button ------------------------------------------------------------

    /// <summary>What the button would do. <paramref name="target"/> is the creature the player means, for those that need one.</summary>
    public GiftUse NextGift(Foe? target)
    {
        if (Fallen || Gift is not { Active: true } gift) return GiftUse.None;
        if (gift.Id == "anchor_point" && AnchorSecondsLeft > 0) return GiftUse.ReturnToAnchor;
        if (GiftReadyIn > 0) return GiftUse.NotReady;
        var alive = target is { Alive: true };
        return gift.Id switch
        {
            "grudgebearer" => _lastStriker is { Alive: true } ? GiftUse.Mark : GiftUse.NoTarget,
            "duelists_call" => alive ? GiftUse.Duel : GiftUse.NoTarget,
            "swap" => alive ? GiftUse.Swap : GiftUse.NoTarget,
            "anchor_point" => GiftUse.SetAnchor, "blink" => GiftUse.Blink, "rewind" => GiftUse.Rewind, "commanders_voice" => GiftUse.Order, "threshold" => Gifts.MayOpenDoors ? GiftUse.Doors : GiftUse.NoTarget, "hundred_hands" => GiftUse.Hands, "spell_thief" => StolenSpell is { } bolt ? CanPay(bolt.Id) && !Stuck && Time >= _busyUntil && !Dodging ? GiftUse.GiveBack : GiftUse.NotReady : GiftUse.NoTarget, "loaded_dice" => Gifts.UsesLeft > 0 ? GiftUse.Dice : GiftUse.NotReady,
            _ => GiftUse.None,
        };
    }

    /// <summary>Press the button. For a move, call this once the player has really moved.</summary>
    public GiftUse UseGift(Foe? target)
    {
        var use = NextGift(target); var before = Life.Hp;
        switch (use)
        {
            case GiftUse.None or GiftUse.NotReady or GiftUse.NoTarget: return use;
            case GiftUse.Mark: Marked = _lastStriker; break;
            case GiftUse.Duel: Join(target!); _duel = target; _duelUntil = Time + Value("seconds"); _lastBlow = Time; break;
            case GiftUse.SetAnchor: _anchorUntil = Time + _way.MarkSeconds; if (!Mirrors) _way.Marks(); return use;   // the wait begins once the player has gone back
            case GiftUse.ReturnToAnchor: _anchorUntil = 0; break;
            case GiftUse.Hands: Gifts.ManyHands(Time); break;
            case GiftUse.GiveBack: if (!GivesBack()) return GiftUse.NotReady; PracticeGift(); return use;
            case GiftUse.Dice: DiceFor = NextRoll(); return use;   // nothing is used up until the roll comes
            case GiftUse.Rewind: RewindMore(Value("seconds")); Life.Hp = Math.Min(LifeEngine.Derive(Life).MaxHp, HpAgo(Value("seconds"))); _past.Clear(); _pastMore.Clear(); break;
        }
        var again = Time + Gift!.Values.GetValueOrDefault("waitSeconds", Test.CooldownSeconds.GetValueOrDefault(Gift.Id)); if (GiftCharges > 1 && _giftReadyAt > Time) _giftAgainAt = again; else _giftReadyAt = again;
        GiftMoved(use, target, before); PracticeGift();
        return use;
    }

    /// <summary>The birthright was used: it gains mastery like any skill.</summary>
    public void PracticeGift()
    {
        if (Life.Birthright is not { } b) return;
        b.Points += _c.Config.Assumed.SkillEffects.MasteryPointsPerUse * Life.DepthMultiplier; b.Level = Formulas.MasteryLevel(Spec.Mastery, b.Points);
        _way.Stirred(); LooksAtGift();
    }

    /// <summary>The player has been sprinting.</summary>
    private void Sprinted(double seconds)
    {
        Life.Bump(LiveCounters.SprintSeconds, seconds);
        if (Holds("fleetfoot")) { Practises(seconds); if (InFight) _ranInFight = true; } SprintedLong(seconds);
    }

    /// <summary>A birthright that works all the time gains as much from every half minute of it as another from one use.</summary>
    private void Practises(double seconds) { for (_unpractised += seconds; _unpractised >= 30; _unpractised -= 30) PracticeGift(); }

    // ---- inside a fight ----------------------------------------------------------

    private double Pace => (Holds("momentum") ? 1 + _momentum * Test.MomentumPerStack : 1) * SkillSpeed * _own.Acts(Status);
    private double GiftGuardSeconds => Holds("read_the_blade") ? Test.ReadTheBladeGuardSeconds : 0;
    /// <summary>How long before a blow lands a guard raised now would still be a timed one.</summary>
    public double TimedGuardSeconds => (LifeEngine.Parries(Life) ? Live.PerfectGuardSecondsWithParry : Live.PerfectGuardSeconds) + GiftGuardSeconds;
    private double GiftDamageTo(Foe foe) => DuelWith is not { } rival ? 1 : foe == rival ? Value("eachOther") : Value("anyoneElse");
    private double GiftWillFrom(Foe foe) => Holds("grudgebearer") && foe == Marked ? Value("willMultiplier") : 1;

    private void GiftAfterHit(Foe foe, double offFace)
    {
        _provoked.Add(foe); GiftFromBehind(foe, offFace);
        if (Holds("momentum") && _momentum < (int)Value("maxStacks") && ++_momentum == (int)Value("maxStacks")) PracticeGift();
        _way.Stacks(_momentum);
    }

    /// <summary>What the birthright does to a blow that is about to land.</summary>
    private double GiftDamageFrom(Foe foe, Stats stats)
    {
        var by = foe == DuelWith ? Value("eachOther") : 1;
        if (Holds("lucky_break") && _rng.NextDouble() < _way.GlanceChance) { by *= Value("damage"); _giftInFight = true; if (_way.GlanceWill is > 0 and var will) Will = Math.Min(MaxWill, Will + will); PracticeGift(); GiftStirred?.Invoke("lucky_break"); }
        if (Holds("second_skin"))
        {
            var type = Birthrights.DamageType(foe.Def); var taken = _hitsByType.GetValueOrDefault(type); _hitsByType[type] = taken + 1;
            var held = _way.Resists(type) > 0;   // it is still hard from another fight today
            if (taken == (int)Value("hits")) { _way.GrowsHard(type); PracticeGift(); GiftDid("second_skin", type, foe); GiftStirred?.Invoke("second_skin"); }
            // Armor and this together never stop more than the cap on mitigation.
            var through = 1 - Formulas.Mitigation(Spec.Combat, stats.Armor, stats.LevelFactor);
            if (held || taken >= (int)Value("hits")) by *= Math.Min(1, Math.Max(1 - Value("resist"), (1 - Spec.Combat.MitigationCap) / through));
        }
        return by;
    }

    /// <summary>Whether Borrowed Time holds the player up through this blow. It is a death save: once in a life, so never twice in a fight.</summary>
    private bool GiftKeepsStanding(Foe? foe, double damage, string? cause = null)
    {
        if (Borrowing) return true;
        if (!Holds("borrowed_time") || Life.Birthright!.Spent || Life.Hp > damage) return false;
        Life.Birthright.Spent = true; _borrowedFrom = foe?.Def.Id ?? ""; _lender = foe; _endedBy = cause; _borrowedUntil = Time + Value("seconds");
        PracticeGift(); GiftStirred?.Invoke("borrowed_time");
        return true;
    }

    /// <summary>A death save of any kind: the birthright's first, then a skill's. One fires in a fight.</summary>
    private bool KeepsStanding(Foe? foe, double damage, string? cause = null) { var gift = GiftKeepsStanding(foe, damage, cause); if (gift) _saved = true; return gift || HoldsOn(damage); }

    private void GiftAfterBlow(Foe foe, Stats stats)
    {
        _lastStriker = foe; _row = 0; if (!Guarding) { _momentum = 0; _way.Stacks(0); }
        if (!Holds("second_wind") || _secondWindUsed && _breaths + 1 >= _way.BreathsPerFight || Life.Hp >= Value("belowHp") * stats.MaxHp) return;
        if (_secondWindUsed) _breaths++; _secondWindUsed = _giftInFight = true; if (_way.BreathEndsStagger) Cure(["stun"]); Heal(Value("heal") * stats.MaxHp); Will = Math.Min(MaxWill, Will + Value("will"));
        PracticeGift(); GiftStirred?.Invoke("second_wind");
    }

    private void AdvanceGift(double seconds)
    {
        AdvanceAwakening(seconds);
        if (Holds("rewind") && !Fallen && (_past.Count == 0 || Time - _past[^1].Time >= SampleSeconds))
        {
            if (_pastMore.Count != _past.Count) { _past.Clear(); _pastMore.Clear(); }   // saved before it kept these as well
            _past.Add((Time, Life.Hp)); _pastMore.Add((Will, Life.Motes));
            while (_past.Count > 1 && _past[1].Time <= Time - Value("seconds")) { _past.RemoveAt(0); _pastMore.RemoveAt(0); }
        }
        if (!Borrowing || Time < _borrowedUntil || Mirrors) return;
        KilledBy = _borrowedFrom is "" ? null : _borrowedFrom; if (InFight) _result.KilledBy ??= KilledBy; BountyTaken();   // the minute is up
        _borrowedFrom = null; _lender = null; _borrowedFall = true; Life.Hp = 0; _fallenAt = Time; Guarding = false;
    }

    private double HpAgo(double seconds) { var hp = Life.Hp; for (var i = _past.Count - 1; i >= 0; i--) { hp = _past[i].Hp; if (_past[i].Time <= Time - seconds) break; } return hp; }

    /// <summary>Awakened, a Rewind gives back the Will and the motes of that moment too. It never takes any.</summary>
    private void RewindMore(double seconds)
    {
        if (!_way.RewindsAll || _pastMore.Count == 0 || _pastMore.Count != _past.Count) return; var i = _past.Count - 1; while (i > 0 && _past[i].Time > Time - seconds) i--;
        Will = Math.Clamp(Math.Max(Will, _pastMore[i].Will), 0, MaxWill); Life.Motes = Math.Min(LifeEngine.Derive(Life).MaxMotes, Math.Max(Life.Motes, _pastMore[i].Motes));
    }

    private void CountFight()
    {
        GiftAfterFight();
        if (_result.Seconds > Life.Counter(LiveCounters.LongestFightSeconds)) Life.Counters[LiveCounters.LongestFightSeconds] = _result.Seconds;
        if (_result.Fled) Life.Bump(LiveCounters.FightsLeft);
        _secondWindUsed = false; _momentum = 0; _hitsByType.Clear();   // a duel runs its full time, whatever the fight does
    }
}
