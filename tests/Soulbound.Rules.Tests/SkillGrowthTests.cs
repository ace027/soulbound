using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Main tab, Skill growth, and the "Earned by" column of the Skill Catalog.</summary>
public class SkillGrowthTests
{
    private static readonly HashSet<string> None = [];

    /// <summary>Content in which skills of the catalog are built that aren't yet, as plain passives or spells.</summary>
    private static ContentSet With(params (string Id, string System, string? Aspect)[] built)
    {
        var c = ContentSet.Load(TestData.DataDir);
        foreach (var (id, system, aspect) in built) c.Skills[id] = new SkillDef { Id = id, Number = c.Growth.ById[id].Number, Tier = c.Growth.ById[id].Tier, System = system, Aspect = aspect, Category = aspect is null ? "passive" : "active" };
        return c;
    }
    private static (LifeState Life, SkillGrowth Growth) Life(ContentSet c, params (string Id, int Level)[] skills)
    {
        var l = LifeEngine.Create(c, c.Races["human"], 0);
        foreach (var (id, level) in skills) l.Skills[id] = new SkillState { Id = id, Level = level, Points = level * 10 };
        return (l, new SkillGrowth(l, new GrowthRecord()));
    }

    // ---- the catalog --------------------------------------------------------------------------------

    /// <summary>Typed from the catalog by number: "from > to", with g, s, f or x (finisher) for a branch and ! for a deed.</summary>
    private const string Evolutions = """
        1>81g 1>82s 1>83f 2>84 3>85 4>86 5>87 6>88 7>89 8>90g 8>91x 10>92 9>93 11>94 13>95 14>96 17>97 19>99 20>100 23>102 24>103 25>104 26>105 28>106 32>107 33>108 34>109 42>115 47>117 48>118 52>119 53>120 51>122
        63>124 64>125 68>126 67>127 62>128 69>129 80>130 58>132 169>176! 144>176! 162>177! 143>178! 161>179 172>179 170>180! 146>181 171>181 148>182! 137>183! 138>184! 149>190!
        """;
    private const string Fusions = """
        18+39>98m 43+41>114m 44+49>116m 57+79>121 52/56+57>123 77+75+76>131 1+6>136! 85+87>143 103+86>144 84+107>145 102+30>150 100+103>160 104+72>162! 90+135>172 140+100>185m 115+152>186m 156+117>187m 141+163>188m 142+125>189m
        """;
    private const string Asks = "59>133 88>146 97>148 119>149 126>151 116>152 138>154 129>156 128>158 86>161 130>163 123>165 89>170 125>171 66>174";

    /// <summary>Two skills in a row that work by themselves would take longer than a life. So the second one needs less, in these three fusions only.</summary>
    [Fact]
    public void ThreeMythicFusionsAskLessOfTheSkillThatHasGrownAlready()
    {
        Assert.Equal(["archive_mind analyze 5", "deathless undying_will 5", "fate_reader foresight 5"], TestData.Content.Growth.Fusions.SelectMany(f => f.Grown.Select(g => $"{f.To} {g.Key} {g.Value}")).Order(StringComparer.Ordinal));
        var one = TestData.Content.Growth.Fusions.Single(f => f.To == "deathless"); Assert.Equal((10, 5), (one.MasteryOf("last_stand"), one.MasteryOf("undying_will")));
    }

    /// <summary>Two senses at mastery 10 would take longer than a life.</summary>
    [Fact]
    public void TwoFusionsOfSensesAskForMasteryFive() => Assert.Equal(["minds_eye", "true_sight"], TestData.Content.Growth.Fusions.Where(f => f.AtMastery == 5).Select(f => f.To).Order(StringComparer.Ordinal));

    [Fact]
    public void AllTwoHundredGeneralSkillsAreLinkedAsTheCatalogSays()
    {
        var g = TestData.Content.Growth; int N(string id) => g.ById[id].Number; string[] Of(string text) => [.. text.Split((char[])[' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)];
        Assert.Equal(Enumerable.Range(1, 200), g.Catalog.Select(x => x.Number).Order());
        Assert.Equal(Of(Evolutions), g.Evolutions.Select(e => $"{N(e.From)}>{N(e.To)}{e.Usage switch { "group" => "g", "single" => "s", "fleeing" => "f", "finisher" => "x", _ => "" }}{(e.Deed is null ? "" : "!")}").Order(StringComparer.Ordinal)); Assert.All(g.Evolutions, e => Assert.Equal(10, e.AtMastery));
        Assert.Equal(Of(Fusions), g.Fusions.Select(f => $"{string.Join("+", f.From.Select(x => string.Join("/", x.Select(N))))}>{N(f.To)}{(f.AtMastery is 10 or 5 ? "m" : "")}{(f.Deed is null ? "" : "!")}").Order(StringComparer.Ordinal));
        Assert.Equal(Of(Asks), g.Asks.Select(a => $"{N(a.Skill)}>{N(a.To)}").Order(StringComparer.Ordinal));
        var counts = g.Catalog.Where(x => x.Tier != "title").CountBy(x => x.Tier).ToDictionary(); Assert.Equal((80, 40, 15, 10), (counts["basic"], counts["unique"], counts["mythic"], counts["soul"])); Assert.Equal(55, 200 - 80 - 40 - 15 - 10);
        // One tier up each, but for Ashen Shade, which the catalog makes a Unique out of two Basics.
        int Step(string id) => Array.IndexOf(["basic", "advanced", "unique", "mythic"], g.ById[id].Tier);
        Assert.Equal(["ashen_shade"], g.Fusions.Where(f => Step(f.To) != f.From.Max(x => x.Max(Step)) + 1).Select(f => f.To));
        Assert.Empty(ContentValidator.Validate(TestData.Content));
    }

    // ---- evolution -----------------------------------------------------------------------------------

    [Theory]
    [InlineData(30, 5, 5, "flame_burst")] [InlineData(5, 30, 5, "searing_lance")] [InlineData(5, 5, 30, "ember_trail")]
    public void ASkillGrowsAlongItsUseOnceMasteryAndRankAreThere(int group, int single, int fleeing, string into)
    {
        var (l, g) = Life(TestData.Content, ("ember_touch", 9), ("tide_bolt", 10)); var s = l.Skills["ember_touch"]; (s.UsesGroup, s.UsesSingle, s.UsesFleeing) = (group, single, fleeing);
        Assert.Equal(new NextStep("ember_touch", into, Waits.Mastery, 2), g.Next("ember_touch")); s.Level = 10; Assert.Equal(Waits.Nothing, g.Next("ember_touch")!.Waits);
        l.Skills["tide_bolt"].Level = 9; Assert.Equal(Waits.Rank, g.Next("ember_touch")!.Waits); Assert.Empty(g.Evolve()); Assert.True(g.Knows("ember_touch"));   // 19 points, and Advanced needs 20
        l.Skills["tide_bolt"].Level = 10; Assert.Equal([into], g.Evolve()); Assert.Equal(1, l.Skills[into].Level); Assert.False(l.Skills.ContainsKey("ember_touch")); Assert.Equal(1, l.SkillsUnlocked);
        Assert.Equal((21, 2), (g.RankPoints("magic"), g.Rank("magic")));   // growing costs no rank
        // Earned once more, it doesn't grow again, and doesn't count twice.
        l.Skills["ember_touch"] = new SkillState { Id = "ember_touch", Level = 10, UsesSingle = 9 }; Assert.Equal(Waits.UsedUp, g.Next("ember_touch")!.Waits); Assert.Empty(g.Evolve()); Assert.Equal(21, g.RankPoints("magic"));
    }

    [Fact]
    public void BranchesDeedsAndUnbuiltSkillsWait()
    {
        var (l, g) = Life(With(("earthshaker", "will", null), ("executioner", "will", null), ("endless_maw", "none", null), ("iron_body", "none", null)), ("power_strike", 10), ("mana_shield", 10), ("tactical_retreat", 10), ("devourer", 10), ("stone_skin", 10));
        l.Skills["power_strike"].UsesSingle = 50; Assert.Equal(Waits.Usage, g.Next("power_strike")!.Waits);   // neither on groups nor as a finisher
        l.Skills["power_strike"].UsesGroup = 3; g.Record.Finishers["power_strike"] = 4; Assert.Equal(("executioner", Waits.Choice), (g.Next("power_strike")!.To, g.Next("power_strike")!.Waits));
        Assert.Equal(Waits.Rank, g.Next("mana_shield")!.Waits); Assert.Equal(Waits.NotBuilt, Life(TestData.Content, ("devourer", 10)).Growth.Next("devourer")!.Waits); Assert.Equal(Waits.Deed, g.Next("devourer")!.Waits); Assert.Null(g.Next("pain_tolerance"));
        Assert.Equal(0, g.Next("stone_skin")!.RankNeeded); Assert.Equal(["iron_body"], g.Evolve()); Assert.Equal("executioner", g.Agree("power_strike", true));   // a skill of no system has no gate
    }

    [Fact]
    public void ASkillIsNotSpentForOneThatThisLifeUsedUp()
    {
        // Earthshaker was learned from a Cave Drake and fused away. Power Strike would become it.
        var (l, g) = Life(With(("earthshaker", "will", null), ("elemental_affinity", "none", null), ("gravity_well", "none", null)), ("power_strike", 10), ("earthshaker", 1), ("elemental_affinity", 1)); l.Skills["power_strike"].UsesGroup = 9;
        Assert.True(g.Fuse(Assert.Single(g.Fusions(None)), resting: true)); Assert.Equal(Waits.Known, g.Next("power_strike")!.Waits); Assert.Empty(g.Evolve());
        Assert.Equal(["gravity_well", "power_strike"], l.Skills.Keys.Order()); Assert.False(g.Record.UsedUp.ContainsKey("power_strike"));
    }

    [Fact]
    public void ASkillIsNotSpentForOneThatThisLifeHoldsAlready()
    {
        var (l, g) = Life(With(("earthshaker", "will", null)), ("power_strike", 10), ("earthshaker", 4)); l.Skills["power_strike"].UsesGroup = 9;
        Assert.Equal(Waits.Known, g.Next("power_strike")!.Waits); Assert.Empty(g.Evolve()); Assert.Equal((10, 4), (l.Skills["power_strike"].Level, l.Skills["earthshaker"].Level)); Assert.Empty(g.Record.UsedUp);
        // Nor when two skills would become the same one at once: only the first does.
        var (two, both) = Life(With(("earthsong", "none", null), ("gravity_well", "none", null), ("world_anchor", "none", null)), ("earthsong", 10), ("gravity_well", 10));
        Assert.Equal(["world_anchor"], both.Evolve()); Assert.Equal(["gravity_well", "world_anchor"], two.Skills.Keys.Order());
    }

    // ---- fusion ----------------------------------------------------------------------------------------

    [Fact]
    public void AFusionIsChosenAtRestSpendsItsSkillsAndStillKnowsThem()
    {
        var c = With(("enchanting", "none", null), ("golem_craft", "none", null), ("runecraft", "none", null), ("scholarship", "none", null)); var (l, g) = Life(c, ("smithing", 3), ("carpentry", 5), ("enchanting", 2));
        var offer = Assert.Single(g.Fusions(new HashSet<string> { "runecraft" })); Assert.Equal(["carpentry", "enchanting"], offer.Spends); Assert.Equal(["runecraft"], offer.Closes); Assert.Equal(Waits.Nothing, offer.Waits);
        Assert.Empty(g.Fusions(None)[0].Closes);   // a recipe the player doesn't know isn't given away
        Assert.Empty(g.Evolve()); Assert.False(g.Fuse(offer, resting: false)); Assert.True(g.Fuse(offer, resting: true)); Assert.False(g.Fuse(offer, resting: true));
        Assert.Equal(["golem_craft", "smithing"], l.Skills.Keys.Order()); Assert.True(g.Knows("carpentry") && g.Works("carpentry") && g.Works("enchanting")); Assert.Equal("golem_craft", g.Record.UsedUp["carpentry"].Into);
        // Enchanting is spent, so Runecraft is closed for this life, even if it is earned again.
        l.Skills["scholarship"] = new SkillState { Id = "scholarship" }; Assert.Empty(g.Fusions(None)); l.Skills["enchanting"] = new SkillState { Id = "enchanting" }; Assert.Empty(g.Fusions(None));
        // What it came from works as long as it does itself.
        l.ClockMinutes += LifeEngine.DormancyMinutes(l) + 1; Assert.False(g.Works("carpentry")); LifeEngine.Touch(l, "golem_craft"); Assert.True(g.Works("carpentry"));
    }

    [Fact]
    public void FusionsWaitForMasteryDeedsAndRank()
    {
        var c = With(("shield_bash", "will", null), ("taunt", "will", null), ("fortress", "will", null), ("ashen_shade", "magic", null)); var (l, g) = Life(c, ("shield_bash", 10), ("taunt", 9), ("ember_touch", 1), ("shadow_meld", 1));
        FusionOffer To(string id) => g.Fusions(None).Single(o => o.Link.To == id);
        Assert.Equal(Waits.Mastery, To("fortress").Waits); Assert.False(g.Fuse(To("fortress"), true)); l.Skills["taunt"].Level = 10; Assert.Equal(Waits.Nothing, To("fortress").Waits); Assert.Equal(2, To("fortress").RankNeeded);
        Assert.Equal(Waits.Deed, To("ashen_shade").Waits); Assert.True(g.Fuse(To("fortress"), true)); Assert.Equal(21, g.RankPoints("will"));
    }

    // ---- conflicts and sleep -----------------------------------------------------------------------------

    [Fact]
    public void LightAndDarkSpellsHalveEachOtherUntilOneSideSleeps()
    {
        var c = With(("nightmare", "magic", "dark"), ("twilight_fracture", "none", null)); var (l, g) = Life(c, ("light_flare", 1), ("ember_touch", 1), ("shadow_meld", 1));
        Assert.Empty(g.Clashes());   // Shadow Meld is dark, but no spell
        l.Skills["nightmare"] = new SkillState { Id = "nightmare" }; var clash = Assert.Single(g.Clashes()); Assert.Equal(["light_flare"], clash.One); Assert.Equal(["nightmare"], clash.Other);
        Assert.Equal([0.5, 0.5, 1, 1], new[] { "light_flare", "nightmare", "ember_touch", "shadow_meld" }.Select(g.Strength));
        Assert.False(g.Sleep("nightmare", resting: false)); Assert.True(g.Sleep("nightmare", resting: true)); Assert.Empty(g.Clashes()); Assert.Equal(1, g.Strength("light_flare")); Assert.False(g.Works("nightmare"));
        Assert.False(g.Wake("nightmare", resting: false)); Assert.True(g.Wake("nightmare", resting: true)); Assert.Single(g.Clashes());
        l.ClockMinutes += LifeEngine.DormancyMinutes(l) + 1; LifeEngine.Touch(l, "light_flare"); Assert.Empty(g.Clashes());   // a dormant skill doesn't count
        Assert.True(g.Wake("nightmare", resting: true)); Assert.Single(g.Clashes()); l.Skills["twilight_fracture"] = new SkillState { Id = "twilight_fracture", LastUsedMinute = l.ClockMinutes }; Assert.Empty(g.Clashes()); Assert.Equal(1, g.Strength("nightmare"));
    }

    [Fact]
    public void TwilightFractureIsWonUnderARareSky()
    {
        static WorldEvent On(string kind) => new(kind, 1, 0, 1, []);
        var (l, g) = Life(With(("nightmare", "magic", "dark"), ("twilight_fracture", "none", null)), ("light_flare", 1)); Assert.Null(g.EarnedByWinning([On("eclipse")]));
        l.Skills["nightmare"] = new SkillState { Id = "nightmare" }; Assert.Null(g.EarnedByWinning([])); Assert.Null(g.EarnedByWinning([On("blood_moon")])); Assert.Equal("twilight_fracture", g.EarnedByWinning([On("eclipse")])); Assert.Equal("twilight_fracture", g.EarnedByWinning([On("full_moon"), On("aurora")]));
        g.Sleep("nightmare", true); Assert.NotNull(g.EarnedByWinning([On("aurora")])); l.Skills["twilight_fracture"] = new SkillState { Id = "twilight_fracture" }; Assert.Null(g.EarnedByWinning([On("eclipse")]));
    }
}
