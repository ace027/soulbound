using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Attacks on townspeople, who takes the place of the dead, and patrols for a bounty (Numbers tab, "Attacks on townspeople" and "Bounty patrols").</summary>
public class AttackTests
{
    private const double Day = 40; private const string Crown = "the_crown", League = "merchant_league", Slayers = "slayers_lodge";
    private static PersonDef Who(string id) => Content.People.ById[id];
    private static AttackRules Rules => Content.Factions.Rules.Attacks;

    private sealed class Played
    {
        public readonly LifeState Life; public readonly LiveCombat Fight; public bool Seen = true, Guard; public string[] Saw = []; public int Alarms; public readonly List<string> Fell = [], Paid = [];
        public Played(string race = "human", double? standing = null, int coin = 1000)
        {
            Life = NewLife(race); Life.CurrentRegion = "sunfields"; Life.Belongings = new Belongings { Coin = coin }; if (standing is { } s) foreach (var f in Life.Standings.Values) f.Now = s; LifeEngine.GainXp(Life, 60000); Life.Hp = LifeEngine.Derive(Life).MaxHp;
            Fight = new LiveCombat(Content, Life, Content.Regions["sunfields"], new SavedLuck(1)) { Watched = () => Seen, GuardSees = _ => Guard, Witnesses = _ => Saw, WorldSeed = () => 7 }; Fight.AlarmRaised += () => Alarms++; Fight.PersonFell += (p, _) => Fell.Add(p.Id); Fight.BountyPaid += Paid.Add;
        }
        public double With(string faction) => Reputation.Of(Life, faction);
        /// <summary>Strike until it has landed so often, or they are down. Someone who gave up is only struck on when told to.</summary>
        public void Strike(Foe foe, int times = 1) { for (var n = 0; n < times && foe.Alive;) { Fight.Advance(0.2); if (Fight.StartSwing() is null) continue; var before = foe.Hp; Fight.SwingLands(foe); if (foe.Hp < before) n++; } }
        public Foe Kill(string who) { var foe = Fight.Attack(People.Now(Life, who), false)!; Strike(foe, 999); return foe; }
        public void Rest() { for (var i = 0; i < 60; i++) Fight.Advance(1); }
        public void Pass(double days) => Life.ClockMinutes += days * Day;
    }

    // ---- who can be attacked -------------------------------------------------------------------

    [Fact]
    public void ChildrenTheSacredAndTheVowStandInTheWay()
    {
        var p = new Played(); Assert.Equal(AttackUse.Never, p.Fight.MayAttack(Who("tibb_millard"), false)); Assert.Equal(AttackUse.Sacred, p.Fight.MayAttack(Who("cob_penny"), true)); Assert.Equal(AttackUse.Done, p.Fight.MayAttack(Who("cob_penny"), false));
        p.Life.VowKeeper = true; Assert.Equal(AttackUse.Vow, p.Fight.MayAttack(Who("cob_penny"), false)); Assert.Null(p.Fight.Attack(Who("cob_penny"), false)); p.Life.VowKeeper = false;
        p.Fight.BeginRaid(1, 1); Assert.Equal(AttackUse.Raid, p.Fight.MayAttack(Who("cob_penny"), false)); p.Fight.EndRaid([]); p.Fight.Attack(Who("cob_penny"), false); Assert.Equal(AttackUse.NotNow, p.Fight.MayAttack(Who("posy_millard"), false));
    }

    [Fact]
    public void TheirLevelSaysHowTheyFight()
    {
        foreach (var p in Content.People.People)
        {
            var foe = Attacks.Foe(Content, p); Assert.Equal(p.Level >= 15 ? "elite" : p.Level >= 10 ? "common" : "lesser", foe.Def.Tier); Assert.Equal((p.Id, p.Faction, p.Level, true), (foe.Person, foe.Faction, foe.Level, foe.Empty));
            Assert.Equal(Content.Config.Assumed.Combat.CreatureTiers[foe.Def.Tier].Hp * Formulas.LevelFactor(Spec.Levels, p.Level), foe.MaxHp, 6); Assert.True(foe.Def.Surrenders);
        }
        Assert.True(Attacks.FightsBack(Content, Who("jory_latch")));   // timid, but a guard of level 10
        Assert.True(Attacks.FightsBack(Content, Who("cob_penny"))); Assert.False(Attacks.FightsBack(Content, Who("posy_millard")));
    }

    /// <summary>A companion's bite counts as the player's own, so one at somebody peaceful would be the second blow that brings the guards.</summary>
    [Fact]
    public void ACompanionLeavesPeacefulPeopleAloneButNotGuards()
    {
        var p = new Played(standing: 0); p.Life.Skills["animal_taming"] = new SkillState { Id = "animal_taming", LastUsedMinute = p.Life.ClockMinutes }; for (var i = 0; p.Fight.Pack.Companions.Count == 0; i++) p.Fight.Pack.Tame($"boar {i}", Content.Creatures["dire_boar"], 1, new SavedLuck(1));
        var boar = p.Fight.Pack.Companions[0]; var cob = p.Fight.Attack(Who("cob_penny"), false)!; p.Strike(cob); p.Fight.Advance(5); var hp = cob.Hp;
        Assert.True(p.Fight.HoldsBack(cob)); Assert.Null(p.Fight.Bites(boar, cob)); Assert.Equal(hp, cob.Hp); Assert.Equal(0, p.Alarms);
        p.Strike(cob); Assert.Equal(1, p.Alarms); var maud = p.Fight.GuardTurns(Who("maud_kersey")); p.Fight.Engage(maud); p.Fight.Advance(5); Assert.False(p.Fight.HoldsBack(maud)); Assert.True(p.Fight.Bites(boar, maud) > 0); Assert.True(maud.Hp < maud.MaxHp);
    }

    // ---- what a blow costs ---------------------------------------------------------------------

    [Fact]
    public void TheFirstSeenBlowIsAWrongWithAFine()
    {
        var p = new Played { Guard = true }; var crown = p.With(Crown); var foe = p.Fight.Attack(Who("cob_penny"), false)!; Assert.Equal(crown, p.With(Crown)); Assert.Empty(p.Life.Wrongs); p.Strike(foe);
        Assert.Equal(crown - 5, p.With(Crown)); Assert.Equal(-10, People.Regard(p.Life, Who("cob_penny"))); var w = Assert.Single(p.Life.Wrongs); Assert.Equal(("struck", true), (w.Kind, w.Caught)); Assert.Equal((50, 100), (p.Fight.Fine, Amends.Price(Content, w))); Assert.Equal(0, p.Alarms);
        Assert.True(p.Fight.PayFine()); p.Fight.StandDown(); p.Rest(); Assert.False(p.Fight.InFight); Assert.Equal(950, p.Life.Belongings!.Coin); Assert.Equal(crown - 2.5, p.With(Crown)); Assert.True(Reputation.TownOpen(p.Life));
        p.Pass(1); Assert.Equal(AmendUse.Done, p.Fight.PayFor(w)); Assert.Equal((850, crown - 2.5, 0), (p.Life.Belongings.Coin, p.With(Crown), People.Regard(p.Life, Who("cob_penny"))));   // nothing comes back twice
    }

    [Fact]
    public void TheSecondBlowBringsTheGuardsAndShutsTheGate()
    {
        var p = new Played { Guard = true }; var crown = p.With(Crown); var foe = p.Fight.Attack(Who("wenna_straik"), false)!; p.Strike(foe, 2); Assert.Equal((1, true, 0), (p.Alarms, p.Fight.Alarmed, p.Fight.Fine)); Assert.Equal(crown - 5, p.With(Crown)); Assert.False(Reputation.TownOpen(p.Life));
        p.Strike(foe, 2); Assert.Equal(1, p.Alarms); p.Pass(0.5); p.Fight.CalmDown(); Assert.False(p.Fight.Alarmed); p.Pass(0.9); Assert.False(Reputation.TownOpen(p.Life)); p.Pass(0.2); Assert.True(Reputation.TownOpen(p.Life));
    }

    [Fact]
    public void BleedingIsNoSecondBlow()
    {
        var p = new Played(); var foe = p.Fight.Attack(Who("wenna_straik"), false)!; p.Strike(foe); p.Fight.Inflict(foe, "bleed", 1); for (var i = 0; i < 6; i++) p.Fight.Advance(1); Assert.True(foe.Alive); Assert.Equal(0, p.Alarms);
    }

    [Fact]
    public void WhoeverLivesTellsOfABlowNobodySaw()
    {
        var p = new Played { Seen = false }; var crown = p.With(Crown); var foe = p.Fight.Attack(Who("wenna_straik"), false)!; p.Strike(foe, 3); Assert.Equal((crown, 0), (p.With(Crown), p.Alarms)); p.Rest(); Assert.Equal(crown - 5, p.With(Crown)); Assert.Equal(-5, Assert.Single(p.Life.Wrongs).Cost[0].By);
        foe = p.Fight.Attack(Who("posy_millard"), false)!; p.Strike(foe); p.Fight.TellsAGuard(foe); Assert.Equal((crown - 10, 50), (p.With(Crown), p.Fight.Fine)); p.Rest(); Assert.Equal(crown - 10, p.With(Crown)); Assert.False(p.Fight.InFight);
    }

    [Fact]
    public void AGuardHearsOfItAlsoWhenTheFightIsLongOver()
    {
        var p = new Played { Seen = false }; var foe = p.Fight.Attack(Who("posy_millard"), false)!; Assert.False(p.Fight.TellsAGuard(foe)); p.Rest();   // no blow had landed
        foe = p.Fight.Attack(Who("posy_millard"), false)!; p.Strike(foe); p.Rest(); Assert.Equal((false, 0), (p.Fight.InFight, p.Fight.Fine)); Assert.True(p.Fight.TellsAGuard(foe)); Assert.Equal(50, p.Fight.Fine); Assert.True(p.Fight.PayFine()); Assert.False(p.Fight.TellsAGuard(foe));
        var both = new Played(); foe = both.Fight.Attack(Who("posy_millard"), false)!; both.Strike(foe); both.Fight.Leaves(foe); both.Rest(); Assert.True(foe.Spared); Assert.False(both.Fight.InFight); Assert.Equal(0, both.Life.Mercy);
    }

    // ---- what a death costs --------------------------------------------------------------------

    [Fact]
    public void AMurderSeenCostsTheFactionTheSoulAndTheFamily()
    {
        var p = new Played(standing: 0) { Saw = ["jory_latch"] }; p.Kill("bertram_oake"); Assert.Equal(["bertram_oake"], p.Fell); Assert.Equal(-25, p.With(Crown)); Assert.Equal(5, p.Life.Cruelty); Assert.True(p.Alarms > 0); Assert.False(Losses.Lives(p.Life, "bertram_oake")); Assert.Empty(p.Life.Wrongs);
        p.Pass(1); Assert.Equal(-30, People.Regard(p.Life, Who("cob_penny")));
        var guard = new Played(standing: 0); guard.Kill("ansel_tuck"); Assert.Equal((-15, 5), (guard.With(Crown), guard.Life.Cruelty));   // −5 for the blow and −10 for a guard
        var alone = new Played(standing: 0) { Seen = false }; alone.Kill("bertram_oake"); alone.Rest(); alone.Pass(9); Assert.Equal((0, 5, 0), (alone.With(Crown), alone.Life.Cruelty, alone.Alarms)); Assert.Equal(0, People.Regard(alone.Life, Who("cob_penny")));   // nobody ever knows
    }

    [Fact]
    public void AGuardWhoComesForThePlayerIsNoPeacefulVictim()
    {
        var p = new Played(standing: 0); var foe = p.Fight.GuardTurns(Who("maud_kersey")); p.Fight.Engage(foe); p.Strike(foe, 999); Assert.False(foe.Alive); Assert.Equal(0, p.Life.Cruelty); Assert.Equal(-15, p.With(Crown)); p.Rest();
        var worst = new Played(standing: -50); for (var i = 0; i < 3; i++) { foe = worst.Fight.GuardTurns(Who(Content.Quests.Rules.Raids.Guards[i + 1])); worst.Fight.Engage(foe); worst.Strike(foe, 999); worst.Rest(); worst.Life.Hp = LifeEngine.Derive(worst.Life).MaxHp; } Assert.Equal(-59, worst.With(Crown));   // striking back alone makes nobody Hunted
    }

    [Fact]
    public void TownspeopleTeachNothing()
    {
        var p = new Played(); var xp = p.Life.XpEarned; var skills = p.Life.Skills.Values.Sum(s => s.Points); string[] deeds = [Counters.Kills, Counters.FormKills, Counters.EliteKills, Counters.DuelsWon, Counters.FightsWon, Counters.MeleeFightsWon, Counters.Spares, LiveCounters.HeavyHits]; double Deeds() => deeds.Sum(p.Life.Counter); var before = Deeds(); var titles = p.Life.TitlesEarned.Count;
        foreach (var id in (string[])["bertram_oake", "crown_leader", "maud_kersey"]) { var foe = p.Kill(id); Assert.False(foe.Alive); p.Rest(); p.Fight.CalmDown(); }
        var let = p.Fight.Attack(Who("florian_dell"), false)!; while (!p.Fight.Surrendered(let)) p.Strike(let); Assert.Equal(0, p.Fight.Spare(let)); p.Rest();   // whoever attacks somebody and lets them go gets no thanks for it
        Assert.Equal((xp, skills, before, titles), (p.Life.XpEarned, p.Life.Skills.Values.Sum(s => s.Points), Deeds(), p.Life.TitlesEarned.Count)); Assert.Equal((0, 15), (p.Life.Mercy, p.Life.Cruelty)); Assert.Equal(1000, p.Life.Belongings!.Coin); Assert.Equal(0, p.Life.DistinctCount("species"));
    }

    [Fact]
    public void AFightWithBothCountsOnlyTheFoe()
    {
        var p = new Played(); var foe = p.Fight.Attack(Who("bertram_oake"), false)!; var boar = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); p.Fight.Engage(boar); p.Strike(foe, 999); p.Strike(boar, 999); p.Rest(); Assert.Equal(1, p.Life.Counter(Counters.Kills)); Assert.Equal(1, p.Life.DistinctCount("species")); Assert.True(p.Life.XpEarned > 0);
    }

    [Fact]
    public void TheKillerHearsTheLastWordsButTheyAreNoDeed()
    {
        var p = new Played(); Assert.Null(Losses.Unheard(p.Life, "posy_millard")); p.Kill("posy_millard"); Assert.Equal("posy_millard", Losses.Unheard(p.Life, "posy_millard")); p.Rest(); p.Fight.CalmDown(); p.Fight.HearLastWords(Who("posy_millard")); Assert.Null(Losses.Unheard(p.Life, "posy_millard")); p.Fight.HearLastWords(Who("posy_millard")); Assert.Equal("posy_millard", p.Fight.CarriesWordsFor(Who("tibb_millard"))); Assert.True(p.Fight.TellLastWords(Who("tibb_millard"), "posy_millard")); Assert.Equal(0, p.Life.Counter(Counters.LastWordsTold));
    }

    // ---- who comes after -----------------------------------------------------------------------

    [Fact]
    public void ANewcomerTakesThePostAfterThreeDays()
    {
        var p = new Played(standing: 30); p.Fight.Chat(Who("corwin_ashby")); p.Fight.Dies(Who("corwin_ashby"), true, ["jory_latch"]); Assert.Same(Who("corwin_ashby"), People.Now(p.Life, "corwin_ashby")); p.Pass(2.9); Assert.False(Losses.Lives(p.Life, "corwin_ashby")); p.Pass(0.2); Assert.True(Losses.Lives(p.Life, "corwin_ashby"));
        var now = People.Now(p.Life, "corwin_ashby"); Assert.Same(now, People.Now(p.Life, "corwin_ashby")); Assert.Equal(("teacher", 1), (now.Role, now.Came)); Assert.Empty(now.Close); Assert.Equal(["parry"], now.Teaches); Assert.Equal(3, now.Traits.Length); Assert.NotEqual(People.Name(Content, Who("corwin_ashby"), 7), People.Name(Content, now, 7));
        Assert.False(p.Life.People.ContainsKey("corwin_ashby")); Assert.InRange(People.Regard(p.Life, now), -2, 0); Assert.NotEmpty(People.Words(Content, now, "hello")); Assert.Equal(-30, People.Regard(p.Life, Who("tamsin_rook")));   // the friend of the dead doesn't forget
        Assert.True(Losses.Hears(p.Life, Who("tamsin_rook"), "corwin_ashby")); Assert.Equal(LessonUse.Done, p.Fight.MayLearn(now, "parry"));
        p.Fight.Dies(now, true, []); Assert.False(Losses.Lives(p.Life, "corwin_ashby")); Assert.Same(now, People.Was(p.Life, "corwin_ashby~1")); Assert.Same(now, People.Now(p.Life, "corwin_ashby")); Assert.True(Losses.Hears(p.Life, Who("edmund_loam"), "corwin_ashby~1")); p.Pass(3.1);
        var third = People.Now(p.Life, "corwin_ashby"); Assert.Equal(2, third.Came); Assert.NotEqual(People.Name(Content, now, 7), People.Name(Content, third, 7));
    }

    [Fact]
    public void ThoseATownCantDoWithoutAreFollowedTheNextMorning()
    {
        foreach (var id in (string[])["dorrit_hobb", "marrable_quince", "nan_sedge"]) { var p = new Played(); p.Fight.UntilMorning = () => 13; p.Fight.Dies(Who(id), true, []); p.Pass(12 / Day); Assert.False(Losses.Lives(p.Life, id)); p.Pass(2 / Day); Assert.True(Losses.Lives(p.Life, id)); }
        var other = new Played(); other.Fight.UntilMorning = () => 13; other.Fight.Dies(Who("cob_penny"), true, []); other.Pass(1); Assert.False(Losses.Lives(other.Life, "cob_penny"));
    }

    [Fact]
    public void ARulerIsFollowedByOneOfTheOthers()
    {
        var p = new Played(); var names = new List<string> { People.Name(Content, Who("crown_leader"), 7) }; for (var i = 0; i < 2; i++) { p.Fight.Dies(People.Now(p.Life, "crown_leader"), true, []); p.Pass(3); names.Add(People.Name(Content, People.Now(p.Life, "crown_leader"), 7)); }
        Assert.Equal(3, names.Distinct().Count()); Assert.Equal(Content.Text("person", "crown_leader", "hello"), People.Words(Content, People.Now(p.Life, "crown_leader"), "hello"));
    }

    [Fact]
    public void SmallJobsGoOnAndWrittenQuestsDoNot()
    {
        var p = new Played(standing: 30); var small = Content.Quests.Quests.First(q => q.Small && q.Giver == "florian_dell"); var large = Content.Quests.Quests.First(q => !q.Small && q.Giver != "crown_leader"); foreach (var id in (string[])["florian_dell", large.Giver]) p.Fight.Dies(Who(id), true, []);
        Assert.False(Losses.CanBeDone(p.Life, small)); p.Pass(3); Assert.True(Losses.CanBeDone(p.Life, small)); Assert.False(Losses.CanBeDone(p.Life, large)); p.Pass(30); Assert.False(Losses.CanBeDone(p.Life, large));
    }

    [Fact]
    public void EveryNewcomerHasANameAndAVoice()
    {
        var r = Content.People.Rules.Newcomers; Assert.Equal(8, r.Voices.Length); Assert.Equal(400, r.All); var names = new HashSet<string>(); var voices = new HashSet<string>(); var p = new Played();
        for (var i = 0; i < 60; i++) { p.Fight.Dies(People.Now(p.Life, "cob_penny"), false, []); p.Pass(3); var now = People.Now(p.Life, "cob_penny"); Assert.True(names.Add(People.Name(Content, now, 7))); voices.Add(People.Words(Content, now, "hello")); }
        Assert.Equal(8, voices.Count);
    }

    [Fact]
    public void ARaidGoesOnWithoutADeadGuard()
    {
        var p = new Played(); p.Fight.Dies(Who("jory_latch"), true, []); var raid = p.Fight.BeginRaid(1, 1); Assert.Equal([1, -1, 1, 1], raid.Guards); var foe = Combat.MakeFoe(Content, Content.Creatures["goblin_raider"], 1); foe.Raids = true;
        Assert.Equal(0, p.Fight.GuardStrikes(1, foe)); Assert.Equal(0, p.Fight.StrikesGuard(foe, 1)); Assert.Equal(QuestUse.NotHere, p.Fight.DressWounds(1)); p.Fight.Engage(foe); p.Strike(foe, 999); Assert.Equal(4, p.Fight.RaidShare([foe]), 6);
    }

    // ---- patrols -------------------------------------------------------------------------------

    private static Played Hunted(double at, string who = Crown) { var p = new Played(standing: 0); p.Life.Standings[who].Now = at; p.Pass(6); return p; }

    [Fact]
    public void TheBountySaysHowManyCome()
    {
        foreach (var (at, soldiers, led) in new[] { (-60.0, 2, false), (-69, 2, false), (-70, 3, false), (-80, 4, false), (-89.5, 4, false), (-90, 3, true), (-100, 3, true) }) { var patrol = Patrols.Of(Hunted(at).Life, Crown, 9); Assert.Equal((soldiers, led), (patrol.Soldiers, patrol.Led)); }
    }

    [Fact]
    public void OnePatrolADayFromWhoeverThinksWorst()
    {
        var p = Hunted(-65); p.Life.Standings[Slayers].Now = -75; p.Life.Standings["bone_court"].Now = -100; Assert.Equal(Slayers, Patrols.Hunter(p.Life)); var hour = Patrols.Hour(Content, 3, 9); Assert.InRange(hour, 8, 20); Assert.False(Patrols.Due(p.Life, 3, 9, hour - 0.1));
        Assert.Equal((Slayers, 3), (p.Fight.BeginPatrol(3, 9, hour)!.Faction, p.Life.Patrol!.Soldiers)); p.Fight.EndPatrol(); Assert.Null(p.Fight.BeginPatrol(3, 9, 23)); Assert.NotNull(p.Fight.BeginPatrol(3, 10, 23)); Assert.True(Enumerable.Range(0, 50).Select(d => Patrols.Hour(Content, 3, d)).Distinct().Count() > 45);
    }

    [Fact]
    public void TheYoungTheVowAndARaidKeepThemAway()
    {
        var p = Hunted(-80); p.Life.ClockMinutes = p.Life.BornClockMinutes + 4.9 * Day; Assert.False(Patrols.Due(p.Life, 3, 9, 23)); p.Pass(0.2); Assert.True(Patrols.Due(p.Life, 3, 9, 23)); p.Life.VowKeeper = true; Assert.False(Patrols.Due(p.Life, 3, 9, 23)); p.Life.VowKeeper = false;
        p.Fight.BeginRaid(1, 1); Assert.Null(p.Fight.BeginPatrol(3, 9, 23)); p.Fight.EndRaid([]); p.Life.Standings[Crown].Now = -59; Assert.Null(p.Fight.BeginPatrol(3, 9, 23));
    }

    /// <summary>Otherwise a murderer could swear peace at a shrine and be safe.</summary>
    [Fact]
    public void AVowTakenWhileHuntedSheltersNobodyUntilTheHuntIsOver()
    {
        var p = Hunted(-80); p.Fight.TakeVow(); Assert.True(p.Life.VowKeeper); Assert.False(Patrols.Sheltered(p.Life)); Assert.True(Patrols.Due(p.Life, 3, 9, 23)); p.Fight.Advance(1); Assert.False(Patrols.Sheltered(p.Life));
        p.Life.Standings[Crown].Now = -59; p.Fight.Advance(1); Assert.True(Patrols.Sheltered(p.Life)); p.Life.Standings[Crown].Now = -80; p.Fight.Advance(1); Assert.True(Patrols.Sheltered(p.Life)); Assert.False(Patrols.Due(p.Life, 3, 9, 23));
        var chased = new Played(standing: 0); chased.Fight.RaiseAlarm(); chased.Fight.TakeVow(); chased.Fight.Advance(1); Assert.False(Patrols.Sheltered(chased.Life)); chased.Fight.CalmDown(); chased.Fight.Advance(1); Assert.True(Patrols.Sheltered(chased.Life));
        var calm = new Played(standing: 0); calm.Fight.TakeVow(); Assert.True(Patrols.Sheltered(calm.Life));
    }

    private static Foe Soldier(Played p, string id = "bounty_soldier") { var foe = Combat.MakeFoe(Content, Content.Creatures[id], 1); LiveCombat.Hunts(foe, p.Life.Patrol!); return foe; }

    [Fact]
    public void BeatingAPatrolCostsNothingMoreAndPays()
    {
        var p = Hunted(-75); p.Fight.BeginPatrol(3, 9, 23); var temple = p.With("temple_of_the_dawn"); for (var i = 0; i < 3; i++) { var foe = Soldier(p); Assert.Equal(Crown, foe.Faction); p.Strike(foe, 999); p.Rest(); p.Life.Hp = LifeEngine.Derive(p.Life).MaxHp; } Assert.Equal((-75, temple, Spec.Karma.SurrenderedKill), (p.With(Crown), p.With("temple_of_the_dawn"), p.Life.Cruelty)); Assert.Equal(3, p.Life.Counter(Counters.Kills)); Assert.True(p.Life.Belongings!.Coin > 1000);
        var near = Hunted(-60); near.Life.Standings[Crown].Now = -58; near.Life.Patrol = new Patrol { Faction = Crown, Day = 1, Soldiers = 2 }; near.Strike(Soldier(near), 999); Assert.Equal(-59, near.With(Crown));   // it never makes anybody Hunted again by itself
    }

    [Fact]
    public void FallingToThemPaysTheBounty()
    {
        var p = Hunted(-85); p.Fight.BeginPatrol(3, 9, 23); var foe = Soldier(p); p.Life.Hp = 1; p.Fight.Engage(foe); while (!p.Fight.Fallen) { p.Fight.Advance(0.5); p.Fight.FoeStrikes(foe, true); } Assert.Equal(-59, p.With(Crown)); Assert.Equal([Crown], p.Paid); p.Fight.Advance(1); Assert.True(p.Fight.Revive()); Assert.Equal(-59, p.With(Crown)); Assert.Equal(0, Reputation.Bounty(p.Life, Crown));
        var other = Hunted(-85); other.Fight.BeginPatrol(3, 9, 23); foe = Combat.MakeFoe(Content, Content.Creatures["bandit"], 1); other.Life.Hp = 1; other.Fight.Engage(foe); while (!other.Fight.Fallen) { other.Fight.Advance(0.5); other.Fight.FoeStrikes(foe, true); } Assert.Equal(-85, other.With(Crown)); Assert.Empty(other.Paid);   // a bandit collects nothing
    }

    [Fact]
    public void TheHuntedMayDoOneSmallJobADayOutsideTheGate()
    {
        var p = Hunted(-80); var outside = Content.Quests.Quests.Where(q => q.Small && Quests.Outside(Content, q) && Quests.Giver(Content, q).Faction == Crown).ToList(); Assert.True(outside.Count >= 2); p.Life.Quests.Board.AddRange(outside.Select(q => q.Id).Append("reports"));
        Assert.Equal(QuestUse.Done, p.Fight.Take(outside[0], false)); Assert.Equal(QuestUse.OneADay, Quests.MayTake(p.Life, outside[1])); Assert.Equal(QuestUse.Standing, Quests.MayTake(p.Life, Content.Quests.ById["reports"])); p.Pass(1); Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, outside[1])); Assert.False(Merchant.Serves(p.Life, outside: true));
    }

    [Fact]
    public void AFightWithPeopleGoesOnAfterSaving()
    {
        var p = new Played(); var foe = p.Fight.Attack(Who("wenna_straik"), false)!; p.Strike(foe, 2); Assert.True(p.Fight.Alarmed); p.Fight.HearLastWords(Who("cob_penny"));
        var bytes = Keeper.Save(Content, SavedGame.PlayFormat, p.Fight.Keep); var again = new LiveCombat(Content, p.Life, Content.Regions["sunfields"], new SavedLuck(1)); Keeper.Load(Content, bytes, SavedGame.PlayFormat, again.Keep); Assert.True(again.Alarmed); var kept = Assert.Single(again.Foes); Assert.Equal((foe.Person, foe.Side, foe.Hp), (kept.Person, kept.Side, kept.Hp));
    }
}
