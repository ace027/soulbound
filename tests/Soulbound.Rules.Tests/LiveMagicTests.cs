using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Spells in a played fight: how the first ones are learned, what they cost and what they do.</summary>
public class LiveMagicTests
{
    private static readonly string[] Bolts = ["ember_bolt", "tide_bolt", "radiant_bolt", "stone_bolt", "gale_bolt", "magma_bolt", "frost_bolt", "mire_bolt", "storm_bolt", "thorn_bolt", "dawn_bolt", "doubt_bolt", "umbra_bolt", "necrotic_bolt", "poison_bolt"];
    private static ContentSet Content => TestData.Content;
    private static LiveCombatAssumed Live => TestData.Config.Assumed.LiveCombat;
    private static LiveCombat Start(params string[] skills) => Start(3, skills);
    private static LiveCombat Start(int seed, params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed));
    }
    private static Foe Foe(string id = "dire_boar", double toughness = 100)
    {
        var foe = Combat.MakeFoe(Content, Content.Creatures[id], 1);
        return new Foe { Def = foe.Def, Level = 1, Lf = foe.Lf, Hp = foe.Hp * toughness, MaxHp = foe.MaxHp * toughness, Armor = foe.Armor, Manifestation = foe.Manifestation };
    }
    private static Bolt Cast(LiveCombat f, string id)
    {
        Assert.Equal(SkillUse.Started, f.StartSkill(id, [])); Bolt? bolt = null;
        for (var i = 0; i < 400 && bolt is null; i++) { f.Advance(0.01); bolt = f.Release(); }
        Assert.NotNull(bolt); return bolt;
    }
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds; t += 0.05) f.Advance(0.05); }

    [Fact]
    public void AWeavesPriceAndPowerFollowTheSpecsExamples()
    {
        Weave W(string shape, params (string, int, int)[] core) => new() { Shape = shape, Core = [.. core.Select(c => new WeavePart { Aspect = c.Item1, Count = c.Item2, Energy = c.Item3 })] };
        var touch = Content.Skills["ember_touch"].Weave!; Assert.Equal((4, 6, true), (touch.Cost, touch.Power, touch.Stable));
        var lance = W("lance", ("fire", 4, 3)); Assert.Equal((6, 12, true), (lance.Cost, lance.Power, lance.Stable));
        var witchfire = W("field", ("fire", 3, 4), ("dark", 2, 4)); Assert.Equal((7, 20, false), (witchfire.Cost, witchfire.Power, witchfire.Stable));
        Assert.False(W("bolt", ("fire", 2, 2), ("water", 2, 2)).Stable);   // opposites
        Assert.False(W("bolt", ("light", 3, 2)).Stable);                   // three motes that each want three bonds
    }

    [Fact]
    public void EveryBoltIsStableCostsFiveOrSixMotesAndStaysInsideTheBasicBudget()
    {
        Assert.Equal(Bolts, Start().Weavable.Select(s => s.Id));   // Mend is built, but not offered yet
        foreach (var s in Start().Weavable) { Assert.True(s.Weave!.Stable, s.Id); Assert.InRange(s.Weave.Cost, 5, 6); Assert.InRange(s.Weave.Power, 6, TestData.Spec.PowerBudgets.ForTier("basic")); }
        Assert.Empty(ContentValidator.Validate(Content));
    }

    [Fact]
    public void TheSimulatorNeverMeetsTheBolts() => Assert.DoesNotContain(Content.SimulatedSkills, s => Bolts.Contains(s.Id));

    [Fact]
    public void FiveFinishedCastsMakeASpellYours()
    {
        var f = Start(); IReadOnlyList<string>? learned = null; f.Learned += ids => learned = ids;
        Assert.Equal(SkillUse.NotKnown, f.StartSkill("ember_bolt", [])); Assert.Empty(f.SkillBar);
        Assert.True(f.Weave("ember_bolt")); Assert.Equal(["ember_bolt"], f.SkillBar);
        for (var i = 1; i <= 5; i++) { Assert.Null(learned); Cast(f, "ember_bolt"); Assert.Equal(i, f.CastsOf("ember_bolt")); Wait(f, 5); }
        Assert.Equal(["ember_bolt"], learned!); Assert.Null(f.Learning); Assert.Equal(["ember_bolt"], f.SkillBar); Assert.Contains("ember_bolt", f.Life.EarnedThisLife);
        Assert.False(f.Weave("ember_bolt"));
        f.StartSkill("ember_bolt", []); f.Advance(Live.CastSeconds); Assert.NotNull(f.Release());   // and it is quick from now on
    }

    [Fact]
    public void OnlyWeavableSpellsCanBeTakenUpAndOnlyInPeace()
    {
        var f = Start(); Assert.False(f.Weave("ember_touch")); Assert.False(f.Weave("power_strike")); Assert.False(f.Weave("nonsense"));
        f.Engage(Foe()); Assert.False(f.Weave("tide_bolt"));
    }

    [Fact]
    public void AnotherSpellCanBeTakenUpAndTheCastsAreKept()
    {
        var f = Start(); f.Weave("ember_bolt"); Cast(f, "ember_bolt"); Wait(f, 5); f.Weave("tide_bolt"); Assert.Equal(["tide_bolt"], f.SkillBar);
        Assert.Equal(SkillUse.NotKnown, f.StartSkill("ember_bolt", [])); f.Weave("ember_bolt"); Assert.Equal(1, f.CastsOf("ember_bolt"));
    }

    [Fact]
    public void ABlowOrADodgeBreaksTheCastWhichThenCostsAndCountsNothing()
    {
        foreach (var dodge in new[] { true, false })
        {
            var f = Start(); f.Weave("ember_bolt"); var boar = Foe(); f.StartSkill("ember_bolt", []); f.Advance(1); Assert.True(f.Casting); Assert.InRange(f.CastShare, 0.6, 0.7);
            if (dodge) Assert.True(f.StartDodge()); else { boar.NextAttack = 0; f.Engage(boar); f.Advance(0.01); boar.NextAttack = 0; Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(boar, true)!.Value.Outcome); }
            Assert.False(f.Casting); f.Advance(1); Assert.Null(f.Release()); Assert.Equal(0, f.CastsOf("ember_bolt")); Assert.Equal(f.MaxMotes, f.Life.Motes, 6);
        }
    }

    [Fact]
    public void AMissedBlowDoesNotBreakACast()
    {
        var f = Start("ember_bolt"); var boar = Foe(); f.Engage(boar); f.Advance(2); f.StartSkill("ember_bolt", []); f.FoeStrikes(boar, false); Assert.True(f.Casting);
    }

    [Fact]
    public void NothingElseCanBeStartedOnceTheSpellHasLeftTheHand()
    {
        var f = Start("ember_bolt"); Cast(f, "ember_bolt"); Assert.Null(f.StartSwing()); Assert.False(f.StartDodge()); f.RaiseGuard(); Assert.False(f.Guarding);
        f.Advance(0.7); Assert.NotNull(f.StartSwing());
    }

    [Fact]
    public void MotesArePaidAtTheEndAndFlowBackWithTheRegionsAether()
    {
        foreach (var (id, density) in new[] { ("ember_bolt", 1.0), ("tide_bolt", 1.0), ("radiant_bolt", 1.5) })
        {
            var f = Start(id); Assert.Equal(1.5, f.Flow); var full = f.MaxMotes; Assert.Equal(30, full);
            Cast(f, id); Assert.Equal(full - 5, f.Life.Motes, 6); Assert.Equal(1.5 * density, f.Flow); f.Advance(1); Assert.Equal(full - 5 + 1.5 * density, f.Life.Motes, 6);
            Wait(f, 10); Assert.Equal(full, f.Life.Motes);
        }
    }

    [Fact]
    public void WithoutMotesASpellDoesNotStart()
    {
        var f = Start("ember_bolt"); f.Life.Motes = 4.9; Assert.Equal(SkillUse.NotEnoughMotes, f.StartSkill("ember_bolt", [])); Assert.False(f.Casting);
        f.Advance(0.1); Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", []));
    }

    [Theory]
    [InlineData("ember_bolt", 8)]
    [InlineData("tide_bolt", 6)]
    [InlineData("radiant_bolt", 8)]
    public void ABoltDealsItsWeavesPowerOnce(string id, double power)
    {
        double total = 0; const int casts = 300;
        for (var i = 0; i < casts; i++)
        {
            var f = Start(i, id); var boar = Foe(); f.Engage(boar); f.Harmed += (_, _, d) => total += d;
            var bolt = Cast(f, id); total += f.BoltLands(bolt, boar); Assert.Equal(0, f.BoltLands(bolt, boar)); Assert.Equal(id == "ember_bolt", f.Burning(boar)); Wait(f, 5); Assert.False(f.Burning(boar));
        }
        Assert.InRange(total / casts / Formulas.Damage(TestData.Spec.Combat, power, 1, Formulas.Mitigation(TestData.Spec.Combat, 10, 1)), 0.98, 1.02);
    }

    [Fact]
    public void ASecondEmberBoltRenewsTheBurnWithoutAddingUp()
    {
        var f = Start("ember_bolt"); var boar = Foe(); var ticks = 0; f.Harmed += (_, _, _) => ticks++;
        f.BoltLands(Cast(f, "ember_bolt"), boar); Wait(f, 0.8); f.BoltLands(Cast(f, "ember_bolt"), boar); Wait(f, 6); Assert.InRange(ticks, 4, 5);
    }

    [Fact]
    public void BurningCanFinishAFoeAndEndTheFight()
    {
        var f = Start("ember_bolt"); var boar = Foe(toughness: 1); f.BoltLands(Cast(f, "ember_bolt"), boar); boar.Hp = 0.5; EncounterSummary? end = null;
        for (var i = 0; i < 40 && end is null; i++) end = f.Advance(0.05);
        Assert.False(boar.Alive); Assert.Equal(1, end!.Kills); Assert.False(f.Burning(boar));
    }

    [Fact]
    public void ASpellPassesNoPartOfItselfThroughASpirit()
    {
        double Hit(double present) { var f = Start("radiant_bolt"); var wisp = Foe("wisp_swarm"); wisp.Manifestation = present; return f.BoltLands(Cast(f, "radiant_bolt"), wisp); }
        Assert.Equal(Hit(100), Hit(30), 9);
    }

    [Fact]
    public void KillsBySpellFeedMagicAndTheSpellsAspectEvenWhileLearning()
    {
        foreach (var known in new[] { true, false })
        {
            var f = known ? Start("ember_bolt") : Start(); if (!known) f.Weave("ember_bolt"); var boar = Foe(toughness: 0.01); f.BoltLands(Cast(f, "ember_bolt"), boar); f.Advance(0.01);
            Assert.True(f.Life.Current.GetValueOrDefault("fire") > 0); Assert.True(f.Life.Current.GetValueOrDefault("magic") > 0); Assert.Equal(0, f.Life.Current.GetValueOrDefault("melee"));
            if (known) Assert.True(f.Life.Skills["ember_bolt"].Points > 0);
        }
    }

    [Theory]
    [InlineData("ember_touch", 4, 4.5)]
    [InlineData("frost_grip", 6, 6)]
    [InlineData("static_palm", 6, 6)]
    public void ATouchIsOneBlowOfItsPowerPaidInMotes(string id, double cost, double atOnce)
    {
        var f = Start(id); var boar = Foe(); f.Engage(boar); f.Advance(1); Assert.Equal([id], f.SkillBar); Assert.Equal(SkillUse.NoTarget, f.StartSkill(id, []));
        Assert.Equal(SkillUse.Started, f.StartSkill(id, [boar])); Assert.Equal(f.MaxMotes - cost, f.Life.Motes, 6); var next = boar.NextAttack;
        Assert.InRange(f.TechniqueLands(boar) / Formulas.Damage(TestData.Spec.Combat, atOnce, 1, Formulas.Mitigation(TestData.Spec.Combat, 10, 1)), 0.84, 1.16); Assert.Equal(next, boar.NextAttack);
    }

    [Fact]
    public void LightFlareHasAPlaceOnTheBar() => Assert.Equal(["light_flare"], Start("light_flare").SkillBar);

    [Fact]
    public void TheBarHasEightPlacesAndKeepsTheLastForTheSpellBeingLearned()
    {
        var f = Start("power_strike", "battle_cry", "ember_touch", "frost_grip", "static_palm", "tide_bolt", "radiant_bolt"); Assert.Equal(7, f.SkillBar.Count);
        f.Weave("ember_bolt"); Assert.Equal(LiveCombat.SkillSlots, f.SkillBar.Count); Assert.Equal("ember_bolt", f.SkillBar[^1]);
    }

    [Fact]
    public void AHalfLearnedSpellSurvivesASaveAndOlderSavesStillLoad()
    {
        var f = Start(); f.Weave("tide_bolt"); Cast(f, "tide_bolt"); Cast2(f); var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); var saved = room.ToArray();
        LiveCombat Load(byte[] b) => new(Content, SavedLife.Read(Content, new BinaryReader(new MemoryStream(b))), Content.Regions["sunfields"], new Random(3));
        var again = Load(saved); Assert.Equal("tide_bolt", again.Learning); Assert.Equal(2, again.CastsOf("tide_bolt")); Assert.Equal(f.Life.Motes, again.Life.Motes);
        for (var i = 0; i < 3; i++) { Cast(again, "tide_bolt"); Wait(again, 4); } Assert.True(again.Life.Skills.ContainsKey("tide_bolt")); Assert.Null(again.Learning);
        var older = saved[..^(1 + "tide_bolt".Length)]; older[0] = 3; Assert.Null(Load(older).Learning);
        static void Cast2(LiveCombat f) { Wait(f, 2); Cast(f, "tide_bolt"); }
    }

    [Fact]
    public void EveryUsableSpellSaysWhatItDoesHere()
    {
        foreach (var s in Content.Skills.Values.Where(s => s is { System: "magic", Tier: "basic", Category: "active" })) Assert.True(Content.Strings.ContainsKey($"skill.{s.Id}.now"), s.Id);
        foreach (var aspect in Rules.Weave.Valence.Keys) Assert.True(Content.Strings.ContainsKey($"aspect.{aspect}.name"), aspect);
    }
}
