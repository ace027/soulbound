namespace Soulbound.Rules.Tests;

/// <summary>Skill growth in a played life: what a skill becomes, what stays of the old one, sleep, and the spells that Ember Touch and Light Flare grow into.</summary>
public class LiveGrowthTests
{
    private static ContentSet Content => TestData.Content;

    /// <summary>Creatures on a line: each stands so many meters along it, and the player too.</summary>
    private sealed class Line : Dictionary<Foe, double>, IWhereabouts
    {
        public double Player { get; set; }
        public (double X, double Y, double Z) Me => (Player, 0, 0);
        public (double X, double Y, double Z) At(Foe foe) => (this.GetValueOrDefault(foe), 0, 0);
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Math.Abs(p.Value - place.X) <= meters).OrderBy(p => Math.Abs(p.Value - place.X)).Select(p => p.Key);
    }

    private static LiveCombat New(params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3)) { Ground = new Line() };
    }
    private static Line Ground(LiveCombat f) => (Line)f.Ground!;
    private static Foe Put(LiveCombat f, double at, string kind = "dire_boar")
    {
        var it = Combat.MakeFoe(Content, Content.Creatures[kind], 1); var foe = new Foe { Def = it.Def, Level = 1, Lf = it.Lf, Hp = it.Hp * 100, MaxHp = it.MaxHp * 100, Armor = it.Armor };
        Ground(f)[foe] = at; return foe;
    }
    private static double Lost(Foe foe) => foe.MaxHp - foe.Hp;
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.05) { f.Life.Motes = f.MaxMotes; f.Advance(0.05); } }
    /// <summary>Weave a grown spell to its end.</summary>
    private static Bolt Cast(LiveCombat f, string id) { f.Life.Motes = f.MaxMotes; Assert.Equal(SkillUse.Started, f.StartSkill(id, [])); Wait(f, 0.5); var bolt = f.Release(); Assert.NotNull(bolt); return bolt; }
    private static void Master(LifeState l, string id) => l.Skills[id] = new SkillState { Id = id, Points = 1e6, Level = 10 };

    // ---- growing ------------------------------------------------------------------------------

    [Theory]
    [InlineData(5, 1, 1, "flame_burst")]
    [InlineData(1, 5, 1, "searing_lance")]
    [InlineData(1, 1, 5, "ember_trail")]
    public void APlayedSkillGrowsTheWayItWasUsedAndTakesItsPlace(int group, int single, int fleeing, string into)
    {
        var f = New("ember_bolt", "power_strike"); var l = f.Life; Master(l, "ember_touch"); l.Skills["counterblow"] = new SkillState { Id = "counterblow" }; var s = l.Skills["ember_touch"]; s.UsesGroup = group; s.UsesSingle = single; s.UsesFleeing = fleeing;
        var place = f.SkillBar.ToList().IndexOf("ember_touch"); Assert.True(place >= 0);
        Assert.Equal(new NextStep("ember_touch", into, Waits.Rank, 2), f.GrowsInto("ember_touch")); Assert.Empty(LifeEngine.EvolveSkills(l));   // 11 points of mastery: rank 1
        l.Skills["ember_bolt"].Level = 10; Assert.Equal(Waits.Nothing, f.GrowsInto("ember_touch")!.Waits); var rank = LifeEngine.Rank(l, "magic");
        Assert.Equal([into], LifeEngine.EvolveSkills(l)); Assert.False(l.Skills.ContainsKey("ember_touch")); Assert.True(LifeEngine.Knows(l, "ember_touch")); Assert.Equal(into, f.SkillBar[place]);
        Assert.True(LifeEngine.Rank(l, "magic") >= rank); Assert.DoesNotContain("ember_touch", LifeEngine.CheckUnlocks(l)); Assert.False(f.Weave("ember_touch"));
    }

    /// <summary>From the first use to the end by play alone, with the magic rank asked for: two alike at a time, another kind each time, one spell after the other. Ten mastery in one spell aren't rank 2, so a second one has to grow with it.
    /// Practice on the same kind in the same land teaches less each time. In three lands, 30 kinds in each take 86 fights and 20 kinds 356. With 12 kinds 3,000 fights aren't enough.</summary>
    [Theory]
    [InlineData(12, false)]
    [InlineData(20, true)]
    [InlineData(30, true)]
    public void ASkillGrowsByPlayAlone(int kinds, bool grows)
    {
        var f = New("ember_touch", "ember_bolt"); var l = f.Life; var casts = new Dictionary<string, int> { ["ember_touch"] = 0, ["ember_bolt"] = 0 }; var fights = 0;
        var met = Content.Creatures.Values.Where(c => c.Tier is "lesser" or "common" or "elite" && !c.Id.StartsWith("townsperson")).OrderBy(c => c.Tier == "lesser" ? 0 : c.Tier == "common" ? 1 : 2).ThenBy(c => c.Id, StringComparer.Ordinal).Take(kinds).ToArray();
        string[] lands = ["sunfields", "ashlands", "frostreach"];
        for (; fights < 400 && l.Skills.ContainsKey("ember_touch"); fights++)
        {
            f.Enter(Content.Regions[lands[fights / met.Length % 3]]); var def = met[fights % met.Length]; Foe[] pair = [Combat.MakeFoe(Content, def, l.LifeLevel), Combat.MakeFoe(Content, def, l.LifeLevel)]; foreach (var b in pair) f.Engage(b);
            for (var turn = 0; pair.FirstOrDefault(b => b.Alive && !b.GaveUp) is { } foe && turn < 200; turn++)
            {
                l.Hp = LifeEngine.Derive(l).MaxHp; l.Motes = f.MaxMotes; var id = casts["ember_touch"] <= casts["ember_bolt"] ? "ember_touch" : "ember_bolt"; if (f.StartSkill(id, [foe]) != SkillUse.Started) { f.Advance(0.5); continue; }
                casts[id]++; f.Advance(0.36); if (id == "ember_bolt") { if (f.Release() is { } bolt) f.BoltLands(bolt, foe); } else f.TechniqueLands(foe); f.Advance(1.2);
            }
            for (var i = 0; i < 60 && f.InFight; i++) f.Advance(0.5);
        }
        if (!grows) { Assert.InRange(l.Skills["ember_touch"].Level, 4, 9); return; }
        Assert.True(l.Skills.ContainsKey("flame_burst"), $"mastery {l.Skills["ember_bolt"].Level} after {fights} fights"); Assert.True(LifeEngine.Rank(l, "magic") >= 2); Assert.InRange(casts["ember_touch"], 400, 2500);
    }

    [Fact]
    public void PracticeInAnotherRegionIsNewAgain()
    {
        var l = TestData.NewLife(); l.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; double Learns(string kind, string region) { var had = l.Skills["ember_bolt"].Points; LifeEngine.PracticeOn(l, "ember_bolt", kind, region, 6); return (l.Skills["ember_bolt"].Points - had) / l.DepthMultiplier; }
        Assert.Equal(6, Learns("dire_boar", "sunfields"), 9); Assert.Equal(3, Learns("dire_boar", "sunfields"), 9); Assert.Equal(6, Learns("dire_boar", "ashlands"), 9); Assert.Equal(6, Learns("goblin_raider", "sunfields"), 9); Assert.Equal(2, Learns("dire_boar", "sunfields"), 9);
    }

    [Fact]
    public void AChosenPlaceOnTheBarGoesToTheNewSkill()
    {
        var f = New("ember_bolt", "power_strike", "counterblow"); var l = f.Life; Master(l, "light_flare"); l.Skills["ember_bolt"].Level = 10; Assert.True(f.Arrange("light_flare", 0)); Assert.Equal("light_flare", f.SkillBar[0]);
        Assert.Equal(["radiant_burst"], LifeEngine.EvolveSkills(l)); Assert.Equal("radiant_burst", f.SkillBar[0]); Assert.Equal(3, f.SkillBar.Count);
    }

    /// <summary>Power Strike becomes Executioner, which is never pressed. That takes a skill off the bar, so it waits for a yes.</summary>
    [Fact]
    public void ASkillThatWouldLeaveTheBarAsksFirst()
    {
        var f = New("ember_bolt", "battle_cry"); var l = f.Life; Master(l, "power_strike"); l.Skills["battle_cry"].Level = 10; l.Growth.Finishers["power_strike"] = 5; l.BarOrder.AddRange(["power_strike", "battle_cry", "ember_bolt"]); var rank = LifeEngine.Rank(l, "will");
        Assert.Equal(new NextStep("power_strike", "executioner", Waits.Choice, f.GrowsInto("power_strike")!.RankNeeded), f.GrowsInto("power_strike")); for (var i = 0; i < 3; i++) Assert.Empty(LifeEngine.EvolveSkills(l));
        Assert.Equal("executioner", Assert.Single(f.Growth.NewOffers()).To); Assert.Empty(f.Growth.NewOffers()); Assert.Equal("power_strike", Assert.Single(f.Growth.Offers()).From);   // told once, open for good
        using var room = new MemoryStream(); using (var w = new BinaryWriter(room, System.Text.Encoding.UTF8, true)) SavedLife.Write(l, w); var back = SavedGame.LifeFrom(Content, room.ToArray()); Assert.Empty(new SkillGrowth(back, back.Growth).NewOffers()); Assert.Single(new SkillGrowth(back, back.Growth).Offers());
        var foe = Put(f, 1); f.Engage(foe); Assert.Null(f.Grow("power_strike")); Assert.Null(New("power_strike").Grow("power_strike")); foe.Hp = 0; f = new LiveCombat(Content, l, Content.Regions["sunfields"], new Random(3)) { Ground = new Line() };
        Assert.Null(f.Grow("battle_cry")); Assert.Equal("executioner", f.Grow("power_strike")); Assert.Equal(["battle_cry", "ember_bolt"], f.SkillBar); Assert.True(LifeEngine.IsActive(l, "executioner")); Assert.True(LifeEngine.Knows(l, "power_strike")); Assert.True(LifeEngine.Rank(l, "will") >= rank);
        Assert.Null(f.Grow("power_strike")); Assert.Empty(f.Growth.Offers()); Assert.DoesNotContain("power_strike", l.BarOrder);
    }

    /// <summary>The rule goes by what a skill is, not by its name. A skill that stays one to press grows by itself, and so does one that never was.</summary>
    [Fact]
    public void OnlyAStepOffTheBarNeedsAYes()
    {
        var g = New().Growth; var asks = Content.Growth.Evolutions.Where(e => Content.Skills.ContainsKey(e.From) && Content.Skills.ContainsKey(e.To) && g.NeedsYes(e.From, e.To)).Select(e => (e.From, e.To)).ToList(); Assert.Equal([("power_strike", "executioner")], asks);
        Assert.False(g.NeedsYes("ember_touch", "flame_burst")); Assert.False(g.NeedsYes("stone_skin", "iron_body"));
    }

    /// <summary>A life from before this rule keeps what it has.</summary>
    [Fact]
    public void WhoeverHoldsExecutionerKeepsIt()
    {
        var f = New("executioner"); f.Life.Growth.UsedUp["power_strike"] = new(10, "executioner"); Assert.Empty(f.Growth.Offers()); Assert.Empty(LifeEngine.EvolveSkills(f.Life)); Assert.True(f.Life.Skills.ContainsKey("executioner"));
    }

    [Fact]
    public void ALifeKeepsWhatItsSkillsGrewInto()
    {
        var f = New("ember_bolt", "tide_bolt"); var l = f.Life; Master(l, "ember_touch"); l.Skills["ember_touch"].UsesGroup = 3; l.Skills["ember_bolt"].Level = 10; l.Growth.Finishers["ember_bolt"] = 4; l.Growth.RankDeeds.Add("magic"); LifeEngine.EvolveSkills(l); Assert.True(f.Sleep("tide_bolt", true));
        var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room));
        Assert.Equivalent(l.Growth, back.Growth, strict: true); Assert.Equal(new UsedUp(10, "flame_burst"), back.Growth.UsedUp["ember_touch"]); Assert.Equal(l.Skills.Keys, back.Skills.Keys);
    }

    /// <summary>Two lives written by the version before this one (life format 15). In one of them Ember Touch had grown already.</summary>
    [Fact]
    public void ALifeFromBeforeRemembersWhatItSpent()
    {
        LifeState Old(string name) => SavedGame.Read(Content, File.ReadAllBytes(Path.Combine(TestData.DataDir, "..", "tests", "Soulbound.Rules.Tests", "saves", name))).Life!;
        var grown = Old("soul-14-flame-burst.sav"); Assert.True(grown.Skills.ContainsKey("flame_burst")); Assert.Equal(new UsedUp(10, "flame_burst"), Assert.Single(grown.Growth.UsedUp).Value); Assert.True(LifeEngine.Knows(grown, "ember_touch"));
        grown.Current["fire"] = 1000; Assert.DoesNotContain("ember_touch", LifeEngine.CheckUnlocks(grown)); Assert.Equal(20, LifeEngine.RankPoints(grown, "magic") - grown.Skills["flame_burst"].Level);
        var plain = Old("soul-14-ember-touch.sav"); Assert.True(plain.Skills.ContainsKey("ember_touch")); Assert.Empty(plain.Growth.UsedUp); Assert.Empty(plain.Growth.Asleep);
        _ = new LiveCombat(Content, plain, Content.Regions["sunfields"], new Random(1)); Assert.Equal(["flame_burst", "radiant_burst"], LifeEngine.EvolveSkills(plain).Order()); Assert.Equal(["radiant_burst", "flame_burst"], plain.BarOrder);
    }

    [Fact]
    public void ASkillAsleepIsOffTheBarAndOnlyPeaceChangesThat()
    {
        var f = New("ember_bolt", "tide_bolt"); Assert.True(f.Sleep("ember_bolt", true)); Assert.Equal(["tide_bolt"], f.SkillBar); Assert.Equal(SkillUse.NotKnown, f.StartSkill("ember_bolt", [])); Assert.False(LifeEngine.IsActive(f.Life, "ember_bolt"));
        var foe = Put(f, 1); f.Engage(foe); Assert.False(f.Sleep("ember_bolt", false)); Assert.False(f.Sleep("tide_bolt", true));
        f = New("ember_bolt"); f.Sleep("ember_bolt", true); Assert.True(f.Sleep("ember_bolt", false)); Assert.Equal(["ember_bolt"], f.SkillBar); Assert.False(f.Sleep("ember_bolt", false));
    }

    // ---- the grown spells -----------------------------------------------------------------------

    [Fact]
    public void SearingLanceGoesOnThroughWhoeverItHits()
    {
        var f = New("searing_lance"); var a = Put(f, 3); var b = Put(f, 6); var bolt = Cast(f, "searing_lance"); Assert.True(bolt.Through);
        var first = f.BoltLands(bolt, a); Assert.True(first > 0); Assert.True(bolt.Passed(a)); Assert.False(bolt.Passed(b)); Assert.Equal(0, f.BoltLands(bolt, a));
        var second = f.BoltLands(bolt, b); Assert.InRange(second / first, Content.RaceSkills.AreaShare * 0.8, Content.RaceSkills.AreaShare * 1.25);
        Assert.Contains("burn", f.Ails(a)); Assert.Contains("burn", f.Ails(b)); Assert.Equal("fire", f.MarkOn(b));
    }

    [Fact]
    public void FlameBurstReachesFourMetersAroundWhereItLands()
    {
        var f = New("flame_burst"); var a = Put(f, 10); var near = Put(f, 13.5); var far = Put(f, 15); var hurt = new List<Foe>(); f.Burst += (foe, what, _) => { Assert.Equal("flame_burst", what); hurt.Add(foe); };
        var bolt = Cast(f, "flame_burst"); Assert.True(f.BoltLands(bolt, a) > 0); Assert.Equal([near], hurt); Assert.Equal(0, Lost(far)); Assert.InRange(Lost(near) / Lost(a), 0.8, 1.25); Assert.Contains("burn", f.Ails(near));
        Assert.False(f.BoltEnds(bolt, (15, 0, 0)));   // it has burst already

        f = New("flame_burst"); a = Put(f, 10); far = Put(f, 20); bolt = Cast(f, "flame_burst"); Assert.True(f.BoltEnds(bolt, (12, 0, 0))); Assert.True(Lost(a) > 0); Assert.Equal(0, Lost(far)); Assert.Equal(0, f.BoltLands(bolt, far));
    }

    [Fact]
    public void RadiantBurstBlindsEveryoneNearAndBurnsTheUndead()
    {
        var f = New("radiant_burst"); Assert.Equal(6, f.ReachOf("radiant_burst")); var a = Put(f, 1); var b = Put(f, 5); f.Life.Motes = f.MaxMotes; Assert.Equal(SkillUse.NoTarget, f.StartSkill("radiant_burst", [])); Assert.Equal(SkillUse.Started, f.StartSkill("radiant_burst", [a, b]));
        Assert.All([a, b], x => { Assert.True(Lost(x) > 0); Assert.Contains("blind", f.Ails(x)); Assert.Equal("light", f.MarkOn(x)); });
        Assert.Equal(1.5, f.Grown("radiant_burst")!.Hit.Against(["undead"])); Assert.Equal(1, f.Grown("radiant_burst")!.Hit.Against(["beast"]));
    }

    [Fact]
    public void EmberTrailLiesBehindARunnerAndBurnsEachFoeOnce()
    {
        var f = New("ember_trail"); var g = Ground(f); g.Player = 0; f.Life.Motes = f.MaxMotes; Assert.Equal(SkillUse.Started, f.StartSkill("ember_trail", []));
        for (var i = 0; i < 40; i++) { g.Player += 0.25; f.Advance(0.05); }   // 10 meters in 2 seconds
        Assert.InRange(f.Patches.Count, 6, 8); Assert.All(f.Patches, p => Assert.True(f.IsTrail(p)));
        var foe = Put(f, 5); Wait(f, 0.1); Assert.Contains("burn", f.Ails(foe)); var power = foe.Ailing!.Running["burn"].Left; Assert.Contains(foe, f.Foes);
        g[foe] = 8; Wait(f, 0.1); Assert.True(foe.Ailing!.Running["burn"].Left <= power);   // the next piece does nothing more

        var bytes = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = new LiveCombat(Content, f.Life, f.Region, new Random(3)) { Ground = g }; Keeper.Load(Content, bytes, SavedGame.PlayFormat, back.Keep);
        Assert.Equal(f.Patches.Count, back.Patches.Count); Assert.Equal(f.TrailSecondsLeft, back.TrailSecondsLeft); Assert.Equal(bytes, Keeper.Save(Content, SavedGame.PlayFormat, back.Keep)); Assert.All(back.Patches, p => Assert.Same(back.Patches[0].Met, p.Met));
        Wait(f, 6.5); Assert.Empty(f.Patches);
    }

    [Fact]
    public void AGrownSpellCostsItsMotes()
    {
        var f = New("flame_burst"); foreach (var (id, motes) in new[] { ("flame_burst", 0), ("searing_lance", 0), ("ember_trail", 0), ("radiant_burst", 0) }) { Assert.Equal(Content.GeneralSkills.ById[id].Weave!.Cost + motes, f.MoteCost(id)); Assert.InRange(f.StabilityOf(id), 0.5, 1); }
        Assert.Equal(["ember_bolt"], f.Weavable.Where(s => s.Id is "ember_bolt" or "flame_burst" or "searing_lance").Select(s => s.Id));   // a grown spell can't be learned by hand
    }

    // ---- light against dark ----------------------------------------------------------------------

    private static double Average(string spell, params string[] knows) { double all = 0; for (var i = 0; i < 40; i++) { var f = New([spell, .. knows]); all += f.BoltLands(new Bolt(Content.Skills[spell]), Put(f, 0)); } return all / 40; }

    [Fact]
    public void TheThreeDarkBoltsDoWhatTheyShould()
    {
        var f = New("umbra_bolt"); Assert.Equal(1, f.RankToWeave("umbra_bolt")); Assert.Equal(2, f.RankToWeave("necrotic_bolt")); Assert.Equal(2, f.RankToWeave("poison_bolt")); Assert.All(["umbra_bolt", "necrotic_bolt", "poison_bolt"], id => Assert.Equal(1, f.StabilityOf(id)));
        var foe = Put(f, 0); f.BoltLands(new Bolt(Content.Skills["umbra_bolt"]), foe); Assert.Equal("dark", f.MarkOn(foe)); Assert.Empty(f.Ails(foe));
        f = New("necrotic_bolt"); foe = Put(f, 0); f.Life.Hp = 10; var damage = f.BoltLands(new Bolt(Content.Skills["necrotic_bolt"]), foe); Assert.Equal(10 + damage / 4, f.Life.Hp, 6);
        f = New("poison_bolt"); foe = Put(f, 0); f.BoltLands(new Bolt(Content.Skills["poison_bolt"]), foe); Assert.Equal(["poison"], f.Ails(foe));
        Assert.Equal(0.75, Average("necrotic_bolt") / Average("umbra_bolt"), 1); Assert.Equal(0.5, Average("poison_bolt") / Average("umbra_bolt"), 1);
    }

    [Fact]
    public void LightAndDarkSpellsHaveHalfTheirStrengthUntilOneSideSleeps()
    {
        Assert.Equal(0.5, Average("umbra_bolt", "radiant_bolt") / Average("umbra_bolt"), 1); Assert.Equal(1, Average("ember_bolt", "radiant_bolt", "umbra_bolt") / Average("ember_bolt"), 1);
        var f = New("umbra_bolt", "radiant_bolt", "light_flare", "ember_bolt"); Assert.Equal([0.5, 0.5, 0.5, 1], new[] { "umbra_bolt", "radiant_bolt", "light_flare", "ember_bolt" }.Select(f.StrengthOf)); Assert.Single(f.Growth.Clashes());
        f.Sleep("umbra_bolt", true); Assert.Equal(1, f.StrengthOf("radiant_bolt")); Assert.Empty(f.Growth.Clashes()); f.Sleep("umbra_bolt", false); Assert.Equal(0.5, f.StrengthOf("radiant_bolt"));
        Assert.True(f.Clashing("radiant_bolt")); f = New("radiant_bolt"); Assert.True(f.Clashing("umbra_bolt")); Assert.True(f.Clashing("necrotic_bolt")); Assert.False(f.Clashing("tide_bolt"));
        f = New("tide_bolt"); Assert.False(f.Clashing("umbra_bolt"));
    }

    // ---- the simulator's two switches --------------------------------------------------------------

    [Fact]
    public void TheSimulatorKeepsItsOwnRuleUntilASwitchIsOn()
    {
        var c = ContentSet.Load(TestData.DataDir); var l = LifeEngine.Create(c, c.Races["human"], 0); Master(l, "ember_touch"); l.Skills["ember_touch"].UsesGroup = 1; Assert.False(l.Played);
        c.Config.Assumed.Trials.GrowthNeedsRank = true; Assert.Empty(LifeEngine.EvolveSkills(l)); c.Config.Assumed.Trials.GrowthNeedsRank = false;
        Assert.Equal(["flame_burst"], LifeEngine.EvolveSkills(l)); Assert.Empty(l.Growth.UsedUp);
        l = LifeEngine.Create(c, c.Races["human"], 0); Master(l, "ember_touch"); l.Skills["ember_touch"].UsesGroup = 1; c.Config.Assumed.Trials.GrowthKeepsRank = true; LifeEngine.EvolveSkills(l); Assert.Equal(new UsedUp(10, "flame_burst"), l.Growth.UsedUp["ember_touch"]);
    }
}
