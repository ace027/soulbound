using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Theft: what can be taken, who sees it, what it costs and what it counts for (Numbers tab, "Theft").</summary>
public class TheftTests
{
    private const double Day = 40; private const string Crown = "the_crown";
    private static PersonDef Who(string id) => Content.People.ById[id];
    private static TheftRules Rules => Content.Factions.Rules.Theft;
    private static TheftPlace At(string id) => Theft.Place(Content, id);

    private sealed class Played
    {
        public readonly LifeState Life; public readonly LiveCombat Fight; public string[] Looks = []; public double Off = 180; public readonly List<Theirs> Took = [];
        public Played(string race = "human", int coin = 100, string? form = null, params string[] skills)
        {
            Life = NewLife(race); Life.CurrentRegion = "sunfields"; Life.Belongings = new Belongings { Coin = coin }; foreach (var f in Life.Standings.Values) f.Now = 0; if (form is not null) Life.FormsTaken.Add(form);
            foreach (var id in skills) Life.Skills[id] = new SkillState { Id = id, LastUsedMinute = Life.ClockMinutes }; Life.Hp = LifeEngine.Derive(Life).MaxHp;
            Fight = new LiveCombat(Content, Life, Content.Regions["sunfields"], new SavedLuck(1)) { Onlookers = () => Looks, FacingOf = _ => Off, WorldSeed = () => 7 }; Fight.Stole += Took.Add;
        }
        public double With(string faction) => Reputation.Of(Life, faction);
        public Theirs Steal(string place) { Assert.Equal(TheftUse.Done, Fight.Steal(At(place))); Fight.Advance(9); return Took[^1]; }
        public Theirs Rob(string who) { Assert.Equal(TheftUse.Done, Fight.Rob(Who(who), Off)); Fight.Advance(1.1); return Took[^1]; }
        public Foe Meet(string kind) { var foe = NewFoe(kind); Fight.Engage(foe); return foe; }
        public void Pass(double days) => Life.ClockMinutes += days * Day;
    }
    private static Foe NewFoe(string kind) => new() { Def = Content.Creatures[kind], Level = 1, Lf = 1, Hp = 1000, MaxHp = 1000 };
    private static string Raider => Content.Creatures.Values.First(c => c.Surrenders && c.Tier == "common" && c.Drops is null | true).Id;

    // ---- places and boxes ----------------------------------------------------------------------

    [Fact]
    public void ElevenPlacesAndEightBoxesHoldAThingWorthFiveToTwentyCoin()
    {
        Assert.Equal(12, Rules.Places.Count(p => !p.Locked)); Assert.Equal(8, Rules.Places.Count(p => p.Locked)); Assert.Equal(3, Rules.Places.Count(p => p.Owner is null)); Assert.All(Rules.Places, p => Assert.True(p.Owner is not null || p.Locked));
        foreach (var p in Rules.Places) foreach (var g in p.Holds) { var find = new Find(); find.Add(g.Id, g.Count); Assert.InRange(Theft.Worth(Content, find), 5, 20); }
    }

    [Fact]
    public void WhatLiesThereIsTheSameInTheSameWorldAndNewAfterTwoDays()
    {
        var p = new Played(); var first = Theft.What(p.Life, 7, At("market_stall")); Assert.Equal(first.Goods, Theft.What(new Played().Life, 7, At("market_stall")).Goods); Assert.Equal(first.Goods, p.Steal("market_stall").Got.Goods);
        Assert.Equal(TheftUse.Bare, p.Fight.Steal(At("market_stall"))); p.Pass(1.99); Assert.Equal(TheftUse.Bare, p.Fight.MaySteal(At("market_stall"))); p.Pass(0.02); Assert.Equal(TheftUse.Done, p.Fight.MaySteal(At("market_stall")));
        Assert.True(Enumerable.Range(1, 40).Select(w => Theft.What(p.Life, (ulong)w, At("market_stall")).Goods.Keys.Single()).Distinct().Count() == At("market_stall").Holds.Length);
    }

    [Fact]
    public void AnUnseenTheftCostsNothingAndCountsAndTheOwnerOnlyMissesIt()
    {
        var p = new Played(); var got = p.Steal("bakery"); Assert.True(got.Unseen); Assert.Equal(got.Got.Goods, p.Life.Belongings!.Goods); Assert.Equal(1, p.Life.Counter(Counters.TheftsUnseen)); Assert.Equal(0, p.With(Crown)); Assert.Empty(p.Life.Wrongs); Assert.Equal(0, p.Life.Cruelty);
        Assert.True(p.Life.Lifetime["stealth"] > 0 && p.Life.Lifetime["trickery"] > 0); Assert.False(Theft.Misses(p.Life, Who("posy_millard"))); p.Pass(1); Assert.True(Theft.Misses(p.Life, Who("posy_millard"))); Assert.False(Theft.Misses(p.Life, Who("cob_penny"))); p.Pass(1); Assert.False(Theft.Misses(p.Life, Who("posy_millard")));
    }

    [Theory]
    [InlineData(2, 5)]
    [InlineData(19, 5)]
    [InlineData(20, 6)]
    [InlineData(30, 6)]
    [InlineData(200, 15)]
    [InlineData(5000, 15)]
    public void ASeenTheftCostsByItsWorth(double worth, double points) => Assert.Equal(-points, Theft.Cost(Content, worth));

    [Fact]
    public void AnybodyWhoSeesItTellsTheOwner()
    {
        var p = new Played { Looks = ["linnet_sparrowe"] }; var got = p.Steal("bakery"); Assert.False(got.Unseen); Assert.Equal(0, p.Life.Counter(Counters.TheftsUnseen)); Assert.Equal(-5, p.With(Crown)); var w = Assert.Single(p.Life.Wrongs);
        Assert.Equal(("posy_millard", "robbed", false), (w.Person, w.Kind, w.Caught)); Assert.Equal(-10, People.Regard(p.Life, Who("posy_millard")) - People.Regard(p.Life, Who("agna_grist"))); Assert.False(Theft.Misses(p.Life, Who("posy_millard"))); Assert.Equal(0, p.Fight.Fine);
        p.Pass(1); var worth = Theft.Worth(Content, got.Got); Assert.Equal((int)(2 * worth), Amends.Price(Content, w)); Assert.Equal(AmendUse.Done, p.Fight.PayFor(w)); Assert.Equal(100 - (int)(2 * worth), p.Life.Belongings!.Coin); Assert.Equal(-2.5, p.With(Crown)); Assert.Empty(p.Life.Wrongs);
    }

    [Fact]
    public void AGuardTakesItBackAndAsksForTheFine()
    {
        var p = new Played { Looks = ["maud_kersey", "cob_penny"] }; p.Life.Belongings!.Goods["leather"] = 5; var got = p.Steal("inn_box"); Assert.Equal(Rules.BoxCoin, got.Got.Coin); Assert.Equal(100 + Rules.BoxCoin, p.Life.Belongings.Coin); var points = -p.With(Crown); Assert.Equal((int)(10 * points), p.Fight.Fine);
        Assert.True(p.Fight.CanPayFine); Assert.True(p.Fight.PayFine()); Assert.Equal(100 - (int)(10 * points), p.Life.Belongings.Coin); Assert.Equal(new Dictionary<string, int> { ["leather"] = 5 }, p.Life.Belongings.Goods); Assert.Equal(-points / 2, p.With(Crown)); Assert.False(p.Fight.PayFine());
        // whoever refuses loses it as well, and what was sold or eaten since is gone
        var q = new Played(coin: 0) { Looks = ["maud_kersey"] }; q.Steal("bakery"); Assert.False(q.Fight.CanPayFine); var id = q.Life.Belongings!.Goods.Keys.Single(); q.Life.Belongings.Goods[id] = 1; q.Fight.RefuseFine(); Assert.Empty(q.Life.Belongings.Goods); Assert.False(Reputation.TownOpen(q.Life)); Assert.Equal(-5, q.With(Crown));
    }

    [Fact]
    public void TheFineNeedsItsOwnCoinNotTheStolen()
    {
        var p = new Played(coin: 49) { Looks = ["maud_kersey"] }; p.Steal("inn_box"); Assert.Equal(49 + Rules.BoxCoin, p.Life.Belongings!.Coin); Assert.True(p.Fight.Fine >= 50); Assert.False(p.Fight.CanPayFine); Assert.False(p.Fight.PayFine()); Assert.Equal(49 + Rules.BoxCoin, p.Life.Belongings.Coin); Assert.NotEmpty(p.Life.Belongings.Goods);
    }

    [Fact]
    public void ALockTakesEightSecondsAndThreeWithTheSkill()
    {
        double Takes(params string[] skills) { var p = new Played(skills: skills); p.Fight.Steal(At("mill_box")); var s = 0.0; while (p.Took.Count == 0) { p.Fight.Advance(0.1); s += 0.1; } return Math.Round(s, 1); }
        Assert.Equal(8, Takes(), 0.11); Assert.Equal(3, Takes("lockpicking"), 0.11); var q = new Played(); q.Fight.Steal(At("mill")); q.Fight.Advance(1.9); Assert.Empty(q.Took); q.Fight.Advance(0.2); Assert.Single(q.Took);
    }

    [Fact]
    public void BoxesInTheCampsCountAsLocksOnly()
    {
        var p = new Played { Looks = ["maud_kersey"] }; var got = p.Steal("bandit_box"); Assert.False(got.Unseen); Assert.Null(got.Owner); Assert.Equal(Rules.BoxCoin, got.Got.Coin); Assert.Equal(1, p.Life.Counter(LiveCounters.LocksOpened)); Assert.Equal(0, p.Life.Counter(Counters.TheftsUnseen)); Assert.Equal(0, p.With(Crown)); Assert.Empty(p.Life.Wrongs);
    }

    [Fact]
    public void TwentyLocksTeachLockpickingAndTwentyUnseenTheftsThePhantomThief()
    {
        var p = new Played(); p.Life.Bump(Counters.TheftsUnseen, 30); for (var i = 0; i < 19; i++) { p.Steal("ruin_box"); p.Pass(2); } Assert.False(p.Life.Skills.ContainsKey("lockpicking")); Assert.False(p.Life.Skills.ContainsKey("phantom_thief"));
        var last = p.Steal("ruin_box"); Assert.Contains("lockpicking", last.Summary.NewSkills); p.Pass(2); p.Steal("ruin_box"); Assert.True(p.Life.Skills.ContainsKey("phantom_thief")); Assert.True(p.Life.Skills["lockpicking"].Points > 0);
        var q = new Played(skills: "lockpicking"); q.Life.Bump(Counters.TheftsUnseen, 18); q.Steal("mill"); Assert.False(q.Life.Skills.ContainsKey("phantom_thief")); Assert.Contains("phantom_thief", q.Steal("bakery").Summary.NewSkills); Assert.All(new[] { "lockpicking", "phantom_thief" }, id => Assert.NotNull(TechniqueCards.Text(Content, id)));
    }

    [Fact]
    public void NothingCanBeTakenInAFightARaidOrAnAlarmOrFromAnEmptyPost()
    {
        var p = new Played(); p.Meet(Raider); Assert.Equal(TheftUse.NotNow, p.Fight.Steal(At("mill")));
        var q = new Played(); q.Fight.BeginRaid(1, 1); Assert.Equal(TheftUse.NotNow, q.Fight.Steal(At("mill"))); Assert.Equal(TheftUse.NotNow, q.Fight.MayRob(NewFoe(Raider), 180));
        var a = new Played(); a.Fight.RaiseAlarm(); Assert.Equal(TheftUse.NotNow, a.Fight.Steal(At("mill")));
        var d = new Played(); d.Fight.Dies(Who("agna_grist"), true, []); Assert.Equal(TheftUse.Bare, d.Fight.Steal(At("mill"))); d.Pass(4); Assert.Equal(TheftUse.Done, d.Fight.Steal(At("mill")));
    }

    [Fact]
    public void LettingGoLeavesEverythingAsItWas()
    {
        var p = new Played(); p.Fight.Steal(At("mill_box")); p.Fight.Advance(7); Assert.InRange(p.Fight.StealingShare, 0.85, 0.9); p.Fight.StopStealing(); p.Fight.Advance(5); Assert.Empty(p.Took); Assert.Empty(p.Life.Thefts); Assert.Equal(0, p.Life.Counter(LiveCounters.LocksOpened)); Assert.Equal(TheftUse.Done, p.Fight.Steal(At("mill_box")));
        p.Fight.FoeStrikes(NewFoe(Raider), true); p.Fight.Advance(0.1); Assert.False(p.Fight.Stealing); p.Fight.Advance(9); Assert.Empty(p.Took);
    }

    // ---- pockets ---------------------------------------------------------------------------------

    [Fact]
    public void APocketNeedsThePhantomThiefAndABackThatIsTurned()
    {
        var p = new Played(); Assert.Equal(TheftUse.NeedsSkill, p.Fight.Rob(Who("cob_penny"), 180)); var t = new Played(skills: "phantom_thief"); Assert.Equal(TheftUse.NotNow, t.Fight.Rob(Who("cob_penny"), 40)); Assert.Equal(TheftUse.Bare, t.Fight.Rob(Who("tibb_millard"), 180));
        var got = t.Rob("cob_penny"); Assert.True(got.Unseen); Assert.Equal((5, 105), (got.Got.Coin, t.Life.Belongings!.Coin)); Assert.Equal(TheftUse.Bare, t.Fight.Rob(Who("cob_penny"), 180)); t.Pass(5.9); Assert.Equal(TheftUse.Bare, t.Fight.MayRob(Who("cob_penny"), 180)); t.Pass(0.2); Assert.Equal(TheftUse.Done, t.Fight.MayRob(Who("cob_penny"), 180));
        // they turn round while the hand is still in there
        t.Fight.Rob(Who("cob_penny"), 180); t.Off = 10; t.Fight.Advance(1.1); Assert.Equal(["cob_penny"], t.Took[^1].SeenBy); Assert.Equal(-5, t.With(Crown)); Assert.Equal(10, Amends.Price(Content, t.Life.Wrongs[0]));
    }

    [Fact]
    public void ARobbedFoeLeavesNoCoinWhenItFallsOrIsLetGo()
    {
        var p = new Played(skills: "phantom_thief"); var foe = NewFoe(Raider); Assert.Equal(TheftUse.Done, p.Fight.Rob(foe, 180)); p.Fight.Advance(1.1); Assert.True(p.Took[0].Unseen); Assert.InRange(p.Took[0].Got.Coin, 2, 3); Assert.True(foe.Robbed); Assert.Equal(1, p.Life.Counter(Counters.TheftsUnseen)); Assert.Equal(TheftUse.Bare, p.Fight.Rob(foe, 180));
        var beast = NewFoe(Content.Creatures.Values.First(c => !c.Surrenders).Id); Assert.Equal(TheftUse.Bare, p.Fight.Rob(beast, 180)); Assert.Equal(TheftUse.Bare, p.Fight.Rob(new Foe { Def = foe.Def, Hp = 1, MaxHp = 1, ForQuest = "x" }, 180));
        int Coin(bool robbed) { var f = new Played(coin: 0); var weak = new Foe { Def = Content.Creatures[Raider], Level = 1, Lf = 1, Hp = 1, MaxHp = 1, Robbed = robbed }; f.Life.Belongings!.Main = null; while (weak.Alive) { f.Fight.Advance(0.2); if (f.Fight.StartSwing() is not null) f.Fight.SwingLands(weak); } f.Fight.Advance(20); return f.Life.Belongings.Coin; }
        Assert.InRange(Coin(false), 2, 3); Assert.Equal(0, Coin(true));
    }

    [Fact]
    public void LightFingersWorkInTheMiddleOfAFightButNeverCountAsUnseen()
    {
        var p = new Played("goblin", form: "goblin_sneak"); var foe = p.Meet(Raider); Assert.Equal(TheftUse.NeedsSkill, p.Fight.Rob(foe, 180)); p.Life.FormsTaken.Add("goblin_scrounger"); Assert.Equal(TheftUse.Done, p.Fight.Rob(foe, 0)); p.Fight.Advance(1.1);
        Assert.InRange(p.Life.Belongings!.Coin, 102, 103); Assert.True(foe.Robbed); Assert.False(p.Took[0].Unseen); Assert.Equal(0, p.Life.Counter(Counters.TheftsUnseen));
    }

    [Fact]
    public void ADodgePastSomebodyTakesTheirCoin()
    {
        var p = new Played("goblin", form: "goblin_sneak"); var foe = p.Meet(Raider); Assert.True(p.Fight.Dash(foe, 0)); Assert.False(p.Took[0].Unseen); Assert.False(p.Fight.Dash(foe, 0));
        var q = new Played("goblin", form: "goblin_sneak"); Assert.False(q.Fight.Dash(Who("cob_penny"), 180, sneaked: false)); Assert.True(q.Fight.Dash(Who("cob_penny"), 180, sneaked: true)); Assert.True(q.Took[0].Unseen); Assert.True(q.Fight.Dash(Who("agna_grist"), 20, sneaked: true)); Assert.False(q.Took[1].Unseen);
        Assert.False(new Played().Fight.Dash(Who("cob_penny"), 180, sneaked: true));
    }

    [Fact]
    public void ThirtyUnseenTheftsOpenTheScrounger()
    {
        var form = Content.Races["goblin"].Forms.Single(f => f.Id == "goblin_scrounger"); Assert.True(Evolution.CanBeReached(Content, Content.Races["goblin"], form)); var l = NewLife("goblin"); l.Bump(Counters.TheftsUnseen, 29); Assert.False(LifeEngine.RuleHolds(l, form.Rule)); l.Bump(Counters.TheftsUnseen); Assert.True(LifeEngine.RuleHolds(l, form.Rule));
    }

    [Fact]
    public void SneakingATurnedBackAndDimLightHideAHand()
    {
        var l = NewLife(); Assert.True(Theft.Sees(l, 14.9, new Approach(false, 180, true))); Assert.False(Theft.Sees(l, 15.1, new Approach(false, 0, false)));
        double Far(Approach how) { var m = 0.0; while (Theft.Sees(l, m, how)) m += 0.1; return m; } var open = Far(new(true, 0, false)); Assert.True(open < 15); Assert.True(Far(new(true, 180, false)) < open); Assert.True(Far(new(true, 0, true)) < open);
    }
}
