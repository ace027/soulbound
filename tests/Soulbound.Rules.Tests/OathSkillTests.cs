using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>What the six skills do that only an oath opens (#482 to #487).</summary>
public class OathSkillTests
{
    private static readonly ContentSet C = ContentSet.Load(TestData.DataDir);
    private const double Nobody = double.PositiveInfinity;
    private static readonly string[] Six = ["empty_hand", "spellbreaker", "pure_weaver", "lone_wolf", "guardians_vow", "purity"];

    private static (LifeState Life, GeneralPowers Now) With(params string[] skills)
    {
        var l = LifeEngine.Create(C, C.Races["human"], 0); foreach (var id in skills) l.Skills[id] = new SkillState { Id = id, LastUsedMinute = 0 };
        var growth = new GrowthRecord(); return (l, new GeneralPowers(l, growth, new RacePowers(l, new RaceRecord())));
    }

    [Fact]
    public void OnlyTheirOathsOpenThem()
    {
        Assert.Equal(Six, C.GeneralSkills.Skills.Where(s => s.Oath is not null).Select(s => s.Id)); Assert.All(Six, id => { var s = C.GeneralSkills.ById[id]; Assert.True(OathSkills.Opens(C, s)); Assert.False(C.Growth.ById.ContainsKey(id)); Assert.True(!C.Skills.TryGetValue(id, out var played) || played.Unlock is null && !Awakening.IsDrawn(C, played)); });
        // No world draws one, and no other skill grows into one.
        for (var seed = 0UL; seed < 20; seed++) Assert.Empty(Awakening.Draw(C, C.Lands.Facts(seed)).Intersect(Six)); Assert.DoesNotContain(C.Growth.Evolutions.Select(e => e.To).Concat(C.Growth.Fusions.Select(f => f.To)), Six.Contains);
        void Wrong(Action<ContentSet> does, string says) { var c = ContentSet.Load(TestData.DataDir); does(c); Assert.Contains(ContentValidator.Validate(c), e => e.StartsWith("general skill ", StringComparison.Ordinal) && e.Contains(says)); }
        Wrong(c => c.GeneralSkills.ById["purity"].Oath = "null_oath", "no oath opens it"); Wrong(c => c.GeneralSkills.ById["lone_wolf"].Number = 482, "no oath opens it"); Wrong(c => c.GeneralSkills.ById["purity"].Deed = "x", "one way to be earned");
        Wrong(c => c.GeneralSkills.ById["lone_wolf"].Alone!.Drive = 0.31, "Drive"); Wrong(c => c.GeneralSkills.ById["lone_wolf"].Alone!.Deals = 0.31, "above the most of its tier"); Wrong(c => c.GeneralSkills.ById["spellbreaker"].Technique!.Intents = ["swift"], "without an intent that cuts");
    }

    // ---- Empty Hand ----

    [Fact]
    public void BareHandsFavorEveryIntent()
    {
        var spec = C.Config.Spec.Will; var hand = With("empty_hand").Now; Assert.True(hand.FavorsAll("unarmed")); Assert.False(hand.FavorsAll("blades")); Assert.False(With().Now.FavorsAll("unarmed"));
        double Will(string family, params string[] intents) => C.Will.Plan(spec, new() { Form = "strike", Intents = intents }, family, favorsAll: hand.FavorsAll(family)).Will; double Plain(params string[] intents) => C.Will.Plan(spec, new() { Form = "strike", Intents = intents }, "").Will;
        foreach (var intent in C.Will.Intents.Keys) Assert.Equal(Plain(intent) - 5, Will("unarmed", intent), 9);
        Assert.Equal(Plain("sever", "ward") - 5, Will("unarmed", "sever", "ward"), 9); Assert.Equal(Plain("ward"), Will("blades", "ward"), 9);   // once for a technique, as with a weapon, and never with one
        // The catalog's own techniques too. What a weapon favors already isn't taken off twice.
        var both = With("empty_hand", "assassinate", "earthshaker").Now; var without = With("assassinate", "earthshaker").Now; Assert.Equal(without.Technique("assassinate", "unarmed")!.Will - 5, both.Technique("assassinate", "unarmed")!.Will); Assert.Equal(without.Technique("earthshaker", "unarmed")!.Will, both.Technique("earthshaker", "unarmed")!.Will); Assert.Equal(without.Technique("assassinate", "polearms")!.Will, both.Technique("assassinate", "polearms")!.Will);
    }

    // ---- Spellbreaker ----

    [Fact]
    public void ASeverStrikeEndsAWeaveFromFarOff()
    {
        var now = With("spellbreaker").Now; var plan = now.Technique("spellbreaker", "polearms")!; Assert.Equal((20, 15, true), (plan.Will, plan.Meters, plan.CutsSpells)); Assert.Equal(12, C.GeneralSkills.ById["spellbreaker"].RestSeconds); Assert.Equal(15, now.Technique("spellbreaker", "blades")!.Will);   // blades favor Sever
        Assert.True(now.Unravels("spellbreaker", 15)); Assert.False(now.Unravels("spellbreaker", 15.1)); Assert.False(With().Now.Unravels("spellbreaker", 1)); Assert.False(With("assassinate").Now.Unravels("assassinate", 1));
        // It is control: the same foe can't be kept from casting for good.
        var foe = new Ailing(); var cut = 0; for (var i = 0; i < 10; i++) if (foe.Interrupt(C.Config.Spec.Status, i)) cut++; Assert.InRange(cut, 1, 4);
    }

    // ---- Pure Weaver ----

    [Theory]
    [InlineData(0.2, 0.9)]
    [InlineData(0.9, 0.9)]
    [InlineData(0.95, 0.95)]
    [InlineData(1, 1)]
    public void NoWeaveFallsBelowNinetyPercent(double was, double now) { Assert.Equal(now, With("pure_weaver").Now.Stability(was)); Assert.Equal(was, With().Now.Stability(was)); }

    [Fact]
    public void SpellsOfTheCatalogAreHeldToo()
    {
        foreach (var s in C.GeneralSkills.Skills.Where(s => s.Weave is not null)) { var plain = With(s.Id).Now.Spell(s.Id)!; var held = With(s.Id, "pure_weaver").Now.Spell(s.Id)!; Assert.Equal(Math.Max(0.9, plain.Stability), held.Stability); Assert.Equal((plain.Motes, plain.Each), (held.Motes, held.Each)); }
        Assert.Contains(C.GeneralSkills.Skills, s => s.Weave is not null && With(s.Id).Now.Spell(s.Id)!.Stability < 0.9);
    }

    // ---- Lone Wolf ----

    [Fact]
    public void AloneItHitsHarderAndItsWillBuildsFaster()
    {
        var now = With("lone_wolf").Now; double Deals(double ally) => now.Deals("forest_wolf", true, allyMeters: ally);
        Assert.Equal((1.2, 1.2, 1, 1), (Deals(Nobody), Deals(30.1), Deals(30), Deals(0))); Assert.Equal((1.3, 1.3, 1, 1), (now.Drive(Nobody), now.Drive(30.1), now.Drive(30), now.Drive(0)));
        // Whoever connects it has to say that nobody is near. Until then it does nothing.
        Assert.Equal(1, now.Deals("forest_wolf", true)); Assert.Equal((1, 1), (With().Now.Deals("forest_wolf", true, allyMeters: Nobody), With().Now.Drive(Nobody)));
        // It adds to other skills. An ally who comes near ends it at once, though the skills themselves are remembered between blows.
        var more = With("lone_wolf", "executioner").Now; Assert.Equal(1.4, more.Deals("forest_wolf", true, healthShare: 0.1, allyMeters: Nobody), 9); Assert.Equal(1.2, more.Deals("forest_wolf", true, healthShare: 0.1, allyMeters: 5), 9); Assert.Equal(1.4, more.Deals("forest_wolf", true, healthShare: 0.1, allyMeters: 31), 9);
    }

    // ---- Guardian's Vow ----

    [Fact]
    public void OnceAFightItTakesTheBlowThatWouldFellAnAlly()
    {
        var now = With("guardians_vow").Now; Assert.Null(now.StandsIn(100, 40, 5, true, false));   // it hasn't vowed
        Assert.True(now.Vows(false)); Assert.False(now.Vows(false)); Assert.True(now.Vows(false));   // it may think again
        Assert.Null(now.StandsIn(100, 40, 5, false, false)); Assert.Null(now.StandsIn(100, 40, 10.1, true, false)); Assert.Null(now.StandsIn(0, 40, 5, true, false)); Assert.True(now.Vowed);   // a blow that fells nobody, an ally too far off, or lying on the ground itself
        Assert.Equal(60, now.StandsIn(100, 40, 10, true, false)); Assert.False(now.Vowed); Assert.Null(now.StandsIn(60, 40, 5, true, true)); Assert.Null(now.Vows(true));   // it was this fight's death save, whatever was left
        now.FightEnds(); now.Vows(false); Assert.Equal(1, now.StandsIn(60, 4000, 5, true, false)); now.Vows(false); Assert.Equal(0.4, now.StandsIn(0.4, 4000, 5, true, false));
        now.Vows(false); now.FightEnds(); Assert.False(now.Vowed); Assert.Null(With().Now.Vows(false));
    }

    // ---- Purity ----

    private static Weave Fire(params (int Count, int Energy)[] motes) => new() { Shape = "bolt", Core = [.. motes.Select(m => new WeavePart { Aspect = "fire", Count = m.Count, Energy = m.Energy })] };
    private static string Told(Weave w) => string.Join(" ", w.Core.Select(p => $"{p.Count}x{p.Energy}"));

    [Fact]
    public void AWeaveOfOneAspectHasALevelForFree()
    {
        var pure = With("purity").Now; string Now(Weave w, string tier) => Told(pure.Woven(w, tier));
        Assert.Equal("5x3", Now(Fire((5, 2)), "unique")); Assert.Equal("4x3 1x2", Now(Fire((5, 2)), "advanced"));   // 14 is the most of an Advanced spell
        Assert.Equal("2x4 2x3", Now(Fire((4, 3)), "advanced")); Assert.Equal("4x2", Now(Fire((4, 2)), "basic")); Assert.Equal("3x5", Now(Fire((3, 5)), "unique"));   // it was at the limit, or as hot as anything gets
        var steam = Fire((3, 2)); steam.Core.Add(new() { Aspect = "water", Count = 1, Energy = 2 }); Assert.Same(steam, pure.Woven(steam, "unique")); var plain = Fire((5, 2)); Assert.Same(plain, With().Now.Woven(plain, "unique")); Assert.Equal("5x2", Told(plain));
    }

    [Fact]
    public void TheLevelCostsNeitherMotesNorStability()
    {
        foreach (var s in C.GeneralSkills.Skills.Where(s => s.Weave is not null))
        {
            var plain = With(s.Id).Now.Spell(s.Id)!; var pure = With(s.Id, "purity").Now.Spell(s.Id)!; Assert.Equal((plain.Motes, plain.Stability), (pure.Motes, pure.Stability)); Assert.InRange(pure.Hit.Total, plain.Hit.Total - 1e-9, Math.Max(plain.Hit.Total, C.Config.Spec.PowerBudgets.ForTier(s.Tier)) + 1e-9);
            if (s.Weave!.Core.Select(p => p.Aspect).Distinct().Count() > 1) Assert.Equal((plain.Each, plain.Gives, plain.Heals), (pure.Each, pure.Gives, pure.Heals));
        }
        var lance = With("searing_lance").Now.Spell("searing_lance")!; var hotter = With("searing_lance", "purity").Now.Spell("searing_lance")!; Assert.Equal((12, 14), (lance.Hit.Total, hotter.Hit.Total)); Assert.True(hotter.Each > lance.Each);
    }

    // ---- the checks ----

    [Fact]
    public void TheChecksKnowWhatTheyAre()
    {
        SkillTraits Of(string id) => Traits.Of(C, C.GeneralSkills.ById[id]); Assert.True(Of("guardians_vow").Is(Families.DeathSave)); Assert.True(Of("spellbreaker").Is(Families.Control)); Assert.Equal(12, Of("spellbreaker").Moves.Single().WaitSeconds);
        Assert.Equal([("damage", 0.2), ("will", 0.3)], Of("lone_wolf").Parts.Select(p => (p.Stat!, p.Amount))); var part = Of("purity").Parts.Single(); Assert.Equal(("damage", "single_aspect"), (part.Stat, part.Against)); Assert.Equal(0.25, part.Amount, 9);   // a quarter at most, or Ember Trail would gain 40%
    }
}
