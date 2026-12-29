using System.Numerics;

namespace Soulbound.World.Tests;

/// <summary>How a spell or an arrow flies.</summary>
public class FlightTests
{
    [Fact]
    public void ItBendsTowardItsMarkButNeverTurnsBack()
    {
        var f = new Flight(new(0, 1, 0), new(0, 0, 1), 30); for (var i = 0; i < 30; i++) f.Turn(new(3, 1, 10), 1 / 60f); Assert.True(f.Way.X > 0.2f); Assert.Equal(1, f.Way.Length(), 3);
        var back = new Flight(new(0, 1, 0), new(0, 0, 1), 30); back.Turn(new(0, 1, -10), 1); Assert.Equal(new Vector3(0, 0, 1), back.Way);
    }

    [Fact]
    public void ItMeetsABodyOnItsWayAndFliesOverALowOne()
    {
        Vector3 from = new(0, 1.2f, 0), to = new(0, 1.2f, 2); Assert.Equal(0.5f, Flight.Meets(from, to, new(0.3f, 0, 1), 0.5f, 0.9f, 0.9f)); Assert.Null(Flight.Meets(from, to, new(1.5f, 0, 1), 0.5f, 0.9f, 0.9f)); Assert.Null(Flight.Meets(from, to, new(0, 0, 1), 0.5f, 0.3f, 0.3f)); Assert.Null(Flight.Meets(from, to, new(0, 0, 9), 0.5f, 0.9f, 0.9f));
    }

    [Fact]
    public void ItEndsWhereItsMetersEnd() { var f = new Flight(default, new(0, 0, 1), 1); Assert.Equal(0.5f, f.Meters(30, 1 / 60f), 4); Assert.Equal(1, f.Meters(300, 1), 4); }
}
