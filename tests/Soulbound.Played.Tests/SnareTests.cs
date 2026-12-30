using System.Numerics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Traps in the ground, the raiders' snares, and what is thrown at creatures.</summary>
public class SnareTests
{
    private static TrapSpec Spec => Given.Content.Config.Spec.Traps;

    /// <summary>Players in an open field and creatures that wait far away, unless a test calls them.</summary>
    private sealed class Field
    {
        public readonly PlayedRegion Region; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses;
        public Field(int players, Map map, params string[] also)
        {
            Region = new PlayedRegion(Given.Content, map, 1) { Also = also }; Region.Told += (f, e) => Heard.Add((f, e)); _presses = new int[players];
            Who = [.. Enumerable.Range(0, players).Select(i => Region.Join($"P{i}", Region.NewLife("human"), map.Start + new Vector2(i * 3, 0)))];
        }
        public Beast Foe => Region.Beasts[0];
        public void Says(int who, Press what, int other = 0, string thing = "", Vector2 to = default) { var f = Who[who]; f.Stands(Region.Now, new Input(++_presses[who], what, Region.Now, (byte)other, thing, to)); }
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { Region.Step(); foreach (var f in Who) if (!f.Adrift) f.Stands(Region.Now); } }
        public void Walks(int who, Vector2 to) { var f = Who[who]; for (var i = 0; i < 400 && Vector2.Distance(f.At, to) > 0.01f && !f.Fight.Rooted; i++) { Region.Step(); foreach (var g in Who) if (g != f) g.Stands(Region.Now); f.Hear(Region.Now, new Spot(Region.Now, f.At + Flat.Unit(to - f.At) * Math.Min(0.2f, Vector2.Distance(f.At, to)), f.Yaw), f.Moved, []); } }
        public void Lays(int who, string what = "snare") { Says(who, Press.Lay, thing: what, to: Who[who].At + Vector2.UnitY * Snares.Ahead); Pass(Spec.LaySeconds + 0.3); }
        public int Has(int who, string what = "snare") => Who[who].Life.Belongings!.Goods.GetValueOrDefault(what);
        public int Refused(Press p) => Region.RefusedPresses.GetValueOrDefault(p);
        public IEnumerable<Event> Told(int who, EventKind kind) => Heard.Where(h => h.To == Who[who] && h.Heard.Kind == kind).Select(h => h.Heard);
        /// <summary>A creature comes for a player, straight over what lies between them.</summary>
        public void Calls(int who) { Foe.Mind.Provoke(Who[who]); }
    }

    private static Field Boar(int players, params string[] also) => new(players, Given.Boar.On(Given.Map), also);
    private static Field Camp(int players) { var at = Given.Map.Camps[0].Snares[1]; return new(players, Given.Map with { Start = Given.Map.Clear(new(at.X, at.Z - 9), 1) }); }

    [Fact]
    public void ATrapLiesWhereItWasLaidAndEverybodyIsTold()
    {
        var t = Boar(2, "snare"); t.Says(0, Press.Lay, thing: "snare", to: t.Who[0].At + Vector2.UnitY * Snares.Ahead); t.Pass(1); Assert.Empty(t.Region.Snares.All); Assert.Equal(5, t.Has(0));
        t.Pass(Spec.LaySeconds); var laid = Assert.Single(t.Region.Snares.All); Assert.Same(t.Who[0], laid.Owner); Assert.Equal(4, t.Has(0)); Assert.Equal(Snares.Ahead, Vector2.Distance(t.Who[0].At, laid.At.Down()), 0.01f);
        for (var i = 0; i < 2; i++) { var (number, owner, fresh, trap) = Snares.Read(Assert.Single(t.Told(i, EventKind.Trap))); Assert.Equal((laid.Number, 0, true, "snare"), ((byte)number, owner, fresh, trap.Material)); Assert.Equal(laid.At.X, trap.X, 0.001); Assert.Equal(laid.At.Z, trap.Z, 0.001); Assert.Equal(laid.At.Y, trap.Y, 0.001); }
        Assert.False(Snares.Read(Assert.Single(t.Region.Snares.Told())).Fresh);
    }

    [Fact]
    public void WalkingOffTakesTheHandsAway()
    {
        var t = Boar(1, "snare"); t.Says(0, Press.Lay, thing: "snare", to: t.Who[0].At + Vector2.UnitY * Snares.Ahead); t.Pass(1); t.Walks(0, t.Who[0].At + new Vector2(1, 0)); t.Pass(Spec.LaySeconds); Assert.Empty(t.Region.Snares.All); Assert.Equal(5, t.Has(0));
    }

    [Fact]
    public void NobodyLaysOneFarAwayOrWithoutHavingOne()
    {
        var t = Boar(1, "snare"); t.Says(0, Press.Lay, thing: "snare", to: t.Who[0].At + new Vector2(0, 3)); t.Pass(4); t.Says(0, Press.Lay, thing: "spike_trap", to: t.Who[0].At); t.Pass(4); t.Says(0, Press.Lay, thing: "snare", to: new(float.NaN, 0)); t.Pass(4);
        Assert.Equal(3, t.Refused(Press.Lay)); Assert.Empty(t.Region.Snares.All);
    }

    [Fact]
    public void OneTooManyAndTheOldestFallsApart()
    {
        var t = Boar(1, "snare"); for (var i = 0; i <= Spec.AtOnce; i++) { t.Lays(0); t.Walks(0, t.Who[0].At + new Vector2(1.5f, 0)); }
        Assert.Equal(Spec.AtOnce, t.Region.Snares.All.Count); Assert.Equal((float)Sprung.FellApart, Assert.Single(t.Told(0, EventKind.Sprung)).A); Assert.Equal(4 - Spec.AtOnce, t.Has(0));
    }

    [Fact]
    public void OnlyWhoeverLaidItTakesItUp()
    {
        var t = Boar(2, "snare"); t.Lays(0); t.Walks(1, t.Who[0].At + new Vector2(0.8f, 0)); var number = t.Region.Snares.All[0].Number;
        t.Says(1, Press.Lift, number); t.Pass(3); Assert.Equal(1, t.Refused(Press.Lift)); Assert.Single(t.Region.Snares.All);
        t.Says(0, Press.Lift, number); t.Pass(Spec.TakeSeconds + 0.3); Assert.Empty(t.Region.Snares.All); Assert.Equal(5, t.Has(0)); Assert.Equal((float)Sprung.Taken, Assert.Single(t.Told(1, EventKind.Sprung)).A);
    }

    [Fact]
    public void ACreatureThatStepsOnOneIsHeldAndFightsItsOwner()
    {
        var t = Boar(2, "spike_trap"); t.Lays(0, "spike_trap"); var before = t.Foe.Foe.Hp; Assert.Empty(t.Who[0].Fight.Foes);
        t.Walks(1, t.Who[0].At + new Vector2(0, -1.5f)); t.Calls(1); for (var i = 0; i < 200 && t.Region.Snares.All.Count > 0; i++) t.Pass(0.05);
        var sprung = Assert.Single(t.Told(1, EventKind.Sprung)); Assert.Equal(((float)Sprung.Caught, 0f), (sprung.A, sprung.B)); Assert.True(sprung.C > 0); Assert.True(t.Foe.Foe.Hp < before); Assert.Contains(t.Foe.Foe, t.Who[0].Fight.Foes);
        Assert.True(t.Foe.Foe.Ailing?.Has("bind")); var held = t.Foe.At; t.Pass(0.5); Assert.True(Vector2.Distance(held, t.Foe.At) < 0.3f); Assert.Contains(t.Region.Journal.Lines, l => l is { What: What.Hurt, Player: 0 });
    }

    [Fact]
    public void PlayersWalkOverEachOthersTraps()
    {
        var t = Boar(2, "snare"); t.Lays(0); var at = t.Region.Snares.All[0].At.Down(); t.Walks(1, at); t.Pass(1); Assert.False(t.Who[1].Fight.Rooted); t.Walks(0, at); t.Pass(1); Assert.False(t.Who[0].Fight.Rooted); Assert.Single(t.Region.Snares.All);
    }

    [Fact]
    public void WhoeverLeavesTakesTheirTrapsAlong()
    {
        var t = Boar(2, "snare"); t.Lays(0); t.Who[0].LetGo(); t.Pass(9); Assert.True(t.Who[0].Here); t.Pass(1.2); Assert.False(t.Who[0].Here); Assert.Empty(t.Region.Snares.All); Assert.Equal(5, t.Has(0)); Assert.Single(t.Told(1, EventKind.Sprung));
    }

    [Fact]
    public void TheRaidersKeepTheirSnaresAndComeForWhomTheyCatch()
    {
        var t = Camp(2); Assert.Equal(3, t.Region.Snares.All.Count); Assert.All(t.Region.Snares.All, s => Assert.Null(s.Owner)); var snare = t.Region.Snares.All[1]; Assert.Equal(-1, Snares.Read(t.Region.Snares.Told().First()).Owner);
        t.Walks(0, snare.At.Down()); Assert.True(t.Who[0].Fight.Rooted); Assert.Equal(0, t.Region.RefusedSteps); Assert.Equal(2, t.Region.Snares.All.Count); Assert.Contains(t.Region.Beasts, b => b.Kind == Kind.Raider && b.Angry);
        var sprung = Assert.Single(t.Told(1, EventKind.Sprung)); Assert.Equal(((float)Sprung.CaughtPlayer, 0f), (sprung.A, sprung.B));
        // The player's own game ran on for a moment before it heard of that. More than the moment is refused.
        var f = t.Who[0]; t.Region.Step(); f.Hear(t.Region.Now, new Spot(t.Region.Now, f.At + new Vector2(0, 0.4f), 0), f.Moved, []); t.Region.Step(); Assert.Equal(0, t.Region.RefusedSteps); f.Hear(t.Region.Now, new Spot(t.Region.Now, f.At + new Vector2(0, 2), 0), f.Moved, []); t.Region.Step(); Assert.Equal(1, t.Region.RefusedSteps);
    }

    [Fact]
    public void OfTwoWhoTakeTheSameSnareAtTheSameMomentOnlyOneHasIt()
    {
        var t = Camp(2); foreach (var b in t.Region.Beasts) t.Region.Hurts(t.Who[0], b, 1e6); var snare = t.Region.Snares.All[1]; var at = snare.At.Down(); t.Walks(0, at + new Vector2(1.2f, 0)); t.Walks(1, at - new Vector2(1.2f, 0)); t.Pass(8); Assert.Equal((0, 0), (t.Has(0), t.Has(1)));
        t.Says(0, Press.Lift, snare.Number); t.Says(1, Press.Lift, snare.Number); t.Pass(Spec.LaySeconds + 1); Assert.Equal(1, t.Has(0) + t.Has(1)); Assert.DoesNotContain(snare, t.Region.Snares.All); Assert.Equal((float)Sprung.Taken, Assert.Single(t.Told(0, EventKind.Sprung)).A);
    }

    [Fact]
    public void ASnareIsBackWithARaider()
    {
        var t = Camp(1); var snare = t.Region.Snares.All[1]; t.Walks(0, snare.At.Down()); Assert.Equal(2, t.Region.Snares.All.Count); var raider = t.Region.Beasts.First(b => b.Kind == Kind.Raider); t.Region.Hurts(t.Who[0], raider, 1e6);
        t.Who[0].Life.Hp = 0; t.Pass(1); Assert.Equal(2, t.Region.Snares.All.Count); t.Who[0].LetGo(); for (var i = 0; i < 4000 && !raider.Foe.Alive; i++) t.Pass(1); Assert.True(raider.Foe.Alive); t.Pass(0.2); Assert.Equal(3, t.Region.Snares.All.Count);
    }

    [Fact]
    public void SmokeHidesEverybody()
    {
        var t = Boar(2, "smoke_bomb"); t.Calls(1); for (var i = 0; i < 200 && Vector2.Distance(t.Foe.At, t.Who[0].At) > 3.5f; i++) t.Pass(0.05); Assert.True(t.Foe.Angry);
        t.Says(0, Press.Take, thing: "smoke_bomb"); t.Pass(0.1); Assert.Equal(4, t.Has(0, "smoke_bomb")); Assert.All(t.Who, f => Assert.True(f.Fight.Blinded(t.Foe.Foe))); var from = t.Region.Now; t.Pass(0.6); var blows = t.Region.Journal.Lines.Count(l => l.What == What.Blow);
        t.Pass(3); Assert.Equal(blows, t.Region.Journal.Lines.Count(l => l.What == What.Blow)); Assert.True(t.Foe.NextAttack >= from + 3.8); t.Pass(8); Assert.All(t.Who, f => Assert.False(f.Fight.Blinded(t.Foe.Foe)));
    }

    [Fact]
    public void PollenPutsTheNearestToSleep()
    {
        var t = Boar(1, "sleep_pollen"); t.Says(0, Press.Take, thing: "sleep_pollen"); t.Pass(0.2); Assert.Equal(5, t.Has(0, "sleep_pollen")); Assert.Equal(1, t.Refused(Press.Take));   // nobody is near enough
        t.Calls(0); for (var i = 0; i < 200 && Vector2.Distance(t.Foe.At, t.Who[0].At) > 4; i++) t.Pass(0.05); t.Says(0, Press.Take, thing: "sleep_pollen"); t.Pass(0.1); Assert.Equal(4, t.Has(0, "sleep_pollen")); Assert.True(t.Foe.Foe.Ailing?.Has("sleep"));
    }
}
