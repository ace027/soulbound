using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The wild groups of a whole world on a server.</summary>
public class WildsTests
{
    private static readonly SeedLand Seed = new(Given.Content, 7);
    private static readonly Map World = Given.Whole.In(Seed);
    private static readonly WorldLife Life = new(Given.Content, Seed.Earth);

    private sealed class Test
    {
        public PlayedRegion Region { get; } = new(Given.Content, World, 1);
        public Fighter Who { get; }
        public WorldGroup Group { get; }
        public Test(Func<WorldGroup, bool> which, float away = 80) { Group = Life.Groups.First(g => !Seed.Earth.IsDeep(g.Z) && which(g)); Who = Join("Ada", away); Run(1); }
        public Vector2 Middle => Seed.Here(Group.X, Group.Z);
        public Fighter Join(string name, float away) => Region.Join(name, Region.NewLife("human"), Middle + new Vector2(away, 0));
        public void Run(double seconds) { for (var i = 0; i < seconds / PlayedRegion.Seconds; i++) { Region.Step(); foreach (var f in Region.Fighters) f.Stands(Region.Now); } }
        public List<Beast> Here => [.. Region.Wilds!.Of(Group.Number)];
        public void Goes(Fighter f, float away) { f.Led(Middle + new Vector2(away, 0), 0); Run(1); }
        public void Beats(Beast b) { b.Foe.Hp = 0; Region.Wounded(b, Who, 5); }
        public double Own => WorldLife.ReturnsAfterMinutes(Given.Content, Group.Creature) * 60;
        public void Waits(double seconds) { Region.Age += seconds; Run(1); }
    }

    private static bool Three(WorldGroup g) => g.Count == 3 && Given.Content.Creatures[g.Creature] is { Tier: "lesser", Provoked: false };

    [Fact]
    public void AGroupStandsThereWhileSomebodyIsNear()
    {
        var t = new Test(Three); Assert.Equal(3, t.Here.Count); Assert.All(t.Here, b => { Assert.Equal(t.Group.Level, b.Foe.Level); Assert.InRange(Vector2.Distance(b.At, t.Middle), 0, 40); });
        Assert.Contains(t.Group.Number, t.Region.Wilds!.Awake); var many = t.Region.Beasts.Count;
        // Whoever walks through the world meets others, in the places the first ones had.
        t.Goes(t.Who, 260); Assert.Empty(t.Here); for (var i = 0; i < 12; i++) { t.Goes(t.Who, 80); t.Run(4); Assert.Equal(3, t.Here.Count); t.Goes(t.Who, 260); t.Run(4); }
        Assert.InRange(t.Region.Beasts.Count, many, many + 40); Assert.Equal(t.Region.Beasts.Count, t.Region.Beasts.Select(b => b.Number).Distinct().Count()); Assert.All(t.Region.Beasts, b => Assert.Same(b, t.Region.Beasts[b.Number]));
    }

    [Fact]
    public void ABeatenOneIsMissedUntilNobodyIsNear()
    {
        var t = new Test(Three); t.Beats(t.Here[0]); t.Run(1); Assert.Equal(2, t.Region.Wilds!.Left(t.Group.Number)); t.Run(6); Assert.Equal(2, t.Here.Count);
        t.Waits(t.Own + 5); Assert.Equal(3, t.Here.Count);   // from 80 m nobody sees them come
        t.Goes(t.Who, 45); t.Beats(t.Here[0]); t.Run(6); t.Waits(t.Own + 5); Assert.Equal(2, t.Here.Count);
        t.Waits(2 * t.Own); Assert.Equal(3, t.Here.Count);   // somebody waits there for three times as long
        t.Beats(t.Here[0]); t.Run(6); t.Goes(t.Who, 20); foreach (var b in t.Here) t.Beats(b); t.Run(6); t.Waits(4 * t.Own); Assert.Empty(t.Here); t.Goes(t.Who, 90); Assert.Equal(3, t.Here.Count);
    }

    [Fact]
    public void AWorldThatStopsKeepsWhoIsMissing()
    {
        var t = new Test(Three); t.Beats(t.Here[0]); t.Run(0.2); var kept = Worlds.Write(t.Region, DateTime.UnixEpoch);
        var again = new Test(Three); Worlds.Read(again.Region, kept, DateTime.UnixEpoch.AddMinutes(1)); again.Region.Age = t.Region.Age + t.Region.Now + 60; again.Goes(again.Who, 300); again.Goes(again.Who, 80); Assert.Equal(2, again.Here.Count);
        // One that was let go stays away for days.
        var gone = again.Here[0]; gone.Mind.SendOff(); again.Run(20); Assert.Single(again.Here); again.Waits(again.Own + 60); Assert.Single(again.Here); again.Waits(Given.Content.Config.Spec.Sparing.StaysAwayDays * again.Region.DayMinutes * 60); Assert.Equal(3, again.Here.Count);
    }

    [Fact]
    public void ACampLaysItsSnaresAgainAndNobodyGetsRichOnThem()
    {
        var t = new Test(g => Life.Snares.Count(s => s.Group == g.Number) >= 2); var mine = Life.Snares.Where(s => s.Group == t.Group.Number).Select(s => Seed.Here(s.X, s.Z)).ToList(); int Lie() => t.Region.Snares.All.Count(l => mine.Exists(m => Vector2.Distance(m, l.At.Down()) < 0.1f)); var before = t.Region.Snares.All.Count;
        Assert.Equal(mine.Count, Lie()); var one = t.Region.Snares.All.First(l => Vector2.Distance(mine[0], l.At.Down()) < 0.1f); t.Who.Fight.TrapTaken += (_, _) => { }; t.Region.Snares.Took(t.Who, one.Trap); Assert.Equal(mine.Count - 1, Lie());
        // Far off the camp sleeps with its snares, and one that is gone is still gone when somebody comes again.
        t.Goes(t.Who, 260); Assert.Equal(0, Lie()); t.Goes(t.Who, 80); Assert.Equal(mine.Count - 1, Lie());
        // A world that stops knows it too. It is back once a day has passed and the raiders have come back.
        var kept = Worlds.Write(t.Region, DateTime.UnixEpoch); var again = new PlayedRegion(Given.Content, World, 1) { Age = t.Region.Age + t.Region.Now }; Worlds.Read(again, kept, DateTime.UnixEpoch); again.Join("Ada", again.NewLife("human"), t.Middle + new Vector2(80, 0)); for (var i = 0; i < 30; i++) again.Step(); Assert.Equal(before - 1, again.Snares.All.Count);
        t.Beats(t.Here[0]); t.Run(6); t.Goes(t.Who, 260); t.Waits(Math.Max(t.Own, t.Region.DayMinutes * 60) + 5); t.Run(1); var day = t.Region.DayMinutes * 60; for (var i = 0; i < day / PlayedRegion.Seconds; i++) t.Region.Step(); t.Goes(t.Who, 80); t.Run(1); Assert.Equal(mine.Count, Lie());
        // The sixth of a day falls apart in the hands.
        var most = Given.Content.Config.Spec.Traps.TheirsADay; for (var i = 0; i < most; i++) { var some = t.Region.Snares.All.First(l => l.Owner is null); Assert.False(t.Region.Snares.Worn(t.Who, some.Trap)); t.Region.Snares.Took(t.Who, some.Trap); }
        Assert.True(t.Region.Snares.All.FirstOrDefault(l => l.Owner is null) is not { } last || t.Region.Snares.Worn(t.Who, last.Trap));
    }

    /// <summary>What a game is told of the wild ones: who they are and how strong, before it sees them.</summary>
    [Fact]
    public void AGameHearsWhoStandsThere()
    {
        var t = new Test(g => g.Level > 3 && g.Count > 1, 30); var link = new Link(Given.Content, World, 1, "Ada", "human"); var said = new List<Event>(); var eyes = new Eyes(t.Region, t.Who); var sight = eyes.Look(said.Add);
        Assert.All(t.Here, b => { Assert.Contains(sight.Beasts, v => v.Number == b.Number); var (_, kind, why) = Eyes.Guest(said.First(e => e.Kind == EventKind.Comes && e.Who == b.Number)); Assert.Equal(t.Group.Creature, kind); Assert.Equal(t.Group.Level, why.Level); });
    }

    /// <summary>Thirty-two players all over the world. An update may take 25 ms, and most of a world sleeps.</summary>
    [Fact]
    public void ManyPlayersFarApartAreNoTrouble()
    {
        var region = new PlayedRegion(Given.Content, World, 1); var groups = Life.Groups.Where(g => !Seed.Earth.IsDeep(g.Z)).ToList(); for (var i = 0; i < 32; i++) region.Join($"P{i}", region.NewLife("human"), Seed.Here(groups[i * 37].X, groups[i * 37].Z) + new Vector2(70, 0));
        for (var i = 0; i < 100; i++) { region.Step(); foreach (var f in region.Fighters) f.Stands(region.Now); }
        var clock = System.Diagnostics.Stopwatch.StartNew(); for (var i = 0; i < 100; i++) { region.Step(); foreach (var f in region.Fighters) f.Stands(region.Now); } var each = clock.Elapsed.TotalMilliseconds / 100;
        Assert.InRange(region.Beasts.Count, 120, 1500); Assert.True(each < 25, $"{each:0.0} ms with {region.Beasts.Count} creatures");
        Console.WriteLine($"32 players, {region.Beasts.Count} creatures: {each:0.00} ms for each update");
    }
}
