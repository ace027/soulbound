using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Finding places, evolving in a played life, and what the new forms can do there.</summary>
public class EvolutionTests
{
    private static LiveCombat Start(string race) => new(Content, NewLife(race), Content.Regions["sunfields"], new Random(1));
    private static Foe Weak(string id) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1, MaxHp = 1 };

    /// <summary>One played fight: some blocks, then the foe dies or is left behind.</summary>
    private static void Fight(LiveCombat f, string id, int blocks = 0, bool kill = true)
    {
        var foe = Weak(id); f.Engage(foe);
        for (var i = 0; i < blocks; i++)
        {
            f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.LowerGuard(); f.Advance(Math.Max(0, foe.NextAttack - f.Time) - 0.6); f.RaiseGuard(); f.Advance(0.601); f.FoeStrikes(foe, reaches: true);
        }
        f.LowerGuard(); f.Advance(2);
        while (kill && foe.Alive) { f.StartSwing(); f.SwingLands(foe); f.Advance(0.7); }
        f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp;
    }

    private static void ToTheGate(LiveCombat f, Action<int> fight) { for (var i = 0; f.Life.FormLevel < Evolution.Gate(f.Life); i++) { Assert.True(i < 2000, "never reached the gate"); fight(i); } }
    private static string[] Open(LiveCombat f) => LifeEngine.EvolutionCandidates(f.Life).Select(c => c.Id).ToArray();
    private static LiveCombat AtTheGate(string race, params string[] affinities) { var f = Start(race); foreach (var a in affinities) f.Life.Form[a] = 50; LifeEngine.GainXp(f.Life, 6687); return f; }

    // ---- which forms a played life can reach ---------------------------------

    [Theory]
    [InlineData("human", 0, "")]
    [InlineData("human", 2, "")]
    [InlineData("human", 4, "enlightened")]
    [InlineData("human", 6, "enlightened")]
    [InlineData("elf", 0, "")]
    [InlineData("elf", 4, "wood_elf")]
    [InlineData("elf", 6, "wood_elf")]
    [InlineData("beastfolk", 0, "wildblood")]
    [InlineData("goblin", 0, "hobgoblin")]
    [InlineData("goblin", 4, "hobgoblin,goblin_sneak")]
    [InlineData("slime", 0, "greater_slime")]
    public void AWholeLifeOfFightingAndFindingPlacesOpensTheseForms(string race, int places, string forms)
    {
        var f = Start(race); for (var i = 0; i < places; i++) Assert.NotNull(f.Discover("place " + i));
        ToTheGate(f, i => Fight(f, i % 7 == 6 ? "goblin_raider" : "dire_boar", blocks: 2));
        Assert.Equal(forms, string.Join(',', Open(f)));
    }

    [Fact]
    public void ADwarfWhoBlocksEveryoneAndKillsBoarsAndWispsBecomesAShieldbearer()
    {
        var f = Start("dwarf"); string[] foes = ["dire_boar", "wisp_swarm", "goblin_raider", "bandit", "mimic"];
        ToTheGate(f, i => Fight(f, foes[i % 5], blocks: 8, kill: i % 5 < 2));
        Assert.Equal(["shieldbearer"], Open(f)); Assert.Equal(0, f.Life.Counter(Counters.Discoveries));
    }

    /// <summary>A known gap in the spec, kept here so a change to it is noticed: a kill is worth 5 and a block 1, so killing everyone leaves defense fourth.</summary>
    [Fact]
    public void ADwarfWhoAlsoKillsEveryoneDoesNot()
    {
        var f = Start("dwarf"); string[] foes = ["dire_boar", "wisp_swarm", "goblin_raider", "bandit", "mimic"];
        ToTheGate(f, i => Fight(f, foes[i % 5], blocks: 8));
        Assert.Empty(Open(f));
    }

    [Fact]
    public void EveryRaceOfTheSliceHasABranchThatCanBeReached()
    {
        foreach (var id in Config.Assumed.Slice.Races)
        {
            var race = Content.Races[id]; Assert.Contains(race.Forms, f => f.Stage == 2 && Evolution.CanBeReached(Content, race, f));
        }
        bool Can(string race, string form) => Evolution.CanBeReached(Content, Content.Races[race], Content.Races[race].Forms.Single(f => f.Id == form));
        Assert.True(Can("human", "enlightened")); Assert.True(Can("dwarf", "shieldbearer")); Assert.True(Can("slime", "greater_slime"));
        Assert.True(Can("human", "noble"));   // by talking
        Assert.True(Can("human", "hero"));   // by helping in a raid
        Assert.False(Can("human", "ascetic")); Assert.False(Can("human", "blessed"));   // nobody meditates or tends the wounded yet; the whole list: ReachableDeedsTests
    }

    // ---- places ---------------------------------------------------------------

    [Fact]
    public void APlaceCountsOncePerLifeAndIsTheSimulatorsDiscovery()
    {
        var f = Start("elf"); var sum = f.Discover("old_ruin");
        Assert.True(sum!.Xp > 0); Assert.True(f.Found("old_ruin")); Assert.False(f.Found("mill_hill"));
        Assert.Equal(1, f.Life.Counter(Counters.Discoveries)); Assert.Equal(1, f.Life.SitesFound["sunfields"]);

        var other = NewLife("elf"); LifeEngine.AddEvent(other, Config.Assumed.Bots.ActionTags["explore"], Spec.Affinity.Base["discovery"], 1, "x", Spec.Affinity.Outcome.Success, Content.Regions["sunfields"].DangerTier);
        Assert.Equal(other.Form.OrderBy(t => t.Key, StringComparer.Ordinal), f.Life.Form.OrderBy(t => t.Key, StringComparer.Ordinal));

        var before = (f.Life.XpEarned, f.Life.Form["exploration"]);
        Assert.Null(f.Discover("old_ruin"));
        Assert.Equal(before, (f.Life.XpEarned, f.Life.Form["exploration"])); Assert.Equal(1, f.Life.Counter(Counters.Discoveries));
    }

    [Fact]
    public void ARegionHasOnlySoManyPlaces()
    {
        var f = Start("human"); var most = Config.Assumed.World.DiscoverySitesPerRegion;
        for (var i = 0; i < most; i++) Assert.NotNull(f.Discover("place " + i));
        Assert.Null(f.Discover("one more"));
    }

    [Fact]
    public void NothingIsFoundInAFight() { var f = Start("human"); f.Engage(Weak("dire_boar")); Assert.Null(f.Discover("old_ruin")); Assert.False(f.Found("old_ruin")); }

    // ---- evolving ---------------------------------------------------------------

    [Fact]
    public void EvolvingHealsEndsALingeringHazardAndIsNamedEverywhere()
    {
        var f = AtTheGate("beastfolk", "melee"); f.Life.Hp = 1; f.Life.LingeringDamage = 3;
        Assert.True(f.CanEvolve); Assert.Equal("Beastfolk", Evolution.Name(f.Life));
        Assert.Equal(["melee"], Evolution.Reason(f.Life, f.Life.Race.Forms.Single(x => x.Id == "wildblood")).AnyOf);

        Assert.Equal("wildblood", f.Evolve("wildblood")!.Id);

        Assert.Equal((2, 1, 0d), (f.Life.Stage, f.Life.FormLevel, f.Life.LingeringDamage)); Assert.Equal(LifeEngine.Derive(f.Life).MaxHp, f.Life.Hp);
        Assert.Equal("Wildblood", Evolution.Name(f.Life)); Assert.Equal(["wildblood"], f.Life.FormsTaken); Assert.False(f.CanEvolve);
    }

    [Fact]
    public void OnlyAFormThatQualifiesCanBeTaken()
    {
        var f = AtTheGate("human", "melee"); Assert.False(f.CanEvolve); Assert.Null(f.Evolve("enlightened")); Assert.Null(f.Evolve("sage")); Assert.Null(f.Evolve("nothing"));
        Assert.Equal((1, "human"), (f.Life.Stage, f.Life.FormId));
        var early = Start("beastfolk"); early.Life.Form["melee"] = 50; Assert.Null(early.Evolve("wildblood"));   // the deed without the levels
    }

    [Fact]
    public void NoOneEvolvesInAFightFallenOrOnBorrowedTime()
    {
        var f = AtTheGate("beastfolk", "melee"); f.Engage(Weak("dire_boar")); Assert.False(f.CanEvolve); Assert.Null(f.Evolve("wildblood"));
        f = AtTheGate("beastfolk", "melee"); f.Life.Hp = 0; Assert.Null(f.Evolve("wildblood"));

        f = AtTheGate("beastfolk", "melee"); f.Life.Birthright = new BirthrightState { Id = "borrowed_time" }; f.Life.Hp = 0.01;
        var foe = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 }; f.Engage(foe); f.Advance(foe.NextAttack + 0.001); f.FoeStrikes(foe, reaches: true); Assert.True(f.Borrowing);
        f.Advance(Config.Assumed.LiveCombat.LeaveFightSeconds + 1); Assert.False(f.InFight); Assert.True(f.Borrowing); Assert.Null(f.Evolve("wildblood"));
    }

    [Fact]
    public void ThePageSeesRealProgress()
    {
        var f = Start("slime"); for (var i = 0; i < 3; i++) Fight(f, "dire_boar");
        var next = Evolution.Next(f.Life); Assert.Equal(["greater_slime", "acid_slime", "crystal_slime"], next.Select(n => n.Form.Id));
        var absorbed = next[0].Needs.SelectMany(g => g).First(n => n.What == Counters.Absorbs); Assert.Equal((3d, 50d, false), (absorbed.Have, absorbed.Need, absorbed.Met)); Assert.False(next[0].Met);
        Assert.Equal(10, Evolution.Gate(f.Life));
    }

    // ---- what the new forms do ------------------------------------------------------

    [Fact]
    public void CommonTongueBelongsToTheHobgoblinOnly()
    {
        var mage = Content.Creatures["battlemage"]; var f = AtTheGate("goblin", "combat", "exploration"); Assert.True(mage.AttacksFirst(f.Life));
        f.Evolve("hobgoblin"); Assert.True(Reputation.TownOpen(f.Life)); Assert.False(mage.AttacksFirst(f.Life));
        f = AtTheGate("goblin", "combat", "exploration"); f.Evolve("goblin_sneak"); Assert.False(Reputation.TownOpen(f.Life)); Assert.True(mage.AttacksFirst(f.Life));
        Assert.False(mage.AttacksFirst(NewLife("human")));
    }

    [Fact]
    public void StandFastStopsThePushButNotTheDamage()
    {
        double Blocked(bool shield)
        {
            var f = AtTheGate("dwarf", "defense"); if (shield) { f.Evolve("shieldbearer"); f.Life.FormId = "dwarf"; }   // the same body, so only the skill differs
            Assert.Equal(shield, Evolution.StandsFast(f.Life)); var stats = LifeEngine.Derive(f.Life); f.Life.Hp = stats.MaxHp;
            var foe = new Foe { Def = Content.Creatures["dire_boar"], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9 }; f.Engage(foe); f.Advance(foe.NextAttack - 0.6); f.RaiseGuard(); f.Advance(0.601);
            var blow = f.FoeStrikes(foe, reaches: true)!.Value; Assert.Equal(BlowOutcome.Blocked, blow.Outcome); return blow.Damage;
        }
        Assert.True(Blocked(true) > 0); Assert.True(Blocked(false) > 0);
    }

    [Fact]
    public void HuntFrenzyComesFromAKillAndPasses()
    {
        var slice = Config.Assumed.Slice; var f = AtTheGate("beastfolk", "melee"); Assert.Equal(1, f.MoveMultiplier); Kill(f); Assert.Equal(1, f.MoveMultiplier);   // not before evolving
        f.Advance(60); f.Evolve("wildblood"); Assert.Equal(1, f.MoveMultiplier); Kill(f); Assert.Equal(slice.HuntFrenzySpeed, f.MoveMultiplier);
        f.Advance(slice.HuntFrenzySeconds - 0.8); Assert.Equal(slice.HuntFrenzySpeed, f.MoveMultiplier); f.Advance(1); Assert.Equal(1, f.MoveMultiplier);
        static void Kill(LiveCombat f) { var foe = Weak("dire_boar"); f.Engage(foe); f.StartSwing(); f.SwingLands(foe); Assert.False(foe.Alive); }
    }

    [Fact]
    public void EvolvingKeepsTheSkillBar()
    {
        var f = AtTheGate("beastfolk", "melee"); foreach (var id in new[] { "battle_cry", "power_strike" }) f.Life.Skills[id] = new SkillState { Id = id };
        f.Evolve("wildblood"); Assert.Equal(["battle_cry", "power_strike"], f.SkillBar);
        var foe = Weak("dire_boar"); f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); f.Advance(0.5); Assert.True(f.TechniqueLands(foe) > 0);
    }

    // ---- saving and remembering -----------------------------------------------------

    [Fact]
    public void AnEvolvedLifeIsSavedAndOlderSavesStillKnowTheirForms()
    {
        var f = AtTheGate("goblin", "combat"); f.Evolve("hobgoblin"); var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); var saved = room.ToArray();
        LifeState Read(byte[] b) => SavedLife.Read(Content, new BinaryReader(new MemoryStream(b)));
        Assert.Equal(["hobgoblin"], Read(saved).FormsTaken); Assert.Equal("Hobgoblin", Evolution.Name(Read(saved)));
        var older = saved[..^(4 + 1 + "hobgoblin".Length + 1)]; older[0] = 2; Assert.Equal(["hobgoblin"], Read(older).FormsTaken); Assert.True(Reputation.TownOpen(Read(older)));
    }

    [Fact]
    public void EveryFormOfTheSliceSaysWhatItsSkillDoesHere()
    {
        foreach (var race in Config.Assumed.Slice.Races.Select(id => Content.Races[id]))
            foreach (var form in race.Forms.Where(x => x.Stage == 2 && Evolution.CanBeReached(Content, race, x))) Assert.True(Content.Strings.ContainsKey($"form.{form.Id}.now"), form.Id);
    }
}
