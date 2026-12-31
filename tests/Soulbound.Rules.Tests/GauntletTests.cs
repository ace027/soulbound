using System.Text.Json;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The ten checks for a skill that nobody wrote (Generated Content tab, "The validation gauntlet").</summary>
public class GauntletTests
{
    private static readonly Gauntlet Checks = new(Content);
    /// <summary>The checks beside the catalog without its rarest skills. Those are spells of the dark too, and a proposal so close to one of them is that skill.</summary>
    private static readonly Gauntlet Common = Without(s => s.Tier is not ("basic" or "advanced"));
    /// <summary>And without the three dark bolts of the game, because a plain bolt of the dark is one of them.</summary>
    private static Gauntlet Without(Predicate<GeneralSkillDef> which) { var c = ContentSet.Load(DataDir); foreach (var id in new[] { "umbra_bolt", "necrotic_bolt", "poison_bolt" }) c.Skills.Remove(id); foreach (var s in c.GeneralSkills.Skills) if (which(s)) c.Skills.Remove(s.Id); c.GeneralSkills.Skills = [.. c.GeneralSkills.Skills.Where(s => !which(s))]; return new(c); }

    private static Dossier Life(string race, params (string Tag, double Affinity)[] known) => new()
    {
        SoulId = "soul_ab12", LifeId = "life_07", Race = race, Affinities = known.ToDictionary(x => x.Tag, x => x.Affinity),
        Counters = new() { [Counters.Kills] = 40, [Counters.RegionsVisited] = 4, [Counters.BlocksMade] = 12 }, Distinct = new() { ["species"] = 6, ["materials"] = 2 },
    };
    private static Dossier Burner(string race = "human") => Life(race, ("fire", 400), ("dark", 300), ("combat", 200), ("water", 5));
    private static Dossier Fighter() => Life("human", ("melee", 400), ("combat", 300), ("defense", 200));
    private static Weave Woven(string shape, params (string Aspect, int Count, int Energy)[] core) => new() { Shape = shape, Core = [.. core.Select(x => new WeavePart { Aspect = x.Aspect, Count = x.Count, Energy = x.Energy })] };
    private static SkillProposal Spell(Weave w, string tier = "advanced", string name = "Cinder Veil") => new() { Name = name, Flavor = "Smoke that remembers the fire.", System = "magic", Tier = tier, Weave = w };
    /// <summary>A proposal that names its relatives itself.</summary>
    private static SkillProposal Linked(SkillProposal p, string? from = null, string? to = null) { if (from is not null) p.EvolvesFrom = [from]; if (to is not null) p.EvolvesTo = [to]; return p; }
    private static SkillProposal Art(string form, params string[] intents) => new() { Name = "Red Harvest", Flavor = "It cuts what stands.", System = "will", Tier = "advanced", Technique = new() { Form = form, Intents = intents } };
    private static SkillProposal Habit(string tier, params PassivePart[] parts) => new() { Name = "Hot Blood", Flavor = "Anger keeps it warm.", System = "none", Tier = tier, Passive = [.. parts] };
    private static PassivePart Bonus(string stat, double weight = 1) => new() { Does = "bonus", Stat = stat, Amount = weight };
    /// <summary>The spec's own example.</summary>
    private static SkillProposal Veil() => Spell(Woven("aura", ("fire", 2, 2), ("dark", 2, 2)));
    private static void Fails(int check, string why, SkillProposal p, Dossier d) { var v = Checks.Check(p, d); Assert.False(v.Accepted); Assert.Equal(check, v.Checks[^1].Number); Assert.Equal(How.Failed, v.Checks[^1].How); Assert.Contains(why, v.Reason); }
    private static CheckOutcome Said(Verdict v, int check) => v.Checks.Single(x => x.Number == check);

    [Fact]
    public void TheSpecsExampleComesOutAsTheSpecSays()
    {
        var p = Veil(); p.Unlock = [new() { Affinity = "fire", CurrentGte = 150 }, new() { Affinity = "dark", CurrentGte = 150 }, new() { Counter = Counters.RegionsVisited, Gte = 3 }]; var v = Checks.Check(p, Burner()); var s = v.Skill!;
        Assert.Equal(Enumerable.Range(1, 10), v.Checks.Select(x => x.Number)); Assert.Equal("cinder_veil", s.Id); Assert.Equal(["dark", "fire"], s.Derived.Tags.Order());
        Assert.Equal(("advanced", 2, 5.0, 8.0, 1.0, "motes"), (s.Derived.Tier, s.Derived.RankRequired, s.Derived.Cost, s.Derived.Power, s.Derived.Stability, s.Derived.Pays));
        Assert.Equal((150.0, 150.0, 3.0), (s.Unlock[0].CurrentGte, s.Unlock[1].CurrentGte, s.Unlock[2].Gte)); Assert.Equal(Content.Gauntlet.ValidatorVersion, s.Provenance.ValidatorVersion); Assert.Equal("soul_ab12", s.Provenance.SoulId); Assert.Equal(1, s.Version);
    }

    [Fact]
    public void TheSameProposalAlwaysGetsTheSameAnswer()
    {
        string Answer(ContentSet c) => JsonSerializer.Serialize(new Gauntlet(c).Check(Veil(), Burner())); Assert.Equal(Answer(Content), Answer(ContentSet.Load(DataDir)));
        var other = Burner(); other.Affinities = other.Affinities.Reverse().ToDictionary(); Assert.Equal(Burner().Hash(), other.Hash()); other.Counters[Counters.Kills]++; Assert.NotEqual(Burner().Hash(), other.Hash());
    }

    [Fact]
    public void AProposalIsNeverChangedItself()
    {
        var p = Spell(Woven("field", ("fire", 4, 5), ("dark", 6, 5)), "unique"); var before = JsonSerializer.Serialize(p); Assert.NotNull(Common.Check(p, Burner()).Skill); Assert.Equal(before, JsonSerializer.Serialize(p));
        var h = Habit("advanced", Bonus("damage", 5)); before = JsonSerializer.Serialize(h); Checks.Check(h, Fighter()); Assert.Equal(before, JsonSerializer.Serialize(h));
    }

    // ---- 1 schema -------------------------------------------------------------------------------------------------------

    [Fact]
    public void OnlyKnownPartsAreLetIn()
    {
        Fails(1, "unknown aspect", Spell(Woven("bolt", ("plasma", 3, 2))), Burner()); Fails(1, "unknown shape", Spell(Woven("spiral", ("fire", 3, 2))), Burner()); Fails(1, "energy", Spell(Woven("bolt", ("fire", 3, 9))), Burner());
        Fails(1, "no rule says yet", Spell(Woven("construct", ("fire", 3, 2))), Burner()); Fails(1, "without Vita", Spell(Woven("self", ("fire", 3, 2))), Burner()); Fails(1, "intents", Art("strike", "sever", "sever"), Fighter()); Fails(1, "intents", Art("dance", "sever"), Fighter());
        Fails(1, "one recipe", new() { Name = "Nothing", System = "magic", Tier = "basic" }, Burner()); Fails(1, "nothing raises", Habit("basic", Bonus("luck")), Fighter()); Fails(1, "no price", Habit("unique", new PassivePart { Does = "save", Amount = 1 }), Fighter());
        Fails(1, "weight", Habit("basic", Bonus("damage", double.NaN)), Fighter()); Fails(1, "of its own", Veil(), new() { Race = "human", Generated = 3 });
    }

    [Theory]
    [InlineData("mythic")]
    [InlineData("soul")]
    [InlineData("title")]
    [InlineData("")]
    public void NothingStartsAboveUnique(string tier) => Fails(1, "is no tier", Spell(Woven("bolt", ("fire", 3, 2)), tier), Burner());

    [Fact]
    public void MotesThatDoNothingAreTakenOut()
    {
        var w = Woven("bolt", ("dark", 4, 3)); w.Modifiers = [new() { Kind = "chain", Motes = 2 }, new() { Kind = "homing", Motes = 1 }]; var v = Common.Check(Spell(w), Burner()); Assert.Equal(How.Repaired, Said(v, 1).How); Assert.Empty(v.Skill!.Recipe.Weave!.Modifiers);
        var lightning = Woven("burst", ("fire", 2, 3), ("wind", 2, 3)); lightning.Modifiers = [new() { Kind = "chain", Motes = 1 }]; Assert.Single(Checks.Check(Spell(lightning), Life("human", ("lightning", 300))).Skill!.Recipe.Weave!.Modifiers);
    }

    // ---- 2 laws ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void ARaceOnlyGetsWhatItCanUse()
    {
        Fails(2, "techniques", Art("strike", "sever"), Burner("wisp")); Fails(2, "Core", Veil(), Burner("wisp")); Fails(2, "only spirits", new() { Name = "Pale Song", Flavor = "x", System = "astral", Tier = "advanced", Weave = Woven("burst", ("light", 4, 3)) }, Burner());
        Fails(2, "undead", Spell(Woven("self", ("life", 4, 3))), Burner("skeleton"));
    }

    [Fact]
    public void ARecipeMayNotTakeTheRankOfTheNextTier()
    {
        Fails(2, "rank 2", Spell(Woven("aura", ("fire", 2, 2), ("dark", 2, 2)), "basic"), Burner()); Fails(2, "rank 3", Spell(Woven("field", ("dark", 4, 3))), Burner()); Fails(2, "rank 3", Art("projection", "sever"), Fighter());
        Assert.Equal(4, Checks.Check(Art("projection", "sever", "crush", "pierce"), Life("human", ("ranged", 3000))).Skill?.Derived.RankRequired ?? 4);
    }

    [Fact]
    public void HandWrittenSkillsKeepTheirRanks()
    {
        // The nine compound bolts are Basic on purpose, and wait for magic rank 2, which a compound takes. A recipe that is made up may not do that.
        string[] meant = ["dawn_bolt", "doubt_bolt", "frost_bolt", "magma_bolt", "mire_bolt", "necrotic_bolt", "poison_bolt", "storm_bolt", "thorn_bolt"];
        Assert.Equal(meant, Gauntlet.Ranks(Content).Where(x => !Gauntlet.RankFits(Content, x.Skill.Tier, x.Rank)).Select(x => x.Skill.Id).Order());
        Assert.All(meant, id => Assert.Equal(("basic", 2), (Content.Skills[id].Tier, Content.Magic.RankToWeave(Content.Skills[id].Weave!))));
    }

    // ---- 3 tags ---------------------------------------------------------------------------------------------------------

    [Fact]
    public void TagsFollowFromTheRecipe()
    {
        var p = Spell(Woven("burst", ("fire", 2, 3), ("wind", 2, 3))); p.Tags = ["holy", "fire"]; var v = Checks.Check(p, Life("human", ("lightning", 300), ("fire", 200))); Assert.Equal(How.Repaired, Said(v, 3).How); Assert.Equal(["fire", "lightning", "wind"], v.Skill!.Derived.Tags.Order());
        Assert.Contains("defense", Checks.Check(Spell(Woven("ward", ("dark", 4, 3))), Burner()).Skill!.Derived.Tags);
    }

    // ---- 4 pricing ------------------------------------------------------------------------------------------------------

    [Fact]
    public void TooMuchPowerMovesUpOneTierOrIsCutDown()
    {
        var up = Checks.Check(Spell(Woven("cone", ("fire", 3, 4), ("dark", 1, 4))), Burner()).Skill!; Assert.Equal(("unique", 16.0), (up.Derived.Tier, up.Derived.Power)); Assert.Equal(1500, up.Unlock[0].LifetimeGte);
        var cut = Checks.Check(Linked(Spell(Woven("cone", ("dark", 6, 5)), "unique"), "flame_burst"), Burner()).Skill!; Assert.Equal(("unique", 22.0), (cut.Derived.Tier, cut.Derived.Power));
    }

    [Fact]
    public void TooLittlePowerMovesDownIfTheRankAllowsIt()
    {
        var v = Checks.Check(Linked(Spell(Woven("burst", ("dark", 4, 1)), "unique"), to: "flame_burst"), Burner()); Assert.Equal("basic", v.Skill!.Derived.Tier); Assert.Equal(1, v.Skill.Derived.RankRequired);
        Assert.Equal(8, Checks.Check(Spell(Woven("aura", ("fire", 2, 1), ("dark", 2, 1))), Burner()).Skill!.Recipe.Weave!.Power);   // a compound can't be Basic, so it gets the energy that Advanced begins with
    }

    [Fact]
    public void AWeaveHasFourToTenMotesAndABasicOneHoldsTogether()
    {
        var many = Checks.Check(Spell(Woven("cone", ("dark", 30, 1)), "advanced"), Burner()); Assert.InRange(many.Skill!.Derived.Cost, 4, 10); Fails(4, "hold together", Spell(Woven("bolt", ("dark", 3, 2)), "basic"), Burner());
    }

    [Fact]
    public void ATechniquesTierFollowsFromItsIntents()
    {
        var v = Checks.Check(Art("sweep", "pierce", "steel"), Fighter()); Assert.Equal(("advanced", 14.0, "will"), (v.Skill!.Derived.Tier, v.Skill.Derived.Power, v.Skill.Derived.Pays));
        var p = Art("sweep", "pierce", "steel"); p.Tier = "basic"; Assert.Equal("advanced", Checks.Check(p, Fighter()).Skill!.Derived.Tier);
    }

    [Theory]
    [InlineData("basic", 0.1)]
    [InlineData("advanced", 0.2)]
    [InlineData("unique", 0.3)]
    public void APassiveSharesWhatItsTierAllows(string tier, double most)
    {
        var p = Habit(tier, Bonus("damage", 3), Bonus("takes_less", 1)); if (tier == "unique") p.EvolvesFrom = ["flame_burst"]; if (tier == "basic") p.EvolvesTo = ["berserker"]; var v = Checks.Check(p, Fighter()); var s = v.Skill!; Assert.Equal(most * 0.75, s.Recipe.Passive![0].Amount, 0.001); Assert.Equal(most * 0.25, s.Recipe.Passive[1].Amount, 0.001);
    }

    [Fact]
    public void ATriggerIsWorthNoMoreThanItsShareOfPlainBlows()
    {
        var s = Checks.Check(Habit("advanced", new PassivePart { Does = "trigger", On = "hit", Gives = "damage", Status = "burn", Amount = 900, GapSeconds = 0.1 }), Fighter()).Skill!; var x = s.Recipe.Passive![0]; Assert.Equal(5, x.GapSeconds); Assert.Equal(0.2 * 3 * 5, x.Amount, 0.01);
        var stun = Checks.Check(Habit("advanced", new PassivePart { Does = "trigger", On = "hit", Gives = "status", Status = "stun", Amount = 1 }), Fighter()).Skill!.Recipe.Passive![0]; Assert.Equal(0, stun.Amount); Assert.True(stun.GapSeconds * 0.2 * 3 >= Content.Magic.PriceOf("stun", Spec.Status.Effects["stun"].Seconds));
        var low = Checks.Check(Habit("advanced", new PassivePart { Does = "trigger", On = "low_health", Below = 0.3, Gives = "heal", Amount = 1 }), Life("human", ("healing", 300))).Checks; Assert.DoesNotContain(low, x => x.Number < 7 && x.How == How.Failed);
    }

    // ---- 5 uniqueness ---------------------------------------------------------------------------------------------------

    [Fact]
    public void WhoeverFindsAKnownSkillGetsThatOne()
    {
        var bolt = Checks.Check(Spell(Woven("bolt", ("fire", 3, 2)), "basic"), Burner()); Assert.Equal("ember_bolt", bolt.Existing); Assert.Equal(5, bolt.Checks[^1].Number);
        var knows = Burner(); knows.Skills = ["ember_bolt"]; var again = Checks.Check(Spell(Woven("bolt", ("fire", 3, 2)), "basic"), knows); Assert.Null(again.Existing); Assert.Contains("which this life has", again.Reason);
        Assert.Equal("power_strike", Checks.Check(Art("strike", "crush"), Fighter()).Existing); Assert.Equal("earthshaker", Checks.Check(Art("sweep", "sever", "crush"), Fighter()).Existing);   // one intent more is one part
        Assert.Equal("cinder_veil", new Gauntlet(Content, [Checks.Check(Veil(), Burner()).Skill!]).Check(Spell(Woven("aura", ("fire", 2, 3), ("dark", 2, 2)), name: "Ash Veil"), Burner()).Existing);
    }

    [Fact]
    public void ASkillWithoutAnyRelativeWaitsForOne()
    {
        // The catalog grows, so the test takes out by itself what a bolt of the dark could grow into.
        var bolt = Spell(Woven("bolt", ("dark", 4, 2)), "basic");
        var v = Without(s => s.CatalogTags.Contains("dark")).Check(bolt, Burner()); Assert.False(v.Accepted); Assert.Equal(7, v.Checks[^1].Number); Assert.Contains("one tier away", v.Reason); Assert.Contains("shadow_step", Common.Check(bolt, Burner()).Skill!.Graph.EvolvesTo);
    }

    [Fact]
    public void ASpellOfTheCatalogIsAKnownSkillToo()
    {
        Assert.Equal("flame_burst", Checks.Check(Spell(Woven("burst", ("fire", 4, 3))), Burner()).Existing);
        var chain = Woven("bolt", ("fire", 2, 3), ("wind", 2, 3)); chain.Modifiers = [new() { Kind = "chain", Motes = 1 }]; Assert.Equal("chain_lightning", Checks.Check(Spell(chain), Life("human", ("lightning", 300))).Existing);
    }

    /// <summary>Radiant Burst blinds. A burst like it is the same skill all the same, but a plain cone differs in two parts.</summary>
    [Theory]
    [InlineData("burst", "radiant_burst")]
    [InlineData("cone", null)]
    public void WhetherASkillHoldsItsTargetIsAPartOfIt(string shape, string? same) => Assert.Equal(same, Checks.Check(Spell(Woven(shape, ("light", 4, 3))), Life("human", ("light", 400), ("combat", 200))).Existing);

    /// <summary>Shadow Puppeteer binds whom it hits, so a plain bolt of the dark is another skill. The checks see the whole catalog here.</summary>
    [Fact]
    public void ABoltOfTheDarkIsNotShadowPuppeteer() { Assert.Equal("umbra_bolt", Checks.Check(Spell(Woven("bolt", ("dark", 4, 2)), "basic"), Burner()).Existing); var checks = Without(_ => false); var v = checks.Check(Spell(Woven("bolt", ("dark", 4, 2)), "basic"), Burner()); Assert.Null(v.Existing); Assert.True(checks.Check(Linked(Spell(Woven("bolt", ("dark", 4, 2)), "basic"), to: "flame_burst"), Burner()).Accepted); }

    /// <summary>But for its power, Dawn Herald is the same burst. It is Mythic, so a Basic idea is a skill of its own, and an Advanced one is Radiant Burst.</summary>
    [Fact]
    public void ASmallIdeaDoesNotEndInAMuchRarerSkill()
    {
        var sun = Life("human", ("light", 400), ("combat", 200)); Assert.Null(Checks.Check(Spell(Woven("burst", ("light", 4, 2)), "basic"), sun).Existing); Assert.Equal("radiant_burst", Checks.Check(Spell(Woven("burst", ("light", 4, 3))), sun).Existing);
    }

    /// <summary>Ranger deals and moves more as well, but only in the wild.</summary>
    [Fact]
    public void WhenAPassiveWorksIsAPartOfIt() => Assert.True(Checks.Check(Habit("advanced", Bonus("damage"), Bonus("takes_less")), Fighter()).Accepted);

    [Fact]
    public void TheSameShapeOfAnotherAspectIsAnotherSkill() => Assert.True(Common.Check(Linked(Spell(Woven("bolt", ("dark", 4, 2)), "basic"), to: "flame_burst"), Burner()).Accepted);

    // ---- 6 unlock rule --------------------------------------------------------------------------------------------------

    [Fact]
    public void ARuleOnlyAsksForWhatItsFinderDid()
    {
        var p = Veil(); p.Unlock = [new() { Affinity = "holy" }, new() { Affinity = "fire", CurrentGte = 1 }, new() { Counter = Counters.Kills, Gte = 5000 }, new() { Counter = Counters.Spares, Gte = 3 }, new() { Counter = "dragons_kissed", Gte = 1 }, new() { Distinct = "species", DistinctGte = 1 }, new() { Distinct = "materials", DistinctGte = 9 }, new() { Race = "elf" }];
        var v = Checks.Check(p, Burner()); Assert.Equal(How.Repaired, Said(v, 6).How); var u = v.Skill!.Unlock; Assert.Equal(3, u.Count);
        Assert.Equal(("fire", 150.0), (u[0].Affinity, u[0].CurrentGte)); Assert.Equal((Counters.Kills, 40.0), (u[1].Counter, u[1].Gte)); Assert.Equal(("species", 3), (u[2].Distinct, u[2].DistinctGte));
        var errs = new List<string>(); ContentValidator.CheckRule(errs, "x", [.. u], Content); Assert.Empty(errs);
    }

    [Fact]
    public void ASkillHasToFitTheLifeThatInspiredIt() => Fails(6, "known for", Veil(), Fighter());

    // ---- 7 graph fit ----------------------------------------------------------------------------------------------------

    [Fact]
    public void LinksGoOneTierUpAndWrongOnesAreRepaired()
    {
        var p = Veil(); p.EvolvesFrom = ["ember_touch", "searing_lance", "nothing_like_it"]; p.EvolvesTo = ["ember_touch"]; p.Fuses = ["mend"]; var v = Checks.Check(p, Burner()); Assert.Equal(How.Repaired, Said(v, 7).How); Assert.Equal(["ember_touch"], v.Skill!.Graph.EvolvesFrom); Assert.Empty(v.Skill.Graph.EvolvesTo); Assert.Empty(v.Skill.Graph.Fuses);
        p.EvolvesFrom = []; p.EvolvesTo = []; p.Fuses = ["mend", "ember_bolt"]; Assert.Equal(["mend", "ember_bolt"], Checks.Check(p, Burner()).Skill!.Graph.Fuses);
        p.Fuses = []; var alone = Checks.Check(p, Burner()).Skill!; Assert.Equal("basic", Content.Skills[Assert.Single(alone.Graph.EvolvesFrom)].Tier);
    }

    [Fact]
    public void AChainOfNewSkillsNeverRunsInACircle()
    {
        var first = Checks.Check(Veil(), Burner()).Skill!; var p = Spell(Woven("cone", ("dark", 4, 4)), "unique", "Night Tongue"); p.EvolvesFrom = ["cinder_veil"]; var second = new Gauntlet(Content, [first]).Check(p, Burner()).Skill!; Assert.Equal(["cinder_veil"], second.Graph.EvolvesFrom);
        var back = Spell(Woven("lance", ("dark", 4, 3)), "advanced", "Night Needle"); back.EvolvesTo = [second.Id]; back.Fuses = [second.Id, "mend"]; var third = new Gauntlet(Content, [first, second]).Check(back, Burner()).Skill!; Assert.Equal([second.Id], third.Graph.EvolvesTo); Assert.Empty(third.Graph.Fuses);
    }

    // ---- 8 simulation ---------------------------------------------------------------------------------------------------

    /// <summary>A band so narrow that a passive which does nothing but damage leaves it.</summary>
    private static ContentSet Narrow(bool played) { var c = ContentSet.Load(DataDir); c.Gauntlet.BandPlayed = played; c.Gauntlet.Sparring.Tolerance = -0.08; return c; }

    [Fact]
    public void UntilSomebodyPlayedTheBandLeavingItIsOnlyAWarning()
    {
        Assert.False(Content.Gauntlet.BandPlayed); var p = Habit("advanced", Bonus("damage", 4), Bonus("takes_less")); var v = new Gauntlet(Narrow(false)).Check(p, Fighter()); Assert.Equal(How.Warning, Said(v, 8).How); Assert.Equal(0.16, v.Skill!.Recipe.Passive![0].Amount, 3);
        var played = new Gauntlet(Narrow(true)).Check(p, Fighter()); Assert.Equal(How.Repaired, Said(played, 8).How); Assert.InRange(played.Skill!.Recipe.Passive![0].Amount, 0.08, 0.13);
    }

    // ---- 9 lore and naming ----------------------------------------------------------------------------------------------

    [Fact]
    public void ANameIsNewAndAPersonReadsIt()
    {
        var v = Checks.Check(Spell(Veil().Weave!, name: "  ember   BOLT "), Burner()); Assert.Equal("ember BOLT II", v.Skill!.Name); Assert.Equal("ember_bolt_ii", v.Skill.Id); Assert.Contains("a person has to read", Said(v, 9).Why);
        Fails(9, "made of letters", Spell(Veil().Weave!, name: "<b>Fire</b>"), Burner()); Fails(9, "letters", Spell(Veil().Weave!, name: "Ab"), Burner()); var plain = Veil(); plain.Flavor = " "; Fails(9, "flavor", plain, Burner());
    }

    // ---- 10 interactions ------------------------------------------------------------------------------------------------

    [Fact]
    public void AFreeSkillIsRefusedWhateverTheBandSays()
    {
        var p = new SkillProposal { Name = "Pale Rest", Flavor = "It mends itself.", System = "astral", Tier = "advanced", Weave = Woven("self", ("life", 4, 3)) }; var dryad = Life("dryad", ("life", 400), ("healing", 300)); Assert.True(Checks.Check(p, dryad).Accepted);   // it gives back half of its price at most
        var c = ContentSet.Load(DataDir); c.RaceSkills.Spirit.CastGivesBack = 9; var v = new Gauntlet(c).Check(p, dryad); Assert.False(v.Accepted); Assert.Equal(10, v.Checks[^1].Number); Assert.Contains("gives", v.Reason);
    }

    // ---- asking again ---------------------------------------------------------------------------------------------------

    [Fact]
    public void ARefusedProposalComesBackTwiceWithTheReason()
    {
        var heard = new List<string?>(); var v = Checks.Ask(why => { heard.Add(why); return Spell(Woven("spiral", ("fire", 3, 2))); }, Burner()); Assert.False(v.Accepted); Assert.Equal(3, heard.Count); Assert.Null(heard[0]); Assert.All(heard.Skip(1), w => Assert.Contains("unknown shape", w));
        heard.Clear(); Assert.True(Checks.Ask(why => { heard.Add(why); return why is null ? Spell(Woven("spiral", ("fire", 3, 2))) : Veil(); }, Burner()).Accepted); Assert.Equal(2, heard.Count);
    }

    // ---- everything at once ---------------------------------------------------------------------------------------------

    [Fact]
    public void WhateverIsProposedWhatComesOutKeepsTheLaws()
    {
        // Three hundred proposals out of a fixed seed, good and bad. The first seven checks are quick, so only few run to the end.
        var dice = new Random(7); T Any<T>(IReadOnlyList<T> of) => of[dice.Next(of.Count)]; string[] aspects = [.. Weave.Valence.Keys]; var tags = Content.Tags.Order(StringComparer.Ordinal).ToList(); var proposals = new List<(SkillProposal, Dossier)>();
        for (var i = 0; i < 300; i++)
        {
            var kind = i % 3; var p = new SkillProposal { Name = "Trial " + (char)('A' + i % 26), Flavor = "x", Tier = Any(Content.Gauntlet.Proposals.Tiers), System = kind == 0 ? "magic" : kind == 1 ? "will" : "none" };
            if (kind == 0) p.Weave = Woven(Any(Weave.Anchors.Keys.ToList()), [.. Enumerable.Range(0, dice.Next(1, 4)).Select(_ => (Any(aspects), dice.Next(1, 5), dice.Next(1, 6)))]);
            if (kind == 1) p.Technique = new() { Form = Any(Content.Will.Forms.Keys.ToList()), Intents = [.. Enumerable.Range(0, dice.Next(1, 4)).Select(_ => Any(Content.Will.Intents.Keys.ToList())).Distinct()] };
            if (kind == 2) p.Passive = [.. Enumerable.Range(0, dice.Next(1, 4)).Select(_ => dice.Next(2) == 0 ? Bonus(Any(Content.Gauntlet.Passives.Stats.Keys.ToList()), dice.Next(1, 9)) : new PassivePart { Does = "trigger", On = Any(PassivePart.Causes), Below = 0.3, Gives = Any(PassivePart.Gifts), Status = Any(Spec.Status.Effects.Keys.ToList()), Amount = dice.Next(1, 9) })];
            proposals.Add((p, Life("human", [.. Enumerable.Range(0, 3).Select(_ => Any(tags)).Concat(kind == 0 ? p.Weave!.Aspects : ["melee", "combat", "defense"]).Distinct().Select((t, n) => (t, 100.0 * (n + 1)))])));
        }
        var answers = proposals.AsParallel().AsOrdered().Select(x => Checks.Check(x.Item1, x.Item2)).ToList(); var let = answers.Select(a => a.Skill).OfType<GeneratedSkill>().ToList(); Assert.True(let.Count >= 20, $"only {let.Count}");
        Assert.All(answers.Where(a => !a.Accepted), a => Assert.False(string.IsNullOrEmpty(a.Reason)));
        foreach (var s in let)
        {
            var def = s.Def(Content); var errs = new List<string>(); Assert.Contains(s.Derived.Tier, Content.Gauntlet.Proposals.Tiers); Assert.True(s.Derived.Power <= Spec.PowerBudgets.ForTier(s.Derived.Tier)); Assert.True(Gauntlet.RankFits(Content, s.Derived.Tier, s.Derived.RankRequired) || s.Derived.RankRequired == 0, s.Name);
            if (def.Weave is { } w) { ContentValidator.CheckWeave(errs, def, w, Content); Assert.True(s.Derived.Cost is >= 4 and <= 10); } ContentValidator.CheckRule(errs, s.Id, def.Unlock, Content, gameOnly: def); Assert.Empty(errs);
            Assert.All(s.Recipe.Passive ?? [], x => Assert.True(x.Amount <= Math.Max(Spec.PowerBudgets.PassiveBonusCap[s.Derived.Tier], x.Does == "trigger" ? 22 : 0) && (x.Does != "trigger" || x.GapSeconds >= 5))); Assert.True(s.Graph.EvolvesFrom.Count + s.Graph.EvolvesTo.Count + s.Graph.Fuses.Count > 0); Assert.NotEmpty(s.Interactions.Bucket);
        }
    }

    // ---- skills that people wrote ---------------------------------------------------------------------------------------

    [Fact]
    public void HandWrittenSkillsAreReportedAndNeverChanged()
    {
        string All(ContentSet c) => JsonSerializer.Serialize(new { c.Skills, c.RaceSkills, c.Birthrights, c.Growth }); var c = ContentSet.Load(DataDir); var before = All(c); var found = Gauntlet.Report(c); Checks.Check(Veil(), Burner()); new Gauntlet(c).Check(Veil(), Burner());
        Assert.Equal(before, All(c)); Assert.NotEmpty(found); Assert.DoesNotContain(found, f => f.What == "unknown"); Assert.Equal(found.Select(f => f.Why), Gauntlet.Report(c).Select(f => f.Why));
        Assert.Empty(ContentValidator.Run(c).Errors);   // a finding is no error, so it never stops a build
    }
}
