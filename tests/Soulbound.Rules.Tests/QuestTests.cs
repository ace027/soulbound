using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Quests and small tasks: what is offered to whom, the ways to do them, and what they pay (Numbers tab, Quests and raids; Factions tab, More than one way).</summary>
public class QuestTests
{
    private const string Crown = "the_crown", Temple = "temple_of_the_dawn", League = "merchant_league", Lodge = "slayers_lodge";
    private static QuestSet Set => Content.Quests;
    private static QuestDef Def(string id) => Set.ById[id];

    private sealed class Played
    {
        public readonly LifeState Life; public readonly LiveCombat Fight; public bool Night; public readonly List<QuestResult> Over = []; public readonly List<string> Left = [];
        public Played(string race = "human", double standing = 30, int luck = 1)
        {
            Life = NewLife(race); Life.Belongings = new Belongings { Coin = 100 }; foreach (var f in Life.Standings.Values) f.Now = standing;
            Fight = new LiveCombat(Content, Life, Content.Regions["sunfields"], new SavedLuck((ulong)luck)) { AtNight = () => Night }; Fight.QuestOver += Over.Add; Fight.QuestFoesLeave += (_, foes, away) => Left.Add(away ? foes : $"{foes} wake");
        }
        public HeldQuest Take(string id, bool promise = false) { Life.Quests.Board.Add(id); Assert.Equal(QuestUse.Done, Fight.Take(Def(id), promise)); return Quests.Holds(Life, id)!; }
        public WayDef Way(HeldQuest q, string id) => Def(q.Id).Steps[q.Step].Ways.Single(w => w.Id == id);
        /// <summary>Meet the foes of a quest and beat them, or wear them down and let some go.</summary>
        public EncounterSummary Meet(HeldQuest q, int letGo = 0)
        {
            var def = Def(q.Id).Foes[0]; var foes = Enumerable.Range(0, def.Count).Select(i => $"{q.Id}:{def.Id}:{i}").Select(mark => new Foe { Def = Content.Creatures[def.Creature], Level = 1, Lf = 1, Hp = 1, MaxHp = 1, ForQuest = mark, Empty = Life.Quests.Emptied.Contains(mark) }).ToList();
            foreach (var f in foes) Fight.Engage(f); foreach (var f in foes.Take(letGo)) { f.GaveUp = true; if (f.Def.Surrenders) Fight.Spare(f); else Fight.GotAway(f); }
            foreach (var f in foes.Skip(letGo)) for (var i = 0; i < 100 && f.Alive; i++) { if (Fight.StartSwing() is not null) Fight.SwingLands(f); Fight.Advance(0.01); if (!f.Alive) break; Fight.Advance(0.5); }
            for (var i = 0; i < 1000; i++) if (Fight.Advance(0.01) is { } end) return end; else if (!Fight.InFight) break;
            return _last ?? new EncounterSummary();
        }
        private readonly EncounterSummary? _last = null;
        public QuestResult Choose(HeldQuest q, string ending) => Fight.Choose(q, Def(q.Id).Endings.Single(e => e.Id == ending))!;
        public double With(string faction) => Reputation.Of(Life, faction);
    }

    // ---- the list ---------------------------------------------------------------------------

    [Fact]
    public void SixteenQuestsTwoOfEachKind()
    {
        var big = Set.Quests.Where(q => !q.Small).ToList(); Assert.Equal(16, big.Count); Assert.All(big.GroupBy(q => q.Kind), g => Assert.Equal(2, g.Count())); Assert.Equal(8, big.Select(q => q.Kind).Distinct().Count());
        Assert.All(big, q => { Assert.Equal(2, q.Endings.Count); Assert.True(q.Steps[0].Ways.Count >= 2, q.Id); });
    }

    [Fact]
    public void EveryQuestCanBeDoneWithoutBeatingAnybody() => Assert.All(Set.Quests, q => Assert.All(q.Steps, s => Assert.Contains(s.Ways, w => w.Peaceful && w.Rouses is null)));

    [Fact]
    public void AnyoneOutsideTheWallsFindsSmallTasksTheyCanDo()
    {
        var goblin = new Played("goblin", -30); goblin.Life.Quests.Board.AddRange(Set.Quests.Select(q => q.Id)); var may = Set.Quests.Where(q => Quests.MayTake(goblin.Life, q) == QuestUse.Done).ToList();
        Assert.NotEmpty(may); Assert.All(may, q => Assert.True(q.Small && Quests.Outside(Content, q))); Assert.Contains(may, q => q.Id == "two_boars"); Assert.DoesNotContain(may, q => q.Id == "reports");
        foreach (var f in goblin.Life.Standings.Values) f.Now = -70; Assert.All(Set.Quests, q => Assert.Equal(q.Small && Quests.Outside(Content, q) ? QuestUse.Done : QuestUse.Standing, Quests.MayTake(goblin.Life, q)));
    }

    [Fact]
    public void QuestsAreForTheTrustedAndSmallTasksForAnyone()
    {
        var p = new Played(standing: 19); p.Life.Quests.Board.AddRange(["fence", "letter"]);
        Assert.Equal(QuestUse.Standing, Quests.MayTake(p.Life, Def("fence"))); Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, Def("letter"))); p.Life.Standings[Crown].Now = 20; Assert.Equal(QuestUse.Done, Quests.MayTake(p.Life, Def("fence")));
        Assert.Equal(QuestUse.NotOffered, Quests.MayTake(p.Life, Def("mill")));
    }

    [Fact]
    public void ThreeCanBeHeld()
    {
        var p = new Played(); foreach (var id in (string[])["fence", "third", "letter"]) p.Take(id); p.Life.Quests.Board.Add("mill"); Assert.Equal(QuestUse.Full, p.Fight.Take(Def("mill"), false)); Assert.Equal(QuestUse.Held, p.Fight.Take(Def("third"), false));
    }

    [Fact]
    public void TheBoardIsDrawnOnceADayAndTheSameForEveryone()
    {
        var a = NewLife(); var b = NewLife("elf"); var first = Quests.Board(a, 42, 3, false).ToList(); Assert.Equal(first, Quests.Board(b, 42, 3, false)); Assert.Equal(first, Quests.Board(a, 99, 3, false));   // kept, not drawn again
        Assert.Equal(4, first.Count(id => !Def(id).Small)); Assert.Equal(4, first.Count(id => Def(id).Small)); Assert.Equal(8, first.Distinct().Count());
        var seen = new HashSet<string>(); for (var day = 0; day < 40; day++) seen.UnionWith(Quests.Board(a, 42, day, raid: day % 2 == 0)); Assert.Equal(Set.Quests.Count, seen.Count);
        Assert.NotEqual(Quests.Board(a, 42, 50, false).ToList(), Quests.Board(a, 42, 51, false));
    }

    [Fact]
    public void TheBellIsOnlyOnTheBoardBeforeARaidAndThenAlways()
    {
        var l = NewLife(); for (var day = 0; day < 30; day++) Assert.Equal(day % 2 == 0, Quests.Board(l, 7, day, day % 2 == 0).Contains("bell"));
    }

    [Fact]
    public void AFinishedQuestIsNotOfferedAgainInThisLife()
    {
        var l = NewLife(); foreach (var q in Set.Quests.Where(q => !q.Small).Skip(2)) l.Quests.Done[q.Id] = 1; l.Quests.Done["letter"] = 3;
        Assert.Equal(2, Quests.Board(l, 7, 1, true).Count(id => !Def(id).Small)); Assert.Contains(Enumerable.Range(2, 20), day => Quests.Board(l, 7, day, true).Contains("letter"));
    }

    [Fact]
    public void WhatIsDoneIsOffTheListForTheDay()
    {
        var p = new Played(); int day = Enumerable.Range(1, 50).First(d => Quests.Board(p.Life, 7, d, false).Contains("letter")); Assert.Equal(8, p.Life.Quests.Board.Count);
        Assert.Equal(QuestUse.Done, p.Fight.Take(Def("letter"), false)); var q = Quests.Holds(p.Life, "letter")!; Assert.Equal(QuestUse.Done, p.Fight.Hand(q, p.Way(q, "bring"), "greta_furrow")); Assert.Equal(33, p.With(Crown)); Assert.Equal(115, p.Life.Belongings!.Coin);
        Assert.DoesNotContain("letter", Quests.Board(p.Life, 7, day, false)); Assert.Equal(7, p.Life.Quests.Board.Count); Assert.Equal(QuestUse.NotOffered, p.Fight.Take(Def("letter"), false));
        // Closing the game doesn't bring it back.
        var room = new MemoryStream(); SavedLife.Write(p.Life, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)); Assert.DoesNotContain("letter", Quests.Board(back, 7, day, false)); Assert.Equal(QuestUse.NotOffered, Quests.MayTake(back, Def("letter")));
        // Another day it can be drawn again.
        Assert.Contains(Enumerable.Range(day + 1, 20), d => Quests.Board(back, 7, d, false).Contains("letter")); Assert.Equal(QuestUse.Done, Quests.MayTake(back, Def("letter")));
    }

    [Fact]
    public void AQuestCantBeDoneTwiceOnOneDayEither()
    {
        var p = new Played(); p.Life.Quests.Board.Add("fence"); p.Fight.Take(Def("fence"), false); var q = Quests.Holds(p.Life, "fence")!; p.Fight.Use(q, p.Way(q, "turnips"), "far_meadow_edge"); p.Choose(q, "hide"); Assert.Equal(QuestUse.NotOffered, p.Fight.Take(Def("fence"), false));
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(3, 1)] [InlineData(7, 1)]
    public void TheTierFollowsTheDangerOfThePlace(int stage, int tier) { var l = NewLife(); l.Stage = stage; Assert.All(Set.Quests, q => Assert.Equal(tier, Quests.TierOf(l, q))); }

    // ---- the ways ---------------------------------------------------------------------------

    [Fact]
    public void BeatingAllOfThemIsThePlainWay()
    {
        var p = new Played(); var q = p.Take("third"); p.Meet(q); Assert.Equal(["beat"], q.Ways); Assert.True(Quests.Choosing(p.Life, q)); Assert.Empty(p.Left);
    }

    [Fact]
    public void LettingOneGoIsAnotherWay()
    {
        var p = new Played(); var q = p.Take("third"); p.Meet(q, letGo: 1); Assert.Equal(["last"], q.Ways);
        var boar = new Played(); var fence = boar.Take("fence"); boar.Meet(fence, letGo: 1); Assert.Equal(["wear"], fence.Ways);
    }

    [Fact]
    public void AQuestFoeGivesWhatItHasOnce()
    {
        var p = new Played(); var q = p.Take("third"); var before = p.Life.XpEarned; p.Meet(q); Assert.True(p.Life.XpEarned > before); Assert.Equal(3, p.Life.Counter(Counters.Kills));
        p.Fight.GiveUp(q); var again = p.Take("third"); before = p.Life.XpEarned; var coin = p.Life.Belongings!.Coin; p.Meet(again, letGo: 1);
        Assert.Equal(before, p.Life.XpEarned); Assert.Equal(coin, p.Life.Belongings.Coin); Assert.Equal(3, p.Life.Counter(Counters.Kills)); Assert.Equal(0, p.Life.Counter(Counters.Spares)); Assert.Equal(["last"], again.Ways);
    }

    [Fact]
    public void AWayWithoutAFightSendsTheFoesAway()
    {
        var p = new Played(); var q = p.Take("mill"); var way = p.Way(q, "hide"); Assert.Equal(QuestUse.Done, p.Fight.Use(q, way, "mill_flour")); Assert.Equal((1, 2), Quests.Progress(p.Life, q, way)); Assert.Equal(QuestUse.NotHere, p.Fight.Use(q, way, "mill_flour")); Assert.Empty(p.Left);
        Assert.Equal(QuestUse.Done, p.Fight.Use(q, way, "mill_sails")); Assert.Equal(["raiders"], p.Left); Assert.Equal(["hide"], q.Ways);
    }

    [Fact]
    public void BreakingTheirSpearsWakesThem() { var p = new Played(); var q = p.Take("dull_edges"); p.Fight.Use(q, p.Way(q, "break"), "rack_near"); Assert.Equal(["raiders wake"], p.Left); }

    [Fact]
    public void SomeWaysNeedTheNightOrCoin()
    {
        var p = new Played(); var q = p.Take("kettle"); Assert.Equal(QuestUse.OnlyAtNight, p.Fight.Use(q, p.Way(q, "sneak"), "camp_kettle")); p.Night = true; Assert.Equal(QuestUse.Done, p.Fight.MayUse(q, p.Way(q, "sneak"), "camp_kettle"));
        p.Life.Belongings!.Coin = 19; Assert.Equal(QuestUse.NoCoin, p.Fight.Use(q, p.Way(q, "buy"), "camp_fire")); p.Life.Belongings.Coin = 25; Assert.Equal(QuestUse.Done, p.Fight.Use(q, p.Way(q, "buy"), "camp_fire")); Assert.Equal(5, p.Life.Belongings.Coin);
    }

    [Fact]
    public void TalkingUsesTheOddsOfAnyRequestAndHasOneTryADay()
    {
        var works = 0; const int tries = 400; var chance = 0;
        for (var i = 0; i < tries; i++)
        {
            var p = new Played(luck: i + 1); var q = p.Take("third"); var way = p.Way(q, "home"); var manner = Content.People.Manners.Single(m => m.Id == "blunt"); chance = People.Chance(p.Life, Quests.Voice(Content, way.With!), LiveCombat.Request(q, way), manner);
            var (use, did, earned) = p.Fight.Say(q, way, manner); Assert.Equal(QuestUse.Done, use); Assert.True(earned!.Xp > 0); if (did) { works++; Assert.Equal(["raiders"], p.Left); Assert.Equal(["home"], q.Ways); continue; }
            Assert.Equal(QuestUse.TriedToday, p.Fight.MaySay(q, way)); p.Life.ClockMinutes += 40; Assert.Equal(QuestUse.Done, p.Fight.MaySay(q, way));
        }
        Assert.Equal(50 - 20 + 15, chance); Assert.InRange(works / (double)tries, chance / 100.0 - 0.08, chance / 100.0 + 0.08);
    }

    [Fact]
    public void TheCurseIsALieAndNothingElse()
    {
        var p = new Played(); var q = p.Take("dull_edges"); var way = p.Way(q, "cursed"); var only = Assert.Single(p.Fight.Manners(way)); Assert.Equal("lie", only.Kind);
        Assert.Equal(50 - 10, People.Chance(p.Life, Quests.Voice(Content, way.With!), LiveCombat.Request(q, way), only)); Assert.Equal(QuestUse.NotHere, p.Fight.Say(q, way, Content.People.Manners[0]).Use);
    }

    [Fact]
    public void ALieToSomeoneOfTheTownCostsWhatItAlwaysDoes()
    {
        for (var luck = 1; luck < 60; luck++)
        {
            var p = new Played(luck: luck); var q = p.Take("half_horse"); var (_, works, _) = p.Fight.Say(q, p.Way(q, "ask"), Content.People.Manners.Single(m => m.Kind == "lie")); if (works) continue;
            Assert.Equal(25, p.With(Crown)); Assert.Equal(-3, People.Regard(p.Life, Content.People.ById["percival_stook"])); return;
        }
        Assert.Fail("no lie failed");
    }

    [Fact]
    public void ThingsAreHandedOver()
    {
        var p = new Played(); var q = p.Take("iron"); var way = p.Way(q, "bring"); p.Life.Belongings!.Goods["iron"] = 2; Assert.Equal(QuestUse.NotEnough, p.Fight.Hand(q, way, "bertram_oake")); p.Life.Belongings.Goods["iron"] = 4; Assert.Equal(QuestUse.NotHere, p.Fight.Hand(q, way, "greta_furrow"));
        Assert.Equal(QuestUse.Done, p.Fight.Hand(q, way, "bertram_oake")); Assert.Equal(1, p.Life.Belongings.Goods["iron"]); var end = Assert.Single(p.Over); Assert.Equal((QuestEnding.Finished, 15), (end.How, end.Coin)); Assert.Equal(115, p.Life.Belongings.Coin); Assert.Equal(33, p.With(Crown)); Assert.Empty(p.Life.Quests.Held);
        Assert.Equal(3, People.Regard(p.Life, Content.People.ById["bertram_oake"]));
    }

    [Fact]
    public void TheWayRoundIsItsOwnWay()
    {
        var p = new Played(); var q = p.Take("sealed"); Assert.Equal(QuestUse.NotHere, p.Fight.Hand(q, p.Way(q, "east"), "nan_sedge")); p.Fight.CameBy(q, "east_gate"); Assert.Equal(QuestUse.Done, p.Fight.Hand(q, p.Way(q, "east"), "nan_sedge")); Assert.Equal(["east"], q.Ways);
    }

    [Fact]
    public void HotBreadGetsColdButThereIsAnotherWay()
    {
        var p = new Played(); var q = p.Take("hot"); p.Fight.Advance(4.9 * 60); Assert.Equal(2, Quests.Open(p.Life, q).Count()); p.Fight.Advance(12); Assert.Equal(["swap"], Quests.Open(p.Life, q).Select(w => w.Id)); Assert.Empty(p.Over);
        Assert.Equal(QuestUse.Done, p.Fight.AskAbout(q, p.Way(q, "swap"), "hollis_furrow")); Assert.Equal(1, q.Step); Assert.Equal(QuestUse.Done, p.Fight.Hand(q, p.Way(q, "hand"), "osric_vane")); Assert.True(Quests.Choosing(p.Life, q));
        var quick = new Played(); q = quick.Take("hot"); Assert.Equal(QuestUse.Done, quick.Fight.Hand(q, quick.Way(q, "run"), "osric_vane")); Assert.True(Quests.Choosing(quick.Life, q));
    }

    // ---- somebody comes along ------------------------------------------------------------------

    [Fact]
    public void SomebodyIsBroughtHome()
    {
        var p = new Played(); var q = p.Take("whole_road"); p.Fight.Arrive(q); Assert.Empty(q.Ways); p.Fight.SetOut(q); Assert.Equal(100, q.Health); p.Fight.Arrive(q); Assert.Equal(["road"], q.Ways); Assert.Equal(0, p.Life.Counter(Counters.PeopleProtected));
        var around = new Played(); q = around.Take("whole_road"); around.Fight.SetOut(q); around.Fight.CameBy(q, "mill_path"); around.Fight.Arrive(q); Assert.Equal(["mill"], q.Ways); Assert.Equal(1, q.Step);
    }

    [Fact]
    public void AnAttackOnThemCanEndIt()
    {
        var raider = new Foe { Def = Content.Creatures["goblin_raider"], Level = 1, Lf = 1, Hp = 10, MaxHp = 10 }; var p = new Played(); var q = p.Take("before_sun"); p.Fight.SetOut(q); Assert.True(p.Fight.StrikesCompanion(q, raider) > 0); p.Fight.Arrive(q); Assert.Equal(1, p.Life.Counter(Counters.PeopleProtected));
        var lost = new Played(); q = lost.Take("before_sun"); lost.Fight.SetOut(q); for (var i = 0; i < 100 && lost.Over.Count == 0; i++) lost.Fight.StrikesCompanion(q, raider); Assert.Equal(QuestEnding.Failed, Assert.Single(lost.Over).How); Assert.Equal(27, lost.With(Temple));
    }

    // ---- what it pays ----------------------------------------------------------------------------

    [Fact]
    public void AQuestPaysCoinStandingAndExperience()
    {
        var p = new Played(); var q = p.Take("fence"); var xp = p.Life.XpEarned; p.Fight.Use(q, p.Way(q, "turnips"), "far_meadow_edge"); Assert.Equal(xp, p.Life.XpEarned); Assert.Null(p.Fight.Choose(q, Def("third").Endings[0]));
        var end = p.Choose(q, "tell"); Assert.Equal((50, false, "tell"), (end.Coin, end.PaidToday, end.Ending)); Assert.Equal(150, p.Life.Belongings!.Coin); Assert.Equal(36, p.With(Crown)); Assert.Equal(33, p.With(Temple)); Assert.True(end.Earned!.Xp > 0);
        Assert.Equal(Def("fence").Steps[0].Ways[2].Tags.Concat(["honesty"]).Order(), p.Life.Lifetime.Where(t => t.Value > 0).Select(t => t.Key).Order()); Assert.Equal(15 * 1.25, p.Life.Lifetime["taming"], 9);   // a Human learns more from what is new
        Assert.Equal(5, People.Regard(p.Life, Content.People.ById["hollis_furrow"])); Assert.Equal(1, p.Life.Quests.Done["fence"]); Assert.Null(p.Fight.Choose(q, Def("fence").Endings[0]));
    }

    [Fact]
    public void AFactionPaysForOneQuestADay()
    {
        var p = new Played(); QuestResult Do(string id, string way, string ending, params string[] at) { var q = p.Take(id); foreach (var a in at) p.Fight.Use(q, p.Way(q, way), a); return p.Choose(q, ending); }
        Assert.Equal(50, Do("fence", "turnips", "tell", "far_meadow_edge").Coin); var second = Do("rent", "search", "name", "stook_wheat", "stook_barn", "stook_well"); Assert.Equal((0, true), (second.Coin, second.PaidToday)); Assert.Equal(42, p.With(Crown));
        Assert.Equal(50, Do("four_hundred", "search", "say", "fresh_grave", "gate_book", "shrine_step").Coin);   // the Temple's own purse
        p.Life.ClockMinutes += 40; Assert.Equal(50, Do("mill", "hide", "proof", "mill_flour", "mill_sails").Coin);
    }

    [Fact]
    public void AWayTheFactionLikesIsWorthMoreAndOneItPunishesLess()
    {
        var p = new Played(); p.Night = true; var q = p.Take("kettle"); p.Fight.Use(q, p.Way(q, "sneak"), "camp_kettle"); p.Choose(q, "brother"); Assert.Equal(30 + 6 * 1.5, p.With(Temple));
        q = p.Take("half_horse"); p.Life.Standings[Crown].Now = 30; p.Fight.Use(q, p.Way(q, "take"), "barn_saddle"); p.Choose(q, "percival"); Assert.Equal(33, p.With(Crown)); Assert.Equal(1, p.Life.Counter(Counters.LostThingsReturned));
    }

    [Fact]
    public void APromiseIsWorthMoreKeptAndCostsMoreBroken()
    {
        var p = new Played(); var q = p.Take("fence", promise: true); p.Fight.Use(q, p.Way(q, "turnips"), "far_meadow_edge"); p.Choose(q, "hide"); Assert.Equal(30 + 6 * 1.25, p.With(Crown)); Assert.Equal(1, p.Life.Counter(Counters.PromisesKept)); Assert.Equal(5 * 1.25, p.Life.Lifetime["honesty"], 9);
        var broke = new Played(); Assert.Equal(QuestEnding.Broken, broke.Fight.GiveUp(broke.Take("fence", promise: true))!.How); Assert.Equal(20, broke.With(Crown)); Assert.Equal(-3, People.Regard(broke.Life, Content.People.ById["hollis_furrow"]));
        var gave = new Played(); Assert.Equal(QuestEnding.Failed, gave.Fight.GiveUp(gave.Take("fence"))!.How); Assert.Equal(27, gave.With(Crown)); Assert.Equal(0, People.Regard(gave.Life, Content.People.ById["hollis_furrow"]));
        var gone = new Played(); Assert.Equal(QuestEnding.Impossible, gone.Fight.NoLongerPossible(gone.Take("fence", promise: true))!.How); Assert.Equal(30, gone.With(Crown));
    }

    [Fact]
    public void ARescueIsAMercyOnceADay()
    {
        var p = new Played(); p.Night = true; var q = p.Take("her_name"); p.Fight.Use(q, p.Way(q, "sneak"), "ruin_pen"); p.Choose(q, "both"); Assert.Equal(1, p.Life.Mercy); q = p.Take("wrong_cart"); p.Fight.Use(q, p.Way(q, "barrel"), "cart_barrel"); p.Choose(q, "singer"); Assert.Equal(1, p.Life.Mercy);
    }

    [Fact]
    public void AHeldQuestIsSavedInTheMiddle()
    {
        var p = new Played(); var q = p.Take("rent", promise: true); p.Fight.Use(q, p.Way(q, "search"), "stook_barn"); Quests.Board(p.Life, 5, 2, true); p.Life.Quests.Emptied.Add("third:raiders:1"); p.Life.Quests.Paid[Crown] = 3;
        var room = new MemoryStream(); SavedLife.Write(p.Life, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)); Assert.Equivalent(p.Life.Quests, back.Quests, strict: true);
        var on = new LiveCombat(Content, back, Content.Regions["sunfields"], new SavedLuck(1)); var held = back.Quests.Held[0]; foreach (var at in (string[])["stook_wheat", "stook_well"]) Assert.Equal(QuestUse.Done, on.Use(held, p.Way(held, "search"), at)); Assert.True(Quests.Choosing(back, held));
    }
}
