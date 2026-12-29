using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Status effects and healing in a played fight: the tables of the Numbers tab, on creatures and on the player.</summary>
public class AilmentTests
{
    /// <summary>Luck that is always the same, so two blows of the same power hurt the same.</summary>
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }
    private static StatusSpec Status => Spec.Status;

    private static LiveCombat Start(string race = "human", Random? luck = null, bool things = true, params string[] skills)
    {
        var life = NewLife(race); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.CurrentRegion = "sunfields";
        if (things) Outfit.Begin(life, Outfit.FirstWeapons(Content).First(g => g.Kind == "sword")); return new LiveCombat(Content, life, Content.Regions["sunfields"], luck ?? new Even());
    }
    private static Foe Endless(string id = "dire_boar") => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
    private static double Full(LiveCombat f) => LifeEngine.Derive(f.Life).MaxHp;
    private static void Wait(LiveCombat f, double seconds) { for (var i = 0; i < Math.Round(seconds * 20); i++) f.Advance(0.05); }
    private static double Hits(LiveCombat f, Foe foe) { var swing = f.StartSwing()!; var damage = f.SwingLands(foe); f.Advance(swing.Seconds + 1e-9); return damage; }
    /// <summary>A plain blow of power 3 on an unarmored foe.</summary>
    private static double Plain(double power = 3) => Formulas.Damage(Spec.Combat, power, 1, 0);

    // ---- the table ----------------------------------------------------------------------------

    [Fact]
    public void TheFifteenEffectsOfTheNumbersTabAreInTheRules()
    {
        // thirteen are on the list; a shield and a stagger work in ways of their own
        Assert.Equal(["burn", "bleed", "poison", "rot", "slow", "chill", "weaken", "heavy_slow", "bind", "blind", "sleep", "fear", "stun"], Status.Effects.Keys);
        Assert.Equal([4, 6, 10, 4, 4, 4, 8, 3, 2, 2, 6, 2, 1], Status.Effects.Values.Select(e => e.Seconds));
        Assert.Equal(["heavy_slow", "bind", "blind", "sleep", "fear", "stun"], Status.Effects.Where(e => e.Value.Control).Select(e => e.Key));
        foreach (var id in Status.Effects.Keys) Assert.True(Content.Strings.ContainsKey($"effect.{id}.name") && Content.Strings.ContainsKey($"effect.{id}.now"), id);
    }

    [Theory]
    [InlineData("burn", 4)]
    [InlineData("bleed", 6)]
    [InlineData("poison", 10)]
    [InlineData("rot", 4)]
    public void WhatHarmsDealsItsPowerBitByBitAndThenEnds(string effect, int times)
    {
        var f = Start(); var foe = Endless(); double damage = 0; var n = 0; f.Harmed += (who, what, d) => { Assert.Same(foe, who); Assert.Equal(effect, what); damage += d; n++; };
        Assert.True(f.Inflict(foe, effect, 5)); Wait(f, times + 1); Assert.Equal(times, n); Assert.Equal(Plain(5), damage, 6); Assert.Empty(f.Ails(foe));
    }

    [Fact]
    public void TheSameEffectAgainStartsOverAndTheStrongerStays()
    {
        var f = Start(); var foe = Endless(); double damage = 0; var n = 0; f.Harmed += (_, _, d) => { damage += d; n++; };
        f.Inflict(foe, "burn", 4); Wait(f, 2.5); f.Inflict(foe, "burn", 2); Wait(f, 6);
        Assert.Equal(6, n); Assert.Equal(6 * Plain(1), damage, 6);
        n = 0; f.Inflict(foe, "burn", 4); f.Inflict(foe, "bleed", 6); Wait(f, 8); Assert.Equal(10, n);   // different ones run side by side
    }

    [Fact]
    public void OnlyASkillThatSaysSoStacks()
    {
        var a = new Ailing(); a.Begin(Status, "poison", 0, 10); a.Begin(Status, "poison", 0, 10); Assert.Equal(1, a.Running["poison"].Stacks);
        for (var i = 0; i < 5; i++) a.Begin(Status, "poison", 0, 10, stacks: 3); Assert.Equal(3, a.Running["poison"].Stacks);
    }

    // ---- control ---------------------------------------------------------------------------------

    [Fact]
    public void ControlHoldsHalfThenAQuarterThenNotAtAll()
    {
        var a = new Ailing(); Assert.Equal(2, a.Begin(Status, "bind", 0)); Assert.Equal(3, a.Begin(Status, "sleep", 2)); Assert.Equal(0.25, a.Begin(Status, "stun", 5)); Assert.Equal(0, a.Begin(Status, "blind", 6));
        Assert.Equal(4, a.Begin(Status, "slow", 6));   // a slow is no control
        Assert.Equal(0, a.Begin(Status, "blind", 5.25 + 14.9)); Assert.Equal(2, a.Begin(Status, "blind", 5.25 + 15.1));
    }

    [Fact]
    public void BigFoesAreHeldForLess()
    {
        foreach (var (tier, by) in new[] { ("lesser", 1.0), ("champion", 0.5), ("calamity", 0.25) })
        {
            var f = Start(); var foe = new Foe { Def = new CreatureDef { Id = "stand_in", Tier = tier }, Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = 0 };
            Assert.True(f.Inflict(foe, "stun")); Assert.Equal(by, f.HelplessFor(foe), 6);
            foreach (var id in new[] { "sleep", "bind" }) Assert.Equal(tier != "calamity", f.Inflict(foe, id));
        }
    }

    [Fact]
    public void AHelplessFoeStrikesNobodyAndPainWakesASleeper()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); Assert.True(f.Inflict(foe, "sleep")); Wait(f, 5.9); Assert.Null(f.FoeStrikes(foe, true)); Assert.Equal(0, f.Moves(foe)); Wait(f, 0.2); Assert.NotNull(f.FoeStrikes(foe, true));
        var g = Start(); foe = Endless(); g.Inflict(foe, "sleep"); Hits(g, foe); Assert.Equal(0, g.HelplessFor(foe)); Assert.Empty(g.Ails(foe));
    }

    [Fact]
    public void SlowChillWeakenAndBlindDoWhatTheTableSays()
    {
        var f = Start(); var foe = Endless(); foreach (var id in new[] { "slow", "chill", "weaken", "blind" }) f.Inflict(foe, id);
        Assert.Equal(0.7, f.Moves(foe)); Assert.Equal(0.8, f.Acts(foe)); f.Inflict(foe, "heavy_slow"); Assert.Equal(0.4, f.Moves(foe));   // the worse of two that do the same

        var plain = Start(); var other = Endless(); plain.Engage(other); Wait(plain, 2); var whole = plain.FoeStrikes(other, true)!.Value.Damage;
        var g = Start(); foe = Endless(); g.Engage(foe); Wait(g, 2); g.Inflict(foe, "weaken"); g.Inflict(foe, "chill"); Assert.Equal(whole * 0.8, g.FoeStrikes(foe, true)!.Value.Damage, 6);
        Assert.Equal(Config.Assumed.Combat.CreatureAttackIntervalSeconds / 0.8, foe.NextAttack - g.Time, 6);

        var missed = 0; var luck = new Random(4); for (var i = 0; i < 400; i++) { var h = Start(luck: luck); foe = Endless(); h.Engage(foe); Wait(h, 2); h.Inflict(foe, "blind"); if (h.FoeStrikes(foe, true)!.Value.Outcome == BlowOutcome.Missed) missed++; }
        Assert.InRange(missed / 400.0, 0.34, 0.46);
    }

    // ---- on the player ----------------------------------------------------------------------------

    [Fact]
    public void ThePlayerSuffersTheSameWay()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); f.Suffer("slow", by: foe); Assert.Equal(0.7, f.Freedom); Assert.Equal(0.7 * Start().MoveMultiplier, f.MoveMultiplier, 6); Assert.True(f.StartDodge());
        f = Start(); f.Engage(foe); f.Suffer("bind"); Assert.True(f.Rooted); Assert.False(f.StartDodge()); Assert.NotNull(f.StartSwing());
        f = Start(); f.Engage(foe); f.Suffer("stun"); Assert.True(f.Helpless); Assert.Null(f.StartSwing()); Assert.False(f.StartDodge()); f.RaiseGuard(); Assert.False(f.Guarding); Wait(f, 1.05); Assert.NotNull(f.StartSwing());
        f = Start(); f.Engage(foe); f.Suffer("fear", by: foe); Assert.Same(foe, f.RunsFrom); Wait(f, 2.05); Assert.Null(f.RunsFrom);
        f = Start(); f.Suffer("weaken"); Assert.Equal(0.8, Hits(f, Endless()) / Hits(Start(), Endless()), 6);
        f = Start(); f.Suffer("chill"); Assert.Equal(1 / 0.8, f.StartSwing()!.Seconds / Start().StartSwing()!.Seconds, 6);
        f = Start(); f.Suffer("sleep"); Wait(f, 1); foe = Endless(); f.FoeStrikes(foe, true); Wait(f, 2); f.FoeStrikes(foe, true); Assert.False(f.Helpless);
    }

    [Fact]
    public void AFightIsNotOverWhileThePlayerStillBleedsAndPoisonCanKill()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); f.Suffer("bleed", 3, by: foe); foe.Hp = 0; Assert.Null(f.Advance(0.05)); Wait(f, 5.5); Assert.True(f.InFight); Assert.True(f.Life.Hp < Full(f)); Wait(f, 1); Assert.False(f.InFight);
        f = Start(); foe = Endless(); f.Engage(foe); f.Life.Hp = 1; f.Suffer("poison", 60, by: foe); Wait(f, 1.1); Assert.True(f.Fallen); Assert.Equal("dire_boar", f.KilledBy); Assert.Empty(f.OwnAils);
        f = Start(); f.Life.Hp = 1; f.Suffer("poison", 60); Wait(f, 11); Assert.False(f.Fallen);   // but not in peace
    }

    [Fact]
    public void AShieldTakesWhatComesFirst()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); Wait(f, 2); f.RaiseWard(100); Assert.Equal(250, f.WardLeft, 6); Assert.Equal(0, f.FoeStrikes(foe, true)!.Value.Damage); Assert.InRange(f.WardLeft, 1, 249); Assert.Equal(Full(f), f.Life.Hp); Wait(f, 8); Assert.Equal(0, f.WardLeft);
    }

    // ---- who does what ------------------------------------------------------------------------------

    [Fact]
    public void ASwordsLastBlowBleedsOnlyAFoeThatDoesNotBleedYet()
    {
        var f = Start(); var foe = Endless(); double later = 0; f.Harmed += (_, id, d) => { Assert.Equal("bleed", id); later += d; };
        double Chain() => Hits(f, foe) + Hits(f, foe) + Hits(f, foe);
        Assert.Equal(Plain(3.8), Chain(), 6); Assert.Equal(["bleed"], f.Ails(foe)); Assert.Equal(Plain(4.8), Chain(), 6); Assert.Equal(Plain(4.8), Chain(), 6);   // the whole blow at once while it bleeds
        Wait(f, 6); Assert.Equal(Plain(1), later, 6); Assert.Empty(f.Ails(foe)); Assert.Equal(Plain(3.8), Chain(), 6);
    }

    [Fact]
    public void ALifeWithoutThingsBleedsNobody() { var f = Start(things: false); var foe = Endless(); for (var i = 0; i < 3; i++) Hits(f, foe); Assert.Empty(f.Ails(foe)); }

    [Fact]
    public void TouchesLeaveTheirMark()
    {
        double Whole(string id, string? mark)
        {
            var f = Start(skills: id); var foe = Endless(); double total = 0; f.Harmed += (_, _, d) => total += d; Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.1); total += f.TechniqueLands(foe);
            Assert.Equal(mark is null ? [] : [mark], f.Ails(foe)); Wait(f, 5); return total;
        }
        Assert.Equal(Plain(6), Whole("ember_touch", "burn"), 6); Assert.Equal(Plain(6), Whole("frost_grip", "slow"), 6); Assert.Equal(Plain(6), Whole("static_palm", null), 6);
    }

    [Fact]
    public void LightFlareHurtsAndBlindsEveryoneItReaches()
    {
        var f = Start(skills: "light_flare"); Foe[] foes = [Endless(), Endless(), Endless()]; Assert.Equal(5, f.ReachOf("light_flare")); Assert.Equal(SkillUse.NoTarget, f.StartSkill("light_flare", []));
        var hurt = new List<double>(); f.Flared += (_, d) => hurt.Add(d); Assert.Equal(SkillUse.Started, f.StartSkill("light_flare", foes)); Assert.Equal(3, hurt.Count); Assert.All(hurt, d => Assert.Equal(Plain(), d, 6)); Assert.All(foes, x => Assert.Equal(["blind"], f.Ails(x)));
        Assert.Null(f.CurrentTechnique); Assert.Equal(0, f.TechniqueLands(foes[0]));
    }

    [Fact]
    public void OnlyTheGuardiansRuneSlowsAndAGuardKeepsItOff()
    {
        (double Damage, bool Slowed) Struck(string id, bool melee, bool guard = false, bool costs = true)
        {
            var f = Start(); var foe = Endless(id); f.Engage(foe); Wait(f, 2); if (guard) { f.RaiseGuard(); Wait(f, 1); } var d = f.FoeStrikes(foe, true, melee)!.Value.Damage; return (d, f.OwnAils.Count > 0);
        }
        var rune = Struck("rune_guardian", melee: false); var blade = Struck("rune_guardian", melee: true); Assert.True(rune.Slowed); Assert.False(blade.Slowed); Assert.Equal(0.75, rune.Damage / blade.Damage, 6);
        Assert.False(Struck("rune_guardian", melee: false, guard: true).Slowed);
        Assert.Equal(["rune_guardian"], Config.Assumed.LiveCreatures.Inflicts.Keys);
    }

    // ---- healing --------------------------------------------------------------------------------------

    [Fact]
    public void ADraughtTakesASecondAndTheNextOneHalfAMinute()
    {
        var f = Start(); Assert.Equal(["healing_draught"], f.Belt); Assert.Equal(ItemUse.NoNeed, f.Use("healing_draught")); f.Life.Hp = 10; f.Engage(Endless());
        Assert.Equal(ItemUse.Done, f.Use("healing_draught")); Assert.Equal("healing_draught", f.Taking); Assert.Null(f.StartSwing()); Wait(f, 0.9); Assert.Equal(10, f.Life.Hp, 6); Wait(f, 0.15);
        Assert.Equal(10 + 0.3 * Full(f), f.Life.Hp, 6); Assert.Equal(1, f.Life.Belongings!.Goods["healing_draught"]); Assert.Equal(ItemUse.NotYet, f.Use("healing_draught")); Assert.InRange(f.PotionReadyIn, 29.5, 30);
        Wait(f, 30); f.Life.Hp = 10; Assert.Equal(ItemUse.Done, f.Use("healing_draught")); Wait(f, 1.1); Assert.Empty(f.Belt); Assert.Equal(ItemUse.NotHere, f.Use("healing_draught"));
    }

    [Fact]
    public void ADodgeBreaksADrinkOffForFreeAndABlowDoesNot()
    {
        var f = Start(); f.Life.Hp = 20; var foe = Endless(); f.Engage(foe); f.Use("healing_draught"); Wait(f, 0.5); Assert.True(f.StartDodge()); Assert.Null(f.Taking); Wait(f, 1); Assert.Equal(20, f.Life.Hp, 6); Assert.Equal(2, f.Life.Belongings!.Goods["healing_draught"]); Assert.Equal(0, f.PotionReadyIn);
        foe.NextAttack = 0; f.Life.Hp = 50; f.Use("healing_draught"); Wait(f, 0.5); var blow = f.FoeStrikes(foe, true)!.Value.Damage; Assert.True(blow > 0); Assert.NotNull(f.Taking); Wait(f, 0.6); Assert.Equal(Math.Min(Full(f), 50 - blow + 0.3 * Full(f)), f.Life.Hp, 6);
        f.Life.Hp = 20; Wait(f, 31); f.Use("healing_draught"); f.Suffer("stun"); Assert.Null(f.Taking);
    }

    [Fact]
    public void AManaDraughtFillsMotesAndSharesTheWait()
    {
        var f = Start(); var own = f.Life.Belongings!; own.Goods["mana_draught"] = 1; f.Life.Motes = 0; f.Life.Hp = 10; f.Engage(Endless()); f.Use("mana_draught"); var flow = f.Flow; Wait(f, 1.05); Assert.InRange(f.Life.Motes, 0.3 * f.MaxMotes + flow, 0.3 * f.MaxMotes + flow * 1.2); Assert.Equal(ItemUse.NotYet, f.Use("healing_draught"));
    }

    [Fact]
    public void ABandageWorksInPeaceStopsBleedingAndAFightBreaksItOff()
    {
        var f = Start(); f.Life.Belongings!.Goods["bandage"] = 3; f.Life.Hp = 10; f.Suffer("bleed", 0.6); Assert.Equal(ItemUse.Done, f.Use("bandage")); Assert.Empty(f.OwnAils); Assert.True(f.Mending); Assert.Equal(ItemUse.NoNeed, f.Use("bandage"));
        var rest = Config.Assumed.Pacing.RestHpRegenPerSecond * Full(f); Wait(f, 5); Assert.Equal(10 + 5 * (0.01 * Full(f) + rest), f.Life.Hp, 1);
        var foe = Endless(); f.Engage(foe); f.Advance(0.05); var kept = f.Life.Hp; Assert.False(f.Mending); Wait(f, 3); Assert.Equal(kept, f.Life.Hp); Assert.Equal(ItemUse.NotNow, f.Use("bandage"));
    }

    [Theory]
    [InlineData("human", 1)]
    [InlineData("slime", 1)]
    [InlineData("clay_golem", 0)]
    [InlineData("iron_golem", 0)]
    [InlineData("homunculus", 2)]
    [InlineData("skeleton", 0)]
    public void PotionsWorkOnBodiesThatCanDrinkThem(string race, double by)
    {
        if (!Content.Races.ContainsKey(race)) return; var life = NewLife(race); Assert.Equal(by, Outfit.Helps(life)); Outfit.Begin(life, null); Assert.Equal(by > 0 ? 2 : 0, life.Belongings!.Goods.GetValueOrDefault("healing_draught"));
        var f = new LiveCombat(Content, life, Content.Regions["sunfields"], new Even()); life.Belongings.Goods["healing_draught"] = 1; life.Hp = 1; f.Engage(Endless()); Assert.Equal(by > 0 ? ItemUse.Done : ItemUse.NoHelp, f.Use("healing_draught")); Wait(f, 1.1); Assert.Equal(1 + by * 0.3 * Full(f), life.Hp, 6);
    }

    [Fact]
    public void RotStopsHealingAndRestWaitsEightSeconds()
    {
        var f = Start(); f.Engage(Endless()); f.Life.Hp = 30; f.Suffer("rot", 0.01); Assert.Equal(ItemUse.NoNeed, f.Use("healing_draught"));
        f = Start(); var foe = Endless(); f.Life.Hp = 10; Hits(f, foe); foe.Hp = 0; Wait(f, 7); Assert.False(f.InFight); Assert.Equal(10, f.Life.Hp, 6); Wait(f, 3); Assert.True(f.Life.Hp > 10);
        f = Start(things: false); foe = Endless(); f.Life.Hp = 10; Hits(f, foe); foe.Hp = 0; Wait(f, 2); Assert.True(f.Life.Hp > 10);   // a life without things rests as it always did
    }

    [Fact]
    public void MendIsLearnedByHandAndHealsOnlyItsCaster()
    {
        Assert.False(Start().Weave("mend"));   // built, but not offered until the dungeon is hard enough for it
        var open = ContentSet.Load(TestData.DataDir); open.Skills["mend"].Offered = true;
        LiveCombat Offering() => new(open, LifeEngine.Create(open, open.Races["human"], 0), open.Regions["sunfields"], new Even());
        var f = Offering(); f.Engage(Endless()); f.Life.Hp = 10; f.Advance(0.01); Assert.False(f.Weave("mend")); f = Offering(); Assert.True(f.Weave("mend")); Assert.Equal(16, f.HealingOf(8), 6); Assert.Equal(5, f.MoteCost("mend")); f.Life.Hp = 10; double got = 0; f.Healed += d => got += d;
        void Cast() { Assert.Equal(SkillUse.Started, f.StartSkill("mend", [])); Assert.True(f.Casting); for (var i = 0; i < 60 && f.Casting; i++) { f.Advance(0.05); Assert.Null(f.Release()); } Assert.False(f.Casting); }
        Cast(); Assert.Equal(16, got, 6); Assert.Equal(1, f.CastsOf("mend"));
        for (var i = 0; i < 4; i++) { Wait(f, 5); Cast(); } Assert.True(f.Life.Skills.ContainsKey("mend"));
        Assert.Empty(f.Life.Lifetime); Assert.DoesNotContain(f.Life.Counters.Keys, k => k.Contains("heal") || k.Contains("wound"));   // no kind deed, whatever it closes
    }

    [Fact]
    public void WhoeverIsWokenByDamageActsAgainAtOnce()
    {
        var f = Start(); var foe = Endless(); f.Engage(foe); Wait(f, 2); f.Inflict(foe, "sleep"); Assert.Equal(f.Time + 6, foe.NextAttack, 6); Hits(f, foe); Assert.True(foe.NextAttack <= f.Time); Assert.NotNull(f.FoeStrikes(foe, true));
        foe = Endless(); f.Inflict(foe, "sleep"); f.Inflict(foe, "stun"); Hits(f, foe); Assert.DoesNotContain("sleep", f.Ails(foe)); Assert.True(foe.NextAttack > f.Time);   // a stun isn't over because of a blow
    }

    // ---- several players around one creature ---------------------------------------------------

    /// <summary>Two players of one region. The second one's own time is 7 s behind the first one's.</summary>
    private static (LiveCombat A, LiveCombat B, Foe Foe) Two()
    {
        LiveCombat One() => new(Content, NewLife(), Content.Regions["sunfields"], new Even()) { Shared = new SharedFight() };
        var (a, b) = (One(), One()); a.Advance(7); a.Shared!.Ahead = 7; return (a, b, Endless());
    }

    [Fact]
    public void WhatACreatureSuffersIsTheSameForEverybodyWhoFightsIt()
    {
        var (a, b, foe) = Two(); a.Engage(foe); b.Engage(foe); Assert.True(a.Inflict(foe, "sleep"));
        Assert.Equal(6, a.HelplessFor(foe), 6); Assert.Equal(6, b.HelplessFor(foe), 6); Assert.True(b.Sleeps(foe)); Assert.Equal(0, b.Moves(foe)); Assert.Equal(["sleep"], b.Ails(foe)); foe.NextAttack = 0; Assert.Null(b.FoeStrikes(foe, true));
        Hits(b, foe); Assert.Equal(0, a.HelplessFor(foe)); Assert.Empty(a.Ails(foe));   // the other one woke it
    }

    [Fact]
    public void ControlHoldsOneCreatureAsShortlyForTwoAsForOne()
    {
        var (a, b, foe) = Two(); Assert.True(a.Inflict(foe, "stun")); Assert.Equal(1, a.HelplessFor(foe), 6); a.Advance(1.01); b.Advance(1.01);
        Assert.True(b.Inflict(foe, "stun")); Assert.Equal(Status.ControlShares[1], b.HelplessFor(foe), 6);
    }

    [Fact]
    public void WhatBurnsIsTheDoingOfWhoeverLitIt()
    {
        var (a, b, foe) = Two(); a.Engage(foe); b.Engage(foe); int byA = 0, byB = 0; a.Harmed += (_, _, _) => byA++; b.Harmed += (_, _, _) => byB++;
        a.Inflict(foe, "burn", 8); for (var i = 0; i < 100; i++) { a.Advance(0.05); b.Advance(0.05); } Assert.Equal((4, 0), (byA, byB)); Assert.Empty(b.Ails(foe));
        a.Inflict(foe, "burn", 8); b.Inflict(foe, "burn", 4); Assert.True(a.Did(foe.Ailing!.Running["burn"]));   // the stronger one stays
        b.Inflict(foe, "burn", 12); Assert.True(b.Did(foe.Ailing.Running["burn"]));
    }

    [Fact]
    public void WhoeverFallsTakesTheirFireWithThemButNotTheSleep()
    {
        var (a, b, foe) = Two(); a.Engage(foe); b.Engage(foe); a.Inflict(foe, "burn", 8); a.Inflict(foe, "bind"); b.Inflict(foe, "poison", 5); a.Life.Hp = 0; a.Advance(0.05); Assert.False(a.InFight);
        Assert.Equal(["bind", "poison"], b.Ails(foe).Order()); Wait(b, 2.1); Assert.Equal(["poison"], b.Ails(foe));
    }

    [Fact]
    public void AFightOfOnesOwnLeavesNothingBehind()
    {
        var f = Start(); var foe = Endless(); f.Inflict(foe, "bind"); Assert.NotNull(foe.Ailing); f.Life.Hp = 0; f.Advance(0.05); Assert.False(f.InFight); Assert.Null(foe.Ailing);
    }
}
