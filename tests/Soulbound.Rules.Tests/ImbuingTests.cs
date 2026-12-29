using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Items and Crafting tab, Imbuing, and Numbers tab, Crafting: weaves and runes in items.</summary>
public class ImbuingTests
{
    /// <summary>A life with a spell, crystals and one piece of gear in the hand. Content is its own, so that a test can add skills.</summary>
    private static (LifeState Life, Imbuing Work, Gear Item) Start(string kind = "sword", string quality = "standard", string race = "human", int craft = 0, params string[] knows)
    {
        var c = ContentSet.Load(TestData.DataDir);
        foreach (var id in new[] { "enchanting", "runecraft" }) c.Skills[id] = new SkillDef { Id = id, Number = c.Growth.ById[id].Number, Tier = c.Growth.ById[id].Tier, Category = "craft", System = "none" };
        var l = LifeEngine.Create(c, c.Races[race], 0); var def = c.Gear[kind];
        var g = new Gear { Kind = kind, Material = c.Materials.Values.First(m => def.MadeOf.Contains(m.Kind)).Id, Quality = quality };
        l.Belongings = new Belongings(); foreach (var crystal in new[] { "shard", "crystal", "heart" }) l.Belongings.Goods[crystal] = 9;
        if (def.Slot == "armor") l.Belongings.Suit = g; else if (def.Slot == "shield") l.Belongings.Off = g; else l.Belongings.Main = g;
        if (craft > 0) l.Skills["smithing"] = new SkillState { Id = "smithing", Level = craft };
        foreach (var id in knows) l.Skills[id] = new SkillState { Id = id };
        return (l, new Imbuing(l, new SkillGrowth(l, new GrowthRecord()), new ImbuedItems()), g);
    }
    private static double NoDice() => throw new InvalidOperationException("a stable weave throws no dice");

    /// <summary>A spell of the spec's worked examples that isn't in the game yet.</summary>
    private static void Build(ContentSet c, string id, string tier, Weave weave) => c.Skills[id] = new SkillDef { Id = id, Tier = tier, System = "magic", Category = "active", Aspect = weave.Aspects[0], Power = weave.Power, Weave = weave };
    private static Weave Witchfire => new() { Core = [new() { Aspect = "fire", Count = 3, Energy = 4 }, new() { Aspect = "dark", Count = 2, Energy = 4 }], Shape = "field" };

    // ---- enchanting ---------------------------------------------------------------------------------

    [Fact]
    public void EverySpellGoesIntoEverythingThatIsHeldAndNothingElse()
    {
        var c = TestData.Content; var tried = 0;
        foreach (var spell in c.Skills.Values.Where(s => s.Weave is not null))
            foreach (var def in c.Gear.Values.Where(d => !d.Natural))
            {
                var (l, w, g) = Start(def.Id, "standard", "human", 0, "enchanting", spell.Id);
                Assert.Equal(def.Slot == "armor" ? ImbueUse.WrongItem : ImbueUse.Ready, w.Enchant(g, spell.Id, "shard")); if (def.Slot == "armor") { Assert.Equal(9, l.Belongings!.Goods["shard"]); continue; }
                Assert.Equal(8, l.Belongings!.Goods["shard"]); Assert.Equal(6, w.Items.Of(g)!.Weave!.Charges); tried++;
                var used = w.Trigger(g, 0, NoDice)!; Assert.Equal((spell.Id, CastEnd.Clean, 1.0, 0.0), (used.Spell.Id, used.End, used.Lands, used.Backlash)); Assert.Equal(SkillPlans.Of(l.Content, used.Spell)!.Total, used.Plan!.Total);
            }
        Assert.True(tried >= 4 * 8, $"{tried}");
    }

    [Fact]
    public void WithoutTheSkillAShardHoldsThreeCharges()
    {
        var (l, w, g) = Start("sword", "standard", "human", 0, "ember_bolt"); l.Skills["smithing"] = new SkillState { Id = "smithing", Level = 10 }; l.Skills["cooking"] = new SkillState { Id = "cooking", Level = 10 };   // craft rank 2
        Assert.Equal(ImbueUse.NeedsSkill, w.CanEnchant(g, "ember_bolt", "crystal"));
        Assert.Equal(ImbueUse.Ready, w.Enchant(g, "ember_bolt", "shard")); Assert.Equal(3, w.Items.Of(g)!.Weave!.Most);
        w.Trigger(g, 0, NoDice); w.Rest(1000); Assert.Equal(3, w.Items.Of(g)!.Weave!.Charges);
        l.Skills["enchanting"] = new SkillState { Id = "enchanting" }; Assert.Equal(ImbueUse.Ready, w.Enchant(g, "ember_bolt", "crystal")); Assert.Equal((6, "crystal"), (w.Items.Of(g)!.Weave!.Most, w.Items.Of(g)!.Weave!.Crystal));   // the new one took its place
    }

    [Fact]
    public void ACrystalHoldsOnlySoMuchAndAsksForItsRank()
    {
        var (l, w, g) = Start("sword", "standard", "human", 10, "enchanting", "ember_bolt"); var c = l.Content; Build(c, "witchfire", "unique", Witchfire); Build(c, "helper", "advanced", new() { Core = [new() { Aspect = "earth", Count = 4, Energy = 2 }], Shape = "construct" });
        Assert.Equal(ImbueUse.NotYours, w.CanEnchant(g, "witchfire", "crystal"));
        l.Skills["witchfire"] = new SkillState { Id = "witchfire" }; l.Skills["helper"] = new SkillState { Id = "helper" };
        Assert.Equal(ImbueUse.TooStrong, w.CanEnchant(g, "witchfire", "shard")); Assert.Equal(ImbueUse.TooHard, w.CanEnchant(g, "witchfire", "crystal")); Assert.Equal(ImbueUse.NotYours, w.CanEnchant(g, "helper", "shard")); Assert.Equal(ImbueUse.NotYours, w.CanEnchant(g, "smithing", "shard"));
        l.Skills["cooking"] = new SkillState { Id = "cooking", Level = 9 }; Assert.Equal(2, Crafting.Rank(l)); Assert.Equal(ImbueUse.Ready, w.CanEnchant(g, "witchfire", "crystal")); Assert.Equal(ImbueUse.TooHard, w.CanEnchant(g, "witchfire", "heart"));
        l.Belongings!.Goods.Remove("crystal"); Assert.Equal(ImbueUse.Lacking, w.Enchant(g, "witchfire", "crystal")); Assert.Null(w.Items.Of(g)?.Weave);
        Assert.Equal(ImbueUse.NotHere, w.CanEnchant(new Gear { Kind = "sword", Material = "iron" }, "ember_bolt", "shard"));
    }

    [Fact]
    public void AfterAChargeNoItemWorksForThirtySeconds()
    {
        var (l, w, wand) = Start("wand", "standard", "human", 0, "enchanting", "ember_bolt", "tide_bolt"); var off = l.Belongings!.Off = new Gear { Kind = "sword", Material = "iron" };
        w.Enchant(wand, "ember_bolt", "shard"); w.Enchant(off, "tide_bolt", "shard");
        Assert.NotNull(w.Trigger(wand, 100, NoDice)); Assert.Equal(ImbueUse.Wait, w.CanTrigger(off, 129.9)); Assert.Null(w.Trigger(off, 129.9, NoDice)); Assert.Equal(6, w.Items.Of(off)!.Weave!.Charges); Assert.NotNull(w.Trigger(off, 130, NoDice));
        for (var n = 1; n < 6; n++) Assert.NotNull(w.Trigger(wand, 1000 + 30 * n, NoDice)); Assert.Equal(ImbueUse.Empty, w.CanTrigger(wand, 5000)); Assert.Null(w.Trigger(wand, 5000, NoDice)); Assert.Equal(0, w.Items.Of(wand)!.Weave!.Charges);
        off.Condition = 0; Assert.Equal(ImbueUse.Broken, w.CanTrigger(off, 5000)); off.Condition = 1; Assert.Equal(ImbueUse.Ready, w.CanTrigger(off, 5000));
        l.Belongings.Off = null; l.Belongings.Bag.Add(off); Assert.Equal(ImbueUse.NotHere, w.CanTrigger(off, 5000));
    }

    [Fact]
    public void AnInterruptedCastKeepsItsChargeButTheWaitBegins()
    {
        var (_, w, g) = Start("wand", "standard", "human", 0, "enchanting", "ember_bolt"); w.Enchant(g, "ember_bolt", "shard");
        w.Interrupt(10); Assert.Equal(6, w.Items.Of(g)!.Weave!.Charges); Assert.Equal(ImbueUse.Wait, w.CanTrigger(g, 39.9)); Assert.Equal(ImbueUse.Ready, w.CanTrigger(g, 40));
    }

    [Fact]
    public void OnlyASkillThatIsAwakeAndNotUsedUpGivesItsWeave()
    {
        var (l, _, g) = Start("sword", "standard", "human", 0, "enchanting", "ember_bolt"); var record = new GrowthRecord(); var w = new Imbuing(l, new SkillGrowth(l, record), new ImbuedItems());
        Assert.Equal(ImbueUse.Ready, w.CanEnchant(g, "ember_bolt", "shard")); record.Asleep.Add("ember_bolt"); Assert.Equal(ImbueUse.Asleep, w.CanEnchant(g, "ember_bolt", "shard")); record.Asleep.Clear();
        l.ClockMinutes += 1e6; Assert.Equal(ImbueUse.Asleep, w.CanEnchant(g, "ember_bolt", "shard")); LifeEngine.Touch(l, "ember_bolt"); Assert.Equal(ImbueUse.Ready, w.Enchant(g, "ember_bolt", "shard"));
        record.UsedUp["ember_bolt"] = new(10, "tide_bolt"); Assert.Equal(ImbueUse.NotYours, w.CanEnchant(g, "ember_bolt", "shard")); Assert.NotNull(w.Trigger(g, 0, NoDice));   // what is set already stays
    }

    [Fact]
    public void ALeylineFillsWhatIsHeldInAHundredSecondsAndACasterOneChargeForTheWeavesMotes()
    {
        var (l, w, g) = Start("sword", "standard", "human", 0, "enchanting", "ember_bolt"); w.Enchant(g, "ember_bolt", "shard"); var set = w.Items.Of(g)!.Weave!; var cost = l.Content.Skills["ember_bolt"].Weave!.Cost;
        Assert.Equal(ImbueUse.Full, w.Refill(g, 99, true)); for (var n = 0; n < 6; n++) w.Trigger(g, n * 30, NoDice);
        w.Rest(16); Assert.Equal(ImbueUse.Empty, w.CanTrigger(g, 999)); w.Rest(1); Assert.Equal(ImbueUse.Ready, w.CanTrigger(g, 999)); w.Rest(82.9); Assert.True(set.Charges < 6); w.Rest(0.2); Assert.Equal(6, set.Charges);
        w.Trigger(g, 2000, NoDice); Assert.Equal((5, cost), (cost, w.MotesFor(g))); Assert.Equal(ImbueUse.NotNow, w.Refill(g, 99, false)); Assert.Equal(ImbueUse.Lacking, w.Refill(g, cost - 1, true)); Assert.Equal(5, set.Charges);
        Assert.Equal(ImbueUse.Ready, w.Refill(g, cost, true)); Assert.Equal(6, set.Charges);
    }

    [Fact]
    public void AnUnstableWeaveGoesWrongAsOftenAsACastWhateverItsWielderWears()
    {
        var (l, w, g) = Start("wand", "legendary", "human", 0, "enchanting"); var c = l.Content; Build(c, "witchfire", "unique", Witchfire); l.Skills["witchfire"] = new SkillState { Id = "witchfire" }; l.Skills["cooking"] = new SkillState { Id = "cooking", Level = 60 };
        var now = 0.0;
        foreach (var suit in new[] { "robes", "plate" })
        {
            l.Belongings!.Suit = new Gear { Kind = suit, Material = c.Materials.Values.First(m => c.Gear[suit].MadeOf.Contains(m.Kind)).Id };
            w.Items.Remove(g); l.Belongings.Goods["crystal"] = 1; Assert.Equal(ImbueUse.Ready, w.Enchant(g, "witchfire", "crystal"));
            var ends = new[] { 0.0, 0.16, 0.24, 0.31 }.Select(d => w.Trigger(g, now += 30, () => d)!).ToList();
            Assert.Equal([CastEnd.Fizzle, CastEnd.Backfire, CastEnd.Overload, CastEnd.Clean], ends.Select(e => e.End)); Assert.Equal([0, 0, 1.5, 1], ends.Select(e => e.Lands));
            Assert.Equal(c.Magic.Backlash(l, 20, CastEnd.Backfire), ends[1].Backlash); Assert.True(ends[1].Backlash > ends[2].Backlash && ends[2].Backlash > 0); Assert.Equal(20, ends[3].Plan!.Total);   // the wand is Legendary, and the weave keeps its own power
        }
    }

    [Fact]
    public void NobodyLearnsMagicFromAnItem()
    {
        var (l, w, g) = Start("sword", "standard", "human", 0, "enchanting", "ember_bolt"); w.Enchant(g, "ember_bolt", "shard"); var before = System.Text.Json.JsonSerializer.Serialize(l.Skills.Values.Select(s => (s.Id, s.Level, s.Points)).ToString()); var fire = l.Current.GetValueOrDefault("fire");
        w.Trigger(g, 0, NoDice); Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(l.Skills.Values.Select(s => (s.Id, s.Level, s.Points)).ToString())); Assert.Equal(fire, l.Current.GetValueOrDefault("fire")); Assert.Equal(0, l.Skills["ember_bolt"].Points);
    }

    // ---- runes ------------------------------------------------------------------------------------------

    [Fact]
    public void EightRunesOnePerAspectEachForItsOwnStat()
    {
        var r = TestData.Content.Imbuing.Runes; Assert.Equal(8, r.Kinds.Count); Assert.Equal(Imbuing.Stats.Order(), r.Kinds.Values.Select(k => k.Stat).Order()); Assert.All(r.Kinds.Values, k => Assert.Equal(0.05, Math.Abs(k.Adds)));
        foreach (var (id, rune) in r.Kinds)
        {
            var (_, w, g) = Start("sword", "fine", "human", 20, "runecraft"); Assert.Equal(ImbueUse.Ready, w.Carve(g, id));
            foreach (var stat in Imbuing.Stats) Assert.Equal(stat == rune.Stat ? rune.Adds : 0, w.Adds(stat));
        }
    }

    [Theory]
    [InlineData("crude", 0)] [InlineData("standard", 0)] [InlineData("fine", 1)] [InlineData("masterwork", 2)] [InlineData("legendary", 3)]
    public void QualityGivesTheSlotsAndAFullItemSwapsOne(string quality, int slots)
    {
        var (l, w, g) = Start("sword", quality, "human", 20, "runecraft"); var ids = l.Content.Imbuing.Runes.Kinds.Keys.ToList(); Assert.Equal(slots, w.Slots(g));
        for (var n = 0; n < slots; n++) { Assert.Equal(ImbueUse.Ready, w.Carve(g, ids[n])); Assert.Equal(ImbueUse.AlreadyOn, w.CanCarve(g, ids[n])); }
        Assert.Equal(slots == 0 ? ImbueUse.WrongItem : ImbueUse.NoSlot, w.Carve(g, ids[7])); Assert.Equal(9 - slots, l.Belongings!.Goods["crystal"]); if (slots == 0) return;
        Assert.Equal(ImbueUse.NoSlot, w.Carve(g, ids[7], ids[6])); Assert.Equal(ImbueUse.Ready, w.Carve(g, ids[7], ids[0])); Assert.Equal([.. ids.Take(slots).Skip(1), ids[7]], w.Items.Of(g)!.Runes);
    }

    [Fact]
    public void OnlyThoseWhoKnowRunecraftOrTheRunesmithCarve()
    {
        var (l, w, g) = Start("sword", "fine", "dwarf"); Assert.Equal(ImbueUse.NeedsSkill, w.Carve(g, "rune_of_stone")); l.FormsTaken.Add("runesmith"); Assert.Equal(ImbueUse.Ready, w.Carve(g, "rune_of_stone"));
        var (_, novice, item) = Start("sword", "fine", "human", 0, "runecraft"); Assert.Equal(ImbueUse.TooHard, novice.Carve(item, "rune_of_stone"));
        var growth = new GrowthRecord(); growth.UsedUp["runecraft"] = new(10, "golem_lord"); var (other, _, sword) = Start("sword", "fine", "human", 20); Assert.Equal(ImbueUse.Ready, new Imbuing(other, new SkillGrowth(other, growth), new ImbuedItems()).CanCarve(sword, "rune_of_stone"));   // used up still counts as known
    }

    [Fact]
    public void ARuneAddsToTheGearBucketOnceAndSleepsInABrokenItem()
    {
        var (l, w, g) = Start("sword", "legendary", "human", 20, "runecraft"); var c = l.Content; var suit = l.Belongings!.Suit = new Gear { Kind = "jerkin", Material = "leather", Quality = "legendary" };
        w.Carve(g, "rune_of_embers"); w.Carve(suit, "rune_of_embers"); Assert.Equal(1.55, w.Bucket(Imbuing.Blows, Outfit.Edge(l)), 9);
        g.Condition = 0; Assert.Equal(0.05, w.Adds(Imbuing.Blows)); suit.Condition = 0; Assert.Equal(0, w.Adds(Imbuing.Blows)); g.Condition = suit.Condition = 1;
        w.Carve(g, "rune_of_stone"); Assert.Equal(c.Gear["jerkin"].Armor * 1.55, w.ArmorValue(), 9); w.Carve(g, "rune_of_dusk"); Assert.Equal(0.95, w.Bucket(Imbuing.Noticed), 9);
        l.Belongings.Main = null; l.Belongings.Bag.Add(g); Assert.Equal(0, w.Adds(Imbuing.Armor)); Assert.Equal(Outfit.Armor(l), w.ArmorValue());   // what lies in the bag does nothing
    }

    [Fact]
    public void AnItemCanHoldBothAndAllOfItCountsInThePrice()
    {
        var (l, w, g) = Start("sword", "masterwork", "human", 20, "runecraft", "enchanting", "ember_bolt"); var plain = Outfit.Price(l.Content, g); Assert.Equal(plain, w.Price(g));
        w.Enchant(g, "ember_bolt", "shard"); Assert.Equal(plain + 22.5, w.Price(g), 9); w.Carve(g, "rune_of_life"); w.Carve(g, "rune_of_dawn"); Assert.Equal(plain + 22.5 + 180, w.Price(g), 9); Assert.NotNull(w.Items.Of(g)!.Weave);
        // Selling pays two fifths, so no crystal comes back with a profit.
        Assert.True(l.Content.Imbuing.PriceTimes * l.Content.Config.Spec.Economy.SellToNpcFraction < 1);
    }

    [Fact]
    public void TheDataIsSound() => Assert.Empty(ContentValidator.Validate(TestData.Content));
}
