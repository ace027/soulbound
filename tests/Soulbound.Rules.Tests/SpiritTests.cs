using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>A body of Resonance, and what the skills of the spirit races do. Nothing in the played game uses it yet.</summary>
public class SpiritTests
{
    private static readonly ContentSet C = ContentSet.Load(TestData.DataDir);
    private static SpiritSpec Spec => C.RaceSkills.Spirit;
    private static (LifeState Life, RacePowers Now, SpiritBody Body) Born(string race, params string[] forms)
    {
        var l = LifeEngine.Create(C, C.Races[race], 0); l.FormsTaken.AddRange(forms); var now = new RacePowers(l, new RaceRecord()); var body = new SpiritBody(l, now, new SpiritRecord()); body.Record.Resonance = body.Most; return (l, now, body);
    }
    private static void At(SpiritBody b, double manifestation) => b.Record.Manifestation = b.Record.Target = manifestation;
    private static Foe Wolf(double health = 1) { return new Foe { Def = C.Creatures["forest_wolf"], MaxHp = 100, Hp = 100 * health }; }

    [Fact]
    public void ABodyInTheWorldCostsResonance()
    {
        var (_, _, body) = Born("wisp"); Assert.Equal(90, body.Most, 9); body.Record.Target = 100; body.Tick(1, new(InFight: true)); Assert.Equal(20, body.Record.Manifestation, 9); Assert.Equal(90, body.Record.Resonance, 9);
        At(body, 100); var seconds = 0; while (!body.Dispersed) { body.Tick(1, new(InFight: true)); seconds++; } Assert.Equal(45, seconds); Assert.Null(body.Casts(1));
        Assert.True(body.Reform()); Assert.Equal((45, 0), (body.Record.Resonance, body.Record.Manifestation)); body.Tick(10, new()); Assert.Equal(55, body.Record.Resonance, 9); body.Tick(10, new(InFight: true)); Assert.Equal(55, body.Record.Resonance, 9);
        Assert.Equal(13.5, body.Echo(), 9); body.Give(1000); Assert.Equal(0, body.Echo(), 9);
    }

    /// <summary>A spirit pays with its health, so an art that healed it for more than it cost would never end.</summary>
    [Fact]
    public void ItsOwnHealingGivesBackHalfOfWhatItPaidAtMost()
    {
        Assert.Equal(0.5, Spec.CastGivesBack); var (_, _, body) = Born("dryad", "bloom_dryad"); At(body, 100); body.Record.Resonance = 40;
        // All of its time and all it reaches share one limit, and a second cast has one of its own.
        var cast = body.Casts(10)!; Assert.Equal(30, body.Record.Resonance, 9); Assert.Equal(3, cast.Heals(3), 9); Assert.Equal(2, cast.Heals(3), 9); Assert.Equal(0, cast.Heals(50)); Assert.Equal(35, body.Record.Resonance, 9);
        Assert.Equal(5, body.Casts(10)!.Heals(50), 9); Assert.Equal(30, body.Record.Resonance, 9); Assert.Equal(0, body.Casts(0)!.Heals(50)); Assert.Equal(0, body.Casts(4)!.Heals(-9)); Assert.Equal(26, body.Record.Resonance, 9);
        // Healing that finds no room isn't used up, somebody else's healing stays whole, and nothing brings back one that has dispersed.
        var full = body.Casts(10)!; body.Give(1000); Assert.Equal(0, full.Heals(5)); Assert.Equal(5, full.Left, 9); body.Record.Resonance = 10; body.Give(20); Assert.Equal(30, body.Record.Resonance, 9); body.Record.Resonance = 0; Assert.Equal(0, full.Heals(5));
    }

    /// <summary>Every art and spell that heals its caster, cast again and again: a spirit always ends with less than it had.</summary>
    [Fact]
    public void NoArtOfASpiritFeedsItself()
    {
        var healing = C.RaceSkills.Skills.Where(s => s.Pays is "resonance" && (s.Heals || s.Patch is not null || s.Effects.Any(e => e.Does == "drain"))).ToList();
        Assert.Superset(new HashSet<string> { "blossom", "soothing_spores", "wither", "lantern_ring", "glow_spores" }, healing.Select(s => s.Id).ToHashSet()); var spec = C.Config.Spec;
        var costs = healing.Select(s => { var m = RaceSkills.Plan(C, s)!; return (s.Id, m.Cost, Back: Math.Max(m.Gives * spec.Healing.PerPower * 1.25, 5 * m.Drains * m.Each)); }).Append((Id: "mend", Cost: Formulas.MoteCost(spec, C.Config.Assumed, C.Skills["mend"].Power!.Value), Back: C.Skills["mend"].Power!.Value * spec.Healing.PerPower));
        foreach (var (id, cost, back) in costs)
        {
            var (_, _, body) = Born("mycelium"); At(body, 100); body.Record.Resonance = body.Most / 2; var before = body.Record.Resonance; var cast = body.Casts(cost)!; for (var i = 0; i < 20; i++) cast.Heals(back / 4);
            Assert.True(body.Record.Resonance <= before - cost / 2 + 1e-9, $"{id} costs {cost} and leaves {body.Record.Resonance} of {before}");
        }
    }

    [Fact]
    public void ItPaysWithWhatItLivesOn()
    {
        var (_, _, body) = Born("wisp"); Assert.Null(body.Casts(5)); At(body, 45); Assert.NotNull(body.Casts(5)); Assert.Equal(85, body.Record.Resonance, 9); body.Record.Resonance = 5; Assert.Null(body.Casts(5));
        Assert.Equal("resonance", Born("wisp").Now.Move("possess_object")!.Pays); Assert.Equal(Formulas.MoteCost(C.Config.Spec, C.Config.Assumed, 8), Born("wisp").Now.Move("possess_object")!.Cost);
    }

    [Fact]
    public void ABlowPassesThroughWhatIsHardlyThere()
    {
        var (_, _, body) = Born("wisp"); double Blow(double at, bool pierces = false, bool spell = false) { At(body, at); body.Record.Resonance = body.Most; return body.Struck(10, [], spell, !spell, pierces); }
        Assert.Equal((0, 5, 8, 10), (Blow(20), Blow(45), Blow(70), Blow(95))); Assert.Equal((10, 10), (Blow(20, pierces: true), Blow(20, spell: true))); Assert.Equal(80, body.Record.Resonance, 9);
    }

    [Fact]
    public void WindScattersAWisp()
    {
        var (_, _, body) = Born("wisp"); At(body, 90); body.Wind(); Assert.Equal(30, body.Record.Manifestation); body.Tick(1, new()); body.Tick(1, new()); Assert.Equal(30, body.Record.Manifestation); body.Tick(1, new()); body.Tick(1, new()); Assert.True(body.Record.Manifestation > 30);
        var (_, _, warden) = Born("wisp", "dawn_warden"); At(warden, 90); warden.Tick(1, new(InWind: true)); Assert.Equal(90, warden.Record.Manifestation); var (_, _, dryad) = Born("dryad"); At(dryad, 90); dryad.Wind(); Assert.Equal(90, dryad.Record.Manifestation);
    }

    [Fact]
    public void AWispFeedsOnFireAndLight()
    {
        var (_, _, lamp) = Born("wisp", "lantern_wisp", "beacon_wisp"); lamp.Record.Resonance = 10; Assert.Equal(13.5, lamp.Echo(), 9); Assert.Equal(20.25, lamp.Echo("light"), 9); Assert.Null(lamp.FeedsOn("fire"));
        Assert.Equal(60, Born("wisp", "ember_wisp", "cinder_wisp").Body.FeedsOn("fire")); Assert.False(lamp.SeenBy(loves: true)); Assert.True(Born("wisp", "kindred_flame").Body.SeenBy(loves: true)); Assert.False(Born("wisp", "kindred_flame").Body.SeenBy(loves: false));
    }

    [Fact]
    public void OnlyAWeakCreatureCanBeTaken()
    {
        var (l, _, body) = Born("wisp", "shade_wisp", "murk_wisp", "body_thief"); At(body, 70); var mine = LifeEngine.Derive(l).Resolve; Assert.Equal(0.5, body.Contest(Wolf(0.4), false, mine)); Assert.Null(body.Contest(Wolf(), false, mine)); Assert.NotNull(body.Contest(Wolf(), true, mine));
        var kneels = Wolf(0.1); kneels.GaveUp = true; Assert.Null(body.Contest(kneels, false, mine)); At(body, 60); Assert.Null(body.Contest(Wolf(0.4), false, mine)); At(body, 70); body.StepsOut(); Assert.Equal(67.5, body.Record.Resonance, 9); var (_, _, child) = Born("wisp"); At(child, 100); Assert.Null(child.Contest(Wolf(0.1), false, 1));
        Assert.Equal((1, 8), (Born("wisp").Now.Objects!.Count, Born("wisp").Now.Objects!.Power)); Assert.Equal((3, 12), (Born("wisp", "poltergeist").Now.Objects!.Count, Born("wisp", "poltergeist").Now.Objects!.Power));
    }

    [Fact]
    public void ADryadFadesFarFromAnyWood()
    {
        var (_, _, body) = Born("dryad"); var far = new SpiritMoment(FromWood: 500); body.Tick(60, new(FromWood: 90)); Assert.Equal(1, body.Strength); for (var i = 0; i < 20; i++) body.Tick(60, far); Assert.Equal(0.9, body.Strength, 9); for (var i = 0; i < 200; i++) body.Tick(60, far); Assert.Equal(0.7, body.Strength, 9);
        body.Tick(10, new()); Assert.Equal(1, body.Strength, 9); var (_, _, seed) = Born("dryad", "seedwalker"); for (var i = 0; i < 20; i++) seed.Tick(60, far); Assert.Equal(0.95, seed.Strength, 9);
        var (_, _, elder) = Born("dryad", "verdant_elder"); elder.HasRooted(1); elder.Tick(60, far); Assert.True(elder.Strength < 1); elder.HasRooted(2); elder.Tick(600, far); Assert.Equal(1, elder.Strength, 9); var (_, _, tree) = Born("dryad", "world_tree_avatar"); tree.Tick(6000, far); Assert.Equal(1, tree.Strength);
    }

    [Fact]
    public void ADryadLivesByItsRoots()
    {
        var (_, now, body) = Born("dryad", "thorn_dryad", "bramble_dryad", "barkskin", "ironbark"); body.Record.Resonance = 10; body.Tick(1, new(Rooted: true)); Assert.Equal(10 + 1 + 1.8, body.Record.Resonance, 9); body.Tick(1, new(InFight: true, Rooted: true)); Assert.Equal(13.7, body.Record.Resonance, 9);
        Assert.True(now.CanBeCrit()); Assert.False(now.CanBeCrit(new(Rooted: true))); Assert.Equal((1.3, 1), (now.Armor, now.Reflects(10, 2)));
        var (_, rot, _) = Born("dryad", "thorn_dryad", "bramble_dryad", "blight_dryad", "rotroot"); Assert.Empty(rot.Aura(3)); Assert.Equal(("rot", 0.5), Assert.Single(rot.Aura(3, new(Rooted: true)))); Assert.Equal(0.25, rot.Move("wither")!.Drains);
        var flowers = Born("dryad", "bloom_dryad", "petal_dryad").Now.Move("blossom")!; Assert.Equal((8.4, 5), (Math.Round(flowers.Gives, 9), flowers.Meters)); Assert.Equal(0, flowers.Each);
    }

    [Fact]
    public void AnElementalIsItsElement()
    {
        (LifeState, RacePowers) Of(params string[] forms) { var (l, now, _) = Born("elemental", forms); LifeEngine.ChooseElement(l, "fire"); return (l, now); }
        double Takes(string tag, params string[] forms) => Of(forms).Item2.Struck(10, [tag], true, false).Damage; Assert.Equal((0, 20, 10), (Takes("fire"), Takes("water"), Takes("earth"))); Assert.Equal((15, 12.5, 10), (Takes("water", "twin_elemental"), Takes("water", "twin_elemental", "elemental_nexus"), Takes("water", "elemental_nexus", "primordial")));
        var (_, now) = Of("greater_elemental", "surging_elemental", "elemental_knight", "elemental_warden"); Assert.Equal((1.2, 1), (now.SpellsOf(["fire"]).Times, now.SpellsOf(["wind"]).Times)); Assert.Equal("burn", Assert.Single(now.Aura(2)).Status); Assert.Equal(1.3, now.Armor); Assert.Contains("fire", now.Move("element_lance")!.Tags);
    }

    [Fact]
    public void IronBurnsAFae()
    {
        var (_, now, body) = Born("fae"); At(body, 20); Assert.Equal(12.5, body.Struck(10, [], false, true, iron: true), 9); Assert.Equal(0, body.Struck(10, [], false, true)); Assert.True(now.IronBurns(0)); var (_, mask, _) = Born("fae", "mortal_mask"); Assert.False(mask.IronBurns(2)); Assert.True(mask.IronBurns(3)); Assert.False(Born("fae", "mortal_mask", "mortal_born").Now.IronBurns(60));
        var (_, _, sun) = Born("fae", "sun_sworn"); At(sun, 100); sun.Tick(10, new(InFight: true, InSun: true)); Assert.Equal(90, sun.Record.Resonance, 9); sun.Tick(10, new(InFight: true)); Assert.Equal(70, sun.Record.Resonance, 9);
        Assert.Equal((10, 15), (now.Skills[0].Glamour!.Minutes, now.Skills[0].Glamour!.GuardsFromLevel)); Assert.Equal("humanoid", Born("fae", "mortal_born").Now.Body.Category);
    }

    [Fact]
    public void AGuardianSavesOneADay()
    {
        var (_, now, _) = Born("wisp", "lantern_wisp", "beacon_wisp", "lightkeeper", "lighthouse_spirit", "dawn_warden", "guardian_light"); Assert.Null(now.Saves(25)); Assert.Null(now.Saves(10, saved: true)); Assert.Equal(0.3, now.Saves(10)); Assert.Null(now.Saves(10)); Assert.Equal((0.01, 0), (now.AlliesMend(9), now.AlliesMend(11)));
    }

    [Fact]
    public void AMyceliumBreaksDownTheDead()
    {
        var (_, now, body) = Born("mycelium"); At(body, 60); body.Tick(1, new(InSun: true, InFight: true)); Assert.Equal(58, body.Record.Manifestation, 9); Assert.Equal(20, now.Struck(10, ["fire"], true, false).Damage); Assert.Equal(0, body.BreaksDown()); Assert.True(now.Skills[0].KnowsTheLands);
        var (_, _, mold) = Born("mycelium", "rotweaver", "mold_mat"); mold.Record.Resonance = 10; Assert.Equal(13.5, mold.BreaksDown(), 9); Assert.Equal(20, mold.Record.Manifestation, 9);
        var (_, lord, _) = Born("mycelium", "cordyceps", "cordyceps_lord"); Assert.Equal(2, lord.Puppets!.Count); Assert.True(lord.MayPuppet(Wolf(0.4), false) && lord.MayPuppet(Wolf(), true)); var gone = Wolf(0.4); gone.GaveUp = true; Assert.False(lord.MayPuppet(Wolf(), false) || lord.MayPuppet(gone, true)); Assert.Equal(1, lord.Deals("skeleton", true, undead: true)); Assert.Equal(1.3, Born("mycelium", "ossuary_bloom").Now.Deals("skeleton", true, undead: true), 9);
        var (_, bark, root) = Born("mycelium", "deep_root"); Assert.Equal(10, bark.Struck(10, ["fire"], true, false).Damage); At(root, 100); root.Record.Resonance = 20; root.Tick(5, new(InFight: true)); Assert.Equal(20, root.Record.Resonance, 9); root.Record.Resonance = 30; root.Tick(1, new(InFight: true)); Assert.Equal(28, root.Record.Resonance, 9);
        var sleep = Born("mycelium", "dreamcap").Now.Move("sleep_spores")!; Assert.Equal(("sleep", 0.0), (Assert.Single(sleep.Statuses).Status, sleep.Each)); Assert.True(Born("mycelium", "myconid").Now.WelcomeInTowns);
    }

    [Fact]
    public void TheAnchorWearsOut()
    {
        var day = C.Config.Spec.Time.InGameDayRealMinutes; var (l, _, body) = Born("wisp"); var born = l.ClockMinutes; Assert.True(body.Reform()); Assert.Equal(born + day, l.ClockMinutes);   // the day that it was gone passed for it alone, so it mends nothing
        Assert.Equal(0.5, body.Anchor); l.ClockMinutes += 2 * day; Assert.Equal(0.5, body.Anchor); l.ClockMinutes += day; Assert.Equal(1, body.Anchor); Assert.True(body.Reform()); l.ClockMinutes += 2 * day; Assert.False(body.Reform());
        var (own, _, struck) = Born("wisp"); Assert.True(struck.AnchorStruck(80)); Assert.Equal(0.6, struck.Anchor, 9); Assert.True(struck.Reform()); Assert.False(struck.AnchorStruck(20)); own.ClockMinutes += 9 * day; Assert.Equal(0, struck.Anchor);
    }

    [Fact]
    public void EveryEchoFeedsItsTags()
    {
        var (_, _, body) = Born("wisp"); Assert.Equal(["dark", "cruelty"], body.EchoFeeds("fear")); Assert.Equal(6, Spec.Echoes.Count); Assert.All(Spec.Echoes.Values.SelectMany(x => x), t => Assert.Contains(t, C.Tags)); Assert.False(body.InReachOfHazards); At(body, 30); Assert.True(body.InReachOfHazards);
    }
}
