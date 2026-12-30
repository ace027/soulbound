using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The birthrights of the senses, of fate and of ways.</summary>
public partial class GiftPowersTests
{
    [Fact]
    public void EchoHearingHearsThroughWalls()
    {
        var one = With("echo_hearing").Now; Assert.Equal((Glimpse.Seen, Glimpse.Nothing, Glimpse.Nothing, Glimpse.Nothing), (one.Unveils("basic", 15, moves: true), one.Unveils("basic", 15.1, moves: true), one.Unveils("basic", 5), one.Unveils("basic", 5, body: false, moves: true)));
        Assert.Equal(Glimpse.Shimmer, one.Unveils("advanced", 5, moves: true));   // better hiding only gives itself away
        var both = With("echo_hearing", "keen_hearing").Now; Assert.Equal(Glimpse.Seen, both.Unveils("basic", 25, moves: true)); Assert.Equal(Glimpse.Nothing, both.Unveils("basic", 25.1, moves: true));
        var awake = Awake("echo_hearing").Now; Assert.Equal((Glimpse.Seen, Glimpse.Seen, Glimpse.Shimmer), (awake.Unveils("advanced", 15), awake.Unveils("basic", 15, moves: true), awake.Unveils("unique", 15)));
        Assert.Equal(Glimpse.Nothing, Other().Now.Unveils("basic", 1, moves: true)); Assert.Equal(Glimpse.Seen, With("echo_hearing", "keen_eye").Now.Unveils("basic", 5, body: false));   // what a skill sees stays
    }

    [Fact]
    public void LongMemoryShowsMore()
    {
        var one = With("old_soul").Now; Assert.Equal((6, 3), (one.HintsShown(3), Other().Now.HintsShown(3))); Assert.True(one.Hints(1, 100, .1)); Assert.False(one.Hints(0, 100, .1) || one.Hints(1, 0, .1) || Other().Now.Hints(9, 100, .1)); Assert.True(Other().Now.Hints(10, 100, .1));
        var awake = Awake("old_soul", "ember_bolt"); var here = new HashSet<string> { "ember_bolt", "gale_bolt", "backstab" }; Assert.False(one.AsksChronicle("backstab", here) || awake.Now.AsksChronicle("ember_bolt", here) || awake.Now.AsksChronicle("dual_wield", here)); Assert.Null(awake.Now.Told);
        Assert.True(awake.Now.AsksChronicle("backstab", here)); awake.Life.PlayMinutes += 5 * Day; Assert.False(awake.Now.AsksChronicle("gale_bolt", here)); Assert.Equal("backstab", awake.Now.Told);   // once in a life, and it stays readable
    }

    [Fact]
    public void WarningChillKnowsAnAmbush()
    {
        var s = C.Config.Spec.Stealth; Assert.Equal((s.DangerSenseSignSeconds, 3, s.DangerSenseSignSeconds, s.AmbushSignSeconds), (With("danger_sense").Now.AmbushSignSeconds, With("danger_sense", "danger_sense").Now.AmbushSignSeconds, Other("danger_sense").Now.AmbushSignSeconds, Other().Now.AmbushSignSeconds));
        Assert.True(Awake("danger_sense").Now.Warns(15)); Assert.False(Awake("danger_sense").Now.Warns(15.1) || With("danger_sense").Now.Warns(1) || Other("danger_sense").Now.Warns(1));
    }

    [Fact]
    public void AnAppraiserSeesWhatItIsWorth()
    {
        Assert.True(With("appraisers_eye").Now.Appraises && Other("appraisal").Now.Appraises && Awake("appraisers_eye").Now.SeesMaker); Assert.False(Other().Now.Appraises || With("appraisers_eye").Now.SeesMaker || Other("appraisal").Now.SeesMaker);
    }

    [Fact]
    public void TreasureNoseFindsTheRare()
    {
        var one = With("treasure_nose").Now; var bright = C.Materials.Values.Where(m => one.Glints(m, 20)).ToList(); Assert.Equal(["epic", "legendary", "rare"], bright.Select(m => m.Grade).Distinct().Order()); Assert.DoesNotContain(bright, m => m.Kind == "crystal"); Assert.Contains(bright, m => m.Kind == "herb");
        Assert.All(bright, m => Assert.False(one.Glints(m, 20.1) || Other().Now.Glints(m, 1))); Assert.True(one.Glints(20)); Assert.False(one.Glints(20.1) || Other().Now.Glints(1)); Assert.Null(one.ChestAlso("a", "crystal", new Random(1)));
        var awake = Awake("treasure_nose"); foreach (var (grade, best) in new[] { ("shard", "fine"), ("crystal", "rare"), ("heart", "epic") }) Assert.Equal(best, C.Materials[awake.Now.ChestAlso(grade, grade, new Random(1))!].Grade);
        awake.Life.PlayMinutes += 3 * Day; Assert.Null(awake.Now.ChestAlso("heart", "heart", new Random(1))); Assert.NotNull(awake.Now.ChestAlso("another", "heart", new Random(1))); Assert.Equal(4, awake.Record.Chests.Count);
    }

    [Fact]
    public void ASecondChanceIsTheSameRoll()
    {
        var one = With("second_chance"); Assert.Null(one.Now.TriesAgain(0, new Random(1))); Assert.Equal(1, one.Now.UsesLeft); Assert.True(one.Now.TriesAgain(1, new Random(1))); Assert.Null(one.Now.TriesAgain(1, new Random(1))); one.Life.PlayMinutes += Day; Assert.Equal(1, one.Now.UsesLeft);
        var worked = 0; for (var i = 0; i < 2000; i++) { one.Life.PlayMinutes += Day; if (one.Now.TriesAgain(.3, new Random(i)) == true) worked++; } Assert.InRange(worked, 520, 680);
        var three = Awake("second_chance").Now; for (var i = 0; i < 3; i++) Assert.NotNull(three.TriesAgain(.5, new Random(i))); Assert.Null(three.TriesAgain(.5, new Random(9))); Assert.Null(Other().Now.TriesAgain(1, new Random(1)));

        // Work that can be ruined, and work that can't.
        var smith = Awake("second_chance", "smithing"); var risky = C.Recipes.Values.First(r => r.Craft == "smithing" && Crafting.Risky(smith.Life, r)); var safe = C.Recipes.Values.First(r => r.Craft == "smithing" && !Crafting.Risky(smith.Life, r)); Assert.Equal((false, null), smith.Now.WorksAgain(safe, new Random(1))); Assert.Equal(3, smith.Now.UsesLeft);
        var ends = new List<string?>(); for (var i = 0; i < 400; i++) { if (i % 3 == 0) smith.Life.PlayMinutes += Day; var (tried, quality) = smith.Now.WorksAgain(risky, new Random(i)); Assert.True(tried); ends.Add(quality); }
        var ruined = Crafting.Chances(smith.Life, risky).Single(w => w.Quality is null).Chance; Assert.InRange(ends.Count(q => q is null) / 400.0, ruined - .07, ruined + .07); smith.Now.WorksAgain(risky, new Random(1)); smith.Now.WorksAgain(risky, new Random(1)); Assert.Equal((false, null), smith.Now.WorksAgain(risky, new Random(1)));
    }

    // ---- Crossroads ------------------------------------------------------------------------------------------

    private static (One One, LiveCombat Fight, HeldQuest Quest) AtBranch(string id, bool awake = true, bool promise = false, params string[] ways)
    {
        var one = Born("crossroads", awake, "human"); var l = one.Life; l.Belongings = new Belongings { Coin = 100 }; foreach (var f in l.Standings.Values) f.Now = 30; l.PlayMinutes = l.ClockMinutes = 10;
        var fight = new LiveCombat(C, l, C.Regions["sunfields"], new SavedLuck(1)); l.Quests.Board.Add(id); Assert.Equal(QuestUse.Done, fight.Take(C.Quests.ById[id], promise)); var q = Quests.Holds(l, id)!; q.Ways.AddRange(ways); q.Step = C.Quests.ById[id].Steps.Count; return (one, fight, q);
    }
    /// <summary>All that a choice can change of a life, as words.</summary>
    private static string All(LifeState l) => string.Join("\n", new[] { $"{l.Belongings!.Coin} {l.LifeLevel} {l.FormLevel} {l.FormXp:0.######} {l.XpEarned:0.######} {l.Mercy:0.######} {l.KindDay}" }
        .Concat(new[] { l.Current, l.Lifetime, l.Form, l.Counters }.SelectMany(t => t.Where(x => Math.Abs(x.Value) > 1e-9).OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value:0.######}")))
        .Concat(l.ContextsSeen.Where(x => x.Value > 0).OrderBy(x => x.Key).Select(x => $"{x}")).Concat(l.Standings.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value.Now:0.######} {x.Value.Changed:0.######} {x.Value.Hurt} {x.Value.Grudge}"))
        .Concat(l.People.Where(p => p.Value.Memories.Count > 0).Select(p => $"{p.Key} {p.Value.Memories.Count}")).Concat(l.Quests.Done.Select(x => $"{x}")).Concat(l.Quests.Paid.Select(x => $"{x}")).Concat(l.Quests.Held.Select(q => $"{q.Id} {q.Step} {string.Join(",", q.Ways)}")).Concat(l.Belongings.Goods.OrderBy(x => x.Key).Select(x => $"{x}")));

    [Fact]
    public void CrossroadsShowsWhereEachWayLeads()
    {
        foreach (var def in C.Quests.Quests.Where(q => q.Endings.Count > 0 && !q.Raid))
        {
            var ways = def.Steps.Select(s => s.Ways[0].Id).ToArray(); var (seer, _, held) = AtBranch(def.Id, false, true, ways); var shown = seer.Now.Branches(held); Assert.Equal(def.Endings.Select(e => e.Id), shown.Select(v => v.Ending.Id));
            // What it shows is what each of them does.
            foreach (var v in shown)
            {
                var (other, fight, q) = AtBranch(def.Id, false, true, ways); var was = other.Life.Standings.ToDictionary(s => s.Key, s => s.Value.Now); var end = fight.Choose(q, v.Ending)!; Assert.Equal(end.Coin, v.Coin); Assert.Equal(v.Standing, other.Life.Standings[v.Faction].Now - was[v.Faction], 9);
                Assert.Equal(v.Up.Append(v.Faction).Order(), other.Life.Standings.Where(s => s.Value.Now > was[s.Key]).Select(s => s.Key).Order()); Assert.Equal(v.Down.Order(), other.Life.Standings.Where(s => s.Value.Now < was[s.Key]).Select(s => s.Key).Order());
            }
        }
        var early = AtBranch("fence", false, false, "turnips"); early.Quest.Step = 0; Assert.Empty(early.One.Now.Branches(early.Quest)); early.Quest.Step = 1; Assert.Equal(2, early.One.Now.Branches(early.Quest).Count); early.One.Life.Birthright = new BirthrightState { Id = "rewind" }; Assert.Empty(early.One.Now.Branches(early.Quest));
    }

    [Fact]
    public void AChoiceCanBeTakenBackWhole()
    {
        foreach (var (id, ways) in new[] { ("fence", new[] { "turnips" }), ("her_name", ["sneak"]), ("wrong_cart", ["spare"]) })
        {
            var (one, fight, q) = AtBranch(id, true, true, ways); var l = one.Life; var def = C.Quests.ById[id]; var before = All(l); Assert.Equal(QuestUse.NotHere, one.Now.TakesBack());
            var first = one.Now.Decides(q, () => fight.Choose(q, def.Endings[0]))!; Assert.True(first.Coin > 0 && l.XpEarned > 0); Assert.NotEqual(before, All(l)); Assert.Null(Quests.Holds(l, id)); Assert.Equal(QuestUse.Done, one.Now.MayTakeBack());
            Assert.Equal(QuestUse.Done, one.Now.TakesBack()); Assert.Equal(before, All(l)); Assert.Equal(QuestUse.NotHere, one.Now.TakesBack());
            // The other way pays as if it had been the first, and that one stays.
            var second = one.Now.Decides(q, () => fight.Choose(q, def.Endings[1]))!; Assert.Equal((first.Coin, false, def.Endings[1].Id), (second.Coin, second.PaidToday, second.Ending)); Assert.Equal(QuestUse.NotHere, one.Now.MayTakeBack());
        }
    }

    [Fact]
    public void WhatWasSpentCantBeTakenBack()
    {
        (One One, LiveCombat Fight, HeldQuest Quest) Chosen(bool awake = true) { var x = AtBranch("fence", awake, false, "turnips"); Assert.NotNull(x.One.Now.Decides(x.Quest, () => x.Fight.Choose(x.Quest, C.Quests.ById["fence"].Endings[0]))); return x; }
        var poor = Chosen().One; poor.Life.Belongings!.Coin = 49; Assert.Equal(QuestUse.NoCoin, poor.Now.TakesBack()); poor.Life.Belongings.Coin = 50; Assert.Equal(QuestUse.Done, poor.Now.TakesBack()); Assert.Equal(0, poor.Life.Belongings.Coin);
        var late = Chosen().One; late.Life.PlayMinutes += Day; Assert.Equal(QuestUse.TooLate, late.Now.TakesBack()); var grown = Chosen().One; grown.Life.Evolutions++; Assert.Equal(QuestUse.TooLate, grown.Now.TakesBack()); Assert.Equal(QuestUse.NotHere, Chosen(false).One.Now.TakesBack());
        var full = Chosen().One; for (var i = 0; i < C.Quests.Rules.Held; i++) full.Life.Quests.Held.Add(new HeldQuest { Id = "third" }); Assert.Equal(QuestUse.Full, full.Now.TakesBack());
        // Something in the bag that the choice paid has to be there as well.
        var (one, fight, q) = AtBranch("fence", true, false, "turnips"); var own = one.Life.Belongings!; own.Goods["iron"] = 1; one.Now.Decides(q, () => { own.Goods["iron"] += 2; return fight.Choose(q, C.Quests.ById["fence"].Endings[0]); });
        own.Goods["iron"] = 1; Assert.Equal(QuestUse.NotEnough, one.Now.TakesBack()); own.Goods["iron"] = 3; Assert.Equal(QuestUse.Done, one.Now.TakesBack()); Assert.Equal(1, own.Goods["iron"]);
        // A level that the choice gave goes too, and one that came later by other deeds doesn't.
        var (up, on, held) = AtBranch("fence", true, false, "turnips"); var l = up.Life; l.FormXp = Formulas.XpToNextLevel(C.Config.Spec.Levels, l.FormLevel) - 1; var level = l.LifeLevel; up.Now.Decides(held, () => on.Choose(held, C.Quests.ById["fence"].Endings[0])); Assert.True(l.LifeLevel > level); Assert.Equal(QuestUse.Done, up.Now.TakesBack()); Assert.Equal(level, l.LifeLevel); Assert.Equal(Formulas.XpToNextLevel(C.Config.Spec.Levels, l.FormLevel) - 1, l.FormXp, 6);
    }
}
