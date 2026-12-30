namespace Soulbound.Rules;

/// <summary>
/// How the birthright of a played life grows, what counts for its deed, and its stronger form. <see cref="GiftAwakening"/> holds the rules; LiveBirthright.cs does what a birthright does from birth and calls in here.
/// Alone it all happens here. On a shared server the region's fight decides, and the player's own game only shows it.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>For so long a foe that was blinked through can still be hit for the deed, and for so long a blow that was already on its way counts as meant for where the player stood.</summary>
    private const double BehindSeconds = 3, SwappedSeconds = 1.5;
    /// <summary>A trail that is to be followed is at least this old, in seconds.</summary>
    private const double OldTrail = 5;
    /// <summary>In meters: how far apart the marks of a trail are, how near one has to walk to them and to whoever left them, and from how far away following begins.</summary>
    private const double MarkEvery = 1.4, OnMark = 1.6, Reached = 3, Afar = 8;
    private GiftAwakening _way = null!;
    private bool _giftLooked;

    // the fight that is running, as far as the deed cares
    private bool _giftInFight, _duelWon, _ranInFight;
    private int _row, _bestRow;
    private double _wentBackAt = 1, _gaveBack;

    private int _breaths;
    private double _giftAgainAt, _throughUntil, _swappedUntil, _wishesAt;
    private Foe? _lender, _through, _swappedWith;
    private readonly Dictionary<Foe, double> _trails = [];
    private readonly List<(double Will, double Motes)> _pastMore = [];
    private readonly Dictionary<Foe, List<(double At, double X, double Z)>> _scents = [];
    private double _sniffsAt;

    /// <summary>How far the birthright of this life has come, and what its stronger form does.</summary>
    public GiftAwakening Awakening => _way;
    /// <summary>The birthright has awakened, once in a life.</summary>
    public event Action<string>? GiftAwoke;
    /// <summary>A beast of the land has joined a Beast Friend.</summary>
    public event Action<TamedBeast>? BeastJoined;
    /// <summary>The foes within so many meters of the player's feet, the nearest first. The caller knows where they are. Cat's Fall asks for them when the player lands.</summary>
    public Func<double, IReadOnlyList<Foe>>? Around { get; set; }
    /// <summary>A landing sent out its wave, and how far it goes.</summary>
    public event Action<double>? Landed;

    // ---- growing and awakening ----------------------------------------------------------------------------

    /// <summary>The birthright has done something, without a use that would give mastery by itself. Each in-game day in which it did gives some.</summary>
    private void GiftStirs() { if (Mirrors || Life.Birthright is null) return; _way.Stirred(); LooksAtGift(); }

    /// <summary>The deed of this birthright was done once more, if the life holds it.</summary>
    private void GiftDid(string birthright, string? which = null, Foe? foe = null, double much = 1) { if (!Mirrors && Holds(birthright) && _way.Did(which, foe?.Level, much)) LooksAtGift(); }

    private void LooksAtGift() { if (Mirrors || !_way.Awakens()) return; Wakes(Life.Birthright!.Id); GiftAwoke?.Invoke(Life.Birthright.Id); }

    /// <summary>What it is worth at once when it awakens.</summary>
    private void Wakes(string id) { if (id == "momentum") { _way.Stacks(0); _way.Stacks(_momentum); } else if (id == "familiar_face") Remembered(); }

    /// <summary>Time has passed. A life that was saved when both were there already is looked at once.</summary>
    private void AdvanceAwakening(double seconds)
    {
        if (Mirrors || Life.Birthright is not { } b) return; AdvanceMemory(); AdvancePieces(seconds); var before = b.Points; _way.Pass(); if (b.Points != before || !_giftLooked) { if (!_giftLooked) Remembered(); _giftLooked = true; LooksAtGift(); }
        if (_duel is { } rival && !rival.Fights) { if (Time - seconds < _duelUntil) DuelIsWon(rival); _duel = null; }
        if (Borrowing && _lender is { Hp: <= 0 } && _way.LivesOn()) { _borrowedFrom = null; _lender = null; _endedBy = null; GiftStirred?.Invoke("borrowed_time"); }
        if (!Fallen && !Sheltered && _way.WeatherHeals(seconds, HarshHere, InFight) is > 0 and var share) Life.Hp = Math.Min(LifeEngine.Derive(Life).MaxHp, Life.Hp + share * LifeEngine.Derive(Life).MaxHp);
        if (Shared is null && Holds("beast_friend")) Befriended();   // a shared world has no companions yet
    }

    /// <summary>The land the player is in has heat, cold or storm.</summary>
    private bool HarshHere => Spec.Hazards.Regions.TryGetValue(Outside.Region, out var land) && (Spec.Hazards.Kinds[land.Sudden].Weather || Spec.Hazards.Kinds[land.Creeping].Weather);

    // ---- the fight ------------------------------------------------------------------------------------------

    /// <summary>The player's guard met a blow within the flash of Read the Blade, and how long its striker hesitates for that.</summary>
    private double GiftParried(Foe foe)
    {
        if (!Holds("read_the_blade") || Mirrors) return 0; _bestRow = Math.Max(_bestRow, ++_row);
        var holds = _way.HoldsBackSeconds(foe.Def); foe.NextAttack += holds; return holds;
    }

    private void DuelIsWon(Foe rival)
    {
        _duelWon = true; if (!_way.DuelRestores(rival.Level, false) || Fallen) return;
        var stats = LifeEngine.Derive(Life); Life.Hp = Math.Max(Life.Hp, stats.MaxHp); Life.Motes = Math.Max(Life.Motes, stats.MaxMotes); GiftStirred?.Invoke("duelists_call");
    }

    /// <summary>The fight is over. Tell the deed what the birthright did in it.</summary>
    private void GiftAfterFight()
    {
        if (!Mirrors && Life.Birthright is not null)
        {
            // Whoever gave up and was let go is beaten too, as everywhere else a won fight counts.
            var foes = _result.Killed.Concat(_result.Spared).Where(f => f.Person is null).ToList();
            if (_result.Won && foes.Count > 0)
            {
                var marked = Holds("grudgebearer") && Marked is { } m && foes.Contains(m) ? m.Def.Id : null;
                if (_way.FightWon(new GiftFight(foes.Max(f => f.Level), HpShare) { Stirred = _giftInFight, InARow = _bestRow, Stacks = _momentum, DuelWon = _duelWon, Marked = marked, WentBackAt = _wentBackAt, GaveBack = _gaveBack })) LooksAtGift();
                GiftWon(foes);
            }
            if (_result.Died && KilledBy is { } killer) _way.Lost(killer); else if (_result.Fled) foreach (var foe in _foes.Where(f => f.Fights && f.Person is null && _result.HitBy.Contains(f.Def.Id))) _way.Lost(foe.Def.Id);
            if (_result.Fled && _ranInFight) foreach (var foe in _foes.Where(f => f.Fights && f.Person is null && _cameForMe.Contains(f))) GiftDid("fleetfoot", foe: foe);
        }
        _giftInFight = _duelWon = _ranInFight = false; _row = _bestRow = _breaths = 0; _wentBackAt = 1; _gaveBack = 0; _through = _swappedWith = null; _way.Stacks(0); _shotDown.Clear(); _goodAtEnd = 0; ForgetMagic(); Gifts.BeginFight();
    }

    // ---- moves ------------------------------------------------------------------------------------------------

    /// <summary>What a move of the birthright was worth. Called with the health from before it.</summary>
    private void GiftMoved(GiftUse use, Foe? target, double hpBefore)
    {
        if (Mirrors) return; var most = LifeEngine.Derive(Life).MaxHp;
        if (use == GiftUse.Swap) { _swappedWith = target; _swappedUntil = Time + SwappedSeconds; }
        if (use == GiftUse.ReturnToAnchor && InFight) _wentBackAt = Math.Min(_wentBackAt, hpBefore / most);
        if (use == GiftUse.Rewind && InFight) _gaveBack = Math.Max(_gaveBack, (Life.Hp - hpBefore) / most);
    }

    /// <summary>A blink went through this foe. The caller saw it.</summary>
    public void BlinkedThrough(Foe foe) { if (Mirrors || !Holds("blink")) return; _through = foe; _throughUntil = Time + BehindSeconds; }

    /// <summary>A blow by hand landed.</summary>
    private void GiftFromBehind(Foe foe, double offFace) { if (_through != foe || Time > _throughUntil || !Behind(offFace)) return; _through = null; GiftDid("blink", foe: foe); }

    /// <summary>A blow that was meant for the player found somebody else in their place.</summary>
    private void GiftBlowWentBy(Foe foe) { if (_swappedWith is not { } there || foe == there || Time > _swappedUntil) return; GiftDid("swap", foe: foe); }

    /// <summary>How long the player's way has to be remembered, so that a birthright can take them back along it.</summary>
    public double GiftRemembers => Holds("anchor_point") ? _way.MarkSeconds : Holds("rewind") ? Value("seconds") : 0;

    /// <summary>The body comes down after falling this far. Awakened, a Cat's Fall hurts whoever stands near.</summary>
    private void GiftLands(double meters)
    {
        if (Mirrors || _way.Wave(meters, Time) is not { } wave) return; Landed?.Invoke(wave.Meters);
        foreach (var foe in Around?.Invoke(wave.Meters).Where(f => f.Fights && !LeavesAlone(f)).ToList() ?? []) { Join(foe); var damage = Deal(foe, wave.Power, 0, blow: false); Flared?.Invoke(foe, damage); }
    }

    /// <summary>The highest place of a land that a path leads to, and how high the player stands. For Featherstep, whenever they stand still a moment.</summary>
    public void StandsAt(string land, double height, double highest) { if (_way.OnTop(height, highest)) GiftDid("featherstep", land); }

    /// <summary>How fast the body glides down, in meters a second, or null if it can't.</summary>
    public double? GlideFalls => Fallen || Riding || Overloaded ? null : _way.GlideFalls;
    /// <summary>For how long it runs along a wall.</summary>
    public double WallSeconds => Fallen || Riding || Overloaded ? 0 : _way.WallSeconds;
    /// <summary>How fast a fallen body crawls.</summary>
    public double CrawlSpeed => Fallen && !LifeOver ? _way.CrawlSpeed : 0;

    // ---- trails and scents --------------------------------------------------------------------------------------

    /// <summary>Where the creatures around are, and the player, many times a second. The nose finds what they leave behind, and knows whether the player follows it.</summary>
    public void Sniffs(IEnumerable<(Foe Foe, double X, double Z)> around, double x, double z)
    {
        if (Mirrors || !Holds("keen_nose") || Fallen || Time < _sniffsAt) return; _sniffsAt = Time + 0.2; var lasts = Value("seconds");
        foreach (var (foe, fx, fz) in around)
        {
            if (!foe.Alive) { _scents.Remove(foe); continue; } if (!_scents.TryGetValue(foe, out var marks)) _scents[foe] = marks = [];
            if (marks.Count == 0 || Far(marks[^1].X - fx, marks[^1].Z - fz) >= MarkEvery) marks.Add((Time, fx, fz)); marks.RemoveAll(m => Time - m.At > lasts);
            var gap = Far(fx - x, fz - z); if (gap <= Reached) TrailEnds(foe); else if (gap >= Afar && marks.FindIndex(m => Time - m.At >= OldTrail && Far(m.X - x, m.Z - z) <= OnMark) is >= 0 and var i) OnTrail(foe, Time - marks[i].At);
        }
        static double Far(double a, double b) => Math.Sqrt(a * a + b * b);
    }

    /// <summary>The player stands where this foe came by, so many seconds ago.</summary>
    public void OnTrail(Foe foe, double ago) { if (Mirrors || !Holds("keen_nose") || !foe.Alive || ago < OldTrail || ago > Value("seconds")) return; _trails[foe] = Time; GiftStirs(); }
    /// <summary>The player has come to a foe. If they came along its trail, they have followed that to its end.</summary>
    public void TrailEnds(Foe foe) { if (!_trails.Remove(foe, out var at) || Time - at > Value("seconds")) return; PracticeGift(); GiftDid("keen_nose", foe: foe); }
    /// <summary>Whether the player smells that this foe is badly hurt.</summary>
    public bool SmellsFear(Foe foe, double meters) => foe.Alive && !Fallen && _way.SmellsFear(foe.Hp / foe.MaxHp, meters);
    /// <summary>Whether the player knows in which direction the foe of their grudge is.</summary>
    public bool TracksGrudge => Marked is { Alive: true } && _way.Tracks(Region.Id, Region.Id);

    // ---- shrines -------------------------------------------------------------------------------------------------

    /// <summary>What a journey along the leylines costs this life, and how long it stands still for one.</summary>
    public double LeyMotes => _way.LeyPrice(Spec.Leylines.Motes);
    public double LeySeconds => _way.LeySeconds(Spec.Leylines.Seconds);
    private void GiftShrine() { if (!Holds("wayfinder")) return; GiftStirs(); GiftDid("wayfinder", Region.Id); }

    // ---- beasts ----------------------------------------------------------------------------------------------------

    /// <summary>A beast that would have come for anybody else lets a Beast Friend be.</summary>
    private void GiftLetsBe(Foe foe, double meters, double usual, bool inSight) { if (inSight && meters < usual && Holds("beast_friend") && foe.Def.Tags.Contains("beast") && foe.Def.AttacksFirst(Life) && !_provoked.Contains(foe)) GiftStirs(); }

    /// <summary>Awakened, a beast of the land comes to a Beast Friend and stays. If it falls or is let go, another comes a day later.</summary>
    private void Befriended()
    {
        if (!GiftAwake || Time < _wishesAt || !AtPeace || Fallen || Deep) return; _wishesAt = Time + 1;
        if (Pack.All.Any(Pack.Bound) || _way.Joins(Region.Id, Pack.RoomForFriend) is not { } kind) return;
        var comes = Pack.Joined(kind); BeastJoined?.Invoke(comes);
    }
    /// <summary>The birthright of this life is awake.</summary>
    public bool GiftAwake => Life.Birthright is not null && Life.GiftRecord.Awakened;

    // ---- saving --------------------------------------------------------------------------------------------------------

    private void KeepGifts(Keeper k)
    {
        _giftInFight = k.It(_giftInFight); _duelWon = k.It(_duelWon); _ranInFight = k.It(_ranInFight); _row = k.It(_row); _bestRow = k.It(_bestRow); _wentBackAt = k.It(_wentBackAt); _gaveBack = k.It(_gaveBack); _breaths = k.It(_breaths);
        _giftAgainAt = k.It(_giftAgainAt); _throughUntil = k.It(_throughUntil); _swappedUntil = k.It(_swappedUntil); _wishesAt = k.It(_wishesAt); _lender = k.It(_lender); _through = k.It(_through); _swappedWith = k.It(_swappedWith);
        k.All(_trails, k.Who, k.It); k.All(_pastMore, p => (k.It(p.Will), k.It(p.Motes))); _way.Keep(k);
        k.All(_scents, k.Who, marks => { marks ??= []; k.All(marks, m => (k.It(m.At), k.It(m.X), k.It(m.Z))); return marks; }); _sniffsAt = k.It(_sniffsAt);
    }
    private void GiftsAlone() { _lender = _through = _swappedWith = null; _trails.Clear(); _scents.Clear(); _shotDown.Clear(); _onThinned.Clear(); ForgetSounds(); }
}
