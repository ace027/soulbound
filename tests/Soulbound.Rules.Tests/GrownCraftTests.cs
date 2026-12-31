using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>What crafts learn in a day, and what the four grown ones do in a played life: Master Smith, Grand Alchemist, Trap Master and Gourmet.</summary>
public class GrownCraftTests
{
    private static LiveCombat Start(params string[] skills)
    {
        var life = NewLife(); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck(1), new SavedLuck(5));
    }
    /// <summary>A craft at its best that has grown into another.</summary>
    private static LiveCombat Grown(LiveCombat f, string from, string into, int level = 1) { f.Life.Skills.Remove(from); f.Life.Growth.UsedUp[from] = new(10, into); f.Life.Skills[into] = new SkillState { Id = into, Level = level }; return f; }
    private static LiveCombat Has(LiveCombat f, params (string Id, int Count)[] things) { foreach (var (id, n) in things) f.Life.Belongings!.Goods[id] = n; return f; }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    private static void Wait(LiveCombat f, double seconds) { for (var n = (int)Math.Round(seconds / 0.1); n > 0; n--) f.Advance(0.1); }
    private static void Make(LiveCombat f, string id, int count = 1) { Assert.Equal(WorkUse.Ready, f.StartWork(id, count)); Wait(f, R(id).Minutes * 60 * count + 1); Assert.Null(f.Work); }
    private static Recipe R(string id) => Content.Recipes[id];
    private static double Points(LiveCombat f, string skill) => f.Life.Skills[skill].Points;
    private static void NextDay(LiveCombat f) { f.Life.PlayMinutes += Config.Spec.Time.InGameDayRealMinutes; f.Life.ClockMinutes += Config.Spec.Time.InGameDayRealMinutes; }
    private static double Lesson => Config.Spec.Mastery.PassivePerDay;
    private static Foe Boar() => new() { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 };

    // ---- a day's lesson -------------------------------------------------------------------------------

    [Fact]
    public void ACraftLearnsMoreOnceADayFromWorkThatIsStillNew()
    {
        var f = Has(Start("tailoring"), ("linen", 99)); var made = R("bandage"); Assert.Null(made.Craft);   // simple work belongs to no craft
        f = Has(Start("smithing"), ("iron", 99)); Make(f, "sword:iron"); var first = Points(f, "smithing"); Assert.InRange(first, Lesson, Lesson + 8); Make(f, "sword:iron"); Assert.InRange(Points(f, "smithing"), first, first + 4);   // once a day
        NextDay(f); Make(f, "sword:iron"); var third = Points(f, "smithing"); Assert.True(third > first + Lesson); NextDay(f); Make(f, "sword:iron"); var fourth = Points(f, "smithing"); Assert.True(fourth > third + Lesson);
        NextDay(f); Make(f, "sword:iron"); Assert.True(Points(f, "smithing") < fourth + 4);        // the fifth sword of iron teaches nothing new
        Make(f, "spear:iron"); Assert.True(Points(f, "smithing") > fourth + Lesson);               // a spear does, the same day
    }

    [Fact]
    public void GatheringSkillsLearnTheSameWay() { var f = Start("mining"); f.Life.PlayMinutes = 1; Assert.Equal(ItemUse.Done, f.Gather("iron")); Wait(f, 3.5); Assert.True(Points(f, "mining") >= Lesson); }

    // ---- what goes on --------------------------------------------------------------------------------

    [Fact]
    public void AGrownCraftGoesOnWhereTheFirstOneStopped()
    {
        var f = Grown(Start(), "smithing", "master_smith", 3); Assert.Equal(("master_smith", null), (Crafting.SkillIn(f.Life, "smithing"), Crafting.SkillIn(f.Life, "alchemy"))); Assert.Equal(13, Crafting.RankPoints(f.Life)); Assert.Equal(f.Life.Powers.CraftPoints, Crafting.RankPoints(f.Life));
        Has(f, ("iron", 9)); Make(f, "sword:iron"); Assert.True(Points(f, "master_smith") >= Lesson); Assert.DoesNotContain("smithing", f.Life.Skills.Keys);
        var trapper = Grown(Start(), "trap_making", "trap_master"); Assert.True(Crafting.Knows(trapper.Life, R("spike_trap"))); Assert.False(Crafting.Knows(Start().Life, R("spike_trap")));
        f = Grown(f, "master_smith", "living_armory"); Assert.Equal("living_armory", Crafting.SkillIn(f.Life, "smithing"));
    }

    /// <summary>Masterwork needs the grown skill, Rare metal and craft rank 3, so at least 60 levels of crafts.</summary>
    [Fact]
    public void AMasterSmithAimsForMasterwork()
    {
        LiveCombat At(LiveCombat f, int others) { foreach (var id in new[] { "alchemy", "cooking", "tailoring", "carpentry", "herbalism" }.Take(others)) f.Life.Skills[id] = new SkillState { Id = id, Level = 10 }; return f; }
        string Best(LiveCombat f, string id) => Crafting.TooHard(f.Life, R(id)) ? "too hard" : Crafting.Chances(f.Life, R(id))[0].Quality!;
        var rare = Content.Materials.Values.First(m => m is { Kind: "metal", Grade: "rare" }).Id; Assert.Equal("masterwork", Best(At(Grown(Start(), "smithing", "master_smith", 10), 4), $"sword:{rare}"));
        Assert.Equal("fine", Best(At(Start("smithing"), 5) is var plain ? Level(plain) : plain, $"sword:{rare}")); Assert.Equal("too hard", Best(Grown(Start(), "smithing", "master_smith", 10), $"sword:{rare}"));
        static LiveCombat Level(LiveCombat f) { f.Life.Skills["smithing"].Level = 10; return f; }
    }

    // ---- two potions as one -----------------------------------------------------------------------------

    private static string Mix(string a, string b) => Crafting.Mix(Content, a, b)!.Id;

    [Fact]
    public void TheListOfPairsIsTheOneOfTheRules()
    {
        var one = Grown(Start(), "alchemy", "grand_alchemist"); var potions = Content.Materials.Values.Where(m => m is { Kind: "potion", Plain: null, Mixed: null }).ToList(); var pairs = 0;
        foreach (var a in potions) foreach (var b in potions.Where(b => string.CompareOrdinal(a.Id, b.Id) < 0))
        {
            var rule = one.Life.Powers.Mixes(a.Id, b.Id); var made = Crafting.Mix(Content, a.Id, b.Id); Assert.True(rule is null == made is null, $"{a.Id} and {b.Id}"); if (rule is not { } r) continue; pairs++;
            var thing = Content.Materials[made!.Makes]; Assert.Equal(r.Price, Outfit.Price(Content, thing), 9); Assert.Equal(Crafting.Mix(Content, b.Id, a.Id), made); Assert.Equal(2, thing.Use!.Each.Count()); Assert.All(thing.Use.Each, u => Assert.True(u.Potion));
        }
        Assert.Equal(29, pairs); Assert.Equal(29 * 5, Content.Materials.Values.Count(m => m.Mixed is not null)); Assert.Equal("Healing Draught with Swiftness", Content.Name("material", Mix("healing_draught", "swiftness")));
    }

    [Fact]
    public void OnlyAGrandAlchemistWhoKnowsBothBrewsThem()
    {
        var id = Mix("healing_draught", "swiftness"); var f = Has(Start("alchemy"), ("sunwort", 1), ("swiftgrass", 1), ("shard", 2)); f.Life.Skills["alchemy"].Level = 10; Assert.Equal(WorkUse.Unknown, f.CanMake(R(id)));
        Grown(f, "alchemy", "grand_alchemist", 10); Make(f, id); Assert.Equal((0, 0, 0), (Of(f, "sunwort"), Of(f, "swiftgrass"), Of(f, "shard"))); Assert.Equal(3, f.Life.Belongings!.Goods.Where(g => Content.Materials[g.Key].Mixed is not null).Sum(g => g.Value)); Assert.Equal(3, f.Life.Counter(LiveCounters.PotionsBrewed));
        var sleep = Mix("smoke_bomb", "sleep_pollen"); Assert.False(Crafting.Knows(f.Life, R(sleep))); f.Life.AddDistinct(Crafting.Learned, R("sleep_pollen").Learn!); Assert.True(Crafting.Knows(f.Life, R(sleep)));
        Assert.All(Crafting.Lessons(NewLife(), "fine"), l => Assert.DoesNotContain("mix+", l));
    }

    [Fact]
    public void OneDrinkDoesBothAtThreeQuarters()
    {
        var f = Start(); var id = Mix("healing_draught", "swiftness"); Has(f, (id, 2)); f.Life.Hp = 1; var hp = LifeEngine.Derive(f.Life).MaxHp; var pace = f.MoveMultiplier; var by = Content.Materials["healing_draught"].Use!; Assert.Contains(id, f.Belt);
        Assert.Equal(ItemUse.Done, f.Use(id)); Wait(f, 1.1); Assert.InRange(f.Life.Hp, 1 + 0.75 * by.Health * hp, 3 + 0.75 * by.Health * hp); Assert.Equal(pace * 1.15, f.MoveMultiplier, 6); Assert.Equal(1, Of(f, id)); f.Life.Hp = 1; Assert.Equal(ItemUse.NotYet, f.Use(id));
        var two = Start(); var both = Mix("swiftness", "iron_skin_tonic"); Has(two, (both, 1), ("unseen", 1)); two.Use(both); Wait(two, 1.1); Assert.Equal(["armor", "speed"], two.Boosts.Select(b => b.What).Order());
        Wait(two, Config.Spec.Healing.PotionWaitSeconds); Assert.Equal(ItemUse.Done, two.Use("unseen")); Wait(two, 1.1); Assert.Equal(["unseen"], two.Boosts.Select(b => b.What));   // the next potion takes the place of both
    }

    [Fact]
    public void WhatOnlyPreparesOrEndsSomethingStaysWhole()
    {
        var f = Start(); f.Suffer("poison", 1); var id = Mix("antidote", "warming_draught"); Has(f, (id, 1)); f.Use(id); Wait(f, 1.1); Assert.Empty(f.OwnAils); Assert.Equal(["antidote", "warming_draught"], f.Life.Prepared.Keys.Order()); Assert.All(f.Life.Prepared.Values, until => Assert.InRange(until - f.Life.PlayMinutes, 39, 40.1));
    }

    [Fact]
    public void ASaveKeepsBothEffects()
    {
        var f = Start(); Has(f, (Mix("swiftness", "iron_skin_tonic"), 1)); f.Use(Mix("swiftness", "iron_skin_tonic")); Wait(f, 2); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep);
        var back = new LiveCombat(Content, f.Life, f.Region, new SavedLuck(1), new SavedLuck(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(f.Boosts, back.Boosts); Assert.Equal(f.MoveMultiplier, back.MoveMultiplier);
    }

    // ---- a bolt in a trap ---------------------------------------------------------------------------------

    private static LiveCombat Trapper(params string[] spells) => Has(Grown(Start(spells), "trap_making", "trap_master"), ("spike_trap", 2), ("snare", 1), ("shard", 2));
    private static LaidTrap Lay(LiveCombat f, string id) { Assert.Equal(ItemUse.Done, f.LayTrap(id, 0, 0, 0)); Wait(f, 3.1); return f.Traps[^1]; }

    [Fact]
    public void ASpikeTrapTakesTheFirstBoltOnTheBar()
    {
        var f = Trapper("ember_bolt"); Assert.Equal("ember_bolt", f.BoltFor("spike_trap")); Assert.Null(f.BoltFor("snare")); Assert.Equal("ember_bolt", Lay(f, "spike_trap").Bolt); Assert.Equal(1, Of(f, "shard")); Assert.Null(Lay(f, "snare").Bolt); Assert.Equal(1, Of(f, "shard"));
        Assert.Equal(ItemUse.Done, f.TakeTrap(f.Traps[0])); Wait(f, 2.1); Assert.Single(f.Traps); Assert.Equal((2, 2), (Of(f, "spike_trap"), Of(f, "shard")));                         // nothing is lost by taking it up
        Has(f, ("shard", 0)); f.Life.Belongings!.Goods.Remove("shard"); Assert.Null(f.BoltFor("spike_trap")); Assert.Null(Lay(f, "spike_trap").Bolt);
        var plain = Has(Start("trap_making", "ember_bolt"), ("spike_trap", 1), ("shard", 2)); Assert.Null(Lay(plain, "spike_trap").Bolt); Assert.Equal(2, Of(plain, "shard"));
    }

    [Fact]
    public void ItStrikesWithTheBoltsPowerAndHoldsAsBefore()
    {
        double with = 0, without = 0; const int tries = 40;
        for (var i = 0; i < tries; i++)
        {
            var f = Trapper("ember_bolt"); var foe = Boar(); with += f.StepsOn(Lay(f, "spike_trap"), foe)!.Value; Assert.Equal(["bind", "burn"], foe.Ailing!.Running.Keys.Order());
            var g = Has(Start("trap_making"), ("spike_trap", 1)); without += g.StepsOn(Lay(g, "spike_trap"), Boar())!.Value;
        }
        var plan = Trapper("ember_bolt").Life.Powers.TrapBolt("ember_bolt")!; Assert.Equal(12, plan.Total, 6); Assert.InRange(with / without, 1.1, 2.6);
    }

    [Fact]
    public void ASaveKeepsTheBolt()
    {
        var f = Trapper("ember_bolt"); Lay(f, "spike_trap"); Lay(f, "snare"); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, f.Region, new SavedLuck(1), new SavedLuck(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(f.Traps, back.Traps);
    }

    // ---- a dish that lends ----------------------------------------------------------------------------------

    /// <summary>A Gourmet who has begun two deeds, and has two dishes.</summary>
    private static LiveCombat Gourmet(params (string Counter, double Done)[] begun)
    {
        var f = Grown(Start("quick_draw"), "cooking", "gourmet"); foreach (var (id, n) in begun) f.Life.Bump(id, n); return Has(f, (Crafting.DishId("carrot", "wild_onion"), 9), ("carrot", 9));
    }
    private static string Dish => Crafting.DishId("carrot", "wild_onion");
    private static void Eat(LiveCombat f, string what) { Assert.Equal(ItemUse.Done, f.Use(what)); Wait(f, 5); }

    [Fact]
    public void ADishLendsASkillThatIsBegun()
    {
        var sprint = Content.Skills["sprint"]; var night = Content.Skills["night_vision"]; var some = new[] { (sprint.Unlock![0].Counter!, 0.6 * sprint.Unlock[0].Gte!.Value), (night.Unlock![0].Counter!, 0.3 * night.Unlock[0].Gte!.Value) };
        var f = Gourmet(some); Assert.Equal(["sprint", "night_vision"], f.Lendable); Assert.Equal("sprint", f.Lending); Assert.False(f.Powers.SeesInDark); f.PickToLend("night_vision"); Assert.Equal("night_vision", f.Lending);
        Eat(f, Dish); Assert.Equal("night_vision", f.Powers.Lent?.Skill); Assert.True(f.Powers.SeesInDark); Assert.DoesNotContain("night_vision", f.Life.Skills.Keys); Assert.False(LifeEngine.Knows(f.Life, "night_vision"));
        f.PickToLend("sprint"); Assert.Equal("night_vision", f.Powers.Lent?.Skill); Eat(f, Dish); Assert.Equal("sprint", f.Powers.Lent?.Skill); Assert.False(f.Powers.SeesInDark);          // one at a time
        f.Life.ClockMinutes += Config.Spec.Food.LastsDays * Config.Spec.Time.InGameDayRealMinutes + 0.1; Assert.DoesNotContain(f.Powers.Skills, s => s.Id == "sprint");
        Eat(f, Dish); f.Life.Skills["sprint"] = new SkillState { Id = "sprint" }; Assert.Equal(["night_vision"], f.Lendable); Assert.Single(f.Powers.Skills, s => s.Id == "sprint");       // their own takes over
    }

    [Fact]
    public void OnlyAGourmetsCookedDishLends()
    {
        var sprint = Content.Skills["sprint"].Unlock![0]; var begun = (sprint.Counter!, 0.6 * sprint.Gte!.Value);
        var none = Gourmet(); Assert.Empty(none.Lendable); Assert.Null(none.Lending); Eat(none, Dish); Assert.Null(none.Powers.Lent); Assert.NotNull(none.Life.Meal);
        var plain = Has(Start("cooking"), (Dish, 1)); plain.Life.Bump(begun.Item1, begun.Item2); Assert.Empty(plain.Lendable); Eat(plain, Dish); Assert.Null(plain.Powers.Lent);
        var f = Gourmet(begun); Assert.False(f.IsDish("carrot")); Eat(f, Dish); Assert.NotNull(f.Powers.Lent); f.PickToLend("haggle"); Assert.Equal("sprint", f.Lending); f.PickToLend("quick_draw"); Assert.Equal("sprint", f.Lending);
        foreach (var id in new[] { "foraging", "haggle", "scholarship", "taunt" }) Assert.DoesNotContain(id, Everything().Lendable); Assert.Contains("night_vision", Everything().Lendable);
        static LiveCombat Everything() { var f = Gourmet(); foreach (var c in Content.Skills.Values.SelectMany(s => s.Unlock ?? []).Where(c => c.Counter is not null)) if (f.Life.Counter(c.Counter!) <= 0) f.Life.Bump(c.Counter!, 0.1); return f; }
    }

    [Fact]
    public void ASaveKeepsWhatADishLendsAndWhatIsPicked()
    {
        var some = new[] { "sprint", "night_vision" }.Select(id => Content.Skills[id].Unlock![0]).Select(u => (u.Counter!, 0.5 * u.Gte!.Value)).ToArray(); var f = Gourmet(some); f.PickToLend("sprint"); Eat(f, Dish); f.PickToLend("night_vision"); var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var lent = f.Powers.Lent;
        f.Life.Powers.Eats(null); var back = new LiveCombat(Content, f.Life, f.Region, new SavedLuck(1), new SavedLuck(1)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.NotNull(lent); Assert.Equal(lent, back.Powers.Lent); Assert.Equal("night_vision", back.Lending);
    }

    // ---- coin -----------------------------------------------------------------------------------------------

    /// <summary>Whatever is made of bought things alone, by the best hand there is, with the lowest prices: how much an hour of it earns. Never 100 coin.</summary>
    [Fact]
    public void NoWorkWithBoughtThingsEarnsAHundredAnHour()
    {
        var best = ("", -1e9);
        foreach (var points in new[] { 1, 3, 7, 10 })
        {
            var f = Start("tailoring", "carpentry", "merchant_prince"); f.Life.Growth.UsedUp["haggle"] = new(10, "merchant_prince"); Grown(f, "smithing", "master_smith"); Grown(f, "alchemy", "grand_alchemist"); Grown(f, "cooking", "gourmet"); Grown(f, "trap_making", "trap_master"); foreach (var s in f.Life.Skills.Values) s.Level = points;
            f.Life.Standings[Reputation.TownRuler].Now = 100; foreach (var grade in new[] { "fine", "rare" }) foreach (var l in Crafting.Lessons(f.Life, grade)) f.Life.AddDistinct(Crafting.Learned, l);
            foreach (var r in Content.Recipes.Values.Where(r => Crafting.Knows(f.Life, r) && !Crafting.TooHard(f.Life, r) && r.Takes.All(t => Content.Materials[t.Id].Sold)))
            {
                double Paid(string? q) => q is null ? Crafting.Scrap(Content, r).Sum(s => s.Count * Merchant.Pays(Content, Content.Materials[s.Id])) : r.Gear is { } g ? Merchant.Pays(Content, new Gear { Kind = g.Kind, Material = g.Material, Aspect = g.Aspect, Quality = q }) : r.Count * Merchant.Pays(Content, Content.Materials[Crafting.Variant(Content.Materials[r.Makes], q)]);
                var gain = Crafting.Chances(f.Life, r).Sum(w => w.Chance * Paid(w.Quality)) - r.Takes.Sum(t => t.Count * Merchant.Asks(f.Life, Content.Materials[t.Id])); var hour = gain * 60 / r.Minutes; if (hour > best.Item2) best = (r.Id, hour);
            }
        }
        Assert.True(best.Item2 < 100, $"{best.Item1}: {best.Item2:0} coin an hour"); Console.WriteLine($"best of all: {best.Item1}, {best.Item2:0.0} coin an hour");
    }
}
