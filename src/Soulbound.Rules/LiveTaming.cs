namespace Soulbound.Rules;

/// <summary>What came of offering a beast food. Everything but Started is a reason why not.</summary>
public enum FoodUse { Started, NotNow, NotThisOne, NothingToGain, NotCalm, WasHurt, TooFar, NoFood }

/// <summary>How the wait ended. A beast that wouldn't follow is still a friend.</summary>
public enum Courted { Broken, Befriended, Tamed, WouldNot }

/// <summary>Why nobody can be called to ride.</summary>
public enum MountUse { Started, NoMount, WontCarry, NotNow, InFight, NoRoom }

/// <summary>Beasts in play. <see cref="Taming"/>, <see cref="Courtship"/> and <see cref="Pack"/> hold the rules; the caller says how near a beast is, whether it is calm, and whom a companion or a foe reaches.</summary>
public sealed partial class LiveCombat
{
    /// <summary>When the player last hurt each beast. In order, as everything that is saved and loses entries.</summary>
    private readonly OrderedDictionary<Foe, double> _hurtAt = [];
    private double _beastHurtAt = double.NegativeInfinity, _mountAt;
    /// <summary>They have seen it in this fight. Once is enough.</summary>
    private bool _sawCruelty;
    private Courtship? _courting;
    private Foe? _courted;

    /// <summary>The beasts that follow this life, and its friends.</summary>
    public Pack Pack => Life.Pack;
    /// <summary>A golem is finished.</summary>
    public event Action<Golem>? GolemStands;
    /// <summary>A companion had enough, or nobody revived it.</summary>
    public event Action<TamedBeast>? BeastLeft;
    private TamingSpec Tames => Spec.Taming;

    // ---- making friends --------------------------------------------------------------------

    /// <summary>The beast that is being fed from the hand.</summary>
    public Foe? Courting => _courting is null && !Mirrors ? null : _courted;
    /// <summary>How much of the wait is over, from 0 to 1.</summary>
    public double CourtShare => _courting?.Share ?? (_courted is null ? 0 : _courtShown);
    private double _courtShown;
    /// <summary>The wait is over, one way or the other, and this is what it taught.</summary>
    public event Action<Foe, Courted, EncounterSummary?>? CourtEnded;

    public bool IsFriend(Foe foe) => foe.Who is { } who && Pack.IsFriend(who);

    /// <summary>What it would take from the player's bag, the cheapest first. Null when there is nothing.</summary>
    public string? FoodFor(string beast) => Life.Belongings is not { } own ? null :
        own.Goods.Keys.Where(id => Rules.Taming.Food(_c.Materials[id]) is { } food && Rules.Taming.Eats(_c, beast, food)).OrderBy(id => Outfit.Price(_c, _c.Materials[id])).ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Whether it would follow this life at the end of the wait, or why not.</summary>
    public TamingBar MayTame(Foe foe) => foe.Who is { } who ? Rules.Taming.ToTame(Life, Pack, foe.Def, who) : TamingBar.NotThisOne;

    /// <param name="calm">It rests or roams, and isn't wary.</param>
    /// <param name="guards">A boss, or the guardian of a dungeon.</param>
    public FoodUse MayOffer(Foe foe, double meters, bool calm, bool guards = false)
    {
        if (foe.Who is null || foe.ForQuest is not null || foe.Raids || !foe.Alive || Rules.Taming.ToBefriend(_c, foe.Def, guards) != TamingBar.None) return FoodUse.NotThisOne;
        if (!AtPeace || Riding || _courting is not null || Stuck || Dodging || Time < _busyUntil) return FoodUse.NotNow;
        if (IsFriend(foe) && MayTame(foe) != TamingBar.None) return FoodUse.NothingToGain;
        if (meters > Tames.WithinMeters) return FoodUse.TooFar; if (!calm) return FoodUse.NotCalm;
        if (SinceHurt(foe) < Tames.CalmAfterHurtSeconds) return FoodUse.WasHurt;
        return FoodFor(foe.Def.Id) is null ? FoodUse.NoFood : FoodUse.Started;
    }

    /// <summary>Offer it food. The food is gone, and the wait begins.</summary>
    public FoodUse Offer(Foe foe, double meters, bool calm, bool guards = false)
    {
        if (MayOffer(foe, meters, calm, guards) is not FoodUse.Started and var why) return why;
        LowerGuard(); Spend(Life.Belongings!, FoodFor(foe.Def.Id)!, 1); Forgets(foe); _courted = foe; _courting = new Courtship(Life, foe.Def);
        return FoodUse.Started;
    }

    /// <summary>Time passes beside the beast. Call it every step while <see cref="Courting"/>.</summary>
    public void Sit(double seconds, double meters, bool calm)
    {
        if (_courting is not { } wait || _courted is not { } foe) return;
        var now = wait.Step(seconds, meters, calm && AtPeace && foe.Alive && CurrentSwing is null && CurrentTechnique is null && !Riding, SinceHurt(foe)); if (now == Patience.Waiting) return;
        _courting = null; _courted = null; if (now == Patience.Broken) { CourtEnded?.Invoke(foe, Courted.Broken, null); return; }
        // A friend it is in any case. Whether it follows is up to it.
        var tries = MayTame(foe) == TamingBar.None; var first = Pack.Befriend(foe.Who!, foe.Def); var tamed = tries ? Pack.Tame(foe.Who!, foe.Def, foe.Level, _rng, ChosenTame(foe.Def, TamingBar.None), () => GiftTries(Taming.Chance(Life, foe.Def, foe.Level))) : null; if (first) { Life.Bump(LiveCounters.BeastsBefriended); GiftDid("beast_friend", foe.Def.Id); }
        if (tamed is not null) BountyGone(foe);
        GiftTamed(foe, tamed is not null);
        // A beast teaches once as a friend and once when it is first asked to follow. Asking again, or letting it go and starting over, teaches nothing.
        var asked = tries && Pack.Teaches(foe.Who!); if (!first && !asked) { CourtEnded?.Invoke(foe, tamed is not null ? Courted.Tamed : tries ? Courted.WouldNot : Courted.Befriended, new EncounterSummary()); return; }
        var outcome = tries && tamed is null ? Spec.Affinity.Outcome.Failure : Spec.Affinity.Outcome.Success;
        var ev = LifeEngine.AddEvent(Life, All.Bots.ActionTags["tame"], Spec.Affinity.Base["tame"], 1, Formulas.Context("tame", foe.Def.Id, Region.Id), outcome, Region.DangerTier);
        if (asked) Practise(foe.Def.Id);
        var earned = new EncounterSummary { Xp = ev.Xp, LevelsGained = LifeEngine.GainXp(Life, ev.Xp) }; earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life)); earned.EvolvedSkills.AddRange(LifeEngine.EvolveSkills(Life)); earned.Offers.AddRange(Growth.NewOffers());
        CourtEnded?.Invoke(foe, tamed is not null ? Courted.Tamed : tries ? Courted.WouldNot : Courted.Befriended, earned);
    }

    /// <summary>Gentle Hands grows with every wait that comes to its end. Only a beast without a wound counts for its deed: food is refused for a while after a blow, so a wound shows for longer than the memory of it.</summary>
    private void GiftTamed(Foe foe, bool follows)
    {
        if (!Holds("gentle_hands")) return; PracticeGift(); if (follows && foe.Hp >= foe.MaxHp && !_hurtAt.ContainsKey(foe)) GiftDid("gentle_hands", foe.Def.Id);
    }
    private double SinceHurt(Foe foe) => _hurtAt.TryGetValue(foe, out var at) ? Time - at : double.PositiveInfinity;
    private void Remembers(Foe foe) { if (foe.Who is not null && Tames.Beasts.ContainsKey(foe.Def.Id)) { _hurtAt.Remove(foe); _hurtAt.Add(foe, Time); } }
    /// <summary>The player raised a hand against a beast that would have left them alone. Their own beasts don't forget it.</summary>
    private void Betrays(Foe foe) { if (!_sawCruelty && foe.Def.Tags.Contains("beast") && (LeavesAlone(foe) || !foe.Def.AttacksFirst(Life))) { _sawCruelty = true; Pack.SawCruelty(); } }

    /// <summary>The taming skill in use, the better one.</summary>
    private string? BondSkill => Tames.Bonds.Keys.LastOrDefault(Life.Skills.ContainsKey);
    /// <summary>A try teaches the skill as much as a use in a fight does, and less with every beast of the same kind in the same region.</summary>
    private void Practise(string beast)
    {
        if (BondSkill is not { } id) return;
        Life.Skills[id].UsesSingle++; LifeEngine.PracticeOn(Life, id, beast, Region.Id, All.SkillEffects.MasteryPointsPerUse);
    }

    // ---- looking after them --------------------------------------------------------------------

    /// <summary>Give one of them its meal for the day. False when it needs none, or there is nothing it eats.</summary>
    public bool Feed(TamedBeast beast)
    {
        if (!AtPeace || FoodFor(beast.Kind) is not { } id || !Pack.Feed(beast, Rules.Taming.Food(_c.Materials[id])!)) return false;
        Spend(Life.Belongings!, id, 1); return true;
    }

    /// <summary>A bandage that would help it.</summary>
    public string? BandageFor(TamedBeast beast) => beast.FellAt is not null || beast.Health >= 1 - 1e-9 || beast.MendsFor > 0 ? null : Life.Belongings?.Goods.Keys.FirstOrDefault(id => _c.Materials[id] is { Kind: "bandage", Use.Health: > 0 });
    /// <summary>Bandage it. It works as on a person, and earns nothing.</summary>
    public bool Bandage(TamedBeast beast)
    {
        if (!AtPeace || BandageFor(beast) is not { } id) return false;
        var use = _c.Materials[id].Use!; Spend(Life.Belongings!, id, 1); beast.MendsFor = Math.Max(use.Over, 1e-3); beast.Mends = use.Health / beast.MendsFor; beast.MendsInAFight = false; BeastTreated(beast, use.Health); return true;
    }

    /// <summary>Something that would bring it back, while there is still time.</summary>
    public string? RevivalFor(TamedBeast beast) => beast.FellAt is null ? null : Life.Belongings?.Goods.Keys.FirstOrDefault(id => _c.Materials[id].Use?.Revives > 0);
    /// <summary>Bring a fallen one back.</summary>
    public bool Revive(TamedBeast beast)
    {
        if (!AtPeace || RevivalFor(beast) is not { } id) return false;
        Spend(Life.Belongings!, id, 1); Pack.Revive(beast, _c.Materials[id].Use!.Revives); return true;
    }

    /// <summary>Let it go. It stays a friend.</summary>
    public bool Release(TamedBeast beast) { if (!AtPeace) return false; if (Pack.Mount == beast) GetOff(); if (Pack.Bound(beast)) _way.CompanionFell(); return Pack.Release(beast); }
    /// <summary>Let a companion carry, or the one that carries go along instead.</summary>
    public bool Saddle(TamedBeast beast) { if (!AtPeace) return false; GetOff(); return Pack.Saddle(beast); }

    /// <summary>The skill that leads golems, the better one.</summary>
    private string? GolemSkill => _c.Golems.Skills.LastOrDefault(Life.Skills.ContainsKey);
    /// <summary>What a golem needs, done in peace: fuel, a kit, a new Crystal, or to be taken apart.</summary>
    public GolemUse Refuel(Golem g) => AtPeace ? Pack.Golems.Refuel(g) : GolemUse.NotNow;
    public GolemUse Mend(Golem g) => Pack.Golems.Mend(g, AtPeace);
    public GolemUse Relight(Golem g) => Pack.Golems.Relight(g, AtPeace);
    public int TakeApart(Golem g) { if (AtPeace && Pack.Steed == g) GetOff(); return Pack.Golems.TakeApart(g, AtPeace); }

    private void AdvanceTaming(double seconds)
    {
        while (_hurtAt.Count > 0 && Time - _hurtAt.GetAt(0).Value >= Tames.CalmAfterHurtSeconds) _hurtAt.RemoveAt(0);
        Pack.PenFeeds = Pen is { } pen && Works(pen); Pack.Advance(); foreach (var b in Pack.Penned) b.Health = Math.Min(1, b.Health + All.Pacing.RestHpRegenPerSecond * seconds); var rests = !InFight && Time - Math.Max(_lastBlow, _beastHurtAt) >= Spec.Healing.RestAfterSeconds;
        foreach (var b in Pack.All)   // a golem doesn't rest back to health
        {
            if (b.FellAt is not null) continue; if (InFight && !b.MendsInAFight) b.MendsFor = 0;
            var mends = Math.Min(seconds, b.MendsFor); b.Health = Math.Min(1, b.Health + mends * b.Mends + (rests ? All.Pacing.RestHpRegenPerSecond * seconds * BeastsRest : 0)); b.MendsFor -= mends;
        }
        if (_mountAt > 0) { if (InFight || Fallen || Deep || !Pack.Carries) _mountAt = 0; else if (Time >= _mountAt) { _mountAt = 0; Riding = true; Sneaking = false; } }
        if (Riding && (Fallen || !Pack.Carries)) GetOff();
    }

    // ---- fighting beside them ----------------------------------------------------------------------

    /// <summary>One of them went down.</summary>
    public event Action<Follower>? BeastFell;

    /// <summary>A companion never goes for somebody of the town who didn't come at the player. That blow is the player's alone.</summary>
    public bool HoldsBack(Foe foe) => foe.Person is not null && !_cameForMe.Contains(foe) || !Concerns(foe);

    /// <summary>It is ready to bite again. It leaves alone whoever gave up, because what happens to them is up to the player, and whoever a bite would wake.</summary>
    public bool MayBite(Follower beast, Foe foe) => !Fallen && foe.Fights && !Sleeps(foe) && !HoldsBack(foe) && Time >= beast.NextBite && _foes.Contains(foe) && Pack.Fights(beast);

    /// <summary>A companion reaches a foe in the fight, and this is what it does. Null when it can't bite yet. What it does counts as the player's act, but teaches the player nothing about striking. A vow-keeper's only holds a foe's eye.</summary>
    public double? Bites(Follower beast, Foe foe)
    {
        if (!MayBite(beast, foe)) return null;
        beast.NextBite = Time + Tames.BiteSeconds; _lastBlow = Time; Helps(beast.Who); if ((beast is Golem ? GolemSkill : BondSkill) is { } id && _bonusUsed.Add(id)) CountUse(id); if (Life.VowKeeper) return 0;
        var damage = Pack.Bite(foe.Armor, foe.Lf) * Variance(); if (IsSpirit(foe)) damage *= Formulas.SpiritBandFor(Spec.Spirit, foe.Manifestation).PhysicalTaken;
        var before = foe.Hp; foe.Hp -= damage; _result.TotalDamage += damage; Remembers(foe); if (!foe.Alive) { _result.Killed.Add(foe); OathKills(foe, false); } NearlyBeaten(foe, before); Wrong(foe, false);
        return damage;
    }

    /// <summary>A creature's blow reaches a companion. It hurts like the same blow would hurt its tamer, who can't guard for it.</summary>
    public double Bitten(Foe foe, Follower beast)
    {
        if (!foe.Fights || HelplessFor(foe) > 0 || beast.Down || Pack.MaxHpOf(beast) <= 0) return 0; var ails = foe.Ailing; if (GoesWide(ails)) return 0;
        var damage = BlowOf(foe, beast is Golem golem ? Pack.Golems.Defends(golem) : LifeEngine.Derive(Life)) * MoraleTaken(foe) * (ails?.Deals(Status) ?? 1); damage = PastCover(beast.Who, damage); _lastBlow = _beastHurtAt = Time; Pack.Hurt(beast, damage); if (beast is TamedBeast hurt) BeastHurt(hurt, foe); if (beast.Down) { if (beast is TamedBeast own && Pack.Bound(own)) _way.CompanionFell(); BeastFell?.Invoke(beast); }
        return damage;
    }

    private void BeastsAfterFight() { _sawCruelty = false; if (_result.Won) Pack.Won(); }

    // ---- riding ----------------------------------------------------------------------------------

    public bool Riding { get; private set; }
    /// <summary>Seconds until the mount is there. 0 when none was called.</summary>
    public double MountIn => _mountAt > 0 ? Math.Max(0, _mountAt - Time) : 0;
    /// <summary>A mount sets its own speed: nothing that makes the player faster or slower adds to it.</summary>
    public double RideSpeed => Tames.MountMetersPerSecond;
    /// <summary>The player was thrown off.</summary>
    public event Action? Thrown;

    /// <param name="open">There is room for it: open sky, and dry ground.</param>
    public MountUse Call(bool open)
    {
        if (Pack.Steed is null) return MountUse.NoMount; if (InFight) return MountUse.InFight; if (!Pack.Carries) return MountUse.WontCarry;
        if (Fallen || Riding || _mountAt > 0 || Stuck) return MountUse.NotNow; if (!open || Deep) return MountUse.NoRoom;
        LowerHeavy(); _mountAt = Time + Tames.MountCallSeconds; return MountUse.Started;
    }

    public void GetOff() { Riding = false; _mountAt = 0; }

    /// <summary>Show whom this player feeds and whether somebody carries them, as the region says.</summary>
    /// <param name="share">How much of the wait is over.</param>
    /// <param name="mountIn">Seconds until the mount is there, or 0.</param>
    public void ShowBeasts(Foe? courted, double share, bool riding, double mountIn)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        _courted = courted; _courtShown = share; Riding = riding; _mountAt = mountIn > 0 ? Time + mountIn : 0;
    }
    /// <summary>Show how one of this player's beasts is, as the region says.</summary>
    public void ShowBeast(Follower one, double health, bool mends) { if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight"); one.Health = health; if (one is TamedBeast beast) { beast.MendsFor = mends ? 1 : 0; beast.Mends = 0; } }
    private void ThrownOff() { _mountAt = 0; if (!Riding) return; Riding = false; Thrown?.Invoke(); }
}
