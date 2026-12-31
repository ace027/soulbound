using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The deeds that only forms ask for: how a player does each of them, and what doesn't count.</summary>
public partial class ReachableDeedsTests
{
    private static void Night(LiveCombat f, bool sky = true) { var step = 1.0; for (var t = 0.0; t < 60; t += step) { if (sky) f.UnderSky(Weather.Clear); f.Advance(step); } }
    private static LifeState Night(Weather sky = Weather.Clear, bool sleepsInside = false)
    {
        var dark = false; var life = NewLife(); life.Belongings = new Belongings(); var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1)) { AtNight = () => dark }; f.Outside = f.Outside with { Safe = false };
        f.UnderSky(sky); f.Advance(1); dark = true; for (var i = 0; i < 60; i++) { f.Sheltered = sleepsInside && i > 40; f.Advance(1); } dark = false; f.Advance(1); return life;
    }

    private static LifeState BareHanded(string kind, bool shield = false)
    {
        var f = Start(); f.Life.Belongings!.Main = null; if (shield) f.Life.Belongings.Off = new Gear { Kind = "shield", Material = "oak", Quality = "standard", Condition = 1 }; Assert.True(f.Unarmed); var foe = Weak(kind); f.Engage(foe); End(f, foe); return f.Life;
    }

    private static LifeState FromHiding(int others = 0, bool dim = true, bool struckBack = false, int above = 0)
    {
        var f = Start(); var foe = Weak("goblin_raider", struckBack ? 60 : 1); f.Life.LifeLevel += above; var group = Enumerable.Range(0, others).Select(_ => Weak("goblin_raider")).ToList(); f.Around = _ => [foe, .. group];
        f.Dim = dim; f.Sneak(true); for (var i = 0; i < 10; i++) f.Watches(foe, 0.05, 5, 7.5, 180, false, true); Assert.True(f.Unaware(foe)); Assert.NotNull(f.StartSwing()); f.SwingLands(foe, 180);
        if (struckBack) { Assert.True(foe.Alive); f.Advance(Math.Max(0, foe.NextAttack - f.Time) + 0.01); Assert.NotNull(f.FoeStrikes(foe, true)); foe.Hp = 1; }
        for (var i = 0; i < 100 && foe.Alive; i++) { f.Advance(0.05); if (f.StartSwing() is not null) f.SwingLands(foe); }
        Assert.False(foe.Alive); return f.Life;
    }

    private static LifeState Shoot(bool walks = false, Weather sky = Weather.Clear)
    {
        var f = Start(); f.Life.Belongings!.Bag.Add(new Gear { Kind = "bow", Material = "oak", Quality = "standard", Condition = 1 }); Assert.Equal(ItemUse.Done, f.Wear(f.Life.Belongings.Bag[0])); f.UnderSky(sky);
        f.Advance(5); if (walks) f.Walked(1, 0.2); var foe = Weak("dire_boar"); f.Engage(foe); var shot = f.StartSwing()!; f.Advance(0.3); f.ArrowLands(shot, foe); Assert.False(foe.Alive); return f.Life;
    }

    private static LifeState WithABeast(string kind)
    {
        var f = Start(); f.Life.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; f.Life.Belongings!.Goods["boar_meat"] = 20; var boar = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Who = "b1" };
        for (var tries = 0; !f.Pack.All.Any(); tries++) { Assert.True(tries < 40); boar = new Foe { Def = boar.Def, Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Who = $"b{tries}" }; Assert.Equal(FoodUse.Started, f.Offer(boar, 2, calm: true)); for (var t = 0; t < 1300; t++) { f.Advance(0.1); f.Sit(0.1, 2, true); } }
        var beast = f.Pack.All.First(); var foe = Weak(kind, 1e4); f.Engage(foe); Assert.NotNull(f.Bites(beast, foe)); foe.Hp = 1; End(f, foe); return f.Life;
    }

    private static LifeState Cast()
    {
        var f = Start(); f.Life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; f.Life.Motes = 9; Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); Bolt? bolt = null; for (var i = 0; i < 400 && bolt is null; i++) { f.Advance(0.01); bolt = f.Release(); } Assert.NotNull(bolt); return f.Life;
    }

    private static LifeState Forge(bool master = false)
    {
        var f = Start(); foreach (var id in new[] { "smithing", "mining", "herbalism", "fishing", "cooking", "alchemy" }) f.Life.Skills[id] = new SkillState { Id = id, Level = 10 }; f.Life.AddDistinct(Crafting.Learned, Content.Recipes["sword:skysteel"].Learn!); if (master) { f.Life.Skills.Remove("smithing"); f.Life.Growth.UsedUp["smithing"] = new(10, "master_smith"); f.Life.Skills["master_smith"] = new SkillState { Id = "master_smith" }; }
        foreach (var (id, count) in Content.Recipes["sword:skysteel"].Takes) f.Life.Belongings!.Goods[id] = count; Assert.Equal(WorkUse.Ready, f.StartWork("sword:skysteel")); for (var t = 0; t < 300; t++) f.Advance(1); return f.Life;
    }

    private static LifeState FromScrap()
    {
        var f = Start(); var sword = new Gear { Kind = "sword", Material = "iron", Quality = "standard", Condition = 1 }; f.Life.Belongings!.Bag.Add(sword); Assert.Equal(ItemUse.Done, f.Salvage(sword)); Assert.True(f.Life.Deeds.Salvaged["iron"] > 0);
        foreach (var (id, count) in Content.Recipes["sword:iron"].Takes) f.Life.Belongings.Goods[id] = count; Assert.Equal(WorkUse.Ready, f.StartWork("sword:iron", 1)); for (var t = 0; t < 300; t++) f.Advance(1); return f.Life;
    }

    private static LifeState Runed()
    {
        var f = Start(); f.Life.FormsTaken.Add("runesmith"); var g = f.Life.Belongings!.Main = new Gear { Kind = "sword", Material = "iron", Quality = "masterwork", Condition = 1, By = Maker.Self }; f.Life.Belongings.Goods["crystal"] = 3;
        Assert.Equal(ImbueUse.Ready, f.StartCarving(g, "rune_of_life")); f.Advance(200); Assert.Single(g.In!.Runes); return f.Life;
    }

    private static LifeState Audiences(params string[] who)
    {
        var f = Start(); foreach (var s in f.Life.Standings.Values) s.Now = 60; if (who.Length == 0) who = ["crown_leader", "temple_leader"]; f.Life.OutsideUntil = -1;
        foreach (var id in who) Assert.NotNull(f.Chat(Content.People.ById[id])); return f.Life;
    }

    private static (LiveCombat Fight, Raid Raid, List<Foe> Foes) ChampionsRaid(double leader = 1) { var f = Start(); f.Life.Hp = 1e9; var raid = f.BeginRaid(1, 9); Assert.True(raid.ByAChampion); return (f, raid, raid.Foes.Select((id, i) => new Foe { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = i == raid.Foes.Count - 1 ? leader : 1, MaxHp = i == raid.Foes.Count - 1 ? leader : 1, Raids = true }).ToList()); }
    /// <summary>A town saved: every raider gave up to the player.</summary>
    private static LifeState Save(bool kills = false, double strays = 0, bool guards = false)
    {
        var (f, raid, foes) = ChampionsRaid(guards ? 1000 : 1); foreach (var foe in foes) f.Engage(foe); f.FarFromGate(strays); if (guards) for (var i = 0; i < 100 && raid.ByGuards < 300; i++) f.GuardStrikes(0, foes[^1]);
        foreach (var foe in foes) if (kills) { for (var i = 0; i < 400 && foe.Alive; i++) { if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.05); } } else { foe.Hp = 0.1; foe.GaveUp = true; f.Spare(foe); }
        f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1); foreach (var foe in foes.Where(x => !kills)) foe.Hp = 0.1; Assert.True(f.EndRaid(foes)!.Defended); return f.Life;
    }

    // ---- what counts and what doesn't ----------------------------------------------------------

    /// <summary>Whatever a form of any playable race asks for is counted, or it is written down what it waits for. None is forgotten.</summary>
    [Fact]
    public void EveryFormHasAConditionThatIsCountedOrWaits()
    {
        var forms = Config.Assumed.Slice.Races.SelectMany(id => Content.Races[id].Forms).ToList(); Assert.Equal(124, forms.Count); Assert.All(forms, f => Assert.NotNull(f.Rule));
        Assert.Empty(FormDeeds.Waiting.Keys.Intersect(FormDeeds.Counted.Concat(FormDeeds.CountedSets).Concat(Here.Counters)));
        Assert.All(FormDeeds.Counted, d => Assert.Contains(d, Here.Counters)); Assert.All(FormDeeds.CountedSets, d => Assert.True(Here.Distinct[d] > 0));
        Assert.All(FormDeeds.Waiting.Values, Assert.NotEmpty);
    }

    [Fact]
    public void TheOtherRacesHaveOnlyWhatTheSimulatorCounts() => Assert.All(Content.Races.Values.Where(r => !Config.Assumed.Slice.Races.Contains(r.Id)).SelectMany(r => r.Forms).Where(f => f.Rule is not null), f => Assert.True(FormDeeds.Simulated(f), f.Id));

    [Fact]
    public void AnAssassinsVictimNeverStruckBackAndIsNoWeakling()
    {
        Assert.Equal(1, FromHiding().Counter(FormDeeds.Assassinations)); Assert.Equal(0, FromHiding(struckBack: true).Counter(FormDeeds.Assassinations)); Assert.Equal(0, FromHiding(above: 30).Counter(FormDeeds.Assassinations));
        Assert.Equal(1, FromHiding(dim: false).Counter(FormDeeds.Assassinations)); Assert.Equal(0, FromHiding(dim: false).Counter(FormDeeds.KillsFromDark)); Assert.Equal(0, FromHiding(others: 1).Counter(FormDeeds.GuardedAssassinations)); Assert.Equal(0, Beat("goblin_raider").Counter(FormDeeds.Assassinations));
    }

    [Fact]
    public void ShotsCountOnTheMoveOrInAStorm()
    {
        var still = Shoot(); Assert.Equal(0, still.Counter(FormDeeds.RangedKillsMoving)); Assert.Equal(0, still.Counter(FormDeeds.LongKillsInWind)); Assert.Equal(0, Shoot(sky: Weather.Rain).Counter(FormDeeds.LongKillsInWind));
    }

    [Fact]
    public void OnlyWhatDoesNotBelongInAForestThreatensIt()
    {
        Assert.Equal(0, Beat("dire_boar", "verdant_deep").Counter(FormDeeds.ForestThreats)); Assert.Equal(0, Beat("skeleton").Counter(FormDeeds.ForestThreats)); Assert.Equal(1, Beat("bandit", "verdant_deep").Counter(FormDeeds.ForestThreats)); Assert.Equal(0, Beat("ogre").Counter(FormDeeds.ForestChampions));
    }

    [Fact]
    public void AGreatBeastFallsAloneOrToAPack()
    {
        var pack = WithABeast("roc"); Assert.Equal(0, pack.Counter(FormDeeds.GreatBeastsAlone)); Assert.Equal(1, pack.DistinctCount(FormDeeds.AlliesLed)); Assert.Equal(0, Beat("roc").Counter(FormDeeds.PackChampions)); Assert.Equal(0, Beat("ogre").Counter(FormDeeds.GreatBeastsAlone));
        Assert.Equal(0, Beat("dire_boar").Counter(FormDeeds.FightsLed)); Assert.Equal(1, BareHanded("roc").Counter(FormDeeds.GreatBeastsBarehanded)); Assert.Equal(0, BareHanded("roc", shield: true).Counter(FormDeeds.GreatBeastsBarehanded));
    }

    [Fact]
    public void ATownIsSavedGentlyIfThePlayerKillsNobody()
    {
        var gentle = Save(); Assert.Equal(1, gentle.Counter(FormDeeds.TownsSavedGently)); var bloody = Save(kills: true); Assert.Equal((1, 0), (bloody.Counter(FormDeeds.TownsSaved), bloody.Counter(FormDeeds.TownsSavedGently)));
        Assert.Equal(0, Save(strays: 21).Counter(FormDeeds.GatesHeld)); Assert.Equal(1, Save(strays: 19).Counter(FormDeeds.GatesHeld)); Assert.Equal(0, Save(guards: true).Counter(FormDeeds.GatesHeld));
        Assert.Equal(Content.Quests.Rules.Raids.Guards.Length, gentle.Counter(FormDeeds.LivesSaved));
    }

    [Fact]
    public void NobodyIsSavedTwiceInADay()
    {
        var f = Start(); f.SavesLife("a"); f.SavesLife("a"); f.SavesLife("b"); Assert.Equal(2, f.Life.Counter(FormDeeds.LivesSaved)); f.Life.PlayMinutes += Spec.Time.InGameDayRealMinutes; f.SavesLife("a"); Assert.Equal(3, f.Life.Counter(FormDeeds.LivesSaved));
    }

    [Fact]
    public void AFeudKeepsFactionsFromBeingUnited()
    {
        var life = Audiences(); Assert.Equal(2, life.DistinctCount(FormDeeds.LoyalFactions)); Assert.Equal(2, life.Counter(FormDeeds.FactionsUnited));
        life.AddDistinct(FormDeeds.LoyalFactions, "goblin_warbands"); Assert.Equal(2, FormDeeds.United(life)); life.AddDistinct(FormDeeds.LoyalFactions, "merchant_league"); Assert.Equal(3, FormDeeds.United(life)); life.Standings["merchant_league"].Now = 0; Assert.Equal(2, FormDeeds.United(life));
        var f = Start(); foreach (var s in f.Life.Standings.Values) s.Now = 60; f.Chat(Content.People.ById["corwin_ashby"]); Assert.Equal(0, f.Life.DistinctCount(FormDeeds.LoyalFactions)); f.Life.Standings["the_crown"].Now = 30; f.Chat(Content.People.ById["crown_leader"]); Assert.Equal(0, f.Life.DistinctCount(FormDeeds.LoyalFactions));
    }

    [Fact]
    public void ANightCountsFromDuskToDawn()
    {
        var inside = Night(sleepsInside: true); Assert.Equal((0, 1), (inside.Counter(FormDeeds.NightsUnderMoon), inside.Counter(FormDeeds.NightsUnderStars))); var wet = Night(Weather.Rain); Assert.Equal((1, 0), (wet.Counter(FormDeeds.NightsUnderMoon), wet.Counter(FormDeeds.NightsUnderStars)));
        var f = Start(night: true); f.Outside = f.Outside with { Safe = false }; f.UnderSky(Weather.Clear); f.Advance(60); f.AtNight = () => false; f.Advance(1); Assert.Equal(0, f.Life.Counter(FormDeeds.NightsUnderMoon));   // nobody saw its dusk
    }

    [Fact]
    public void ACaveIsKnownOnceEveryChamberIs()
    {
        var f = Start(); var cave = new Findable("a_cave", "sunfields"); f.Explore(cave, 0, 3); f.Explore(cave, 2, 3); Assert.Equal(0, f.Life.DistinctCount(FormDeeds.CaveSystems)); f.Explore(cave, 1, 3); f.Explore(cave, 1, 3); Assert.Equal(1, f.Life.DistinctCount(FormDeeds.CaveSystems));
    }

    [Fact]
    public void EveryWorldHasTheCavesAndDungeonsTheListPromises()
    {
        foreach (var seed in (ulong[])[2, 5, 8, 9]) { var places = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, seed)).Places; Assert.True(places.Count(p => p.Kind == PlaceKind.Dungeon) >= Here.Distinct[FormDeeds.DungeonDepths]); Assert.True(places.Count(p => p.Kind == PlaceKind.Caves) >= Here.Distinct[FormDeeds.CaveSystems]); }
    }

    [Fact]
    public void ADungeonsBottomAndTheHeartOfAMountain()
    {
        var ground = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, 7)); var dens = ground.Places.Where(p => p.Kind == PlaceKind.Dungeon).Select(p => new DungeonPlan(Content, ground, p)).ToList();
        var deep = dens.First(d => d.CoreRoom!.Floor > 0); var f = Start(); f.Reaches(deep, 0); Assert.Equal(0, f.Life.DistinctCount(FormDeeds.DungeonDepths)); f.Reaches(deep, deep.Rooms.First(r => r.Floor == deep.CoreRoom!.Floor).Number); f.Reaches(deep, deep.CoreRoom!.Number); Assert.Equal(1, f.Life.DistinctCount(FormDeeds.DungeonDepths));
        var flat = dens.First(d => d.CoreRoom!.Floor == 0); f.Reaches(flat, 0); Assert.Equal(1, f.Life.DistinctCount(FormDeeds.DungeonDepths)); f.Reaches(flat, flat.CoreRoom!.Number); Assert.Equal(2, f.Life.DistinctCount(FormDeeds.DungeonDepths));
        var heart = dens.First(d => d.Core == "heart"); f = Start(); f.Reaches(heart, heart.CoreRoom!.Number); Assert.Equal(0, f.Life.DistinctCount(FormDeeds.MountainHearts)); f.Enter(Areas.Region(Content, "spire_peaks")); f.Reaches(heart, heart.CoreRoom.Number); Assert.Equal(1, f.Life.DistinctCount(FormDeeds.MountainHearts));
    }

    [Fact]
    public void AMasteredSkillAndTheAspectsOfASpellAreKept()
    {
        var f = Start(); f.Life.Skills["stone_skin"] = new SkillState { Id = "stone_skin" }; LifeEngine.Practice(f.Life, "stone_skin", 1e6); LifeEngine.Practice(f.Life, "stone_skin", 1); Assert.Equal(1, f.Life.DistinctCount(FormDeeds.SkillsMastered));
        Assert.Equal(["fire"], Cast().DistinctItems(FormDeeds.AspectsCast)!);
    }

    /// <summary>A guard is dressed in the middle of a raid.</summary>
    private static LifeState Dressed()
    {
        var (f, raid, foes) = ChampionsRaid(1000); f.Life.Belongings!.Goods["bandage"] = 9; while (raid.Guards[0] > 0.6) f.StrikesGuard(foes[^1], 0); for (var i = 0; i < 2; i++) { raid.Guards[0] = 0.5; Assert.Equal(QuestUse.Done, f.DressWounds(0)); }
        Assert.Equal(1, f.Life.Counter(Counters.Heals)); return f.Life;   // the same one counts once a day
    }

    /// <summary>What Master Smith can't reach is only told here.</summary>
    [Fact]
    public void AMasterworkIsForgedAndMayCarryARune()
    {
        var count = typeof(LiveCombat).GetMethod("CountWork", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!; var f = Start(); void Done(string recipe, string? quality) => count.Invoke(f, [Content.Recipes[recipe], quality]); double[] Had() => [f.Life.Counter(FormDeeds.Masterworks), f.Life.Counter(FormDeeds.LegendariesForged), f.Life.Counter(FormDeeds.RareForgings)];
        Done("sword:iron", "fine"); Done("bow:oak", "legendary"); Done("sword:skysteel", null); Assert.Equal([0, 0, 0], Had()); Done("sword:iron", "masterwork"); Assert.Equal([1, 0, 0], Had()); Done("sword:skysteel", "legendary"); Assert.Equal([2, 1, 1], Had());
        Assert.Equal(1, Runed().Counter(FormDeeds.RunedMasterworks));
    }

    [Fact]
    public void TheChaosSlimeNeedsDevourerToo()
    {
        var chaos = Content.Races["slime"].Forms.Single(f => f.Id == "chaos_slime"); var life = Beat("riftborn", race: "slime"); Assert.False(LifeEngine.RuleHolds(life, chaos.Rule)); life.Skills["devourer"] = new SkillState { Id = "devourer" }; Assert.True(LifeEngine.RuleHolds(life, chaos.Rule));
    }

    [Fact]
    public void WhatALifeRemembersOfItsDeedsIsSaved()
    {
        var life = FromScrap(); life.Deeds.Salvaged["oak"] = 3; life.Deeds.Strayed = true; life.Deeds.GuardsDid = 12; life.Deeds.Day = 4; life.Deeds.Today.Add("jory_latch"); using var room = new MemoryStream(); using (var w = new BinaryWriter(room, System.Text.Encoding.UTF8, true)) SavedLife.Write(life, w);
        room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)).Deeds; Assert.Equal((4, true, 12), (back.Day, back.Strayed, back.GuardsDid)); Assert.Equal(["jory_latch"], back.Today); Assert.Equal(3, back.Salvaged["oak"]);
    }
}
