namespace Soulbound.Rules.Tests;

/// <summary>Steady Hands, Thick Blood, Iron Gut and Slow Hourglass in the played game, from birth and awake.</summary>
public class MoreGiftsInPlayTests
{
    private static ContentSet Content => TestData.Content;
    private static LifeState Life(string? gift, bool awake = false, string? weapon = null)
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 5; l.Belongings = new(); if (weapon is not null) l.Belongings.Main = new Gear { Kind = weapon, Material = weapon == "bow" ? "oak" : "iron" }; if (gift is not null) { l.Birthright = new BirthrightState { Id = gift }; if (awake) { l.Birthright.Points = 400; l.Birthright.Level = 10; l.GiftRecord.Awakened = true; } }
        l.Hp = MaxHp(l); return l;
    }
    private static double MaxHp(LifeState l) => LifeEngine.Derive(l).MaxHp;
    private static LiveCombat Play(LifeState l, SavedLuck? dice = null) => new(Content, l, Content.Regions["sunfields"], new Random(1), dice);
    private static LiveCombat Play(string? gift, bool awake = false, string? weapon = null) => Play(Life(gift, awake, weapon));
    private static Foe Foe(string kind = "dire_boar", int level = 5, double hp = 1e6, double armor = -1) { var f = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = f.Def, Level = level, Lf = f.Lf, Hp = hp, MaxHp = hp, Armor = armor < 0 ? f.Armor : armor }; }
    private static double Shoot(LiveCombat f, Foe on) { var shot = f.StartSwing()!; f.Advance(shot.Seconds + 1e-6); return f.ArrowLands(shot, on); }
    private static void End(LiveCombat f) { while (f.InFight) f.Advance(0.1); }
    private static double Done(LiveCombat f) => f.Awakening.Done;

    // ---- Steady Hands ----

    [Fact]
    public void ABowHitsCriticallyMoreOften()
    {
        double Share(string? gift, string weapon)
        {
            var f = Play(Life(gift, weapon: weapon), new SavedLuck(5)); var foe = Foe(); var hits = 0; f.Engage(foe); for (var i = 0; i < 4000; i++) { f.Life.Hp = MaxHp(f.Life); f.Walked(1, 0.2); var shot = f.StartSwing()!; f.Advance(shot.Seconds + 1e-6); if (weapon == "bow") f.ArrowLands(shot, foe); else f.SwingLands(foe); if (f.CriticalBlow) hits++; } return hits / 4000.0;
        }
        var plain = Share(null, "bow"); Assert.InRange(Share("steady_hands", "bow") - plain, 0.07, 0.13); Assert.Equal(Share(null, "sword"), Share("steady_hands", "sword"));
    }

    [Fact]
    public void OnlyTheFirstShotFromStillnessGoesThroughArmor()
    {
        var f = Play("steady_hands", true, "bow"); var g = Play("steady_hands", false, "bow"); double[] Worth(LiveCombat p)
        {
            var foe = Foe(armor: 400); p.Walked(1, 0.2); p.Advance(1.1); var first = Shoot(p, foe); var second = Shoot(p, foe); p.Walked(1, 0.2); var third = Shoot(p, foe); p.Walked(1, 0.2); p.Advance(1.1); return [first, second, third, Shoot(p, foe)];
        }
        var awake = Worth(f); var before = Worth(g); Assert.True(awake[0] > before[0] * 1.5); Assert.True(awake[3] > before[3] * 1.5); Assert.InRange(awake[1] / before[1], 0.8, 1.2); Assert.InRange(awake[2] / before[2], 0.8, 1.2);
    }

    [Fact]
    public void AHeavyShotFromStillnessPiercesTooAndASwordNever()
    {
        Swing Heavy(LiveCombat f) { Assert.Equal(SkillUse.Started, f.StartHeavy()); return f.LetHeavyGo()!; }
        var bow = Play("steady_hands", true, "bow"); bow.Advance(1.2); var shot = Heavy(bow); Assert.Equal(1, shot.Pierces); bow.Advance(shot.Seconds + 0.1); Assert.Equal(0, Heavy(bow).Pierces);
        var sword = Play("steady_hands", true, "sword"); sword.Advance(1.2); Assert.Equal(0, Heavy(sword).Pierces);
    }

    [Fact]
    public void AFoeCountsThatFellFromAfarWithoutTouchingAnybody()
    {
        var f = Play("steady_hands", weapon: "bow"); var foe = Foe(hp: 0.01); Shoot(f, foe); End(f); Assert.Equal(1, Done(f));
        var hurt = Foe(); f.Engage(hurt); while (f.Time < hurt.NextAttack) f.Advance(0.05); Assert.True(f.FoeStrikes(hurt, true)!.Value.Damage > 0); hurt.Hp = 0.01; Shoot(f, hurt); End(f); Assert.Equal(1, Done(f));
        var sword = Play("steady_hands", weapon: "sword"); var near = Foe(hp: 0.01); sword.StartSwing(); sword.SwingLands(near); End(sword); Assert.Equal(0, Done(sword));
    }

    // ---- Hundred Hands ----

    /// <summary>One Power Strike on a foe without armor. Returns what it dealt, and what of it was the repeat.</summary>
    private static (double All, double Again) Strikes(LiveCombat f, Foe foe)
    {
        var again = 0.0; void Counts(Foe _, double d) => again += d; f.Repeated += Counts; f.FillWill(); f.Life.Hp = MaxHp(f.Life); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); var before = foe.Hp; f.Advance(f.CurrentTechnique!.Seconds * 0.9); f.TechniqueLands(foe); f.Repeated -= Counts; f.Advance(1); return (before - foe.Hp, again);
    }
    private static LiveCombat Many(bool awake, out Foe foe) { var f = Play("hundred_hands", awake, "sword"); f.Life.Skills["power_strike"] = new SkillState { Id = "power_strike" }; foe = Foe(armor: 0); f.Engage(foe); return f; }

    [Theory, InlineData(false, 0.5), InlineData(true, 1)]
    public void ATechniqueLandsOnceMoreForSixSecondsAndRestsForNinety(bool awake, double share)
    {
        var f = Many(awake, out var foe); Assert.Equal(0, Strikes(f, foe).Again); Assert.Equal(GiftUse.Hands, f.UseGift(null)); var spread = 2.2 * Content.Config.Assumed.Combat.DamageVariance;
        var (all, again) = Strikes(f, foe); Assert.InRange(again / (all - again), share * (1 - spread), share * (1 + spread)); Assert.Equal(GiftUse.NotReady, f.UseGift(null));
        f.Advance(6); Assert.Equal(0, f.HandsSecondsLeft); Assert.Equal(0, Strikes(f, foe).Again); Assert.InRange(f.GiftReadyIn, 75, 86); f.Advance(f.GiftReadyIn); Assert.Equal(GiftUse.Hands, f.UseGift(null));
    }

    [Fact]
    public void AwakeOnlyTheFirstUseOfAFightRepeatsThemWhole()
    {
        var f = Many(true, out var foe); double Share() { f.UseGift(null); var (all, again) = Strikes(f, foe); return again / (all - again); }
        Assert.True(Share() > 0.75); while (f.GiftReadyIn > 0) { f.FoeStrikes(foe, false); f.Life.Hp = MaxHp(f.Life); f.StartSwing(); f.Advance(0.5); f.SwingLands(foe); f.Advance(0.5); } Assert.True(f.InFight); Assert.InRange(Share(), 0.3, 0.7);
    }

    [Fact]
    public void ARepeatGivesNoWillAndTeachesNothing()
    {
        (double Will, int Uses) After(bool many) { var f = Many(true, out var foe); if (many) f.UseGift(null); f.FillWill(); f.StartSkill("power_strike", [foe]); f.Advance(f.CurrentTechnique!.Seconds * 0.9); f.TechniqueLands(foe); return (f.Will, f.Life.Skills["power_strike"].UsesSingle); }
        Assert.Equal(After(false), After(true));
    }

    [Fact]
    public void OnlyARepeatThatBeatsAChampionCounts()
    {
        double Beats(double hp, string kind) { var f = Many(false, out _); var foe = Foe(kind, armor: 0, hp: hp); f.Engage(foe); f.UseGift(null); Strikes(f, foe); Assert.False(foe.Alive); return Done(f); }
        double Once(string kind) { var f = Many(false, out _); var foe = Foe(kind, armor: 0); f.Engage(foe); return Strikes(f, foe).All; }
        var champion = Content.Creatures.Values.First(c => c is { Tier: "champion", Surrenders: false }).Id; var blow = Once(champion); Assert.Equal(1, Beats(blow * 1.25, champion)); Assert.Equal(0, Beats(blow * 0.5, champion));
    }

    [Theory, InlineData(false, 0.5), InlineData(true, 1)]
    public void TheRepeatsGoOnAfterASave(bool awake, double share)
    {
        var f = Many(awake, out var foe); f.UseGift(null); f.Advance(2); var back = Play(f.Life); Foe? again = null; Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, k => { k.It(foe); f.Keep(k); }), SavedGame.PlayFormat, k => { again = k.It((Foe?)null); back.Keep(k); });
        Assert.Equal((f.HandsSecondsLeft, f.GiftReadyIn), (back.HandsSecondsLeft, back.GiftReadyIn)); var (all, more) = Strikes(back, again!); Assert.InRange(more / (all - more), share * 0.7, share * 1.3);
        back.Life.BelongTo(new SoulRecord()); Assert.Equal(f.HandsSecondsLeft, back.HandsSecondsLeft + (back.Time - f.Time), 6);
        while (back.GiftReadyIn > 0) { back.Life.Hp = MaxHp(back.Life); back.StartSwing(); back.SwingLands(again!); back.Advance(1); Assert.True(back.InFight); } back.UseGift(null); (all, more) = Strikes(back, again!); Assert.InRange(more / (all - more), 0.3, 0.7);   // the whole one of this fight is spent
    }

    // ---- Loaded Dice ----

    private static LiveCombat Dice(LuckFor what, bool awake = false) { var f = Play("loaded_dice", awake, "sword"); while (f.DiceFor != what) Assert.Equal(GiftUse.Dice, f.UseGift(null)); return f; }

    [Fact]
    public void AChosenHitIsCriticalOnceADay()
    {
        var f = Dice(LuckFor.Hit); var foe = Foe(armor: 0); f.Engage(foe); bool Swings() { f.Life.Hp = MaxHp(f.Life); f.StartSwing(); f.SwingLands(foe); var critical = f.CriticalBlow; f.Advance(1); return critical; }
        Assert.True(Swings()); Assert.Equal(LuckFor.Nothing, f.DiceFor); Assert.Equal(1, Done(f)); Assert.False(Swings()); Assert.Equal(GiftUse.NotReady, f.UseGift(null)); f.Life.PlayMinutes += 2 * 40; Assert.Equal(GiftUse.Dice, f.UseGift(null));
    }

    [Fact]
    public void AChosenDropTakesThePlaceOfTheRollAndWaitsForAFoeThatHasOne()
    {
        for (var i = 0; i < 20; i++)
        {
            var f = Dice(LuckFor.Drop); var boar = Foe(hp: 0.01); f.Engage(boar); f.StartSwing(); f.SwingLands(boar); End(f); Assert.Equal(1, f.Life.Belongings!.Goods["beast_hide"]); Assert.Equal(LuckFor.Nothing, f.DiceFor); Assert.Equal(0, f.Gifts.UsesLeft);
        }
        var rng = new Random(1); var none = Content.Creatures.Values.First(c => new GiftPowers(Life("loaded_dice"), new(Life("loaded_dice"), new()), Life(null).Powers).MayDrop(c).Count == 0); var g = Dice(LuckFor.Drop); Assert.Null(g.ChosenDrop(none, rng)); Assert.Equal(LuckFor.Drop, g.DiceFor); Assert.Equal(1, g.Gifts.UsesLeft);
        Assert.Null(Dice(LuckFor.Hit).ChosenDrop(Content.Creatures["dire_boar"], rng)); Assert.Equal(("beast_hide", 1), (g.ChosenDrop(Content.Creatures["dire_boar"], rng)!.Value.Chosen, (int)Done(g)));
    }

    [Fact]
    public void AChosenTameFollowsForSureAndNothingIsUsedUpWithoutATry()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var l = Life("loaded_dice"); l.Skills["animal_taming"] = new SkillState { Id = "animal_taming" }; l.Belongings!.Goods["boar_meat"] = 1; var f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(seed)); while (f.DiceFor != LuckFor.Tame) f.UseGift(null);
            var boar = Foe(); boar.Who = "a boar"; Assert.Equal(FoodUse.Started, f.Offer(boar, 1, true)); for (var t = 0.0; f.Courting is not null && t < 200; t += 0.5) { f.Sit(0.5, 1, true); f.Advance(0.5); } Assert.Single(l.Pack.Companions); Assert.Equal(0, f.Gifts.UsesLeft);
        }
    }

    [Fact]
    public void AwakeTheKeyPassesTheDropOnceOneWasChosenToday()
    {
        var f = Dice(LuckFor.Drop, awake: true); Assert.NotNull(f.ChosenDrop(Content.Creatures["dire_boar"], new Random(1))); List<LuckFor> seen = []; for (var i = 0; i < 3; i++) { f.UseGift(null); seen.Add(f.DiceFor); } Assert.Equal([LuckFor.Hit, LuckFor.Tame, LuckFor.Nothing], seen);
    }

    [Fact]
    public void TheChoiceIsSavedWithTheFight()
    {
        var f = Dice(LuckFor.Tame); var again = Play(f.Life); Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, again.Keep); Assert.Equal(LuckFor.Tame, again.DiceFor);
    }

    // ---- Thick Blood ----

    [Theory, InlineData("bleed"), InlineData("poison")]
    public void ItTakesLessAndLastsAsLong(string effect)
    {
        (double Lost, double Seconds) Bleeds(string? gift) { var f = Play(gift); var foe = Foe(); f.Engage(foe); var lost = 0.0; f.Harmed += (who, what, much) => { if (who is null && what == effect) lost += much; }; Assert.True(f.Suffer(effect, 5, by: foe)); var began = f.Time; while (f.OwnAils.Any()) { f.Life.Hp = MaxHp(f.Life); f.Advance(0.1); } return (lost, f.Time - began); }
        var plain = Bleeds(null); var thick = Bleeds("thick_blood"); Assert.Equal(0.6, thick.Lost / plain.Lost, 2); Assert.Equal(plain.Seconds, thick.Seconds, 3);
    }

    [Fact]
    public void AwakeNoBleedTakesTheLastPoint()
    {
        bool Lives(string effect, bool awake) { var f = Play("thick_blood", awake); var foe = Foe(); f.Engage(foe); f.Suffer(effect, 50, by: foe); f.Life.Hp = 2; for (var i = 0; i < 80 && !f.Fallen; i++) f.Advance(0.1); return !f.Fallen; }
        Assert.True(Lives("bleed", true)); Assert.False(Lives("bleed", false)); Assert.False(Lives("poison", true));
    }

    [Fact]
    public void OneFoeCountsOnceForEachOfTheTwo()
    {
        var f = Play("thick_blood"); var foe = Foe(); f.Engage(foe); void Outlast(string effect) { f.Suffer(effect, 0.1, by: foe); while (f.OwnAils.Any()) f.Advance(0.1); f.Engage(foe); f.Advance(0.1); }
        Outlast("bleed"); Assert.Equal(1, Done(f)); Outlast("bleed"); Assert.Equal(1, Done(f)); Outlast("poison"); Assert.Equal(2, Done(f));
    }

    // ---- Iron Gut ----

    [Fact]
    public void RawMeatIsAMealForIt()
    {
        var f = Play("iron_gut"); f.Life.Belongings!.Goods["boar_meat"] = 2; f.Life.Belongings.Goods["wolf_meat"] = 1; Assert.Equal(ItemUse.Done, f.Use("boar_meat")); var food = TestData.Spec.Food; Assert.Equal((food.Helps["meat"], food.Share), (f.Life.Meal!.What, f.Life.Meal.Share)); Assert.Equal(1, f.Life.Belongings.Goods["boar_meat"]); Assert.Equal(1, Done(f));
        f.Use("boar_meat"); Assert.Equal(1, Done(f)); f.Use("wolf_meat"); Assert.Equal(2, Done(f));   // five kinds, not five meals
        f.Life.Belongings.Goods["wolf_meat"] = 1; f.Engage(Foe()); Assert.Equal(ItemUse.NotNow, f.Use("wolf_meat"));   // a meal takes peace
        var other = Play("momentum"); other.Life.Belongings!.Goods["boar_meat"] = 1; Assert.Equal(ItemUse.NotHere, other.Use("boar_meat"));
    }

    [Fact]
    public void AwakeItTakesOnWhatItAte()
    {
        double Struck(string? eaten) { var f = Play("iron_gut", true); if (eaten is not null) { f.Life.Belongings!.Goods[eaten] = 1; f.Use(eaten); f.Life.Meal = null; } var boar = Foe(); f.Engage(boar); while (f.Time < boar.NextAttack) f.Advance(0.05); return f.FoeStrikes(boar, true)!.Value.Damage; }
        Assert.Equal(0.75, Struck("boar_meat") / Struck(null), 6);
    }

    // ---- Slow Hourglass ----

    [Fact]
    public void GoodLastsLongerAndBadEndsSooner()
    {
        double Cries(LiveCombat f) { f.Life.Skills["battle_cry"] = new SkillState { Id = "battle_cry" }; var foe = Foe(); while (f.Will < 60) { var s = f.StartSwing()!; f.SwingLands(foe); f.Advance(s.Seconds + 1e-6); } Assert.Equal(SkillUse.Started, f.StartSkill("battle_cry", [foe])); return f.CrySecondsLeft; }
        Assert.Equal(1.3, Cries(Play("slow_hourglass")) / Cries(Play("momentum")), 6);
        double Poisoned(LiveCombat f) { f.Engage(Foe()); f.Suffer("stun", by: Foe()); return f.OwnAils.Single().Seconds; } Assert.Equal(0.85, Poisoned(Play("slow_hourglass")) / Poisoned(Play("momentum")), 6);
    }

    [Fact]
    public void WhatItGivesToOthersLastsLongerOnceAwakeAndNeverLongerTwice()
    {
        double Heard(LiveCombat from, LiveCombat by) { by.Heartened("battle_cry", from.CryGives("battle_cry")); return by.CrySecondsLeft; } var plain = Heard(Play("momentum"), Play("momentum"));
        Assert.Equal(plain, Heard(Play("slow_hourglass"), Play("momentum")), 6); Assert.Equal(1.3 * plain, Heard(Play("slow_hourglass", true), Play("momentum")), 6); Assert.Equal(1.3 * plain, Heard(Play("slow_hourglass", true), Play("slow_hourglass")), 6);
    }

    [Fact]
    public void AFightWonWithThreeGoodThingsAtWorkCounts()
    {
        var f = Play("slow_hourglass"); void Win(params string[] with)
        {
            f.Life.Meal = with.Contains("meal") ? new Meal("health", 0.1, 1e9) : null; if (with.Contains("cry")) f.Heartened(); if (with.Contains("ward")) f.RaiseWard(5); var foe = Foe(hp: 0.01); f.Engage(foe); f.StartSwing(); f.SwingLands(foe); End(f); f.Advance(60);
        }
        Win("meal", "cry"); Assert.Equal(0, Done(f)); Win("meal", "cry", "ward"); Assert.Equal(1, Done(f)); Win(); Assert.Equal(1, Done(f));
    }

    // ---- saving ----

    [Fact]
    public void AShotInTheAirAndWhatCountsSoFarAreSaved()
    {
        var f = Play("steady_hands", true, "bow"); var foe = Foe(hp: 0.01); Shoot(f, foe); f.Advance(1.2); var shot = f.StartSwing()!; Assert.Equal(0, shot.Pierces); f.Walked(1, 0.2); f.Advance(shot.Seconds + 1.2); Assert.Equal(1, f.StartSwing()!.Pierces);
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = Play(f.Life); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep); Assert.Equal(1, back.CurrentSwing!.Pierces); Assert.Equal(saved, Keeper.Save(Content, SavedGame.PlayFormat, back.Keep));
    }
}
