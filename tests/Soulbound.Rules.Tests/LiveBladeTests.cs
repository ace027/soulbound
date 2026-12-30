using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Techniques that carry spells, and the deeds of Spellblade and Unison, in a fight.</summary>
public class LiveBladeTests
{
    private const string Strike = "tech:strike:sever", Sweep = "tech:sweep:crush", Flurry = "tech:flurry:sever", Wave = "tech:projection:sever";

    /// <summary>A life with rank 3 in both, unless it says otherwise.</summary>
    private static LiveCombat New(string race = "elf", int rank = 3, int seed = 1, params string[] skills)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        var points = Content.Config.Spec.Ranks.PointsForRank1To5[rank - 1]; life.Growth.UsedUp["tide_bolt"] = new((int)points, "ember_bolt"); life.Growth.UsedUp["parry"] = new((int)points, "power_strike");
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed)); life.Motes = f.MaxMotes; return f;
    }
    private static Foe Boar(int level = 1) { var made = Combat.MakeFoe(Content, Content.Creatures["dire_boar"], level); return new Foe { Def = made.Def, Level = made.Level, Lf = made.Lf, Armor = made.Armor, MaxHp = 1e6, Hp = 1e6 }; }
    private static double Land(LiveCombat f, string id, params Foe[] foes) { foreach (var foe in foes) f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill(id, foes)); f.Advance(0.3); var hurt = f.TechniqueLands(foes[0]); f.Advance(1.2); return hurt; }

    [Fact]
    public void ASpellIsSetOntoATechniqueInPeace()
    {
        var f = New("elf", 3, 1, Strike, "power_strike", "ember_bolt", "ember_touch", "light_flare", "mend", "tech:stance:ward"); Assert.False(f.Carry(Strike, "ember_bolt"));   // not without Spellblade
        f.Life.Skills["spellblade"] = new SkillState { Id = "spellblade" };
        Assert.True(f.Carry(Strike, "ember_bolt")); Assert.Equal("ember_bolt", f.CarriedBy(Strike)); Assert.True(f.Carry("power_strike", "ember_touch"));
        foreach (var no in new[] { "light_flare", "mend", "radiant_bolt", "power_strike" }) Assert.False(f.Carry(Strike, no), no);
        foreach (var no in new[] { "tech:stance:ward", "ember_bolt", "battle_cry" }) Assert.False(f.Carry(no, "ember_bolt"), no);
        Assert.True(f.Carry("power_strike", null)); Assert.Null(f.CarriedBy("power_strike")); f.Engage(Boar()); Assert.False(f.Carry(Strike, null));
        using var file = new MemoryStream(); using var w = new BinaryWriter(file); SavedLife.Write(f.Life, w); file.Position = 0; Assert.Equal(f.Life.Will.Carries, SavedLife.Read(Content, new BinaryReader(file)).Will.Carries);
    }

    [Fact]
    public void BothLandAndBothArePaid()
    {
        var f = New("elf", 3, 1, Strike, "ember_bolt", "spellblade"); f.Carry(Strike, "ember_bolt"); var foe = Boar(); List<string> over = []; f.CarriedOver += (_, id) => over.Add(id);
        f.Engage(foe); f.FillWill(); var (will, motes) = (f.Will, f.Life.Motes); Assert.Equal(SkillUse.Started, f.StartSkill(Strike, [foe])); Assert.Equal(motes, f.Life.Motes); var damage = f.TechniqueLands(foe);
        Assert.Equal(["ember_bolt"], over); Assert.Equal(motes - f.MoteCost("ember_bolt"), f.Life.Motes, 9); Assert.True(f.Will < will); Assert.Equal(1e6 - damage, foe.Hp, 3);
        Assert.Equal("fire", foe.Marks!.Now(f.Time)); Assert.True(foe.Ailing!.Running.ContainsKey("burn")); Assert.True(foe.Ailing.Running.ContainsKey("bleed"));
        Assert.Equal(1, f.Life.Skills[Strike].UsesSingle); Assert.Equal(1, f.Life.Skills["ember_bolt"].UsesSingle);
        var (blow, spell) = f.PowerCarried(Strike, "ember_bolt"); Assert.Equal((8, Content.Skills["ember_bolt"].Weave!.Power), (blow, spell));
    }

    [Fact]
    public void TogetherTheyEndAtTheBudget()
    {
        var f = New("elf", 4, 1, Strike, "radiant_bolt", "spellblade");
        var (blow, spell) = f.PowerCarried(Strike, "radiant_bolt"); Assert.Equal(16, blow + spell, 9);
        Assert.Equal(36, f.Arts.Together(40, null, 0)); f.Life.Skills["unison"] = new SkillState { Id = "unison" }; Assert.Equal(24, f.Arts.Together(16, null, 0)); Assert.Equal(36, f.Arts.Together(30, null, 0));
        (blow, spell) = f.PowerCarried(Strike, "radiant_bolt"); Assert.Equal(24, blow + spell, 9); Assert.Equal(blow, spell, 9);
    }

    [Fact]
    public void WithoutTheMotesTheTechniqueLandsAlone()
    {
        var f = New("elf", 3, 1, Strike, "ember_bolt", "spellblade"); f.Carry(Strike, "ember_bolt"); var foe = Boar(); f.Engage(foe); f.Life.Motes = 2; Assert.Null(f.CarriesNow(Strike)); Assert.Equal("ember_bolt", f.CarriedBy(Strike));
        f.FillWill(); f.StartSkill(Strike, [foe]); Assert.True(f.TechniqueLands(foe) > 0); Assert.Equal(2, f.Life.Motes); Assert.Null(foe.Marks?.Now(f.Time)); Assert.Equal(0, f.Life.Skills["ember_bolt"].UsesSingle);
    }

    [Fact]
    public void ASpellThatGoesWrongLeavesTheTechnique()
    {
        int alone = 0, both = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var f = New("elf", 3, seed, Strike, "ember_bolt", "spellblade"); f.Life.Belongings = new Belongings { Suit = new Gear { Kind = "plate", Material = "iron", Quality = "standard" } }; f.Life.Motes = f.MaxMotes; f.Carry(Strike, "ember_bolt"); Assert.InRange(f.StabilityOf("ember_bolt", carried: true), 0.3, 0.99);
            var foe = Boar(); var landed = false; f.CarriedOver += (_, _) => landed = true; var motes = f.Life.Motes; Assert.True(Land(f, Strike, foe) > 0); if (landed) both++; else alone++;
        }
        Assert.InRange(alone, 3, 40); Assert.True(both > 15);
    }

    [Fact]
    public void ManyFoesShareItAndOnlyTheFirstIsMarked()
    {
        var f = New("elf", 3, 1, Sweep, "ember_bolt", "spellblade"); f.Carry(Sweep, "ember_bolt"); Foe a = Boar(), b = Boar(); f.Ground = new LiveWillTests.Field { [a] = (0, 1.5), [b] = (1.2, 0.8) };
        List<double> also = []; f.AlsoHit += (_, _, damage, _) => also.Add(damage); var plain = New("elf", 3, 1, Sweep); Foe c = Boar(), d = Boar(); plain.Ground = new LiveWillTests.Field { [c] = (0, 1.5), [d] = (1.2, 0.8) }; List<double> without = []; plain.AlsoHit += (_, _, damage, _) => without.Add(damage);
        var first = Land(f, Sweep, a, b); Land(plain, Sweep, c, d); Assert.NotNull(a.Marks?.Now(f.Time)); Assert.Null(b.Marks?.Now(f.Time)); Assert.Single(also); Assert.True(also[0] > without[0] * 1.2); Assert.True(first > also[0] * 0.7);
        Assert.Equal(1, f.Life.Skills["ember_bolt"].UsesGroup);
    }

    [Theory]
    [InlineData(Flurry)]
    [InlineData(Wave)]
    public void WhatLandsLaterCarriesItToo(string id)
    {
        double Lost(bool carries)
        {
            var f = New("elf", 3, 1, id, "ember_bolt", "spellblade"); if (carries) f.Carry(id, "ember_bolt"); var foe = Boar(); f.Ground = new LiveWillTests.Field { [foe] = (0, 1.5) }; f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.3); f.TechniqueLands(foe);
            for (var i = 0; i < 12; i++) f.Advance(0.1); if (carries) Assert.Equal(1, f.Life.Skills["ember_bolt"].UsesSingle); return 1e6 - foe.Hp;
        }
        Assert.InRange(Lost(true) / Lost(false), 1.3, 2.6);
    }

    [Fact]
    public void AHundredImbuedTechniquesMakeASpellblade()
    {
        LiveCombat Practiced(string race, int rank, int level) { var f = New(race, rank, 1, Strike); f.Life.Bump(LiveCounters.ImbuedHits, 99); if (level > 1) LifeEngine.GainXp(f.Life, Formulas.XpToReachFormLevel(Content.Config.Spec.Levels, level)); return f; }
        bool Earns(LiveCombat f, bool imbued = true, int level = 1)
        {
            var foe = Boar(level); f.Engage(foe); if (imbued) { f.FillWill(); f.Life.BarOrder.Add(WillPlaces.Imbue); Assert.Equal(SkillUse.Started, f.StartSkill(WillPlaces.Imbue, [])); }
            Land(f, Strike, foe); foe.Hp = 0.001; Land(f, Strike, foe); for (var i = 0; i < 80 && f.InFight; i++) f.Advance(0.5); f.Engage(foe = Boar(level)); foe.Hp = 0.001; Land(f, Strike, foe); for (var i = 0; i < 80 && f.InFight; i++) f.Advance(0.5);
            return f.Life.Skills.ContainsKey("spellblade");
        }
        Assert.True(Earns(Practiced("elf", 3, 1))); Assert.False(Earns(Practiced("elf", 2, 1))); Assert.True(Earns(Practiced("human", 2, 1))); Assert.False(Earns(Practiced("elf", 3, 1), imbued: false));
        Assert.False(Earns(Practiced("elf", 3, 12), level: 6)); Assert.True(Earns(Practiced("elf", 3, 12), level: 8));   // too weak a foe teaches nothing
    }

    [Fact]
    public void UnisonTakesAFightWithBothMetersFull()
    {
        bool Earns(int rank, bool full)
        {
            var f = New("elf", 5, 1, Strike); if (rank < 5) f.Life.Growth.UsedUp["tide_bolt"] = new(150, "ember_bolt"); f.Life.Growth.RankDeeds.UnionWith(["magic", "will"]); var foe = Boar(); f.Engage(foe); f.FillWill(); f.Life.Motes = full ? f.MaxMotes : 1; f.Advance(0.05); foe.Hp = 0.001; f.StartSkill(Strike, [foe]); f.TechniqueLands(foe);
            for (var i = 0; i < 80 && f.InFight; i++) f.Advance(0.5); return f.Life.Skills.ContainsKey("unison");
        }
        Assert.True(Earns(5, true)); Assert.False(Earns(5, false)); Assert.False(Earns(4, true));
    }

    [Fact]
    public void InUnisonASurgeFillsTheMotes()
    {
        var f = New("elf", 3, 1, "unison"); var foe = Boar(); f.Engage(foe); f.FillWill(); f.Life.Motes = 0; f.Life.BarOrder.Add(WillPlaces.Surge); Assert.Equal(SkillUse.Started, f.StartSkill(WillPlaces.Surge, [])); Assert.Equal(f.MaxMotes, f.Life.Motes, 6);
    }
}
