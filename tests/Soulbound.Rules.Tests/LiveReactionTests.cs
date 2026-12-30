namespace Soulbound.Rules.Tests;

/// <summary>Compounds and reactions in a played fight: marks on creatures, what two elements do together, whom that reaches, and casts that go wrong.</summary>
public class LiveReactionTests
{
    private static ContentSet Content => TestData.Content;

    /// <summary>Creatures on a line: each stands so many meters along it.</summary>
    private sealed class Line : Dictionary<Foe, double>, IWhereabouts
    {
        public HashSet<Foe> Calm { get; } = [];
        public (double X, double Y, double Z) Me { get; set; }
        public (double X, double Y, double Z) At(Foe foe) => (this[foe], 0, 0);
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Math.Abs(p.Value - place.X) <= meters && !Calm.Contains(p.Key)).OrderBy(p => Math.Abs(p.Value - place.X)).Select(p => p.Key);
    }

    private static LiveCombat New(params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(3)) { Ground = new Line() };
    }
    private static Foe Put(LiveCombat f, double at, string kind = "dire_boar", double toughness = 100)
    {
        var it = Combat.MakeFoe(Content, Content.Creatures[kind], 1); var foe = new Foe { Def = it.Def, Level = 1, Lf = it.Lf, Hp = it.Hp * toughness, MaxHp = it.MaxHp * toughness, Armor = it.Armor };
        ((Line)f.Ground!)[foe] = at; return foe;
    }
    private static double Hit(LiveCombat f, string spell, Foe foe) => f.BoltLands(new Bolt(Content.Skills[spell]), foe);
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.05) f.Advance(0.05); }

    [Theory]
    [InlineData("ember_bolt", "gale_bolt", "wildfire")]
    [InlineData("ember_bolt", "tide_bolt", "steam")]
    [InlineData("ember_bolt", "stone_bolt", "magma")]
    [InlineData("tide_bolt", "stone_bolt", "mire")]
    [InlineData("tide_bolt", "gale_bolt", "chill")]
    [InlineData("stone_bolt", "gale_bolt", "sandstorm")]
    [InlineData("thorn_bolt", "stone_bolt", "overgrowth")]
    public void TwoElementsReactInEitherOrder(string one, string other, string reaction)
    {
        foreach (var (first, second) in new[] { (one, other), (other, one) })
        {
            var f = New(); var foe = Put(f, 0); var came = new List<string>(); f.Reacted += (who, id) => { Assert.Same(foe, who); came.Add(id); };
            Hit(f, first, foe); Assert.Equal(Content.Skills[first].Aspect, f.MarkOn(foe)); Assert.Empty(came);
            Wait(f, 0.5); Hit(f, second, foe); Assert.Equal([reaction], came); Assert.Null(f.MarkOn(foe));
        }
    }

    [Fact]
    public void AMarkFadesAndABodyIsSafeForTwoSeconds()
    {
        var f = New(); var foe = Put(f, 0); var came = 0; f.Reacted += (_, _) => came++;
        Hit(f, "stone_bolt", foe); Wait(f, 3.1); Assert.Null(f.MarkOn(foe)); Hit(f, "tide_bolt", foe); Assert.Equal(0, came);
        Hit(f, "stone_bolt", foe); Assert.Equal(1, came); Hit(f, "tide_bolt", foe); Hit(f, "stone_bolt", foe); Assert.Equal(1, came);   // too soon
        Assert.Equal("earth", f.MarkOn(foe)); Wait(f, 2.1); Hit(f, "tide_bolt", foe); Assert.Equal(2, came);
    }

    [Fact]
    public void WildfireReachesThoseNearByButNobodyCalm()
    {
        var f = New(); var foe = Put(f, 0); var near = Put(f, 4); var far = Put(f, 6); var calm = Put(f, 2); ((Line)f.Ground!).Calm.Add(calm);
        Hit(f, "gale_bolt", foe); Hit(f, "ember_bolt", foe);
        Assert.True(f.Burning(near)); Assert.Contains(near, f.Foes); Assert.False(f.Burning(far)); Assert.False(f.Burning(calm)); Assert.DoesNotContain(calm, f.Foes);
        var hp = near.Hp; Wait(f, 5); Assert.True(near.Hp < hp);
    }

    [Fact]
    public void WithThePeacefulVowAReactionOnlyReachesThoseWhoFightAlready()
    {
        var f = New(); f.Life.VowKeeper = true; var foe = Put(f, 0); var bystander = Put(f, 3); var fighting = Put(f, 4); f.Engage(fighting);
        Hit(f, "gale_bolt", foe); Hit(f, "ember_bolt", foe); Assert.False(f.Burning(bystander)); Assert.True(f.Burning(fighting));
    }

    [Fact]
    public void SteamHidesThePlayerShorterEachTime()
    {
        var f = New(); var foe = Put(f, 0); var near = Put(f, 2); var lasted = new List<double>();
        for (var n = 0; n < 5; n++)
        {
            Hit(f, "ember_bolt", foe); Hit(f, "tide_bolt", foe); var t = 0.0; while (f.Blinded(foe)) { f.Advance(0.05); t += 0.05; }
            lasted.Add(Math.Round(t, 1)); if (n == 0) Assert.False(f.Sees(near) && f.Blinded(near)); Assert.False(f.Burning(foe)); Wait(f, Math.Max(0, 3.2 - t));
        }
        Assert.InRange(lasted[0], 2.9, 4.0); Assert.InRange(lasted[1], lasted[0] / 2 - 0.1, lasted[0] / 2 + 0.1); Assert.InRange(lasted[2], lasted[0] / 4 - 0.1, lasted[0] / 4 + 0.1); Assert.Equal([0, 0], lasted[3..]);
        Wait(f, 15); Hit(f, "ember_bolt", foe); Hit(f, "tide_bolt", foe); Assert.True(f.Blinded(foe));
    }

    [Fact]
    public void WhoeverStepsIntoACloudOrOntoBurningGroundLaterFeelsItToo()
    {
        var f = New(); var foe = Put(f, 0); var late = Put(f, 20); f.Engage(late); Hit(f, "ember_bolt", foe); Hit(f, "tide_bolt", foe); Assert.False(f.Blinded(late));
        ((Line)f.Ground!)[late] = 1; Wait(f, 0.5); Assert.True(f.Blinded(late)); Wait(f, 5); Assert.False(f.Blinded(late)); Assert.Empty(f.Patches);

        f = New(); foe = Put(f, 0); late = Put(f, 20); f.Engage(late); Hit(f, "ember_bolt", foe); Hit(f, "stone_bolt", foe); Assert.Single(f.Patches); Assert.False(f.Burning(late));
        ((Line)f.Ground!)[late] = 1; Wait(f, 0.2); Assert.True(f.Burning(late)); Assert.Contains("slow", f.Ails(late)); Assert.Null(f.MarkOn(late));
        var burned = 0; f.Harmed += (who, id, _) => { if (who == late && id == "burn") burned++; }; Wait(f, 8); Assert.Equal(4, burned); Assert.Empty(f.Patches);   // once for each patch
    }

    [Fact]
    public void AReactionIsWorthAtMostHalfItsHitAndNeverSetsOffAnother()
    {
        var f = New(); var foe = Put(f, 0); foe.Marks = null; var burst = 0.0; f.Burst += (_, id, damage) => { Assert.Equal("fracture_burst", id); burst += damage; };
        // Radiance on Umbra: there is no Umbra bolt yet, so the mark is laid by hand
        f.Engage(foe); foe.Marks = new Marks(); foe.Marks.Hit(Content, new Ailing(), "dark", 8, f.Time); var hit = Hit(f, "radiant_bolt", foe);
        Assert.InRange(burst / hit, 0.35, 0.65);
        f = New(); foe = Put(f, 0); Hit(f, "gale_bolt", foe); Hit(f, "ember_bolt", foe); Wait(f, 2.2); var came = 0; f.Reacted += (_, _) => came++; Hit(f, "tide_bolt", foe); Assert.Equal(0, came);   // Wildfire's burn is no mark
    }

    [Fact]
    public void ACreatureKilledByAReactionIsThePlayersKill()
    {
        var f = New(); var foe = Put(f, 0); var weak = Put(f, 1, "forest_wolf", 0.001); f.Engage(weak); f.Advance(0.1);
        foe.Marks = new Marks(); foe.Marks.Hit(Content, new Ailing(), "dark", 8, f.Time); Hit(f, "radiant_bolt", foe); Assert.False(weak.Alive);
        foe.Hp = 0.0001; Hit(f, "radiant_bolt", foe); EncounterSummary? end = null; for (var i = 0; i < 100 && end is null; i++) end = f.Advance(0.05); Assert.Equal(2, end!.Kills);
    }

    [Fact]
    public void EachCompoundDoesWhatItsPageSays()
    {
        double Damage(string id, string kind = "dire_boar") { double all = 0; for (var i = 0; i < 40; i++) { var f = New(); var foe = Put(f, 0, kind); all += Hit(f, id, foe); } return all / 40; }
        (string, string)[] leaves = [("magma_bolt", "burn"), ("frost_bolt", "slow"), ("mire_bolt", "heavy_slow"), ("thorn_bolt", "bind"), ("doubt_bolt", "weaken")];
        foreach (var (id, effect) in leaves) { var f = New(); var foe = Put(f, 0); Hit(f, id, foe); Assert.Equal([effect], f.Ails(foe)); }
        var plain = Damage("stone_bolt"); Assert.Equal(0.5, Damage("magma_bolt") / plain, 1); Assert.Equal(1.0, Damage("dawn_bolt") / plain, 1);
        Assert.Equal(1.5, Damage("dawn_bolt", "skeleton") / Damage("stone_bolt", "skeleton"), 1);
    }

    [Fact]
    public void CompoundsNeedMagicRankTwo()
    {
        var f = New(); Assert.True(f.MayWeave("stone_bolt")); Assert.False(f.MayWeave("magma_bolt")); Assert.False(f.Weave("magma_bolt")); Assert.True(f.Weave("stone_bolt"));
        f.Life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt", Level = 10 }; f.Life.Skills["tide_bolt"] = new SkillState { Id = "tide_bolt", Level = 10 }; Assert.True(f.Weave("magma_bolt"));
    }

    [Fact]
    public void ACreaturesSpellMarksThePlayerAndASecondElementReacts()
    {
        var f = New(); f.Life.Hp = 1e9; Foe Caster(string kind) => Put(f, 0, kind); void Strike(Foe foe, bool melee) { f.Engage(foe); foe.NextAttack = 0; f.FoeStrikes(foe, true, melee); }
        var rock = Caster("stone_sentinel"); Strike(rock, true); Assert.Null(f.MarkOnMe); Strike(rock, false); Assert.Equal("earth", f.MarkOnMe);
        string? came = null; f.Reacted += (who, id) => { Assert.Null(who); came = id; }; Strike(Caster("tide_elemental"), false); Assert.Equal("mire", came); Assert.Contains("heavy_slow", f.OwnAils.Select(a => a.Effect));
    }

    [Fact]
    public void AnUnstableCastCanKillItsCaster()
    {
        var life = TestData.NewLife(); life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; life.Belongings = new Belongings(); life.Belongings.Suit = new Gear { Kind = "plate", Material = "iron", Quality = "standard", Condition = 100 };
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(5)); Assert.Equal(0.85, f.StabilityOf("ember_bolt"), 2);
        for (var i = 0; i < 4000 && !f.Fallen; i++) { life.Hp = 0.5; life.Motes = f.MaxMotes; f.StartSkill("ember_bolt", []); f.Advance(0.36); f.Release(); f.Advance(1); }
        Assert.True(f.Fallen); Assert.Equal(DeathCause.Weave, f.EndedBy); Assert.Null(f.KilledBy);
    }
}
