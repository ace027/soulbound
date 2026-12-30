using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Gear, coin and loot: what they are worth, what they change in a fight, and that Standard gear changes nothing.</summary>
public class ItemTests
{
    private static ItemsSpec Items => Spec.Items;
    private static Gear Piece(string kind, string material, string quality = "standard", string? aspect = null, double condition = 1) => new() { Kind = kind, Material = material, Quality = quality, Aspect = aspect, Condition = condition };

    /// <summary>A life with these things in hand and on its body.</summary>
    private static LiveCombat With(Gear? main, Gear? off = null, Gear? suit = null, string race = "human", int seed = 1, bool even = true, params string[] skills)
    {
        var life = NewLife(race); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        life.CurrentRegion = "sunfields"; life.Belongings = new Belongings { Main = main, Off = off, Suit = suit }; return new LiveCombat(Content, life, Content.Regions["sunfields"], even ? new Even() : new SavedLuck((ulong)seed));
    }
    private static Foe Endless(string id = "dire_boar", double armor = 10) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = 1e9, MaxHp = 1e9, Armor = armor };
    private static Gear Sword => Piece("sword", "iron");
    private static Gear Jerkin => Piece("jerkin", "leather");

    /// <summary>Luck that is always the same, so two blows of the same power hurt the same.</summary>
    private sealed class Even : Random { public override double NextDouble() => 0.5; protected override double Sample() => 0.5; }

    /// <summary>One whole chain on a foe: its damage with what bleeds out later, how long it took and the Will it earned.</summary>
    private static (double Damage, double Seconds, double Will) Chain(LiveCombat f, Foe? foe = null)
    {
        foe ??= Endless(); double damage = 0, seconds = 0, will = f.Will; f.Harmed += (_, _, d) => damage += d;
        for (var i = 0; i < 3; i++) { var swing = f.StartSwing()!; damage += swing.Shot ? f.ArrowLands(swing, foe) : f.SwingLands(foe); seconds += swing.Seconds; f.Advance(swing.Seconds + 1e-9); }
        will = f.Will - will; f.Advance(6); return (damage, seconds, will);
    }

    // ---- as today --------------------------------------------------------------------

    /// <summary>The game's content as it was before there were status effects in play, but for those that were there from the start.</summary>
    private static readonly Lazy<ContentSet> Quiet = new(() =>
    {
        var c = ContentSet.Load(DataDir); c.Gear["sword"].LastBlowBleeds = 0; c.Config.Spec.Healing.RestAfterSeconds = 0; c.Config.Assumed.LiveCreatures.Inflicts.Clear();
        foreach (var s in c.Skills.Values) s.Inflicts = null; c.Will.Pressure.FromShare = 2; c.Will.Races.Drive.Clear(); c.Will.Races.WillPerKill.Clear(); c.Will.Gains.StrongerFoePerSecond = 0; return c;
    });

    /// <summary>Two minutes of a fight with everything a hand can do, told to the last digit.</summary>
    private static string Told(LifeState life, ulong seed, bool kit)
    {
        string[] skills = ["power_strike", "ember_touch", "ember_bolt", "tide_bolt", "gust_step", "mana_shield", "second_wind", "berserker", "adrenaline", "counterblow", "parry", "battle_cry", "tactical_retreat", "backstab", "feint", "unarmed_mastery"];
        foreach (var id in skills) life.Skills[id] = new SkillState { Id = id }; life.LifeLevel = 9; if (kit) Outfit.Begin(life, Outfit.FirstWeapons(life.Content).First(g => g.Kind == "sword")); life.Hp = LifeEngine.Derive(life).MaxHp; life.Motes = LifeEngine.Derive(life).MaxMotes;
        var luck = new SavedLuck(seed); var hands = new Random((int)seed); var f = new LiveCombat(life.Content, life, life.Content.Regions["sunfields"], luck); Bolt? bolt = null; double dealt = 0, taken = 0, will = 0, motes = 0; int landed = 0, dodged = 0;
        var foes = new[] { "dire_boar", "bandit", "rune_guardian" }.Select(id => { var m = Combat.MakeFoe(life.Content, life.Content.Creatures[id], 7); return new Foe { Def = m.Def, Level = 7, Lf = m.Lf, Armor = m.Armor, MaxHp = 1e9, Hp = 1e9 }; }).ToList();
        for (var i = 0; i < 7200; i++)
        {
            switch (hands.Next(24))
            {
                case 0 or 1 or 2 or 3: f.StartSwing(); break; case 4: f.RaiseGuard(); break; case 5: f.LowerGuard(); break; case 6: if (f.StartDodge()) dodged++; break; case 7: f.StartSkill(skills[hands.Next(skills.Length)], foes); break;
                case 8 or 9 or 10: dealt += Hit(f.SwingLands(foes[hands.Next(3)], hands.Next(180))); break; case 11: dealt += Hit(f.TechniqueLands(foes[hands.Next(3)], hands.Next(180))); break;
                case 12 or 13: foreach (var foe in foes) taken += f.FoeStrikes(foe, hands.Next(3) > 0, foe.Def.Id != "rune_guardian")?.Damage ?? 0; break; case 14: if (bolt is not null) dealt += Hit(f.BoltLands(bolt, foes[hands.Next(3)])); bolt = null; break;
            }
            bolt ??= f.Release(); f.Advance(1 / 60.0); will += f.Will; motes += life.Motes; if (life.Hp < 20) life.Hp += 200;
        }
        double Hit(double d) { if (d > 0) landed++; return d; }
        return FormattableString.Invariant($"{landed} {dodged} {dealt:F6} {taken:F6} {will:F6} {motes:F6} {life.Hp:F6} {f.MoveMultiplier:F6} {luck.State}");
    }

    /// <summary>These lines were written down by the game as it was before there was any gear (dev 2663fd2). A Standard sword and Standard light armor must never change them, nor may a Slime's own blows, once bleeding, burning touches the wait before resting, and what Battle Will adds by itself are taken away.</summary>
    [Theory]
    [InlineData("human", "338 29 2818.327818 672.272753 498175.212206 272010.000000 205.167247 1.000000 17882216588444012852")]
    [InlineData("elf", "337 29 2812.753897 678.824670 687745.043361 272010.000000 61.975330 1.000000 6481501769120814367")]
    [InlineData("dwarf", "337 29 2812.753897 678.824670 687745.043361 272010.000000 61.975330 1.000000 6481501769120814367")]
    [InlineData("beastfolk", "337 29 2812.753897 678.824670 687745.043361 272010.000000 61.975330 1.000000 6481501769120814367")]
    [InlineData("goblin", "340 28 2835.661070 690.751380 625458.046907 236010.000000 21.888620 1.100000 3790158079671306590")]
    [InlineData("slime", "338 29 3087.401065 806.727304 564030.706081 200010.000000 77.752696 1.000000 17882216588444012852")]   // with its own body, because it holds nothing
    public void AFightInStandardLightArmorIsExactlyWhatItWasBeforeGear(string race, string before)
    {
        LifeState Life() => LifeEngine.Create(Quiet.Value, Quiet.Value.Races[race], 0);
        Assert.Equal(before, Told(Life(), 11, kit: false));
        Assert.Equal(before, Told(Life(), 11, kit: true));
    }

    [Fact]
    public void ALifeWithoutThingsIsDerivedAsBefore()
    {
        foreach (var race in Content.Races.Values) { var l = NewLife(race.Id); l.Stage = 3; Assert.Equal(race.BaseArmor * Formulas.FormMultiplier(Spec, 3), LifeEngine.Derive(l).Armor, 9); }
        var human = NewLife(); Outfit.Begin(human, null); Assert.Equal(LifeEngine.Derive(NewLife()), LifeEngine.Derive(human));
    }

    /// <summary>Whoever can't use gear fights with claws and hide that improve by stage. A Living Armor holds a weapon, and is its own armor.</summary>
    [Fact]
    public void ClawsAndHideOfBodiesWithoutGearImproveByStage()
    {
        foreach (var race in Content.Races.Values.Where(r => r.NoHands || r.NoGear || r.OwnArmor))
            foreach (var (stage, by) in new[] { (1, 1.0), (2, 1.0), (3, 1.15), (5, 1.3), (7, 1.5) })
            {
                var l = NewLife(race.Id); l.Stage = stage; Outfit.Begin(l, null); Assert.Null(l.Belongings!.Suit); Assert.Equal(race.BaseArmor * by, Outfit.Armor(l), 9); Assert.Equal(race.OwnArmor, l.Belongings.Main is not null); Assert.Equal(race.OwnArmor ? 1 : by, Outfit.Edge(l), 9);
            }
        Assert.Equal(["living_armor"], Content.Races.Values.Where(r => r.OwnArmor).Select(r => r.Id)); var armor = With(null, race: "living_armor"); armor.Life.Belongings!.Bag.Add(new Gear { Kind = "plate", Material = "iron" }); Assert.Equal(ItemUse.CantHold, armor.Wear(armor.Life.Belongings.Bag[0]));
    }

    // ---- weapons ------------------------------------------------------------------------

    /// <summary>Seconds, power and Will of a whole chain against a sword's, as the Numbers tab has them.</summary>
    [Theory]
    [InlineData("sword", "iron", 1.0, 1.0, 1.0)]
    [InlineData("spear", "iron", 1.2, 1.2, 1.2)]
    [InlineData("bow", "oak", 1.0, 2.6 / 3, 0.75)]
    [InlineData("wraps", "leather", 0.8, 0.8, 0.8)]
    [InlineData("staff", "oak", 1.2, 2.9 / 3, 1.2)]
    [InlineData("wand", "oak", 1.0, 0.8, 1.0)]
    [InlineData("warhammer", "iron", 1.6, 1.6, 1.6)]
    public void EachWeaponKeepsItsOwnPace(string kind, string material, double seconds, double damage, double will)
    {
        var (d0, s0, w0) = Chain(With(Sword), Endless(armor: 0)); var (d, s, w) = Chain(With(Piece(kind, material)), Endless(armor: 0));
        Assert.Equal(seconds, s / s0, 6); Assert.Equal(damage, d / d0, 6); Assert.Equal(will, w / w0, 6);
    }

    [Fact]
    public void AHammerGoesThroughPartOfAnArmorAndItsLastBlowStaggers()
    {
        double Through(string kind, double armor) => Chain(With(Piece(kind, "iron")), Endless(armor: armor)).Damage / Chain(With(Piece(kind, "iron")), Endless(armor: 0)).Damage;
        Assert.Equal(1 / 1.4, Through("sword", 40), 6); Assert.Equal(1 / 1.3, Through("warhammer", 40), 6);
        var f = With(Piece("warhammer", "iron")); var foe = Endless("bandit"); f.Engage(foe); List<bool> thrown = [];
        for (var i = 0; i < 3; i++) { var swing = f.StartSwing()!; var before = foe.NextAttack; f.SwingLands(foe); Assert.Equal(swing.Staggers, foe.NextAttack > before); thrown.Add(swing.Staggers); f.Advance(swing.Seconds + 1e-9); }
        Assert.Equal([false, false, true], thrown);
    }

    /// <summary>Which finishing blows of a hammer throw a creature, when nothing else happens to it.</summary>
    private static List<bool> Thrown(Foe foe, int chains, Action<int>? before = null)
    {
        var f = With(Piece("warhammer", "iron")); f.Engage(foe); List<bool> thrown = [];
        for (var i = 0; i < chains * 3; i++)
        {
            if (i % 3 == 2) before?.Invoke(i / 3);
            var swing = f.StartSwing()!; var next = foe.NextAttack; f.SwingLands(foe); if (swing.Staggers) { thrown.Add(f.SwingThrew); Assert.NotEqual(f.SwingThrew, f.SwingWithstood); } else Assert.False(f.SwingThrew || f.SwingWithstood);
            Assert.Equal(f.SwingThrew, foe.NextAttack > next); f.Advance(swing.Seconds + 1e-9);
        }
        return thrown;
    }

    [Theory]
    [InlineData("dire_boar", 2)]
    [InlineData("thunderhorn_stag", 3)]
    [InlineData("death_knight", 3)]
    [InlineData("bandit", 1)]
    public void ABruiserStandsFirmAgainstSomeFinishingBlows(string id, int every) => Assert.Equal(Enumerable.Range(1, 6).Select(n => n % every == 0), Thrown(Endless(id), 6));

    [Fact]
    public void ABruiserThatStandsOpenIsAlwaysThrownAndCountsAnew()
    {
        var foe = Endless("thunderhorn_stag"); Assert.Equal([false, true, false, false, true], Thrown(foe, 5, n => foe.Open = n == 1));
    }

    [Fact]
    public void EveryoneWhoFightsABruiserWearsItDown()
    {
        var foe = Endless(); Assert.Equal([false], Thrown(foe, 1)); Assert.Equal([true], Thrown(foe, 1));
    }

    [Fact]
    public void ABruiserCantStandFirmAgainstASkillThatStaggers()
    {
        var f = With(Piece("warhammer", "iron"), skills: "power_strike"); var foe = Endless("death_knight"); f.Engage(foe); f.FillWill(); Assert.True(f.Staggers("power_strike"));
        Assert.Equal(SkillUse.Started, f.StartSkill("power_strike", [foe])); f.Advance(0.4); var next = foe.NextAttack; f.TechniqueLands(foe); Assert.True(foe.NextAttack > next || foe.NextAttack >= f.Time + 0.5);
        Assert.Equal(TestData.Config.Assumed.LiveCombat.StaggerSeconds, f.StrikeThrew); Assert.Equal(0, foe.Withstood); Assert.Equal([false, false, true], Thrown(foe, 3)); Assert.Equal(1, foe.Ailing!.Controls);   // the hammer's own last blow never asks the timer
    }

    [Fact]
    public void QualityCountsForBlowsAndTechniquesButNotForSpells()
    {
        double Skill(string quality, string id) { var f = With(Piece("sword", "steel", quality), skills: id); var foe = Endless(); f.Engage(foe); f.FillWill(); Assert.Equal(SkillUse.Started, f.StartSkill(id, [foe])); f.Advance(0.4); return f.IsBolt(id) ? f.BoltLands(f.Release()!, foe) : f.TechniqueLands(foe); }
        foreach (var (quality, by) in Items.Quality) { Assert.Equal(by, Chain(With(Piece("sword", "steel", quality))).Damage / Chain(With(Sword)).Damage, 6); Assert.Equal(by, Skill(quality, "power_strike") / Skill("standard", "power_strike"), 6); Assert.Equal(1, Skill(quality, "ember_bolt") / Skill("standard", "ember_bolt"), 6); Assert.Equal(1, Skill(quality, "ember_touch") / Skill("standard", "ember_touch"), 6); }
    }

    [Fact]
    public void AFocusHelpsOnlyItsOwnAspect()
    {
        double Bolt(LiveCombat f, string id) { var foe = Endless(); f.Engage(foe); f.StartSkill(id, [foe]); f.Advance(0.4); return f.BoltLands(f.Release()!, foe); }
        LiveCombat Wand(string quality) => With(Piece("wand", "ironwood", quality, "fire"), skills: ["ember_bolt", "tide_bolt"]);
        Assert.Equal(With(Sword).MoteCost("ember_bolt") - 1, Wand("standard").MoteCost("ember_bolt")); Assert.Equal(With(Sword).MoteCost("tide_bolt"), Wand("standard").MoteCost("tide_bolt"));
        Assert.Equal(1.15, Bolt(Wand("fine"), "ember_bolt") / Bolt(Wand("standard"), "ember_bolt"), 6); Assert.Equal(1, Bolt(Wand("fine"), "tide_bolt") / Bolt(Wand("standard"), "tide_bolt"), 6);
        Assert.Equal(1, Bolt(Wand("crude"), "ember_bolt") / Bolt(Wand("standard"), "ember_bolt"), 6);   // only a good one adds anything
        var two = With(Piece("wand", "oak", aspect: "fire"), Piece("wand", "oak", aspect: "fire")); Assert.Equal(With(Sword).MoteCost("ember_bolt") - 1, two.MoteCost("ember_bolt")); Assert.False(Outfit.Dual(two.Life));
        Assert.Equal(With(Sword).MoteCost("radiant_bolt") - 1, With(Piece("bow", "moonwood")).MoteCost("radiant_bolt"));
        var broken = With(Piece("wand", "oak", aspect: "fire", condition: 0)); Assert.Equal(With(Sword).MoteCost("ember_bolt"), broken.MoteCost("ember_bolt"));
    }

    [Fact]
    public void TwoWeaponsAreFasterAndLighterAndTheirAverageCounts()
    {
        var (d0, s0, _) = Chain(With(Sword)); var (d, s, _) = Chain(With(Sword, Piece("sword", "steel", "fine")));
        Assert.Equal(1.1, s0 / s, 6); Assert.Equal(0.9 * 1.075, d / d0, 6);
    }

    [Fact]
    public void AnArrowLandsLongAfterTheShotAndTeachesShooting()
    {
        var f = With(Piece("bow", "oak")); var foe = Endless(); var shot = f.StartSwing()!; Assert.True(shot.Shot); Assert.Equal(0, f.SwingLands(foe)); f.Advance(shot.Seconds + 1); Assert.True(f.InFight == false);
        Assert.True(f.ArrowLands(shot, foe) > 0); Assert.Equal(0, f.ArrowLands(shot, foe)); Assert.Equal(0, f.ArrowLands(shot, Endless()));
        foe.Hp = 0; f.Life.Form.Clear(); var end = f.Advance(0.01); Assert.NotNull(end); Assert.Equal(1, f.Life.Counter(Counters.RangedHits));
        var g = With(Piece("bow", "oak")); foe = Endless(); foe.Hp = 0.1; g.ArrowLands(g.StartSwing()!, foe); g.Advance(0.01); Assert.True(g.Life.Form.ContainsKey("ranged")); Assert.False(g.Life.Form.ContainsKey("melee"));
    }

    [Fact]
    public void WrapsAreNoWeaponAndBareHandsStayStandard()
    {
        Assert.True(With(Piece("wraps", "leather")).Unarmed); Assert.True(With(null).Unarmed); Assert.False(With(Sword).Unarmed);
        Assert.Equal(1.3, Chain(With(Piece("wraps", "drake_scale", "masterwork"))).Damage / Chain(With(null)).Damage, 6);
        var old = With(null); old.Life.Stage = 5; Assert.Equal(1, Outfit.Edge(old.Life));
    }

    // ---- armor --------------------------------------------------------------------------------

    [Theory]
    [InlineData("robes", "linen", 12)]
    [InlineData("jerkin", "leather", 20)]
    [InlineData("mail", "iron", 35)]
    [InlineData("plate", "iron", 55)]
    public void ArmorIsWhatItIsWorth(string kind, string material, double armor)
    {
        var f = With(null, suit: Piece(kind, material)); Assert.Equal(armor, LifeEngine.Derive(f.Life).Armor, 9); f.Life.Belongings!.Off = Piece("shield", "oak"); Assert.Equal(armor + 15, LifeEngine.Derive(f.Life).Armor, 9);
        f.Life.Belongings.Suit!.Quality = "fine"; Assert.Equal(armor * 1.15 + 15, LifeEngine.Derive(f.Life).Armor, 9); f.Life.Belongings.Suit.Condition = 0; Assert.Equal(15, LifeEngine.Derive(f.Life).Armor, 9);
        f.Life.Belongings.Suit = f.Life.Belongings.Off = null; Assert.Equal(0, LifeEngine.Derive(f.Life).Armor);
    }

    [Fact]
    public void AShieldLetsLessThroughAHeldGuard()
    {
        double Blow(Gear? off) { var f = With(Sword, off, Jerkin); var foe = Endless(); f.Engage(foe); f.RaiseGuard(); f.Advance(2); var blow = f.FoeStrikes(foe, true)!.Value; Assert.Equal(BlowOutcome.Blocked, blow.Outcome); return blow.Damage; }
        Assert.Equal(0.3 / 0.5 * 1.2 / 1.35, Blow(Piece("shield", "oak")) / Blow(null), 6);
        Assert.Equal(1, Blow(Piece("shield", "oak", condition: 0)) / Blow(null), 6);   // a broken one is no help
    }

    [Fact]
    public void HeavyArmorSlowsAndSpellsComeApartInIt()
    {
        double Speed(string kind, string material) => With(null, suit: Piece(kind, material)).MoveMultiplier;
        Assert.Equal((1.0, 1.0, 0.97, 0.92), (Speed("robes", "linen"), Speed("jerkin", "leather"), Speed("mail", "iron"), Speed("plate", "iron")));
        (int Lost, double Motes) Cast(Gear suit)
        {
            var f = With(Sword, suit: suit, seed: 5, even: false, skills: ["ember_bolt"]); var lost = 0; var hurt = 0; f.Backlashed += _ => hurt++; f.Fizzled += () => lost++; var spent = 0.0; var gone = 0;
            for (var i = 0; i < 4000; i++) { f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.Life.Motes = f.MaxMotes; Assert.Equal(SkillUse.Started, f.StartSkill("ember_bolt", [])); f.Advance(0.36); var before = f.Life.Motes; if (f.Release() is null) gone++; spent += before - f.Life.Motes; f.Advance(1); }
            Assert.Equal(gone, lost); Assert.InRange(hurt, lost * 0.5, lost * 0.85); return (lost, spent / 4000);   // of those that go wrong half fizzle, a quarter strike back, and a quarter overload and strike back as well
        }
        Assert.Equal(0, Cast(Jerkin).Lost); Assert.InRange(Cast(Piece("mail", "iron")).Lost, 110, 190); var (plate, motes) = Cast(Piece("plate", "iron")); Assert.InRange(plate, 395, 505); Assert.Equal(5, motes, 6);   // what comes apart is paid for as well
        Assert.InRange(Cast(Piece("plate", "skysteel", "masterwork")).Lost, 110, 190);
    }

    [Fact]
    public void OnlyMetalDrainsAnElfAndRobesHelpTheFlow()
    {
        double After(string race, Gear? suit) { var f = With(Sword, suit: suit, race: race); f.Life.Motes = 10; f.Advance(4); return f.Life.Motes - 10; }
        var flow = Spec.Mana.FlowMotesPerSecond * 4;
        Assert.Equal(flow, After("elf", Jerkin), 6); Assert.Equal(flow - 4, After("elf", Piece("mail", "iron")), 6); Assert.Equal(flow - 6, After("elf", Piece("plate", "iron")), 6); Assert.Equal(flow, After("human", Piece("plate", "iron")), 6); Assert.Equal(flow * 1.1, After("human", Piece("robes", "linen")), 6);
    }

    // ---- wear ---------------------------------------------------------------------------------

    [Fact]
    public void AWeaponLastsAboutTenHoursOfHuntingAndStillWorksBroken()
    {
        var f = With(Sword); var foe = Endless(); Gear? broke = null; f.Broke += g => broke = g; double seconds = 0; var first = Chain(With(Sword)).Damage;
        while (broke is null) { var s = f.StartSwing()!; f.SwingLands(foe); seconds += s.Seconds; f.Advance(s.Seconds + 1e-9); }
        Assert.Equal(9000, seconds, 0.8); Assert.Same(f.Life.Belongings!.Main, broke); Assert.True(broke.Broken); Assert.Equal(0.8, Outfit.Edge(f.Life));
        var missing = With(Sword); for (var i = 0; i < 50; i++) missing.Advance(missing.StartSwing()!.Seconds + 1e-9); Assert.Equal(1, missing.Life.Belongings!.Main!.Condition);   // only blows that land wear it
    }

    [Fact]
    public void ArmorWearsByTheBlowsItTakes()
    {
        var f = With(Sword, suit: Jerkin); var max = LifeEngine.Derive(f.Life).MaxHp; var foe = Endless(); double taken = 0;
        while (taken < 6 * max) { f.Life.Hp = max; f.Advance(1.6); taken += f.FoeStrikes(foe, true)?.Damage ?? 0; }
        Assert.Equal(1 - taken / max / 2 / 100, f.Life.Belongings!.Suit!.Condition, 9);
    }

    /// <summary>
    /// A Goblin can't trade in the first town, and there are no repair kits yet, so whatever it uses must come from those it defeats. It hunts the Sunfields' own creatures, round after round, and loses half its health in every fight.
    /// The share of its fighting that it has a working weapon, and armor that isn't broken, over 60 hours.
    /// </summary>
    private static (double Armed, double Clad, double Hours) OnLootAlone(int seed)
    {
        var f = With(Sword, suit: Jerkin, race: "goblin", seed: seed, even: false); var own = f.Life.Belongings!; double swung = 0, armed = 0, clad = 0; var fights = 0;
        string[] round = ["dire_boar", "dire_boar", "goblin_raider", "bandit", "dire_boar", "dire_boar", "goblin_raider", "bandit", "dire_boar", "dire_boar", "goblin_raider", "dire_boar"];
        for (; fights < 60 * 150; fights++)   // the test bot has about 150 fights in an hour
        {
            var foe = Combat.MakeFoe(Content, Content.Creatures[round[fights % round.Length]], f.Life.LifeLevel); f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; var lost = 0.0; if (own.Suit is { Broken: false }) clad++;
            while (lost < 0.5 * LifeEngine.Derive(f.Life).MaxHp) { f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; f.Advance(1.6); lost += f.FoeStrikes(foe, true)?.Damage ?? 0; }
            while (foe.Alive) { var works = own.Main is { Broken: false }; var s = f.StartSwing()!; if (s.Shot) f.ArrowLands(s, foe); else f.SwingLands(foe); swung += s.Seconds; if (works) armed += s.Seconds; f.Advance(s.Seconds + 1e-9); }
            f.Advance(30); own.Goods.Clear();
            Gear? Best(params string[] kinds) => own.Bag.Where(g => kinds.Contains(g.Kind)).MaxBy(g => g.Condition);
            if (own.Main is null or { Broken: true } && Best("sword", "bow") is { } weapon) f.Wear(weapon); if (own.Suit is null or { Broken: true } && Best("jerkin") is { } suit) f.Wear(suit); own.Bag.RemoveAll(g => g.Broken);
        }
        return (armed / swung, clad / fights, swung / 3600);
    }

    [Fact]
    public void AGoblinKeepsAWorkingWeaponOnWhatItFindsAlone()
    {
        // Measured with 20 seeds: armed 99.8% of the time, but wearing armor only 11% to 43% of it. That waits for repair kits.
        Assert.All(Enumerable.Range(1, 4).Select(OnLootAlone), r => { Assert.InRange(r.Armed, 0.95, 1); Assert.InRange(r.Clad, 0.05, 0.6); });
    }

    // ---- prices ----------------------------------------------------------------------------------

    /// <summary>The tables of the Numbers tab: what a piece of each kind and grade costs.</summary>
    [Theory]
    [InlineData("sword", "iron", "standard", 100)]
    [InlineData("shield", "oak", "standard", 75)]
    [InlineData("robes", "linen", "standard", 75)]
    [InlineData("jerkin", "leather", "standard", 100)]
    [InlineData("mail", "iron", "standard", 150)]
    [InlineData("plate", "iron", "standard", 200)]
    [InlineData("wand", "oak", "standard", 90)]
    [InlineData("sword", "steel", "fine", 250)]
    [InlineData("sword", "skysteel", "masterwork", 1000)]
    [InlineData("sword", "steel", "standard", 125)]
    [InlineData("sword", "steel", "crude", 62.5)]
    [InlineData("sword", "iron", "fine", 125)]
    public void GearCostsWhatTheTableSays(string kind, string material, string quality, double price) => Assert.Equal(price, Outfit.Price(Content, Piece(kind, material, quality, "fire")), 9);

    [Fact]
    public void AMerchantPaysTwoFifthsAndAsksTheListedPrice()
    {
        var f = With(Sword, suit: Jerkin); f.Life.Standings["the_crown"].Now = 20; var own = f.Life.Belongings!; own.Coin = 120; var iron = Content.Materials["iron"];
        Assert.Equal(ItemUse.Done, f.Buy(iron)); Assert.Equal((110, 1), (own.Coin, own.Goods["iron"])); Assert.Equal(ItemUse.Done, f.Sell("iron", 1)); Assert.Equal(114, own.Coin); Assert.Empty(own.Goods); Assert.Equal(ItemUse.NotHere, f.Sell("iron", 1));
        var bow = Merchant.Gear(Content).Find(g => g.Kind == "bow")!; Assert.Equal(ItemUse.Done, f.Buy(bow)); Assert.Equal(14, own.Coin); Assert.Equal(ItemUse.TooPoor, f.Buy(bow)); Assert.Equal(ItemUse.NotForSale, f.Buy(Piece("bow", "moonwood", "masterwork"))); Assert.Equal(ItemUse.NotForSale, f.Buy(Content.Materials["steel"]));
        var mine = own.Bag[0]; mine.Condition = 0.5; Assert.Equal(20, Merchant.Pays(Content, mine)); Assert.Equal(5, Merchant.RepairCost(f.Life, mine)); Assert.Equal(ItemUse.Done, f.Repair(mine)); Assert.Equal((9, 1.0), (own.Coin, mine.Condition)); Assert.Equal(ItemUse.NoNeed, f.Repair(mine));
        mine.Condition = 0; Assert.Equal(25, Merchant.RepairCost(f.Life, mine)); Assert.Equal(ItemUse.TooPoor, f.Repair(mine)); mine.Condition = 1; Assert.Equal(ItemUse.Done, f.Sell(mine)); Assert.Equal(49, own.Coin);
        own.Bag.Add(new Gear { Kind = "sword", Material = "iron", Starting = true }); Assert.Equal(ItemUse.NotForSale, f.Sell(own.Bag[0]));
        f.Engage(Endless()); Assert.Equal(ItemUse.NotNow, f.Buy(iron));
    }

    [Fact]
    public void NothingCanBeBoughtAndSoldForAProfit()
    {
        foreach (var m in Merchant.Materials(Content)) Assert.True(Merchant.Pays(Content, m) < Merchant.Asks(Content, m));
        foreach (var g in Merchant.Gear(Content)) for (var c = 0; c <= 20; c++) { g.Condition = c / 20.0; Assert.True(Merchant.Pays(Content, g) < Merchant.Asks(Content, g)); Assert.True(g.Condition >= 1 || Outfit.Price(Content, g) * 0.4 - Merchant.Pays(Content, g) < Outfit.Price(Content, g)); }
    }

    [Fact]
    public void ATownThatTurnsOnAGoblinTradesOnlyAtItsGateUntilItIsAHobgoblin()
    {
        var f = With(Sword, race: "goblin"); f.Life.Belongings!.Coin = 100; Assert.False(Merchant.Serves(f.Life, outside: false)); Assert.True(Merchant.Serves(f.Life, outside: true));   // the trader at the gate still does
        Assert.Equal(ItemUse.Done, f.Buy(Content.Materials["iron"])); Assert.Equal(89, f.Life.Belongings.Coin);   // a tenth more
        f.Life.FormsTaken.Add("hobgoblin"); Reputation.Begin(f.Life, null); Assert.True(Merchant.Serves(f.Life, outside: false));
        f.Life.Standings["the_crown"].Now = -60; Assert.False(Merchant.Serves(f.Life, outside: true)); Assert.Equal(ItemUse.NotHere, f.Buy(Content.Materials["iron"]));
    }

    // ---- loot ---------------------------------------------------------------------------------------

    [Fact]
    public void CreaturesLeaveWhatTheTableSays()
    {
        const int rolls = 40000; var luck = new SavedLuck(3);
        foreach (var cr in Content.Creatures.Values.Where(x => x.Drops is not null || x.Wears.Length > 0))
        {
            var row = Items.Loot[cr.Tier]; int material = 0, crystal = 0, gear = 0, coins = 0;
            for (var i = 0; i < rolls; i++)
            {
                var find = Loot.From(Content, cr, luck); coins += find.Coin; foreach (var (id, n) in find.Goods) if (Content.Materials[id].Kind == "crystal") crystal += n; else if (Content.Materials[id].Kind != "meat") material += n;
                foreach (var g in find.Gear) { gear++; Assert.Contains(g.Kind, cr.Wears); Assert.Equal(row.GearQuality, g.Quality); Assert.InRange(g.Condition, 0.3, 0.6); Assert.False(g.Starting); Assert.Equal(Content.Gear[g.Kind].Focus, g.Aspect is not null); Assert.Equal(row.GearQuality, Items.GradeAims[Content.Materials[g.Material].Grade]); }
            }
            Assert.Equal(Spec.Economy.CreatureCoin[cr.Tier], coins / (double)rolls, 0.01); Assert.Equal(cr.Drops is null ? 0 : row.MaterialChance, material / (double)rolls, 0.01); Assert.Equal(cr.Power == "magic" ? row.CrystalChance : 0, crystal / (double)rolls, 0.01); Assert.Equal(cr.Wears.Length == 0 ? 0 : row.GearChance, gear / (double)rolls, 0.01);
        }
    }

    [Fact]
    public void EveryCreatureOfThePlayedGameLeavesSomething() => Assert.Empty(new[] { "dire_boar", "goblin_raider", "bandit", "knight", "battlemage", "slayer", "mimic", "wisp_swarm", "rune_guardian" }.Where(id => Content.Creatures[id] is { Drops: null, Wears.Length: 0 }));

    [Fact]
    public void AWonFightPaysAndALostOneStillCountsWhatFell()
    {
        var f = With(Sword, suit: Jerkin); var foe = Endless(); foe.Hp = 0.1; f.StartSwing(); f.SwingLands(foe); var end = f.Advance(0.01)!;
        Assert.InRange(end.Loot.Coin, 2, 3); Assert.Equal(end.Loot.Coin, f.Life.Belongings!.Coin);   // 2.5, paid by luck
        Assert.True(end.TooHeavy.Empty);
        var bare = new LiveCombat(Content, NewLife(), Content.Regions["sunfields"], new Random(1)); foe = Endless(); foe.Hp = 0.1; bare.StartSwing(); bare.SwingLands(foe); Assert.True(bare.Advance(0.01)!.Loot.Empty); Assert.Null(bare.Life.Belongings);
    }

    [Fact]
    public void OneThatHasPaidNotLongAgoLeavesNothingButStillCounts()
    {
        var f = With(Sword, suit: Jerkin); var foe = Endless(); foe.Hp = 0.1; foe.Spent = true; f.StartSwing(); f.SwingLands(foe); var end = f.Advance(0.01)!;
        Assert.True(end.Loot.Empty); Assert.Equal(0, f.Life.Belongings!.Coin); Assert.Equal(1, end.Kills); Assert.True(end.Xp > 0); Assert.Contains(foe.Def.Id, f.Life.Distinct["species"]);
    }

    [Fact]
    public void TheDungeonsChestAndCoreHoldWhatTheTableSays()
    {
        var f = With(Sword); var (chest, _) = f.Plunder(core: false); Assert.Equal(30, chest.Coin); Assert.Equal(1, chest.Goods["shard"]); Assert.Equal(2, chest.Goods.Where(g => Content.Materials[g.Key].Grade is "common" or "fine").Sum(g => g.Value)); Assert.Equal(3, chest.Goods.Values.Sum());
        var (core, left) = f.Plunder(core: true); Assert.Equal(new Dictionary<string, int> { ["shard"] = 3 }, core.Goods); Assert.True(left.Empty); Assert.Equal((30, 4), (f.Life.Belongings!.Coin, f.Life.Belongings.Goods["shard"]));
    }

    // ---- carrying --------------------------------------------------------------------------------------

    [Fact]
    public void WhatIsTooHeavyStaysBehindAndCoinNeverDoes()
    {
        var f = With(Sword, suit: Jerkin); Assert.Equal((9, 50), (Outfit.Load(f.Life), Outfit.Limit(f.Life))); var found = new Find { Coin = 7 }; found.Add("iron", 41);
        Assert.True(f.Take(found).Empty); Assert.False(f.Overloaded); found = new Find { Coin = 7 }; found.Add("oak", 60); found.Gear.Add(Piece("plate", "iron"));
        var left = f.Take(found); Assert.Equal((14, 25, 35, 1), (f.Life.Belongings!.Coin, f.Life.Belongings.Goods["oak"], left.Goods["oak"], left.Gear.Count)); Assert.True(f.Overloaded); Assert.Equal(0.7, f.MoveMultiplier, 9); Assert.False(f.StartDodge());
        Assert.Equal(ItemUse.TooHeavy, f.Buy(Content.Materials["iron"])); Assert.NotNull(f.LayDown("oak", 25)); Assert.False(f.Overloaded); Assert.True(f.StartDodge()); Assert.Null(f.LayDown("oak", 1));
        Assert.Equal((40, 60), (Outfit.Limit(NewLife("slime")), Outfit.Limit(NewLife("dwarf")))); var light = With(null, suit: Piece("plate", "skysteel")); Assert.Equal(0, Outfit.Load(light.Life));
    }

    [Fact]
    public void WhatLiesOnTheGroundIsSaved()
    {
        var f = new Find { Coin = 3 }; f.Add("iron", 2); f.Add("oak", 1); f.Gear.AddRange([Piece("wand", "oak", "fine", "fire", 0.4), new Gear { Kind = "sword", Material = "iron", Starting = true }]);
        byte[] Saved(Find what) => Keeper.Save(Content, SavedGame.PlayFormat, k => LiveCombat.Keep(k, what)); Find? back = null; Keeper.Load(Content, Saved(f), SavedGame.PlayFormat, k => back = LiveCombat.Keep(k, (Find?)null)); Assert.Equivalent(f, back, strict: true);
        f.Add("gone_dust", 1); var saved = Saved(f); Assert.Throws<UnknownContentException>(() => Keeper.Load(Content, saved, SavedGame.PlayFormat, k => LiveCombat.Keep(k, (Find?)null)));
    }

    [Fact]
    public void HandsHoldWhatTheyCan()
    {
        var f = With(null); var own = f.Life.Belongings!; Gear sword = Sword, other = Sword, bow = Piece("bow", "oak"), shield = Piece("shield", "oak"); own.Bag.AddRange([sword, other, bow, shield]);
        Assert.Equal(ItemUse.NoNeed, f.Wear(other, second: true)); Assert.Equal(ItemUse.Done, f.Wear(sword)); Assert.Equal(ItemUse.Done, f.Wear(other, second: true)); Assert.True(Outfit.Dual(f.Life));
        Assert.Equal(ItemUse.Done, f.Wear(shield)); Assert.Equal((sword, shield), (own.Main, own.Off)); Assert.Equal(ItemUse.Done, f.Wear(bow)); Assert.Equal((bow, null), (own.Main, own.Off)); Assert.Equal(3, own.Bag.Count);
        Assert.Equal(ItemUse.NoNeed, f.Wear(other, second: true)); Assert.Equal(ItemUse.Done, f.Wear(shield)); Assert.Equal((null, shield), (own.Main, own.Off)); Assert.True(f.Unarmed); Assert.Equal(ItemUse.Done, f.TakeOff(shield)); Assert.Equal(4, own.Bag.Count); Assert.Equal(ItemUse.NotHere, f.TakeOff(shield));
        f.Wear(sword); f.Wear(other, second: true); f.TakeOff(sword); Assert.Equal((other, null), (own.Main, own.Off));
        f.Engage(Endless()); Assert.Equal(ItemUse.NotNow, f.Wear(bow));
    }

    [Fact]
    public void AWishThatTravelsDoesWhatTheHandWouldDo()
    {
        // The same things done by hand, and by a wish as it is sent to a server, on two lives that are alike.
        var hands = new Random(4); LiveCombat a = Rich(), b = Rich(); var done = new Dictionary<ChoreKind, int>(); Find? lies = null; var iron = Content.Materials["iron"];
        LiveCombat Rich() { var f = With(Sword, Sword, Jerkin); f.Life.Standings["the_crown"].Now = 20; var own = f.Life.Belongings!; own.Coin = 3000; own.Goods["iron"] = 6; own.Bag.AddRange([Piece("bow", "oak", condition: 0.4), Sword, Sword, Sword, Piece("shield", "oak"), Piece("shield", "oak", condition: 0.7), Piece("wand", "oak", aspect: "fire")]); return f; }
        for (var i = 0; i < 3000; i++)
        {
            if (i % 60 == 0) (a, b) = (Rich(), Rich());
            var what = Enum.GetValues<ChoreKind>()[hands.Next(9)]; var own = a.Life.Belongings!; var all = own.All.ToList(); var piece = all.Count == 0 ? null : all[hands.Next(all.Count)]; var count = hands.Next(1, 4); var stock = Merchant.Gear(Content); var like = stock[hands.Next(stock.Count)]; Chore wish; ItemUse by; Find? laid = null;
            if (what is ChoreKind.Buy or ChoreKind.Sell or ChoreKind.Drop && hands.Next(2) == 0) { wish = new(what, "iron", count); by = what == ChoreKind.Buy ? a.Buy(iron) : what == ChoreKind.Sell ? a.Sell("iron", count) : (laid = a.LayDown("iron", count)) is null ? ItemUse.NotHere : ItemUse.Done; }
            else if (what == ChoreKind.Buy) { wish = Chore.Buy(like); by = a.Buy(like); }
            else if (piece is null) continue;
            else
            {
                wish = Chore.With(what, a.Life, piece);
                by = what switch { ChoreKind.Wear => a.Wear(piece), ChoreKind.Second => a.Wear(piece, second: true), ChoreKind.TakeOff => a.TakeOff(piece), ChoreKind.Salvage => a.Salvage(piece), ChoreKind.Kit => a.RepairWithKit(piece), ChoreKind.Sell => a.Sell(piece), ChoreKind.Mend => a.Repair(piece), _ => (laid = a.LayDown(piece)) is null ? ItemUse.NotHere : ItemUse.Done };
            }
            Assert.Equal(by, b.Do(wish, out lies)); Assert.Equal(laid is null, lies is null); Assert.Equal(Saved(a), Saved(b)); if (by == ItemUse.Done) done[what] = done.GetValueOrDefault(what) + 1; if (hands.Next(20) == 0) foreach (var f in new[] { a, b }) if (f.Life.Belongings!.All.FirstOrDefault() is { } worn) worn.Condition = 0.5;
        }
        Assert.Equal([ChoreKind.Kit, ChoreKind.Fill, ChoreKind.Enchant, ChoreKind.Carve, ChoreKind.Practice, ChoreKind.Look, ChoreKind.Bar, ChoreKind.Seen, ChoreKind.Name], Enum.GetValues<ChoreKind>().Except(done.Keys));   // there is no repair kit in this bag, no spell and nobody who carves, and looking changes nothing in it, and only a Living Workshop gives names; for those see LiveImbuingTests, LiveRuneTests, LiveWaysTests, SkillBarTests and PeopleGiftsInPlayTests
        // A wish about a bag that has changed since does nothing.
        var c = Rich(); var bow = Chore.With(ChoreKind.Drop, c.Life, c.Life.Belongings!.Bag[0]); Assert.Equal(ItemUse.Done, c.Do(bow, out _)); Assert.Equal(ItemUse.NotHere, c.Do(bow, out lies)); Assert.Null(lies); Assert.Equal(ItemUse.NotHere, c.Do(new(ChoreKind.Drop, "iron", 7), out _)); Assert.Equal(ItemUse.NotHere, c.Do(new(ChoreKind.Drop, "iron", -7), out _)); Assert.Equal(ItemUse.NotForSale, c.Do(new(ChoreKind.Buy, "crown/gold"), out _));
        static string Saved(LiveCombat f) { var room = new MemoryStream(); SavedLife.Write(f.Life, new BinaryWriter(room)); return Convert.ToHexString(room.ToArray()); }
    }

    // ---- lives ------------------------------------------------------------------------------------------

    [Fact]
    public void ANewLifeBeginsWithOneWeaponAndLightArmor()
    {
        var first = Outfit.FirstWeapons(Content); Assert.Equal(["sword", "warhammer", "spear", "bow", "wraps", "staff", "wand"], first.Select(g => g.Kind).Distinct()); Assert.All(first, g => Assert.Equal("standard", g.Quality));
        foreach (var g in first) { var l = NewLife("elf"); Outfit.Begin(l, g); Assert.Equal((g.Kind, g.Aspect, "jerkin", 0), (l.Belongings!.Main!.Kind, l.Belongings.Main.Aspect, l.Belongings.Suit!.Kind, l.Belongings.Coin)); Assert.True(l.Belongings.All.All(x => x.Starting)); Assert.False(Outfit.Overloaded(l)); }
        var slime = NewLife("slime"); Outfit.Begin(slime, first[0]); Assert.Empty(slime.Belongings!.All);
    }

    /// <summary>The table's quick bare hands made a Slime with a sloppy guard fall in every test run, so it strikes at the sword's pace until it can hold gear.</summary>
    [Fact]
    public void ASlimeStrikesAtASwordsPaceUntilItCanHoldGear()
    {
        var sword = Chain(With(Sword), Endless(armor: 0)); var slime = With(null, race: "slime"); var own = Chain(slime, Endless(armor: 0)); Assert.Equal(sword.Seconds, own.Seconds, 6); Assert.Equal(sword.Will, own.Will, 6); Assert.True(slime.Unarmed);
        slime.Life.FormsTaken.Add("greater_slime"); Assert.Equal(0.8, Chain(slime, Endless(armor: 0)).Seconds / sword.Seconds, 6); Assert.Equal(0.8, Chain(With(null), Endless(armor: 0)).Seconds / sword.Seconds, 6);
    }

    [Fact]
    public void ABodyWithoutGearGrowsItsOwnAndAFormCanChangeThat()
    {
        var f = With(null, race: "slime"); f.Life.Belongings!.Bag.Add(Sword); Assert.Equal(ItemUse.CantHold, f.Wear(f.Life.Belongings.Bag[0]));
        foreach (var (stage, edge) in new[] { (1, 1.0), (2, 1.0), (3, 1.15), (5, 1.3), (7, 1.5) }) { f.Life.Stage = stage; Assert.Equal(edge, Outfit.Edge(f.Life)); }
        f.Life.FormsTaken.Add("greater_slime"); f.Life.Stage = 3; Assert.Equal(ItemUse.Done, f.Wear(f.Life.Belongings.Bag[0])); Assert.Equal(1.15, Outfit.Edge(f.Life)); Assert.False(f.Unarmed);   // the better of the two
        f.Life.Belongings.Main!.Quality = "masterwork"; Assert.Equal(1.3, Outfit.Edge(f.Life));
    }

    [Fact]
    public void ARevivalLeavesAQuarterOfTheHealth() { var l = NewLife(); l.Hp = 0; LifeEngine.Revive(l); Assert.Equal(0.25, l.Hp / LifeEngine.Derive(l).MaxHp, 9); }

    [Fact]
    public void ALifeWithThingsTheGameLostIsRefused()
    {
        void Refused(Action<Belongings> with, string id) { var l = NewLife(); l.CurrentRegion = "sunfields"; l.Belongings = new(); with(l.Belongings); Assert.Contains(id, Assert.Throws<UnknownContentException>(() => SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = l }.Write(Content))).Message); }
        Refused(o => o.Bag.Add(Piece("gone_blade", "iron")), "gone_blade"); Refused(o => o.Main = Piece("sword", "gone_ore"), "gone_ore"); Refused(o => o.Goods["gone_dust"] = 1, "gone_dust");
    }
}
