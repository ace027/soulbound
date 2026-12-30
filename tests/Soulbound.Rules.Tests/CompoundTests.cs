using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Magic tab: compounds, stability, ranks, casts that go wrong, and what a skill's data makes its hit do.</summary>
public class CompoundTests
{
    private static ContentSet C => TestData.Content;
    private static MagicSet M => C.Magic;

    internal static Weave Of(string shape, string? modifier, params (string Aspect, int Count, int Energy)[] core) => new()
    { Shape = shape, Core = [.. core.Select(p => new WeavePart { Aspect = p.Aspect, Count = p.Count, Energy = p.Energy })], Modifiers = modifier is null ? [] : [new() { Kind = modifier, Motes = 1 }] };
    internal static SkillDef Spell(string tier, Weave w, List<HitEffect>? effects = null) => new() { Id = "test", Tier = tier, System = "magic", Aspect = w.Aspects[0], Power = 0, Weave = w, Effects = effects };

    private static readonly Weave Ember = Of("imbue", null, ("fire", 3, 2)), Lance = Of("lance", null, ("fire", 4, 3)), Chain = Of("bolt", "chain", ("fire", 2, 3), ("wind", 2, 3)),
        Prison = Of("ward", null, ("water", 3, 2), ("null", 2, 2)), Witchfire = Of("field", null, ("fire", 3, 4), ("dark", 2, 4));

    [Fact]
    public void TheFiveExampleWeavesOfTheSpecComeOutExactly()
    {
        void Is(Weave w, int cost, double power, double stability) { Assert.Equal(cost, w.Cost); Assert.Equal(power, w.Power); Assert.Equal(stability, M.StabilityOf(w), 9); }
        Is(Ember, 4, 6, 1); Is(Lance, 6, 12, 1); Is(Chain, 6, 12, 0.95); Is(Prison, 8, 10, 1); Is(Witchfire, 7, 20, 0.70);
        // And the Cinder Veil of the Generated Content tab.
        var veil = Of("aura", null, ("fire", 2, 2), ("dark", 2, 2)); Is(veil, 5, 8, 1); Assert.Equal(2, M.RankToWeave(veil)); Assert.Equal(["dark", "fire"], M.Feeds(veil).Keys.Order());
    }

    [Fact]
    public void StabilityCountsEveryFaultAndStaysBetweenNothingAndAll()
    {
        Assert.Equal(0.8, M.StabilityOf(Of("bolt", null, ("fire", 2, 2), ("water", 2, 2))), 9);
        Assert.Equal(0.7, M.StabilityOf(Of("field", null, ("fire", 5, 5))), 9);   // energy 5 counts once a mote, like energy 4
        Assert.Equal(1, M.StabilityOf(Witchfire, 0.5)); Assert.Equal(0, M.StabilityOf(Witchfire, -2));
        Assert.Equal(0.95, M.StabilityOf(Of("bolt", null, ("wind", 3, 1))), 9);   // the third Gale mote finds no partner
        foreach (var s in C.Skills.Values.Where(s => s.Weave is not null)) Assert.Equal(1, M.StabilityOf(s.Weave!));
    }

    /// <summary>Against every way to draw the bonds, for every core of up to five motes.</summary>
    [Fact]
    public void AsFewBondsStayOpenAsPossible()
    {
        var aspects = Weave.Valence.Keys.ToArray();
        void Try(int from, List<string> motes)
        {
            if (motes.Count > 0) Assert.Equal(FewestOpen(motes), Of("bolt", null, [.. motes.GroupBy(a => a).Select(g => (g.Key, g.Count(), 1))]).OpenBonds);
            if (motes.Count < 5) for (var i = from; i < aspects.Length; i++) Try(i, [.. motes, aspects[i]]);
        }
        Try(0, []);
    }

    private static int FewestOpen(List<string> motes)
    {
        var pairs = (from a in Enumerable.Range(0, motes.Count) from b in Enumerable.Range(a + 1, motes.Count - a - 1) select (a, b)).ToArray(); var best = int.MaxValue;
        for (var set = 0; set < 1 << pairs.Length; set++)
        {
            var bonds = new int[motes.Count]; for (var i = 0; i < pairs.Length; i++) if ((set >> i & 1) == 1) { bonds[pairs[i].a]++; bonds[pairs[i].b]++; }
            var open = 0; for (var i = 0; i < bonds.Length && open < best; i++) if (motes[i] != "null") { var left = Weave.Valence[motes[i]] - bonds[i]; open += left < 0 ? 99 : left; }
            best = Math.Min(best, open);
        }
        return best;
    }

    [Fact]
    public void AllTwentyEightPairsAreWhatTheMagicTabSays()
    {
        var named = new Dictionary<string, string> { ["fire+wind"] = "lightning", ["earth+fire"] = "magma", ["fire+water"] = "steam", ["null+water"] = "ice", ["earth+water"] = "mire", ["water+wind"] = "storm", ["earth+wind"] = "dust",
            ["earth+life"] = "growth", ["life+light"] = "holy", ["dark+life"] = "necrotic", ["dark+water"] = "poison", ["light+wind"] = "mind", ["dark+light"] = "illusion", ["dark+null"] = "void" };
        string[] fractures = ["fire+water", "earth+wind", "dark+light", "life+null"]; var seen = 0; var aspects = Weave.Valence.Keys.Order().ToArray();
        foreach (var a in aspects) foreach (var b in aspects.Where(b => string.CompareOrdinal(a, b) < 0))
        {
            seen++; var pair = $"{a}+{b}"; var w = Of("bolt", null, (a, 2, 2), (b, 2, 2)); var mix = M.Mix(w); var turned = Of("bolt", null, (b, 2, 2), (a, 2, 2));
            Assert.Equal(named.GetValueOrDefault(pair), mix.Compound); Assert.Equal(mix, M.Mix(turned));
            Assert.Equal(fractures.Contains(pair) ? Mixing.Fracture : Mixing.Compound, mix.Mixing); Assert.Equal(fractures.Contains(pair) ? 3 : 2, M.RankToWeave(w));
            var fed = M.Feeds(w); Assert.True(fed.ContainsKey(a) && fed.ContainsKey(b)); Assert.All(fed.Keys, t => Assert.Contains(t, C.Tags));
            if (mix.Compound is null) Assert.All(fed.Values, v => Assert.Equal(1, v)); else foreach (var t in M.Compounds[mix.Compound].Tags) Assert.Equal(1, fed[t]);
        }
        Assert.Equal(28, seen); Assert.Equal(14, M.Compounds.Count);
        var lightning = M.Feeds(Chain); Assert.Equal((1, 0.5, 0.5), (lightning["lightning"], lightning["fire"], lightning["wind"]));
        Assert.Null(M.Mix(Of("bolt", null, ("water", 3, 2))).Compound);   // the bolt's own Gale mote makes no Storm
    }

    [Fact]
    public void RanksFollowTheAspectsTheShapeAndTheHeatAndCatalogSkillsTheirTier()
    {
        Assert.Equal(1, M.RankToWeave(Ember)); Assert.Equal(2, M.RankToWeave(Lance)); Assert.Equal(2, M.RankToWeave(Chain)); Assert.Equal(3, M.RankToWeave(Witchfire));
        Assert.Equal(4, M.RankToWeave(Of("bolt", null, ("fire", 2, 2), ("wind", 1, 2), ("water", 1, 2)))); Assert.Equal(4, M.RankToWeave(Of("bolt", null, ("fire", 3, 5))));
        Assert.Equal([1, 2, 3, 5], new[] { "basic", "advanced", "unique", "mythic" }.Select(M.RankForTier));
    }

    [Fact]
    public void AnUnstableCastGoesWrongAsOftenAsItsStabilitySays()
    {
        Assert.Equal(CastEnd.Clean, M.EndOf(1, () => throw new InvalidOperationException("no dice for a stable weave")));
        var ends = Enumerable.Range(0, 1000).Select(i => M.EndOf(0.6, () => (i + 0.5) / 1000)).CountBy(e => e).ToDictionary();
        Assert.Equal((600, 200, 100, 100), (ends[CastEnd.Clean], ends[CastEnd.Fizzle], ends[CastEnd.Backfire], ends[CastEnd.Overload]));
        Assert.Equal([1, 0, 0, 1.5], new[] { CastEnd.Clean, CastEnd.Fizzle, CastEnd.Backfire, CastEnd.Overload }.Select(M.Lands));
    }

    [Fact]
    public void NoNewLifeDiesFromOneCastThatGoesWrong()
    {
        // Every race, at levels 1 to 3 and full health, with every spell a player can weave by hand and every one that is in the game.
        var c = TestData.Content; var spells = c.Skills.Values.Where(s => s is { GameOnly: true, System: "magic" } && SkillPlans.Of(c, s) is { Total: > 0 }).ToList(); Assert.True(spells.Count >= 12);
        foreach (var race in c.Races.Keys) for (var level = 1; level <= 3; level++)
        {
            var life = TestData.NewLife(race); life.LifeLevel = level; var most = LifeEngine.Derive(life).MaxHp;
            foreach (var s in spells) foreach (var end in new[] { CastEnd.Backfire, CastEnd.Overload }) { var lost = M.Backlash(life, SkillPlans.Of(c, s)!.Total, end) / most; Assert.True(lost < 0.5, $"{s.Id} takes {lost:P0} of a {race} at level {level}"); }
        }
    }

    [Fact]
    public void ABackfireHurtsItsCasterThroughTheirArmorAndConstructsNeverFeelIt()
    {
        var human = TestData.NewLife(); var stats = LifeEngine.Derive(human); var through = 1 - Formulas.Mitigation(TestData.Spec.Combat, stats.Armor, stats.LevelFactor);
        Assert.Equal(10 * 4 * stats.AttackScalar * through, M.Backlash(human, 20, CastEnd.Backfire), 9); Assert.Equal(5 * 4 * stats.AttackScalar * through, M.Backlash(human, 20, CastEnd.Overload), 9);
        Assert.Equal(0, M.Backlash(human, 20, CastEnd.Fizzle)); Assert.Equal(0, M.Backlash(human, 20, CastEnd.Clean)); Assert.Equal(0, M.Backlash(TestData.NewLife("clay_golem"), 20, CastEnd.Backfire));
        var share = M.Backlash(human, 20, CastEnd.Backfire) / stats.MaxHp; Assert.Equal(0.606, share, 3);   // one Witchfire takes 61% of a Stage 1 Human's 55 health
    }

    // ---- skills as data ------------------------------------------------------------------------

    private static HitPlan Plan(string tier, Weave w, List<HitEffect>? effects = null) => SkillPlans.Of(C, Spell(tier, w, effects))!;

    [Theory]
    // compound, at once, status, seconds, its power
    [InlineData("magma", 4, "burn", 4, 4)]
    [InlineData("steam", 8, "blind", 2, 0)]
    [InlineData("ice", 6, "slow", 4, 0)]
    [InlineData("mire", 5, "heavy_slow", 3, 0)]
    [InlineData("dust", 8, "blind", 2, 0)]
    [InlineData("growth", 6, "bind", 2, 0)]
    [InlineData("poison", 4, "poison", 10, 4)]
    [InlineData("mind", 4, "weaken", 8, 0)]
    [InlineData("illusion", 8, "blind", 2, 0)]
    [InlineData("lightning", 8, null, 0, 0)]
    [InlineData("storm", 8, null, 0, 0)]
    [InlineData("holy", 8, null, 0, 0)]
    [InlineData("necrotic", 6, null, 0, 0)]
    [InlineData("void", 6, null, 0, 0)]
    public void ACompoundPaysForItsEffectOutOfItsPower(string id, double atOnce, string? status, double seconds, double harm)
    {
        var r = M.Compounds[id].Recipe; var plan = Plan("basic", Of("bolt", null, (r[0], 2, 2), (r[1], 2, 2)));
        Assert.Equal(8, plan.Total); Assert.Equal(atOnce, plan.AtOnce, 9); Assert.Equal(r[0], plan.Mark);
        if (status is null) Assert.Empty(plan.Statuses); else Assert.Equal(new PlannedStatus(status, seconds, harm, 1, false), Assert.Single(plan.Statuses));
    }

    [Fact]
    public void TheOtherEffectsComeOutOfTheDataToo()
    {
        var chain = Plan("advanced", Chain); Assert.Equal((1, 5, 0.5, 12), (chain.Jumps, chain.JumpMeters, chain.JumpShare, chain.AtOnce));
        Assert.Equal(1, Plan("basic", Of("bolt", "push", ("water", 2, 2), ("wind", 2, 2))).PushMotes);
        var holy = Plan("basic", Of("bolt", null, ("light", 2, 2), ("life", 2, 2))); Assert.Equal(8, holy.HealPower); Assert.Equal((1, 1.5, 1.5, 2), (holy.Against(["beast"]), holy.Against(["undead"]), holy.Against(["undead"], 1.2), holy.Against(["undead"], 2)));
        Assert.Equal(0.25, Plan("basic", Of("bolt", null, ("dark", 2, 2), ("life", 2, 2))).Drains); Assert.True(Plan("basic", Of("bolt", null, ("dark", 2, 2), ("null", 2, 2))).Erases);
        var prison = Plan("advanced", Prison); Assert.Equal(6, prison.AtOnce); Assert.Equal(new PlannedStatus("stun", 2, 0, 1, false), Assert.Single(prison.Statuses));
        var witch = Plan("unique", Witchfire, [new() { Does = "status", Status = "burn", Share = 0.5, Lasting = true }]); Assert.Equal((10, 10), (witch.AtOnce, witch.Statuses[0].Power)); Assert.True(witch.Statuses[0].Lasting);
        Assert.Empty(Plan("unique", Witchfire).Statuses); Assert.Equal("fire", Plan("unique", Witchfire).Mark);   // a pair without a name does nothing of its own
    }

    [Fact]
    public void TheSkillsThatExistReadAsTheyWork()
    {
        HitPlan Of(string id) => SkillPlans.Of(C, C.Skills[id])!;
        Assert.Equal((8, 6), (Of("ember_bolt").Total, Of("ember_bolt").AtOnce)); Assert.Equal(new PlannedStatus("burn", 4, 2, 1, false), Assert.Single(Of("ember_bolt").Statuses));
        Assert.Equal((6, 4.5), (Of("ember_touch").Total, Of("ember_touch").AtOnce)); Assert.Equal((8, 6), (Of("frost_grip").Total, Of("frost_grip").AtOnce)); Assert.Equal((5, 3), (Of("light_flare").Total, Of("light_flare").AtOnce));
        Assert.Null(SkillPlans.Of(C, C.Skills["stone_skin"]));
    }

    [Fact]
    public void ANewSpellIsOnlyDataAndTheValidatorPricesIt()
    {
        List<string> With(Action<SkillDef> change)
        {
            var c = ContentSet.Load(TestData.DataDir); var s = Spell("advanced", Prison); s.Id = "glacial_prison"; s.Number = 84; s.Aspect = "water"; s.Tags = ["ice", "water"]; s.Power = 6; change(s);
            c.Skills[s.Id] = s; c.Strings["skill.glacial_prison.name"] = "Glacial Prison"; return ContentValidator.Validate(c);
        }
        Assert.Empty(With(_ => { }));
        Assert.Contains(With(s => s.Power = 10), e => e.Contains("effects cost 4")); Assert.Contains(With(s => s.Tags = ["water", "fire"]), e => e.Contains("doesn't feed 'fire'"));
        Assert.Contains(With(s => s.Effects = [new() { Does = "sing" }]), e => e.Contains("unknown effect")); Assert.Contains(With(s => s.Effects = [new() { Does = "status", Status = "burn" }]), e => e.Contains("share"));
        Assert.Contains(With(s => { s.Weave = Of("bolt", "chain", ("fire", 2, 2), ("wind", 2, 2)); s.Aspect = "fire"; s.Tier = "basic"; s.Tags = ["fire"]; s.Power = 8; }), e => e.Contains("has to be stable"));
    }
}
