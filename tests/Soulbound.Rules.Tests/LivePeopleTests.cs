using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The skills for people in a played life: trade, requests, lies, threats, friends, fear and words in a fight, with the deeds that earn them.</summary>
public class LivePeopleTests
{
    private static PeopleAssumed Rules => Config.Assumed.People;
    private static LiveCombat Start(params string[] skills) => Seeded(1, skills);
    private static LiveCombat Seeded(int seed, params string[] skills)
    {
        var life = NewLife(); life.Belongings = new() { Coin = 100_000 }; life.CurrentRegion = "sunfields"; foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed), new SavedLuck((ulong)seed)) { Outside = new Surroundings("sunfields", 1) };
    }
    private static LiveCombat Grown(int seed, string from, string to) { var f = Seeded(seed, to); f.Life.Growth.UsedUp[from] = new(10, to); return f; }
    private static double Count(LiveCombat f, string deed) => f.Life.Counters.GetValueOrDefault(deed);
    private static bool Has(LiveCombat f, string skill) => f.Life.Skills.ContainsKey(skill);
    private static double Points(LiveCombat f, string skill) => f.Life.Skills[skill].Points;
    private static double Lesson => Config.Spec.Mastery.PassivePerDay;
    private static void NextDay(LiveCombat f) { f.Life.PlayMinutes += Config.Spec.Time.InGameDayRealMinutes; f.Life.ClockMinutes += Config.Spec.Time.InGameDayRealMinutes; }
    private static void Wait(LiveCombat f, double seconds) { for (var end = f.Time + seconds; f.Time < end - 1e-9;) f.Advance(Math.Min(0.1, end - f.Time)); }
    private static void WaitForPeace(LiveCombat f) { for (var i = 0; i < 600 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }
    private static PersonDef Who(string id) => Content.People.ById[id];
    private static MannerDef By(string id) => Content.People.Manners.Single(m => m.Id == id);
    private static RequestDef For(string id) => Content.People.Requests.Single(r => r.Id == id);
    private static Foe Someone(string tier = "lesser", int level = 1, bool talks = false) => new() { Def = Content.Creatures.Values.First(x => x.Tier == tier && !x.IsBoss && (!talks || x.Surrenders)), Level = level, Lf = 1, Hp = 100, MaxHp = 100 };
    private static Foe Bandit(string tier = "common") => Someone(tier, talks: true);

    // ---- trade ---------------------------------------------------------------------------------------

    /// <summary>What the stall sells for at least so much, and what is cheaper.</summary>
    private static List<MaterialDef> Sold(LiveCombat f, bool worth = true) => [.. Content.Materials.Values.Where(m => m.Sold && Merchant.Asks(f.Life, m) >= Rules.TradeCoin == worth)];
    private static void Buy(LiveCombat f, MaterialDef m) { Assert.Equal(ItemUse.Done, f.Buy(m)); f.Life.Belongings!.Goods.Clear(); f.Life.Belongings.Coin = 100_000; }

    [Fact]
    public void ThirtyTradesEarnHaggleEachKindOnceAndTenADay()
    {
        var f = Start(); var dear = Sold(f); Buy(f, dear[0]); Buy(f, dear[0]); Assert.Equal(1, Count(f, LiveCounters.TradesMade)); foreach (var m in Sold(f, worth: false).Take(5)) Buy(f, m); Assert.Equal(1, Count(f, LiveCounters.TradesMade));
        void Day() { foreach (var m in dear) Buy(f, m); foreach (var g in Merchant.Gear(Content).Take(12)) { Assert.Equal(ItemUse.Done, f.Buy(g)); f.Life.Belongings!.Bag.Clear(); } }
        Day(); Assert.Equal(Rules.TradesPerDay, Count(f, LiveCounters.TradesMade)); NextDay(f); Day(); Assert.False(Has(f, "haggle")); NextDay(f); Day(); Assert.Equal(30, Count(f, LiveCounters.TradesMade)); Assert.True(Has(f, "haggle"));
    }

    [Fact]
    public void SellingAndMendingAreTradesToo()
    {
        var f = Start(); var own = f.Life.Belongings!; var iron = Content.Materials["iron"]; own.Goods["iron"] = 99; Assert.Equal(ItemUse.Done, f.Sell("iron", 50)); Assert.Equal(1, Count(f, LiveCounters.TradesMade));
        var g = Merchant.Gear(Content).MaxBy(x => Merchant.Asks(f.Life, x))!; own.Bag.Add(g); g.Condition = 0.1; Assert.Equal(ItemUse.Done, f.Repair(g)); Assert.Equal(2, Count(f, LiveCounters.TradesMade));
    }

    [Fact]
    public void WhoeverHagglesPaysLessAndLearnsByPayingLess()
    {
        var (plain, haggler, prince) = (Start(), Start("haggle"), Grown(1, "haggle", "merchant_prince")); var dear = Sold(plain).MaxBy(m => Merchant.Asks(plain.Life, m))!; var full = Merchant.Asks(plain.Life, dear);
        Assert.InRange(Merchant.Asks(haggler.Life, dear), full * 0.95 - 1, full * 0.95 + 1); Assert.InRange(Merchant.Asks(prince.Life, dear), full * 0.9 - 1, full * 0.9 + 1); Assert.True(Merchant.Asks(prince.Life, dear) < Merchant.Asks(haggler.Life, dear)); Assert.Equal(full, Merchant.Asks(prince.Life, dear, haggled: false)); Assert.True(Merchant.Asks(prince.Life, dear) > Merchant.Pays(Content, dear));
        haggler.Life.Belongings!.Goods["iron"] = 99; haggler.Sell("iron", 50); Assert.Equal(0, Points(haggler, "haggle")); Buy(haggler, dear); Buy(haggler, dear); Assert.Equal(Lesson, Points(haggler, "haggle"), 6); NextDay(haggler); Buy(haggler, dear); Assert.Equal(2 * Lesson, Points(haggler, "haggle"), 6);
    }

    // ---- requests ------------------------------------------------------------------------------------

    /// <summary>Everybody of the town is asked for news, day after day, until so many deeds are done. Whoever has told is let forget it.</summary>
    private static int Ask(LiveCombat f, string manner, string deed, int until)
    {
        for (var day = 0; day < 60; day++) { var before = Count(f, deed); foreach (var p in Content.People.People) { f.Life.People.Remove(p.Id); f.Ask(p, For("news"), By(manner)); if (Count(f, deed) >= until) return day; } Assert.InRange(Count(f, deed) - before, 0, Rules.WonPerDay); NextDay(f); }
        throw new InvalidOperationException("never");
    }

    [Theory]
    [InlineData("plain", LiveCounters.RequestsWon, 15, "persuasion")]
    [InlineData("threaten", LiveCounters.PeopleThreatened, 15, "intimidation")]
    [InlineData("lie", LiveCounters.LiesThatWorked, 10, "deception")]
    public void WhatWorkedEarnsTheSkillFiveADay(string manner, string deed, int times, string skill)
    {
        var f = Start(); Ask(f, manner, deed, times - 1); Assert.False(Has(f, skill)); NextDay(f); Ask(f, manner, deed, times); Assert.True(Has(f, skill));
        foreach (var other in new[] { LiveCounters.RequestsWon, LiveCounters.PeopleThreatened, LiveCounters.LiesThatWorked }) if (other != deed) Assert.Equal(0, Count(f, other));
    }

    [Fact]
    public void TheSamePersonIsThreatenedOnceADay()
    {
        var f = Start(); f.Life.LifeLevel = 60; var jory = Who("jory_latch"); void Threaten() { for (var i = 0; i < 40; i++) { f.Life.People.Remove(jory.Id); f.Ask(jory, For(i % 2 == 0 ? "news" : "self"), By("threaten")); } }
        Threaten(); Assert.Equal(1, Count(f, LiveCounters.PeopleThreatened)); NextDay(f); Threaten(); Assert.Equal(2, Count(f, LiveCounters.PeopleThreatened));
    }

    [Fact]
    public void EachSkillHelpsItsOwnWayOfAskingAndLearnsByIt()
    {
        var posy = Who("posy_millard"); int Of(LiveCombat f, string manner) => f.Chance(posy, For("news"), By(manner));
        Assert.Equal((60, 40), (Of(Start("persuasion"), "plain"), Of(Start("persuasion"), "lie"))); Assert.Equal((50, 50), (Of(Start("deception"), "plain"), Of(Start("deception"), "lie"))); Assert.Equal(70, Of(Grown(1, "persuasion", "silver_tongue"), "plain"));
        var f = Start("persuasion", "deception", "intimidation"); Ask(f, "plain", LiveCounters.RequestsWon, 1); Assert.Equal((Lesson, 0, 0), (Points(f, "persuasion"), Points(f, "deception"), Points(f, "intimidation"))); Ask(f, "lie", LiveCounters.LiesThatWorked, 1); Assert.Equal((Lesson, Lesson, 0), (Points(f, "persuasion"), Points(f, "deception"), Points(f, "intimidation")));
    }

    /// <summary>Somebody whose first try fails.</summary>
    private static LiveCombat Refused(string manner, params string[] skills) => Enumerable.Range(0, 200).Select(s => Seeded(s, skills)).First(f => !f.Ask(Who("posy_millard"), For("news"), By(manner)).Works);

    [Fact]
    public void AfterANoItCanBePutAnotherWayOnce()
    {
        var posy = Who("posy_millard"); var news = For("news"); Assert.Equal(TalkUse.AskedToday, Refused("plain").MayAsk(posy, news)); Assert.Equal(TalkUse.AskedToday, Refused("lie", "persuasion").MayAsk(posy, news));
        var f = Refused("plain", "persuasion"); Assert.Equal(TalkUse.Done, f.MayAsk(posy, news)); Assert.True(f.Asked(posy, news)); foreach (var no in new[] { "plain", "lie", "threaten" }) Assert.Equal(TalkUse.AskedToday, f.Ask(posy, news, By(no)).Use);
        var again = f.Ask(posy, news, By("warm")); Assert.Equal(TalkUse.Done, again.Use); if (!again.Works) Assert.Equal(TalkUse.AskedToday, f.MayAsk(posy, news));
        f = Refused("plain", "persuasion"); NextDay(f); Assert.Equal(TalkUse.Done, f.MayAsk(posy, news, By("plain"))); Assert.False(f.Asked(posy, news));   // a new day, a new first try
        for (var seed = 0; seed < 60; seed++) { f = Seeded(seed, "persuasion"); if (f.Ask(posy, news, By("plain")).Works || f.Ask(posy, news, By("warm")).Works) continue; Assert.Equal(TalkUse.AskedToday, f.MayAsk(posy, news)); return; } Assert.Fail("nobody was refused twice");
    }

    // ---- friends -------------------------------------------------------------------------------------

    [Fact]
    public void TenFriendsEarnCharmEachOnceInALife()
    {
        var f = Start(); f.Life.Played = true; var folk = Content.People.People.Take(10).ToList(); People.Remember(f.Life, folk[0], "quest"); Assert.Equal(1, Count(f, LiveCounters.PeopleBefriended)); People.Remember(f.Life, folk[0], "saved"); Assert.Equal(1, Count(f, LiveCounters.PeopleBefriended));
        People.Remember(f.Life, folk[0], "threat"); People.Remember(f.Life, folk[0], "threat"); People.Remember(f.Life, folk[0], "saved"); Assert.Equal(1, Count(f, LiveCounters.PeopleBefriended));
        foreach (var p in folk.Skip(1)) { Assert.False(Has(f, "charm")); People.Remember(f.Life, p, "saved"); for (var i = 0; i < 3; i++) f.Chat(p); } Assert.Equal(10, Count(f, LiveCounters.PeopleBefriended)); Assert.True(Has(f, "charm"));
        var bot = NewLife(); People.Remember(bot, folk[0], "quest"); Assert.Equal(0, bot.Counters.GetValueOrDefault(LiveCounters.PeopleBefriended));   // the simulator counts it by its own rule
    }

    [Fact]
    public void CharmMakesTheGoodCountMoreAndTheBadNoLess()
    {
        var (plain, charmer) = (Start(), Start("charm")); foreach (var f in new[] { plain, charmer }) { People.Remember(f.Life, Who("posy_millard"), "saved"); People.Remember(f.Life, Who("aldous_finch"), "threat"); }
        Assert.Equal((10, 12), (People.Regard(plain.Life, Who("posy_millard")), People.Regard(charmer.Life, Who("posy_millard")))); Assert.Equal(People.Regard(plain.Life, Who("aldous_finch")), People.Regard(charmer.Life, Who("aldous_finch")));
        for (var i = 0; i < 3; i++) charmer.Chat(Who("cob_penny")); Assert.Equal(Lesson, Points(charmer, "charm"), 6);
    }

    // ---- fear ----------------------------------------------------------------------------------------

    private static bool Runs(Foe foe) => foe.Ailing?.Has("fear") == true;

    [Fact]
    public void AShoutFrightensTheLesserOnesOnceEachAndCostsWill()
    {
        var f = Start("intimidation"); f.Life.LifeLevel = 5; f.FillWill(); Assert.True(f.IsShout("intimidation")); Assert.Equal(8, f.ReachOf("intimidation")); Foe small = Someone(level: 5), strong = Someone(level: 6), common = Someone("common", 1); f.Engage(small);
        Assert.Equal(SkillUse.Started, f.StartSkill("intimidation", [small, strong, common])); Assert.Equal((true, false, false), (Runs(small), Runs(strong), Runs(common))); Assert.Equal(f.MaxWill - f.WillCost("intimidation"), f.Will, 6); Assert.Equal(8, Math.Ceiling(f.WillCost("intimidation")));
        Assert.Equal(Lesson, Points(f, "intimidation"), 6); Wait(f, 3); Assert.False(Runs(small)); f.FillWill(); f.StartSkill("intimidation", [small]); Assert.False(Runs(small));
        WaitForPeace(f); f.FillWill(); f.Engage(small); Assert.Equal(SkillUse.Started, f.StartSkill("intimidation", [small])); Assert.True(Runs(small));   // a new fight
    }

    [Fact]
    public void WhatTheShoutGrewIntoStillShouts()
    {
        var f = Grown(1, "intimidation", "dread_aura"); f.FillWill(); Assert.True(f.IsShout("dread_aura")); var foe = Someone(); Assert.Equal(SkillUse.Started, f.StartSkill("dread_aura", [foe])); Assert.True(Runs(foe)); Assert.False(Start("persuasion").IsShout("persuasion"));
    }

    [Fact]
    public void DreadMakesTheWeakRunOnceInAFight()
    {
        var f = Grown(1, "intimidation", "dread_aura"); f.Life.LifeLevel = 5; var foe = Someone("common", 5); Assert.False(f.ComesNear(foe, 5.1, true)); Assert.False(f.ComesNear(foe, 4, false)); Assert.True(f.ComesNear(foe, 4, true)); Assert.True(Runs(foe)); Assert.Equal(Lesson, Points(f, "dread_aura"), 6);
        Wait(f, 2); Assert.False(Runs(foe)); Assert.False(f.ComesNear(foe, 1, true)); WaitForPeace(f); Assert.True(f.ComesNear(foe, 1, true));
        Assert.False(f.ComesNear(Someone("common", 6), 1, true)); Assert.False(f.ComesNear(Someone("elite", 1), 1, true)); Assert.False(Start("intimidation").ComesNear(Someone(), 1, true)); Assert.False(Start("intimidation").Powers.Frightful); Assert.True(f.Powers.Frightful);
    }

    // ---- words in a fight ----------------------------------------------------------------------------

    private static LiveCombat Speaker(int seed = 1) => Grown(seed, "persuasion", "silver_tongue");

    [Fact]
    public void AFoeNobodyHasHurtCanBeTalkedOutOfIt()
    {
        var works = 0; const int tries = 200;
        for (var seed = 0; seed < tries; seed++)
        {
            var f = Speaker(seed); Foe foe = Bandit(), other = Bandit(); bool? heard = null; f.Talked += (_, w) => heard = w; var gave = new List<Foe>(); f.GaveUp += x => gave.Add(x); Assert.Null(f.TalksDown(foe, 5)); f.Engage(foe); f.Engage(other); Assert.Equal(50, f.TalksDown(foe, 5));
            Assert.True(f.TalkTo(foe, 5)); Assert.Same(foe, f.TalksTo); Assert.False(f.TalkTo(other, 5)); Wait(f, 1.9); Assert.Null(heard); Wait(f, 0.2); Assert.NotNull(heard); Assert.Null(f.TalksTo); Assert.Equal(Lesson, Points(f, "silver_tongue"), 6); Assert.Null(f.TalksDown(foe, 5));
            Assert.Equal(heard, foe.GaveUp); Assert.Equal(heard == true ? [foe] : [], gave); if (heard != true) { Assert.Equal(50, f.TalksDown(other, 5)); continue; }
            works++; Assert.Null(f.TalksDown(other, 5));   // one in a fight
        }
        Assert.InRange(works, 80, 120);
    }

    [Fact]
    public void SomeNeverListen()
    {
        var f = Speaker(); Foe hurt = Bandit(), far = Bandit(), patrol = Bandit(); hurt.Hp = 99; patrol.Patrol = true; var champion = Someone("champion"); var animal = Someone("lesser"); foreach (var x in new[] { hurt, far, patrol, champion, animal }) f.Engage(x);
        Assert.Null(f.TalksDown(hurt, 5)); Assert.Null(f.TalksDown(far, 10.1)); Assert.Null(f.TalksDown(patrol, 5)); Assert.Null(f.TalksDown(champion, 5)); if (!animal.Def.Surrenders) Assert.Null(f.TalksDown(animal, 5)); var plain = Start("persuasion"); var foe = Bandit(); plain.Engage(foe); Assert.Null(plain.TalksDown(foe, 5));
    }

    [Fact]
    public void ABlowBreaksItOff()
    {
        var f = Speaker(); f.Life.Hp = 1e6; Foe foe = Bandit(), other = Bandit(); f.Engage(other); while (f.Time < other.NextAttack - 0.5) f.Advance(0.05); f.Engage(foe); bool? heard = null; f.Talked += (_, w) => heard = w; Assert.True(f.TalkTo(foe, 5));
        while (f.Time < other.NextAttack) f.Advance(0.05); Assert.NotNull(f.TalksTo); Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(other, true)!.Value.Outcome); Assert.Null(f.TalksTo); Wait(f, 3); Assert.Null(heard); Assert.False(foe.GaveUp);
        f = Speaker(); foe = Bandit(); f.Engage(foe); f.TalkTo(foe, 5); f.Advance(0.5); foe.Hp = 50; f.Advance(0.1); Assert.Null(f.TalksTo); Assert.Null(f.TalksDown(foe, 5));   // somebody else struck it
    }

    // ---- saving --------------------------------------------------------------------------------------

    [Fact]
    public void WhatWasSaidAndTradedIsSaved()
    {
        var f = Speaker(); Buy(f, Sold(f)[0]); Ask(f, "plain", LiveCounters.RequestsWon, 1); Foe foe = Bandit(), other = Bandit(); f.Engage(foe); f.Engage(other); Assert.True(f.TalkTo(foe, 5)); f.Advance(0.5);
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, f.Region, new Random(1), new SavedLuck(1)) { Outside = f.Outside }; Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        Assert.Equal(saved, Keeper.Save(Content, SavedGame.PlayFormat, back.Keep)); Assert.NotNull(back.TalksTo); var trades = Count(back, LiveCounters.TradesMade); WaitForPeace(back); Buy(back, Sold(back)[0]); Assert.Equal(trades, Count(back, LiveCounters.TradesMade));
    }

    [Fact]
    public void ACopyOnAPlayersOwnComputerDecidesNothing()
    {
        var f = Speaker(); f.Life.Skills["dread_aura"] = new SkillState { Id = "dread_aura" }; f = new LiveCombat(Content, f.Life, f.Region, new Random(1)) { Shared = new SharedFight { Mirror = true } }; var foe = Bandit(); f.Engage(foe); bool? heard = null; f.Talked += (_, w) => heard = w; Assert.False(f.ComesNear(Someone(), 1, true)); Assert.True(f.TalkTo(foe, 5)); Wait(f, 2.5); Assert.Null(heard); Assert.False(foe.GaveUp); Assert.Null(f.TalksTo); Assert.Equal(0, Points(f, "silver_tongue"));
    }
}
