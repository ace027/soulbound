namespace Soulbound.Rules.Tests;

/// <summary>Weaves in items in a played fight: the work, the places on the skill bar, what a charge does and what it doesn't teach, and that all of it is saved.</summary>
public class LiveImbuingTests
{
    private static ContentSet Content => TestData.Content;
    private const string Main = LiveCombat.MainCharge, Off = LiveCombat.OffCharge;

    private sealed class Line : Dictionary<Foe, double>, IWhereabouts
    {
        public (double X, double Y, double Z) Me { get; set; }
        public (double X, double Y, double Z) At(Foe foe) => (this[foe], 0, 0);
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Math.Abs(p.Value - place.X) <= meters).OrderBy(p => Math.Abs(p.Value - place.X)).Select(p => p.Key);
    }

    private static LiveCombat New(string[] skills, string main = "sword", string? off = null)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        Gear Of(string kind) => new() { Kind = kind, Material = Content.Materials.Values.First(m => Content.Gear[kind].MadeOf.Contains(m.Kind)).Id, Aspect = Content.Gear[kind].Focus ? "fire" : null };
        var own = life.Belongings = new Belongings { Main = Of(main), Off = off is null ? null : Of(off) }; foreach (var crystal in new[] { "shard", "crystal", "heart" }) own.Goods[crystal] = 9;
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3)) { Ground = new Line() };
    }
    private static Foe Put(LiveCombat f, double at)
    {
        var it = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1); var foe = new Foe { Def = it.Def, Level = 1, Lf = it.Lf, Hp = it.Hp * 100, MaxHp = it.MaxHp * 100, Armor = it.Armor };
        ((Line)f.Ground!)[foe] = at; return foe;
    }
    private static double Lost(Foe foe) => foe.MaxHp - foe.Hp;
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.05) f.Advance(0.05); }
    /// <summary>Set a spell into what a hand holds, by whoever knows it, without the time it takes.</summary>
    private static Gear Set(LiveCombat f, string charge, string spell, string crystal = "crystal")
    {
        var g = f.ItemOf(charge)!; var l = f.Life; var knew = l.Skills.TryGetValue(spell, out _); var skills = l.Skills.ToDictionary(); l.Skills[spell] = new SkillState { Id = spell }; l.Skills["enchanting"] = new SkillState { Id = "enchanting", Level = 40 };
        Assert.Equal(ImbueUse.Ready, new Imbuing(l, f.Growth).Enchant(g, spell, crystal)); l.Skills.Clear(); foreach (var (id, s) in skills) l.Skills[id] = s; return g;
    }
    private static Bolt Shoot(LiveCombat f, string charge) { Assert.Equal(SkillUse.Started, f.StartSkill(charge, [])); Wait(f, 0.5); var bolt = f.Release(); Assert.NotNull(bolt); return bolt; }

    // ---- the work -----------------------------------------------------------------------------------

    [Fact]
    public void TheWorkTakesThreeMinutesAndTheCrystalIsSpentAtItsEnd()
    {
        var f = New(["ember_bolt"]); var own = f.Life.Belongings!; var g = own.Main!; var made = new List<Gear>(); f.Enchanted += (x, _) => made.Add(x); var magic = f.Life.Current.GetValueOrDefault("magic");
        Assert.Equal(Crafting.Forge, f.EnchantsAt(g)); Assert.Equal(ImbueUse.NeedsSkill, f.StartEnchanting(g, "ember_bolt", "crystal")); Assert.Equal(ImbueUse.Ready, f.StartEnchanting(g, "ember_bolt", "shard"));
        f.Advance(90); Assert.Equal(0.5, f.EnchantingShare, 6); Assert.Equal(9, own.Goods["shard"]); f.StopWork(); Assert.Null(f.Enchanting); f.Advance(200); Assert.Null(g.In);   // walked away
        Assert.Equal(ImbueUse.Ready, f.StartEnchanting(g, "ember_bolt", "shard")); f.Advance(179); Assert.Null(g.In); f.Advance(1.1); Assert.Equal([g], made); Assert.Equal(8, own.Goods["shard"]); Assert.Equal((3, 3.0), (g.In!.Weave!.Most, g.In.Weave.Charges));
        Assert.Equal((1, 1), (f.Life.Counter("items_infused"), f.Life.Counter(Counters.Crafts))); Assert.True(f.Life.Current.GetValueOrDefault("magic") > magic && f.Life.Current.GetValueOrDefault("crafting") > 0);
    }

    [Fact]
    public void TenInfusedItemsTeachEnchantingAndAFightStopsTheWork()
    {
        var f = New(["ember_bolt"]); var g = f.Life.Belongings!.Main!; f.Life.Belongings.Goods["shard"] = 20;
        for (var i = 0; i < 9; i++) { f.StartEnchanting(g, "ember_bolt", "shard"); f.Advance(181); } Assert.False(f.Life.Skills.ContainsKey("enchanting"));
        f.StartEnchanting(g, "ember_bolt", "shard"); f.Advance(100); f.Engage(Put(f, 3)); f.Advance(0.1); Assert.Null(f.Enchanting); Assert.Equal(11, f.Life.Belongings.Goods["shard"]);
        while (!f.AtPeace) f.Advance(1); Assert.Equal(ImbueUse.Ready, f.StartEnchanting(g, "ember_bolt", "shard")); f.Advance(181); Assert.True(f.Life.Skills.ContainsKey("enchanting"));
        f.StartEnchanting(g, "ember_bolt", "shard"); f.Advance(181); Assert.Equal(6, g.In!.Weave!.Most); Assert.True(f.Life.Skills["enchanting"].Points > 0);
    }

    // ---- the bar --------------------------------------------------------------------------------------

    [Fact]
    public void AnItemHasAPlaceOnTheBarOnlyWhereThePlayerPutsIt()
    {
        var f = New(["power_strike", "ember_bolt"], "sword", "sword"); Set(f, Main, "tide_bolt"); Set(f, Off, "gale_bolt"); Assert.Equal(["power_strike", "ember_bolt"], f.SkillBar); Assert.Equal([Main, Off], f.Unplaced);
        Assert.True(f.Arrange(Main, 0)); Assert.Equal([Main, "ember_bolt", "power_strike"], f.SkillBar); Assert.True(f.Arrange(Off, 3)); Assert.Empty(f.Unplaced); Assert.True(f.Weave("stone_bolt")); Assert.Equal([Main, "ember_bolt", "power_strike", Off, "stone_bolt"], f.SkillBar);
        Assert.Equal(("tide_bolt", "gale_bolt", "stone_bolt"), (f.SkillOf(Main), f.SkillOf(Off), f.SkillOf("stone_bolt"))); Assert.True(f.IsBolt(Main) && f.IsWoven(Off) && f.CanPay(Main)); Assert.Equal(0, f.Price(Main));
        Assert.True(f.TakeOff(Off)); Assert.False(f.TakeOff(Off)); Assert.Equal([Off], f.Unplaced);

        // A full bar: the item takes the place of the skill it was put on, and nobody else's.
        foreach (var id in new[] { "counterblow", "battle_cry", "frost_grip", "static_palm", "light_flare", "mend", "frost_bolt" }) f.Life.Skills[id] = new SkillState { Id = id };
        var before = f.SkillBar.ToList(); Assert.Equal(8, before.Count); Assert.True(f.Arrange(Off, 2)); Assert.Equal([.. before[..2], Off, .. before[3..]], f.SkillBar); Assert.Contains(before[2], f.Usable.Skip(f.Places));
        Assert.True(f.Arrange(before[2], 2)); Assert.Equal(before, f.SkillBar); Assert.Equal([Off], f.Unplaced);   // off the bar it waits, and never slips back on by itself
        f.Life.Skills.Remove("counterblow"); f.Life.Skills.Remove("battle_cry"); f.Life.Skills.Remove("mend"); Assert.DoesNotContain(Off, f.SkillBar);

        // Another weapon in the hand: its place is empty, and comes back with the first one.
        var sword = f.Life.Belongings!.Main; f.Life.Belongings.Main = null; Assert.DoesNotContain(Main, f.SkillBar); f.Life.Belongings.Main = sword; Assert.Equal(Main, f.SkillBar[0]); Assert.Equal(SkillUse.NoCharge, New([]).StartSkill(Main, []));
    }

    // ---- in a fight -------------------------------------------------------------------------------------

    /// <summary>Whatever the wielder is good at, the blow of a charge is the same, and nothing of theirs is spent or grows.</summary>
    [Fact]
    public void AChargeHasItsOwnPowerAndTeachesNothing()
    {
        double Hurt(LiveCombat f) { var foe = Put(f, 5); var bolt = Shoot(f, Main); Assert.True(bolt.FromItem); return f.BoltLands(bolt, foe); }
        var plain = New([]); Set(plain, Main, "ember_bolt"); var motes = plain.Life.Motes = 1; var hurt = Hurt(plain); Assert.True(hurt > 0); Assert.True(plain.Life.Motes >= motes);
        var mage = New(["ember_bolt", "tide_bolt"], "wand"); mage.Life.Belongings!.Main!.Quality = "legendary"; Set(mage, Main, "ember_bolt"); mage.Life.Skills["ember_bolt"].Level = 10; Assert.Equal(hurt, Hurt(mage), 9);
        Assert.Equal(0, mage.CastsOf("ember_bolt")); Assert.Equal(0, mage.Life.Skills["ember_bolt"].UsesSingle + mage.Life.Skills["ember_bolt"].UsesGroup); Assert.Equal(5, mage.Life.Belongings.Main.In!.Weave!.Charges);
        var fire = mage.Life.Current.GetValueOrDefault("fire"); var foe = mage.Foes[0]; foe.Hp = 1; while (foe.Alive) mage.Advance(0.05); mage.Advance(5); Assert.False(mage.InFight); Assert.Equal(1, mage.Life.Counter(Counters.FightsWon));
        Assert.Equal(0, mage.Life.Counter(Counters.MeleeFightsWon)); Assert.Equal(0, mage.Life.Skills["ember_bolt"].Points); Assert.Equal(fire, mage.Life.Current.GetValueOrDefault("fire"));
    }

    [Fact]
    public void AChargeLeavesItsMarkAndSetsOffReactions()
    {
        var f = New([], "sword", "sword"); Set(f, Main, "ember_bolt"); Set(f, Off, "tide_bolt"); var foe = Put(f, 5); string? came = null; f.Reacted += (_, what) => came = what;
        f.BoltLands(Shoot(f, Main), foe); Assert.Equal("fire", f.MarkOn(foe)); Assert.Equal(SkillUse.NotReady, f.StartSkill(Off, [])); Assert.InRange(f.ChargeWait, 29, 30);
        while (f.ChargeWait > 0) { foe.Hp = foe.MaxHp; f.Advance(0.1); } f.BoltLands(Shoot(f, Off), foe); Assert.Equal("water", f.MarkOn(foe)); Assert.Null(came);
        var both = New(["ember_bolt"], "sword"); Set(both, Main, "tide_bolt"); foe = Put(both, 5); both.Reacted += (_, what) => came = what; both.Life.Motes = both.MaxMotes; both.StartSkill("ember_bolt", []); Wait(both, 0.5); both.BoltLands(both.Release()!, foe); Wait(both, 1.5); both.BoltLands(Shoot(both, Main), foe); Assert.NotNull(came);
    }

    [Fact]
    public void ABrokenOffCastKeepsTheChargeAndTheWaitBegins()
    {
        var f = New([]); var g = Set(f, Main, "ember_bolt"); var foe = Put(f, 2); f.Engage(foe); Assert.Equal(SkillUse.Started, f.StartSkill(Main, [])); f.Advance(0.1); Assert.True(f.Casting); Assert.True(f.StartDodge()); Assert.False(f.Casting);
        Assert.Equal(6, g.In!.Weave!.Charges); Assert.Equal(SkillUse.NotReady, f.StartSkill(Main, [])); Assert.Null(f.Release());
        Wait(f, 31); g.Condition = 0; Assert.Equal(SkillUse.ItemBroken, f.StartSkill(Main, [])); g.Condition = 1; for (var i = 0; i < 6; i++) { Shoot(f, Main); Wait(f, 31); } Assert.Equal(SkillUse.NoCharge, f.StartSkill(Main, []));
    }

    /// <summary>Every spell that can be set does its work from an item: bolts, what bursts and goes through, a touch, a trail, and healing.</summary>
    [Fact]
    public void EverySpellThatCanBeSetWorksFromAnItem()
    {
        var tried = new List<string>();
        foreach (var spell in Content.Skills.Values.Where(s => s.System == "magic" && Content.WeaveOf(s.Id) is not null))
        {
            var f = New([]); var g = Set(f, Main, spell.Id); var foe = Put(f, 1); f.Life.Hp = 5; var hp = f.Life.Hp; Assert.Equal(SkillUse.Started, f.StartSkill(Main, [foe]));
            if (f.IsWoven(spell.Id)) { Wait(f, 0.5); if (f.Release() is { } bolt) f.BoltLands(bolt, foe); } else if (f.CurrentTechnique is not null) f.TechniqueLands(foe); else Wait(f, 1.5);   // a trail only burns
            Assert.True(f.Mends(spell.Id) ? f.Life.Hp > hp + 1 : f.IsBarrier(spell.Id) ? f.WardLeft > 10 : Lost(foe) > 0, spell.Id); Assert.Equal(5, g.In!.Weave!.Charges); Assert.True(f.ChargeWait > 28, spell.Id); Assert.Empty(f.Life.Skills); tried.Add(spell.Id);
        }
        Assert.Contains("ember_touch", tried); Assert.Contains("ember_trail", tried); Assert.Contains("radiant_burst", tried); Assert.Contains("mend", tried); Assert.DoesNotContain("light_flare", tried); Assert.True(tried.Count >= 20, $"{tried.Count}");
    }

    // ---- filling ------------------------------------------------------------------------------------------

    [Fact]
    public void ALeylineAndTheOwnMotesFillWhatIsEmpty()
    {
        var f = New([]); var g = Set(f, Main, "ember_bolt"); var set = g.In!.Weave!; Shoot(f, Main); Wait(f, 31); Shoot(f, Main); Wait(f, 31); Assert.Equal(4, set.Charges);
        f.Life.Motes = 4; Assert.Equal(ImbueUse.Lacking, f.RefillCharge(g)); f.Life.Motes = 7; Assert.Equal(ImbueUse.Ready, f.RefillCharge(g)); Assert.Equal(2, f.Life.Motes, 9); Assert.Equal(5, set.Charges);
        f.OnLeyline = true; Wait(f, 17); Assert.Equal(6, set.Charges, 6); Assert.Equal(ImbueUse.Full, f.RefillCharge(g)); f.OnLeyline = false; Shoot(f, Main); f.Engage(Put(f, 3)); f.Life.Motes = 9; Assert.Equal(ImbueUse.NotNow, f.RefillCharge(g));
    }

    [Fact]
    public void AWishThatTravelsFillsAndBegins()
    {
        var f = New(["ember_bolt"]); var g = Set(f, Main, "ember_bolt"); var own = f.Life.Belongings!; Shoot(f, Main); Wait(f, 31); var fill = Chore.With(ChoreKind.Fill, f.Life, g); f.Life.Motes = 0; Assert.Equal(ItemUse.TooPoor, f.Do(fill, out _)); f.Life.Motes = 9; Assert.Equal(ItemUse.Done, f.Do(fill, out _)); Assert.Equal(6, g.In!.Weave!.Charges); Assert.Equal(ItemUse.NotNow, f.Do(fill, out _));
        own.Goods["shard"] = 1; var wish = Chore.Enchant(f.Life, g, "ember_bolt", "shard"); Assert.Same(g, f.PieceOf(wish)); Assert.Null(f.PieceOf(wish with { Place = 99 })); foreach (var end in new[] { "", "|ember_bolt", "|ember_bolt|iron_no", "|no|shard", "|ember_bolt|shard|more" }) Assert.NotEqual(ItemUse.Done, f.Do(wish with { Id = Chore.Like(g) + end }, out _));
        Assert.Null(f.Enchanting); Assert.Equal(ItemUse.Done, f.Do(wish, out _)); Assert.Same(g, f.Enchanting); Assert.Equal("ember_bolt", f.EnchantingWith); var left = 0; f.EnchantingStopped += () => left++; f.Engage(Put(f, 3)); f.Advance(0.1); Assert.Equal(1, left); Assert.Equal(1, own.Goods["shard"]);
    }

    // ---- what goes with the item ---------------------------------------------------------------------------

    [Fact]
    public void WhatIsInAnItemGoesWithItToTheStallTheGroundAndTheSave()
    {
        var f = New([]); var g = Set(f, Main, "ember_bolt", "shard"); g.In!.Weave!.Charges = 2.5; g.In.Runes.Add("rune_of_stone"); var bare = new Gear { Kind = g.Kind, Material = g.Material };
        Assert.Equal(Merchant.RepairCost(f.Life, new Gear { Kind = g.Kind, Material = g.Material, Condition = 0.5 }), Merchant.RepairCost(f.Life, Worn(g))); g.Condition = 1; Assert.Equal(Outfit.Price(Content, bare) + 1.5 * (15 + 60), Outfit.Price(Content, g), 9); Assert.True(Merchant.Pays(Content, g) > Merchant.Pays(Content, bare));
        var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)).Belongings!.Main!; Same(g, back);
        var lies = new Find(); lies.Gear.Add(g); lies.Gear.Add(bare); Find? again = null; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, k => LiveCombat.Keep(k, lies)), SavedGame.PlayFormat, k => again = LiveCombat.Keep(k, (Find?)null)); Same(g, again!.Gear[0]); Assert.Null(again.Gear[1].In);
        g.In.Runes.Add("rune_of_nothing"); Assert.Throws<UnknownContentException>(() => SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = f.Life }.Write(Content)));
        static Gear Worn(Gear g) { g.Condition = 0.5; return g; }
        static void Same(Gear a, Gear b) { Assert.Equal((a.In!.Weave!.Skill, a.In.Weave.Crystal, a.In.Weave.Most, a.In.Weave.Charges), (b.In!.Weave!.Skill, b.In.Weave.Crystal, b.In.Weave.Most, b.In.Weave.Charges)); Assert.Equal(a.In.Runes, b.In.Runes); }
    }

    [Fact]
    public void AFightWithAChargeOnItsWayGoesOnAfterLoading()
    {
        var f = New([]); Set(f, Main, "ember_bolt"); var foe = Put(f, 5); f.Engage(foe); f.StartSkill(Main, []); f.Advance(0.1);
        byte[] Bytes(LiveCombat x) => Keeper.Save(Content, SavedGame.PlayFormat, x.Keep); var saved = Bytes(f); var back = new LiveCombat(Content, f.Life, f.Region, new Random(3)); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(saved, Bytes(back));
        Assert.True(back.Casting); Assert.Equal(Main, back.CurrentTechnique!.Charge); Wait(back, 0.5); var bolt = back.Release()!; Bolt? flies = null; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, k => LiveCombat.Keep(k, bolt)), SavedGame.PlayFormat, k => flies = LiveCombat.Keep(k, (Bolt?)null)); Assert.True(flies!.FromItem);
        var wait = back.ChargeWait; Assert.True(wait > 29); var last = new LiveCombat(Content, f.Life, f.Region, new Random(3)); Keeper.Load(Content, Bytes(back), SavedGame.PlayFormat, last.Keep); Assert.Equal(wait, last.ChargeWait);
        var work = New(["ember_bolt"]); work.StartEnchanting(work.Life.Belongings!.Main!, "ember_bolt", "shard"); work.Advance(60); var on = new LiveCombat(Content, work.Life, work.Region, new Random(3)); Keeper.Load(Content, Bytes(work), SavedGame.PlayFormat, on.Keep); Assert.Same(work.Life.Belongings.Main, on.Enchanting); on.Advance(121); Assert.NotNull(work.Life.Belongings.Main!.In);
    }
}
