using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Beasts in a played life: offering food, companions in a fight, looking after them, and riding.</summary>
public class LiveTamingTests
{
    /// <summary>Dice that always fall the same way.</summary>
    private sealed class Fixed(double roll) : Random { public override double NextDouble() => roll; }

    private static LiveCombat Start(double roll = 0.5, string? gift = null, params string[] skills)
    {
        var life = NewLife(); life.CurrentRegion = "sunfields"; foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; if (gift is not null) life.Birthright = new BirthrightState { Id = gift };
        life.Belongings = new Belongings(); life.Belongings.Goods["boar_meat"] = 20; life.Belongings.Goods["bandage"] = 5; life.Hp = LifeEngine.Derive(life).MaxHp;
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Fixed(roll));
    }
    private static LiveCombat Tamer() => Start(0.5, null, "animal_taming");
    private static LiveCombat Master() => Start(0.3, null, "animal_taming", "beast_master");
    private static Foe Beast(string id = "dire_boar", string who = "b1", double hp = 1e9) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp, Armor = 0, Who = who };
    private static void Wait(LiveCombat f, double seconds, Action? each = null) { for (var t = 0.0; t < seconds - 1e-9; t += 0.1) { f.Advance(0.1); each?.Invoke(); } }
    private static (Courted End, EncounterSummary? Earned) Court(LiveCombat f, Foe beast, double seconds = 60.05)
    {
        (Courted, EncounterSummary?) came = default; var ended = 0; void On(Foe b, Courted end, EncounterSummary? got) { Assert.Same(beast, b); came = (end, got); ended++; }
        f.CourtEnded += On; Assert.Equal(FoodUse.Started, f.Offer(beast, 2, calm: true)); Wait(f, seconds, () => f.Sit(0.1, 2, true)); f.CourtEnded -= On; Assert.Equal(1, ended); return came;
    }
    private static TamedBeast Tame(LiveCombat f, string who = "b1", string id = "dire_boar") { Assert.Equal(Courted.Tamed, Court(f, Beast(id, who), 120.05).End); return f.Pack.All.First(b => b.Who == who); }
    private static double Full(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static double Meat(LiveCombat f) => f.Life.Belongings!.Goods.GetValueOrDefault("boar_meat");

    // ---- making friends --------------------------------------------------------------------

    [Fact]
    public void AnyoneCanBefriendABeastWithFoodAndPatience()
    {
        var f = Start(); var boar = Beast(); Assert.False(f.LeavesAlone(boar)); var before = f.Life.Current.GetValueOrDefault("taming"); var (end, earned) = Court(f, boar);
        Assert.Equal(Courted.Befriended, end); Assert.True(earned!.Xp > 0); Assert.True(f.Life.Current["taming"] > before); Assert.Equal(19, Meat(f)); Assert.Equal(1, f.Life.Counter(LiveCounters.BeastsBefriended)); Assert.Empty(f.Pack.All);
        Assert.True(f.LeavesAlone(boar)); Assert.Equal(FoodUse.NothingToGain, f.MayOffer(boar, 2, true)); Assert.False(f.LeavesAlone(Beast(who: "b2")));
        f.SwingLands(boar); f.StartSwing(); f.SwingLands(boar); Assert.True(f.InFight); Assert.True(f.LeavesAlone(boar));   // for the rest of the life
    }

    [Fact]
    public void WhatStandsInTheWay()
    {
        var f = Start(); var boar = Beast(); Assert.Equal(FoodUse.TooFar, f.MayOffer(boar, 3.1, true)); Assert.Equal(FoodUse.NotCalm, f.MayOffer(boar, 2, false)); Assert.Equal(FoodUse.NotThisOne, f.MayOffer(boar, 2, true, guards: true));
        Assert.Equal(FoodUse.NotThisOne, f.MayOffer(Beast("bandit"), 2, true)); Assert.Equal(FoodUse.NotThisOne, f.MayOffer(new Foe { Def = boar.Def, Hp = 9, MaxHp = 9 }, 2, true));
        f.Engage(Beast(who: "other")); Assert.Equal(FoodUse.NotNow, f.MayOffer(boar, 2, true)); Wait(f, 30); Assert.Equal(FoodUse.Started, f.MayOffer(boar, 2, true));
        f.StartSwing(); f.SwingLands(boar); Wait(f, 40); Assert.False(f.InFight); Assert.Equal(FoodUse.WasHurt, f.MayOffer(boar, 2, true)); Wait(f, 262); Assert.Equal(FoodUse.Started, f.MayOffer(boar, 2, true));
        f.Life.Belongings!.Goods.Remove("boar_meat"); Assert.Equal(FoodUse.NoFood, f.MayOffer(boar, 2, true)); f.Life.Belongings.Goods["healing_draught"] = 1; Assert.Equal(FoodUse.NoFood, f.MayOffer(boar, 2, true));
    }

    [Fact]
    public void LeavingOrAFightEndsTheWaitAndTheFoodIsGone()
    {
        foreach (var spoil in new Action<LiveCombat, Foe>[] { (f, b) => f.Sit(0.1, 3.5, true), (f, b) => f.Sit(0.1, 2, false), (f, b) => { f.Engage(Beast(who: "x")); f.Sit(0.1, 2, true); }, (f, b) => { f.StartSwing(); f.Sit(0.1, 2, true); } })
        {
            var f = Start(); var boar = Beast(); Courted? end = null; f.CourtEnded += (_, e, _) => end = e; f.Offer(boar, 2, true); Assert.Same(boar, f.Courting); Wait(f, 30, () => f.Sit(0.1, 2, true)); Assert.Equal(0.5, f.CourtShare, 2);
            spoil(f, boar); Assert.Equal(Courted.Broken, end); Assert.Null(f.Courting); Assert.Equal(19, Meat(f)); Assert.False(f.IsFriend(boar)); Assert.Equal(0, f.Life.Counter(LiveCounters.BeastsBefriended));
        }
    }

    [Fact]
    public void TamingTakesTheSkillAndABeastThatWontIsStillAFriend()
    {
        var f = Tamer(); var practised = f.Life.Skills["animal_taming"].Points; var boar = Tame(f); Assert.Contains(boar, f.Pack.Companions); Assert.Equal(1, f.Life.Counter(LiveCounters.BeastsBefriended)); Assert.True(f.Life.Skills["animal_taming"].Points > practised);
        var shy = Start(0.99, null, "animal_taming"); var wild = Beast(); Assert.Equal(Courted.WouldNot, Court(shy, wild).End); Assert.True(shy.IsFriend(wild)); Assert.Empty(shy.Pack.All);
        Assert.Equal(FoodUse.NothingToGain, shy.MayOffer(wild, 2, true)); shy.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; Assert.Equal(FoodUse.Started, shy.MayOffer(wild, 2, true));   // tomorrow
        Court(shy, wild); Assert.Equal(1, shy.Life.Counter(LiveCounters.BeastsBefriended));   // each beast counts once
    }

    [Fact]
    public void TenFriendsTeachAnimalTamingAndItGrowsIntoBeastMaster()
    {
        var f = Start(); for (var i = 0; i < 9; i++) Court(f, Beast(who: $"b{i}")); Assert.False(f.Life.Skills.ContainsKey("animal_taming")); Assert.Contains("animal_taming", Court(f, Beast(who: "b9")).Earned!.NewSkills);
        f.Life.Skills["animal_taming"].Points = 1e6; f.Life.Skills["animal_taming"].Level = 10; Assert.Contains("beast_master", Court(f, Beast(who: "b10")).Earned!.EvolvedSkills); Assert.Equal(2, Taming.Bond(f.Life)!.Companions);
        foreach (var id in new[] { "animal_taming", "beast_master" }) Assert.NotNull(TechniqueCards.Text(Content, id));
    }

    // ---- fighting beside them ----------------------------------------------------------------------

    /// <summary>Whether a foe that surrendered lives is up to the player, so their companions let go of it. A bite can still make it give up.</summary>
    [Fact]
    public void CompanionsLeaveAloneWhoeverGaveUp()
    {
        var f = Tamer(); var boar = Tame(f); var bandit = Beast("bandit", "x", hp: 1000); bandit.ForQuest = "third:raiders:0"; bandit.Hp = 1000 * Content.Config.Spec.Sparing.BelowHp + 0.01; var gave = 0; f.GaveUp += _ => gave++;
        f.Engage(bandit); Assert.True(f.Bites(boar, bandit) > 0); Assert.Equal(1, gave); Assert.True(f.Surrendered(bandit)); var hp = bandit.Hp;
        Wait(f, 5); Assert.False(f.MayBite(boar, bandit)); Assert.Null(f.Bites(boar, bandit)); Assert.Equal(hp, bandit.Hp); Assert.NotNull(f.Spare(bandit));
    }

    /// <summary>A beast that gave up and runs, or got away, is left alone too, whenever the bite would land.</summary>
    [Fact]
    public void CompanionsLeaveAloneWhoeverRuns()
    {
        var f = Tamer(); var boar = Tame(f); var wild = Beast(who: "w", hp: 1000); wild.ForQuest = "fence:boar:0"; wild.Hp = 1000 * Content.Config.Spec.Sparing.BelowHp + 0.01; var other = Beast("bandit", "x"); f.Engage(wild); f.Engage(other);
        Assert.True(f.MayBite(boar, wild)); Assert.True(f.Bites(boar, wild) > 0); Assert.True(wild.GaveUp); Wait(f, 2); var hp = wild.Hp; Assert.Null(f.Bites(boar, wild)); f.GotAway(wild); Assert.Null(f.Bites(boar, wild)); Assert.Equal(hp, wild.Hp);
        Assert.NotNull(f.Bites(boar, other));   // whoever still fights is fair game
    }

    /// <summary>What a companion does to somebody's soldier, its tamer did.</summary>
    [Fact]
    public void AFactionHoldsThePlayerToAccountForACompanionsKill()
    {
        double After(bool bites)
        {
            var f = Tamer(); f.Watched = () => true; var boar = Tame(f); var mage = Beast("battlemage", "m", hp: 0.1); var side = mage.Def.Faction!; f.Engage(mage); var before = Reputation.Of(f.Life, side);
            if (bites) f.Bites(boar, mage); else { f.StartSwing(); f.SwingLands(mage); } Assert.False(mage.Alive); f.Advance(0.1); Assert.False(f.InFight); return Reputation.Of(f.Life, side) - before;
        }
        var own = After(bites: false); Assert.True(own < 0); Assert.Equal(own, After(bites: true), 9);
    }

    // ---- in a dungeon --------------------------------------------------------------------------------

    [Fact]
    public void OneComesAlongIntoADungeonAndTheOtherWaitsUnharmed()
    {
        var f = Master(); var a = Tame(f, "a"); var b = Tame(f, "b"); Assert.True(f.Pack.MustChoose); Assert.True(f.Pack.ComesAlong(a)); Assert.False(f.Pack.ComesAlong(b)); Assert.False(f.Pack.Waits(b)); Assert.True(f.Pack.Fights(b));
        var power = f.Pack.Power; var most = f.Pack.MaxHp; f.Pack.Prefer(b); Assert.True(f.Pack.Within(true)); Assert.False(f.Pack.Within(true)); Assert.Equal((true, false), (f.Pack.Waits(a), f.Pack.Waits(b))); Assert.Equal((false, true), (f.Pack.Fights(a), f.Pack.Fights(b)));
        Assert.Equal((power, most), (f.Pack.Power, f.Pack.MaxHp));   // the one that came is no stronger for being alone
        f.Pack.Prefer(a); Assert.True(f.Pack.Waits(a));   // settled at the door
        var bandit = Beast("bandit", "x"); f.Engage(bandit); Assert.Null(f.Bites(a, bandit)); Assert.NotNull(f.Bites(b, bandit)); f.Pack.SawCruelty(); Assert.Equal((50, 30), (a.Loyalty, b.Loyalty));
        for (var day = 0; day < 3; day++) { f.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; f.Pack.Advance(); } Assert.Equal((50, 10), (a.Loyalty, b.Loyalty));   // the wait costs nothing; the one inside went hungry for two days
        f.Pack.Hurt(b, 1e9); Assert.True(f.Pack.Waits(a));   // nobody comes in later
        Assert.True(f.Pack.Within(false)); Assert.False(f.Pack.Waits(a)); Assert.Equal(1, a.Health); f.Pack.Prefer(b); f.Pack.Within(true); Assert.False(f.Pack.Waits(a));   // a fallen one can't come, so the other does
    }

    [Fact]
    public void WhenThePlayIsLostTheBeastsStay()
    {
        var f = Master(); var a = Tame(f, "a"); Tame(f, "b"); Tame(f, "c"); f.Pack.Prefer(f.Pack.Companions[1]); f.Pack.Hurt(a, f.Pack.MaxHp / 4); a.MendsFor = 5; f.Pack.Within(true); var names = Enumerable.Range(0, 5).Select(_ => f.Pack.NameFor("dire_boar")).ToList(); f.Pack.Befriend(names[4], Content.Creatures["dire_boar"]);
        var game = SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = f.Life, Parts = { ["play"] = [SavedGame.PlayFormat, 1, 2, 3] } }.Write(Content)); var life = game.Life!;
        Assert.ThrowsAny<Exception>(() => { var broken = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(1)); Keeper.Load(Content, game.Parts["play"], SavedGame.PlayFormat, broken.Keep); });
        // The game then begins again at the wayshrine with the same life, and new beasts in every place.
        var again = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(1)); (string, string, double, bool, double)[] Of(Pack p) => [.. p.All.Select(b => (b.Who, b.Kind, b.Loyalty, b.FedToday, b.Health))];
        Assert.Equal(Of(f.Pack), Of(again.Pack)); Assert.Equal(3, again.Pack.All.Count()); Assert.Equal("c", again.Pack.Mount!.Who); Assert.Equal((f.Pack.Friends, f.Pack.FriendKinds), (again.Pack.Friends, again.Pack.FriendKinds)); Assert.False(again.Pack.Teaches("a"));
        Assert.All(again.Pack.All, b => Assert.False(again.Pack.Waits(b))); Assert.Equal(0, again.Pack.Companions[0].MendsFor); Assert.True(again.Pack.ComesAlong(again.Pack.Companions[1]));
        Assert.True(again.Pack.IsFriend(names[4])); for (var i = 0; i < 50; i++) Assert.False(again.Pack.IsFriend(again.Pack.NameFor("dire_boar")));   // and none of them carries an old friend's name
        TamedBeast? left = null; again.BeastLeft += b => left = b; again.Life.PlayMinutes += 100 * Spec.Time.InGameDayRealMinutes; again.Pack.Advance(); Assert.NotNull(left);
    }

    [Fact]
    public void WhoCameAlongIsSaved()
    {
        var f = Master(); var a = Tame(f, "a"); Tame(f, "b"); f.Pack.Prefer(f.Pack.Companions[1]); f.Pack.Within(true); f.Pack.Companions[1].MendsFor = 3; f.Pack.Companions[0].NextBite = 7; var lasting = Keeper.Save(Content, SavedLife.Format, f.Pack.Keep); var running = Keeper.Save(Content, SavedGame.PlayFormat, f.Pack.KeepRunning);
        var back = new Pack(f.Life); Keeper.Load(Content, lasting, SavedLife.Format, back.Keep); Assert.False(back.Waits(back.Companions[0])); Keeper.Load(Content, running, SavedGame.PlayFormat, back.KeepRunning); Assert.Equal(running, Keeper.Save(Content, SavedGame.PlayFormat, back.KeepRunning)); Assert.Equal(3, back.Companions[1].MendsFor); Assert.True(back.Waits(back.Companions[0])); Assert.False(back.Waits(back.Companions[1])); Assert.False(back.Within(true)); back.Within(false); Assert.True(back.ComesAlong(back.Companions[1])); Assert.False(back.Teaches("a"));
    }

    [Fact]
    public void OneTamedInsideComesAlongWhenNobodyDid()
    {
        var f = Master(); f.Pack.Within(true); var a = Tame(f, "a"); var b = Tame(f, "b"); Assert.Equal((false, true), (f.Pack.Waits(a), f.Pack.Waits(b)));
    }

    [Fact]
    public void ACompanionBitesWhatFightsThePlayer()
    {
        var f = Tamer(); var boar = Tame(f); var bandit = Beast("bandit", "x"); Assert.Null(f.Bites(boar, bandit)); f.Engage(bandit); var will = f.Will; var hp = bandit.Hp;
        var dealt = f.Bites(boar, bandit)!.Value; Assert.Equal(f.Pack.Bite(0, 1), dealt, 6); Assert.Equal(hp - dealt, bandit.Hp, 3); Assert.Equal(will, f.Will); Assert.Null(f.Bites(boar, bandit)); Wait(f, 1.6); Assert.NotNull(f.Bites(boar, bandit));
    }

    [Fact]
    public void ItsKillsAreThePlayersAndAWonFightCounts()
    {
        var f = Tamer(); var boar = Tame(f); var kills = f.Life.Counter(Counters.Kills); f.Engage(Beast("bandit", "x", hp: 0.1)); f.Bites(boar, f.Foes[0]); f.Advance(0.1);
        Assert.False(f.InFight); Assert.Equal(kills + 1, f.Life.Counter(Counters.Kills)); Assert.Equal(1, f.Pack.WonBeside(1));
    }

    [Fact]
    public void AVowKeepersCompanionHurtsNobody()
    {
        var f = Tamer(); var boar = Tame(f); f.Life.VowKeeper = true; var bandit = Beast("bandit", "x"); f.Engage(bandit); Assert.Equal(0, f.Bites(boar, bandit)); Assert.Equal(bandit.MaxHp, bandit.Hp); Assert.True(f.Pack.Fights(boar));
    }

    [Fact]
    public void ItIsHurtLikeItsTamerFallsAndRestsAtTheSameRate()
    {
        var f = Tamer(); var boar = Tame(f); TamedBeast? fell = null; f.BeastFell += b => fell = b; var bandit = Beast("bandit", "x"); f.Engage(bandit); Wait(f, 2);
        var mine = f.Life.Hp; var hurt = f.Bitten(bandit, boar); var blow = f.FoeStrikes(bandit, true)!.Value.Damage; Assert.Equal(hurt, blow, 6); Assert.Equal(1 - hurt / f.Pack.MaxHp, boar.Health, 6); Assert.Equal(mine - blow, f.Life.Hp, 6);
        Wait(f, Config.Assumed.LiveCombat.LeaveFightSeconds + 8); Assert.False(f.InFight); boar.Health = 0.5; Wait(f, 10); Assert.Equal(0.5 + 10 * Config.Assumed.Pacing.RestHpRegenPerSecond, boar.Health, 3);
        f.Engage(bandit); while (fell is null) f.Bitten(bandit, boar); Assert.Same(boar, fell); Assert.False(f.MayBite(boar, bandit)); Assert.Equal(0, f.Bitten(bandit, boar)); Wait(f, 60); Assert.Equal(0, boar.Health);
    }

    [Fact]
    public void ABlowMeantForACompanionTeachesThePlayerNothing()
    {
        var f = Tamer(); var bandit = Beast("bandit", "x"); f.Engage(bandit); Wait(f, 2); f.FoeStrikes(bandit, reaches: false, meant: false); Assert.Equal(0, f.Life.Counter(LiveCounters.BlowsBaited)); Wait(f, 5); f.FoeStrikes(bandit, reaches: false); Assert.Equal(1, f.Life.Counter(LiveCounters.BlowsBaited));
    }

    [Fact]
    public void HurtingABeastThatTrustsThePlayerCostsLoyalty()
    {
        var f = Tamer(); var boar = Tame(f); var friend = Beast(who: "friend"); f.Pack.Befriend("friend", friend.Def); void Strike(Foe foe) { Wait(f, 40); f.StartSwing(); f.SwingLands(foe); Assert.True(foe.Hp < foe.MaxHp); }
        Strike(Beast(who: "wild")); Assert.Equal(50, boar.Loyalty);   // it would have gone for the player at sight
        Strike(friend); Assert.Equal(30, boar.Loyalty); f.StartSwing(); f.SwingLands(friend); Assert.Equal(30, boar.Loyalty);   // once for each fight
        var other = Beast(who: "o2"); f.Pack.Befriend("o2", other.Def); f.Engage(other); Assert.Equal(30, boar.Loyalty);   // it began
        var gentle = Start(0.5, "beast_friend", "animal_taming"); var mine = Tame(gentle); gentle.StartSwing(); gentle.SwingLands(Beast(who: "w")); Assert.Equal(30, mine.Loyalty);
    }

    [Fact]
    public void GentleHandsCountEveryKindTamedWithoutAWound()
    {
        var f = Start(0.3, "gentle_hands", "animal_taming", "beast_master"); var (record, gift) = (f.Life.GiftRecord, f.Life.Birthright!); var came = Court(f, Beast(who: "b1"), 30.05); Assert.Equal(Courted.Tamed, came.End);
        Assert.Single(record.Different); Assert.True(gift.Points > 0); f.Release(f.Pack.All.Single()); Court(f, Beast(who: "b2"), 30.05); Assert.Single(record.Different);   // the same kind again
        var hurt = Start(0.3, "gentle_hands", "animal_taming", "beast_master"); var boar = Beast(who: "b3"); boar.Hp /= 2; Assert.Equal(Courted.Tamed, Court(hurt, boar, 30.05).End); Assert.Empty(hurt.Life.GiftRecord.Different);
        var friend = Start(0.3, "gentle_hands"); Assert.Equal(Courted.Befriended, Court(friend, Beast(), 30.05).End); Assert.Empty(friend.Life.GiftRecord.Different); Assert.True(friend.Life.Birthright!.Points > 0);
    }

    /// <summary>However often the same beast is asked, let go and asked again, it teaches once as a friend and once when it is first asked to follow.</summary>
    [Fact]
    public void TheSameBeastCantBeFarmed()
    {
        (double Xp, double Skill, double Friends, double Affinity, int Uses) Now(LiveCombat f) => (f.Life.XpEarned, f.Life.Skills["animal_taming"].Points, f.Life.Counter(LiveCounters.BeastsBefriended), f.Life.Lifetime.Values.Sum(), f.Life.Skills["animal_taming"].UsesSingle);
        var f = Tamer(); f.Life.Belongings!.Goods["boar_meat"] = 100; Assert.Equal(Courted.Tamed, Court(f, Beast(), 60.05).End); var once = Now(f); Assert.True(once.Skill > 0); Assert.Equal(1, once.Friends);
        for (var again = 0; again < 5; again++) { f.Release(f.Pack.All.Single()); if (again > 2) f.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; Assert.Equal(Courted.Tamed, Court(f, Beast(), 60.05).End); Assert.Equal(once, Now(f)); }
        var no = Start(0.99, null, "animal_taming"); no.Life.Belongings!.Goods["boar_meat"] = 100; Assert.Equal(Courted.WouldNot, Court(no, Beast()).End); once = Now(no);
        for (var day = 0; day < 5; day++) { no.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; no.Advance(0.1); Assert.Equal(Courted.WouldNot, Court(no, Beast()).End); Assert.Equal(once, Now(no)); }
    }

    /// <summary>Two friends struck in one fight cost as much as one.</summary>
    [Fact]
    public void CrueltyIsSeenOncePerFight()
    {
        var f = Tamer(); var boar = Tame(f); void Strike(Foe foe) { f.StartSwing(); f.SwingLands(foe); Wait(f, 2); } var a = Beast(who: "fa"); var b = Beast(who: "fb"); f.Pack.Befriend("fa", a.Def); f.Pack.Befriend("fb", b.Def);
        Strike(a); Strike(b); Assert.True(f.Foes.Count == 2); Assert.Equal(30, boar.Loyalty); Wait(f, 60); Assert.False(f.InFight); Strike(b); Assert.Equal(10, boar.Loyalty);
    }

    // ---- looking after them ------------------------------------------------------------------------------

    [Fact]
    public void FoodBandagesAndRevivalComeOutOfTheBag()
    {
        var f = Tamer(); var boar = Tame(f); Assert.False(f.Feed(boar)); f.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; f.Advance(0.1); var meat = Meat(f); Assert.True(f.Feed(boar)); Assert.False(f.Feed(boar)); Assert.Equal(meat - 1, Meat(f)); Assert.Equal(55, boar.Loyalty);
        Assert.Null(f.BandageFor(boar)); boar.Health = 0.4; Assert.True(f.Bandage(boar)); Assert.False(f.Bandage(boar)); f.Engage(Beast("bandit", "x")); f.Advance(0.1); Assert.Equal(0, boar.MendsFor); Wait(f, 30);
        boar.Health = 0.4; var heals = f.Life.Counter(Counters.Heals); var xp = f.Life.XpEarned; Assert.True(f.Bandage(boar)); var use = Content.Materials["bandage"].Use!; Wait(f, use.Over); Assert.Equal(0.4 + use.Health + use.Over * Config.Assumed.Pacing.RestHpRegenPerSecond, boar.Health, 2); Assert.Equal((heals, xp), (f.Life.Counter(Counters.Heals), f.Life.XpEarned));
        f.Pack.Hurt(boar, 1e9); Assert.False(f.Revive(boar)); f.Life.Belongings!.Goods["revival_potion"] = 1; Assert.True(f.Revive(boar)); Assert.Null(boar.FellAt); Assert.Equal(0.25, boar.Health, 6); Assert.False(f.Life.Belongings.Goods.ContainsKey("revival_potion"));
        Assert.True(f.Release(boar)); Assert.Empty(f.Pack.All); Assert.True(f.Pack.IsFriend("b1"));
    }

    [Fact]
    public void ARevivalPotionIsBrewedAndEveryQualityBringsBackTheSame()
    {
        var recipe = Content.Recipes["revival_potion"]; Assert.Equal([("wheelflower", 1), ("crystal", 1)], recipe.Takes); Assert.Equal((1, "rare", Crafting.Alchemy), (recipe.Count, recipe.Grade, recipe.Craft)); Assert.Equal(192, Outfit.Price(Content, Content.Materials["revival_potion"]));
        var f = Tamer(); var goods = f.Life.Belongings!.Goods; goods["wheelflower"] = goods["crystal"] = 1; Assert.Equal(WorkUse.Unknown, f.StartWork(recipe.Id)); f.Life.AddDistinct(Crafting.Learned, recipe.Learn!); Assert.Equal(WorkUse.TooHard, f.StartWork(recipe.Id));
        f.Life.Skills["alchemy"] = new SkillState { Id = "alchemy", Level = 60 }; Assert.Equal(WorkUse.Ready, f.StartWork(recipe.Id)); Wait(f, recipe.Minutes * 60 + 1); var made = Assert.Single(goods.Keys, id => Content.Materials[id].Use?.Revives > 0);
        Assert.DoesNotContain(made, f.Belt); Assert.Equal(ItemUse.NoNeed, f.Use(made)); Assert.Equal(1, goods[made]);   // it is for companions, not for a drink
        // No stall sells what goes into it. Somebody who paid the full price for both still loses by selling it, in every quality.
        var paid = recipe.Takes.Sum(t => t.Count * Outfit.Price(Content, Content.Materials[t.Id])); foreach (var quality in Spec.Items.Quality.Keys) Assert.True(Merchant.Pays(Content, Content.Materials[Crafting.Variant(Content.Materials["revival_potion"], quality)]) < paid); Assert.False(Content.Materials["revival_potion"].Sold);
        foreach (var quality in Spec.Items.Quality.Keys) Assert.Equal(0.25, Content.Materials[Crafting.Variant(Content.Materials["revival_potion"], quality)].Use!.Revives);
        var boar = Tame(f); f.Pack.Hurt(boar, 1e9); Assert.True(f.Revive(boar)); Assert.Equal(0.25, boar.Health, 6);
    }

    [Fact]
    public void SleepSmokeAndHidingWithACompanionInTheFight()
    {
        var f = Tamer(); var boar = Tame(f); var foe = Beast("bandit", "x"); var goods = f.Life.Belongings!.Goods; goods["sleep_pollen~standard"] = goods["smoke_bomb"] = goods["unseen"] = 1; void Again() { Wait(f, 31); f.Engage(foe); foe.NextAttack = 0; boar.Health = 1; }
        f.Engage(foe); f.Use("sleep_pollen~standard", _ => [foe]); Assert.True(f.Sleeps(foe)); Assert.False(f.MayBite(boar, foe)); Assert.Null(f.Bites(boar, foe)); Assert.True(f.HelplessFor(foe) > 5); foe.NextAttack = 0; Assert.Null(f.FoeStrikes(foe, true, meant: false)); Assert.Equal(0, f.Bitten(foe, boar)); Wait(f, 6.1); Assert.True(f.Bites(boar, foe) > 0);   // it lets sleepers sleep
        Again(); f.Use("smoke_bomb", _ => [foe]); Assert.True(f.Blinded(foe)); Assert.Null(f.FoeStrikes(foe, false, meant: false)); Wait(f, 4.1); Assert.NotNull(f.FoeStrikes(foe, false, meant: false));   // smoke hides both
        Again(); f.Use("unseen"); Wait(f, 1.1); Assert.True(f.Unseen); foe.NextAttack = 0; Assert.Null(f.FoeStrikes(foe, true)); Assert.NotNull(f.FoeStrikes(foe, false, meant: false)); Assert.True(f.Bitten(foe, boar) > 0); f.Bites(boar, foe); Assert.True(f.Unseen);   // only the drinker is hidden, and the companion's bite doesn't give them away
    }

    [Fact]
    public void ATonicHardensOnlyTheOneWhoDrankIt()
    {
        var f = Tamer(); var boar = Tame(f); var foe = Beast("bandit", "x"); f.Life.Belongings!.Goods["iron_skin_tonic"] = 1; double Mine() { f.Life.Hp = Full(f); foe.NextAttack = 0; return f.FoeStrikes(foe, true)!.Value.Damage; } double Its() { boar.Health = 1; return f.Bitten(foe, boar); }
        f.Engage(foe); f.Advance(0.1); var (mine, its) = (Mine(), Its()); f.Use("iron_skin_tonic"); Wait(f, 1.1); Assert.Equal("armor", f.Boost); Assert.True(Mine() < mine); Assert.Equal(its, Its(), 9);
    }

    [Fact]
    public void ABeastOfAQuestIsNobodysFriendAndACompanionsHelpCountsForTheQuest()
    {
        var f = Tamer(); var mine = Tame(f); foreach (var foe in new[] { Beast(who: "q"), Beast(who: "r") }) { if (foe.Who == "q") foe.ForQuest = "fence:boar:0"; else foe.Raids = true; Assert.Equal(FoodUse.NotThisOne, f.MayOffer(foe, 2, true)); }   // it has its own way with the turnips
        f.Life.Quests.Held.Add(new HeldQuest { Id = "fence" }); var q = f.Life.Quests.Held[0]; var boar = Beast(who: "q", hp: 1); boar.ForQuest = "fence:boar:0"; f.Engage(boar); f.Advance(0.1); Assert.True(f.Bites(mine, boar) > 0); Wait(f, 0.2); Assert.False(f.InFight);
        Assert.Equal(["beat"], q.Ways);
    }

    // ---- riding ------------------------------------------------------------------------------------------------

    [Fact]
    public void AMountTakesThreeSecondsAndAnyDamageThrowsTheRiderOff()
    {
        var f = Tamer(); Assert.Equal(MountUse.NoMount, f.Call(true)); var boar = Tame(f); Assert.Equal(MountUse.NoMount, f.Call(true)); Assert.True(f.Saddle(boar)); Assert.Equal(MountUse.NoRoom, f.Call(false));
        Assert.Equal(MountUse.Started, f.Call(true)); Wait(f, 2.8); Assert.False(f.Riding); Wait(f, 0.3); Assert.True(f.Riding); Assert.Equal(10.4, f.RideSpeed); Assert.Equal(MountUse.NotNow, f.Call(true)); var thrown = 0; f.Thrown += () => thrown++;
        var bandit = Beast("bandit", "x"); f.Engage(bandit); Wait(f, 2); Assert.True(f.Riding); f.FoeStrikes(bandit, true); Assert.False(f.Riding); Assert.Equal(1, thrown); Assert.Equal(MountUse.InFight, f.Call(true));
        Wait(f, 40); f.Call(true); f.Engage(bandit); Wait(f, 4); Assert.False(f.Riding); Wait(f, 40); f.Call(true); Wait(f, 3.2); f.Land(20); Assert.False(f.Riding); Assert.Equal(2, thrown);
        Wait(f, 40); f.Call(true); Wait(f, 3.2); f.Wade(true, false); Assert.False(f.Riding); f.Wade(false, false); boar.Loyalty = 19; Assert.Equal(MountUse.WontCarry, f.Call(true));
    }
}
