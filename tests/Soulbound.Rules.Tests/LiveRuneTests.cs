namespace Soulbound.Rules.Tests;

/// <summary>Runes in a played fight: what each of the eight does to its wearer, the work of carving them, and that it is saved.</summary>
public class LiveRuneTests
{
    private static ContentSet Content => TestData.Content;
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }

    private static LiveCombat New(string quality = "legendary", params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        life.Belongings = new Belongings { Main = new Gear { Kind = "sword", Material = "iron", Quality = quality }, Suit = new Gear { Kind = "jerkin", Material = "leather", Quality = quality } };
        foreach (var crystal in new[] { "shard", "crystal" }) life.Belongings.Goods[crystal] = 9; return new LiveCombat(Content, life, Content.Regions["sunfields"], new Even());
    }
    private static Foe Put(string kind = "dire_boar") { var it = Combat.MakeFoe(Content, Content.Creatures[kind], 1); return new Foe { Def = it.Def, Level = 1, Lf = it.Lf, Hp = it.Hp * 100, MaxHp = it.MaxHp * 100, Armor = it.Armor }; }
    /// <summary>What something is with a rune, against without it.</summary>
    private static double Change(string rune, Func<LiveCombat, double> of, string quality = "legendary", params string[] skills)
    {
        var plain = New(quality, skills); var with = New(quality, skills); (with.Life.Belongings!.Main!.In ??= new()).Runes.Add(rune); return of(with) / of(plain);
    }
    private static double Swing(LiveCombat f) { var foe = Put(); f.Engage(foe); f.StartSwing(); f.Advance(0.3); f.SwingLands(foe, 0); return foe.MaxHp - foe.Hp; }
    private static double Bolt(LiveCombat f) { var foe = Put(); f.Engage(foe); f.Life.Motes = 9; Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); for (var i = 0; i < 10; i++) f.Advance(0.05); return f.BoltLands(f.Release()!, foe); }
    private static double Struck(LiveCombat f, string by, bool melee) { var foe = Put(by); f.Engage(foe); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.Advance(3); return f.FoeStrikes(foe, true, melee)!.Value.Damage; }

    [Fact]
    public void EmbersAddToTheQualityOfTheWeaponAndDawnToSpells()
    {
        Assert.Equal(1.55 / 1.5, Change("rune_of_embers", Swing), 6); Assert.Equal(1.05, Change("rune_of_embers", Swing, "standard"), 6); Assert.Equal(1, Change("rune_of_embers", Bolt, "legendary", "ember_bolt"), 6);
        Assert.Equal(1.05, Change("rune_of_dawn", Bolt, "legendary", "ember_bolt"), 6); Assert.Equal(1, Change("rune_of_dawn", Swing), 6);
    }

    [Fact]
    public void AChargeKeepsTheStrengthOfItsWeave() => Assert.Equal(1, Change("rune_of_dawn", f =>
    {
        Imbued.Give(f.Life.Belongings!.Main!, "ember_bolt", "crystal", 6); var foe = Put(); f.Engage(foe); Assert.Equal(SkillUse.Started, f.StartSkill(LiveCombat.MainCharge, [])); for (var i = 0; i < 10; i++) f.Advance(0.05); return f.BoltLands(f.Release()!, foe);
    }), 6);

    [Fact]
    public void TheOtherSixChangeTheirOwnStat()
    {
        Assert.Equal(1.05, Change("rune_of_life", f => LifeEngine.Derive(f.Life).MaxHp), 9); Assert.Equal(1.05, Change("rune_of_tides", f => f.Flow), 9); Assert.Equal(1.05, Change("rune_of_winds", f => f.MoveMultiplier), 9);
        Assert.Equal(1.55 / 1.5, Change("rune_of_stone", f => LifeEngine.Derive(f.Life).Armor), 9); Assert.Equal(0.95, Change("rune_of_dusk", f => Stealth.NoticeMeters(f.Life, 10, new(false, 0, false))), 9); Assert.Equal(0.95, Change("rune_of_dusk", f => Stealth.NoticeMeters(f.Life, 10, new(true, 0, false))), 9);
        Assert.Equal(0.95, Change("rune_of_silence", f => Struck(f, "battlemage", false)), 6); Assert.Equal(1, Change("rune_of_silence", f => Struck(f, "battlemage", true)), 6);
        Assert.Equal(1, Change("rune_of_silence", f => Struck(f, "clockwork_sentry", false)), 6);   // an arrow is no spell
    }

    [Fact]
    public void TheSameRuneTwiceIsNoBetterAndABrokenItemsSleep()
    {
        var f = New(); var own = f.Life.Belongings!; var plain = LifeEngine.Derive(f.Life).MaxHp; foreach (var g in own.Worn) (g.In ??= new()).Runes.Add("rune_of_life");
        Assert.Equal(1.05, LifeEngine.Derive(f.Life).MaxHp / plain, 9); own.Main!.Condition = 0; Assert.Equal(1.05, LifeEngine.Derive(f.Life).MaxHp / plain, 9); own.Suit!.Condition = 0; Assert.Equal(plain, LifeEngine.Derive(f.Life).MaxHp, 9);
        own.Suit.Condition = own.Main.Condition = 1; f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; Assert.Equal(ItemUse.Done, f.TakeOff(own.Suit!)); Assert.Equal(ItemUse.Done, f.TakeOff(own.Main!)); Assert.Equal(plain, f.Life.Hp, 9); Assert.Empty(f.RunesWorn);
    }

    [Fact]
    public void SpeedStaysWithinTheLimitForAllThatIsAdded()
    {
        var f = New(); (f.Life.Belongings!.Main!.In ??= new()).Runes.Add("rune_of_winds"); Assert.True(f.MoveMultiplier <= 1.5);
    }

    // ---- the work ---------------------------------------------------------------------------------------

    [Fact]
    public void ARuneTakesItsTimeAndItsCrystalAtTheEnd()
    {
        var f = New(); var g = f.Life.Belongings!.Main!; var goods = f.Life.Belongings.Goods; Assert.Equal(ImbueUse.NeedsSkill, f.StartCarving(g, "rune_of_life")); f.Life.FormsTaken.Add("runesmith"); var taught = new List<string>(); f.Carved += (_, rune, sum) => { taught.Add(rune); Assert.True(sum.Xp > 0); };
        Assert.Equal(ImbueUse.Ready, f.StartCarving(g, "rune_of_life")); Assert.Same(g, f.CarvingInto); Assert.Null(f.Enchanting); f.Advance(90); Assert.Equal(0.5, f.CarvingShare, 6); Assert.Equal(9, goods["crystal"]); Assert.Null(g.In); f.Advance(91);
        Assert.Equal(["rune_of_life"], g.In!.Runes); Assert.Equal(8, goods["crystal"]); Assert.Equal(["rune_of_life"], taught); Assert.Null(f.Carving); Assert.Equal(1, f.Life.Counter(LiveCounters.RunesCarved)); Assert.Equal(1, f.Life.Counter(Counters.Crafts));
        f.StartCarving(g, "rune_of_dawn"); f.StopWork(); f.Advance(200); Assert.Single(g.In.Runes); Assert.Equal(8, goods["crystal"]);
        f.StartCarving(g, "rune_of_dawn"); f.Engage(Put()); f.Advance(1); Assert.Null(f.Carving);
    }

    [Fact]
    public void ARuneInAFullItemTakesThePlaceOfThePickedOne()
    {
        var f = New("fine"); f.Life.FormsTaken.Add("runesmith"); var g = f.Life.Belongings!.Main!; f.StartCarving(g, "rune_of_life"); f.Advance(181); Assert.Equal(ImbueUse.NoSlot, f.StartCarving(g, "rune_of_dawn"));
        Assert.Equal(ImbueUse.Ready, f.StartCarving(g, "rune_of_dawn", "rune_of_life")); f.Advance(100); Assert.Equal(["rune_of_life"], g.In!.Runes); f.Advance(81); Assert.Equal(["rune_of_dawn"], g.In.Runes); Assert.Equal(7, f.Life.Belongings.Goods["crystal"]);
    }

    [Fact]
    public void PracticeCountsForTheDeedAndTakesAShardAndAPlainPiece()
    {
        var f = New(); f.Life.FormsTaken.Add("runesmith"); var plain = Content.Materials.Values.First(m => m.Kind == "wood" && m.Grade == "common").Id; Assert.Equal(ImbueUse.Lacking, f.StartPractice(plain)); f.Life.Belongings!.Goods[plain] = 1;
        Assert.Equal(ImbueUse.Ready, f.StartPractice(plain)); Assert.Equal(plain, f.Practicing); f.Advance(181); Assert.Null(f.Practicing); Assert.Equal(1, f.Life.Counter(LiveCounters.RunesPracticed)); Assert.Equal(8, f.Life.Belongings.Goods["shard"]); Assert.False(f.Life.Belongings.Goods.ContainsKey(plain));
    }

    [Fact]
    public void CarvingGoesOnAfterLoading()
    {
        var f = New("fine"); f.Life.FormsTaken.Add("runesmith"); var g = f.Life.Belongings!.Main!; f.StartCarving(g, "rune_of_life"); f.Advance(181); f.StartCarving(g, "rune_of_dawn", "rune_of_life"); f.Advance(60);
        byte[] Bytes(LiveCombat x) => Keeper.Save(Content, SavedGame.PlayFormat, x.Keep); var saved = Bytes(f); var back = new LiveCombat(Content, f.Life, f.Region, new Even()); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        Assert.Equal(saved, Bytes(back)); Assert.Same(g, back.CarvingInto); Assert.Equal(f.CarvingShare, back.CarvingShare); back.Advance(121); Assert.Equal(["rune_of_dawn"], g.In!.Runes);
    }
}
