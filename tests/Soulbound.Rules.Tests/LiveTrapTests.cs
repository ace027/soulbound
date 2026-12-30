using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Traps, as the Numbers tab has them: laying, catching, what they teach, and what they must not do.</summary>
public class LiveTrapTests
{
    private static LiveCombat Start(string race = "human", int seed = 1, params string[] skills)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck((ulong)seed), new SavedLuck(5));
    }
    private static LiveCombat Has(LiveCombat f, params (string Id, int Count)[] things) { foreach (var (id, n) in things) f.Life.Belongings!.Goods[id] = n; return f; }
    private static int Of(LiveCombat f, string id) => f.Life.Belongings!.Goods.GetValueOrDefault(id);
    private static EncounterSummary? Wait(LiveCombat f, double seconds) { for (var n = (int)Math.Round(seconds / 0.1); n > 0; n--) if (f.Advance(0.1) is { } end) return end; return null; }
    private static Foe Some(string id = "dire_boar", double hp = 1e9) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp, Armor = 10 };
    private static LaidTrap Lay(LiveCombat f, string id = "snare", double x = 0) { Has(f, (id, Of(f, id) + 1)); Assert.Equal(ItemUse.Done, f.LayTrap(id, x, 0, 0)); Wait(f, 3.1); return f.Traps[^1]; }
    private static double Trickery(LiveCombat f) => f.Life.Lifetime.GetValueOrDefault("trickery");
    private static TrapSpec Spec => Content.Config.Spec.Traps;

    [Fact]
    public void TheNumbersAreThoseOfTheSpec()
    {
        Assert.Equal((3, 2, 1, 3, 8), (Spec.LaySeconds, Spec.TakeSeconds, Spec.Meters, Spec.AtOnce, Spec.SeenMeters)); Assert.Equal(2, Content.Config.Spec.Status.Effects["bind"].Seconds);
        Assert.Equal((0, 6), (Content.Materials["snare"].Use!.Power, Content.Materials["spike_trap"].Use!.Power)); Assert.Equal((8, 8), (Outfit.Price(Content, Content.Materials["snare"]), Outfit.Price(Content, Content.Materials["spike_trap"])));
        // A bind costs one power for each second, so the better trap is worth exactly what a Basic skill may be.
        Assert.Equal(8, Content.Materials["spike_trap"].Use!.Power + Content.Config.Spec.Status.Effects["bind"].Seconds);
        Assert.Equal(5, Spec.TheirsADay); Assert.Contains(Merchant.Materials(Content), m => m.Id == "snare"); Assert.DoesNotContain(Merchant.Materials(Content), m => m.Kind == "trap" && m.Id != "snare");
    }

    [Fact]
    public void LayingTakesThreeSecondsAndCostsOneOnlyWhenItIsDone()
    {
        var f = Has(Start(), ("snare", 2)); Assert.Equal(ItemUse.NotHere, f.LayTrap("spike_trap", 0, 0, 0)); Assert.Equal(ItemUse.NotHere, Has(f, ("bandage", 1)).LayTrap("bandage", 0, 0, 0)); Assert.Equal(ItemUse.Done, f.LayTrap("snare", 1, 2, 3)); Assert.Null(f.StartSwing());
        Wait(f, 2.8); Assert.Empty(f.Traps); Assert.InRange(f.HandlingShare, 0.9, 0.96); f.StopHandling(); Wait(f, 2); Assert.Empty(f.Traps); Assert.Equal(2, Of(f, "snare"));
        f.LayTrap("snare", 1, 2, 3); Wait(f, 3.1); Assert.Equal(new LaidTrap("snare", 1, 2, 3), Assert.Single(f.Traps)); Assert.Equal(1, Of(f, "snare")); Assert.NotNull(f.StartSwing());
    }

    [Fact]
    public void NobodyLaysOneInAFightAndAFightTakesTheHandsOff()
    {
        var f = Has(Start(), ("snare", 2)); f.LayTrap("snare", 0, 0, 0); Wait(f, 1); f.Engage(Some()); Wait(f, 0.1); Assert.Null(f.Handling); Assert.Equal(ItemUse.NotNow, f.LayTrap("snare", 0, 0, 0)); Assert.Equal(2, Of(f, "snare")); Assert.Equal(ItemUse.NotNow, f.Use("snare"));
        Wait(f, 30); Assert.Equal(ItemUse.Done, f.LayTrap("snare", 0, 0, 0));
    }

    [Fact]
    public void ThreeLieAtOnceAndTheOldestGivesWay()
    {
        var f = Start(); LaidTrap? gone = null; f.TrapLaid += (_, old) => gone = old; for (var i = 0; i < 3; i++) Lay(f, x: i); Assert.Null(gone); Lay(f, x: 3); Assert.Equal([1, 2, 3], f.Traps.Select(t => t.X)); Assert.Equal(0, gone!.X);
    }

    [Fact]
    public void AnUnusedOneComesBackIntoTheBag()
    {
        var f = Start(); var trap = Lay(f); LaidTrap? taken = null; f.TrapTaken += (t, left) => { taken = t; Assert.True(left.Empty); }; Assert.Equal(ItemUse.Done, f.TakeTrap(trap)); Wait(f, 1.8); Assert.Single(f.Traps); Assert.True(f.Lifting); Wait(f, 0.3); Assert.Empty(f.Traps); Assert.Equal(trap, taken); Assert.Equal(1, Of(f, "snare"));
        f.TakeTrap(new LaidTrap("snare", 50, 0, 0)); Wait(f, 2.1); Assert.Equal(2, Of(f, "snare"));   // somebody else's
        var told = 0; f.TrapTaken += (_, left) => told++; f.FallsApart = t => t.X > 50; f.TakeTrap(new LaidTrap("snare", 60, 0, 0)); Wait(f, 2.1); Assert.Equal((1, 2), (told, Of(f, "snare")));   // one too many falls apart
    }

    [Fact]
    public void ASnareHoldsForTwoSecondsHurtsNobodyAndStartsTheFight()
    {
        var f = Start(); var trap = Lay(f); var boar = Some(); Assert.False(f.InFight); Assert.Equal(0, f.StepsOn(trap, boar)); Assert.True(f.InFight); Assert.Empty(f.Traps); Assert.Equal(boar.MaxHp, boar.Hp);
        Assert.Equal(0, f.Moves(boar)); Assert.Equal(1, f.Acts(boar)); Wait(f, 1.9); Assert.Equal(0, f.Moves(boar)); Wait(f, 0.2); Assert.Equal(1, f.Moves(boar));
    }

    [Fact]
    public void OnceInAFightIsEnoughForAFoe()
    {
        var f = Start(); var first = Lay(f); var second = Lay(f, x: 5); var boar = Some(); f.StepsOn(first, boar); Wait(f, 3); Assert.False(f.WouldCatch(boar)); Assert.Null(f.StepsOn(second, boar)); Assert.Single(f.Traps); Assert.Equal(0, f.StepsOn(second, Some())); Assert.Null(f.StepsOn(second, Some()));
        Wait(f, 40); Assert.False(f.InFight); Assert.True(f.WouldCatch(boar));
    }

    [Fact]
    public void ControlRulesHoldForTraps()
    {
        var champion = Some("slayer"); Assert.Equal("champion", champion.Def.Tier); var boar = Some();
        var g = Start(); g.StepsOn(Lay(g), champion); Wait(g, 0.9); Assert.Equal(0, g.Moves(champion)); Wait(g, 0.2); Assert.Equal(1, g.Moves(champion));
        var h = Start(); var a = Lay(h); h.Inflict(boar, "bind"); Wait(h, 2.1); h.StepsOn(a, boar); Wait(h, 0.9); Assert.Equal(0, h.Moves(boar)); Wait(h, 0.2); Assert.Equal(1, h.Moves(boar));   // the second hold in a row is half as long
    }

    [Fact]
    public void SpikesStrikeWithTheTrapsPowerWhateverTheHandHolds()
    {
        double Hurt(string trap, Action<LiveCombat>? change = null) { var f = Start(); change?.Invoke(f); var laid = Lay(f, trap); var boar = Some(); return f.StepsOn(laid, boar)!.Value; }
        var plain = Hurt("spike_trap"); Assert.True(plain > 0); Assert.Equal(plain, Hurt("spike_trap", f => { f.Life.Belongings!.Main = new Gear { Kind = "sword", Material = "iron", Quality = "masterwork" }; }), 9);
        Assert.Equal(Content.Config.Spec.Items.Quality["fine"], Hurt("spike_trap~fine") / plain, 9); Assert.Equal(Content.Config.Spec.Items.Quality["crude"], Hurt("spike_trap~crude") / plain, 9); Assert.False(Content.Materials.ContainsKey("snare~fine"));
    }

    [Fact]
    public void ACaughtFoeCanBeBeatenByTheTrapAlone()
    {
        var f = Start(); var boar = Some(hp: 1); Assert.True(f.StepsOn(Lay(f, "spike_trap"), boar) > 0); Assert.False(boar.Alive); var end = Wait(f, 1); Assert.Equal(1, end!.Kills); Assert.Equal(0, f.Life.Counter(LiveCounters.UnarmedKills));
    }

    [Fact]
    public void ItTeachesOnceForEachCreature()
    {
        var f = Start(); var boar = Some(); f.StepsOn(Lay(f), boar); Assert.Equal(1, f.Life.Counter(LiveCounters.TargetsTrapped)); var end = Wait(f, 40); Assert.True(end!.Xp > 0); var had = Trickery(f); Assert.True(had > 0);
        f.StepsOn(Lay(f), boar); Wait(f, 40); Assert.Equal(1, f.Life.Counter(LiveCounters.TargetsTrapped)); Assert.Equal(had, Trickery(f), 9);
        f.StepsOn(Lay(f), Some()); Assert.Equal(2, f.Life.Counter(LiveCounters.TargetsTrapped));
    }

    [Fact]
    public void WhatCantBeBoundTeachesNothing()
    {
        var f = Start(); var trap = Lay(f, "spike_trap"); var boar = Some(); for (var i = 0; i < 3; i++) { Assert.True(f.Inflict(boar, "bind")); Wait(f, 2.1); } Assert.False(f.Inflict(boar, "bind"));
        Assert.True(f.StepsOn(trap, boar) > 0); Assert.Equal(1, f.Moves(boar)); Assert.Equal(0, f.Life.Counter(LiveCounters.TargetsTrapped)); Assert.Empty(f.Traps); Assert.Contains("calamity", Content.Config.Spec.Status.Effects["bind"].NotOn);
    }

    [Fact]
    public void FifteenTeachTrapMakingAndOnlyThenCanSpikeTrapsBeMade()
    {
        var f = Has(Start(), ("iron", 1), ("oak", 2), ("linen", 1)); var spikes = Content.Recipes["spike_trap"]; Assert.Equal(WorkUse.Unknown, f.CanMake(spikes)); Assert.Equal(WorkUse.Ready, f.CanMake(Content.Recipes["snare"]));
        f.Life.Bump(LiveCounters.TargetsTrapped, 13); f.StepsOn(Lay(f), Some()); Wait(f, 40); Assert.False(f.Life.Skills.ContainsKey("trap_making")); f.StepsOn(Lay(f), Some()); Assert.Contains("trap_making", Wait(f, 40)!.NewSkills);
        var wood = f.Life.Counter(LiveCounters.WoodenMade); Assert.Equal(WorkUse.Ready, f.StartWork("spike_trap")); Wait(f, 61); Assert.Equal(3, f.Life.Belongings!.Goods.Where(g => g.Key.StartsWith("spike_trap")).Sum(g => g.Value)); Assert.Equal(wood, f.Life.Counter(LiveCounters.WoodenMade)); Assert.True(f.Life.Skills["trap_making"].Points > 0);
        Assert.Equal(WorkUse.Ready, f.StartWork("snare")); Wait(f, 61); Assert.Equal(3, Of(f, "snare"));   // simple work never fails
    }

    /// <summary>What an hour of gathering, making and selling to a stall comes to, with three minutes for each unit gathered, the pace all prices rest on. Shards are bought.</summary>
    private static double AnHourOf(LifeState l, Recipe r)
    {
        double sold = 0; foreach (var (quality, chance) in Crafting.Chances(l, r)) if (quality is not null) sold += chance * (r.Gear is { } g ? Merchant.Pays(Content, new Gear { Kind = g.Kind, Material = g.Material, Quality = quality }) : r.Count * Merchant.Pays(Content, Content.Materials[Crafting.Variant(Content.Materials[r.Makes], quality)]));
        var shards = r.Takes.Where(t => t.Id == "shard").Sum(t => t.Count); return 60 * (sold - shards * Merchant.Asks(l, Content.Materials["shard"])) / (3 * r.Takes.Where(t => t.Id != "shard").Sum(t => t.Count) + r.Minutes);
    }

    /// <summary>Nobody should make traps for the money: whatever the craft rank, the same iron, oak or linen is worth more as a sword, a bow or a robe.</summary>
    [Fact]
    public void TrapsPayNoBetterThanOtherWork()
    {
        foreach (var points in new[] { 6, 20, 60, 150 })
        {
            var life = Start(skills: Crafting.Crafts).Life; foreach (var s in life.Skills.Values) s.Level = Math.Max(1, points / 6); bool Plain(Recipe r) => r is { Waits: false, Daring: false, Gear: null or { Aspect: null } } && !Crafting.TooHard(life, r) && r.Takes.All(t => Content.Materials[t.Id].Grade == "common" || t.Id == "shard");
            var gear = Content.Recipes.Values.Where(r => Plain(r) && r.Gear is not null).ToDictionary(r => r.Id, r => AnHourOf(life, r)); var least = gear.Values.Min();
            foreach (var id in new[] { "snare", "spike_trap" }) Assert.True(AnHourOf(life, Content.Recipes[id]) <= least, $"{points}: {id} {AnHourOf(life, Content.Recipes[id]):0.0} an hour, {string.Join(", ", gear.OrderBy(g => g.Value).Take(4).Select(g => $"{g.Key} {g.Value:0}"))} to {gear.Values.Max():0}");
        }
    }

    /// <summary>Nor should anybody live off the raiders' snares: all that can be kept in a day of the world, 40 minutes, are worth less than an hour of the poorest craft.</summary>
    [Fact]
    public void TheRaidersSnaresAreNoLiving()
    {
        var day = Spec.TheirsADay * Merchant.Pays(Content, Content.Materials["snare"]); Assert.InRange(day * 60 / Content.Config.Assumed.LiveWorld.DayMinutes, 10, 40);
    }

    [Fact]
    public void ACatchPractisesTrapMaking()
    {
        var f = Start(skills: "trap_making"); f.StepsOn(Lay(f), Some()); Wait(f, 40); Assert.True(f.Life.Skills["trap_making"].Points > 0);
    }

    [Fact]
    public void FriendsSpiritsAndGuardsNeverSetOneOff()
    {
        var f = Start(); var trap = Lay(f); var friend = Some(); friend.Who = f.Life.Pack.NameFor("dire_boar"); f.Life.Pack.Befriend(friend.Who, friend.Def); Assert.True(f.IsFriend(friend)); Assert.Null(f.StepsOn(trap, friend));
        foreach (var c in Content.Creatures.Values.Where(c => c.Tags.Contains("spirit") || c.GuardsTown)) Assert.Null(f.StepsOn(trap, Some(c.Id))); Assert.Single(f.Traps); Assert.False(f.InFight);
    }

    /// <summary>People of the town may stand in a fight like any creature, but they know where not to step.</summary>
    [Fact]
    public void TownspeopleNeverSetOneOffButBountyHuntersDo()
    {
        var f = Start(); foreach (var id in new[] { "cob_penny", "maud_kersey" }) { var foe = Attacks.Foe(Content, Content.People.ById[id]); var trap = Lay(f, x: 1); Assert.False(f.WouldCatch(foe)); Assert.Null(f.StepsOn(trap, foe)); f.TakeTrap(trap); Wait(f, 2.1); }
        Assert.False(f.InFight); Assert.Empty(f.Life.Wrongs); foreach (var id in new[] { "bounty_soldier", "bounty_leader" }) { var trap = Lay(f, x: 2); var foe = Some(id); LiveCombat.Hunts(foe, new Patrol { Faction = "the_crown", Day = 1, Soldiers = 2 }); Assert.Equal(0, f.StepsOn(trap, foe)); Assert.Equal(0, f.Moves(foe)); Wait(f, 40); }
        Assert.Equal(2, f.Life.Counter(LiveCounters.TargetsTrapped));
    }

    /// <summary>A catch is one blow of the player's, whichever trap it was, and somebody who serves a faction holds it against them once.</summary>
    [Theory]
    [InlineData("snare")]
    [InlineData("spike_trap")]
    public void ACatchIsHeldAgainstThePlayerOnce(string trap)
    {
        var f = Start(); f.Watched = () => true; var told = 0; f.StandingChanged += _ => told++; var raider = Some("goblin_raider"); raider.Side = "the_crown"; Assert.NotNull(raider.Faction); f.StepsOn(Lay(f, trap), raider); Assert.Equal(1, told); var hp = raider.Hp;
        Wait(f, 2.5); Assert.Equal(1, told); Assert.Equal(hp, raider.Hp); Wait(f, 40); Assert.Equal(1, told);
    }

    [Fact]
    public void SomebodyElsesSnareHoldsThePlayerUnhurt()
    {
        var f = Start(); var hp = f.Life.Hp; Assert.True(f.StepInto("snare")); Assert.True(f.Rooted); Assert.False(f.InFight); Assert.NotNull(f.StartSwing()); Wait(f, 1.9); Assert.True(f.Rooted); Wait(f, 0.2); Assert.False(f.Rooted); Assert.Equal(hp, f.Life.Hp); Assert.False(f.StepInto("bandage"));
    }

    [Fact]
    public void EverythingAboutTrapsIsSaved()
    {
        var f = Has(Start(), ("spike_trap~fine", 1)); var boar = Some(); f.StepsOn(Lay(f), boar); Lay2(f); void Lay2(LiveCombat on) { Wait(on, 40); Lay(on, x: 4); on.LayTrap("spike_trap~fine", 7, 1, 2); Wait(on, 1); }
        var bytes = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var g = new LiveCombat(Content, f.Life, f.Region, new SavedLuck(1), new SavedLuck(5)); Keeper.Load(Content, bytes, SavedGame.PlayFormat, g.Keep);
        Assert.Equal(f.Traps, g.Traps); Assert.Equal((f.Handling, f.HandlingShare), (g.Handling, g.HandlingShare)); Assert.Equal(bytes, Keeper.Save(Content, SavedGame.PlayFormat, g.Keep)); Wait(g, 2.2); Assert.Equal(2, g.Traps.Count);
        g.GatherTraps(); Assert.Empty(g.Traps); Assert.Equal((1, 1), (Of(g, "snare"), Of(g, "spike_trap~fine")));
    }
}
