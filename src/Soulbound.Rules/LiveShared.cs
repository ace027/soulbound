namespace Soulbound.Rules;

/// <summary>What a fight has to know when others fight the same creatures. A region gives one to each of its players; a game played alone has none, and nothing changes for it.</summary>
public sealed class SharedFight
{
    /// <summary>It only shows what a region decides elsewhere: it says what the player may start right now, but no creature falls, no fight ends and nothing is earned here.</summary>
    public bool Mirror { get; init; }
    /// <summary>By how many seconds this fight's own time is ahead of the time by which its creatures suffer. The region sets it, because every fight began at another moment.</summary>
    public double Ahead { get; set; }
    /// <summary>Creatures this player has just woken. The region knows when each may strike again, so it takes them from here.</summary>
    public HashSet<Foe> Woken { get; } = [];
    /// <summary>The most players who hurt one of the creatures beaten in this fight.</summary>
    internal int Players { get; set; } = 1;
    /// <summary>Beaten creatures that somebody else hurt as well. Whoever wants to be known for what they did alone gets nothing for these.</summary>
    internal HashSet<Foe> Helped { get; } = [];
    /// <summary>This player's part of what each beaten creature left.</summary>
    internal Dictionary<Foe, Find> Parts { get; } = [];
    /// <summary>The beaten creatures of this fight that the region has settled.</summary>
    internal HashSet<Foe> Settled { get; } = [];
    /// <summary>Creatures that kneel before several players, who have some seconds to say what becomes of them. As long as that takes no fight with them ends for want of blows.</summary>
    public HashSet<Foe> Kneeling { get; } = [];
    /// <summary>Whether the fight can't end yet: it is only a mirror, or the region hasn't said who is paid for someone who just fell, such as one that bled to death.</summary>
    internal bool Waits(IEnumerable<Foe> foes, bool fallen) => Mirror || foes.Any(f => f.Alive ? !fallen && Kneeling.Contains(f) : !Settled.Contains(f) && (f.Person is null || After.Contains(f)));
    /// <summary>Creatures that have surrendered and wait for this player's word, and not for another's.</summary>
    public HashSet<Foe> Answers { get; } = [];
    /// <summary>See <see cref="FightOptions.OthersWord"/>.</summary>
    internal HashSet<Foe> OthersWord { get; } = [];
    /// <summary>Whether another player has hurt this creature since it was last whole. The region sets it.</summary>
    public Func<Foe, bool>? OthersHurt { get; set; }
    /// <summary>Soldiers and people of a town who are after this player, or whom this player chose to strike. What anybody does never touches those who have to do with somebody else.</summary>
    public HashSet<Foe> After { get; } = [];
    /// <summary>Those of them who came for another player. Striking them is a crime that pays nothing.</summary>
    public HashSet<Foe> Meddled { get; } = [];
    /// <summary>What this player did for the guards in a raid, in health: blows stopped and wounds dressed.</summary>
    public double ForTheTown { get; set; }
    /// <summary>When this player last took a blow for somebody else, by the fight's time.</summary>
    internal double StoodIn { get; set; } = double.PositiveInfinity;
    /// <summary>This player's fight ends right now. Whoever still kneels before them alone is let go first.</summary>
    public Action? Ending { get; set; }
    internal void Clear() { Players = 1; Helped.Clear(); Parts.Clear(); Settled.Clear(); Answers.Clear(); Kneeling.Clear(); OthersWord.Clear(); }
}

/// <summary>
/// Creatures fought by several players at once. Every player has a <see cref="LiveCombat"/> of their own, around the same <see cref="Foe"/>s. The region counts who hurt what, decides who is paid, and tells each fight here.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>Null for a game played alone.</summary>
    public SharedFight? Shared { get; init { field = value; Life.AmongOthers = value is not null; } }

    /// <summary>Whether this foe has to do with this player at all. Soldiers who came for a bounty, and people in a fight, only have to do with those they are after and those who struck them.</summary>
    public bool Concerns(Foe foe) => Shared is not { } shared || !foe.Patrol && foe.Person is null || shared.After.Contains(foe);
    /// <summary>It counts for deeds, mastery and skills. People who meant no harm don't, and neither do soldiers who came for somebody else.</summary>
    private bool Counts(Foe foe) => foe.Person is null && Shared?.Meddled.Contains(foe) != true;

    /// <summary>A creature is beaten, whoever struck the last blow. The kill, its experience and <paramref name="part"/> of what it left come with the end of this fight, or are paid at once if this player is no longer in one with it.</summary>
    /// <param name="part">Null if this player isn't paid for it.</param>
    /// <param name="own">The damage this player did to it.</param>
    /// <param name="others">What everyone else did.</param>
    /// <param name="players">How many players hurt it.</param>
    public EncounterSummary? Beaten(Foe foe, double own, double others, int players, Find? part)
    {
        if (!_foes.Contains(foe)) return part is null ? null : Owed(foe, own, others, players, part, foe.GaveUp);
        if (foe.Patrol && !foe.GaveUp && _wronged.ContainsKey(foe) && !_result.Killed.Contains(foe)) OathShares(foe.Def);
        if (OthersDecide(foe)) Shared!.OthersWord.Add(foe); _result.Killed.Remove(foe); _result.TotalDamage += others; Shared!.Players = Math.Max(Shared.Players, players); if (players > 1) Shared.Helped.Add(foe); Shared.Settled.Add(foe);
        if (part is not null) { _result.Killed.Add(foe); Shared.Parts[foe] = part; }
        return null;
    }

    /// <summary>A creature that gave up leaves the fight alive. Everybody who would be paid for a kill gets its experience and <paramref name="part"/> of the coin it handed over. Karma and the deed of mercy are for whoever let it go.</summary>
    /// <param name="mine">It was this player's word, or a beast that they let run.</param>
    public EncounterSummary? Released(Foe foe, double own, double others, int players, Find? part, bool mine)
    {
        if (!_foes.Contains(foe)) return part is null ? null : Owed(foe, own, others, players, part, !mine);
        _result.TotalDamage += others; Shared!.Players = Math.Max(Shared.Players, players); Shared.Settled.Add(foe); if (part is null) return null;
        if (!mine) Shared.OthersWord.Add(foe); _result.Spared.Add(foe); Shared.Parts[foe] = part; return null;
    }

    /// <summary>Pay for a creature that others finished, after this player fell or got away. It is a kill, but no fight won and no "defeat", and it brings nobody back to their feet.</summary>
    private EncounterSummary Owed(Foe foe, double own, double others, int players, Find part, bool othersWord)
    {
        var fallen = Fallen; var level = Life.LifeLevel;
        var result = new FightResult { PlayerDamage = own, TotalDamage = own + others, FinalHp = LifeEngine.Derive(Life).MaxHp }; (foe.Spared ? result.Spared : result.Killed).Add(foe);
        var summary = Encounters.Apply(_c, Life, result, [foe], new FightOptions { Region = Region, Ambushed = _ambushed, Daytime = AtNight?.Invoke() != true, PartySize = players, OthersWord = othersWord ? [foe] : new HashSet<Foe>() }, 1, _rng);
        Name(summary, Titles.AfterFight(Life, players > 1 ? [] : result.Killed, level)); Name(summary, Titles.Fought(Life, result.Killed)); summary.Loot.Add(part); summary.TooHeavy = Take(part);
        if (fallen) Life.Hp = 0;
        QuestFoeGone(foe, foe.Spared && !othersWord); return summary;
    }

    /// <summary>A blow meets the player's guard on their own screen right now. The region works out what comes of it a moment later, but a blow struck back can't wait for that: with Counterblow it is another swing.</summary>
    public void MeetsGuard()
    {
        if (Shared is not { Mirror: true }) throw new InvalidOperationException("only a mirror guesses");
        if (Guarding) Stopped();
    }

    private bool Mirrors => Shared is { Mirror: true };
    /// <summary>By how many seconds a chain of swings may have run out here while the player's own game still had it.</summary>
    private const double ChainLeeway = 0.1;

    /// <summary>What this fight has to tell the player's own game many times a second.</summary>
    public Within Within => new(Life.Hp, Will, Life.Motes, CrySecondsLeft, ShieldSecondsLeft, WardLeft, BorrowedSecondsLeft, _momentum, _lastStriker, [.. OwnAils.Select(a => (a.Effect, a.Seconds, _own.Running[a.Effect].By))], SurgeSecondsLeft, ImbuedSecondsLeft, _stance);

    /// <summary>Show what the region says: whom this player is fighting, and how they are.</summary>
    /// <param name="paid">The region has heard of everything that was pressed here. Until then what a press cost here isn't gone there yet, and what it began hasn't begun.</param>
    public void Show(IEnumerable<Foe> fighting, Within w, bool paid = true)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        _foes.Clear(); _foes.AddRange(fighting); Life.Hp = w.Hp; if (w.Hp <= 0) Guarding = false; _momentum = w.Momentum; _way.Stacks(_momentum); _lastStriker = w.Striker;
        _borrowedFrom = w.Borrowed > 0 ? "" : null; _borrowedUntil = Time + w.Borrowed; _wardLeft = w.Ward; _wardUntil = w.Ward > 0 ? double.PositiveInfinity : 0;
        if (paid) { Will = w.Will; Life.Motes = w.Motes; _cryUntil = Time + w.Cry; _warUntil = double.NegativeInfinity; _shieldUntil = Time + w.Shield; ShowWill(w); }
        var could = !Helpless; _own.Running.Clear();
        foreach (var (effect, seconds, by) in w.Ails) _own.Running[effect] = new Ailment { Until = Time + seconds, Next = Time + seconds + 1, By = by };   // it only lasts here, and hurts there
        if (could && Helpless) LoseHold();
    }

    /// <summary>The body went down there, and has so many seconds of its hour left.</summary>
    /// <param name="by">The creature that struck the last blow, or null.</param>
    /// <param name="cause">See <see cref="EndedBy"/>.</param>
    public void ShowFall(double left, string? by, string? cause)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        _fallenAt = Time + left - RevivalWindowSeconds; KilledBy = by; _endedBy = cause;
    }

    /// <summary>Show what a creature suffers from, as the region says.</summary>
    public static void Show(Foe foe, IReadOnlyCollection<string> ails, bool shaken)
    {
        foe.ShakenUntil = shaken ? double.PositiveInfinity : 0; if (ails.Count == 0) { foe.ShakesOff(); return; }
        foe.Ailing = new Ailing(); foreach (var id in ails) foe.Ailing.Running[id] = new Ailment { Until = double.PositiveInfinity };
    }

    /// <summary>Show which aspect marks a creature, as the region says, and for how long still.</summary>
    /// <param name="left">From 1 down to 0.</param>
    public void Show(Foe foe, string? aspect, double left)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        if (aspect is null) { foe.Marks = null; return; }
        (foe.Marks ??= new()).Show(aspect, FoesTime + left * _c.Magic.Reactions.MarkSeconds);
    }

    /// <summary>Show what lies on the ground, whoever's spell left it. What was there already stays the same piece.</summary>
    public void Show(IEnumerable<(string Reaction, double X, double Y, double Z, double Left)> patches)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        var before = _patches.ToList(); _patches.Clear();
        foreach (var p in patches) _patches.Add(before.Find(b => b.Reaction == p.Reaction && (b.X, b.Y, b.Z) == (p.X, p.Y, p.Z)) ?? new Patch(p.Reaction, p.X, p.Y, p.Z, double.PositiveInfinity, 0));
    }

    /// <summary>A creature's blow has met the player there. What it interrupts stops here too.</summary>
    /// <param name="ago">Seconds since it landed. A spell begun after that goes on.</param>
    public void ShowBlow(Blow blow, double ago)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        if (blow.Outcome is BlowOutcome.Hit or BlowOutcome.Blocked) { StopGathering(); if (HeavyHeld ? _heavySince <= Time - ago : CurrentTechnique is not { } cast || cast.Began <= Time - ago) StopCasting(); }
    }

    /// <summary>A blow of the player landed there, a critical one or not.</summary>
    public void ShowHit(bool critical) => CriticalBlow = critical;

    /// <summary>Something the region's fight said happened. Whoever listens to this one hears it too.</summary>
    public void Say(Said what, string id, double amount, Foe? foe)
    {
        switch (what)
        {
            case Said.Skill: WokeToo(id); SkillStirred?.Invoke(id); break;
            case Said.Gift: if (id == "loaded_dice") RolledThere(); else if (id == "spell_thief") Gifts.StruckBy(GiftPowers.CreaturesBolt, Time); GiftStirred?.Invoke(id); break;
            case Said.Effect: Struck?.Invoke(foe, id); break;
            case Said.Harm: Harmed?.Invoke(foe, id, amount); break;
            case Said.Healed: Healed?.Invoke(amount); break;
            case Said.Shield: Shielded?.Invoke(Math.Abs(amount), amount >= 0); break;
            case Said.CameApart: Fizzled?.Invoke(); break;
            case Said.Learned: Learned?.Invoke([id]); break;
            case Said.Earned: EarnedInPeace?.Invoke([id]); break;
            case Said.Reaction: Reacted?.Invoke(foe, id); break;
            case Said.Burst: Burst?.Invoke(foe!, id, amount); break;
            case Said.Backlash: Backlashed?.Invoke(amount); break;
            case Said.Cut: SpellCut?.Invoke(foe!); break;
            case Said.Felt: Felt?.Invoke(foe!, (Pressed)(int)amount); break;
            case Said.Offers: Offers?.Invoke(id, amount > 0); break;
            case Said.Divided: BecameDivided?.Invoke(); break;
            case Said.Carried: CarriedOver?.Invoke(foe!, id); break;
            case Said.OathWarned: OathWarned?.Invoke(id); break;
            case Said.OathBroken: OathBroken?.Invoke(id); break;
            case Said.Titled: Titled?.Invoke(id); break;
            case Said.Awoke: GiftAwoke?.Invoke(id); break;
            case Said.Lands: Landed?.Invoke(amount); break;
        }
    }

    /// <summary>Tell a region everything of that kind, so that it can pass it on.</summary>
    public void Listen(Action<Said, string, double, Foe?> told)
    {
        SkillStirred += id => told(Said.Skill, id, 0, null); GiftStirred += id => told(Said.Gift, id, 0, null); Struck += (foe, id) => told(Said.Effect, id, 0, foe); Harmed += (foe, id, damage) => told(Said.Harm, id, damage, foe);
        Healed += got => told(Said.Healed, "", got, null); Shielded += (saved, holds) => told(Said.Shield, "", holds ? saved : -saved, null); Fizzled += () => told(Said.CameApart, "", 0, null);
        Learned += skills => { foreach (var id in skills) told(Said.Learned, id, 0, null); }; EarnedInPeace += skills => { foreach (var id in skills) told(Said.Earned, id, 0, null); };
        Reacted += (foe, id) => told(Said.Reaction, id, 0, foe); Burst += (foe, id, damage) => told(Said.Burst, id, damage, foe); Backlashed += damage => told(Said.Backlash, "", damage, null); Titled += id => told(Said.Titled, id, 0, null); GiftAwoke += id => told(Said.Awoke, id, 0, null); Landed += meters => told(Said.Lands, "", meters, null);
        SpellCut += foe => told(Said.Cut, "", 0, foe); Felt += (foe, how) => told(Said.Felt, "", (int)how, foe); Offers += (id, fits) => told(Said.Offers, id, fits ? 1 : 0, null); BecameDivided += () => told(Said.Divided, "", 0, null); CarriedOver += (foe, id) => told(Said.Carried, id, 0, foe); OathWarned += id => told(Said.OathWarned, id, 0, null); OathBroken += id => told(Said.OathBroken, id, 0, null);
    }

    /// <summary>A mirror takes the place of the one before it: whoever listened to that one listens to this one from now on.</summary>
    public void Replace(LiveCombat before)
    {
        SkillStirred = before.SkillStirred; GiftStirred = before.GiftStirred; Struck = before.Struck; Harmed = before.Harmed; Healed = before.Healed; Shielded = before.Shielded; Fizzled = before.Fizzled; Learned = before.Learned; EarnedInPeace = before.EarnedInPeace;
        OathWarned = before.OathWarned; HeldThere = before.HeldThere; OathBroken = before.OathBroken; Took = before.Took; Flared = before.Flared; Broke = before.Broke; Reacted = before.Reacted; Burst = before.Burst; Backlashed = before.Backlashed; Titled = before.Titled; GiftAwoke = before.GiftAwoke; Landed = before.Landed; Drowns = before.Drowns; ReplaceWill(before); LandHurt = before.LandHurt; Treated = before.Treated; if (before.Dangers is { } land) Dangers?.Replace(land);
    }

    /// <summary>Another player's cry gives this one heart as well. Two never add up: the stronger counts.</summary>
    /// <param name="given">How long the one who cried out makes it last (<see cref="CryGives"/>).</param>
    public void Heartened(string cry = BattleCry, double given = 0) { if (!Fallen) Lifts(cry, given); }
}

/// <summary>How a player is, as far as their own game has to know at once.</summary>
/// <param name="Cry">Seconds a Battle Cry still lifts them.</param>
/// <param name="Shield">Seconds a Mana Shield still stands.</param>
/// <param name="Ward">What a shield of magic still takes.</param>
/// <param name="Borrowed">Seconds left on Borrowed Time.</param>
/// <param name="Striker">Who struck them last.</param>
/// <param name="Surge">Seconds a Surge still lasts.</param>
/// <param name="Imbued">Seconds that Will still runs through their weapon.</param>
/// <param name="Stance">The stance they stand in.</param>
public readonly record struct Within(double Hp, double Will, double Motes, double Cry, double Shield, double Ward, double Borrowed, int Momentum, Foe? Striker, IReadOnlyList<(string Effect, double Seconds, Foe? By)> Ails, double Surge = 0, double Imbued = 0, string? Stance = null);

/// <summary>What a fight tells whoever shows it.</summary>
public enum Said : byte { Skill, Gift, Effect, Harm, Healed, Shield, CameApart, Learned, Earned, Reaction, Burst, Backlash, Titled, Awoke, Lands, Cut, Felt, Offers, Divided, Carried, OathWarned, OathBroken }
