using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Raids on Dawnwick and lessons (Numbers tab, Quests and raids, and Reputation values; Factions tab, Raids and Lessons).</summary>
public class RaidTests
{
    private const string Crown = "the_crown";
    private static RaidRules Rules => Content.Quests.Rules.Raids;
    private static LiveCombat Play(LifeState l, ulong luck = 1) => new(Content, l, Content.Regions["sunfields"], new SavedLuck(luck));
    private static Foe Raider(string id) { var t = Config.Assumed.Combat.CreatureTiers[Content.Creatures[id].Tier]; return new Foe { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = t.Hp, MaxHp = t.Hp, Armor = t.Armor, Raids = true }; }
    private static List<Foe> Foes(Raid raid) => [.. raid.Foes.Select(Raider)];
    private static void Hit(LiveCombat f, Foe foe) { while (foe.Alive) { if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.1); } }

    [Fact]
    public void EverySecondDayAndEveryTenthByAChampion()
    {
        Assert.Equal([1, 3, 5, 7, 9, 11, 13, 15, 17, 19], Enumerable.Range(0, 20).Where(d => Raids.On(Content, d))); Assert.Equal([9, 19], Enumerable.Range(0, 20).Where(d => Raids.ByAChampion(Content, d)));
        for (var d = 1; d < 60; d += 2) { Assert.InRange(Raids.Hour(Content, 7, d), Rules.Hours[0], Rules.Hours[1]); Assert.Equal(3, Raids.Hour(Content, 7, d) - Raids.BellHour(Content, 7, d), 9); Assert.Equal(Raids.Hour(Content, 7, d), Raids.Hour(Content, 7, d)); }
    }

    [Fact]
    public void SixToTenAndALeaderForTheStrong()
    {
        var young = NewLife(); var grown = NewLife(); grown.Stage = 3; var sizes = new HashSet<int>();
        for (var d = 1; d < 200; d += 2)
        {
            Raid a = Raids.Of(young, 3, d), b = Raids.Of(grown, 3, d); var mighty = d % 10 == 9; var n = a.Foes.Count(f => Content.Creatures[f].Tier == "lesser"); sizes.Add(n); Assert.InRange(n, 6, 10);
            Assert.Equal(mighty ? n + 1 : n, a.Foes.Count); Assert.Equal(n + 1, b.Foes.Count); Assert.Equal(mighty ? "champion" : "elite", Content.Creatures[b.Foes[^1]].Tier); Assert.Equal(mighty, a.ByAChampion);
        }
        Assert.Equal(5, sizes.Count);
    }

    /// <summary>Nobody helps: each guard and each raider strikes at the pace of any creature, the guards at the nearest, the raiders at whoever is still up.</summary>
    [Theory]
    [InlineData(1)] [InlineData(3)] [InlineData(9)] [InlineData(19)]
    public void TheGuardsWinAlone(int day)
    {
        for (var luck = 1UL; luck <= 20; luck++)
        {
            var l = NewLife(); l.Stage = 4; var f = Play(l, luck); var raid = f.BeginRaid(luck, day); var foes = Foes(raid); var rounds = 0;
            for (; foes.Exists(x => x.Alive); rounds++)
            {
                Assert.True(rounds < 2000); for (var g = 0; g < raid.Guards.Length; g++) if (foes.Find(x => x.Alive) is { } foe) f.GuardStrikes(g, foe);
                foreach (var foe in foes.Where(x => x.Alive)) f.StrikesGuard(foe, Array.FindIndex(raid.Guards, g => g > 0));
            }
            Assert.Contains(raid.Guards, g => g > 0); var end = f.EndRaid(foes)!; Assert.False(end.Defended); Assert.Equal(0, end.Share, 6); Assert.Equal(10, Reputation.Of(l, Crown)); Assert.Equal(day, l.Quests.LastRaid); Assert.Null(l.Quests.Raid);
        }
    }

    [Fact]
    public void AShareOfTheWorkMakesADefender()
    {
        var l = NewLife(); var f = Play(l); var raid = f.BeginRaid(1, 1); var foes = Foes(raid); Hit(f, foes[0]); Assert.Equal(5, f.RaidShare(foes), 6);   // all of the work so far, among five
        foreach (var foe in foes.Skip(1)) while (foe.Alive) f.GuardStrikes(0, foe);
        var end = f.EndRaid(foes)!; Assert.Equal(5.0 / foes.Count, end.Share, 6); Assert.True(end.Defended); Assert.Equal(1, l.Counter(Counters.TownsDefended)); Assert.Equal(25, Reputation.Of(l, Crown)); Assert.Equal(0, l.Mercy);
    }

    /// <summary>What hides the player from a raider is about the player alone. The guards go on striking, and so do those who see them.</summary>
    [Fact]
    public void HidingFromRaidersDoesNotStopTheGuards()
    {
        foreach (var potion in new[] { "unseen", "smoke_bomb" })
        {
            var l = NewLife(); l.Belongings = new Belongings(); l.Belongings.Goods[potion] = 1; var f = Play(l); var raid = f.BeginRaid(1, 1); var foe = Raider("goblin_raider"); f.Engage(foe);
            Assert.Equal(ItemUse.Done, f.Use(potion, _ => [foe])); f.Advance(1.2); Assert.False(f.Sees(foe)); Assert.True(f.InFight);
            Assert.True(f.StrikesGuard(foe, 0) > 0); Assert.True(f.GuardStrikes(0, foe) > 0); Assert.Equal(0, raid.ByPlayer);
        }
    }

    [Fact]
    public void ASleepingRaiderHarmsNobodyUntilAGuardWakesIt()
    {
        var l = NewLife(); var f = Play(l); var raid = f.BeginRaid(1, 1); var foe = Raider("goblin_raider"); foe.Hp = 500; Assert.True(f.Inflict(foe, "sleep"));
        Assert.Equal(0, f.StrikesGuard(foe, 0)); Assert.Equal(1, raid.Guards[0]); Assert.True(f.GuardStrikes(0, foe) > 0); Assert.Equal(0, f.HelplessFor(foe)); Assert.True(f.StrikesGuard(foe, 0) > 0);
    }

    [Fact]
    public void ARaiderBroughtLowByAGuardChoosesAtThePlayersNextBlow()
    {
        int gaveUp = 0, on = 0;
        for (var n = 1UL; n <= 200; n++)
        {
            var l = NewLife(); l.CurrentRegion = "sunfields"; l.Belongings = new Belongings(); var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new SavedLuck(n)); f.BeginRaid(1, 1); var told = 0; f.FightsOn += _ => told++;
            var foe = new Foe { Def = Content.Creatures["goblin_raider"], Level = 1, Lf = 1, Hp = 200.5, MaxHp = 1000, Raids = true }; f.Engage(foe);
            Assert.True(f.GuardStrikes(0, foe) > 0); Assert.True(foe.Hp < 200); Assert.False(foe.GaveUp); Assert.Equal(0, told);   // never to a guard
            Once(f, foe); if (foe.GaveUp) { gaveUp++; continue; }
            Assert.Equal(1, told); on++; Once(f, foe); Assert.False(foe.GaveUp); Assert.Equal(1, told);
        }
        Assert.InRange(on, 40, 80); Assert.Equal(200, gaveUp + on);
        static void Once(LiveCombat f, Foe foe) { for (var i = 0; i < 100 && f.CurrentSwing is null && f.StartSwing() is null; i++) f.Advance(0.1); f.SwingLands(foe); f.Advance(1); }
    }

    [Fact]
    public void WhoeverWasAwayHasNotDefendedIt()
    {
        var l = NewLife(); var f = Play(l); var foes = Foes(f.BeginRaid(1, 1)); foreach (var foe in foes) Hit(f, foe); f.AwayFromRaid(); Assert.False(f.EndRaid(foes)!.Defended); Assert.Equal(0, l.Counter(Counters.TownsDefended));
    }

    [Fact]
    public void DressingWoundsIsWorkToo()
    {
        var l = NewLife(); l.Belongings = new Belongings(); l.Belongings.Goods["bandage"] = 20; var f = Play(l); var raid = f.BeginRaid(1, 9); var foes = Foes(raid); Assert.Equal(QuestUse.NotHere, f.DressWounds(0));
        for (var i = 0; i < 40; i++) { f.StrikesGuard(foes[0], 0); f.StrikesGuard(foes[^1], 0); } while (raid.Guards[0] < 0.95 && l.Belongings.Goods.ContainsKey("bandage")) Assert.Equal(QuestUse.Done, f.DressWounds(0));
        Assert.True(raid.ByPlayer > 0); foreach (var foe in foes.SkipLast(1)) while (foe.Alive) f.GuardStrikes(1, foe); foes[^1].Hp = 0; raid.ByGuards = 100;   // as if the Champion had been sent off early
        Assert.True(f.RaidShare([]) > 0.5); foes.Clear(); var end = f.EndRaid(foes)!; Assert.True(end.Defended); Assert.Equal(5, l.Mercy);   // saved from a Champion, and nobody killed
    }

    [Fact]
    public void ABlowStoppedCounts()
    {
        var l = NewLife(); var f = Play(l); var raid = f.BeginRaid(1, 1); var foe = Raider("goblin_raider"); f.Engage(foe); f.Advance(2); f.RaiseGuard(); f.Advance(0.05); f.FoeStrikes(foe, reaches: true); Assert.Equal(4, raid.ByPlayer, 6);
        var other = Play(NewLife()); foe = new Foe { Def = foe.Def, Level = 1, Lf = 1, Hp = 30, MaxHp = 30 }; raid = other.BeginRaid(1, 1); other.Engage(foe); other.Advance(2); other.RaiseGuard(); other.FoeStrikes(foe, reaches: true); Assert.Equal(0, raid.ByPlayer);
    }

    [Fact]
    public void TheBellsQuestIsDoneByDefending()
    {
        var l = NewLife(); l.Standings[Crown].Now = 30; l.Quests.Board.Add("bell"); var f = Play(l); Assert.Equal(QuestUse.Done, f.Take(Content.Quests.ById["bell"], false)); var foes = Foes(f.BeginRaid(1, 1)); foreach (var foe in foes) Hit(f, foe);
        for (var i = 0; i < 200 && f.InFight; i++) f.Advance(0.1); Assert.True(f.EndRaid(foes)!.Defended); var q = Assert.Single(l.Quests.Held); Assert.Equal(["fight"], q.Ways); f.Choose(q, Content.Quests.ById["bell"].Endings[1]); Assert.Equal(45 + 6 * 1.5, Reputation.Of(l, Crown), 9);
    }

    // ---- lessons -------------------------------------------------------------------------------

    private static PersonDef Teacher(string skill) => Content.People.People.Single(p => p.Teaches.Contains(skill));
    private static LifeState Pupil(int coin = 60) { var l = NewLife(); l.Belongings = new Belongings { Coin = coin }; foreach (var s in l.Standings.Values) s.Now = 30; return l; }

    [Fact]
    public void ALessonCostsCoinAndTrust()
    {
        var l = Pupil(); var f = Play(l); var corwin = Teacher("parry"); Assert.Equal(LessonUse.NotTaught, f.MayLearn(corwin, "danger_sense")); l.Standings[Crown].Now = 19; Assert.Equal(LessonUse.Standing, f.MayLearn(corwin, "parry")); l.Standings[Crown].Now = 20;
        l.Belongings!.Coin = 49; Assert.Equal(LessonUse.NoCoin, f.Learn(corwin, "parry")); l.Belongings.Coin = 60; Assert.Equal(LessonUse.Done, f.Learn(corwin, "parry")); Assert.Equal(10, l.Belongings.Coin); Assert.DoesNotContain("parry", l.Skills.Keys);
        Assert.Equal(LessonUse.OneAtATime, f.MayLearn(Teacher("danger_sense"), "danger_sense")); Assert.Equal("parry", Assert.Single(f.NearlyEarned(3)).Skill.Id);   // shown from the first moment on
    }

    [Fact]
    public void DeedsCountAQuarterMoreForADay()
    {
        var l = Pupil(); var f = Play(l); l.Bump(Counters.BlocksMade, 10); f.Learn(Teacher("parry"), "parry"); var parry = Content.Skills["parry"]; Assert.Equal((10, 50), f.Toward(parry)); l.Bump(Counters.BlocksMade, 8); Assert.Equal((20, 50), f.Toward(parry));
        f.Advance(40 * 60 + 1); Assert.Null(l.Lesson); Assert.Equal((20, 50), f.Toward(parry)); l.Bump(Counters.BlocksMade, 8); Assert.Equal((28, 50), f.Toward(parry));
        l.Bump(Counters.BlocksMade, 21.9); LifeEngine.CheckUnlocks(l); Assert.DoesNotContain("parry", l.Skills.Keys); l.Bump(Counters.BlocksMade, 0.1); Assert.Contains("parry", LifeEngine.CheckUnlocks(l));
    }

    [Fact]
    public void AffinityCountsMoreWhileTheLessonRuns()
    {
        var l = Pupil(); var f = Play(l); l.Current["light"] = 20; f.Learn(Teacher("light_flare"), "light_flare"); l.Current["light"] = 60; var flare = Content.Skills["light_flare"]; Assert.Equal((70, 75), f.Toward(flare));   // a Human needs a quarter less
        Assert.Equal("light_flare", f.NearlyEarned(1)[0].Skill.Id);
        l.Current["light"] = 64; Assert.Contains("light_flare", LifeEngine.CheckUnlocks(l)); f.Advance(0.1); Assert.Null(l.Lesson);
    }
}
