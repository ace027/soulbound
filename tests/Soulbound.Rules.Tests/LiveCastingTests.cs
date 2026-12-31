using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The magic skills of the catalog in a played fight, their deeds, and resting.</summary>
public class LiveCastingTests
{
    private static ContentSet Content => TestData.Content;
    private static LiveCombatAssumed Live => TestData.Config.Assumed.LiveCombat;
    private static CastingAssumed Rules => TestData.Config.Assumed.Casting;

    /// <summary>Foes in a row, and the player somewhere on the plain.</summary>
    private sealed class Line : Dictionary<Foe, double>, IWhereabouts
    {
        public HashSet<Foe> Calm { get; } = [];
        public (double X, double Y, double Z) Me { get; set; }
        public (double X, double Y, double Z) At(Foe foe) => (this[foe], 0, 0);
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Math.Abs(p.Value - place.X) <= meters && !Calm.Contains(p.Key)).OrderBy(p => Math.Abs(p.Value - place.X)).Select(p => p.Key);
    }

    private static LiveCombat New(params string[] skills) => New(3, skills);
    private static LiveCombat New(int seed, params string[] skills)
    {
        var life = TestData.NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed)) { Ground = new Line() };
    }
    private static Foe Foe(string id = "dire_boar", double toughness = 100)
    {
        var foe = Combat.MakeFoe(Content, Content.Creatures[id], 1);
        return new Foe { Def = foe.Def, Level = 1, Lf = foe.Lf, Hp = foe.Hp * toughness, MaxHp = foe.MaxHp * toughness, Armor = foe.Armor, Manifestation = foe.Manifestation };
    }
    private static Foe Put(LiveCombat f, double at, string id = "dire_boar") { var foe = Foe(id); ((Line)f.Ground!)[foe] = at; return foe; }
    private static double Lost(Foe foe) => foe.MaxHp - foe.Hp;
    private static void Wait(LiveCombat f, double seconds) { for (var t = 0.0; t < seconds - 1e-9; t += 0.05) f.Advance(0.05); }
    private static Bolt Cast(LiveCombat f, string id)
    {
        Assert.Equal(SkillUse.Started, f.StartSkill(id, [])); Bolt? bolt = null;
        for (var i = 0; i < 400 && bolt is null; i++) { f.Advance(0.01); bolt = f.Release(); }
        Assert.NotNull(bolt); return bolt;
    }
    /// <summary>Seconds from the press to the moment the spell leaves the hand.</summary>
    private static double Takes(LiveCombat f, string id) { var from = f.Time; Cast(f, id); return f.Time - from; }
    private static double Flows(LiveCombat f) { f.Life.Motes = 0; f.Advance(1); return f.Life.Motes; }

    // ---- what works by itself ---------------------------------------------------------------------------

    [Fact]
    public void SpellFocusAndQuickCastShortenACast()
    {
        var plain = Takes(New("ember_bolt"), "ember_bolt"); Assert.Equal(Live.CastSeconds, plain, 1);
        Assert.Equal(Live.CastSeconds * 0.9, Takes(New("ember_bolt", "spell_focus"), "ember_bolt"), 1.5e-2); Assert.Equal(Live.CastSeconds * 0.8, Takes(New("ember_bolt", "quick_cast"), "ember_bolt"), 1.5e-2);
        // By hand as well, and only Quick Cast lets the feet go on.
        var f = New("quick_cast"); f.Weave("ember_bolt"); f.StartSkill("ember_bolt", []); Assert.True(f.Casting && f.CastsWalking); Assert.Equal(Live.HandWovenCastSeconds * 0.8, Takes(Learning("quick_cast"), "ember_bolt"), 1.5e-2);
        var slow = Learning("spell_focus"); slow.StartSkill("ember_bolt", []); Assert.True(slow.Casting); Assert.False(slow.CastsWalking);
        static LiveCombat Learning(string skill) { var f = New(skill); Assert.True(f.Weave("ember_bolt")); return f; }
    }

    [Fact]
    public void ManaRecoveryManaWellAndMeditationHelpTheCore()
    {
        var f = New(); var flow = Flows(f); Assert.Equal(flow * 1.1, Flows(New("mana_recovery")), 6); Assert.Equal(f.MaxMotes * 1.2, New("mana_well").MaxMotes, 6); Assert.Equal(f.MaxMotes, New("mana_recovery").MaxMotes, 6);
        // Meditation: out of a fight, health too, and never in one.
        var calm = New("meditation"); Assert.Equal(flow * 1.5, Flows(calm), 6); double Heals(LiveCombat x) { x.Life.Hp = 10; x.Advance(1); return x.Life.Hp - 10; } Assert.Equal(Heals(New()) * 1.5, Heals(New("meditation")), 6);
        calm.Engage(Put(calm, 3)); Assert.Equal(flow, Flows(calm), 6);
    }

    [Fact]
    public void AnotherAspectCostsAMoteLessWithElementalAffinity()
    {
        var f = New("ember_bolt", "tide_bolt", "elemental_affinity"); double fire = f.MoteCost("ember_bolt"), water = f.MoteCost("tide_bolt"); f.Life.Motes = f.MaxMotes;
        Cast(f, "ember_bolt"); Assert.Equal((fire, water - 1), (f.MoteCost("ember_bolt"), f.MoteCost("tide_bolt")));
        Wait(f, 3); Cast(f, "tide_bolt"); Assert.Equal((fire - 1, water), (f.MoteCost("ember_bolt"), f.MoteCost("tide_bolt"))); Wait(f, 10.1); Assert.Equal(fire, f.MoteCost("ember_bolt"));
        var without = New("ember_bolt", "tide_bolt"); Cast(without, "ember_bolt"); Assert.Equal(water, without.MoteCost("tide_bolt"));
    }

    [Fact]
    public void ElementalAffinityMakesReactionsStronger()
    {
        double Reaction(params string[] more) { var f = New(["radiant_bolt", "umbra_bolt", .. more]); var foe = Put(f, 5); var got = 0.0; f.Burst += (_, _, damage) => got += damage; f.BoltLands(Cast(f, "radiant_bolt"), foe); Wait(f, 1.5); f.Life.Motes = f.MaxMotes; f.BoltLands(Cast(f, "umbra_bolt"), foe); return got; }
        var plain = Reaction(); Assert.True(plain > 0); Assert.InRange(Reaction("elemental_affinity") / plain, 1.1, 1.3);
    }

    // ---- the grown spells ---------------------------------------------------------------------------------

    [Fact]
    public void GlacialPrisonFreezesOneFoeWhoCanStillBeStruck()
    {
        var f = New("glacial_prison", "ember_bolt"); Assert.Equal(8, f.MoteCost("glacial_prison")); var foe = Put(f, 6); var bolt = Cast(f, "glacial_prison"); Assert.Equal(10, bolt.Meters); f.BoltLands(bolt, foe); Assert.Contains("stun", f.Ails(foe)); var hurt = Lost(foe); Assert.True(hurt > 0); Wait(f, 1.05); f.Life.Motes = f.MaxMotes;
        f.BoltLands(Cast(f, "ember_bolt"), foe); Assert.True(Lost(foe) > hurt); Assert.Contains("stun", f.Ails(foe));
        var boss = Put(f, 7, "winter_fae_knight"); f.Life.Motes = f.MaxMotes; Wait(f, 2); f.BoltLands(Cast(f, "glacial_prison"), boss); Assert.True(!f.Ails(boss).Contains("stun") || boss.Ailing!.Running["stun"].Until - f.Time < 1.1);
    }

    [Fact]
    public void ChainLightningJumpsOnceAndALittleLater()
    {
        var f = New("chain_lightning"); Assert.Equal(6, f.MoteCost("chain_lightning")); var (first, calm, next, third) = (Put(f, 5), Put(f, 6), Put(f, 9), Put(f, 12)); ((Line)f.Ground!).Calm.Add(calm); var jumps = 0; f.Arced += (_, _) => jumps++;
        f.BoltLands(Cast(f, "chain_lightning"), first); Assert.True(Lost(first) > 0); Assert.Equal(0, Lost(next)); Wait(f, 0.2); Assert.InRange(Lost(next) / Lost(first), 0.3, 0.7); Assert.Equal((0, 0, 1), (Lost(calm), Lost(third), jumps));
        // Alone there is nobody to jump to.
        var lone = New("chain_lightning"); var only = Put(lone, 5); lone.BoltLands(Cast(lone, "chain_lightning"), only); var once = Lost(only); Wait(lone, 0.5); Assert.Equal(once, Lost(only));
    }

    [Fact]
    public void AJumpCanSetOffAReaction()
    {
        var f = New("chain_lightning", "tide_bolt"); var (first, next) = (Put(f, 5), Put(f, 9)); f.BoltLands(Cast(f, "tide_bolt"), next); var mark = f.MarkOn(next); Assert.NotNull(mark); Wait(f, 1.5); f.Life.Motes = f.MaxMotes;
        var on = new List<Foe?>(); f.Reacted += (foe, _) => on.Add(foe); f.BoltLands(Cast(f, "chain_lightning"), first); Assert.Empty(on); Wait(f, 0.2); Assert.Equal(new Foe?[] { next }, on);
    }

    [Fact]
    public void ManaBarrierCoversEveryoneNearAndTwoDontAddUp()
    {
        var f = New("mana_barrier"); Assert.Equal((10, true, false, false), (f.MoteCost("mana_barrier"), f.IsBarrier("mana_barrier"), f.IsFlare("mana_barrier"), f.IsBolt("mana_barrier"))); f.Life.Motes = 20; (double Holds, double Meters)? given = null; f.Barred += (h, m) => given = (h, m);
        Assert.Equal(SkillUse.Started, f.StartSkill("mana_barrier", [])); Assert.Equal(8, given!.Value.Meters); Assert.Equal(21, given.Value.Holds, 0.5); Assert.Equal(given.Value.Holds, f.WardLeft, 6); Assert.InRange(f.Life.Motes, 9.9, 10.1); Assert.Equal(0, f.ShieldSecondsLeft);
        // An ally gets what the caster's is worth, and a weaker one takes nothing away.
        var ally = New(); ally.Covered(given.Value.Holds); Assert.Equal(given.Value.Holds, ally.WardLeft); ally.Covered(5); Assert.Equal(given.Value.Holds, ally.WardLeft); Wait(ally, 8.1); Assert.Equal(0, ally.WardLeft);
        // It takes the blow, and the motes stay.
        var foe = Put(f, 2); f.Engage(foe); while (f.Time < foe.NextAttack) f.Advance(0.05); var hp = f.Life.Hp; var motes = f.Life.Motes; Assert.Equal(BlowOutcome.Hit, f.FoeStrikes(foe, true)!.Value.Outcome); Assert.True(f.Life.Hp == hp || f.WardLeft == 0); Assert.Equal(motes, f.Life.Motes, 6);
    }

    // ---- moving with magic -----------------------------------------------------------------------------------

    [Fact]
    public void WindWalkerDashesOnceInTheAirAndGlidesAfterIt()
    {
        var f = New("wind_walker", "gust_step"); Assert.Equal((4, 6), (f.MoteCost("wind_walker"), f.LeapMeters("wind_walker"))); Assert.Null(f.GlideFalls); Assert.False(f.WorksAloft("gust_step"));
        Assert.Equal(SkillUse.Started, f.StartSkill("wind_walker", [])); Assert.Null(f.GlideFalls); Wait(f, 3); f.Life.Motes = f.MaxMotes;
        f.Aloft = true; Assert.True(f.WorksAloft("wind_walker")); Assert.Equal(SkillUse.Started, f.StartSkill("wind_walker", [])); Assert.Equal(2 / 3.0, f.GlideFalls!.Value, 6); Assert.Equal(8 / 3.0, f.GlideMeters!.Value, 6);
        Wait(f, 2.9); Assert.NotNull(f.GlideFalls); Assert.Equal(SkillUse.NotReady, f.StartSkill("wind_walker", [])); Wait(f, 0.5); Assert.Null(f.GlideFalls); Assert.Null(f.GlideMeters);
        f.Aloft = false; f.Aloft = true; Assert.True(f.WorksAloft("wind_walker"));
    }

    [Fact]
    public void ShadowStepGoesFromOneDimPlaceToAnother()
    {
        var f = New("shadow_step"); (double, double, double)? went = null; f.Stepped += to => went = to; f.Life.Motes = 20; Assert.Equal((8, true), (f.Price("shadow_step"), f.TakesMotes("shadow_step")));
        f.ShadowAt = (5, 0, 0); Assert.Equal(SkillUse.TooBright, f.StartSkill("shadow_step", [])); f.Dim = true; f.ShadowAt = null; Assert.Equal(SkillUse.TooBright, f.StartSkill("shadow_step", [])); Assert.Equal(20, f.Life.Motes);
        f.ShadowAt = (5, 0, 0); Assert.Equal(SkillUse.Started, f.StartSkill("shadow_step", [])); Assert.Equal((5, 0, 0), went); Assert.Equal(12, f.Life.Motes); Assert.False(f.Melded);
        Wait(f, 1); f.ShadowAt = (1, 0, 0); Assert.Equal(SkillUse.NotReady, f.StartSkill("shadow_step", [])); Assert.True(f.Resting("shadow_step")); Wait(f, 2.1); f.ShadowAt = (1, 0, 0); f.Engage(Put(f, 3)); Assert.Equal(SkillUse.Started, f.StartSkill("shadow_step", []));   // in a fight too
    }

    // ---- rest ------------------------------------------------------------------------------------------------

    [Fact]
    public void ARestIsLongEnoughAfterTwentySecondsAndEveryPlaceCountsOnceADay()
    {
        var f = New(); var ground = (Line)f.Ground!; var told = new List<bool>(); f.Rested += told.Add; Assert.False(f.Rest()); f.OnLeyline = true; Assert.True(f.Rest()); Assert.True(f.Resting()); Wait(f, 19.8); Assert.Equal(0, f.Life.Counter(LiveCounters.CalmRests)); Wait(f, 0.4); Assert.Equal((1, 1, 0), (f.Life.Counter(LiveCounters.CalmRests), f.Life.Counter(Counters.Meditations), f.Life.Counter(Counters.ShrinesMeditated)));
        void At(double x) { f.StopResting(); ground.Me = (x, 0, 0); Assert.True(f.Rest()); Wait(f, 20.1); }
        At(90); Assert.Equal(1, f.Life.Counter(LiveCounters.CalmRests)); At(110); f.Shrine = "wayshrine"; At(220); f.Shrine = "deephold"; At(330); At(440); Assert.Equal((4, 2), (f.Life.Counter(LiveCounters.CalmRests), f.Life.Counter(Counters.ShrinesMeditated))); Assert.Equal([true, false, true, true, true, false], told);
        f.Life.PlayMinutes += 41; At(440); Assert.Equal(5, f.Life.Counter(LiveCounters.CalmRests));
        // For the forms that ask for meditation every rest counts, up to twenty a day, and a shrine only the first time.
        Assert.Equal((7, 2), (f.Life.Counter(Counters.Meditations), f.Life.Counter(Counters.ShrinesMeditated))); for (var i = 0; i < 25; i++) At(440); Assert.Equal((26, 5, 2), (f.Life.Counter(Counters.Meditations), f.Life.Counter(LiveCounters.CalmRests), f.Life.Counter(Counters.ShrinesMeditated)));
    }

    [Fact]
    public void AStepOrABlowEndsARestWithoutCounting()
    {
        var f = New(); f.OnLeyline = true; f.Rest(); Wait(f, 15); f.Walked(0.5, 0.1); Assert.False(f.Resting()); Wait(f, 10); Assert.Equal((0, 0), (f.Life.Counter(Counters.Meditations), f.Life.Counter(LiveCounters.CalmRests)));
        f.Rest(); Wait(f, 15); f.Engage(Put(f, 2)); f.Advance(0.05); Assert.False(f.Resting()); f = New(); f.OnLeyline = true; f.Rest(); Wait(f, 5); f.OnLeyline = false; f.Advance(0.05); Assert.False(f.Resting());
    }

    [Fact]
    public void RestingBringsMotesAndHealthBackTwiceAsFast()
    {
        var f = New(); var flow = Flows(f); f.OnLeyline = true; f.Rest(); Assert.Equal(flow * 2, Flows(f), 6); f.StopResting(); f.Life.Hp = 10; f.Advance(1); var heals = f.Life.Hp - 10; f.Rest(); f.Life.Hp = 10; f.Advance(1); Assert.Equal(heals * 2, f.Life.Hp - 10, 6);
    }

    [Fact]
    public void TwentyRestsTeachMeditation()
    {
        var f = New(); f.OnLeyline = true; IReadOnlyList<string>? earned = null; f.EarnedInPeace += ids => earned = ids;
        for (var i = 0; i < 20; i++) { Assert.Null(earned); ((Line)f.Ground!).Me = (200 * i, 0, 0); f.Life.PlayMinutes += 41; f.Rest(); Wait(f, 20.1); f.StopResting(); }
        Assert.Equal(["meditation"], earned!);
    }

    // ---- the deeds of spells ------------------------------------------------------------------------------------

    [Fact]
    public void OnlySpellsThatDoSomethingCount()
    {
        var f = New("ember_bolt", "tide_bolt", "mana_shield", "mend"); double Done() => f.Life.Counter(LiveCounters.SpellsThatWorked); var foe = Put(f, 5); void Again() { Wait(f, 2); f.Life.Motes = f.MaxMotes; }
        Cast(f, "ember_bolt"); Assert.Equal(0, Done()); Again(); f.BoltLands(Cast(f, "ember_bolt"), foe); Assert.Equal((1, 1), (Done(), f.Life.Counter(LiveCounters.SpellsOf("fire"))));
        Again(); f.StartSkill("mana_shield", []); Assert.Equal(2, Done()); var g = New("mana_shield"); g.StartSkill("mana_shield", []); Assert.Equal(0, g.Life.Counter(LiveCounters.SpellsThatWorked));   // out of a fight it shields nobody
    }

    [Fact]
    public void FourAspectsFiftyTimesEachTeachElementalAffinity()
    {
        var f = New("ember_bolt", "tide_bolt", "stone_bolt", "gale_bolt"); string[] aspects = ["fire", "water", "earth", "wind"]; var foe = Put(f, 5);
        foreach (var a in aspects) f.Life.Bump(LiveCounters.SpellsOf(a), 49); foreach (var id in new[] { "ember_bolt", "tide_bolt", "stone_bolt" }) { Wait(f, 2); f.Life.Motes = f.MaxMotes; f.BoltLands(Cast(f, id), foe); }
        Assert.Equal(3, f.Life.DistinctCount(LiveCounters.AspectsUsed)); Assert.DoesNotContain("elemental_affinity", LifeEngine.CheckUnlocks(f.Life)); Wait(f, 2); f.Life.Motes = f.MaxMotes; f.BoltLands(Cast(f, "gale_bolt"), foe); Assert.Contains("elemental_affinity", LifeEngine.CheckUnlocks(f.Life));
    }

    [Fact]
    public void RunningOutOfMotesCountsAtMostThreeTimesADay()
    {
        var f = New("ember_bolt"); var foe = Put(f, 5); f.Engage(foe); var cost = f.MoteCost("ember_bolt"); double Dry() => f.Life.Counter(LiveCounters.RanDry);
        void Empties() { f.Engage(foe); f.Life.Motes = cost + 1; Cast(f, "ember_bolt"); Wait(f, 1.5); }
        Empties(); Assert.Equal(1, Dry()); Empties(); Assert.Equal(1, Dry());   // it was never half full in between
        for (var i = 0; i < 5; i++) { f.Life.Motes = f.MaxMotes; f.Advance(0.05); Empties(); } Assert.Equal(3, Dry()); f.Life.PlayMinutes += 41; f.Life.Motes = f.MaxMotes; f.Advance(0.05); Empties(); Assert.Equal(4, Dry());
        var calm = New("ember_bolt"); calm.Life.Motes = cost + 1; Cast(calm, "ember_bolt"); Assert.Equal(0, calm.Life.Counter(LiveCounters.RanDry));
    }

    [Fact]
    public void AMirrorCountsNothing()
    {
        var life = TestData.NewLife(); life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(1)) { Ground = new Line(), Shared = new SharedFight { Mirror = true } };
        f.OnLeyline = true; f.Rest(); Wait(f, 21); Assert.True(f.Resting()); Assert.Equal(0, life.Counter(Counters.Meditations)); f.Engage(Put(f, 3)); life.Motes = f.MoteCost("ember_bolt"); Cast(f, "ember_bolt"); Assert.Equal(0, life.Counter(LiveCounters.RanDry));
    }
}
