using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Where the named people are, as the server knows it.</summary>
public class RoundsTests
{
    private static readonly PlayedRegion Region = new(Given.Content, Given.Map with { Creatures = [], Camps = [] }, 1);

    private static PlayedRegion At(double hour) { var r = new PlayedRegion(Given.Content, Given.Map with { Creatures = [], Camps = [] }, 1) { Age = WorldClock.AgeAt(Given.Content.Config.Assumed.LiveWorld, hour) }; Assert.Equal(hour, r.Hour, 6); return r; }

    [Fact]
    public void TheMapKnowsEverybodyAndTheirTurns() => Assert.Equal(Given.Content.People.People.Select(p => p.Id), Given.Map.People.Select(p => p.Id));

    [Fact]
    public void BySunlightEverybodyIsAtWorkAndAtNightOnlyWhoeverStandsWatchIsOutside()
    {
        var noon = At(12); var night = At(1); var g = Given.Map;
        foreach (var p in g.People)
        {
            var def = Given.Content.People.ById[p.Id]; Assert.True(noon.Folk.Where(def) is { } at && Vector2.Distance(at.Down(), new(p.Day.X, p.Day.Y)) < 0.01f, $"{p.Id} at noon");
            Assert.Equal(def.Night == "home", night.Folk.Where(def) is null);
        }
    }

    [Fact]
    public void NobodyJumpsAndNobodyIsInsideOfSomething()
    {
        var day = Given.Content.Config.Assumed.LiveWorld.DayMinutes * 60; const double step = 0.5;
        foreach (var p in Given.Map.People)
        {
            var def = Given.Content.People.ById[p.Id]; Vector2? before = null; var rounds = new World.Rounds(new(new(p.Day.X, p.Day.Y), p.Day.Z), new(new(p.Evening.X, p.Evening.Y), p.Evening.Z), new(new(p.Night.X, p.Night.Y), p.Night.Z), [.. p.Ways.Select(w => new World.Route(w))], 0, day / WorldClock.Hours, def.Night == "home");
            for (var t = 0.0; t < day; t += step)
            {
                var (at, _, _, indoors) = rounds.At(t / day * WorldClock.Hours); if (before is { } b) Assert.True(Vector2.Distance(at, b) < World.Rounds.Stride * step + 0.02, $"{p.Id} jumps {Vector2.Distance(at, b):0.00} m at {t / day * 24:0.0}"); before = at;
                if (!indoors) Assert.True(Vector2.Distance(Given.Map.Around(at, 0.2f), at) < 0.05, $"{p.Id} is in something at {at}");
            }
        }
    }

    [Fact]
    public void SomebodyIsSpokenToWhereTheHourHasThem()
    {
        var smith = Given.Content.People.ById["bertram_oake"]; var r = At(12); var spot = r.Folk.Where(smith)!.Value.Down(); var f = r.Join("Ada", r.NewLife("human"), spot + new Vector2(0, 1.5f)); r.Step();
        Assert.True(r.Folk.Do(f, new(SayKind.Chat, smith.Id)).Done); var priest = Given.Content.People.ById["aldous_finch"]; Assert.False(r.Folk.Do(f, new(SayKind.Chat, priest.Id)).Done);
        var later = At(1); var other = later.Join("Ben", later.NewLife("human"), spot + new Vector2(0, 1.5f)); later.Step(); Assert.False(later.Folk.Do(other, new(SayKind.Chat, smith.Id)).Done);   // asleep, behind a door
    }
}
