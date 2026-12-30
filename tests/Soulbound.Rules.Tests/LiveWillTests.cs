using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Battle Will in a played fight: what LiveWill.cs adds to the rules in <see cref="WillTests"/>.</summary>
public class LiveWillTests
{
    /// <summary>The player stands in the middle, everybody else where the test puts them.</summary>
    internal sealed class Field : Dictionary<Foe, (double X, double Z)>, IWhereabouts
    {
        public (double X, double Y, double Z) Me => (0, 0, 0);
        public (double X, double Y, double Z) At(Foe foe) => this.TryGetValue(foe, out var p) ? (p.X, 0, p.Z) : default;
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Far(p.Value) <= meters).OrderBy(p => Far(p.Value)).Select(p => p.Key);
        private static double Far((double X, double Z) p) => Math.Sqrt(p.X * p.X + p.Z * p.Z);
    }

    private static WillTechnique T(string form, params string[] intents) => new() { Form = form, Intents = intents };
    private static readonly int[] Points = [0, 0, 20, 60, 150, 300];

    /// <summary>A life of some Will rank. The skills that gave it the rank do nothing in a fight.</summary>
    private static LiveCombat New(int rank, string race = "human", int seed = 1, params string[] skills)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0); var need = Points[rank];
        foreach (var id in Content.Skills.Values.Where(s => s.System == "will" && s.Category != "active").Select(s => s.Id).Concat(["parry"]).Distinct()) if (need > 0) { life.Skills[id] = new SkillState { Id = id, Level = need }; need = 0; }
        foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed)); Assert.Equal(rank, f.Arts.Rank); return f;
    }
    private static Foe Boar(int level = 1, string kind = "dire_boar") { var made = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = made.Def, Level = made.Level, Lf = made.Lf, Armor = made.Armor, MaxHp = 1e6, Hp = 1e6 }; }
    private static void Calm(LiveCombat f, Foe foe) { f.Engage(foe); f.FillWill(); f.Advance(0.02); f.Advance(1.5); f.FillWill(); }   // pressure has been felt
    private static double Land(LiveCombat f, string id, Foe foe) { Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.3); var hurt = f.TechniqueLands(foe); f.Advance(1.2); return hurt; }

    [Fact]
    public void ATechniqueIsTriedOutAndThenKept()
    {
        var f = New(1); var t = T("strike", "crush"); Assert.Equal("Crushing Strike", Content.Name("skill", t.Id)); Assert.Equal("Crushing Swift Flurry", Content.Name("skill", T("flurry", "swift", "crush").Id));
        Assert.Equal(WillUse.Rank, f.MayTry(T("strike", "crush", "swift"))); Assert.Equal(WillUse.Rank, f.MayTry(T("projection", "sever"))); Assert.False(f.Try(T("strike", "crush", "swift")));
        Assert.True(f.Try(t)); Assert.Equal([t.Id], f.SkillBar); Assert.Equal(7, f.Places); var boar = Boar(); Calm(f, boar); Assert.False(f.Try(null));   // not in a fight
        Assert.Equal(Formulas.WillCost(Content.Config.Spec.Will, 8), f.WillCost(t.Id), 9); IReadOnlyList<string>? learned = null; f.Learned += ids => learned = ids;
        for (var i = 0; i < 5; i++) { Assert.Null(learned); f.FillWill(); var before = f.Will; Assert.True(Land(f, t.Id, boar) > 0); Assert.Equal(before - f.WillCost(t.Id) + Content.Config.Spec.Will.Hit, f.Will, 6); }
        Assert.Equal([t.Id], learned); Assert.Null(f.Trying); Assert.True(f.Life.Skills.ContainsKey(t.Id)); Assert.Contains(t.Id, f.SkillBar); Assert.Equal(8, f.Places);
    }

    /// <summary>The awakened Momentum gives the next technique Swift for free. One that has it already, or that cuts a spell, leaves it for the one after.</summary>
    [Theory, InlineData("crush", 0.7), InlineData("swift", 1)]
    public void MomentumMakesABuiltTechniqueSwift(string intent, double sooner)
    {
        double Took(bool stacks, out bool left)
        {
            var f = New(1); f.Life.Birthright = new BirthrightState { Id = "momentum" }; f.Life.GiftRecord.Awakened = true; var t = T("strike", intent); f.Try(t); var boar = Boar(); Calm(f, boar); if (stacks) f.Awakening.Stacks(5);
            Assert.Equal(SkillUse.Started, f.StartSkill(t.Id, [boar])); left = f.Awakening.FreeSwift(); Assert.Equal(stacks ? sooner : 1, f.CurrentTechnique!.Sooner, 9); return f.CurrentTechnique.Seconds;
        }
        var plain = Took(false, out _); Assert.Equal(sooner, Took(true, out var kept) / plain, 6); Assert.Equal(sooner == 1, kept);
    }

    /// <summary>Hundred Hands lands every hit of a built technique once more, on whoever it struck, and gives no Will for it.</summary>
    [Theory, InlineData("strike", 1), InlineData("flurry", 3)]
    public void HundredHandsRepeatsABuiltTechniqueToo(string form, int hits)
    {
        (double Hurt, int Times, double Again, double Will) Of(bool hands)
        {
            var f = New(1); f.Life.Birthright = new BirthrightState { Id = "hundred_hands" }; var t = T(form, "crush"); f.Try(t); var boar = Boar(); Calm(f, boar); if (hands) Assert.Equal(GiftUse.Hands, f.UseGift(null));
            var times = 0; var again = 0.0; f.Repeated += (_, d) => { times++; again += d; }; var before = boar.Hp; Land(f, t.Id, boar); return (before - boar.Hp, times, again, f.Will);
        }
        var plain = Of(false); var twice = Of(true); Assert.Equal(0, plain.Times); Assert.Equal(hits, twice.Times); Assert.Equal(plain.Will, twice.Will, 6);
        var spread = 2.2 * Content.Config.Assumed.Combat.DamageVariance; Assert.InRange(twice.Again / (twice.Hurt - twice.Again), 0.5 * (1 - spread), 0.5 * (1 + spread));
    }

    [Fact]
    public void ASweepReachesHalfACircle()
    {
        var f = New(1); var sweep = T("sweep", "sever"); f.Try(sweep); Foe ahead = Boar(), beside = Boar(), behind = Boar(), far = Boar(); f.Ground = new Field { [ahead] = (0, 1.5), [beside] = (1.4, 0.2), [behind] = (0.2, -1.5), [far] = (0, 6) };
        Calm(f, ahead); List<Foe> also = []; f.AlsoHit += (foe, id, damage, _) => { Assert.Equal(sweep.Id, id); Assert.True(damage > 0); also.Add(foe); };
        Assert.True(Land(f, sweep.Id, ahead) > 0); Assert.Equal([beside], also); Assert.Contains("bleed", f.Ails(beside)); Assert.Equal(1e6, behind.Hp); Assert.Equal(1e6, far.Hp);
    }

    [Fact]
    public void AFlurryHitsThreeTimesForWhatAStrikeDoes()
    {
        double Dealt(string form) { var sum = 0.0; for (var seed = 0; seed < 200; seed++) { var f = New(1, seed: seed); var t = T(form, "pierce"); f.Try(t); var boar = Boar(); Calm(f, boar); var hits = 1; f.AlsoHit += (_, _, _, _) => hits++; Land(f, t.Id, boar); Assert.Equal(form == "flurry" ? 3 : 1, hits); sum += 1e6 - boar.Hp; } return sum / 200; }
        Assert.InRange(Dealt("flurry") / Dealt("strike"), 0.98, 1.02);
    }

    [Fact]
    public void ACounterNeedsABlockAndSoftensTheNextBlow()
    {
        var f = New(1); var t = T("counter", "ward"); f.Try(t); var boar = Boar(); Calm(f, boar); Assert.Equal(SkillUse.NoBlock, f.StartSkill(t.Id, [boar]));
        Blow Struck(bool guard) { if (guard) { f.RaiseGuard(); f.Advance(0.5); } while (f.Time < boar.NextAttack) f.Advance(0.05); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; return f.FoeStrikes(boar, true)!.Value; }
        f.Advance(1); Assert.Equal(BlowOutcome.Blocked, Struck(true).Outcome); f.Advance(0.7); Assert.Equal(SkillUse.NoBlock, f.StartSkill(t.Id, [boar])); Struck(true); f.Advance(0.3); f.FillWill(); Assert.True(Land(f, t.Id, boar) > 0);
        var soft = Struck(false); var hard = Struck(false); Assert.Equal((BlowOutcome.Hit, BlowOutcome.Hit), (soft.Outcome, hard.Outcome)); Assert.InRange(soft.Damage / hard.Damage, 0.36, 0.69);
    }

    [Fact]
    public void AProjectionFliesInALine()
    {
        var f = New(3); var t = T("projection", "pierce"); Assert.True(f.Try(t)); Assert.True(f.IsWave(t.Id)); Foe near = Boar(), far = Boar(), aside = Boar(), beyond = Boar(); f.Ground = new Field { [near] = (0, 3), [far] = (0.8, 9), [aside] = (3, 5), [beyond] = (0, 14) };
        Calm(f, near); List<(Foe Foe, double At)> hit = []; f.AlsoHit += (foe, _, _, _) => hit.Add((foe, f.Time)); Assert.Equal(SkillUse.Started, f.StartSkill(t.Id, [near])); Assert.Equal(0, f.TechniqueLands(near)); for (var i = 0; i < 150; i++) f.Advance(0.01);
        Assert.Equal([near, far], hit.Select(h => h.Foe)); Assert.InRange(hit[1].At - hit[0].At, 0.27, 0.33); Assert.Equal(1, f.TimesLanded(t.Id));
    }

    [Fact]
    public void AStanceCostsWillAndBlowsStillGiveIt()
    {
        var f = New(1); var t = T("stance", "ward"); f.Try(t); var boar = Boar(); Assert.Equal(SkillUse.NoTarget, f.StartSkill(t.Id, []));
        Calm(f, boar); Assert.Equal(2, f.WillCost(t.Id)); Assert.Equal(SkillUse.Started, f.StartSkill(t.Id, [])); Assert.Equal(t.Id, f.Stance); var will = f.Will; f.Advance(1); Assert.Equal(will - 2, f.Will, 6);
        while (f.StartSwing() is null) f.Advance(0.05); will = f.Will; Assert.True(f.SwingLands(boar) > 0); Assert.True(f.Will > will); Assert.Equal(1, f.TimesLanded(t.Id)); f.Advance(0.5); f.StartSwing(); f.SwingLands(boar); Assert.Equal(1, f.TimesLanded(t.Id));
        Assert.Equal(SkillUse.Started, f.StartSkill(t.Id, [])); Assert.Null(f.Stance); f.StartSkill(t.Id, []); typeof(LiveCombat).GetProperty("Will")!.SetValue(f, 3.0); f.Advance(1); Assert.NotNull(f.Stance); f.Advance(1); Assert.Equal((0, null), (f.Will, f.Stance)); Assert.Equal(SkillUse.NotEnoughWill, f.StartSkill(t.Id, []));
    }

    [Theory]
    [InlineData("ward", false, 0.5)]
    [InlineData("ward", true, 0.5)]
    [InlineData("steel", false, 1)]
    public void AWardingStanceHalvesBlowsAndDoesNotAddToAGuard(string intent, bool guard, double share)
    {
        double Taken(bool stands) { var sum = 0.0; for (var seed = 0; seed < 150; seed++) { var f = New(1, seed: seed); f.Try(T("stance", intent)); var boar = Boar(); Calm(f, boar); if (stands) f.StartSkill(f.Trying!, []); if (guard) f.RaiseGuard(); while (f.Time < boar.NextAttack) f.Advance(0.05); f.Advance(0.5); sum += f.FoeStrikes(boar, true)!.Value.Damage; } return sum; }
        Assert.InRange(Taken(true) / Taken(false), (guard ? 1 : share) - 0.04, (guard ? 1 : share) + 0.04);
    }

    [Fact]
    public void AStanceChangesOrdinaryBlows()
    {
        (double Seconds, bool Threw, bool Bleeds, double Power) Chain(params string[] intents)
        {
            var f = New(2); var boar = Boar(1, "forest_wolf"); Calm(f, boar); f.Life.Will.Trying = T("stance", intents.Length == 0 ? ["steel"] : intents).Id; if (intents.Length > 0) f.StartSkill(f.Trying!, []); var from = f.Time; var threw = false; var seconds = 0.0; var bled = false; var power = 0.0;
            for (var i = 0; i < 3; i++) { Swing? s; while ((s = f.StartSwing()) is null) f.Advance(0.01); seconds += s.Seconds; power += s.Pierces; f.SwingLands(boar); threw |= f.SwingThrew; if (i == 0) bled = f.Ails(boar).Contains("bleed"); } return (seconds, threw, bled, power);
        }
        var plain = Chain(); Assert.Equal((false, false, 0), (plain.Threw, plain.Bleeds, plain.Power));
        Assert.Equal(plain.Seconds / 1.1, Chain("swift").Seconds, 9); Assert.True(Chain("crush").Threw); Assert.True(Chain("sever").Bleeds); Assert.Equal(1.5, Chain("pierce").Power); var both = Chain("crush", "sever"); Assert.True(both is { Threw: true, Bleeds: true });
    }

    [Fact]
    public void SteelKeepsFearAway()
    {
        var f = New(1); f.Try(T("stance", "steel")); var boar = Boar(); Calm(f, boar); f.StartSkill(f.Trying!, []); Assert.False(f.Suffer("fear", by: boar)); f.LeaveStance(); var will = f.Will; Assert.True(f.Suffer("fear", by: boar)); Assert.Equal(will - 20, f.Will, 6);
        f = New(1); f.Try(T("strike", "steel")); Calm(f, boar = Boar()); Land(f, f.Trying!, boar); Assert.False(f.Suffer("fear")); f.Advance(3); Assert.True(f.Suffer("fear"));
    }

    [Fact]
    public void ASurgeSpendsTheMeterAndMakesTechniquesFree()
    {
        Assert.Equal(SkillUse.NotKnown, New(2).StartSkill(WillPlaces.Surge, []));
        var f = New(3, skills: ["power_strike", "battle_cry"]); var boar = Boar(); Calm(f, boar); var (pace, power, cry) = (f.StartSwing()!.Seconds, f.WillCost("power_strike"), f.WillCost("battle_cry")); Assert.True(power > 0); f.Advance(1); f.FillWill();
        Assert.Equal(f.MaxWill, f.Price(WillPlaces.Surge)); Assert.True(f.CanPay(WillPlaces.Surge)); Assert.Equal(SkillUse.Started, f.StartSkill(WillPlaces.Surge, [])); Assert.Equal((0, true, 6), (f.Will, f.Surging, Math.Round(f.SurgeSecondsLeft, 6)));
        Assert.Equal((0, cry), (f.WillCost("power_strike"), f.WillCost("battle_cry"))); Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [boar])); f.Advance(1.3); Swing? s; f.Advance(1); s = f.StartSwing(); Assert.Equal(pace / 1.15, s!.Seconds, 9); Assert.Equal(1.15, f.MoveMultiplier, 9);
        f.Advance(5); Assert.False(f.Surging); f.FillWill(); Assert.True(f.Resting(WillPlaces.Surge)); Assert.Equal(SkillUse.NotReady, f.StartSkill(WillPlaces.Surge, [])); f.FoeStrikes(boar, true); f.Advance(7); f.SwingLands(boar); f.StartSwing(); f.SwingLands(boar); f.Advance(3); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill(WillPlaces.Surge, []));
    }

    [Fact]
    public void ImbuedWeaponsHitSpiritsWhole()
    {
        double Dealt(bool imbued) { var sum = 0.0; for (var seed = 0; seed < 100; seed++) { var f = New(2, seed: seed); var ghost = Boar(1, Content.Creatures.Values.First(c => c.Tags.Contains("spirit")).Id); ghost.Manifestation = 10; f.Engage(ghost); f.Advance(0.1); f.FillWill(); if (imbued) Assert.Equal(SkillUse.Started, f.StartSkill(WillPlaces.Imbue, [])); f.StartSwing(); sum += f.SwingLands(ghost); } return sum; }
        var thin = Formulas.SpiritBandFor(Content.Config.Spec.Spirit, 10).PhysicalTaken; Assert.True(thin < 1); Assert.InRange(Dealt(false) / Dealt(true), thin - 0.05, thin + 0.05);
    }

    [Fact]
    public void AFullMeterIsFeltOnce()
    {
        var f = New(1); f.Life.LifeLevel = 5; Foe whole = Boar(3), hurt = Boar(3), above = Boar(9), far = Boar(3); hurt.Hp = 1000; f.Ground = new Field { [whole] = (0, 2), [hurt] = (1, 1), [above] = (2, 0), [far] = (0, 7) }; foreach (var foe in new[] { whole, hurt, above, far }) f.Engage(foe);
        Dictionary<Foe, Pressed> felt = []; f.Felt += (foe, what) => felt.Add(foe, what); var next = (whole.NextAttack, above.NextAttack, far.NextAttack); f.Advance(0.1); Assert.Empty(felt); f.FillWill(); f.Advance(0.1);
        Assert.Equal([(whole, Pressed.Hesitates), (hurt, Pressed.Flees)], felt.Select(x => (x.Key, x.Value))); Assert.True(whole.NextAttack >= next.Item1 + 1); Assert.Equal((next.Item2, next.Item3), (above.NextAttack, far.NextAttack));
        Assert.True(f.Cowed(hurt)); Assert.Null(f.FoeStrikes(hurt, true)); f.Advance(2); Assert.False(f.Cowed(hurt)); f.FillWill(); f.Advance(0.1); Assert.Equal(2, felt.Count);
    }

    [Fact]
    public void ACutEndsASpellAndCountsAsControl()
    {
        var f = New(4); var t = T("strike", "sever"); f.Try(t); var caster = Boar(1, Content.Creatures.Values.First(c => c.Power == "magic" && c.Tier == "champion").Id); Calm(f, caster); var cuts = 0; f.SpellCut += _ => cuts++;
        void Cast() { f.FillWill(); caster.Casting = true; Land(f, t.Id, caster); }
        // It lands sooner against a spell, but only with Will in the weapon, only a severing one, and only if the spell came first.
        double? Lands(string id, bool imbued, bool casting) { var g = New(4); g.Life.Skills[id] = new SkillState { Id = id }; var foe = Boar(1, caster.Def.Id); Calm(g, foe); foe.Casting = casting; g.FillWill(); if (imbued) g.StartSkill(WillPlaces.Imbue, []); Assert.Equal(SkillUse.Started, g.StartSkill(id, [foe])); return g.CurrentTechnique!.LandsIn; }
        Assert.Equal(0.3, Lands("tech:strike:sever", true, true)); Assert.Null(Lands("tech:strike:sever", false, true)); Assert.Null(Lands("tech:strike:sever", true, false)); Assert.Null(Lands("tech:strike:crush", true, true));
        Cast(); Assert.Equal(0, cuts); Assert.True(caster.Casting);   // the weapon has to be imbued
        for (var i = 0; i < 6; i++) { f.FillWill(); f.StartSkill(WillPlaces.Imbue, []); Cast(); if (i < 3) Assert.False(caster.Casting); } Assert.Equal(3, cuts); Assert.True(f.StrikeThrew == 0);
        f = New(3); f.Try(t); Calm(f, caster = Boar(1, caster.Def.Id)); f.StartSkill(WillPlaces.Imbue, []); f.SpellCut += _ => cuts++; Cast(); Assert.Equal(3, cuts);   // a champion's spell takes Discipline 4
    }

    [Fact]
    public void AnOfferNeverPushesASkillOff()
    {
        void Fight(LiveCombat f) { var boar = Boar(); f.Engage(boar); f.StartSwing(); boar.Hp = 1; f.SwingLands(boar); f.Advance(1); Assert.False(f.InFight); }
        var f = New(3, skills: ["power_strike"]); List<(string, bool)> offers = []; f.Offers += (id, fits) => offers.Add((id, fits)); Fight(f); Assert.Equal([(WillPlaces.Imbue, true), (WillPlaces.Surge, true)], offers); Assert.Equal(["power_strike", WillPlaces.Imbue, WillPlaces.Surge], f.SkillBar); Assert.Empty(f.Unplaced);
        Assert.True(f.TakeOff(WillPlaces.Imbue)); Assert.Equal([WillPlaces.Imbue], f.Unplaced); Fight(f); Assert.Equal(2, offers.Count); Assert.True(f.Arrange(WillPlaces.Imbue, 0)); Assert.Equal(WillPlaces.Imbue, f.SkillBar[0]);
        string[] eight = ["power_strike", "backstab", "feint", "battle_cry", "tactical_retreat", "gust_step", "mana_shield", "light_flare"]; f = New(2, skills: eight); offers.Clear(); f.Offers += (id, fits) => offers.Add((id, fits)); Fight(f); Assert.Equal([(WillPlaces.Imbue, false)], offers); Assert.Equal(eight, f.SkillBar); Assert.Equal([WillPlaces.Imbue], f.Unplaced);
    }

    [Fact]
    public void OnlyTheThreeBestBuiltTechniquesCountForTheRank()
    {
        var f = New(1); var l = f.Life; var before = LifeEngine.RankPoints(l, "will"); var level = 1; foreach (var intent in new[] { "crush", "sever", "pierce", "ward", "swift" }) l.Skills[T("strike", intent).Id] = new SkillState { Id = T("strike", intent).Id, Level = level++ };
        Assert.Equal(before + 12, LifeEngine.RankPoints(l, "will")); Assert.Equal(before + 12, f.Growth.RankPoints("will")); l.Skills["power_strike"] = new SkillState { Id = "power_strike", Level = 6 }; Assert.Equal(before + 18, LifeEngine.RankPoints(l, "will"));
    }

    [Fact]
    public void RacesGainWillDifferently()
    {
        double Gain(string race) { var f = New(1, race); var boar = Boar(); f.Engage(boar); f.Advance(0.1); f.StartSwing(); var before = f.Will; f.SwingLands(boar); return f.Will - before; }
        Assert.Equal(1.25, Gain("wolf") / Gain("human"), 9);
        var slime = New(1, "slime"); var boar = Boar(); boar.Hp = 1; slime.Engage(boar); slime.StartSwing(); slime.SwingLands(boar); Assert.True(slime.Will > 10);
    }

    [Fact]
    public void AFightTeachesTheWeaponFamily()
    {
        var f = New(1); Outfit.Begin(f.Life, Outfit.FirstWeapons(Content).First(g => g.Kind == "sword")); var boar = Boar(5); f.Engage(boar); f.Advance(0.1); f.StartSwing(); boar.Hp = 1; f.SwingLands(boar); f.Advance(1);
        Assert.False(f.InFight); Assert.Equal("blades", Assert.Single(f.Life.Will.ByFamily).Key); Assert.True(f.Life.Will.ByFamily["blades"] > 0); Assert.Equal(f.Life.Lifetime["melee"], f.Life.Will.ByFamily["blades"], 9);
    }

    [Fact]
    public void WhatWillDoesIsSavedWithTheFight()
    {
        var f = New(3); f.Try(T("projection", "sever")); Foe a = Boar(), b = Boar(); f.Ground = new Field { [a] = (0, 3), [b] = (0, 8) }; Calm(f, a); f.StartSkill(WillPlaces.Imbue, []); f.FillWill(); f.StartSkill(WillPlaces.Surge, []); f.StartSkill(f.Trying!, [a]); f.Advance(0.5);
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = New(3); back.Try(T("projection", "sever")); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        Assert.Equal((f.SurgeSecondsLeft, f.ImbuedSecondsLeft), (back.SurgeSecondsLeft, back.ImbuedSecondsLeft)); Assert.True(back.Surging); Assert.Equal(saved, Keeper.Save(Content, SavedGame.PlayFormat, back.Keep));
        back.Ground = new Field { [back.Foes[0]] = (0, 3) }; var hit = 0; back.AlsoHit += (_, _, _, _) => hit++; back.Advance(0.6); Assert.Equal(1, hit);
    }

    /// <summary>While the soul is pulled two ways, much Will makes a weave less stable. Humans never are.</summary>
    [Theory]
    [InlineData("elf", 0.1)]
    [InlineData("human", 0)]
    public void MuchWillShakesADividedSoulsSpells(string race, double lost)
    {
        var f = New(2, race, 1, "ember_bolt"); f.Life.Growth.UsedUp["tide_bolt"] = new(30, "ember_bolt"); Assert.True(LifeEngine.Rank(f.Life, "magic") >= 2);
        var calm = f.StabilityOf("ember_bolt"); f.Engage(Boar()); Assert.Equal(calm, f.StabilityOf("ember_bolt")); f.FillWill(); Assert.Equal(calm - lost, f.StabilityOf("ember_bolt"), 9);
    }
}
