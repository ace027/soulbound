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

    /// <summary>In a shared world. Whoever has left the fight by then is paid in another way, so both are looked at.</summary>
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(2, false, false)]
    [InlineData(2, true, false)]
    public void WhatIsWonTogetherIsNoDeedDoneAlone(int players, bool left, bool earned)
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(1)) { Shared = new SharedFight() }; var foe = Boar(l.LifeLevel + 3); var most = foe.Hp; foe.Hp = 0.01; if (!left) { f.Engage(foe); f.StartSwing(); f.SwingLands(foe); } else foe.Hp = 0;
        var paid = f.Beaten(foe, most / players, players > 1 ? most / 2 : 0, players, new Find()); if (left) Assert.NotNull(paid); else { Assert.Null(paid); paid = f.Advance(1); }
        Assert.Equal(1, l.Counter(Counters.Kills)); Assert.Equal(earned ? ["giant_slayer"] : [], paid!.NewTitles);
    }

    [Fact]
    public void AMonsterHunterNeedsSixKindsOfBeast()
    {
        var beasts = Content.Creatures.Values.Where(c => c.Tags.Contains("beast")).Select(c => c.Id).Order(StringComparer.Ordinal).Take(6).ToList(); var l = TestData.NewLife();
        foreach (var id in beasts.Take(5)) l.AddDistinct("species", id); l.AddDistinct("species", "bandit"); Assert.Empty(Titles.AfterFight(l, [], 1));
        l.AddDistinct("species", beasts[5]); Assert.Equal(["monster_hunter"], Titles.AfterFight(l, [], 1));
    }

    [Fact]
    public void NoWorldMakesATitleImpossible()
    {
        var needed = new HashSet<int>();
        for (ulong seed = 0; seed < 400; seed++)
        {
            var world = Content.Lands.Facts(seed); var lives = WorldDeeds.Creatures(Content, world); Assert.DoesNotContain(lives, c => c.IsBoss); Assert.Contains(lives, c => c.Family == "dragonkin");
            var beasts = lives.Count(c => c.Tags.Contains("beast")); var need = WorldDeeds.Needs(Content, world, 6, c => c.Tags.Contains("beast")); Assert.InRange(beasts, 2, 12); Assert.Equal(Math.Min(6, beasts), need); needed.Add(need);
        }
        Assert.Contains(6, needed); Assert.Contains(needed, n => n < 6);   // some worlds do have fewer
        var poor = Enumerable.Range(0, 400).Select(s => (ulong)s).First(s => WorldDeeds.Needs(Content, Content.Lands.Facts(s), 6, c => c.Tags.Contains("beast")) < 6);
        var l = TestData.NewLife(); l.World = new LifeWorld(poor, WorldGround.Version); var all = WorldDeeds.Creatures(Content, Content.Lands.Facts(poor)).Where(c => c.Tags.Contains("beast")).Select(c => c.Id).ToList();
        foreach (var id in all.SkipLast(1)) l.AddDistinct("species", id); Assert.Empty(Titles.AfterFight(l, [], 1)); l.AddDistinct("species", all[^1]); Assert.Equal(["monster_hunter"], Titles.AfterFight(l, [], 1));
        Assert.Equal(1, WorldDeeds.Needs(Content, Content.Lands.Facts(0), 6, _ => false));   // nothing is ever earned by doing nothing
    }

    [Fact]
    public void WhatWaitsIsListed()
    {
        Assert.Equal(["dungeon_lord", "founder", "friend_of_the_forest", "keeper_of_the_wellspring", "kingbreaker", "mentor", "peacebringer"], Content.Titles.Values.Where(t => t.Waits is not null).Select(t => t.Id).Order());
        Assert.All(Content.Titles.Values, t => Assert.True(t.Waits is null == t.EarnedBy is not null));
    }

    private static Foe Of(string creature, int level = 40) => Combat.MakeFoe(Content, Content.Creatures[creature], level);
    private static LifeState Titled(string id) { var l = TestData.NewLife(); l.LifeLevel = 60; Titles.Earn(l, id); return l; }

    [Theory]
    [InlineData("riftborn", "riftcloser")]
    [InlineData("storm_king", "stormbreaker")]
    [InlineData("bone_regent", "regents_bane")]
    [InlineData("ashen_wyrm", "wyrmbane")]
    [InlineData("hollow_titan", "titanfeller")]
    [InlineData("drowned_leviathan", "leviathans_end")]
    [InlineData("wild_hunt", "rider_of_the_hunt")]
    [InlineData("warlord_of_ten_banners", "bannerbreaker")]
    public void ABossGivesItsTitleToEverybodyWhoFought(string boss, string title)
    {
        LifeState[] party = [TestData.NewLife(), TestData.NewLife()]; var foe = Of(boss, 65);
        foreach (var l in party) { Assert.Equal([title], Titles.Fought(l, [foe])); Assert.Empty(Titles.Fought(l, [foe])); Assert.Equal(title, Titles.Shown(l)); }
    }

    [Fact]
    public void AWyrmHunterSlaysThreeDragonkinOfAnyKind()
    {
        var l = TestData.NewLife(); Assert.Empty(Titles.Fought(l, [Of("cave_drake"), Of("bandit")])); Assert.Empty(Titles.Fought(l, [])); Assert.Empty(Titles.Fought(l, [Of("cave_drake")]));
        Assert.Equal(["wyrm_hunter"], Titles.Fought(l, [Of("wyvern")])); Assert.Equal(["wyrm_hunter"], Titles.Fought(TestData.NewLife(), [Of("wyvern"), Of("wyvern"), Of("fire_drake")]));
    }

    [Fact]
    public void TheBelovedAreHonoredByThreeAtOnce()
    {
        var l = TestData.NewLife(); var r = Content.Factions.Rules; var ids = Content.Factions.Factions.Select(f => f.Id).Take(3).ToList(); foreach (var id in ids) l.Standings[id] = new Standing { Now = r.Honored };
        l.Standings[ids[2]].Now = r.Honored - 1; Assert.Empty(Titles.InStanding(l)); l.Standings[ids[2]].Now = r.Honored; Assert.Equal(["beloved"], Titles.InStanding(l)); Assert.Empty(Titles.InStanding(l));
    }

    [Fact]
    public void OtherSystemsTellTheRest()
    {
        var l = TestData.NewLife(); Assert.Equal(["first_discoverer"], Titles.For(l, TitleDeed.Discovery)); Assert.Equal(["oathbound"], Titles.For(l, TitleDeed.OathKept)); Assert.Empty(Titles.For(l, TitleDeed.OathKept));
    }

    [Fact]
    public void EveryBonusIsTheFivePercentOfATitle()
    {
        var up = 1 + TestData.Spec.PowerBudgets.PassiveBonusCap["title"]; var down = 2 - up; Assert.Equal(1.05, up, 9);
        void Deals(string title, string yes, string no) { var l = Titled(title); Assert.Equal(up, Titles.DamageMultiplier(l, Of(yes)), 9); Assert.Equal(1, Titles.DamageMultiplier(l, Of(no))); }
        Deals("wyrm_hunter", "cave_drake", "dire_boar"); Deals("regents_bane", "skeleton", "bandit"); Deals("titanfeller", "iron_golem", "bandit"); Deals("wyrmbane", "glass_wyrm", "cave_drake"); Deals("monster_hunter", "dire_boar", "bandit");
        void Takes(string title, string yes, string no) { var l = Titled(title); Assert.Equal(down, Titles.DamageTaken(l, [yes]), 9); Assert.Equal(1, Titles.DamageTaken(l, [no])); }
        Takes("riftcloser", "void", "fire"); Takes("stormbreaker", "lightning", "wind"); Takes("leviathans_end", "water", "fire");
        var w = Titled("wyrm_hunter"); Assert.Equal(down, Titles.DamageTaken(w, ["fire"], breath: true), 9); Assert.Equal(1, Titles.DamageTaken(w, ["fire"]));
        Assert.Equal(up, Titles.Speed(Titled("leviathans_end"), swimming: true, night: false), 9); Assert.Equal(1, Titles.Speed(Titled("leviathans_end"), false, true)); Assert.Equal(up, Titles.Speed(Titled("rider_of_the_hunt"), false, true), 9); Assert.Equal(1, Titles.Speed(Titled("rider_of_the_hunt"), true, false));
        Assert.Equal(up, Titles.WillGain(Titled("bannerbreaker"), true), 9); Assert.Equal(1, Titles.WillGain(Titled("bannerbreaker"), false)); Assert.Equal(up, Titles.StandingGain(Titled("beloved")), 9);
        Assert.Equal(up, Titles.LootChance(Titled("monster_hunter"), Of("dire_boar")), 9); Assert.Equal(1, Titles.LootChance(Titled("monster_hunter"), Of("bandit")));
        Assert.Equal(.65, Titles.HintsFrom(Titled("first_discoverer"), .7), 9); Assert.Equal(.7, Titles.HintsFrom(Titled("beloved"), .7)); Assert.Equal(.05, Titles.OathMore(Titled("oathbound")), 9);
    }

    [Fact]
    public void ATitleThatIsNotOnShowGivesNothing()
    {
        var l = Titled("beloved"); Titles.Earn(l, "first_discoverer"); Assert.Equal("beloved", Titles.Shown(l)); Assert.Equal(.7, Titles.HintsFrom(l, .7));
        Titles.Show(l, "first_discoverer"); Assert.Equal(1, Titles.StandingGain(l)); Assert.Equal(.65, Titles.HintsFrom(l, .7), 9);
    }

    [Fact]
    public void BothMarksOfShameShowAndWantedEndsWithTheBounty()
    {
        var l = Titled("beloved"); Assert.False(Titles.Marks(l)); Assert.Equal(["beloved"], Titles.OnDisplay(l)); var r = Content.Factions.Rules; var id = Content.Factions.Factions[0].Id;
        l.Standings[id] = new Standing { Now = r.Hunted }; Assert.True(Titles.Marks(l)); Assert.False(Titles.Marks(l)); Assert.Equal(["wanted"], Titles.OnDisplay(l)); Assert.Equal(1, Titles.StandingGain(l));
        Pvp.BreakVow(l); Assert.True(Titles.Marks(l)); Assert.Equal(["oathbreaker", "wanted"], Titles.OnDisplay(l).Order());
        l.Standings[id].Now = r.Patrols.Settled; Assert.True(Titles.Marks(l)); Assert.Equal(["oathbreaker"], Titles.OnDisplay(l)); Assert.False(Titles.Marks(l));   // that one stays for the life
    }

    [Fact]
    public void TheSoulCountsNoMarkOfShame()
    {
        var soul = new SoulRecord(); for (var i = 0; i < 3; i++) { var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; Titles.For(l, TitleDeed.OathBroken); Titles.Earn(l, "beloved"); SoulEngine.Distill(Content, soul, l); }
        Assert.Equal(new Dictionary<string, int> { ["beloved"] = 3 }, soul.LivesWithTitle);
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
