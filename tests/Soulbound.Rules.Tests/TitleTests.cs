using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Earning, showing, using and inheriting titles.</summary>
public class TitleTests
{
    private static ContentSet Content => TestData.Content;
    private static Foe Boar(int level) => Combat.MakeFoe(Content, Content.Creatures["dire_boar"], level);
    private static LiveCombat Fight(LifeState l, int seed = 1) { l.CurrentRegion = "sunfields"; return new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(seed)); }
    private static EncounterSummary Beat(LiveCombat f, int level) { var foe = Boar(level); foe.Hp = 0.01; f.Engage(foe); f.StartSwing(); f.SwingLands(foe); return f.Advance(1)!; }

    [Fact]
    public void AllTwentyThreeAreInTheData()
    {
        Assert.Equal([110, 111, 113, .. Enumerable.Range(488, 20)], Content.Titles.Values.Select(t => t.Number).Order());
        Assert.Equal(["oathbreaker", "wanted"], Content.Titles.Values.Where(t => t.Negative).Select(t => t.Id).Order());
    }

    [Theory]
    [InlineData(1, 3, false)]
    [InlineData(1, 4, true)]
    [InlineData(5, 7, false)]
    [InlineData(5, 8, true)]
    public void AGiantSlayerBeatsAFoeThreeLevelsAbove(int mine, int its, bool earned)
    {
        var l = TestData.NewLife(); l.LifeLevel = mine; var end = Beat(Fight(l), its);
        Assert.Equal(earned ? ["giant_slayer"] : [], end.NewTitles); Assert.Equal(earned ? "giant_slayer" : null, Titles.Shown(l));
        if (earned) Assert.Empty(Beat(Fight(l), its + 20).NewTitles);   // once
    }

    [Fact]
    public void AMonsterHunterNeedsThirtyKindsOfBeast()
    {
        var c = ContentSet.Load(TestData.DataDir); var l = LifeEngine.Create(c, c.Races["human"], 0);
        for (var i = 0; i < 30; i++) { c.Creatures[$"beast_{i}"] = new CreatureDef { Id = $"beast_{i}", Tags = ["beast"] }; if (i < 29) l.AddDistinct("species", $"beast_{i}"); }
        l.AddDistinct("species", "bandit"); Assert.Empty(Titles.AfterFight(l, [], 1)); l.AddDistinct("species", "beast_29"); Assert.Equal(["monster_hunter"], Titles.AfterFight(l, [], 1));
    }

    [Fact]
    public void OnlyTheTitleOnShowCounts()
    {
        var l = TestData.NewLife(); l.LifeLevel = 5; Titles.Earn(l, "giant_slayer"); Titles.Earn(l, "monster_hunter"); Assert.Equal("giant_slayer", Titles.Shown(l));
        var cap = 1 + TestData.Spec.PowerBudgets.PassiveBonusCap["title"]; Assert.Equal(cap, Titles.DamageMultiplier(l, Boar(6))); Assert.Equal(1, Titles.DamageMultiplier(l, Boar(5)));
        Assert.True(Titles.Show(l, "monster_hunter")); Assert.Equal(cap, Titles.DamageMultiplier(l, Boar(5))); Assert.False(Titles.Show(l, "founder"));
        double Dealt(bool titled) => Enumerable.Range(0, 400).Average(s => { var x = TestData.NewLife(); if (titled) Titles.Earn(x, "giant_slayer"); var f = Fight(x, s); var foe = Boar(2); f.StartSwing(); return f.SwingLands(foe); });
        Assert.InRange(Dealt(true) / Dealt(false), 1.045, 1.055);
    }

    [Fact]
    public void AMarkOfShameIsForcedOnDisplay()
    {
        var l = TestData.NewLife(); Titles.Earn(l, "giant_slayer"); Titles.Earn(l, "wanted"); Assert.Equal("wanted", Titles.Shown(l)); Assert.False(Titles.Show(l, "giant_slayer")); Assert.Equal(1, Titles.DamageMultiplier(l, Boar(9)));
        l.Titles.Remove("wanted"); Assert.Equal("giant_slayer", Titles.Shown(l));
        var d = new SoulInTheDrift(Content, new SoulRecord { Lives = 1, EssenceBank = 900 }, Shamed(), "dire_boar"); Assert.DoesNotContain(d.Offers, o => o.Imprint.Id == "wanted");
        static LifeState Shamed() { var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; Titles.Earn(l, "wanted"); return l; }
    }

    [Fact]
    public void OneTitleIsInheritedAndItCountsAsEarnedOnlyWhenEarned()
    {
        var soul = new SoulRecord { Lives = 1, EssenceBank = 1000 }; var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; Titles.Earn(l, "giant_slayer"); Titles.Earn(l, "monster_hunter");
        var d = new SoulInTheDrift(Content, soul, l, "dire_boar"); var before = d.EssenceLeft; Assert.True(d.Toggle(new(ImprintKind.TitleInheritance, "giant_slayer"))); Assert.Equal(TestData.Spec.Soul.ImprintCosts.TitleInheritance, before - d.EssenceLeft, 6);
        Assert.Equal(Refusal.OneTitle, d.Offers.Single(o => o.Imprint.Id == "monster_hunter").Refusal);
        var next = d.BeReborn(new Random(1), 0); Assert.Equal(["giant_slayer"], next.Titles); Assert.Empty(next.TitlesEarned); Assert.Equal("giant_slayer", Titles.Shown(next)); Assert.Equal(1, soul.LivesWithTitle["giant_slayer"]);
        next.CurrentRegion = "sunfields"; new SoulInTheDrift(Content, soul, next, "dire_boar").BeReborn(new Random(1), 0); Assert.Equal(1, soul.LivesWithTitle["giant_slayer"]);
        Assert.Empty(LifeEngine.Create(Content, Content.Races["human"], 0, soul).Titles);   // it ended with that life
        Assert.True(Titles.Earn(next, "giant_slayer")); Assert.Single(next.Titles);
    }

    [Fact]
    public void TheFirstDeathCanPayForATitle()
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; Titles.Earn(l, "giant_slayer"); var d = new SoulInTheDrift(Content, new SoulRecord(), l, "dire_boar"); var o = new Imprint(ImprintKind.TitleInheritance, "giant_slayer");
        Assert.True(d.Toggle(o)); Assert.True(d.Offers.Single(x => x.Imprint == o).Free);
    }

    [Fact]
    public void TheEulogyNamesTheBirthrightAndTheTitles()
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.Birthright = new BirthrightState { Id = "blink" }; Titles.Earn(l, "giant_slayer");
        var told = Eulogy.Tell(Content, l, "dire_boar"); Assert.Equal("You were born holding Blink.", told[1]); Assert.Contains("The world named you Giant Slayer.", told);
    }
}
