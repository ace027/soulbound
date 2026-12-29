using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Making wrongs right, fines, and what the death of somebody does to those close to them (Numbers tab, Amends; Factions tab, Making amends and Hurting people).</summary>
public class AmendsTests
{
    private const double Day = 40; private const string Crown = "the_crown", Temple = "temple_of_the_dawn", Goblins = "goblin_warbands";
    private static PersonDef Who(string id) => Content.People.ById[id];
    private static MannerDef By(string id) => Content.People.Manners.Single(m => m.Id == id);
    private static AmendsRules Rules => Content.Factions.Rules.Amends;

    private sealed class Played
    {
        public readonly LifeState Life; public readonly LiveCombat Fight; public bool Seen = true, Guard; public readonly List<string> Forgave = []; public readonly List<QuestResult> Over = [];
        public Played(string race = "human", double? standing = null, int coin = 1000)
        {
            Life = NewLife(race); Life.CurrentRegion = "sunfields"; Life.Belongings = new Belongings { Coin = coin }; if (standing is { } s) foreach (var f in Life.Standings.Values) f.Now = s;
            Fight = new LiveCombat(Content, Life, Content.Regions["sunfields"], new SavedLuck(1)) { Watched = () => Seen, GuardSees = _ => Guard }; Fight.Forgiven += p => Forgave.Add(p.Id); Fight.QuestOver += Over.Add;
        }
        public double With(string faction) => Reputation.Of(Life, faction);
        public void Pass(double days) => Life.ClockMinutes += days * Day;
        public Wrong Threaten(string who) { Fight.Ask(Who(who), new RequestDef { Id = $"r{Life.Wrongs.Count}.{Life.ClockMinutes}", Size = "small" }, By("threaten")); return Life.Wrongs[^1]; }
        public Wrong Lie(string who) { for (var i = 0; ; i++) { var before = Life.Wrongs.Count; Fight.Ask(Who(who), new RequestDef { Id = $"l{Life.ClockMinutes}.{i}", Size = "great" }, By("lie")); if (Life.Wrongs.Count > before) return Life.Wrongs[^1]; } }
        public void Kill(string who, params string[] saw) => Fight.Dies(Who(who), true, saw);
    }

    // ---- making it right ----------------------------------------------------------------------

    [Fact]
    public void ALieCostsTwiceWhatItWasWorthAndHalfComesBack()
    {
        var p = new Played(); var (crown, temple) = (p.With(Crown), p.With(Temple)); var w = p.Lie("posy_millard"); Assert.Equal((crown - 5, temple - 2.5), (p.With(Crown), p.With(Temple))); Assert.Equal(-3, People.Regard(p.Life, Who("posy_millard")));
        Assert.Equal(AmendUse.Tomorrow, p.Fight.PayFor(w)); Assert.Equal(1000, p.Life.Belongings!.Coin); p.Pass(1); Assert.Equal(100, Amends.Price(Content, w)); Assert.Equal(AmendUse.Done, p.Fight.PayFor(w));
        Assert.Equal(900, p.Life.Belongings.Coin); Assert.Equal((crown - 2.5, temple - 1.25), (p.With(Crown), p.With(Temple))); Assert.Equal(0, People.Regard(p.Life, Who("posy_millard"))); Assert.Contains(p.Life.People["posy_millard"].Memories, m => m.Kind == "forgave");
        Assert.Equal(["posy_millard"], p.Forgave); Assert.Empty(p.Life.Wrongs); Assert.Equal(AmendUse.NotNow, p.Fight.PayFor(w)); Assert.Equal(900, p.Life.Belongings.Coin);
    }

    [Fact]
    public void AThreatCostsLessAndABrokenPromiseMore()
    {
        var p = new Played(standing: 30); Assert.Equal(60, Amends.Price(Content, new Wrong { Person = "cob_penny", Kind = "threat", Minute = 0 })); p.Life.Quests.Board.Add("letter"); p.Fight.Take(Content.Quests.ById["letter"], true); p.Fight.GiveUp(Quests.Holds(p.Life, "letter")!);
        var w = Amends.Owed(p.Life, Who("florian_dell"))!; Assert.Equal("promise", w.Kind); Assert.Equal(200, Amends.Price(Content, w)); p.Pass(1); var before = p.With(Crown); p.Fight.PayFor(w); Assert.Equal(before + 5, p.With(Crown), 9); Assert.Equal(0, People.Regard(p.Life, Who("florian_dell")));
        p.Life.Quests.Board.Add("letter"); p.Fight.Take(Content.Quests.ById["letter"], false); p.Fight.GiveUp(Quests.Holds(p.Life, "letter")!); Assert.Null(Amends.Owed(p.Life, Who("florian_dell")));   // only a broken promise wrongs anybody
    }

    [Fact]
    public void WhatNobodySawIsStillOwedToThePerson()
    {
        var p = new Played { Seen = false }; var crown = p.With(Crown); var w = p.Threaten("cob_penny"); Assert.Equal(crown, p.With(Crown)); Assert.Empty(w.Cost); p.Pass(1);
        p.Life.Belongings!.Coin = 59; Assert.Equal(AmendUse.NoCoin, p.Fight.PayFor(w)); p.Life.Belongings.Coin = 60; Assert.Equal(AmendUse.Done, p.Fight.PayFor(w)); Assert.Equal(crown, p.With(Crown)); Assert.Equal(Feeling.Stranger, People.Feels(p.Life, Who("cob_penny")));
    }

    [Fact]
    public void AnEnemyAndSomebodyInAClosedTownStillListen()
    {
        var p = new Played(standing: -30); var w = p.Lie("hollis_furrow"); p.Pass(1); Assert.Equal(AmendUse.Done, p.Fight.MayAmend(w));
        var inTown = new Played(); w = inTown.Threaten("posy_millard"); inTown.Life.Standings[Crown].Now = -40; inTown.Pass(1); Assert.False(People.Speaks(inTown.Life, Who("posy_millard"))); Assert.Equal(AmendUse.Done, inTown.Fight.MayAmend(w));
        inTown.Life.Standings[Crown].Now = -60; Assert.Equal(AmendUse.Hunted, inTown.Fight.MayAmend(w));
    }

    [Fact]
    public void AnHonestJobMakesItRightAndPaysNothingElse()
    {
        for (var world = 1ul; world < 40; world++)
        {
            var p = new Played(standing: 10); var w = p.Lie("agna_grist"); p.Pass(1); var job = Amends.Job(p.Life, world, w)!; Assert.True(job.Small); Assert.Empty(job.Foes); Assert.Same(job, Amends.Job(p.Life, world, w));
            Assert.Equal(AmendUse.Done, p.Fight.WorkFor(w, world)); Assert.Equal(AmendUse.AtIt, p.Fight.MayAmend(w)); var q = Quests.Holds(p.Life, job.Id)!; var way = job.Steps[0].Ways[0]; p.Life.Belongings!.Goods.TryAdd("iron", 9); p.Life.Belongings.Goods.TryAdd("bandage", 9); p.Life.Belongings.Goods.TryAdd("sunwort", 9); p.Fight.AtNight = () => true;
            var (crown, giver) = (p.With(Crown), Quests.Giver(Content, job)); foreach (var at in way.At) p.Fight.Use(q, way, at); foreach (var who in way.Who) p.Fight.AskAbout(q, way, who); if (way.Does == "hand") p.Fight.Hand(q, way, way.With!);
            Assert.Equal(["agna_grist"], p.Forgave); Assert.Equal((1000, crown + 2.5), (p.Life.Belongings.Coin, p.With(Crown))); Assert.Equal(0, People.Regard(p.Life, giver)); Assert.Equal("agna_grist", p.Over.Single().For); Assert.False(p.Over[0].PaidToday);
        }
        Assert.True(Enumerable.Range(1, 40).Select(n => { var p = new Played(); return Amends.Job(p.Life, (ulong)n, p.Lie("agna_grist"))!.Id; }).Distinct().Count() >= 4);
    }

    [Fact]
    public void GivingTheJobUpCostsNothingAndMakesNothingRight()
    {
        var p = new Played(); var w = p.Lie("agna_grist"); p.Pass(1); p.Fight.WorkFor(w, 3); var crown = p.With(Crown); p.Fight.GiveUp(p.Life.Quests.Held.Single());
        Assert.Equal(crown, p.With(Crown)); Assert.Empty(p.Forgave); Assert.Equal(AmendUse.Done, p.Fight.MayAmend(w)); Assert.Single(p.Life.Wrongs);
        p.Life.Quests.Held.AddRange(new[] { "fence", "rent", "mill" }.Select(id => new HeldQuest { Id = id })); Assert.Equal(AmendUse.Full, p.Fight.WorkFor(w, 3));
    }

    /// <summary>Asked for by the review: with money alone, nobody may climb with anybody by lying and paying for it, those included who gain when the town is wronged.</summary>
    [Fact]
    public void LyingAndMakingAmendsNeverRaisesAnybody()
    {
        var chance = new Random(5);
        for (var turn = 0; turn < 300; turn++)
        {
            var p = new Played(coin: 1_000_000); foreach (var s in p.Life.Standings.Values) s.Now = chance.Next(-100, 101); var before = p.Life.Standings.ToDictionary(s => s.Key, s => (s.Value.Now, s.Value.Changed));
            for (var i = 0; i < 12; i++)
            {
                p.Guard = chance.Next(2) == 0; var who = Content.People.People[chance.Next(30)].Id; if (p.Life.Dead.Count == 0 && who != "tibb_millard" && People.Speaks(p.Life, Who(who))) if (chance.Next(2) == 0 || !People.Listens(p.Life, Who(who), By("lie"))) p.Threaten(who); else p.Lie(who);
                if (chance.Next(2) == 0) p.Fight.PayFine(); if (chance.Next(2) == 0) { p.Pass(1); foreach (var w in p.Life.Wrongs.OrderBy(_ => chance.Next()).Take(chance.Next(4)).ToList()) p.Fight.PayFor(w); }
            }
            p.Pass(1); foreach (var s in p.Life.Standings) if (Reputation.TierOf(p.Life, s.Key) == Tier.Hunted) s.Value.Now = Math.Max(s.Value.Now, -100);
            foreach (var w in p.Life.Wrongs.OrderBy(_ => chance.Next()).ToList()) p.Fight.PayFor(w);
            var open = p.Life.Wrongs.Where(w => !w.Returned).SelectMany(w => w.Cost).Where(c => c.By > 0).GroupBy(c => c.Faction).ToDictionary(g => g.Key, g => g.Sum(c => c.By));   // the Hunted can't make anything right, so what others gained by it stays
            foreach (var (id, s) in p.Life.Standings) { Assert.True(s.Now <= before[id].Now + open.GetValueOrDefault(id) + 1e-9, $"{id} went from {before[id].Now} to {s.Now}"); Assert.True(s.Changed <= open.GetValueOrDefault(id) + 1e-9); }
        }
    }

    [Fact]
    public void TheEnemiesOfTheWrongedGiveBackWhatTheyGained()
    {
        var p = new Played(standing: 0); var w = p.Lie("posy_millard"); Assert.Equal(2.5, p.With(Goblins)); p.Pass(1); p.Fight.PayFor(w); Assert.Equal(0, p.With(Goblins));
        // Whoever was Hunted before the lie is Hunted again, and nobody else ever is by this.
        p = new Played(standing: 0); p.Life.Standings[Goblins].Now = -60; var first = p.Lie("posy_millard"); var second = p.Lie("cob_penny"); Assert.Equal(-55, p.With(Goblins)); p.Pass(1); p.Fight.PayFor(first); p.Fight.PayFor(second); Assert.Equal(-60, p.With(Goblins));
        p = new Played(standing: 0); p.Life.Standings[Goblins].Now = -58; w = p.Lie("posy_millard"); Reputation.Deed(p.Life, Crown, 20); Assert.Equal(-59, p.With(Goblins)); p.Pass(1); p.Fight.PayFor(w); Assert.Equal(-59, p.With(Goblins));
    }

    [Fact]
    public void EachPersonCountsOnceTowardTheDeed()
    {
        var p = new Played(standing: 50); for (var i = 0; i < 3; i++) { var w = p.Lie("posy_millard"); p.Pass(1); p.Fight.PayFor(w); } Assert.Equal(1, p.Life.Counter(Counters.PeopleMadeRight));
        var other = p.Threaten("cob_penny"); p.Pass(1); p.Fight.PayFor(other); Assert.Equal(2, p.Life.Counter(Counters.PeopleMadeRight));
    }

    // ---- fines --------------------------------------------------------------------------------

    [Fact]
    public void AGuardWhoSeesAThreatAsksForAFineAndHalfComesBack()
    {
        var p = new Played { Guard = true }; var crown = p.With(Crown); var w = p.Threaten("cob_penny"); Assert.Equal(30, p.Fight.Fine); p.Life.Belongings!.Coin = 29; Assert.False(p.Fight.PayFine()); p.Life.Belongings.Coin = 130; Assert.True(p.Fight.PayFine());
        Assert.Equal((100, crown - 1.5, 0), (p.Life.Belongings.Coin, p.With(Crown), p.Fight.Fine)); Assert.Equal(Feeling.Enemy, People.Feels(p.Life, Who("cob_penny"))); Assert.False(p.Fight.PayFine());
        p.Pass(1); Assert.Equal(AmendUse.Done, p.Fight.PayFor(w)); Assert.Equal(crown - 1.5, p.With(Crown)); Assert.Equal(Feeling.Stranger, People.Feels(p.Life, Who("cob_penny")));   // the person forgives, and no standing comes twice
    }

    [Fact]
    public void WhoeverWontPayIsOutsideForADay()
    {
        var p = new Played { Guard = true }; p.Threaten("cob_penny"); Assert.True(Reputation.TownOpen(p.Life)); p.Fight.RefuseFine(); Assert.Equal(0, p.Fight.Fine); Assert.False(Reputation.TownOpen(p.Life)); Assert.False(People.Speaks(p.Life, Who("posy_millard"))); Assert.True(People.Speaks(p.Life, Who("nan_sedge")));
        Assert.False(Merchant.Serves(p.Life, outside: false)); Assert.True(Merchant.Serves(p.Life, outside: true)); p.Pass(0.99); Assert.False(Reputation.TownOpen(p.Life)); p.Pass(0.02); Assert.True(Reputation.TownOpen(p.Life)); p.Fight.RefuseFine(); Assert.True(Reputation.TownOpen(p.Life));   // nothing left to refuse
    }

    [Fact]
    public void NoFineForLiesOrForWhatCostNothing()
    {
        var p = new Played { Guard = true }; p.Lie("posy_millard"); Assert.Equal(0, p.Fight.Fine); p.Seen = false; p.Threaten("cob_penny"); Assert.Equal(0, p.Fight.Fine);
        var worst = new Played { Guard = true }; worst.Life.Standings[Crown].Now = -100; worst.Threaten("hollis_furrow"); Assert.Equal(0, worst.Fight.Fine);
    }

    // ---- a faction forgives -------------------------------------------------------------------

    [Fact]
    public void AFactionForgivesWhoeverComesBackFromHostileToTrusted()
    {
        var p = new Played(standing: 0); void Deed(double by) => Reputation.Deed(p.Life, Crown, by); double Times() => p.Life.Counter(Counters.FactionsForgave);
        Deed(-19); Deed(60); Assert.Equal(0, Times()); Deed(-61); Assert.Equal(Tier.Hostile, Reputation.TierOf(p.Life, Crown)); Deed(39.5); Assert.Equal(0, Times()); Deed(0.5); Assert.Equal(1, Times()); Deed(-5); Deed(10); Assert.Equal(1, Times());
        var born = new Played("slime"); Reputation.Deed(born.Life, Crown, 60); Assert.Equal(0, born.Life.Counter(Counters.FactionsForgave));   // born Hostile, and never did them wrong
    }

    // ---- losing somebody ----------------------------------------------------------------------

    [Fact]
    public void NearlyEverybodyIsCloseToSomebodyAndItGoesBothWays()
    {
        Assert.All(Content.People.People, p => Assert.All(p.Close, id => Assert.Contains(p.Id, Who(id).Close))); Assert.Equal(["florian_dell", "percival_stook", "temple_leader"], Content.People.People.Where(p => p.Close.Length == 0).Select(p => p.Id).Order());
    }

    [Fact]
    public void ThoseCloseToTheDeadBlameAKnownKiller()
    {
        var p = new Played(); p.Kill("hollis_furrow", "greta_furrow"); Assert.Equal(-30, People.Regard(p.Life, Who("greta_furrow"))); Assert.Equal(0, People.Regard(p.Life, Who("rill_tansy"))); p.Pass(1); Assert.Equal(-2, People.Regard(p.Life, Who("rill_tansy")));
        p = new Played(); p.Kill("posy_millard", "jory_latch"); Assert.Equal(0, People.Regard(p.Life, Who("tibb_millard"))); p.Pass(1); Assert.Equal(-30, People.Regard(p.Life, Who("tibb_millard"))); Assert.Equal(0, People.Regard(p.Life, Who("hollis_furrow"))); p.Pass(2); Assert.Equal(-2, People.Regard(p.Life, Who("hollis_furrow")));   // the farms hear it later
        p = new Played(); p.Kill("posy_millard"); p.Pass(5); Assert.All(Content.People.People, o => Assert.Equal(0, People.Regard(p.Life, o)));   // nobody saw it
        p = new Played(); p.Fight.Dies(Who("posy_millard"), false, ["tibb_millard"]); p.Pass(5); Assert.Equal(0, People.Regard(p.Life, Who("tibb_millard")));
    }

    [Fact]
    public void TheDeadTellNothingMore()
    {
        var p = new Played { Seen = false }; p.Threaten("posy_millard"); p.Kill("posy_millard"); p.Pass(3); Assert.Equal(0, People.Regard(p.Life, Who("cob_penny"))); Assert.Empty(p.Life.Wrongs);   // and what was done to them can't be made right
        p = new Played { Seen = false }; p.Threaten("posy_millard"); p.Pass(1.5); p.Kill("posy_millard"); Assert.Equal(-2, People.Regard(p.Life, Who("cob_penny")));   // it had gone round already
    }

    [Fact]
    public void MournersHaveNoWorkForThreeDaysAndPromisesToThemWait()
    {
        var p = new Played(standing: 30); p.Life.Quests.Board.AddRange(["glove", "letter"]); var letter = Content.Quests.ById["letter"]; var glove = Content.Quests.ById["glove"]; Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, glove));
        p.Fight.Dies(Who("dorrit_hobb"), false, []); Assert.Equal(QuestUse.Mourning, Quests.MayTake(p.Life, glove)); Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, letter)); p.Pass(3.01); Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, glove));
        var timed = Content.Quests.Quests.First(q => q.Steps[0].Ways.Exists(w => w.Minutes > 0) && Who(q.Giver).Close.Length > 0); var way = timed.Steps[0].Ways.First(w => w.Minutes > 0);
        p = new Played(standing: 30); p.Life.Quests.Board.Add(timed.Id); p.Fight.Take(timed, true); var held = Quests.Holds(p.Life, timed.Id)!; var other = Who(timed.Giver).Close.First(id => Quests.Holds(p.Life, timed.Id) is not null && !timed.Steps.Exists(s => s.Ways.Exists(w => w.With == id || w.Who.Contains(id))));
        p.Fight.Dies(Who(other), false, []); Assert.Equal(way.Minutes + 3 * Day, Quests.MinutesLeft(p.Life, held, way), 6);
    }

    [Fact]
    public void WhatTheDeadAskedForIsOverWithoutAnotherCost()
    {
        var p = new Played(standing: 30); p.Life.Quests.Board.AddRange(["letter", "iron", "glove"]); p.Fight.Take(Content.Quests.ById["letter"], true); p.Fight.Take(Content.Quests.ById["iron"], true); var crown = p.With(Crown);
        p.Fight.Dies(Who("greta_furrow"), false, []); Assert.Equal(("letter", QuestEnding.Impossible), (p.Over.Single().Quest.Id, p.Over[0].How)); p.Fight.Dies(Who("bertram_oake"), false, []); Assert.Equal(QuestEnding.Impossible, p.Over[1].How);
        Assert.Empty(p.Life.Quests.Held); Assert.Equal(crown, p.With(Crown)); Assert.Empty(p.Life.Wrongs); Assert.Equal(["glove"], p.Life.Quests.Board); for (var day = 1; day < 30; day++) Assert.All(Quests.Board(p.Life, 7, day, false), id => Assert.True(Losses.CanBeDone(p.Life, Content.Quests.ById[id])));
    }

    [Fact]
    public void AJobForSomebodyWhoDiedIsOverAndAnotherCanBeAskedFor()
    {
        var p = new Played(); var w = p.Lie("agna_grist"); p.Pass(1); p.Fight.WorkFor(w, 3); var giver = Quests.Giver(Content, Content.Quests.ById[w.Job!]); p.Fight.Dies(giver, false, []); Assert.Null(w.Job); Assert.Empty(p.Life.Quests.Held); Assert.Equal(AmendUse.Done, p.Fight.WorkFor(w, 3)); Assert.NotEqual(giver.Id, Content.Quests.ById[w.Job!].Giver);
        p.Fight.Dies(Who("agna_grist"), false, []); Assert.Empty(p.Life.Quests.Held); Assert.Empty(p.Life.Wrongs);
    }

    [Fact]
    public void LastWordsGoToTheFamilyOnce()
    {
        var p = new Played(); p.Fight.Dies(Who("hollis_furrow"), false, []); Assert.Null(p.Fight.CarriesWordsFor(Who("greta_furrow"))); p.Fight.HearLastWords(Who("hollis_furrow")); Assert.Equal("hollis_furrow", p.Fight.CarriesWordsFor(Who("greta_furrow"))); Assert.Null(p.Fight.CarriesWordsFor(Who("edmund_loam")));
        Assert.False(p.Fight.TellLastWords(Who("posy_millard"), "hollis_furrow")); Assert.True(p.Fight.TellLastWords(Who("greta_furrow"), "hollis_furrow")); Assert.Equal((5, 1), (People.Regard(p.Life, Who("greta_furrow")), p.Life.Counter(Counters.LastWordsTold))); Assert.False(p.Fight.TellLastWords(Who("greta_furrow"), "hollis_furrow"));
        p.Fight.Dies(Who("percival_stook"), false, []); p.Fight.HearLastWords(Who("percival_stook")); Assert.True(p.Fight.TellLastWords(Who("edmund_loam"), "percival_stook")); Assert.Equal(2, p.Life.Counter(Counters.LastWordsTold));   // he had nobody, so the gravekeeper keeps them
    }

    /// <summary>Changed in review: ten murders must not lead to the Barrow Saint.</summary>
    [Fact]
    public void TheKillerMayTellButIsNotThankedAndItCountsForNothing()
    {
        var p = new Played(); p.Kill("hollis_furrow"); p.Fight.HearLastWords(Who("hollis_furrow")); Assert.True(p.Fight.TellLastWords(Who("greta_furrow"), "hollis_furrow")); Assert.Equal((0, 0), (People.Regard(p.Life, Who("greta_furrow")), p.Life.Counter(Counters.LastWordsTold)));
    }
}
