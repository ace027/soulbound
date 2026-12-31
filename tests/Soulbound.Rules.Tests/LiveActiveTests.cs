using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The techniques of the catalog in a played fight: what LiveActives.cs adds to the forms of Battle Will.</summary>
public class LiveActiveTests
{
    /// <summary>The player stands in the middle, everybody else where the test puts them.</summary>
    private sealed class Field : Dictionary<Foe, (double X, double Z)>, IWhereabouts
    {
        public (double X, double Y, double Z) Me => (0, 0, 0);
        public (double X, double Y, double Z) At(Foe foe) => TryGetValue(foe, out var p) ? (p.X, 0, p.Z) : default;
        public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => this.Where(p => Far(p.Value) <= meters).OrderBy(p => Far(p.Value)).Select(p => p.Key);
        private static double Far((double X, double Z) p) => Math.Sqrt(p.X * p.X + p.Z * p.Z);
    }

    private static LiveCombat New(params string[] skills) => Holding("sword", null, 1, skills);
    private static LiveCombat Holding(string weapon, string? shield, int seed, params string[] skills)
    {
        var life = LifeEngine.Create(Content, Content.Races["human"], 0); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        Gear Of(string kind) => new() { Kind = kind, Material = Content.Gear[kind].MadeOf.Contains("wood") ? "oak" : "iron", Quality = "standard" }; life.Belongings = new Belongings { Main = Of(weapon), Off = shield is null ? null : Of(shield) };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new Random(seed));
    }
    private static Foe Some(string kind = "dire_boar", int level = 1, double hp = 1e6) { var made = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = made.Def, Level = made.Level, Lf = made.Lf, Armor = made.Armor, MaxHp = hp, Hp = hp }; }
    private static string Champion => Content.Creatures.Values.First(c => c.Tier == "champion" && !c.IsBoss).Id;
    private static void Fight(LiveCombat f, params Foe[] foes) { foreach (var foe in foes) f.Engage(foe); f.FillWill(); f.Advance(0.02); }
    private static double Land(LiveCombat f, string id, Foe foe) { Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.5); var hurt = f.TechniqueLands(foe); for (var i = 0; i < 20; i++) f.Advance(0.05); return hurt; }

    [Fact]
    public void ShieldBashStunsAndNeedsAShield()
    {
        var bare = New("shield_bash"); var boar = Some(); Fight(bare, boar); Assert.Equal(SkillUse.NoShield, bare.StartSkill("shield_bash", [boar])); Assert.Equal(SkillUse.NoShield, bare.Lacks("shield_bash"));
        var f = Holding("sword", "shield", 1, "shield_bash"); Assert.Contains("shield_bash", f.SkillBar); Fight(f, boar); f.FillWill(); var had = f.Will;
        Assert.Equal(SkillUse.Started, f.StartSkill("shield_bash", [boar])); Assert.Equal(had - f.WillCost("shield_bash"), f.Will, 6); Assert.Equal(12, Math.Ceiling(f.WillCost("shield_bash"))); f.Advance(0.5); Assert.True(f.TechniqueLands(boar) > 0); Assert.InRange(f.HelplessFor(boar), 0.9, 1.001);
    }

    [Fact]
    public void FortyBlocksWithAShieldTeachShieldBash()
    {
        foreach (var shield in new[] { null, "shield" })
        {
            var f = Holding("sword", shield, 1); var boar = Some(level: f.Life.LifeLevel); Fight(f, boar);
            for (var i = 0; i < 40; i++) { f.LowerGuard(); f.RaiseGuard(); f.Advance(0.6); while (f.Time < boar.NextAttack) { f.Advance(0.05); } f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; if (!f.Guarding) f.RaiseGuard(); Assert.Contains(f.FoeStrikes(boar, true)!.Value.Outcome, new[] { BlowOutcome.Blocked, BlowOutcome.Parried }); }
            Assert.Equal(shield is null ? 0 : 40, f.Life.Counter(LiveCounters.BlocksWithShield)); boar.Hp = 0.01; f.StartSwing(); f.Advance(0.1); f.SwingLands(boar); for (var i = 0; i < 200 && f.InFight; i++) f.Advance(0.1);
            Assert.Equal(shield is not null, LifeEngine.Knows(f.Life, "shield_bash"));
        }
    }

    [Fact]
    public void EarthshakerReachesEveryoneAround()
    {
        var f = New("earthshaker"); Foe ahead = Some(), behind = Some(), far = Some(); f.Ground = new Field { [ahead] = (0, 1.5), [behind] = (0, -4.5), [far] = (0, 6) }; Fight(f, ahead, behind, far); List<(Foe, double)> also = []; f.AlsoHit += (foe, id, _, threw) => { Assert.Equal("earthshaker", id); also.Add((foe, threw)); };
        Assert.True(Land(f, "earthshaker", ahead) > 0); Assert.True(f.StrikeThrew > 0); Assert.Equal(behind, Assert.Single(also).Item1); Assert.True(also[0].Item2 > 0); Assert.Equal(1e6, far.Hp);
    }

    [Fact]
    public void BladeDanceHitsEveryoneAroundThreeTimes()
    {
        var f = New("blade_dance"); Foe ahead = Some(), behind = Some(), far = Some(); f.Ground = new Field { [ahead] = (0, 1.5), [behind] = (0, -2.9), [far] = (0, 3.6) }; Fight(f, ahead, behind, far); List<Foe> also = []; f.AlsoHit += (foe, _, _, _) => also.Add(foe);
        Assert.True(Land(f, "blade_dance", ahead) > 0); Assert.Equal((2, 3), (also.Count(x => x == ahead), also.Count(x => x == behind))); Assert.Contains("bleed", f.Ails(behind)); Assert.Equal(1e6, far.Hp);
    }

    [Fact]
    public void RapidFireSendsFiveArrowsAtOneFoe()
    {
        var sword = New("rapid_fire"); var boar = Some(); Fight(sword, boar); Assert.Equal(SkillUse.NoBow, sword.StartSkill("rapid_fire", [boar]));
        var f = Holding("bow", null, 1, "rapid_fire"); f.Ground = new Field { [boar] = (0, 20) }; Fight(f, boar); var left = new List<double>(); var hits = new List<double>(); f.ArrowLeft += (_, _) => left.Add(f.Time); f.AlsoHit += (_, _, d, _) => { Assert.True(d > 0); hits.Add(f.Time); };
        f.FillWill(); var before = f.Will - f.WillCost("rapid_fire"); Assert.Equal(16, Math.Ceiling(f.WillCost("rapid_fire"))); Assert.True(f.IsWave("rapid_fire")); Assert.Equal(SkillUse.Started, f.StartSkill("rapid_fire", [boar])); Assert.Equal(0, f.TechniqueLands(boar)); for (var i = 0; i < 300; i++) f.Advance(0.01);
        Assert.Equal((5, 5), (left.Count, hits.Count)); Assert.InRange(left[4] - left[0], 0.44, 0.52); Assert.True(hits[0] - left[0] >= 20 / Content.Config.Assumed.LiveCombat.ArrowMetersPerSecond - 0.011); Assert.Equal(before + Content.Config.Spec.Will.Hit, f.Will, 6);   // only the first builds Will
    }

    [Fact]
    public void ADodgeKeepsTheArrowsOnTheString()
    {
        var boar = Some(); var f = Holding("bow", null, 1, "rapid_fire"); f.Ground = new Field { [boar] = (0, 10) }; Fight(f, boar); var left = 0; f.ArrowLeft += (_, _) => left++; f.FillWill(); f.StartSkill("rapid_fire", [boar]); f.Advance(0.1); ((Field)f.Ground)[boar] = (0, 90); for (var i = 0; i < 200; i++) f.Advance(0.01);
        Assert.Equal((0, 1e6), (left, boar.Hp));   // whoever is out of reach or out of sight by then gets none
    }

    [Theory, InlineData("dire_boar", 1, true, true), InlineData("dire_boar", 1, false, false), InlineData("dire_boar", 9, true, false), InlineData("champion", 1, true, false)]
    public void AssassinateEndsTheWeakOutOfHiding(string kind, int level, bool hides, bool ends)
    {
        if (kind == "champion") kind = Champion;
        var f = New("assassinate"); var foe = Some(kind, level); f.FillWill(); if (hides) { f.Sneak(true); f.Watches(foe, 0.1, 8, 10, 180, false, true); Assert.True(f.Unaware(foe)); }
        Land(f, "assassinate", foe); Assert.Equal(ends, !foe.Alive); if (!ends) Assert.InRange(foe.Hp, 9e5, 999_999.9);
    }

    [Fact]
    public void WarCryFrightensAndLifts()
    {
        var f = New("war_cry", "battle_cry"); Foe boar = Some(), big = Some(Champion), calm = Some(); Fight(f, boar, big); Assert.Equal(10, f.ReachOf("war_cry"));
        Assert.Equal(SkillUse.Started, f.StartSkill("war_cry", [boar, big, calm])); Assert.True(f.Flees(boar)); Assert.False(f.Flees(big)); Assert.False(f.Flees(calm)); Assert.True(f.Shaken(big)); Assert.False(f.Shaken(calm)); Assert.InRange(f.HelplessFor(boar), 1.9, 2.001); Assert.Equal(8, f.CrySecondsLeft, 6);
        f.Advance(7.9); Assert.True(f.CrySecondsLeft > 0); f.Advance(0.2); Assert.Equal(0, f.CrySecondsLeft); Assert.False(f.Shaken(big));
    }

    [Fact]
    public void TheStrongerCryCounts()
    {
        double Blow(params string[] cries)
        {
            var sum = 0.0; for (var seed = 0; seed < 60; seed++) { var f = Holding("sword", null, seed, "war_cry", "battle_cry"); var boar = Some(); Fight(f, boar); foreach (var id in cries) f.Heartened(id); f.StartSwing(); f.Advance(0.1); sum += f.SwingLands(boar); }
            return sum;
        }
        var plain = Blow(); Assert.Equal(1.1, Blow("battle_cry") / plain, 6); Assert.Equal(1.15, Blow("war_cry") / plain, 6); Assert.Equal(1.15, Blow("war_cry", "battle_cry") / plain, 6);
    }

    [Fact]
    public void PinDownHoldsAFoeFromAfar()
    {
        var boar = Some(); var f = Holding("bow", null, 1, "pin_down"); f.Ground = new Field { [boar] = (0, 20) }; Fight(f, boar); f.FillWill(); Assert.Equal(12, Math.Ceiling(f.WillCost("pin_down"))); Assert.Equal(SkillUse.NoBow, New("pin_down").Lacks("pin_down"));
        Assert.Equal(SkillUse.Started, f.StartSkill("pin_down", [boar])); for (var i = 0; i < 100; i++) f.Advance(0.01); Assert.True(boar.Hp < 1e6); Assert.Contains("bind", f.Ails(boar)); for (var i = 0; i < 250; i++) f.Advance(0.01); Assert.DoesNotContain("bind", f.Ails(boar));
    }

    [Fact]
    public void HitsOnThoseWhoRunTeachPinDown()
    {
        var f = New(); var all = Enumerable.Range(0, 8).Select(_ => Some()).ToArray(); Fight(f, all); void Hit(Foe foe) { f.StartSwing(); f.Advance(0.1); Assert.True(f.SwingLands(foe) > 0); f.Advance(2); }
        Hit(all[0]); Assert.Equal(0, f.Life.Counter(LiveCounters.HitsOnFleeing)); foreach (var foe in all) { foe.Running = true; for (var i = 0; i < 4; i++) Hit(foe); }
        Assert.Equal(24, f.Life.Counter(LiveCounters.HitsOnFleeing)); Assert.True(LifeEngine.CheckUnlocks(f.Life).Contains("pin_down"));   // three for each
    }

    [Fact]
    public void ATauntHoldsFourSecondsAndNotAgainForTen()
    {
        var f = New("taunt"); Foe boar = Some(), calm = Some(), big = Some(Champion); Fight(f, boar); f.FillWill(); Assert.Equal(10, f.ReachOf("taunt")); var had = f.Will;
        Assert.Equal(SkillUse.Started, f.StartSkill("taunt", [boar, calm, big])); Assert.Equal(f.WillCost("taunt"), had - f.Will, 6); Assert.Equal(12, Math.Ceiling(f.WillCost("taunt"))); Assert.True(f.Taunts(boar)); Assert.True(f.Taunts(calm)); Assert.False(f.Taunts(big)); f.Advance(3.9); Assert.True(f.Taunts(boar)); f.Advance(0.2); Assert.False(f.Taunts(boar));
        f.FillWill(); Assert.Equal(SkillUse.NoTarget, f.StartSkill("taunt", [boar])); f.Advance(6); Assert.Equal(SkillUse.Started, f.StartSkill("taunt", [boar])); Assert.True(f.Taunts(boar)); Assert.Equal(1e6, boar.Hp); Assert.Equal(0, f.CrySecondsLeft);
    }

    [Fact]
    public void DrawingFoesOffAnAllyTeachesTaunt()
    {
        var f = New(); var boar = Some(); Fight(f, boar); double Drawn() => f.Life.Counter(LiveCounters.AttacksDrawn); void Hit() { f.StartSwing(); f.Advance(0.1); Assert.True(f.SwingLands(boar) > 0); }
        Hit(); f.AimsAt(boar, true); Assert.Equal(0, Drawn());   // it was after nobody else
        f.AimsAt(boar, false); f.Advance(1); f.AimsAt(boar, true); Assert.Equal(0, Drawn());   // it came by itself
        f.AimsAt(boar, false); f.Advance(1); Hit(); f.Advance(6); f.AimsAt(boar, true); Assert.Equal(0, Drawn());   // too late
        for (var i = 1; i < 4; i++) { f.AimsAt(boar, false); f.Advance(1); Hit(); f.Advance(1); f.AimsAt(boar, true); Assert.Equal(Math.Min(2, i), Drawn()); }
    }

    [Fact]
    public void EagleEyeSeesFartherWithABowOnly()
    {
        Assert.Equal((25, 40, 0), (Holding("bow", null, 1).Range, Holding("bow", null, 1, "eagle_eye").Range, New("eagle_eye").Range)); var f = Holding("bow", null, 1, "eagle_eye", "rapid_fire"); Assert.Equal(40, f.FormOf("rapid_fire")!.Plan.Meters); Assert.True(f.Powers.Zooms);
    }

    [Theory, InlineData(true, true), InlineData(false, true), InlineData(true, false)]
    public void PerfectParrySendsTheBlowBack(bool will, bool knows)
    {
        var f = Holding("sword", null, 1, knows ? "perfect_parry" : "parry"); var boar = Some(); if (will) Fight(f, boar); else { f.Engage(boar); f.Advance(0.02); } var had = f.Will; List<(string, double)> back = []; f.AlsoHit += (_, id, d, _) => back.Add((id, d)); while (f.Time < boar.NextAttack) f.Advance(0.05);
        f.RaiseGuard(); f.Advance(0.3); var blow = f.FoeStrikes(boar, true)!.Value; Assert.Equal((BlowOutcome.Parried, 0.0), (blow.Outcome, blow.Damage)); Assert.True(blow.Staggers); if (!will || !knows) { Assert.Empty(back); Assert.Equal(1e6, boar.Hp); return; }
        var (which, much) = Assert.Single(back); Assert.Equal("perfect_parry", which); Assert.Equal(1e6 - much, boar.Hp, 6); Assert.InRange(much, 1, Formulas.Damage(Content.Config.Spec.Combat, 14, LifeEngine.Derive(f.Life).AttackScalar, 0)); Assert.Equal(16, had - f.Will, 6);
    }

    [Fact]
    public void FortressHoldsTheFeetAndTakesTwoThirdsOffEveryBlow()
    {
        double Blows(bool stands)
        {
            var sum = 0.0; for (var seed = 0; seed < 30; seed++) { var f = Holding("sword", null, seed, "fortress"); var boar = Some(); Fight(f, boar); if (stands) { Assert.Equal(SkillUse.Started, f.StartSkill("fortress", [])); Assert.Equal((0, true, true), (f.MoveMultiplier, f.Planted, f.Steady)); } while (f.Time < boar.NextAttack) { f.Advance(0.05); f.FillWill(); } sum += f.FoeStrikes(boar, true)!.Value.Damage; }
            return sum;
        }
        Assert.Equal(1 / 3.0, Blows(true) / Blows(false), 3); var one = New("fortress"); var foe = Some(); Fight(one, foe); Assert.True(one.IsStance("fortress")); one.StartSkill("fortress", []); var had = one.Will; one.Advance(1); Assert.Equal(4, had - one.Will, 6); Assert.True(one.StartDodge()); Assert.Null(one.Stance); Assert.True(one.MoveMultiplier > 0);
    }

    [Fact]
    public void FortressEndsWithTheWillHoweverMuchIsHealed()
    {
        var f = New("fortress"); Fight(f, Some()); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("fortress", [])); var most = f.Will / 4 + 1;
        for (var i = 0; i < most * 20; i++) { f.Advance(0.05); f.Life.Hp = 1e6; } Assert.Null(f.Stance); Assert.True(f.MoveMultiplier > 0);
    }

    /// <summary>In a shared world the server's answer puts a new fight in the place of the old one. Whoever shows arrows and thrown things goes on seeing them.</summary>
    [Fact]
    public void WhoeverShowsThrownThingsSeesThemAfterTheServersAnswer()
    {
        var seen = 0; var before = New(); before.ThingLeft += (_, _) => seen++; var f = New(); f.Replace(before);
        var boar = Some(); f.Ground = new Field { [boar] = (0, 8) }; f.Life.Belongings!.Goods["iron"] = 1; Fight(f, boar); Assert.True(f.PutToThrow("iron")); Assert.Equal(ItemUse.Done, f.Toss(boar)); f.Advance(0.7); Assert.Equal(1, seen);
    }

    [Fact]
    public void AThrownThingLiesWhereItLands()
    {
        var f = New("throwing"); var boar = Some(); f.Ground = new Field { [boar] = (0, 12) }; f.Life.Belongings!.Goods.Clear(); Fight(f, boar); f.FillWill(); Assert.Equal(SkillUse.NothingToThrow, f.StartSkill("throwing", [boar]));
        var own = f.Life.Belongings.Goods; own["drake_scale"] = 1; Assert.Equal(SkillUse.NothingToThrow, f.StartSkill("throwing", [boar])); own["iron"] = 2; own["apple"] = 1; own["linen"] = 1; List<string> lies = []; f.ThingLies += (id, foe) => { Assert.Equal(boar, foe); lies.Add(id); };
        void Go() { f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill("throwing", [boar])); for (var i = 0; i < 200; i++) f.Advance(0.01); }
        var had = own.Values.Sum(); Go(); Assert.Equal(had - 1, own.Values.Sum()); Assert.True(own.ContainsKey("drake_scale") && own.ContainsKey("apple")); Assert.Single(lies); Assert.True(boar.Hp < 1e6); Assert.Equal(1, f.Life.Counter(LiveCounters.ThingsThrown));
        Assert.True(f.PutToThrow("apple")); Go(); Assert.False(own.ContainsKey("apple")); Assert.Single(lies); Assert.Null(f.ToThrow); Assert.True(f.PutToThrow("drake_scale")); Go(); Assert.Equal("drake_scale", lies[^1]);   // food breaks, and what the player chose is theirs to lose
        for (var i = 0; i < 2; i++) Go(); Assert.Equal(3, f.Life.Counter(LiveCounters.ThingsThrown));   // three with the same foe
    }

    [Fact]
    public void AnybodyCanThrowWhatLiesOnTheBelt()
    {
        var f = New(); var boar = Some(); f.Ground = new Field { [boar] = (0, 8) }; f.Life.Belongings!.Goods.Clear(); f.Life.Belongings.Goods["iron"] = 3; f.Life.Belongings.Goods["healing_draught"] = 1; Fight(f, boar); Assert.Equal(["healing_draught"], f.Belt); Assert.Equal(ItemUse.NotHere, f.Toss(boar));
        Assert.False(f.PutToThrow("healing_draught")); Assert.True(f.PutToThrow("iron")); Assert.Equal(["healing_draught", "iron"], f.Belt); Assert.Equal("iron", f.AtHand); Assert.Equal(ItemUse.NoNeed, f.Toss(null)); var had = f.Will;
        Assert.Equal(ItemUse.Done, f.Toss(boar)); f.Advance(0.7); Assert.Equal(ItemUse.NotYet, f.Toss(boar)); f.Advance(1); Assert.InRange(1e6 - boar.Hp, 0.1, 1.3 * Formulas.Damage(Content.Config.Spec.Combat, 2, LifeEngine.Derive(f.Life).AttackScalar, 0)); Assert.Equal(2, f.Life.Belongings.Goods["iron"]); Assert.True(f.Will >= had); Assert.Equal(ItemUse.Done, f.Toss(boar));
    }
}
