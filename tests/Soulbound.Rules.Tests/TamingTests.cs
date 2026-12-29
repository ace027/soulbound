using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Numbers tab, Fight and travel values: befriending, taming, companions and mounts.</summary>
public class TamingTests
{
    private static readonly CreatureDef Wolf = Content.Creatures["forest_wolf"], Boar = Content.Creatures["dire_boar"], Bear = Content.Creatures["cave_bear"], Panther = Content.Creatures["shadow_panther"];
    private static readonly double DayMinutes = Spec.Time.InGameDayRealMinutes;

    /// <summary>Dice that always fall the same way.</summary>
    private sealed class Fixed(double roll) : Random { public override double NextDouble() => roll; }
    private static readonly Random Yes = new Fixed(0), No = new Fixed(0.999);

    private static LifeState With(string? gift = null, params string[] skills)
    {
        var life = NewLife(); foreach (var id in skills) life.Skills[id] = new SkillState { Id = id };
        if (gift is not null) life.Birthright = new BirthrightState { Id = gift }; return life;
    }
    private static TamingBar For(LifeState l, CreatureDef c, bool guards = false) => Taming.ToTame(l, new Pack(l), c, "one", guards);
    private static LifeState Tamer() => With(skills: "animal_taming");
    private static LifeState Master() => With(skills: ["animal_taming", "beast_master"]);
    private static void Days(LifeState life, Pack pack, int days) { life.PlayMinutes += days * DayMinutes; pack.Advance(); }

    // ---- who can be tamed ------------------------------------------------------------

    [Fact]
    public void WhoCanBeTamedDependsOnTheSkillAndTheBeast()
    {
        Assert.Equal(TamingBar.NeedsAnimalTaming, For(With(), Wolf)); Assert.Equal(TamingBar.None, Taming.ToBefriend(Content, Wolf));
        Assert.Equal(TamingBar.None, For(Tamer(), Bear)); Assert.Equal(TamingBar.NeedsBeastMaster, For(Tamer(), Panther)); Assert.Equal(TamingBar.None, For(Master(), Panther));
        Assert.Equal(TamingBar.NotThisOne, For(Master(), Wolf, guards: true)); Assert.Equal(TamingBar.NotThisOne, For(Master(), Content.Creatures["rune_guardian"])); Assert.Equal(TamingBar.NotThisOne, For(Master(), Content.Creatures["bandit"]));
    }

    [Fact]
    public void EveryBeastEatsSomethingAndChampionsAreOnlyFriends()
    {
        foreach (var (id, habits) in Spec.Taming.Beasts) { var c = Content.Creatures[id]; Assert.Contains("beast", c.Tags); Assert.NotEmpty(habits.Eats); Assert.Contains(c.Tier, Spec.Taming.Tiers.Keys); Assert.Equal(c.Tier == "champion", For(Master(), c) == TamingBar.OnlyBefriend); }
        Assert.All(Content.Creatures.Values.Where(c => c.Family == "beast" && !c.IsBoss), c => Assert.Contains(c.Id, Spec.Taming.Beasts.Keys)); Assert.Equal((TamingBar.None, TamingBar.NeedsBeastMaster), (For(Tamer(), Content.Creatures["slagback"]), For(Tamer(), Content.Creatures["thunderhorn_stag"])));
        Assert.True(Taming.Eats(Content, "dire_boar", "plant")); Assert.False(Taming.Eats(Content, "forest_wolf", "plant")); Assert.False(Taming.Eats(Content, "bandit", "meat"));
    }

    [Fact]
    public void TheChanceFollowsTheTierAndTheLevels()
    {
        var l = Tamer(); Assert.Equal(0.8, Taming.Chance(l, Wolf, l.LifeLevel), 9); Assert.Equal(0.6, Taming.Chance(l, Boar, l.LifeLevel), 9); Assert.Equal(0.4, Taming.Chance(l, Panther, l.LifeLevel), 9);
        Assert.Equal(0.5, Taming.Chance(l, Boar, l.LifeLevel + 5), 9); Assert.Equal(0.1, Taming.Chance(l, Boar, l.LifeLevel + 60), 9); Assert.Equal(0.95, Taming.Chance(l, Wolf, l.LifeLevel - 60), 9);
    }

    // ---- patience --------------------------------------------------------------------

    [Fact]
    public void ItTakesPatienceCloseByAndACalmBeast()
    {
        static double Takes(LifeState l, CreatureDef c) { var w = new Courtship(l, c); var t = 0.0; while (w.Step(0.5, 2, calm: true) == Patience.Waiting) t += 0.5; Assert.Equal(1, w.Share); return t + 0.5; }
        Assert.Equal(30, Takes(With(), Wolf)); Assert.Equal(60, Takes(With(), Boar)); Assert.Equal(120, Takes(With(), Panther)); Assert.Equal(30, Takes(With("gentle_hands"), Boar));

        Patience After(double meters = 2, bool calm = true, double hurt = 1e9, bool soothed = false) { var w = new Courtship(With(), Wolf); w.Step(20, 2, true); w.Step(1, meters, calm, hurt, soothed); return w.Step(20, 2, true); }
        Assert.Equal(Patience.Done, After()); Assert.Equal(Patience.Done, After(meters: 3)); Assert.Equal(Patience.Broken, After(meters: 3.1)); Assert.Equal(Patience.Broken, After(calm: false));
        Assert.Equal(Patience.Broken, After(hurt: 299)); Assert.Equal(Patience.Done, After(hurt: 300)); Assert.Equal(Patience.Done, After(hurt: 10, soothed: true));
    }

    [Fact]
    public void ABeastThatWouldNotIsAskedAgainTheNextDay()
    {
        var l = Tamer(); var pack = new Pack(l); Assert.Null(pack.Tame("w1", Wolf, 1, No)); Assert.Equal(TamingBar.TriedToday, Taming.ToTame(l, pack, Wolf, "w1")); Assert.Equal(TamingBar.None, Taming.ToTame(l, pack, Wolf, "w2"));
        Assert.Throws<InvalidOperationException>(() => pack.Tame("w1", Wolf, 1, Yes)); Days(l, pack, 1); Assert.NotNull(pack.Tame("w1", Wolf, 1, Yes));
    }

    [Fact]
    public void ABeastCountsAsAFriendOnceAndStaysOneWhenItIsReleased()
    {
        var l = Tamer(); var pack = new Pack(l); Assert.True(pack.Befriend("b1", Boar)); Assert.False(pack.Befriend("b1", Boar)); Assert.True(pack.Befriend("b2", Boar)); Assert.Equal((2, 1), (pack.Friends, pack.FriendKinds));
        var wolf = pack.Tame("w1", Wolf, 1, Yes)!; Assert.Equal((3, 2), (pack.Friends, pack.FriendKinds)); Assert.True(pack.Release(wolf)); Assert.Empty(pack.Companions); Assert.True(pack.IsFriend("w1"));
    }

    // ---- room ------------------------------------------------------------------------

    [Fact]
    public void OneCompanionAndOneMountUntilBeastMaster()
    {
        var l = Tamer(); var pack = new Pack(l); var wolf = pack.Tame("w1", Wolf, 1, Yes)!; Assert.Equal(TamingBar.NoRoom, Taming.ToTame(l, pack, Wolf, "w2"));
        var boar = pack.Tame("b1", Boar, 1, Yes)!; Assert.Same(boar, pack.Mount); Assert.Equal([wolf], pack.Companions); Assert.True(pack.Carries); Assert.False(pack.Fights(boar)); Assert.Equal(TamingBar.NoRoom, Taming.ToTame(l, pack, Bear, "c1"));
        l.Skills["beast_master"] = new SkillState { Id = "beast_master" }; var bear = pack.Tame("c1", Bear, 1, Yes)!; Assert.Equal([wolf, bear], pack.Companions);
        Assert.False(pack.Saddle(wolf)); Assert.True(pack.Saddle(bear)); Assert.Same(bear, pack.Mount); Assert.Equal([wolf, boar], pack.Companions);
    }

    // ---- loyalty ---------------------------------------------------------------------

    [Fact]
    public void LoyaltyRunsOnFoodAndPlayedTime()
    {
        var l = Tamer(); var pack = new Pack(l); var wolf = pack.Tame("w1", Wolf, 1, Yes)!; TamedBeast? left = null; pack.Left += b => left = b; Assert.Equal(50, wolf.Loyalty);
        l.ClockMinutes += 1e6; pack.Advance(); Assert.Equal(50, wolf.Loyalty);                          // away for years
        Assert.False(pack.Feed(wolf, "meat")); Days(l, pack, 1); Assert.Equal(50, wolf.Loyalty);         // what it was tamed with was today's meal
        Assert.False(pack.Feed(wolf, "plant")); Assert.True(pack.Feed(wolf, "meat")); Assert.False(pack.Feed(wolf, "meat")); Assert.Equal(55, wolf.Loyalty);
        Days(l, pack, 4); Assert.Equal(25, wolf.Loyalty); Assert.True(pack.Fights(wolf)); Days(l, pack, 1); Assert.Equal(15, wolf.Loyalty); Assert.False(pack.Fights(wolf)); Assert.Null(left);
        pack.SawCruelty(); Assert.Same(wolf, left); Assert.Empty(pack.Companions); Assert.True(pack.IsFriend("w1"));
    }

    // ---- fighting --------------------------------------------------------------------

    [Theory]
    [InlineData(false, 1, 0.8, 0.5)]
    [InlineData(true, 1, 1.6, 1.0)]
    [InlineData(true, 2, 1.6, 1.0)]
    public void APairIsAsStrongAsOneAlone(bool master, int beasts, double power, double health)
    {
        var l = master ? Master() : Tamer(); l.LifeLevel = 20; l.Stage = 2; var pack = new Pack(l); for (var i = 0; i < beasts; i++) pack.Tame($"w{i}", Wolf, 1, Yes);
        var stats = LifeEngine.Derive(l); Assert.Equal(health * stats.MaxHp, pack.MaxHp * beasts, 6);
        Assert.Equal(power, beasts * pack.Power, 9); Assert.Equal(1.5, Spec.Taming.BiteSeconds);
        Assert.Equal(Formulas.Damage(Spec.Combat, pack.Power, stats.AttackScalar, 0), pack.Bite(0, 1), 9); Assert.True(pack.Bite(20, 1) < pack.Bite(0, 1));
    }

    [Fact]
    public void InADungeonEveryCompanionIsAsStrongAsOneOfAPair()
    {
        // Otherwise someone with two would gain by sending one away before going in.
        var many = new List<(double, double)>(); foreach (var (master, beasts) in new[] { (false, 1), (true, 1), (true, 2) })
        {
            var l = master ? Master() : Tamer(); var pack = new Pack(l); for (var i = 0; i < beasts; i++) pack.Tame($"w{i}", Wolf, 1, Yes); var outside = (pack.Power, pack.MaxHp); Assert.Equal(master && beasts == 1, pack.WeakerInside);
            pack.Within(true); many.Add((pack.Power, pack.MaxHp)); Assert.Equal(0.8, pack.Power); Assert.Equal(0.5, pack.MaxHp / LifeEngine.Derive(l).MaxHp, 9); if (pack.WeakerInside) Assert.Equal((outside.Power / 2, outside.MaxHp / 2), many[^1]);   // "half", says the page
            pack.Within(false); Assert.Equal(outside, (pack.Power, pack.MaxHp));
        }
        Assert.Single(many.Distinct());
    }

    [Fact]
    public void AFallenOneWaitsAnHourAndTheOtherGrowsNoStronger()
    {
        var l = Master(); var pack = new Pack(l); var a = pack.Tame("w1", Wolf, 1, Yes)!; var b = pack.Tame("p1", Panther, 1, Yes)!; var (power, most) = (pack.Power, pack.MaxHp);
        pack.Hurt(a, most / 2); Assert.Equal(0.5, a.Health, 9); pack.Hurt(a, most); Assert.False(pack.Fights(a)); Assert.True(pack.Fights(b)); Assert.Equal((power, most), (pack.Power, pack.MaxHp));
        l.ClockMinutes += 59; pack.Advance(); Assert.Contains(a, pack.Companions); pack.Revive(a, 0.25); Assert.True(pack.Fights(a)); l.ClockMinutes += 100; pack.Advance(); Assert.Contains(a, pack.Companions);
        pack.Hurt(a, most); l.ClockMinutes += 60; pack.Advance(); Assert.Equal([b], pack.Companions);
    }

    [Fact]
    public void WinsCountForEachBeastEvenAfterItIsGone()
    {
        var l = Tamer(); var pack = new Pack(l);
        for (var i = 0; i < 3; i++) { var wolf = pack.Tame($"w{i}", Wolf, 1, Yes)!; for (var n = 0; n < 9 + i; n++) pack.Won(); pack.Release(wolf); }
        pack.Won(); Assert.Equal(2, pack.WonBeside(10)); Assert.Equal(1, pack.WonBeside(11));
    }

    // ---- saving ----------------------------------------------------------------------

    [Fact]
    public void ThePackComesBackAsItWas()
    {
        var l = Master(); var pack = new Pack(l); var a = pack.Tame("w1", Wolf, 1, Yes)!; pack.Tame("b1", Boar, 1, Yes); pack.Tame("c1", Bear, 1, Yes); pack.Befriend("p1", Panther); pack.Won(); Days(l, pack, 2);
        pack.Hurt(a, 1e9); Assert.NotNull(a.FellAt); 
        var luck = new Fixed(0.999); pack.Release(pack.Mount!); Assert.Null(pack.Tame("b7", Boar, 1, luck));

        var saved = Keeper.Save(Content, 1, pack.Keep); var back = new Pack(l); Keeper.Load(Content, saved, 1, back.Keep);
        Assert.Equal(Keeper.Save(Content, 1, back.Keep), saved); Assert.Equal((pack.Friends, pack.FriendKinds, pack.WonBeside(1), pack.Power, pack.MaxHp), (back.Friends, back.FriendKinds, back.WonBeside(1), back.Power, back.MaxHp));
        Assert.True(back.TriedToday("b7")); Assert.Null(back.Mount); Assert.Equal(pack.Companions.Select(b => (b.Who, b.Kind, b.Loyalty, b.FedToday, b.Health, b.FellAt)), back.Companions.Select(b => (b.Who, b.Kind, b.Loyalty, b.FedToday, b.Health, b.FellAt)));
        foreach (var p in new[] { pack, back }) p.Advance(); Days(l, pack, 1); back.Advance(); Assert.Equal(pack.Companions.Select(b => b.Loyalty), back.Companions.Select(b => b.Loyalty));
    }
}
