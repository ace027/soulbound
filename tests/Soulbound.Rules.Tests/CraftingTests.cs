using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Gathering, station work, potions that last, dishes, hunger, salvage and kits, as the Numbers tab has them.</summary>
public class CraftingTests
{
    private static LiveCombat Start(string race = "human", int seed = 1, params string[] skills)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck((ulong)seed));
    }
    private static LiveCombat Has(LiveCombat f, params (string Id, int Count)[] things) { foreach (var (id, n) in things) f.Life.Belongings!.Goods[id] = n; return f; }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    private static void Wait(LiveCombat f, double seconds, double step = 0.1) { for (var n = (int)Math.Round(seconds / step); n > 0; n--) f.Advance(step); }
    private static Foe Boar(double hp = 1e9) => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = hp, MaxHp = hp, Armor = 10 };
    private static Recipe R(string id) => Content.Recipes[id];
    /// <summary>Raise the craft rank with skills that have nothing to do with the work itself.</summary>
    private static LiveCombat Ranked(LiveCombat f, int points) { foreach (var id in new[] { "herbalism", "mining", "fishing", "cooking", "smithing", "alchemy", "tailoring", "carpentry" }) { if (points <= 0) break; if (!f.Life.Skills.ContainsKey(id)) f.Life.Skills[id] = new SkillState { Id = id }; var n = Math.Min(10, points); f.Life.Skills[id].Level = n; points -= n; } return f; }

    // ---- what can be made ------------------------------------------------------------------

    [Fact]
    public void EveryPieceOfGearAndEveryPotionHasARecipe()
    {
        foreach (var g in Content.Gear.Values.Where(g => !g.Natural)) foreach (var m in Content.Materials.Values.Where(m => g.MadeOf.Contains(m.Kind))) Assert.Contains(Content.Recipes.Values, r => r.Gear?.Kind == g.Id && r.Gear.Material == m.Id && r.Takes[0] == (m.Id, g.Units) && r.Minutes == g.Units);
        foreach (var m in Content.Materials.Values.Where(m => m.Use is not null && m.Plain is null && m.Id != LiveCombat.WildFood)) Assert.Contains(Content.Recipes.Values, r => r.Makes == m.Id);
        Assert.Equal(("forge", "smithing"), (R("sword:iron").Station, R("sword:iron").Craft)); Assert.Equal(("workbench", "carpentry"), (R("bow:oak").Station, R("bow:oak").Craft)); Assert.Equal("tailoring", R("robes:linen").Craft);
        Assert.Equal([("oak", 3), ("shard", 1)], R("wand:oak:fire").Takes); Assert.Equal([("iron", 3), ("steel", 1)], R("sword:iron+steel").Takes);
    }

    /// <summary>Potions and other consumables cost 1.2 times what goes into them, and practice pieces two and a half times, as gear does.</summary>
    [Fact]
    public void PricesFollowFromWhatGoesIn()
    {
        foreach (var r in Content.Recipes.Values.Where(r => r.Gear is null && !Golems.Makes(r) && Content.Materials[r.Makes].Kind is not ("dish" or "claim")))   // a claim stone has a price of its own
        {
            if (r.Mixes is { } two) { Assert.Equal(0.75 * (Outfit.Price(Content, Content.Materials[two.One.Makes]) + Outfit.Price(Content, Content.Materials[two.Other.Makes])), Outfit.Price(Content, Content.Materials[r.Makes]), 9); continue; }
            var cost = r.Takes.Sum(t => t.Count * Outfit.Price(Content, Content.Materials[t.Id])) / r.Count; var kind = Content.Materials[r.Makes].Kind;
            Assert.Equal(cost * (kind == "practice" ? 2.5 : 1.2), Outfit.Price(Content, Content.Materials[r.Makes]), 9);
        }
        Assert.Equal(5, Outfit.Price(Content, Content.Materials[Crafting.DishId("wheat", "apple")])); Assert.Equal((5, 20), (Outfit.Price(Content, Content.Materials["healing_draught~crude"]), Outfit.Price(Content, Content.Materials["iron_skin_tonic~masterwork"])));
        Assert.Equal(4, Outfit.Price(Content, Content.Materials["unseen~crude"]));
    }

    [Fact]
    public void TwentyTwoPlainFoodsMake231Dishes()
    {
        var dishes = Content.Recipes.Values.Where(r => r.Craft == Crafting.Cooking).ToList(); Assert.Equal(462, dishes.Count); Assert.Equal(231, dishes.Select(r => Crafting.DishKind(r.Takes[0].Id, r.Takes[1].Id)).Distinct().Count());
        Assert.Equal("Trout and Wild Onion", Content.Name("material", Crafting.DishId("river_trout", "wild_onion"))); Assert.Equal("Crude Healing Draught", Content.Name("material", "healing_draught~crude"));
        Assert.All(Content.Materials.Keys, id => Assert.NotEqual(id, Content.Name("material", id)));
    }

    [Fact]
    public void OnlyCommonRecipesAreKnownAndALessonOpensOneKindOfGear()
    {
        var f = Ranked(Start(skills: "smithing"), 20); Has(f, ("steel", 8), ("iron", 4)); Assert.Equal(WorkUse.Ready, f.CanMake(R("sword:iron"))); Assert.Equal(WorkUse.Unknown, f.CanMake(R("sword:steel"))); Assert.Equal(WorkUse.Unknown, f.StartWork("sword:steel"));
        f.Life.AddDistinct(Crafting.Learned, "sword.fine"); Assert.Equal(WorkUse.Ready, f.CanMake(R("sword:steel"))); Assert.Equal(WorkUse.Unknown, f.CanMake(R("spear:steel")));
        Assert.DoesNotContain(Content.Recipes.Values, r => r.Learn is null && r.Luck && r.Grade != "common" && !Golems.Makes(r) && (r.Mixes is not { } two || two.One.Learn is null && two.Other.Learn is null));
    }

    [Fact]
    public void AChestSometimesTeachesSomethingNew()
    {
        var f = Start(); var all = Crafting.Lessons(f.Life, "fine").Count; Assert.Equal(12 + 3, all); var taught = 0; const int chests = 20000; var luck = new SavedLuck(5); var known = NewLife();
        for (var i = 0; i < chests; i++) if (Loot.Chest(Content, "shard", luck, known).Lesson is not null) taught++;
        Assert.Equal(0.1, taught / (double)chests, 0.01); foreach (var lesson in Crafting.Lessons(known, "fine")) known.AddDistinct(Crafting.Learned, lesson); for (var i = 0; i < 200; i++) Assert.Null(Loot.Chest(Content, "shard", luck, known).Lesson);
        for (var i = 0; i < 100; i++) f.Plunder(core: false); Assert.InRange(f.Life.DistinctCount(Crafting.Learned), 3, 15); Assert.All(Crafting.Lessons(f.Life, "fine"), id => Assert.False(f.Life.HasMet(Crafting.Learned, id)));
    }

    // ---- how good it gets ---------------------------------------------------------------------

    private static string Odds(LiveCombat f, string id) => string.Join(" ", Crafting.Chances(f.Life, R(id)).Select(w => FormattableString.Invariant($"{w.Quality ?? "ruined"} {w.Chance:0.##}")));

    [Fact]
    public void TheLowestOfMaterialSkillAndRankDecides()
    {
        Assert.Equal("crude 1", Odds(Start(), "sword:iron")); Assert.Equal("standard 0.75 crude 0.25", Odds(Start(skills: "smithing"), "sword:iron")); Assert.Equal("crude 1", Odds(Start(skills: "smithing"), "bow:oak"));
        Assert.Equal("standard 0.75 crude 0.25", Odds(Ranked(Start(skills: "smithing"), 60), "sword:iron"));   // no better than its iron
        Assert.Equal("fine 0.75 standard 0.25", Odds(Ranked(Start(skills: "smithing"), 20), "sword:steel")); Assert.Equal("fine 0.75 standard 0.25", Odds(Ranked(Start(skills: "smithing"), 60), "sword:skysteel"));   // no better than a Basic skill
        Assert.Equal((1, 1, 2, 3), (Crafting.Rank(Start().Life), Crafting.Rank(Ranked(Start(), 19).Life), Crafting.Rank(Ranked(Start(), 20).Life), Crafting.Rank(Ranked(Start(), 60).Life)));
    }

    [Fact]
    public void OneUnitAboveTheRankIsAGamble()
    {
        const string gamble = "fine 0.55 standard 0.3 crude 0.05 ruined 0.1"; Assert.Equal(gamble, Odds(Start(skills: "smithing"), "sword:iron+steel")); Assert.Equal(gamble, Odds(Start(skills: "alchemy"), "iron_skin_tonic")); Assert.Equal("crude 0.9 ruined 0.1", Odds(Start(), "sword:iron+steel"));
        Assert.True(Crafting.TooHard(Start().Life, R("sword:steel"))); Assert.True(Crafting.TooHard(Start().Life, R("sleep_pollen"))); Assert.False(Crafting.TooHard(Ranked(Start(), 20).Life, R("sword:steel"))); Assert.True(Crafting.TooHard(Start().Life, R("sword:steel+skysteel")));
        Assert.False(Crafting.Risky(Ranked(Start(), 20).Life, R("iron_skin_tonic")));
    }

    [Fact]
    public void TheDiceFallAsTheTableSays()
    {
        var f = Start(skills: "smithing"); var luck = new SavedLuck(9); var fell = new Dictionary<string, int>(); const int rolls = 40000; for (var i = 0; i < rolls; i++) { var q = Crafting.Roll(f.Life, R("sword:iron+steel"), luck) ?? "ruined"; fell[q] = fell.GetValueOrDefault(q) + 1; }
        foreach (var (quality, chance) in Crafting.Chances(f.Life, R("sword:iron+steel"))) Assert.Equal(chance, fell[quality ?? "ruined"] / (double)rolls, 0.01);
    }

    /// <summary>The best anybody can ever get for something is what a merchant pays, whatever they think of the seller. So with the luckiest hand, and bought at the listed price, nothing may bring more than it cost.</summary>
    [Fact]
    public void NothingFromAStallCanBeTurnedIntoProfit()
    {
        // The best price any standing gives. The town pays everyone the same for what they sell.
        var buyers = Enumerable.Range(-20, 41).Select(n => { var l = NewLife(); l.Standings[Reputation.TownRuler].Now = n * 5; return l; }).ToList(); Assert.Contains(buyers, l => Reputation.TierOf(l, Reputation.TownRuler) == Tier.Sworn);
        int Best(MaterialDef m) => buyers.Min(l => Merchant.Asks(l, m)); int BestGear(Gear g) => buyers.Min(l => Merchant.Asks(l, g)); int Cost(Recipe r) => r.Takes.Sum(t => t.Count * Best(Content.Materials[t.Id])); int Paid(string id) => Merchant.Pays(Content, Content.Materials[id]); var tried = 0; string[] all = [.. Crafting.Crafts];
        foreach (var points in new[] { 0, 20, 60, 150 }) foreach (var skilled in new[] { false, true })
        {
            var life = Start().Life; if (skilled) { foreach (var id in all) life.Skills[id] = new SkillState { Id = id }; } var set = 0; foreach (var s in life.Skills.Values) { s.Level = Math.Max(1, points / 5); set++; }
            foreach (var r in Content.Recipes.Values.Where(r => !Crafting.TooHard(life, r) && r.Takes.All(t => Content.Materials[t.Id].Sold)))
                foreach (var (quality, _) in Crafting.Chances(life, r))
                {
                    var back = quality is null ? Crafting.Scrap(Content, r).Sum(s => s.Count * Paid(s.Id)) : r.Gear is { } g ? Merchant.Pays(Content, new Gear { Kind = g.Kind, Material = g.Material, Quality = quality }) : r.Count * Paid(Crafting.Variant(Content.Materials[r.Makes], quality)); tried++;
                    Assert.True(back <= Cost(r), $"{r.Id} {quality}: {Cost(r)} in, {back} out");
                }
        }
        Assert.True(tried > 500);
        foreach (var race in new[] { "human", "goblin" }) foreach (var g in Merchant.Gear(Content)) Assert.True(Crafting.Salvage(NewLife(race), g) * Paid(g.Material) < BestGear(g));
        // Someone honored may buy a Fine piece at its price, and take it apart or sell it.
        foreach (var race in new[] { "human", "goblin" }) foreach (var def in Content.Gear.Values.Where(d => !d.Natural)) foreach (var m in Content.Materials.Values.Where(m => m.Grade == "fine" && def.MadeOf.Contains(m.Kind)))
        { var g = new Gear { Kind = def.Id, Material = m.Id, Quality = "fine" }; Assert.True(Math.Max(Merchant.Pays(Content, g), Crafting.Salvage(NewLife(race), g) * Paid(m.Id)) < BestGear(g), g.Kind); }
        // Nothing bought gets better by a kit either: new gear needs none, and found gear isn't bought.
        Assert.All(Content.Materials.Values.Where(m => m.Sold), m => Assert.True(Paid(m.Id) < Best(m)));
    }

    /// <summary>Deep Forge: the forge is wherever a Dwarf stands. Everything else about the work is the same, so nothing gets cheaper or better.</summary>
    [Fact]
    public void OnlyADwarfWorksAtAForgeThatIsNotThere()
    {
        foreach (var race in Content.Races.Keys) { var l = Start(race).Life; foreach (var station in Content.Recipes.Values.Select(r => r.Station).Distinct()) Assert.Equal(race == "dwarf" && station == Crafting.Forge, Crafting.Anywhere(l, station)); l.Belongings = null; Assert.False(Crafting.Anywhere(l, Crafting.Forge)); }
        var dwarf = Start("dwarf"); var human = Start(); foreach (var r in Content.Recipes.Values.Where(r => r.Station == Crafting.Forge)) { Assert.Equal(Crafting.Chances(human.Life, r), Crafting.Chances(dwarf.Life, r)); Assert.Equal(Crafting.Knows(human.Life, r), Crafting.Knows(dwarf.Life, r)); }
        Has(dwarf, ("iron", 9)); dwarf.Engage(Boar()); Assert.Equal(WorkUse.NotNow, dwarf.StartWork("sword:iron")); Assert.Equal(9, Of(dwarf, "iron"));
    }

    // ---- at the station --------------------------------------------------------------------------

    [Fact]
    public void WorkTakesItsTimeAndGoesOnToTheNextPiece()
    {
        var f = Has(Start(), ("iron", 9)); List<Finished> made = []; Recipe? stopped = null; var why = WorkUse.Ready; f.Made += made.Add; f.WorkStopped += (r, w) => { stopped = r; why = w; };
        Assert.Equal(WorkUse.Ready, f.StartWork("sword:iron", 5)); f.Advance(0.1); Assert.Equal(5, Of(f, "iron")); Wait(f, 239); Assert.Empty(made); Wait(f, 1); Assert.Single(made); Assert.Equal("crude", made[0].Quality); Assert.Equal("sword", f.Life.Belongings!.Bag[0].Kind); Assert.False(f.Life.Belongings.Bag[0].Starting);
        Wait(f, 245); Assert.Equal(2, made.Count); Assert.Null(f.Work); Assert.Equal(("sword:iron", WorkUse.Lacking), (stopped!.Id, why)); Assert.Equal(1, Of(f, "iron"));   // the materials ran out
        Assert.Equal(WorkUse.Lacking, f.StartWork("sword:iron")); Assert.Equal((2, 2), (f.Life.Counter(Counters.Crafts), f.Life.Counter(LiveCounters.ItemsForged))); Assert.True(f.Life.PlayMinutes > 8);
    }

    [Fact]
    public void WalkingAwayKeepsWhatIsDoneAndAFightStopsTheWork()
    {
        var f = Has(Start(), ("iron", 4)); var made = 0; f.Made += _ => made++; f.StartWork("sword:iron"); Wait(f, 100); f.StopWork(); Assert.Equal(100 / 240.0, f.WorkShare(R("sword:iron")), 3); Wait(f, 300); Assert.Equal(0, made); Assert.Equal(0, Of(f, "iron"));
        f.StartWork("sword:iron"); var stopped = WorkUse.Ready; f.WorkStopped += (_, w) => stopped = w; Wait(f, 40); var foe = Boar(); f.Engage(foe); f.Advance(0.1); Assert.Null(f.Work); Assert.Equal(WorkUse.NotNow, stopped); Assert.Equal(WorkUse.NotNow, f.StartWork("sword:iron"));
        foe.Hp = 0; f.Advance(0.1); Assert.Equal(WorkUse.Ready, f.StartWork("sword:iron")); Wait(f, 101); Assert.Equal(1, made);   // 140 of 240 seconds were done
    }

    [Fact]
    public void OneLongStepIsAsGoodAsManyShortOnes()
    {
        string Told(double step) { var f = Has(Start(skills: "smithing", seed: 4), ("iron", 40)); f.StartWork("sword:iron", 9); Wait(f, 2400, step); return string.Join(" ", f.Life.Belongings!.Bag.Select(g => g.Quality)) + Of(f, "iron") + " " + f.Life.XpEarned.ToString("F6", System.Globalization.CultureInfo.InvariantCulture); }
        Assert.Equal(Told(0.5), Told(600)); Assert.Equal(9, Told(600).Split(' ').Length - 1 );
    }

    /// <summary>Work is no pause: the day goes on, hunger comes, potions wear off and a meal ends.</summary>
    [Fact]
    public void WorkStopsNeitherHungerNorTheClock()
    {
        var f = Has(Start(), ("iron", 400), ("swiftness", 1), (Crafting.DishId("boar_meat", "carrot"), 1)); f.Use("swiftness"); Wait(f, 1.1); Assert.Equal("speed", f.Boost); f.StartWork("sword:iron", 99); Wait(f, 31); Assert.Null(f.Boost);
        Assert.False(Food.Hungry(f.Life)); var clock = f.Life.ClockMinutes; Wait(f, 7200, 1); Assert.True(Food.Hungry(f.Life)); Assert.Equal(120, f.Life.ClockMinutes - clock, 6); Assert.NotNull(f.Work);
    }

    [Fact]
    public void RuinedWorkLeavesHalfTheCommonMaterialsAndNoCrystal()
    {
        Assert.Equal([("iron", 1)], Crafting.Scrap(Content, R("sword:iron+steel"))); Assert.Equal([("oak", 1)], Crafting.Scrap(Content, R("staff:oak:fire"))); Assert.Empty(Crafting.Scrap(Content, R("healing_draught")));
        for (var seed = 1; ; seed++)
        {
            var f = Has(Start("goblin", seed, "smithing"), ("iron", 3), ("steel", 1)); Finished? done = null; f.Made += d => done = d; f.StartWork("sword:iron+steel"); Wait(f, 241, 1); if (done!.Quality is not null) continue;
            Assert.Equal(1, Of(f, "iron")); Assert.Empty(f.Life.Belongings!.Bag); Assert.Equal(0, f.Life.Counter(LiveCounters.ItemsForged)); Assert.True(f.Life.Skills["smithing"].Points > 0); Assert.Equal(30 * 0.3, f.Life.XpEarned, 6); break;
        }
    }

    [Fact]
    public void AFinishedPieceIsOneCraftEventAndAMinutesWorkAThird()
    {
        double Gains(string id, params (string, int)[] takes) { var f = Has(Start("goblin"), takes); f.StartWork(id); Wait(f, 481, 1); return f.Life.XpEarned / 10; }
        Assert.Equal(3, Gains("sword:iron", ("iron", 4)), 6); Assert.Equal(3, Gains("healing_draught", ("sunwort", 1), ("shard", 1)), 6); Assert.Equal(1, Gains("iron_nails", ("iron", 1)), 6); Assert.Equal(1, Gains(Crafting.DishId("wheat", "apple"), ("wheat", 1), ("apple", 1)), 6);
    }

    // ---- the craft skills ----------------------------------------------------------------------------

    [Fact]
    public void TheDeedsOfTheCatalogOpenTheCraftSkills()
    {
        var f = Has(Start(), ("iron", 99), ("oak", 99), ("linen", 99), ("sunwort", 99), ("shard", 99)); void Make(string id, int n) { Assert.Equal(WorkUse.Ready, f.StartWork(id, n)); Wait(f, n * R(id).Minutes * 60 + 1, 1); }
        Make("iron_nails", 19); Assert.False(f.Life.Skills.ContainsKey("smithing")); Make("iron_nails", 1); Assert.True(f.Life.Skills.ContainsKey("smithing")); Make("linen_glove", 20); Assert.True(f.Life.Skills.ContainsKey("tailoring")); Make("oak_spoon", 20); Assert.True(f.Life.Skills.ContainsKey("carpentry"));
        Make("healing_draught", 6); Assert.False(f.Life.Skills.ContainsKey("alchemy")); Make("healing_draught", 1); Assert.True(f.Life.Skills.ContainsKey("alchemy")); Assert.Equal(21, Of(f, "healing_draught~crude")); Assert.Equal(0, f.Life.DistinctCount(Crafting.Dishes));
        var foods = Content.Materials.Values.Where(Crafting.IsFood).Select(m => m.Id).ToList(); foreach (var id in foods) f.Life.Belongings!.Goods[id] = 99; var dishes = 0;
        for (var a = 0; a < 9; a++) for (var b = a + 1; b < 9 && dishes < 30; b++) { Assert.False(f.Life.Skills.ContainsKey("cooking")); Make(Crafting.DishId(foods[a], foods[b]), 1); Make(Crafting.DishId(foods[b], foods[a]), 1); dishes++; }
        Assert.True(f.Life.Skills.ContainsKey("cooking"));
    }

    // ---- gathering --------------------------------------------------------------------------------------

    [Fact]
    public void PickingTakesThreeSecondsAndABlowBreaksItOff()
    {
        var f = Start(); var got = 0; f.Gathered += (_, _, _, _) => got++; Assert.Equal(ItemUse.Done, f.Gather("sunwort")); Assert.Null(f.StartSwing()); Wait(f, 2.8); Assert.Equal(0, got); Wait(f, 0.3); Assert.Equal((1, 1), (got, Of(f, "sunwort")));
        f.Gather("sunwort"); f.StopGathering(); Wait(f, 4); Assert.Equal(1, got); Assert.NotNull(f.StartSwing()); Wait(f, 2); f.Gather("sunwort"); var foe = Boar(); f.Engage(foe); foe.NextAttack = 0; Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(foe, true)!.Value.Outcome); Assert.Null(f.Gathering);
        Assert.Equal(ItemUse.NotNow, f.Gather("sunwort")); Assert.Equal(ItemUse.NotHere, Start().Gather("steel"));
    }

    [Theory]
    [InlineData("sunwort", null, 1.0, 0.1)]
    [InlineData("sunwort", "herbalism", 1.2, 0.1)]
    [InlineData("iron", "mining", 1.2, 0.15)]
    [InlineData("river_trout", "fishing", 1.2, 0.1)]
    [InlineData("oak", "herbalism", 1.0, 0.1)]
    public void ASpotGivesWhatTheNumbersSay(string what, string? skill, double units, double shards)
    {
        var f = Start(skills: skill is null ? [] : [skill]); const int times = 20000; for (var i = 0; i < times; i++) { f.Gather(what); f.Advance(3.001); if (i % 20 == 0) { units -= Of(f, what) / (double)times; shards -= Of(f, "shard") / (double)times; f.Life.Belongings!.Goods.Clear(); } }
        Assert.Equal(0, units - Of(f, what) / (double)times, 0.01); Assert.Equal(0, shards - Of(f, "shard") / (double)times, 0.01);
    }

    [Fact]
    public void FiftyPlantsOfTenKindsTeachHerbalism()
    {
        var f = Start(); var plants = Content.Materials.Values.Where(m => m.Gather == "plant").Select(m => m.Id).ToList(); Assert.True(plants.Count >= 10); void Pick(string id) { f.Gather(id); f.Advance(3.01); f.Life.Belongings!.Goods.Clear(); }
        for (var i = 0; i < 60; i++) Pick(plants[i % 9]); Assert.False(f.Life.Skills.ContainsKey("herbalism")); Pick(plants[9]); Assert.True(f.Life.Skills.ContainsKey("herbalism"));
        var slime = Start("slime"); slime.Gather("wheelflower"); slime.Advance(3.01); slime.Gather("iron"); slime.Advance(3.01); Assert.Equal((1, 1, 2), (slime.Life.Counter(Counters.RareMaterials), slime.Life.Counter(Counters.OreAbsorbs), slime.Life.DistinctCount("materials")));
    }

    [Fact]
    public void ABoarAlwaysLeavesItsMeat() { var luck = new SavedLuck(2); for (var i = 0; i < 50; i++) Assert.Equal(1, Loot.From(Content, Content.Creatures["dire_boar"], luck).Goods["boar_meat"]); }

    // ---- potions that last ------------------------------------------------------------------------------------

    private static LiveCombat Drank(string id, string race = "human") { var f = Has(Start(race), (id, 1)); Assert.Equal(ItemUse.Done, f.Use(id)); Wait(f, 1.05, 0.05); return f; }

    [Fact]
    public void APotionLastsAsLongAsItsCardSaysAndASecondOneReplacesIt()
    {
        var f = Drank("swiftness"); Assert.Equal(1.2, f.MoveMultiplier, 9); Has(f, ("iron_skin_tonic", 1)); Assert.Equal(ItemUse.NotYet, f.Use("iron_skin_tonic")); Wait(f, 29.7); Assert.Equal(1.2, f.MoveMultiplier, 9); Wait(f, 0.4); Assert.Equal(1, f.MoveMultiplier, 9);
        f = Drank("swiftness~crude"); Assert.Equal(1.16, f.MoveMultiplier, 9); Assert.Equal(0.24, Content.Materials["healing_draught~crude"].Use!.Health, 9); Assert.Equal(8, Content.Materials["unseen~crude"].Use!.Lasts, 9); Assert.Equal(20 * 1.15, Content.Materials["iron_skin_tonic"].Use!.Strength, 9);
        var g = Drank("iron_skin_tonic~standard"); double Hit(LiveCombat of) { var foe = Boar(); of.Engage(foe); foe.NextAttack = 0; var luck = new List<double>(); for (var i = 0; i < 200; i++) { of.Life.Hp = 100; foe.NextAttack = 0; luck.Add(of.FoeStrikes(foe, true)!.Value.Damage); } return luck.Average(); }
        Assert.Equal(1 / 1.2, Hit(g) / Hit(Start()), 0.01);
        var both = Drank("swiftness"); Has(both, ("unseen", 1)); Wait(both, 30); both.Use("unseen"); Wait(both, 1.05, 0.05); Assert.Equal("unseen", both.Boost); Assert.Equal(1, both.MoveMultiplier, 9);
    }

    /// <summary>A Cooling Draught counts as prepared for one day in this world, in hot lands, beside any other potion.</summary>
    [Fact]
    public void EveryLandHasSomethingToPrepareWithAndTownsSellIt()
    {
        foreach (var (land, dangers) in Content.Config.Spec.Hazards.Regions)
        {
            var with = Content.Materials.Values.Single(m => m.Plain is null && m.Mixed is null && m.Use is { Days: > 0 } use && (use.Prepares ?? m.Id) == dangers.PreparedBy); Assert.True(with.Sold, land); Assert.Contains(Content.RecipeDefs, r => r.Makes == with.Id && r.Count == 3);
            var f = Has(new LiveCombat(Content, Start().Life, Content.Regions["sunfields"], new SavedLuck(1), null, new SavedLuck(5)) { Outside = new Surroundings(land, 1) }, (with.Id, 1)); Assert.Equal(ItemUse.Done, f.Use(with.Id)); Wait(f, 1.05, 0.05); Assert.Equal(40, f.PreparedFor, 0.01);
        }
    }

    [Fact]
    public void ATorchLightsTheWayAndHidesNobody()
    {
        var f = Has(new LiveCombat(Content, Start().Life, Content.Regions["sunfields"], new SavedLuck(1), null, new SavedLuck(5)) { Outside = new Surroundings("underdeep", 3) }, ("torch", 3), ("healing_draught", 1)); Assert.Equal(8, Outfit.Price(Content, Content.Materials["torch"])); Assert.Null(Content.Recipes["torch"].Craft);
        f.Dim = true; Assert.True(f.Dim); f.Use("torch"); Wait(f, 1.05, 0.05); Assert.InRange(f.LitFor, 39.9, 40); Assert.False(f.Dim); Assert.Equal(0, f.PotionReadyIn); Assert.Equal(2, f.Life.Belongings!.Goods["torch"]);
        Assert.Equal(ItemUse.Done, f.Use("torch")); Assert.Equal(0, f.LitFor); Assert.True(f.Dim); Assert.Equal(2, f.Life.Belongings.Goods["torch"]);   // put out by hand: no new one is spent
        f.Use("torch"); Wait(f, 1.05, 0.05); Assert.True(f.LitFor > 39); Assert.Equal(1, f.Life.Belongings.Goods["torch"]); f.Wade(false, false); Assert.True(f.LitFor > 39); f.Wade(true, false); Assert.Equal(0, f.LitFor);
    }

    [Fact]
    public void ACoolingDraughtPreparesForHotLandsForADay()
    {
        var land = new Surroundings("sunfields", 1); LiveCombat Out(params (string, int)[] has) { var f = new LiveCombat(Content, Start().Life, Content.Regions["sunfields"], new SavedLuck(1), null, new SavedLuck(5)) { Outside = land }; return Has(f, has); }
        var f = Out(("cooling_draught", 1), ("swiftness", 1)); Assert.Equal(0, f.PreparedFor); Assert.Equal(ItemUse.Done, f.Use("cooling_draught")); Wait(f, 1.05, 0.05); Assert.Equal(40, f.PreparedFor, 0.01); Assert.False(f.Life.Belongings!.Goods.ContainsKey("cooling_draught"));
        Wait(f, 31); f.Use("swiftness"); Wait(f, 1.05, 0.05); Assert.Equal("speed", f.Boost); Assert.True(f.PreparedFor > 39); f.Outside = land with { Region = "frostreach" }; Assert.Equal(0, f.PreparedFor);
        f.Outside = land with { Safe = true }; f.Advance(39 * 60); Assert.InRange(f.PreparedFor, 0.1, 1); f.Advance(60); Assert.Equal(0, f.PreparedFor); Assert.Empty(f.Life.Prepared);
        var crude = Out(("cooling_draught~crude", 1)); crude.Use("cooling_draught~crude"); Wait(crude, 1.05, 0.05); Assert.Equal(32, crude.PreparedFor, 0.01);
        int Hits(bool drinks) { var n = 0; for (ulong dice = 0; dice < 300; dice++) { var g = new LiveCombat(Content, Start().Life, Content.Regions["sunfields"], new SavedLuck(1), null, new SavedLuck(dice * 7919)) { Outside = land }; if (drinks) g.Life.Prepared["cooling_draught"] = 1e9; g.Dangers!.Advance(36000, land with { Prepared = g.PreparedFor > 0 }); if (g.Dangers.Coming is not null) n++; } return n; }
        Assert.InRange(Hits(true) / (double)Hits(false), 0.35, 0.7);
        double After(bool drinks) { var g = Out(); if (drinks) g.Life.Prepared["cooling_draught"] = 1e9; for (var i = 0; i < 200 && g.Dangers!.Coming?.Sudden != true; i++) { g.Dangers!.Clear(); g.Dangers.Advance(1e7, land); } Wait(g, 4); return g.Life.LingeringDamage; }
        Assert.True(After(false) > 0); Assert.Equal(0, After(true));
    }

    [Fact]
    public void NobodyIsEverMoreThanHalfAgainAsFast()
    {
        var f = Drank("swiftness", "beastfolk"); f.Life.FormsTaken.Add("wildblood"); var foe = Boar(0.1); f.StartSwing(); f.SwingLands(foe); Assert.Equal(1.5, f.MoveMultiplier, 9);
        f = Drank("swiftness~legendary", "beastfolk"); f.Life.FormsTaken.Add("wildblood"); foe = Boar(0.1); f.StartSwing(); f.SwingLands(foe); Assert.Equal(1.5, f.MoveMultiplier, 9);
    }

    [Fact]
    public void UnseenHidesUntilHarmIsDoneAndEndsNoFight()
    {
        var f = Start(); var foe = Boar(); f.Engage(foe); f.StartSwing(); f.SwingLands(foe); Has(f, ("unseen~standard", 1)); Wait(f, 1); f.Use("unseen~standard"); Wait(f, 1.05, 0.05); Assert.True(f.Unseen); foe.NextAttack = 0; Assert.Null(f.FoeStrikes(foe, true));
        EncounterSummary? end = null; for (var i = 0; i < 95; i++) end ??= f.Advance(0.1); Assert.Null(end); Assert.True(f.InFight); Assert.True(f.Unseen); Wait(f, 0.6); Assert.False(f.Unseen); Assert.NotNull(f.FoeStrikes(foe, true)); Assert.Equal(0, f.Life.XpEarned);
        foreach (var harm in new Action<LiveCombat, Foe>[] { (x, _) => x.StartSwing(), (x, y) => x.StartSkill("ember_bolt", [y]), (x, y) => { x.FillWill(); x.StartSkill("power_strike", [y]); } }) { var g = Has(Start(skills: ["ember_bolt", "power_strike"]), ("unseen", 1)); g.Use("unseen"); Wait(g, 1.05, 0.05); Assert.True(g.Unseen); harm(g, Boar()); Assert.False(g.Unseen); }
    }

    [Fact]
    public void SmokeHidesFromTheFoesNearbyOnly()
    {
        var f = Has(Start(), ("smoke_bomb", 2)); Foe near = Boar(), far = Boar(); f.Engage(near); f.Engage(far); near.NextAttack = far.NextAttack = 0; IReadOnlyList<Foe> Around(double m) { Assert.Equal(5, m); return [near]; }
        Assert.Equal(ItemUse.NoNeed, f.Use("smoke_bomb", _ => [])); Assert.Equal(2, Of(f, "smoke_bomb")); Assert.Equal(ItemUse.Done, f.Use("smoke_bomb", Around)); Assert.False(f.Sees(near)); Assert.True(f.Sees(far)); Assert.Null(f.FoeStrikes(near, true)); Assert.NotNull(f.FoeStrikes(far, true));
        Wait(f, 4.1); Assert.True(f.Sees(near)); Assert.True(f.InFight); Assert.Equal(ItemUse.NotYet, f.Use("smoke_bomb", Around));
    }

    [Fact]
    public void PollenPutsTheNearestFoeToSleepByTheUsualRules()
    {
        var f = Has(Start(), ("sleep_pollen~standard", 9)); Foe near = Boar(), far = Boar(); f.Engage(near); f.Engage(far); var times = new List<double>(); for (var i = 0; i < 2; i++) { f.Use("sleep_pollen~standard", _ => [near, far]); times.Add(f.HelplessFor(near)); Assert.Equal(0, f.HelplessFor(far)); f.StartSwing(); f.SwingLands(near); Assert.Equal(0, f.HelplessFor(near)); Wait(f, 31); }
        Assert.Equal([6, 6], times.Select(t => Math.Round(t, 6))); Assert.Equal(7, Of(f, "sleep_pollen~standard")); f.Inflict(far, "stun"); f.Use("sleep_pollen~standard", _ => [far]); Assert.Equal(3, f.HelplessFor(far), 6);   // the second control in a row holds half as long
        var champion = new Foe { Def = Content.Creatures["slayer"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 }; Wait(f, 31); f.Use("sleep_pollen~standard", _ => [champion]); Assert.Equal(3, f.HelplessFor(champion), 6);
    }

    // ---- food ---------------------------------------------------------------------------------------------------

    [Fact]
    public void ADishHelpsForADayByWhatWentInFirst()
    {
        var f = Start(); var before = LifeEngine.Derive(f.Life); string Crude(string a, string b) => Crafting.DishId(a, b) + "~crude"; void Eat(string id) { Has(f, (id, 1)); Assert.Equal(ItemUse.Done, f.Use(id)); }
        Eat(Crude("boar_meat", "carrot")); Assert.Equal(before.MaxHp * 1.05, LifeEngine.Derive(f.Life).MaxHp, 9); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; Eat(Crafting.DishId("river_trout", "carrot")); Assert.Equal((before.MaxHp, before.MaxMotes * 1.1), (LifeEngine.Derive(f.Life).MaxHp, LifeEngine.Derive(f.Life).MaxMotes)); Assert.Equal(before.MaxHp, f.Life.Hp, 9);
        Wait(f, 39 * 60, 1); Assert.Equal(before.MaxMotes * 1.1, LifeEngine.Derive(f.Life).MaxMotes, 9); f.Life.Motes = LifeEngine.Derive(f.Life).MaxMotes; Wait(f, 61, 1); Assert.Equal(before, LifeEngine.Derive(f.Life)); Assert.Equal(before.MaxMotes, f.Life.Motes, 9);
        double Rests(LiveCombat g) { g.Life.Hp = 10; g.Advance(1); return g.Life.Hp - 10; } var usual = Rests(Start()); Eat(Crafting.DishId("carrot", "boar_meat")); Assert.Equal(1.1, Rests(f) / usual, 6);
        var foe = Boar(); f.Engage(foe); Has(f, (Crude("wheat", "apple"), 1)); Assert.Equal(ItemUse.NotNow, f.Use(Crude("wheat", "apple"))); Assert.DoesNotContain(f.Belt, id => id.StartsWith("dish"));
    }

    [Fact]
    public void HungerHalvesRestAfterThreeDays()
    {
        double Rests(LiveCombat g) { g.Life.Hp = 10; g.Advance(1); return g.Life.Hp - 10; } var f = Start(); var usual = Rests(f); Wait(f, 7100, 10); Assert.False(Food.Hungry(f.Life)); Wait(f, 100, 10); Assert.True(Food.Hungry(f.Life)); Assert.Equal(0.5, Rests(f) / usual, 6);
        Has(f, (Crafting.DishId("wheat", "apple") + "~crude", 1)); f.Use(Crafting.DishId("wheat", "apple") + "~crude"); Assert.False(Food.Hungry(f.Life)); Assert.Equal(1.05, Rests(f) / usual, 6);
        foreach (var (race, hungry) in new[] { ("slime", true), ("goblin", true), ("skeleton", false), ("wisp", false), ("clay_golem", false) }) { var l = NewLife(race); l.Belongings = new Belongings(); l.PlayMinutes = 500; Assert.Equal(hungry, Food.Hungry(l)); }
        var bot = NewLife(); bot.PlayMinutes = 500; Assert.False(Food.Hungry(bot));   // lives without things, such as the simulator's
    }

    // ---- taking apart and mending -----------------------------------------------------------------------------------

    [Fact]
    public void SalvageGivesHalfAndAGoblinThreeQuartersAndOnePieceMore()
    {
        int Back(string race, string kind) { var f = Start(race); var g = new Gear { Kind = kind, Material = "iron", Condition = 0 }; f.Life.Belongings!.Bag.Add(g); Assert.Equal(ItemUse.Done, f.Salvage(g)); Assert.Empty(f.Life.Belongings.Bag); return Of(f, "iron"); }
        Assert.Equal((2, 4, 1, 3, 4, 7), (Back("human", "sword"), Back("goblin", "sword"), Back("human", "shield"), Back("goblin", "shield"), Back("human", "plate"), Back("goblin", "plate")));
        var s = Start(); var first = new Gear { Kind = "sword", Material = "iron", Starting = true }; s.Life.Belongings!.Bag.Add(first); Assert.Equal(ItemUse.NotForSale, s.Salvage(first)); s.Life.Belongings.Main = new Gear { Kind = "sword", Material = "iron" }; Assert.Equal(ItemUse.NotHere, s.Salvage(s.Life.Belongings.Main));
    }

    [Fact]
    public void AKitOfTheRightGradeMendsAPieceInAMinute()
    {
        var f = Has(Start(), ("repair_kit", 1)); var own = f.Life.Belongings!; own.Main = new Gear { Kind = "sword", Material = "steel", Condition = 0 }; own.Suit = new Gear { Kind = "jerkin", Material = "leather", Condition = 0.4 };
        Assert.Equal(ItemUse.NotForSale, f.RepairWithKit(own.Main)); Assert.Equal(ItemUse.Done, f.RepairWithKit(own.Suit)); Wait(f, 59); Assert.Equal((0.4, 1), (own.Suit.Condition, Of(f, "repair_kit"))); Wait(f, 1.1); Assert.Equal((1, 0), (own.Suit.Condition, Of(f, "repair_kit")));
        Has(f, ("fine_repair_kit", 1)); f.RepairWithKit(own.Main); Wait(f, 30); f.Engage(Boar()); f.Advance(0.1); Assert.Null(f.Repairing); Assert.Equal(1, Of(f, "fine_repair_kit"));
        var golem = Has(Start("clay_golem"), ("repair_kit", 1), ("healing_draught", 1)); golem.Life.Hp = 10; Assert.Equal(["repair_kit"], golem.Belt.Where(id => id == "repair_kit")); Assert.Equal(ItemUse.NoHelp, golem.Use("healing_draught")); Assert.Equal(ItemUse.Done, golem.Use("repair_kit")); Assert.Equal(ItemUse.NoHelp, Has(Start(), ("repair_kit", 1)).Use("repair_kit"));
    }

    // ---- saving ----------------------------------------------------------------------------------------------------------

    [Fact]
    public void WorkGoesOnAfterTheGameWasClosed()
    {
        string Play(int every)
        {
            var f = Has(Start(skills: "smithing", seed: 3), ("iron", 30), ("repair_kit", 2)); f.Life.Belongings!.Suit = new Gear { Kind = "jerkin", Material = "leather", Condition = 0.2 }; f.Life.Belongings.Bag.Add(new Gear { Kind = "sword", Material = "iron", Condition = 0.1 }); var seed = 7UL; var luck = new SavedLuck(seed); f = new LiveCombat(Content, f.Life, f.Region, luck);
            for (var i = 1; i <= 1500; i++)
            {
                if (i == 1) f.RepairWithKit(f.Life.Belongings!.Bag[0]); if (i == 90) f.StartWork("sword:iron", 5); if (i == 1000) f.Gather("iron"); f.Advance(1); if (every == 0 || i % every != 0) continue;
                var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); room.Position = 0; var life = SavedLife.Read(Content, new BinaryReader(room)); var bytes = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var state = luck.State; luck = new SavedLuck(state); f = new LiveCombat(Content, life, f.Region, luck); Keeper.Load(Content, bytes, SavedGame.PlayFormat, f.Keep);
            }
            return FormattableString.Invariant($"{string.Join(",", f.Life.Belongings!.All.Select(g => g.Kind + g.Quality + g.Condition))} {string.Join(",", f.Life.Belongings.Goods)} {f.Life.XpEarned:F9} {luck.State}");
        }
        var straight = Play(0); Assert.Equal(straight, Play(1)); Assert.Equal(straight, Play(37)); Assert.Contains("repair_kit, 1", straight);
    }
}
