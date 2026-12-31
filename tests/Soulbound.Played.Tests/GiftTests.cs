using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>What awakened birthrights do with a body on the shared server: gliding, running along walls, crawling, and deeds that need to know where everybody stands.</summary>
public class GiftTests
{
    private const double Beat = 0.05;
    private static Terrain Land => Given.Map.Land;
    private static float Gravity => Given.Map.Player.Gravity;

    private static LifeState Awake(PlayedRegion region, string gift, bool awake = true)
    {
        var life = region.NewLife("human"); life.Birthright = new BirthrightState { Id = gift, Points = awake ? 400 : 0, Level = awake ? 10 : 1 }; life.GiftRecord.Awakened = awake; return life;
    }
    private static (PlayedRegion Region, Beast Boar, Fighter Who) WithBoar(string gift, bool awake, float behind = -2)
    {
        var region = new PlayedRegion(Given.Stubborn, Given.Boar.On(Given.Map), 1); var b = region.Beasts[0]; return (region, b, region.Join("Gifted", Awake(region, gift, awake), b.At + new Vector2(0, behind)));
    }
    private static void Pass(PlayedRegion region, Fighter who, double seconds, params Input[] presses) { for (var i = 0; i * PlayedRegion.Seconds < seconds; i++) { region.Step(); who.Stands(region.Now, i == 0 ? presses : []); } }

    /// <summary>Somebody goes away and comes back in the air, so many meters above where they stood. The server puts them back there once, because it hasn't seen them leave the ground.</summary>
    private static Fighter High(PlayedRegion region, Fighter who, string gift, bool awake, float up)
    {
        var now = DateTime.UtcNow; var stay = Stay.Read(region.Stays(who, now)); who.LetGo(); region.Free(who); who.Leave(); var back = region.Return("Gifted", Awake(region, gift, awake), stay with { Height = who.Height + up }, now); Assert.Equal(who.Height + up, back.Height, 3); return back;
    }

    // ---- gliding and walls -------------------------------------------------------------

    /// <summary>A body 6 m up in open air, which goes on from height to height.</summary>
    private static (string? Why, float Fell, double At) Sinks(Legs legs, Vector2 at, float from, Func<double, float> height, double until = 9)
    {
        var fell = 0f; for (var t = Beat; t < until; t += Beat) { var tread = legs.Step(at, at, Math.Max(Land.Height(at.X, at.Y), from + height(t)), t, false); if (tread.Why is not null) return (tread.Why, fell, t); fell += tread.Fell; if (!legs.Aloft && t > 0.5) return (null, fell, t); }
        return (null, fell, until);
    }

    [Fact]
    public void AGlideComesDownSlowlyAndHurtsNobody()
    {
        var at = Given.Map.Start; var top = Land.Height(at.X, at.Y) + 6; Legs At(double? glides) { var legs = new Legs(Land, Given.Map.Player, 1) { Glides = glides }; legs.Stand(at, top); return legs; }
        var (why, fell, took) = Sinks(At(3), at, top, t => -3 * (float)t); Assert.Null(why); Assert.True(took is > 1.7 and < 2.1 && fell < 0.8f, $"{took} {fell}");
        Assert.Equal("in the air", Sinks(At(null), at, top, t => -3 * (float)t).Why); Assert.Equal("in the air", Sinks(At(3), at, top, t => -2 * (float)t).Why); Assert.Equal("in the air", Sinks(At(3), at, top, _ => 0).Why);
        // A fall first, then the glide, and the other way around: only what it falls counts.
        var late = Sinks(At(3), at, top, t => t < 0.5 ? -Gravity * (float)(t * t) / 2 : -Gravity * 0.125f - 3 * (float)(t - 0.5)); Assert.Null(late.Why); Assert.True(late.Fell < 0.8f, $"{late.Fell}");
        var early = Sinks(At(3), at, top, t => t < 1 ? -3 * (float)t : -3 - 3 * (float)(t - 1) - Gravity * (float)((t - 1) * (t - 1)) / 2); Assert.Null(early.Why); Assert.InRange(early.Fell, 2.5f, 3.3f);
        // Whoever only falls lands as hard as anybody else, and nobody goes up again.
        var drops = Sinks(At(3), at, top, t => -Gravity * (float)(t * t) / 2); Assert.Null(drops.Why); Assert.InRange(drops.Fell, 5.5f, 6.1f);
        Assert.Equal("in the air", Sinks(At(3), at, top, t => t < 1 ? -3 * (float)t : -3 + 2 * (float)(t - 1)).Why);
    }

    [Fact]
    public void AWallCarriesARunnerLevelForAMomentAndTheOpenAirNever()
    {
        var (a, b) = Cheats.Wall(Given.Map, p => Land.Clear(Land.On(p) + Vector3.UnitY * 4, Land.On(p) + Vector3.UnitY * 9)); var way = Flat.Unit(b - a); var by = a; while (Land.Clear(Chest(by), Chest(by) + way.Up() * 0.5f)) by += way * 0.05f; Vector3 Chest(Vector2 p) => new(p.X, Land.Height(p.X, p.Y) + 0.9f, p.Y);
        var open = Given.Map.Start; string? Runs(Vector2 at, double clings, double level)
        {
            var ground = Land.Height(at.X, at.Y); var up = 1f; var legs = new Legs(Land, Given.Map.Player, 1) { Clings = clings }; legs.Stand(at, ground); var v = Given.Map.Player.JumpSpeed; legs.Jump(0); var peak = v / Gravity; up = v * peak / 2;
            float High(double t) => t < peak ? (float)(v * t - Gravity * t * t / 2) : t < peak + level ? up : up - Gravity * (float)((t - peak - level) * (t - peak - level)) / 2; return Sinks(legs, at, ground, High).Why;
        }
        Assert.Null(Runs(by, 1.5, 1.4)); Assert.Equal("in the air", Runs(by, 1.5, 2.5)); Assert.Equal("in the air", Runs(by, 0, 1.4)); Assert.Equal("in the air", Runs(open, 1.5, 1.4)); Assert.Null(Runs(open, 1.5, 0));
    }

    [Fact]
    public void AFeatherstepGlidesInTheWorldOnceAwakened()
    {
        foreach (var awake in new[] { true, false })
        {
            var region = new PlayedRegion(Given.Content, Given.Map with { Creatures = [] }, 1); var at = Given.Map.Start; var high = Land.Height(at.X, at.Y) + 6; var who = High(region, region.Join("Light", Awake(region, "featherstep", awake), at), "featherstep", awake, 6); var began = region.Now; var most = who.Most();
            for (var i = 0; i < 60; i++) { region.Step(); who.Hear(region.Now, new Spot(region.Now, at, 0, Math.Max(Land.Height(at.X, at.Y), high - 3 * (float)(region.Now - began))), who.Moved, []); }
            region.Step(); Assert.Equal(awake, region.RefusedSteps == 0); if (awake) Assert.Equal(most, who.Life.Hp, 6);
        }
    }

    // ---- crawling ------------------------------------------------------------------------

    [Fact]
    public void AStubbornHeartCrawlsAndThrowsItsSmoke()
    {
        foreach (var awake in new[] { true, false })
        {
            var (region, boar, who) = WithBoar("stubborn_heart", awake); var life = who.Life; life.Belongings!.Goods["smoke_bomb"] = 2; Pass(region, who, 0.3); who.Fight.Engage(boar.Foe); life.Hp = 0.01; Pass(region, who, 8);
            Assert.True(who.Fight.Fallen); Assert.Equal(Doing.Down, who.Doing); var from = who.At; var refused = region.RefusedSteps;
            Pass(region, who, 0.2, new Input(1, Press.Take, region.Now + 0.03) { Skill = "smoke_bomb" }); Assert.Equal(awake ? 1 : 2, life.Belongings.Goods.GetValueOrDefault("smoke_bomb")); Assert.Equal(Doing.Down, who.Doing);
            Pass(region, who, 0.2, new Input(2, Press.Take, region.Now + 0.03) { Skill = "smoke_bomb" }); Assert.Equal(awake ? 1 : 2, life.Belongings.Goods.GetValueOrDefault("smoke_bomb"));   // one thing, and no more
            for (var i = 0; i < 100; i++) { region.Step(); who.Hear(region.Now, new Spot(region.Now, who.At - Vector2.UnitY * (float)PlayedRegion.Seconds, 0), who.Moved, []); }
            Assert.Equal(refused, region.RefusedSteps); Assert.InRange(Vector2.Distance(from, who.At), awake ? 4.8f : 0, awake ? 5.1f : 0); Assert.True(who.Fight.Fallen); if (!awake) continue;
            for (var i = 0; i < 40; i++) { region.Step(); who.Hear(region.Now, new Spot(region.Now, who.At - Vector2.UnitY * 4 * (float)PlayedRegion.Seconds, 0), who.Moved, []); } Assert.True(region.RefusedSteps > refused);
        }
    }

    // ---- deeds and forms that need to know where everybody stands --------------------------

    [Fact]
    public void ABlinkThroughACreatureAndABlowFromBehindIsADeed()
    {
        var (region, boar, who) = WithBoar("blink", false, 2); Pass(region, who, 0.2); var to = boar.At + (boar.At - who.At); boar.Foe.Hp = 1e6;
        region.Step(); who.Hear(region.Now, new Spot(region.Now, to, 0), who.Moved, [new Input(1, Press.Gift, region.Now) { To = to }]); region.Step(); who.Stands(region.Now); Assert.True(Vector2.Distance(who.At, to) < 0.5f, $"{who.At} {to}, {region.RefusedSteps}");
        for (var i = 0; i < 8 && who.Fight.Awakening.Done == 0; i++) { region.Step(); who.Hear(region.Now, new Spot(region.Now, who.At, Flat.YawTo(boar.At - who.At)), who.Moved, [new Input(2 + i, Press.Swing, region.Now)]); Pass(region, who, 0.7); }
        Assert.Contains(boar.Foe, who.Fight.Foes); Assert.Equal(1, who.Fight.Awakening.Done);
    }

    [Fact]
    public void AnAwakenedCatsFallStrikesWhoeverStandsWhereItLands()
    {
        foreach (var awake in new[] { true, false })
        {
            var (region, boar, old) = WithBoar("cats_fall", awake, 2.5f); boar.Foe.Hp = 1e6; var at = old.At; var ground = Land.Height(at.X, at.Y); var who = High(region, old, "cats_fall", awake, 7); var began = double.MaxValue; var hits = new List<Event>(); region.Told += (_, e) => { if (e.Kind == EventKind.Hit) hits.Add(e); };
            for (var i = 0; i < 60; i++) { region.Step(); if (region.RefusedSteps == 1 && began > 1e9) began = region.Now + 0.2; var t = (float)Math.Max(0, region.Now - began); who.Hear(region.Now, new Spot(region.Now, at, 0, Math.Max(ground, ground + 6.98f - Gravity * t * t / 2)), who.Moved, []); }
            Assert.Equal(1, region.RefusedSteps); Assert.Equal(awake ? 1 : 0, hits.Count); if (awake) Assert.Contains(boar.Foe, who.Fight.Foes);
        }
    }

    [Fact]
    public void AwakeningReachesThePlayersOwnGame()
    {
        var region = new PlayedRegion(Given.Content, Given.Map with { Creatures = [] }, 1); var life = Awake(region, "momentum"); life.GiftRecord.Awakened = false; life.GiftRecord.Done = 10; var told = new List<Event>(); region.Told += (_, e) => told.Add(e); var who = region.Join("New", life, Given.Map.Start); Pass(region, who, 0.5);
        Assert.True(who.Fight.GiftAwake); Assert.Contains(told, e => e.Kind == EventKind.Life); Assert.Single(told, e => e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Awoke);
    }

    // ---- fights and body ----------------------------------------------------------------

    [Theory, InlineData("iron_gut", true), InlineData("momentum", false)]
    public void RawMeatIsAMealOnlyForAnIronGut(string gift, bool eats)
    {
        var region = new PlayedRegion(Given.Content, Given.Boar.On(Given.Map), 1); var life = Awake(region, gift, false); life.Belongings!.Goods["boar_meat"] = 1; var who = region.Join("Hungry", life, region.Beasts[0].At + new Vector2(0, -40)); Pass(region, who, 0.5, new Input(1, Press.Take, region.Now + 0.03) { Skill = "boar_meat" });
        Assert.Equal((eats ? 0 : 1, eats), (life.Belongings.Goods.GetValueOrDefault("boar_meat"), life.Meal is not null)); Assert.Equal(eats ? 1 : 0, who.Fight.Awakening.Done);
    }

    [Theory, InlineData(true, 1.3), InlineData(false, 1)]
    public void ACryOfASlowHourglassLastsLongerOnTheOthersOnceItIsAwake(bool awake, double longer)
    {
        double Heard(string gift, bool on)
        {
            var (region, boar, who) = WithBoar(gift, on); who.Life.Skills["battle_cry"] = new SkillState { Id = "battle_cry" }; var other = region.Join("Friend", region.NewLife("human"), who.At + new Vector2(1, 0)); who.Do(() => { who.Fight.Engage(boar.Foe); who.Fight.FillWill(); });
            boar.Mind.Provoke(who); for (var i = 0; i < 6; i++) { region.Step(); who.Stands(region.Now, i == 2 ? [new Input(1, Press.Skill, region.Now) { Skill = "battle_cry" }] : []); other.Stands(region.Now, []); } return other.Fight.CrySecondsLeft + 6 * PlayedRegion.Seconds;
        }
        var plain = Heard("momentum", false); Assert.True(plain > 1); var cry = Given.Content.Config.Assumed.LiveCombat.BattleCryLastsSeconds; Assert.InRange(Heard("slow_hourglass", awake) - plain, (longer - 1) * cry - 0.01, (longer - 1) * cry + 0.01);
    }

    /// <summary>Power Strike on the shared server, with Hundred Hands pressed before it or not.</summary>
    [Fact]
    public void HundredHandsRepeatATechniqueOnTheServer()
    {
        double Lost(bool press)
        {
            var (region, boar, who) = WithBoar("hundred_hands", true, -1.5f); who.Life.Skills["power_strike"] = new SkillState { Id = "power_strike" }; who.Do(() => { who.Fight.Engage(boar.Foe); who.Fight.FillWill(); }); region.Step(); who.Stands(region.Now, press ? [new Input(1, Press.Gift, region.Now)] : []);
            Pass(region, who, 0.2); Assert.Equal(press, who.Fight.HandsSecondsLeft > 0); var whole = boar.Foe.Hp; region.Step(); who.Stands(region.Now, [new Input(press ? 2 : 1, Press.Skill, region.Now, (ushort)boar.Number, "power_strike")]); Pass(region, who, 1.2); Assert.Empty(region.RefusedPresses); return whole - boar.Foe.Hp;
        }
        var once = Lost(false); Assert.True(once > 0); Assert.InRange(Lost(true) / once, 1.6, 2.4);
    }

    /// <summary>Two players beat a boar, and one of them has set the dice for a drop.</summary>
    [Fact]
    public void WhatTheDiceChooseGoesToWhoeverLoadedThem()
    {
        for (var i = 0; i < 6; i++)
        {
            var (region, boar, who) = WithBoar("loaded_dice", false, -1.5f); var other = region.Join("Friend", region.NewLife("human"), boar.At + new Vector2(0, 1.5f)); for (var n = 0; n < 2; n++) who.Do(() => who.Fight.UseGift(null)); Assert.Equal(LuckFor.Drop, who.Fight.DiceFor);
            foreach (var f in new[] { who, other }) f.Do(() => f.Fight.Engage(boar.Foe)); boar.Foe.Hp = 30; List<Event> told = [], beside = []; region.Told += (to, e) => (to == who ? told : beside).Add(e);
            for (var n = 1; n < 40 && boar.Foe.Alive; n++) foreach (var f in new[] { who, other }) { region.Step(); foreach (var g in new[] { who, other }) g.Hear(region.Now, new Spot(region.Now, g.At, Flat.YawTo(boar.At - g.At)), g.Moved, g == f ? [new Input(n, Press.Swing, region.Now)] : []); Pass(region, who, 0.6); other.Stands(region.Now); }
            Assert.False(boar.Foe.Alive); Assert.Equal(1, who.Life.Belongings!.Goods.GetValueOrDefault("beast_hide")); Assert.Equal(0, other.Life.Belongings!.Goods.GetValueOrDefault("beast_hide")); Assert.Equal(LuckFor.Nothing, who.Fight.DiceFor); Assert.Contains(told, e => e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Gift);
            // Whoever fought beside them reads who chose it, and whoever chose it only sees the thing itself.
            var chose = Assert.Single(beside, e => e.Kind == EventKind.Found && (Finding)e.Who == Finding.Chosen); Assert.Equal(who.Name, chose.Text); Assert.Equal(1, Grounds.Read(Given.Content, chose.Bytes.ToArray()).Goods["beast_hide"]); Assert.DoesNotContain(told, e => e.Kind == EventKind.Found && (Finding)e.Who == Finding.Chosen);
        }
    }

    /// <summary>A spark elemental where the boar stands, and somebody 8 m from it.</summary>
    private static (PlayedRegion Region, Beast Caster, Fighter Who) WithCaster(string gift, bool awake)
    {
        var map = Given.Boar.On(Given.Map); var region = new PlayedRegion(Given.Stubborn, map with { Creatures = [map.Creatures[0] with { Kind = "spark_elemental" }] }, 1); var b = region.Beasts[0]; var life = Awake(region, gift, awake); life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; life.Motes = LifeEngine.Derive(life).MaxMotes;
        return (region, b, region.Join("Gifted", life, b.At + new Vector2(0, -8)));
    }

    /// <summary>The spell of a creature hits, the button gives it back, and it flies and hurts. A game that only shows the fight hears that it can.</summary>
    [Fact]
    public void ASpellIsGivenBackOnTheServer()
    {
        var (region, caster, who) = WithCaster("spell_thief", false); List<Event> told = []; region.Told += (_, e) => told.Add(e); caster.Mind.Provoke(who); var number = 1;
        for (var i = 0; i < 600 && who.Fight.StolenSpell is null; i++) { who.Life.Hp = Given.Most(who); region.Step(); who.Stands(region.Now, []); }
        Assert.Equal("ember_bolt", who.Fight.StolenSpell?.Id); Assert.Contains(told, e => e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Gift && e.Text == "spell_thief");
        var mirror = new LiveCombat(Given.Content, Awake(region, "spell_thief", false), Given.Content.Regions["sunfields"], new Random(1)) { Shared = new SharedFight { Mirror = true } }; mirror.Life.Skills["ember_bolt"] = new SkillState { Id = "ember_bolt" }; mirror.Say(Rules.Said.Gift, "spell_thief", 0, null); Assert.Equal("ember_bolt", mirror.StolenSpell?.Id);
        for (var i = 0; i < 40 && !who.Fight.Casting; i++) { who.Life.Hp = Given.Most(who); region.Step(); who.Stands(region.Now, who.Fight.NextGift(null) == GiftUse.GiveBack ? [new Input(number++, Press.Gift, region.Now)] : []); }
        Assert.True(who.Fight.Casting); var whole = caster.Foe.Hp; var motes = who.Life.Motes; var casts = who.Fight.CastsOf("ember_bolt");
        for (var i = 0; i < 100 && caster.Foe.Hp >= whole; i++) { who.Life.Hp = Given.Most(who); region.Step(); who.Stands(region.Now, who.Fight.CastShare >= 1 ? [new Input(number++, Press.Loose, region.Now, (ushort)caster.Number) { To = caster.At - who.At }] : []); }
        Assert.True(caster.Foe.Hp < whole); Assert.True(who.Life.Motes < motes); Assert.Equal(casts, who.Fight.CastsOf("ember_bolt"));
    }

    /// <summary>Whoever sees the aether from birth sees a caster weave, and that kind counts once.</summary>
    [Fact]
    public void AKindOfCasterCountsForMoteSightOnTheServer()
    {
        var (region, caster, who) = WithCaster("mote_sight", false); caster.Mind.Provoke(who); for (var i = 0; i < 600; i++) { who.Life.Hp = Given.Most(who); region.Step(); who.Stands(region.Now, []); } Assert.Equal(["spark_elemental"], who.Life.GiftRecord.Different);
    }

    // ---- senses and ways ------------------------------------------------------------------

    /// <summary>A boar runs up from behind. It is heard, and counts once the body has turned to it before the fight.</summary>
    [Fact]
    public void WhoComesFromBehindIsHeardAndFoundOnTheServer()
    {
        foreach (var (turns, gift) in new[] { (true, "echo_hearing"), (false, "echo_hearing"), (true, "momentum") })
        {
            var (region, boar, who) = WithBoar(gift, false, -14); who.Life.LifeLevel = boar.Foe.Level; var away = Flat.YawTo(who.At - boar.At); boar.Mind.Provoke(who); var heard = 0.0;
            for (var i = 0; i < 400 && Vector2.Distance(boar.At, who.At) > 3; i++) { region.Step(); if (boar.Velocity.Length() > 0.3f) heard += PlayedRegion.Seconds; who.Hear(region.Now, new Spot(region.Now, who.At, turns && heard > 1.5 ? away + MathF.PI : away), who.Moved, []); }
            Assert.True(heard > 1.5); Assert.Equal(turns && gift == "echo_hearing" ? 1 : 0, who.Fight.Awakening.Done);
        }
    }

    [Fact]
    public void TheChronicleIsAskedOnceOnTheServer()
    {
        var region = new PlayedRegion(Given.Content, Given.Map with { Creatures = [] }, 1); Fighter Joins(bool awake) { var life = Awake(region, "old_soul", awake); life.Current["fire"] = 60; return region.Join("Old", life, Given.Map.Start); } void Asks(Fighter f, int number, string what) => Pass(region, f, 0.2, new Input(number, Press.Ask, region.Now + 0.03) { Skill = what });
        var young = Joins(false); Pass(region, young, 0.3); Asks(young, 1, "ember_touch"); Assert.Null(young.Fight.Gifts.Told); var told = new List<Event>(); region.Told += (_, e) => told.Add(e);
        var old = Joins(true); Pass(region, old, 0.3); told.Clear(); foreach (var (odd, i) in new[] { "", "nothing", "devourer" }.Select((o, i) => (o, i))) Asks(old, i + 1, odd); Assert.Null(old.Fight.Gifts.Told); Assert.DoesNotContain(told, e => e.Kind == EventKind.Life);
        Asks(old, 4, "ember_touch"); Assert.Equal("ember_touch", old.Fight.Gifts.Told); Assert.Contains(told, e => e.Kind == EventKind.Life); Asks(old, 5, "frost_grip"); Assert.Equal("ember_touch", old.Fight.Gifts.Told);
    }
}
