using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Battle Will tab: techniques, Surge, pressure, imbuing, races and the path to Unison.</summary>
public class WillTests
{
    private static readonly int[] Points = [1, 20, 60, 150, 300];

    /// <summary>A life at these ranks. Content is its own, so that a test can add skills.</summary>
    private static (LifeState Life, WillArts Arts) Start(int will, int magic = 0, string race = "human", params string[] knows)
    {
        var c = ContentSet.Load(TestData.DataDir); var l = LifeEngine.Create(c, c.Races[race], 0); var g = new GrowthRecord();
        l.Skills.Clear();   // what a race is born with would add to the ranks
        foreach (var (system, rank, skill) in new[] { ("will", will, "power_strike"), ("magic", magic, "ember_bolt") })
        {
            if (rank > 0) l.Skills[skill] = new SkillState { Id = skill, Level = Points[rank - 1] };
            if (rank == 5) g.RankDeeds.Add(system);
        }
        foreach (var id in knows)
        {
            if (!c.Skills.ContainsKey(id)) c.Skills[id] = new SkillDef { Id = id, Tier = "unique", Category = "passive", System = "none" };
            if (!l.Skills.ContainsKey(id)) l.Skills[id] = new SkillState { Id = id };
        }
        var arts = new WillArts(l, new SkillGrowth(l, g), new WillRecord()); Assert.Equal(will, arts.Rank);
        return (l, arts);
    }
    private static WillTechnique T(string form, params string[] intents) => new() { Form = form, Intents = intents };
    private static TechniquePlan Plan(WillTechnique t, string family = "foci", double? power = null) => TestData.Content.Will.Plan(TestData.Content.Config.Spec.Will, t, family, power);

    // ---- techniques ------------------------------------------------------------------------------------

    [Fact]
    public void ATechniqueCostsWhatItsPowerCosts()
    {
        Assert.Equal((11.6, 8.0), (Math.Round(Plan(T("strike", "crush")).Will, 6), Plan(T("strike", "crush")).Power));
        Assert.Equal(15.8, Plan(T("strike", "crush", "sever")).Will, 6); Assert.Equal(21.4, Plan(T("strike", "crush", "sever", "steel")).Will, 6);
        Assert.Equal(11.6, Plan(T("strike", "crush"), "foci", 8).Will, 6);   // a catalog skill's own power
    }

    [Theory]
    [InlineData("blades", "sever", "swift")]
    [InlineData("heavy", "crush", "steel")]
    [InlineData("polearms", "pierce", "ward")]
    [InlineData("ranged", "pierce", "swift")]
    [InlineData("unarmed", "crush", "swift")]
    [InlineData("shields", "ward", "steel")]
    public void AWeaponMakesItsOwnIntentsCheaper(string family, string one, string two)
    {
        Assert.Equal(10.8, Plan(T("strike", one, two), family).Will, 6); Assert.Equal(6.6, Plan(T("strike", one), family).Will, 6);
        var other = TestData.Content.Will.Intents.Keys.First(i => i != one && i != two);
        Assert.Equal(15.8, Plan(T("strike", one, other), family).Will, 6);   // every intent has to be favored
        Assert.Equal(15.8, Plan(T("strike", one, two), "foci").Will, 6);
    }

    [Fact]
    public void NothingTakesMoreThanHalfOffAPrice() => Assert.Equal(3, Plan(T("strike", "sever"), "blades", 0).Will, 6);

    [Fact]
    public void TheFormDecidesHowThePowerArrives()
    {
        var flurry = Plan(T("flurry", "crush")); Assert.Equal((3, 8.0), (flurry.Hits, Math.Round(flurry.PerHit * 3, 6)));
        var sweep = Plan(T("sweep", "crush")); Assert.True(sweep.Everyone); Assert.Equal((4.8, 180.0), (Math.Round(sweep.Power, 6), sweep.Degrees));
        var lunge = Plan(T("lunge", "swift")); Assert.Equal((6.0, 5.0), (lunge.Power, lunge.Meters)); Assert.Equal(11.6, lunge.Will, 6);
        var counter = Plan(T("counter", "crush")); Assert.Equal((10.0, 0.6), (counter.Power, counter.WithinSeconds));
        var wave = Plan(T("projection", "crush")); Assert.True(wave.Everyone); Assert.Equal((4.8, 10.0), (Math.Round(wave.Power, 6), wave.Meters));
        var fortress = Plan(T("stance", "ward", "steel")); Assert.Equal((0.0, 15.0, 0.0), (fortress.Will, fortress.WillPerSecond, fortress.Power)); Assert.Equal(0.5, fortress.Wards);
    }

    [Fact]
    public void ATechniqueCarriesEveryEffectOfItsIntents()
    {
        var p = Plan(T("strike", "sever", "pierce", "crush")); Assert.True(p.CutsSpells && p.Staggers && p.BreaksGuard); Assert.Equal((0.5, 1.0), (p.IgnoresArmor, p.Reach));
        Assert.Equal((5.5, 16.5), (p.Bleeds, p.PerHit)); Assert.Equal(22, p.Power);   // what bleeds isn't dealt twice
        var q = Plan(T("strike", "swift", "steel")); Assert.Equal((0.3, 2.0, 0.0), (q.Sooner, q.SteadySeconds, q.Bleeds));
        Assert.Equal(0, Plan(T("strike", "ward")).Wards);   // it guards only in a counter or a stance
        Assert.Equal(0.5, Plan(T("counter", "ward")).Wards);
    }

    [Fact]
    public void EveryCombinationWorksFromItsRank()
    {
        var w = TestData.Content.Will; string[] all = [.. w.Intents.Keys]; var three = 0;
        for (var i = 0; i < all.Length; i++) for (var j = i + 1; j < all.Length; j++) for (var k = j + 1; k < all.Length; k++) { three++; Assert.Equal(4, w.RankFor(T("strike", all[i], all[j], all[k]))); }
        Assert.Equal(20, three); Assert.Equal((1, 2, 3), (w.RankFor(T("strike", "crush")), w.RankFor(T("strike", "crush", "steel")), w.RankFor(T("projection", "crush"))));
        Assert.False(w.Fits(T("strike"))); Assert.False(w.Fits(T("strike", "crush", "crush"))); Assert.False(w.Fits(T("kick", "crush"))); Assert.False(w.Fits(T("strike", "fire"))); Assert.False(w.Fits(T("strike", "crush", "steel", "ward", "swift")));
        var (_, arts) = Start(1); Assert.Equal(WillUse.Ready, arts.CanUse(Plan(T("strike", "crush")), 100, 0)); Assert.Equal(WillUse.Rank, arts.CanUse(Plan(T("strike", "crush", "steel")), 100, 0)); Assert.Equal(WillUse.Will, arts.CanUse(Plan(T("strike", "crush")), 11, 0));
        Assert.Equal(WillUse.Ready, arts.CanUse(Plan(T("strike", "crush", "steel")), 100, 0, built: false));   // a catalog skill asks for nothing here
    }

    [Fact]
    public void AfterFiveUsesATechniqueIsKept()
    {
        var (_, arts) = Start(4); var t = T("strike", "sever", "crush", "steel"); Assert.False(arts.Knows(t)); Assert.True(arts.Knows(T("strike", "sever", "crush")));
        Assert.Equal([false, false, false, false, true, false], Enumerable.Range(0, 6).Select(_ => arts.Landed(T("strike", "steel", "sever", "crush")))); Assert.True(arts.Knows(t));
    }

    [Fact]
    public void TodaysSkillsAreTechniquesAndKeepTheirPrice()
    {
        var c = TestData.Content; Assert.Equal(6, c.Will.Skills.Count);
        foreach (var (id, t) in c.Will.Skills) { Assert.Equal(1, c.Will.RankFor(t)); Assert.Equal(Formulas.WillCost(c.Config.Spec.Will, c.Skills[id].Power ?? 0), Plan(t, "foci", c.Skills[id].Power ?? 0).Will, 6); }
    }

    // ---- the warrior's stats ---------------------------------------------------------------------------

    [Fact]
    public void ProficiencyGrowsWithTheWeaponInHand()
    {
        var (_, arts) = Start(1); Assert.Equal(1, arts.PowerOf("blades"));
        arts.Learn("blades", 500); Assert.Equal((50.0, 1.05), (arts.Proficiency("blades"), Math.Round(arts.PowerOf("blades"), 6))); Assert.Equal(1, arts.PowerOf("heavy"));
        arts.Learn("blades", 9999); Assert.Equal(1.1, arts.PowerOf("blades"), 6);
    }

    [Fact]
    public void RacesTurnToWillInTheirOwnWay()
    {
        Assert.Equal(1.25, Start(1, race: "wolf").Arts.Drive); Assert.Equal(0.75, Start(1, race: "wyrmling").Arts.Drive); Assert.Equal(1, Start(1).Arts.Drive);
        Assert.Equal(10, Start(1, race: "goblin").Arts.WillForKill); Assert.Equal(0, Start(1).Arts.WillForKill);
        Assert.Equal((0.0, 0.0, 20.0), (Start(1, race: "goblin").Arts.LostToFear(0.2), Start(1, race: "clockwork").Arts.LostToFear(0.2), Start(1).Arts.LostToFear(0.2)));
        Assert.False(Start(1, race: "skeleton").Arts.Fades); Assert.True(Start(1).Arts.Fades); Assert.Equal((0.5, 0.0), (Start(1, race: "revenant").Arts.StartsWith, Start(1, race: "skeleton").Arts.StartsWith));
        Assert.Equal((3, 5), (Start(5, race: "wolf").Arts.Discipline(0), Start(5).Arts.Discipline(0)));
        var wisp = Start(5, race: "wisp").Arts; Assert.Equal(WillUse.NoBody, wisp.CanUse(Plan(T("strike", "crush")), 100, 0)); Assert.Equal(WillUse.NoBody, wisp.CanSurge(false, 100, 100, 0).Use); Assert.Equal(WillUse.NoBody, wisp.CanImbue(100)); Assert.True(wisp.Presses(0.9));
    }

    [Fact]
    public void WhatElseBuildsWill()
    {
        var (l, arts) = Start(1); l.LifeLevel = 10;
        Assert.Equal((0.0, 1.0, 1.0), (arts.WillFrom([("common", 14)]), arts.WillFrom([("common", 15)]), arts.WillFrom([("common", 1), ("elite", 1)]))); Assert.Equal(5, arts.WillForGuardingAnAlly);
        Gear Suit(string kind) => new() { Kind = kind, Material = l.Content.Materials.Values.First(m => l.Content.Gear[kind].MadeOf.Contains(m.Kind)).Id };
        l.Belongings = new Belongings { Suit = Suit("jerkin") }; Assert.Equal((2.0, 0.0), (arts.WillFromArmor(T("strike", "swift")), arts.WillFromArmor(T("strike", "steel"))));
        l.Belongings.Suit = Suit("plate"); Assert.Equal((0.0, 2.0, 2.0), (arts.WillFromArmor(T("strike", "swift")), arts.WillFromArmor(T("strike", "steel")), arts.WillFromArmor(T("counter", "ward", "steel"))));
        l.Belongings.Suit = Suit("mail"); Assert.Equal(0, arts.WillFromArmor(T("strike", "steel")));
    }

    // ---- Surge -------------------------------------------------------------------------------------------

    [Fact]
    public void ASurgeSpendsAFullMeter()
    {
        Assert.Equal(WillUse.Rank, Start(2).Arts.CanSurge(false, 100, 100, 0).Use);
        var (_, arts) = Start(3); Assert.Equal(WillUse.Will, arts.CanSurge(false, 99, 100, 0).Use); Assert.Equal(WillUse.Rank, arts.CanSurge(true, 100, 100, 0).Use); Assert.Equal((1.0, 3), (arts.Damage(0), arts.Discipline(0)));
        Assert.Equal(100, arts.Surge(false, 100, 100, 0)); Assert.Equal((1.25, 1.15, 4), (arts.Damage(5.9), arts.Speed(5.9), arts.Discipline(5.9)));
        var p = Plan(T("strike", "crush")); Assert.Equal(WillUse.Ready, arts.CanUse(p, 0, 5.9)); Assert.Equal((0.0, 11.6), (arts.PriceOf(p, 5.9), Math.Round(arts.PriceOf(p, 6), 6)));
        Assert.False(arts.Surging(6)); Assert.Equal(WillUse.Wait, arts.CanSurge(false, 100, 100, 15.9).Use); Assert.Equal(WillUse.Ready, arts.CanSurge(false, 100, 100, 16).Use);
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    public void HalfSurgesFollowEachOther(int rank, int most)
    {
        var (_, arts) = Start(rank); var now = 0.0;
        for (var i = 0; i < most; i++, now += 1) { Assert.Equal(WillUse.Will, arts.CanSurge(true, 49, 100, now).Use); Assert.Equal(50, arts.Surge(true, 50, 100, now)); }
        Assert.Equal(0, arts.Surge(true, 100, 100, now)); Assert.True(arts.Surging(3 * most - 0.1)); Assert.False(arts.Surging(3 * most));
        Assert.Equal(0, arts.Surge(true, 100, 100, 3 * most + 9.9)); Assert.Equal(50, arts.Surge(true, 100, 100, 3 * most + 10));
    }

    // ---- imbuing, cutting, pressure ------------------------------------------------------------------------

    [Fact]
    public void ADisciplinedCutEndsASpell()
    {
        Assert.Equal(0, Start(1).Arts.Imbue(100, 0)); var (l, arts) = Start(3); var cut = Plan(T("strike", "sever"));
        Assert.False(arts.CutsSpell(cut, 2, 1, 0)); Assert.Equal(0, arts.Imbue(9, 0)); Assert.Equal(10, arts.Imbue(50, 0));
        Assert.True(arts.Imbued(9.9)); Assert.False(arts.Imbued(10)); Assert.True(arts.CutsSpell(cut, 3, 1, 5)); Assert.False(arts.CutsSpell(cut, 4, 1, 5)); Assert.False(arts.CutsSpell(Plan(T("strike", "crush")), 1, 1, 5));
        var wave = Plan(T("projection", "sever")); Assert.False(arts.CutsSpell(wave, 1, 1, 5));
        var five = Start(5).Arts; Assert.True(five.Imbued(0)); Assert.True(five.CutsSpell(wave, 5, 15, 0)); Assert.False(five.CutsSpell(wave, 5, 15.1, 0));
        Assert.Equal(4, WillArts.NeedsFor(new Weave { Core = [new() { Aspect = "fire", Count = 1, Energy = 4 }, new() { Aspect = "dark", Count = 3, Energy = 2 }], Shape = "bolt" }));
        foreach (var creature in l.Content.Creatures.Values) Assert.InRange(arts.NeedsFor(creature), 2, 5);
    }

    [Fact]
    public void PressureIsFeltOnceInAFight()
    {
        var (l, arts) = Start(3); l.LifeLevel = 10; Assert.False(arts.Presses(0.75)); Assert.True(arts.Presses(0.76)); Assert.False(arts.Presses(1)); arts.BeginFight(); Assert.True(arts.Presses(1));
        Assert.Equal((Pressed.Hesitates, Pressed.Flees), (arts.On("common", 10, 1, 5, true), arts.On("lesser", 1, 0.29, 5, true)));
        Assert.Equal((Pressed.Nothing, Pressed.Nothing, Pressed.Nothing), (arts.On("elite", 1, 0.1, 1, true), arts.On("common", 11, 0.1, 1, true), arts.On("common", 1, 0.1, 5.1, true))); Assert.Equal(Pressed.Nothing, arts.On("common", 1, 0.1, 1, false));
        Assert.Equal((5.0, 15.0), (arts.PressureMeters, Start(4).Arts.PressureMeters));
        Assert.False(arts.Fearless(1)); var four = Start(4).Arts; Assert.True(four.Fearless(0.51)); Assert.False(four.Fearless(0.5));
    }

    [Fact]
    public void TheHigherWillWinsAClash()
    {
        var a = Start(3).Arts; var b = Start(3).Arts;
        Assert.Null(a.Clash(b, 90, 100, 85, 100, 3)); Assert.Null(a.Clash(b, 90, 100, 70, 100, 3)); Assert.Null(a.Clash(b, 95, 100, 80, 100, 6));
        Assert.True(a.Clash(b, 90, 100, 80, 100, 3)); Assert.Null(b.Clash(a, 100, 100, 80, 100, 3)); a.BeginFight(); b.BeginFight(); Assert.False(a.Clash(b, 80, 100, 90, 100, 3));
    }

    [Fact]
    public void CuttingSpellsFollowsTheRulesForControl()
    {
        var (l, arts) = Start(5); var cut = Plan(T("strike", "sever")); var s = l.Content.Config.Spec.Status; var foe = new Ailing();
        Assert.False(arts.Cut(cut, 6, 1, foe, 0)); Assert.Equal(0, foe.Controls);   // a cut that fails costs the foe nothing
        Assert.Equal([true, true, true, false], Enumerable.Range(0, 4).Select(i => arts.Cut(cut, 3, 1, foe, i))); Assert.False(arts.Cut(cut, 3, 1, foe, 16.9)); Assert.True(arts.Cut(cut, 3, 1, foe, 17));
        Assert.Equal(1, foe.Begin(s, "stun", 18) / s.Effects["stun"].Seconds / s.ControlShares[1], 6);   // one timer for both
        Assert.True(arts.Cut(cut, 3, 1, new Ailing(), 3));
    }

    // ---- both magic and Will ---------------------------------------------------------------------------------

    [Fact]
    public void TheSoulPullsTwoWaysUntilBothAreFarEnough()
    {
        bool Divided(int will, int magic, string race = "elf") => Start(will, magic, race).Arts.Divided;
        Assert.False(Divided(1, 5)); Assert.False(Divided(5, 1)); Assert.True(Divided(2, 2)); Assert.True(Divided(5, 2)); Assert.True(Divided(2, 5)); Assert.False(Divided(3, 3)); Assert.False(Divided(2, 2, "human"));
        var (l, arts) = Start(2, 2, "elf"); var bolt = l.Content.Skills["ember_bolt"].Weave!; Assert.Equal(0.8, arts.Drive, 6);
        Assert.Equal((1.0, 0.9, 1.0), (arts.StabilityOf(bolt, 0.5), Math.Round(arts.StabilityOf(bolt, 0.6), 6), arts.StabilityOf(bolt, 0.6, carried: true)));
    }

    [Fact]
    public void ATechniqueCanCarryASpell()
    {
        var strike = Plan(T("strike", "sever")); Assert.Null(Start(3, 3).Arts.Carry(strike, "ember_bolt", 0));
        var (l, blade) = Start(3, 3, "human", "spellblade"); var bolt = l.Content.Skills["ember_bolt"].Weave!; var both = blade.Carry(strike, "ember_bolt", 0)!;
        Assert.Equal((8 + bolt.Power, strike.Will, bolt.Cost, "fire"), (both.Power, both.Will, both.Motes, both.Mark));
        Assert.Null(blade.Carry(strike, "tide_bolt", 0)); Assert.Null(blade.Carry(Plan(T("stance", "ward")), "ember_bolt", 0));
        Assert.Equal(36, blade.Carry(strike with { Power = 35 }, "ember_bolt", 0)!.Power);
    }

    [Fact]
    public void InUnisonTheTwoAmplifyEachOther()
    {
        var (l, arts) = Start(5, 5, "human", "unison"); var strike = Plan(T("strike", "sever")); Assert.Equal((8 + l.Content.Skills["ember_bolt"].Weave!.Power) * 1.5, arts.Carry(strike, "ember_bolt", 0)!.Power, 6);
        Assert.Equal(36, arts.Carry(strike with { Power = 40 }, "ember_bolt", 0)!.Power); Assert.Equal((1.0, 0.5, 0.0), (arts.SurgeFillsCore(false), arts.SurgeFillsCore(true), Start(5, 5).Arts.SurgeFillsCore(false)));
        var three = new Weave { Core = [new() { Aspect = "fire", Count = 2, Energy = 3 }, new() { Aspect = "wind", Count = 2, Energy = 3 }, new() { Aspect = "earth", Count = 2, Energy = 3 }], Shape = "bolt" };
        l.Content.Skills["three"] = new SkillDef { Id = "three", Tier = "mythic", Category = "active", System = "magic", Power = three.Power, Weave = three }; l.Skills["three"] = new SkillState { Id = "three" }; var big = strike with { Power = 40 };
        Assert.Equal(36, arts.Carry(big, "three", 0)!.Power); arts.Surge(false, 100, 100, 0); Assert.Equal(54, arts.Carry(big, "three", 1)!.Power); Assert.Equal(36, arts.Carry(big, "ember_bolt", 1)!.Power);
        arts.Surge(true, 100, 100, 20); Assert.Equal(36, arts.Carry(big, "three", 21)!.Power);   // half a meter is no full Surge
        var hot = new Weave { Core = [new() { Aspect = "fire", Count = 3, Energy = 4 }], Shape = "bolt" }; var plain = l.Content.Magic.StabilityOf(hot);
        Assert.True(plain < 1); Assert.Equal(plain, arts.StabilityOf(hot, 0.5), 6); Assert.Equal(plain + 0.18, arts.StabilityOf(hot, 0.6), 6);
        Assert.Equal(plain + 0.12, arts.StabilityOf(hot, 0.5, steady: 2), 6); Assert.Equal(plain + 0.18, arts.StabilityOf(hot, 0.6, steady: 2), 6); Assert.Equal(plain + 0.18, arts.StabilityOf(hot, 0.6, steady: int.MaxValue), 6);   // it doesn't add to a skill's Control
        var hotter = new Weave { Core = [new() { Aspect = "fire", Count = 3, Energy = 5 }], Shape = "bolt" }; Assert.Equal(l.Content.Magic.StabilityOf(hotter), arts.StabilityOf(hotter, 0.6), 6);
    }
}
