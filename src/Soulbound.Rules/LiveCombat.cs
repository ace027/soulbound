namespace Soulbound.Rules;

/// <summary>Slipped is a blow that Feral Instinct dodged, not the player.</summary>
public enum BlowOutcome { Missed, Dodged, PerfectDodge, Blocked, Parried, Hit, Slipped }

/// <summary>What one creature attack came to. A staggered creature can't attack for a while.</summary>
public readonly record struct Blow(BlowOutcome Outcome, double Damage, bool Staggers)
{
    /// <summary>For how many more seconds its striker hesitates.</summary>
    public double HoldsBack { get; init; }
}

/// <summary>One swing of the basic attack chain. Step is its place in the chain, from 0.</summary>
/// <param name="Share">How much of a full attack it is worth. Quicker swings are worth as much as slow ones.</param>
public sealed record Swing(int Step, double Seconds, double Share)
{
    /// <summary>Counterblow's answer to a block. It costs nothing, earns no Will and sets off no other skill.</summary>
    public bool Counter { get; init; }
    /// <summary>The power of its blow.</summary>
    public double Power { get; init; }
    /// <summary>It lets an arrow go instead of striking.</summary>
    public bool Shot { get; init; }
    /// <summary>The share of the armor it ignores, on top of what the weapon does.</summary>
    public double Pierces { get; init; }
    /// <summary>A heavy attack, which stands outside the chain.</summary>
    public bool Heavy { get; init; }
    /// <summary>It is still being drawn back, and strikes nothing until it is let go.</summary>
    public bool Held { get; init; }
    /// <summary>How far a heavy attack was charged, from 0 to 1.</summary>
    public double Charge { get; init; }
    /// <summary>The seconds that drawing it back took.</summary>
    public double Drawn { get; init; }
    /// <summary>The share of its time at which the blade arrives, or null for a swing of the chain: the caller knows those.</summary>
    public double? LandsAt { get; init; }
    /// <summary>It throws what it hits off balance.</summary>
    public bool Staggers { get; init; }
    /// <summary>How much of its power bleeds out of the foe over time, if the foe isn't bleeding yet.</summary>
    public double Bleeds { get; init; }
    /// <summary>It comes right after a block, and hasn't landed yet.</summary>
    internal bool Answers { get; set; }
    internal HashSet<Foe> Landed { get; } = [];
}

/// <summary>
/// A fight played in real time. The caller decides what reaches what; this decides what is allowed, how much it hurts and what it teaches.
/// It uses the same formulas and constants as <see cref="Combat.Fight"/> and ends in the same <see cref="Encounters.Apply"/>, so a played life and a simulated one follow the same rules.
/// No engine types and no clock of its own: time moves only in <see cref="Advance"/>.
/// </summary>
public sealed partial class LiveCombat
{
    private readonly ContentSet _c;
    private readonly Random _rng;
    private readonly SavedLuck? _criticalDice;
    private readonly List<Foe> _foes = [];
    private FightResult _result = new();
    private double _startHpFraction = 1, _fightStart, _lastBlow = double.NegativeInfinity;
    private double _busyUntil, _lastSwingEnd = double.NegativeInfinity, _guardSince, _guardEnd = double.NegativeInfinity, _dodgeSince = double.NegativeInfinity;
    private int _nextStep;
    private double _fallenAt;
    private bool _letGo;
    private bool _guardCanBeTimed, _instinctUsed;
    /// <summary>An ambusher's blow was aimed at the player in this fight, whether or not it hit. After loading, whoever fights one counts as ambushed.</summary>
    private bool _ambushed;

    /// <param name="criticalDice">What critical hits fall by, apart from all other luck. They are saved with the fight. Without them no blow rolls for one.</param>
    /// <param name="hazardDice">The same for the dangers of the land. Without them none ever comes.</param>
    public LiveCombat(ContentSet content, LifeState life, RegionDef region, Random rng, SavedLuck? criticalDice = null, SavedLuck? hazardDice = null) { _c = content; Life = life; life.Played = true; life.AmongOthers = false; Region = region; _rng = rng; _criticalDice = criticalDice; _way = new(life, life.GiftRecord); Effort = new Exertion(life); _arts = new WillArts(life, new SkillGrowth(life, life.Growth), life.Will); Effort.NearlyDrowned += CameUp; life.Pack.Begin(b => BeastLeft?.Invoke(b)); _hazardDice = hazardDice; if (hazardDice is null) return; Dangers = new Hazards(life, hazardDice); Dangers.Struck += what => _struckBy = _lastHazard = what.Id; Dangers.Ignored += what => { if (Mirrors) return; Practised(s => s.FreeOf.Contains(what.Id)); if (Powers.Shrugs(what.Id) || Body.FreeOf(what.Id)) return; PracticeGift(); GiftDid("weatherborn", Outside.Region); GiftStirred?.Invoke("weatherborn"); }; }

    public LifeState Life { get; }
    public RegionDef Region { get; private set; }
    /// <summary>The player walked into this region. The first time in a life it counts as visited.</summary>
    public void Enter(RegionDef region)
    {
        if (ReferenceEquals(Region, region) && ReferenceEquals(Life.Here, region)) return; Region = Life.Here = region; Life.CurrentRegion = region.Id; if (Life.VisitedRegions.Add(region.Id)) Life.Bump(Counters.RegionsVisited);
    }
    public double Time { get; private set; }
    public double Will { get; private set; }
    public double MaxWill => Formulas.MaxWill(_c.Config.Spec.Will, LifeEngine.Derive(Life).Resolve);
    public Swing? CurrentSwing { get; private set; }
    public bool Guarding { get; private set; }
    public bool Dodging => Time < _dodgeSince + Live.DodgeSeconds;
    public bool Fallen => Life.Hp <= 0;
    /// <summary>The creature that struck the last blow, once the player has fallen.</summary>
    public string? KilledBy { get; private set; }
    /// <summary>What ended the life when it was no creature: <see cref="DeathCause.Fall"/>, <see cref="DeathCause.Drowning"/>, or the hazard's id. A deadly fall or water still names no killer.</summary>
    public string? EndedBy => Fallen ? _endedBy : null;
    /// <summary>How long a fallen player can still be brought back. An hour of real time unless a birthright changes it, whatever happens around them.</summary>
    public double RevivalSecondsLeft => Fallen ? Math.Max(0, _fallenAt + RevivalWindowSeconds - Time) : 0;
    /// <summary>The fallen soul has let go, or its hour ran out. Nothing can bring this life back.</summary>
    public bool LifeOver => Fallen && (_letGo || RevivalSecondsLeft <= 0);
    public bool InFight => _foes.Count > 0;
    /// <summary>Blocks in the fight still going. They are added to the life's own count when it ends.</summary>
    public int BlocksThisFight => InFight ? _result.Blocks : 0;
    /// <summary>Everyone in the current fight, the defeated included.</summary>
    public IReadOnlyList<Foe> Foes => _foes;

    private LiveCombatAssumed Live => _c.Config.Assumed.LiveCombat;
    private CombatAssumed Assumed => _c.Config.Assumed.Combat;
    private SpecConfig Spec => _c.Config.Spec;

    // ---- the player ----------------------------------------------------------

    /// <summary>Start the next swing of the chain, or null while the last one or a dodge is still going.</summary>
    /// <param name="asked">In a shared fight, which swing of the chain the player's own game began. It is this one unless that was never allowed; the two clocks may differ by a hair.</param>
    /// <param name="counters">And whether that was an answer to a block.</param>
    public Swing? StartSwing(int? asked = null, bool? counters = null)
    {
        if (Stuck || Time < _busyUntil || Dodging || WeaponUseless || HeavyHeld || OathStopsBlow()) return null;
        DoesHarm(); if (counters != false && Counter() is { } counter) return counter;
        var step = asked is 0 || Time - _lastSwingEnd > Live.ChainResetSeconds + (asked == _nextStep ? ChainLeeway : 0) ? 0 : _nextStep;
        var (longer, power, will) = Hands(); var part = Live.SwingSeconds[step] / Assumed.PlayerAttackIntervalSeconds;
        var seconds = Live.SwingSeconds[step] * longer / (Pace * (1 + (Stands?.Faster ?? 0))); var share = part * will;
        LowerGuard(); var last = Life.Belongings is not null && step == Live.SwingSeconds.Length - 1;
        _busyUntil = _lastSwingEnd = Time + seconds;
        _nextStep = (step + 1) % Live.SwingSeconds.Length;
        BeginBlow(); return CurrentSwing = InStance(new Swing(step, seconds, share) { Power = power * part, Shot = Range > 0, Pierces = Range > 0 && GiftPierces() ? 1 : 0, Staggers = last && Weapon.LastBlowStaggers, Bleeds = last ? Weapon.LastBlowBleeds : 0, Answers = TakeAnswer() });
    }

    /// <summary>The current swing reaches a creature. Returns the damage; each swing hurts each creature once. <paramref name="offFace"/> is how many degrees around from the way it faces the blow comes: 0 is from the front, 180 from behind, 90 and -90 from its two sides.</summary>
    public double SwingLands(Foe foe, double offFace = 0)
    {
        return Fallen || !foe.Alive || CurrentSwing is not { Shot: false, Held: false } swing || Time > _busyUntil ? 0 : Lands(swing, foe, offFace);
    }

    /// <summary>Whether the swing that landed last staggered its foe, and whether that foe stood firm against one that would have.</summary>
    public bool SwingThrew => SwingThrewFor > 0;
    /// <summary>For how many seconds.</summary>
    public double SwingThrewFor { get; private set; }
    public bool SwingWithstood { get; private set; }

    /// <summary>Bruisers are hard to stagger: only every second or third finishing blow does it. One that stands open after its own blow has nothing to hold on to.</summary>
    private bool Throws(Foe foe)
    {
        if (foe.Def.Behavior != "bruiser" || !_c.Config.Assumed.LiveCreatures.BruiserStaggersEvery.TryGetValue(foe.Def.Tier, out var every) || foe.Open || foe.Withstood + 1 >= every) { foe.Withstood = 0; return true; }
        foe.Withstood++; return false;
    }

    private double Lands(Swing swing, Foe foe, double offFace)
    {
        if (foe.Aloft && !swing.Shot || !swing.Landed.Add(foe)) return 0;
        var opens = !InFight; Join(foe); if (GoesWide(_own)) return 0;
        _result.Ranged = swing.Shot; if (swing.Shot) _result.RangedHits++;
        // A foe that bleeds already takes the whole blow at once: starting a bleed over with every chain would lose most of it.
        var bleeds = Ails(foe).Contains("bleed") ? 0 : Math.Min(swing.Bleeds, swing.Power);
        // Power and Will follow the length of the swing, so a sword's chain deals exactly what the simulator's one attack per interval does.
        var damage = Deal(foe, swing.Power - bleeds, swing.Counter ? 0 : swing.Share, blow: !swing.Counter, offFace: offFace, shot: swing.Shot, pierces: swing.Pierces); GiftShot(foe, swing); SwingLanded(swing, foe); StanceServes(); if (opens && swing.Shot && !Mirrors) Life.Bump(LiveCounters.FightsOpenedAtRange);
        if (bleeds > 0) Inflict(foe, "bleed", bleeds);
        // A heavy attack staggers on the shared timer, like a skill, or four of them would hold a foe until it is dead. The last blow of a chain always does it in full.
        SwingThrewFor = !swing.Staggers || !Throws(foe) ? 0 : swing.Heavy ? Throw(foe) : Live.StaggerSeconds; SwingWithstood = swing.Staggers && !SwingThrew;
        if (SwingThrew) foe.NextAttack = Math.Max(foe.NextAttack, Time + SwingThrewFor);
        if (swing.Landed.Count == 1) WearWeapon(swing.Seconds + swing.Drawn);
        if (swing.Heavy && Counts(foe)) CountHeavy(foe);
        return damage;
    }

    /// <summary>Hurt a creature with a blow of this power. <paramref name="share"/> is how much of a full hit's Will it earns. Only what is <paramref name="physical"/> passes through a half-present spirit. Burning is no <paramref name="blow"/>, and what <paramref name="lingers"/> teaches nothing about striking.</summary>
    private double Deal(Foe foe, double power, double share, bool physical = true, bool blow = true, double pierces = 0, double offFace = 0, bool lingers = false, bool critical = false, bool shot = false, double skilled = 0, bool ends = false, bool plain = false)
    {
        if (foe.OutOfReach) return 0;
        var damage = Formulas.Damage(Spec.Combat, power * (1 + foe.TakesMore), LifeEngine.Derive(Life).AttackScalar, pierces >= 1 ? 0 : Formulas.Mitigation(Spec.Combat, foe.Armor * ArmorLeft(foe) * (physical ? (1 - Math.Max(PiercesArmor, Unarmed ? Powers.UnarmedIgnoresArmor : 0)) * (1 - pierces) : 1), foe.Lf)) * Variance();
        if (physical) damage *= Outfit.Edge(Life) + Imbuing.Adds(Life, Imbuing.Blows);
        if (physical && IsSpirit(foe) && (lingers || !_arts.Imbued(Time))) damage *= Formulas.SpiritBandFor(Spec.Spirit, foe.Manifestation).PhysicalTaken;
        if (foe.Def.Terror && !LifeEngine.IsActive(Life, "fear_resistance") && Body.Suffers("fear")) damage *= Assumed.FearDamageMultiplier;
        damage *= Titles.DamageMultiplier(Life, foe) * GiftDamageTo(foe) * (lingers ? MoraleDealt : Heeds(foe, MoraleDealt)) * _own.Deals(Status) * Adds(foe, physical, skilled);
        if (JustGaveUp(foe) || OthersDecide(foe)) return 0;
        var hiding = _caught == foe; if (!lingers) { if (damage > 0) Met(foe); damage *= plain ? 1 : Critical(foe, critical, shot, physical ? offFace : null); if (ends) damage = Math.Max(damage, foe.Hp); CountCritical(foe, physical, offFace); FindsOut(foe, true); }
        if (!lingers) DoesHarm(); if (physical) GiftOtherwise();
        var before = foe.Hp; foe.Hp -= damage; Remembers(foe); Wake(foe);
        _result.PlayerDamage += damage; _result.TotalDamage += damage;
        if (!foe.Alive) { GiftSees(foe); _result.Killed.Add(foe); OathKills(foe, physical && !lingers && !shot); FrenzyAfterKill(); KillGives(foe); CountUndead(foe); AddWill(_arts.WillForKill); }
        NearlyBeaten(foe, before);
        Wrong(foe, lingers);
        GainWill(Spec.Will.Hit * share * GiftWillFrom(foe));
        if (blow) GiftAfterHit(foe, offFace); if (physical && !lingers) BlowLeaves(foe, shot);
        if (Counts(foe)) CountBlow(foe, physical && !lingers, offFace); CountStrike(foe, hiding && !lingers, shot);
        _lastBlow = Time;
        return damage;
    }

    public void RaiseGuard()
    {
        if (Guarding || Deep || Stuck || Time < _busyUntil || Dodging) return;
        LowerHeavy(); Guarding = true; _guardSince = Time;
        _guardCanBeTimed = Time - _guardEnd >= Live.GuardResetSeconds;   // tapping guard over and over must not beat timing it
    }

    public void LowerGuard()
    {
        if (!Guarding) return;
        Guarding = false; _guardEnd = Time;
    }

    public bool StartDodge()
    {
        if (Deep || Stuck || Rooted || Overloaded || Time < _busyUntil && !Casting && _taking is null && _treating is null || Time < _dodgeSince + Live.DodgeCooldownSeconds) return false;
        Unplant(); StopCasting(); StopTaking(); LowerGuard(); Sneaking = false; _dodgeSince = Time;
        return true;
    }

    // ---- falling -------------------------------------------------------------

    /// <summary>A fallen soul passes into the Drift without waiting for help.</summary>
    public void LetGo() { if (Fallen) _letGo = true; }

    /// <summary>Someone brings the fallen player back. False when there is nobody to bring back, or it is too late.</summary>
    public bool Revive()
    {
        if (!Fallen || LifeOver || InFight) return false;
        LifeEngine.Revive(Life); KilledBy = null; _endedBy = null; Will = 0; _borrowedFall = false; GiftDid("stubborn_heart"); _way.Fell(); Effort.Recover(); Dangers?.Clear();
        return true;
    }

    // ---- the creatures -------------------------------------------------------

    /// <summary>A creature turns on the player. It can't land a blow for a moment, the same moment as in the simulator.</summary>
    public void Engage(Foe foe) { if (!foe.Alive || Fallen) return; ComesForMe(foe); Join(foe, attacks: true); _caught = null; }

    /// <summary>A creature's attack arrives. Null when it isn't allowed to attack yet. <paramref name="reaches"/> says whether it would touch a player who did nothing. A guard works against spells and spirits as well, but only melee blows teach Parry or can be answered with it.</summary>
    public Blow? FoeStrikes(Foe foe, bool reaches, bool melee = true, bool meant = true, bool breath = false) => Teaches(foe, meant, Strikes(foe, reaches, melee, meant, null, breath));

    /// <summary>What a blow that came tells the senses, a boss's as any other: whoever stopped or dodged the first one of somebody in hiding has found them out.</summary>
    private Blow? Teaches(Foe foe, bool meant, Blow? blow)
    {
        if (blow is { } came && meant) { FindsOut(foe, came.Outcome is BlowOutcome.Dodged or BlowOutcome.PerfectDodge or BlowOutcome.Parried or BlowOutcome.Blocked, came.Outcome); if (InEarnest(foe)) Practised(s => s.BlowsShowSooner > 0); if (came.Outcome is BlowOutcome.Parried or BlowOutcome.Blocked) OnShield(foe); }
        return blow;
    }

    private Blow? Strikes(Foe foe, bool reaches, bool melee, bool meant, BossBlow? boss, bool breath = false)
    {
        if (!foe.Fights || Fallen || (meant ? !Sees(foe) : Blinded(foe))) return null;
        ComesForMe(foe); Join(foe, attacks: true); _caught = null; _slipped = false;
        if (boss is null && (Time < foe.NextAttack || HelplessFor(foe) > 0 || Cowed(foe))) return null;
        if (meant && foe.Def.Behavior == "ambusher") _ambushed = true;
        foe.NextAttack = Time + Assumed.CreatureAttackIntervalSeconds / Acts(foe); StruckBack(foe);
        if (Untouchable || NothingHurts) return new Blow(BlowOutcome.Missed, 0, false);
        if (!reaches) { if (meant) { Baited(melee); GiftBlowWentBy(foe); } return new Blow(BlowOutcome.Missed, 0, false); }
        _lastBlow = Time; var ails = foe.Ailing; if (GoesWide(ails) || MissesTheStill()) return new Blow(BlowOutcome.Missed, 0, false);

        if (Dodging)
        {
            Baited(melee); Life.Bump(LiveCounters.AttacksDodged);
            if (Time - _dodgeSince > Live.PerfectDodgeSeconds) return new Blow(BlowOutcome.Dodged, 0, false);
            GainWill(Spec.Will.PerfectParryOrDodge);
            return new Blow(BlowOutcome.PerfectDodge, 0, false);
        }
        if (Guarding)
        {
            if (melee) { _result.Blocked.Add(foe); Stopped(); } StoodInTheWay(foe);
            var skilled = melee && LifeEngine.Parries(Life);
            if (_guardCanBeTimed && Time - _guardSince <= (skilled ? Live.PerfectGuardSecondsWithParry : Live.PerfectGuardSeconds) + GiftGuardSeconds)
            {
                if (Time - _guardSince > (skilled ? Live.PerfectGuardSecondsWithParry : Live.PerfectGuardSeconds)) PracticeGift();
                GainWill(Spec.Will.PerfectParryOrDodge); Parried();
                if (melee) LifeEngine.Touch(Life, "parry");
                if (skilled) { _result.SkillUses["parry"] = _result.SkillUses.GetValueOrDefault("parry") + 1; foe.NextAttack += Live.StaggerSeconds; GoesBack(foe, big: boss is { Big: true }); }
                if (IsSpell(foe, melee, breath)) CountSentBack(foe);
                return new Blow(BlowOutcome.Parried, 0, skilled) { HoldsBack = melee ? GiftParried(foe) : 0 };
            }
        }

        // Feral Instinct: the first ambush blow of a fight that nothing else stopped. The body moved by itself, so it earns no Will and teaches nothing.
        if (!Guarding && !_instinctUsed && Life.Race.LockedSkill.Id == "feral_instinct" && foe.Def.Behavior == "ambusher")
        {
            _instinctUsed = true;
            return new Blow(BlowOutcome.Slipped, 0, false);
        }
        if (IsSpell(foe, melee, breath) && SendsBack(foe, PowerOf(foe) * (boss?.Power ?? 1), boss is { Big: true })) return new Blow(BlowOutcome.Missed, 0, false);

        var stats = LifeEngine.Derive(Life); var fx = _c.Config.Assumed.SkillEffects;
        var made = foe.Made(melee); var crushes = melee && (boss?.Big ?? foe.Def.Behavior == "bruiser"); var blow = BlowOf(foe, Against(stats, crushes), BoostOf("armor")); var damage = blow * (boss?.Power ?? 1) * (1 + foe.HitsMore) * BlowsLeft(foe);
        var leaves = Leaves(foe, melee); var lingers = leaves is not null && Status.Effects[leaves.Status].Harms; var begins = lingers && !Guarding && !_own.Has(leaves!.Status);   // one that harms begins only on somebody who doesn't have it yet
        string[] tags = lingers ? [.. made.Where(t => t != leaves!.Status)] : made;   // the blade isn't the poison on it
        var (plain, ofNature) = Reaches(foe, damage, tags, !melee, breath); damage = plain + ofNature; var nature = damage > 0 ? ofNature / damage : 0; if (!melee && foe.Def.Power == "magic") damage *= 1 + Imbuing.Adds(Life, Imbuing.SpellsTaken);   // the part of it that is of the foe's own nature
        if (LifeEngine.IsActive(Life, "pain_tolerance")) damage *= 1 - fx.PainToleranceReduction;
        damage *= (melee ? 1 : GiftWeakens(foe)) * GiftDamageFrom(foe, stats) * MoraleTaken(foe) * (ails?.Deals(Status) ?? 1) * (lingers && !begins ? 1 : 1 - (leaves?.Costs ?? 0));
        if (boss is not null || foe.CalledBy is not null) { damage = Math.Min(damage, MostFrom(foe, boss, stats) * (begins ? 1 - leaves!.Costs : 1)); TakenBy(foe, damage, stats); }   // what goes on harming is part of the most it may take
        damage *= Wards(Guarding ? Outfit.Shield(Life)?.GuardTaken ?? Live.GuardDamageTaken : 1); StanceServes();
        var rest = begins ? damage / blow / (1 - leaves!.Costs) * leaves.Costs * PowerOf(foe) : 0;
        Wakens(tags); if (damage > 0 && Drinks(damage * (begins ? 1 / (1 - leaves!.Costs) : 1), tags, stats.MaxHp)) { Wake(); return new Blow(Guarding ? BlowOutcome.Blocked : BlowOutcome.Hit, 0, false); }
        if (!melee && damage > 0) Life.Bump(LiveCounters.SpellsTaken);
        damage -= WardTakes(damage); damage -= ShieldTakes(damage, stats.MaxHp); Wake();
        if (made.Contains("fire")) _result.FireDamage += damage * nature;
        if (made.Contains("ice")) _result.ColdDamage += damage * nature; if (tags.Contains("poison")) _result.PoisonDamage += damage;
        var least = KeepsStanding(foe, damage) ? 1 : 0; if (least == 0 && OthersTake(foe, damage, stats)) { leaves = null; damage = 0; }
        Life.Hp = Math.Max(least, Life.Hp - damage); if (damage > 0) ThrownOff();
        WearArmor(damage, stats.MaxHp); if (damage > 0) HurtBy(foe, stats.MaxHp);
        _result.DamageTaken += damage; _result.HitBy.Add(foe.Def.Id); if (!melee) { GiftStruck(foe); SpellFills(); } else if (!Guarding) Touched(foe);
        _result.MinHpFraction = Math.Min(_result.MinHpFraction, Life.Hp / stats.MaxHp);
        GainWill(damage / stats.MaxHp / 0.05 * Spec.Will.DamagePerFivePercentMaxHp);
        if (Fallen) Falls(foe); else { AfterBlow(foe, stats); if (!Guarding) { if (leaves is not null && (begins || !lingers)) Suffer(leaves.Status, rest, by: foe); if (!melee) Touches(foe); if (boss is { Inflicts: { } brings }) Suffer(brings, by: foe, seconds: boss.Value.Seconds > 0 ? boss.Value.Seconds : null); } }
        StopGathering(); StopCasting();   // a guard can't be up while weaving, so this blow came through
        return new Blow(Guarding ? BlowOutcome.Blocked : BlowOutcome.Hit, damage, false);
    }

    private double PowerOf(Foe foe) => Assumed.CreatureTiers[foe.Def.Tier].Power * _c.Config.Assumed.LiveCreatures.BlowPower.GetValueOrDefault(foe.Def.Id, 1);
    /// <summary>What a creature's blow does to a body like the player's, before anything they can do about it.</summary>
    private double BlowOf(Foe foe, Stats stats, double drunk = 0) => Formulas.Damage(Spec.Combat, PowerOf(foe), foe.Lf, Formulas.Mitigation(Spec.Combat, stats.Armor + drunk * stats.AttackScalar, stats.LevelFactor)) * Variance();

    private void Falls(Foe? by, string? cause = null) { _result.KilledBy ??= by?.Def.Id; KilledBy = by?.Def.Id; _endedBy = cause; _fallenAt = Time; Guarding = false; LowerHeavy(); _shieldUntil = _wardUntil = 0; StopTaking(); BountyTaken(); }

    /// <summary>Move a spirit's Manifestation toward a target, at the pace the spec gives every spirit.</summary>
    public void Manifest(Foe foe, double percent, double seconds)
    {
        var step = Spec.Spirit.ApproachRatePerSecond * 100 * seconds;
        foe.Manifestation += Math.Clamp(percent - foe.Manifestation, -step, step);
    }

    public static bool IsSpirit(Foe foe) => foe.Def.Tags.Contains("spirit");

    // ---- time ----------------------------------------------------------------

    /// <summary>Move time forward. Returns what the fight came to on the step that ends it: everyone defeated, the player fallen, or no blow for a while.</summary>
    public EncounterSummary? Advance(double seconds)
    {
        HuntOver();
        if (seconds <= 0) return null;
        Time += seconds; if (!_named) LooksAtName();
        AdvanceLand(seconds);
        if (Time > _busyUntil) { if (!HeavyHeld) CurrentSwing = null; CurrentTechnique = null; }
        AdvanceGift(seconds); AdvanceMagic(seconds); AdvanceRace(seconds); AdvanceAilments(); AdvanceReactions(); AdvanceHealing(seconds); AdvanceTreating(); AdvanceGathering(); AdvanceWays(); AdvanceTalk(); AdvanceTheft(); AdvanceWork(seconds); AdvanceImbuing(seconds); AdvanceBoosts(seconds); AdvanceWater(seconds); AdvanceStealth(); AdvanceTaming(seconds); AdvanceTraps(); AdvanceTravel(); AdvanceWill(seconds); AdvanceOaths(seconds); AdvanceHomes(seconds); CatchBreath(); FeelAdrenaline(); QuestsRunOut(); Lessons.Pass(Life);

        var standing = _foes.Count(f => f.Alive && Concerns(f));
        var fighting = _foes.Count(f => f.Fights && Concerns(f)); if (fighting > 1) GainWill(Math.Min(fighting - 1, Spec.Will.ExtraFoeCap) * Spec.Will.ExtraFoePerSecond * seconds);
        if (InFight && Shared?.Waits(_foes, Fallen) != true && (standing == 0 && !Hurting || Fallen || Time - Math.Max(_lastBlow, _fightStart) >= Live.LeaveFightSeconds)) return EndFight();
        if (InFight || Fallen || Borrowing) return null;

        if (Time - _lastBlow > Spec.Will.OutOfCombatDrainDelaySeconds && _arts.Fades) Will = Math.Max(0, Will - Spec.Will.OutOfCombatDrainPerSecond * seconds);
        var maxHp = LifeEngine.Derive(Life).MaxHp;
        if (Life.LingeringDamage <= 0 && !Hurting && !Drowning && (Life.Belongings is null || Time - _lastBlow >= Spec.Healing.RestAfterSeconds)) Life.Hp = Math.Min(maxHp, Life.Hp + _c.Config.Assumed.Pacing.RestHpRegenPerSecond * Food.Rest(Life) * RestTimes * maxHp * seconds);
        return null;
    }

    private EncounterSummary EndFight()
    {
        // People who meant no harm count for no deed, no mastery and no skill.
        // Neither do a boss's helpers.
        var pack = _foes.Where(f => Counts(f) && f.CalledBy is null).ToList(); foreach (var some in (List<Foe>[])[_result.Killed, _result.Spared]) some.RemoveAll(f => !Counts(f) || f.CalledBy is not null); _result.Blocked.RemoveAll(f => f.CalledBy is not null); _result.HitBy.RemoveWhere(AttackValues.Fighters.ContainsKey);
        _result.Seconds = Time - _fightStart;
        _result.FinalHp = Life.Hp;
        _result.Died = Fallen;
        LetTheRestGo(); _result.Won = !Fallen && pack.All(f => !f.Alive);
        _result.Fled = !Fallen && !_result.Won;
        CountEscape(); OathAfterFight(_foes);
        var level = Life.LifeLevel; var known = WeaponAffinity;
        CountHybrid(pack); CountFormDeeds(pack); CountSlippedAway(pack); var summary = pack.Count == 0 ? new EncounterSummary() : Encounters.Apply(_c, Life, _result, pack, new FightOptions { Region = Region, Ambushed = _ambushed, Daytime = AtNight?.Invoke() != true, PartySize = Shared?.Players ?? 1, OthersWord = Shared?.OthersWord ?? [] }, _startHpFraction, _rng);
        if (_result.Died) Life.Hp = 0;   // what a Slime absorbed along the way doesn't bring it back
        Name(summary, Titles.AfterFight(Life, Shared is { } shared ? _result.Killed.Where(f => !shared.Helped.Contains(f)) : _result.Killed, level)); Name(summary, Titles.Fought(Life, _result.Killed));
        LearnFromTraps(summary); CountFight(); LearnFromFight(); LearnsWeapon(known); Spoils(summary); Settle(); BeastsAfterFight();
        if (Life.Quests.Raid is { } raid && _result.Killed.Exists(f => f.Raids)) raid.Killed = true;
        foreach (var foe in _result.Killed) QuestFoeGone(foe, false); foreach (var foe in _result.Spared) QuestFoeGone(foe, Shared?.OthersWord.Contains(foe) != true); foreach (var foe in _result.Killed.Concat(_result.Spared)) BountyGone(foe);   // somebody else's mercy is only a foe less
        _foes.Clear(); if (Shared is null) foreach (var foe in _shaken.Keys) foe.ShakenUntil = foe.WarShakenUntil = 0; _shaken.Clear(); _warShaken.Clear(); _windSpent = false; _bonusUsed.Clear(); AilmentsAfterFight(); GeneralAfterFight(); RaceAfterFight(); DrawsAfterFight(); WillRests(); _gaveUp.Clear(); _lost.Clear(); Shared?.Clear();
        return summary;
    }

    /// <param name="attacks">The creature began it, not the player.</param>
    private void Join(Foe foe, bool attacks = false)
    {
        if (_foes.Contains(foe)) return;
        if (!attacks) Betrays(foe); if (foe.Def.IsBoss) Life.AddDistinct(Counters.BossesMet, foe.Def.Id);
        if (_foes.Count == 0)
        {
            var hp = Life.Hp / LifeEngine.Derive(Life).MaxHp;
            _result = new FightResult { MinHpFraction = hp }; _startHpFraction = hp; _fightStart = Time; _instinctUsed = false; _ambushed = false; WillWakes(); WoundsOfANewFight();
        }
        foe.NextAttack = Time + 0.75 + 0.3 * _foes.Count;   // as in Combat.Fight
        if (foe.Def.Behavior == "ambusher") foe.NextAttack = Math.Max(foe.NextAttack, Time + Gifts.AmbushSignSeconds);
        _caught = FromHiding(foe) ? foe : null; _watches.Remove(foe); StepOut();
        if (foe.Def.Terror) _result.TerrorFaced++;
        _foes.Add(foe);
    }

    private double Variance() => 1 + (_rng.NextDouble() * 2 - 1) * Assumed.DamageVariance;
}
