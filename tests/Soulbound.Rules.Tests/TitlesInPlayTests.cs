namespace Soulbound.Rules.Tests;

/// <summary>Titles in the played game: what earns them there, and where their bonus counts. The rules themselves are in TitleTests.</summary>
public class TitlesInPlayTests
{
    private static ContentSet Content => TestData.Content;
    private const string Crown = Reputation.TownRuler;
    private static LifeState Life(string? title = null) { var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 60; l.Hp = LifeEngine.Derive(l).MaxHp; if (title is not null) Titles.Earn(l, title); return l; }
    private static LiveCombat Play(LifeState l, List<string> told, int seed = 1) { var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(seed)); f.Titled += told.Add; return f; }
    private static EncounterSummary Beat(LiveCombat f, string kind) { var foe = Combat.MakeFoe(Content, Content.Creatures[kind], 5); foe.Hp = 0.01; f.Engage(foe); f.StartSwing(); f.SwingLands(foe); return f.Advance(1)!; }

    [Fact]
    public void ThreeDragonkinInThreeFightsMakeAWyrmHunter()
    {
        var told = new List<string>(); var f = Play(Life(), told); Assert.Empty(Beat(f, "cave_drake").NewTitles); f.Advance(5); Assert.Empty(Beat(f, "cave_drake").NewTitles); f.Advance(5); Assert.Empty(told);
        Assert.Equal(["wyrm_hunter"], Beat(f, "wyvern").NewTitles); Assert.Equal(["wyrm_hunter"], told); Assert.Equal("wyrm_hunter", Titles.Shown(f.Life));   // told once
    }

    [Fact]
    public void ALifeFromBeforeKeepsTheKindsItHasSlain()
    {
        var l = Life(); foreach (var id in (string[])["cave_drake", "wyvern", "dire_boar"]) l.AddDistinct("species", id);
        var saved = SavedLifeTests.Bytes(l); Assert.Equal(0, SavedLifeTests.Again(saved).Counter(Titles.Slain("dragonkin")));   // one of today counts for itself
        Titles.Remember(l); Titles.Remember(l); Assert.Equal(2, l.Counter(Titles.Slain("dragonkin"))); Assert.Equal(["wyrm_hunter"], Beat(Play(l, []), "cave_drake").NewTitles);
    }

    [Fact]
    public void OnlyBreathIsWeakerForAWyrmHunter()
    {
        double Took(string? title, bool breath) { var f = Play(Life(title), []); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; var drake = Combat.MakeFoe(Content, Content.Creatures["fire_drake"], 5); f.Engage(drake); f.Advance(1.5); return f.FoeStrikes(drake, true, melee: false, breath: breath)!.Value.Damage; }
        Assert.True(Took(null, true) > 0); Assert.Equal(0.95, Took("wyrm_hunter", true) / Took(null, true), 9); Assert.Equal(Took(null, false), Took("wyrm_hunter", false), 9);
        Assert.Equal(Took(null, true), Took("beloved", true), 9);
    }

    [Fact]
    public void AMonsterHunterFindsMaterialsMoreOften()
    {
        int Found(double times) { var luck = new SavedLuck(5); var boar = Content.Creatures["dire_boar"]; return Enumerable.Range(0, 40000).Count(_ => Loot.From(Content, boar, luck, times).Goods.ContainsKey(boar.Drops!)); }
        var plain = Found(1); Assert.InRange(Found(Titles.LootChance(Life("monster_hunter"), Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1))) / (double)plain, 1.02, 1.08); Assert.Equal(plain, Found(Titles.LootChance(Life("monster_hunter"), Combat.MakeFoe(Content, Content.Creatures["bandit"], 1))));
    }

    [Fact]
    public void TheBelovedGainMoreAndLoseNoMore()
    {
        Dictionary<string, double> By(string? title, double by) { var l = Life(title); foreach (var s in l.Standings.Values) s.Now = 0; return Reputation.Deed(l, Crown, by).ToDictionary(c => c.Faction, c => c.By); }
        foreach (var by in (double[])[10, -10]) { var plain = By(null, by); var more = By("beloved", by); Assert.Equal(plain.Keys, more.Keys); Assert.Contains(plain.Values, v => v > 0); Assert.All(plain, p => Assert.Equal(p.Value > 0 ? p.Value * 1.05 : p.Value, more[p.Key], 9)); }
        Assert.Contains(By(null, 10).Values, v => v < 0);   // so a loss that comes with a gain was looked at as well
        var near = Life("beloved"); var r = Content.Factions.Rules; near.Standings[Crown].Now = r.SmallUpTo - 0.1; Reputation.SmallDeed(near, Crown); Assert.Equal(r.SmallUpTo, near.Standings[Crown].Now, 9);   // small deeds take nobody farther than before
    }

    [Fact]
    public void AStandingEarnsBelovedAndBringsAndEndsTheMarkOfTheHunted()
    {
        var told = new List<string>(); var l = Life("giant_slayer"); var f = Play(l, told); f.Watched = () => true; var r = Content.Factions.Rules; f.Advance(0.1); Assert.Empty(told);
        foreach (var id in Content.Factions.Factions.Where(x => x.Id != Crown).Select(x => x.Id).Take(3)) l.Standings[id].Now = r.Honored + 10;
        l.Standings[Crown].Now = r.Hunted + 1; var guard = Combat.MakeFoe(Content, Content.Creatures["bandit"], 1); guard.Side = Crown; Reputation.Deed(l, Crown, -10); Assert.True(Reputation.Bounty(l, Crown) > 0); f.StartSwing(); f.SwingLands(guard);
        Assert.Contains("wanted", told); Assert.Contains("beloved", told); Assert.Equal(2, told.Count); Assert.Equal("wanted", Titles.Shown(l)); Assert.Equal(1, Titles.StandingGain(l));   // while the mark is on show, no other title helps
        Reputation.PayBounty(l, Crown); Assert.True(Titles.Marks(l)); Assert.Equal("giant_slayer", Titles.Shown(l));
    }

    [Fact]
    public void WhoeverWasHuntedWhenTheGameLearnedOfItIsMarkedAtOnce()
    {
        var l = Life(); l.Standings[Crown].Now = Content.Factions.Rules.Hunted; var told = new List<string>(); var f = Play(l, told); f.Advance(0.1); f.Advance(0.1); Assert.Equal(["wanted"], told); Assert.Empty(l.TitlesEarned);
        told.Clear(); f = Play(SavedLifeTests.Again(SavedLifeTests.Bytes(l)), told); f.Advance(0.1); Assert.Empty(told); Assert.Equal("wanted", Titles.Shown(f.Life));   // it is told only once
    }

    // ---- what the soul writes down ----

    [Fact]
    public void TheDriftCountsWhatALifeAddsAndGivesNothingYet()
    {
        var soul = new SoulRecord(); var days = Content.Soul.LifeCountsAfterDays * SoulQuests.DayMinutes(Content);
        for (var n = 1; n <= 12; n++)
        {
            var l = Life("giant_slayer"); l.PlayMinutes = n == 12 ? days - 1 : days; l.Counters[Counters.Kills] = 1; l.Skills["parry"] = new SkillState { Id = "parry" };
            _ = new SoulInTheDrift(Content, soul, l, "dire_boar"); soul = SavedSoul.Read(Content, SavedSoul.Write(Content, soul)); Assert.Equal(n, soul.Story.CountedLives);
        }
        Assert.Equal(11, soul.Story.Tally[SoulTally.Lives].Values.Sum()); Assert.Equal(11, soul.Story.Tally[SoulTally.Titles]["giant_slayer"]); Assert.Contains("parry", soul.Story.Known);   // a life of a few minutes doesn't count, but its skills do
        Assert.Empty(soul.Story.Done); Assert.Empty(soul.Story.Skills); Assert.Equal(0, soul.Depth);
        var last = Life(); last.PlayMinutes = days; SoulEngine.EndLife(Content, soul, last, null); Assert.Contains("the_long_road", SoulQuests.End(soul, soul.Story, last, new()).Select(q => q.Id));   // what is full by then is finished then
    }

    [Fact]
    public void ASoulFromBeforeKeepsItsCodexAndNothingElse()
    {
        var soul = new SoulRecord { Lives = 7 }; soul.Codex.UnionWith(["parry", Content.RaceSkills.Skills[0].Id]); soul.LivesWithTitle["giant_slayer"] = 5; soul.DeathsByType["fire"] = 3; SavedStory.Begin(Content, soul);
        Assert.Equal(["parry"], soul.Story.Known); Assert.Equal(7, soul.Story.CountedLives); Assert.Empty(soul.Story.Tally);   // how long those lives lasted, nobody knows any more
    }
}
