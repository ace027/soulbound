using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Golems, and the practice runes of Runecraft.</summary>
public class GolemTests
{
    private static (LifeState Life, Golems Work) Start(params string[] knows)
    {
        var c = ContentSet.Load(TestData.DataDir); foreach (var id in new[] { "golem_craft", "golem_lord", "runecraft" }) c.Skills[id] = new SkillDef { Id = id, Number = c.Growth.ById[id].Number, Tier = c.Growth.ById[id].Tier, Category = "craft", System = "none" };
        var l = LifeEngine.Create(c, c.Races["human"], 0); l.Belongings = new Belongings();
        foreach (var id in new[] { "iron", "oak", "guardian_stone", "steel", "crystal", "shard", "repair_kit" }) l.Belongings.Goods[id] = 99;
        l.Skills["smithing"] = new SkillState { Id = "smithing", Level = 60 };   // craft rank 3 and more, so nothing is risky
        foreach (var id in knows) l.Skills[id] = new SkillState { Id = id };
        return (l, new Golems(l, new SkillGrowth(l, new GrowthRecord()), new GolemRecord()));
    }
    private static Golem Make(Golems w, string material = "iron", bool mount = false) { var (use, made) = w.Build(material, mount, new Random(1)); Assert.Equal(GolemUse.Ready, use); return made!; }
    private static void Beast(LifeState l, string who, string kind = "forest_wolf")
    {
        for (var seed = 0; ; seed++) if (l.Pack.TriedToday(who)) l.PlayMinutes += 40; else if (l.Pack.Tame(who, l.Content.Creatures[kind], 1, new Random(seed)) is not null) return;
    }

    [Fact]
    public void AGolemTakesEightUnitsAndACrystal()
    {
        Assert.Equal(GolemUse.NeedsSkill, Start().Work.CanBuild("iron")); var (l, w) = Start("golem_craft"); var goods = l.Belongings!.Goods;
        Assert.Equal((GolemUse.WrongMaterial, GolemUse.WrongMaterial), (w.CanBuild("linen"), w.CanBuild("nothing"))); Assert.Equal((8.0, "forge", "workbench"), (w.Work("iron")!.Minutes, w.Work("iron")!.Station, w.Work("oak")!.Station));
        goods["iron"] = 7; Assert.Equal(GolemUse.Lacking, w.CanBuild("iron")); goods["iron"] = 8; Make(w); Assert.False(goods.ContainsKey("iron")); Assert.Equal((98, 99), (goods["crystal"], goods["shard"]));
        Assert.Equal(1, w.Record.Built); Assert.Equal(GolemUse.NoRoom, w.CanBuild("oak"));
        var (novice, poor) = Start("golem_craft"); novice.Skills["smithing"].Level = 1; Assert.Equal(GolemUse.TooHard, poor.CanBuild("guardian_stone"));
    }

    [Fact]
    public void RuinedWorkLeavesMaterialButNoCrystal()
    {
        var (l, w) = Start("golem_craft"); l.Skills["smithing"].Level = 1; Assert.True(Crafting.Risky(l, w.Work("iron")!));   // the Crystal is one rank above
        for (var seed = 0; ; seed++)
        {
            var before = l.Belongings!.Goods["iron"]; if (before < 8) { l.Belongings.Goods["iron"] = before = 99; l.Belongings.Goods["crystal"] = 99; }
            var crystals = l.Belongings.Goods["crystal"]; var (_, made) = w.Build("iron", false, new Random(seed)); if (made is not null) { w.TakeApart(made, true); continue; }
            Assert.Equal((before - 4, crystals - 1), (l.Belongings.Goods["iron"], l.Belongings.Goods["crystal"])); return;
        }
    }

    [Fact]
    public void AGolemLordCommandsThree()
    {
        var (_, one) = Start("golem_craft"); Make(one); Assert.Equal((1.6, 1.0, 0), (one.Share.Power, one.Share.Health, one.Places));
        var (l, w) = Start("golem_lord"); var g = Make(w); Assert.Equal((2.4, 1.0), (w.Share.Power, w.Share.Health)); Make(w); Assert.Equal((1.2, 0.5), (w.Share.Power, w.Share.Health)); Make(w); Assert.Equal((0.8, 0.5, 0), (w.Share.Power, w.Share.Health, w.Places)); Assert.Equal(GolemUse.NoRoom, w.CanBuild("iron"));
        w.Hurt(g, 1e9); Assert.Equal(0.8, w.Share.Power);   // the others don't grow stronger by its fall
        Assert.True(w.Blow(w.Record.All[1], 0, 1) > 0); l.VowKeeper = true; Assert.Equal(0, w.Blow(w.Record.All[1], 0, 1));
    }

    [Fact]
    public void BeastsAndGolemsShareThePlaces()
    {
        var (l, w) = Start("beast_master", "golem_craft"); Beast(l, "wolf 1"); Assert.Equal(1, w.Places); Make(w); Assert.Equal((0.8, 0.5, 0, 2), (w.Share.Power, w.Share.Health, w.Places, w.Companions));
        var (m, v) = Start("animal_taming", "golem_craft"); Beast(m, "wolf 1"); Assert.Equal(GolemUse.NoRoom, v.CanBuild("iron"));
        var (n, u) = Start("animal_taming", "golem_lord"); Beast(n, "wolf 1"); Make(u); Make(u); Assert.Equal((0.8, 0), (u.Share.Power, u.Places));
        Assert.Equal(TamingBar.NeedsBeastMaster, Taming.ToTame(n, n.Pack, n.Content.Creatures.Values.First(b => b.Tier == "elite" && n.Content.Config.Spec.Taming.Beasts.ContainsKey(b.Id)), "big 1"));
    }

    [Fact]
    public void TheBodyDecidesSpeedHealthAndArmor()
    {
        var (l, w) = Start("golem_lord"); var wood = Make(w, "oak"); var stone = Make(w, "guardian_stone"); var metal = Make(w); var s = LifeEngine.Derive(l); var q = l.Content.Config.Spec.Items.Quality;
        Assert.Equal((1.1, 0.9, 1.0), (w.Speed(wood), w.Speed(stone), w.Speed(metal)));
        Assert.Equal(s.MaxHp * 0.5 * 0.9 * q[wood.Quality], w.MaxHp(wood), 6); Assert.Equal(s.MaxHp * 0.5 * 1.1 * q[stone.Quality], w.MaxHp(stone), 6); Assert.Equal(s.MaxHp * 0.5 * q[metal.Quality], w.MaxHp(metal), 6);
        Assert.Equal((s.Armor, s.Armor, s.Armor + 10 * s.AttackScalar), (w.Defends(wood).Armor, w.Defends(stone).Armor, w.Defends(metal).Armor));
        Assert.Equal(w.Blow(wood, 10, 1), w.Blow(metal, 10, 1));   // what it is made of never makes it hit harder
        Assert.False(w.Suffers("fear")); Assert.False(w.Suffers("poison")); Assert.False(w.Suffers("bleed")); Assert.True(w.Suffers("burn"));
    }

    [Fact]
    public void AShardLastsForADayOfPlay()
    {
        var (l, w) = Start("golem_craft"); l.PlayMinutes = 500; var g = Make(w); Assert.Equal(GolemUse.NoNeed, w.Refuel(g)); Assert.True(w.Fights(g));
        l.ClockMinutes += 1000; w.Advance(); Assert.True(w.Fights(g));   // time away burns nothing
        l.PlayMinutes += 39; w.Advance(); Assert.True(w.Fights(g)); Assert.Equal(GolemUse.Ready, w.Refuel(g)); Assert.Equal(98, l.Belongings!.Goods["shard"]); Assert.Equal(41, g.Fuel, 6);
        l.PlayMinutes += 41; w.Advance(); Assert.False(w.Fights(g)); Assert.Equal(0, w.Blow(g, 0, 1)); Assert.Equal(0, w.Places); l.Belongings.Goods.Remove("shard"); Assert.Equal(GolemUse.Lacking, w.Refuel(g));
        l.Belongings.Goods["shard"] = 1; Assert.Equal(GolemUse.Ready, w.Refuel(g)); Assert.True(w.Fights(g));
    }

    [Fact]
    public void OnlyKitsMendItAndABrokenCoreGoesDark()
    {
        var (l, w) = Start("golem_craft"); var g = Make(w); w.Hurt(g, w.MaxHp(g) / 2); Assert.Equal(0.5, g.Health, 6); Assert.Equal(GolemUse.NotNow, w.Mend(g, false)); w.Mend(g, true); Assert.Equal(0.75, g.Health, 6);
        w.Hurt(g, 1e9); Assert.False(w.Fights(g)); l.PlayMinutes += 59; Assert.Equal(GolemUse.Ready, w.Mend(g, true)); Assert.Equal(0.25, g.Health); Assert.True(w.Fights(g) || g.Fuel <= 0);
        w.Hurt(g, 1e9); l.PlayMinutes += 60; w.Advance(); Assert.True(g.Dark); Assert.Equal((GolemUse.NoNeed, 1), (w.Mend(g, true), w.Places));
        Assert.Equal(GolemUse.Ready, w.Relight(g, true)); Assert.Equal((false, 0.25, 97), (g.Dark, g.Health, l.Belongings!.Goods["crystal"]));
        w.Hurt(g, 1e9); l.PlayMinutes += 60; w.Advance(); Make(w); Assert.Equal(GolemUse.NoRoom, w.Relight(g, true));   // somebody else has its place now
        Assert.Equal(0, w.TakeApart(g, false)); var iron = l.Belongings.Goods["iron"]; Assert.Equal(4, w.TakeApart(g, true)); Assert.Equal((iron + 4, 2), (l.Belongings.Goods["iron"], w.Record.Built));
    }

    [Fact]
    public void OneCompanionComesAlongIntoADungeon()
    {
        var (_, w) = Start("golem_lord"); var a = Make(w); var b = Make(w); w.Within(true, a); Assert.True(w.Fights(a)); Assert.False(w.Fights(b)); Assert.Equal((0.8, 0.5), (w.Share.Power, w.Share.Health));
        w.Within(true, a, beastComes: true); Assert.False(w.Fights(a)); w.Within(false); Assert.True(w.Fights(a) && w.Fights(b)); Assert.Equal(1.2, w.Share.Power);
        var (_, one) = Start("golem_craft"); var g = Make(one); one.Within(true, g); Assert.Equal((0.8, 0.5), (one.Share.Power, one.Share.Health));
    }

    [Fact]
    public void AMetalGolemCanCarryItsMaker()
    {
        var (l, w) = Start("golem_craft", "beast_master"); Assert.Equal(GolemUse.WrongMaterial, w.CanBuild("oak", true)); var m = Make(w, "iron", true); Assert.True(w.Carries(m)); Assert.False(w.Fights(m)); Assert.Equal((2, 1), (w.Places, w.Record.Built));
        Assert.Equal(GolemUse.NoRoom, w.CanBuild("iron", true)); l.PlayMinutes += 40; w.Advance(); Assert.False(w.Carries(m)); w.TakeApart(m, true);
        Beast(l, "boar 1", "dire_boar"); Assert.True(l.Pack.Saddle(l.Pack.Companions[0])); Assert.Equal(GolemUse.NoRoom, w.CanBuild("iron", true));
    }

    // ---- in the played game -------------------------------------------------------------------------------

    private static LiveCombat Playing(params string[] knows)
    {
        var l = TestData.NewLife(); l.Belongings = new Belongings(); foreach (var id in new[] { "iron", "oak", "crystal", "shard", "repair_kit" }) l.Belongings.Goods[id] = 99;
        l.Skills["smithing"] = new SkillState { Id = "smithing", Level = 60 }; foreach (var id in knows) l.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(TestData.Content, l, TestData.Content.Regions["sunfields"], new Random(1));
    }
    private static Golem Work(LiveCombat f, string recipe) { Golem? made = null; f.GolemStands += g => made = g; Assert.Equal(WorkUse.Ready, f.StartWork(recipe)); for (var i = 0; i < 4900 && made is null; i++) f.Advance(0.1); return made!; }

    [Fact]
    public void AGolemIsWorkAtAStationAndTakesItsPlaceFromTheFirstMinute()
    {
        Assert.Equal(WorkUse.Unknown, Playing().StartWork("golem:iron")); var f = Playing("golem_craft"); var all = TestData.Content.Recipes; Assert.Equal((Crafting.Forge, Crafting.Workbench), (all["golem:iron"].Station, all["golem:oak"].Station)); Assert.False(all.ContainsKey("golem_mount:oak"));
        f.StartWork("golem:iron"); f.Advance(1); f.StopWork(); Assert.Equal(WorkUse.NoRoom, f.CanMake(all["golem:oak"])); Assert.Equal(WorkUse.Ready, f.CanMake(all["golem:iron"]));   // begun, so it has its place
        var g = Work(f, "golem:iron"); Assert.Same(g, f.Pack.Followers.Single()); Assert.Equal(1, f.Life.Counter(LiveCounters.GolemsBuilt)); Assert.Equal(1, f.Life.Counter(Counters.Crafts)); Assert.Equal(0, f.Life.Counter(LiveCounters.ItemsForged)); Assert.False(f.Life.Belongings!.Goods.ContainsKey("golem")); Assert.Equal(WorkUse.NoRoom, f.CanMake(all["golem:iron"]));
        var mount = Work(f, "golem_mount:iron"); Assert.Same(mount, f.Pack.Steed); Assert.True(f.Pack.Carries); Assert.Equal(MountUse.Started, f.Call(true));
        f.Life.PlayMinutes += 41; f.Advance(0.1); Assert.False(f.Pack.Carries); Assert.Equal(GolemUse.Ready, f.Refuel(mount)); Assert.True(f.Pack.Carries);
    }

    [Fact]
    public void ItStrikesAndIsStruckAsACompanionIs()
    {
        var f = Playing("golem_craft"); var g = Work(f, "golem:iron"); var foe = new Foe { Def = TestData.Content.Creatures["bandit"], Level = 1, Lf = 1, MaxHp = 500, Hp = 500 }; Assert.Null(f.Bites(g, foe)); f.Engage(foe);
        var dealt = f.Bites(g, foe)!.Value; Assert.InRange(dealt / f.Pack.Bite(foe.Armor, 1), 0.8, 1.2); Assert.Null(f.Bites(g, foe)); Assert.Contains("golem_craft", f.Life.Skills.Keys);
        Follower? fell = null; f.BeastFell += b => fell = b; f.Advance(2); var hurt = f.Bitten(foe, g); Assert.True(hurt > 0); Assert.Equal(1 - hurt / f.Pack.Golems.MaxHp(g), g.Health, 6);
        for (var i = 0; i < 400 && fell is null; i++) f.Bitten(foe, g); Assert.Same(g, fell); Assert.True(g.Down); Assert.Null(f.Bites(g, foe)); Assert.Equal(GolemUse.NotNow, f.Mend(g));
    }

    [Fact]
    public void ItDoesNotRestBackToHealth()
    {
        var f = Playing("golem_craft"); var g = Work(f, "golem:oak"); g.Health = 0.5; for (var i = 0; i < 600; i++) f.Advance(0.5); Assert.Equal(0.5, g.Health); Assert.Equal(GolemUse.Ready, f.Mend(g)); Assert.Equal(0.75, g.Health, 9);
    }

    [Fact]
    public void OneOfBeastsAndGolemsComesAlong()
    {
        var f = Playing("golem_craft", "beast_master"); Beast(f.Life, "wolf 1"); var g = Work(f, "golem:iron"); var wolf = f.Pack.Companions.Single(); Assert.True(f.Pack.MustChoose); Assert.Equal((0.8, 2), (f.Pack.Power, f.Pack.Followers.Count()));
        f.Pack.Prefer(g); f.Pack.Within(true); Assert.True(f.Pack.Waits(wolf)); Assert.False(f.Pack.Waits(g)); Assert.True(f.Pack.Fights(g)); Assert.False(f.Pack.Fights(wolf)); f.Pack.Within(false); f.Pack.Prefer(wolf); f.Pack.Within(true); Assert.False(f.Pack.Fights(g)); Assert.True(f.Pack.Fights(wolf));
        Assert.Equal(TamingBar.NoRoom, Taming.ToTame(f.Life, f.Pack, TestData.Content.Creatures["forest_wolf"], "wolf 2"));
    }

    [Fact]
    public void FiveOfThemMakeAGolemLord()
    {
        var f = Playing("golem_craft"); for (var i = 0; i < 5; i++) { Assert.DoesNotContain("golem_lord", f.Life.Skills.Keys); f.TakeApart(Work(f, "golem:oak")); } Assert.Contains("golem_lord", f.Life.Skills.Keys); Assert.Equal(3, f.Pack.Golems.Places);
    }

    [Fact]
    public void SmithingAndEnchantingBecomeGolemCraftOnlyWhenThePlayerSaysSo()
    {
        var f = Playing("enchanting"); var o = Assert.Single(f.CanFuse(new HashSet<string>())); Assert.Equal("golem_craft", o.Link.To); Assert.Equal(["smithing", "enchanting"], o.Spends); f.Advance(5); Assert.False(f.Life.Skills.ContainsKey("golem_craft"));
        var rank = Crafting.Rank(f.Life); var sword = TestData.Content.Recipes["sword:iron"]; var ways = Crafting.Chances(f.Life, sword); FusionOffer? told = null; f.Fused += x => told = x; Assert.True(f.Fuse(o)); Assert.NotNull(told);
        Assert.Equal(["golem_craft"], f.Life.Skills.Keys); Assert.True(Crafting.Rank(f.Life) >= rank); Assert.Equal(ways, Crafting.Chances(f.Life, sword)); Assert.Empty(f.CanFuse(new HashSet<string>()));   // what was used up still counts for crafts
    }

    [Fact]
    public void GolemsAreSavedWithTheLife()
    {
        var f = Playing("golem_craft"); var g = Work(f, "golem:iron"); g.Health = 0.4; var back = SavedLifeTests.Again(SavedLifeTests.Bytes(f.Life)); var again = back.GolemRecord.All.Single(); Assert.Equal((g.Who, "iron", g.Quality, 0.4, g.Fuel, 1), (again.Who, again.Material, again.Quality, again.Health, again.Fuel, back.GolemRecord.Built)); Assert.Same(again, back.Pack.Followers.Single());
    }

    [Fact]
    public void PracticeRunesCountForTheDeedAndDoNothingElse()
    {
        var (l, _) = Start(); var c = l.Content; var work = new Imbuing(l, new SkillGrowth(l, new GrowthRecord())); var goods = l.Belongings!.Goods;
        Assert.Equal(ImbueUse.NeedsSkill, work.Practice("oak")); l.Skills["runecraft"] = new SkillState { Id = "runecraft" }; Assert.Equal((ImbueUse.WrongItem, ImbueUse.WrongItem), (work.Practice("iron"), work.Practice("guardian_stone")));
        for (var i = 0; i < 20; i++) Assert.Equal(ImbueUse.Ready, work.Practice("oak")); Assert.Equal((20, 0, 79, 79, 99), ((int)l.Counter("runes_practiced"), (int)l.Counter("runes_carved"), goods["oak"], goods["shard"], goods["crystal"]));
        goods.Remove("shard"); Assert.Equal(ImbueUse.Lacking, work.Practice("oak")); Assert.Empty(work.Worn);
        var g = l.Belongings.Main = new Gear { Kind = "sword", Material = "iron", Quality = "fine" }; Assert.Equal(ImbueUse.Ready, work.Carve(g, "rune_of_embers")); Assert.Equal((1, 20), ((int)l.Counter("runes_carved"), (int)l.Counter("runes_practiced")));
        Assert.True(c.Config.Spec.Crafting.ShortWork < 1);
    }
}
