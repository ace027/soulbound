using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Leylines and boats in a whole world on a server.</summary>
public class JourneyTests
{
    private static ContentSet C => Given.Content;
    private static readonly SeedLand Seed = new(C, 7);
    private static readonly Map World = Given.Whole.In(Seed);

    private sealed class Test
    {
        public readonly PlayedRegion Region = new(C, World, 1); public readonly Fighter Who; public readonly List<Event> Heard = []; private int _pressed;
        public Test(Vector2 at) { Region.Told += (_, e) => Heard.Add(e); Who = Region.Join("Ada", Region.NewLife("human"), at); Who.Life.Belongings!.Coin = 50; Run(0.3); }
        public void Run(double seconds, Func<bool>? until = null) { for (var i = 0; i < seconds / PlayedRegion.Seconds && until?.Invoke() != true; i++) { Region.Step(); foreach (var f in Region.Fighters) f.Stands(Region.Now); } }
        public void Asks(string what) { Region.Passages.Do(Who, new Input(++_pressed, Press.Travel, Region.Now, Skill: what)); }
        public List<Event> News(WayNews what) => [.. Heard.Where(e => e.Kind == EventKind.Way && e.Who == (int)what)];
        public void Goes(Vector3 at) { Who.Led(new(at.X, at.Z), 0, height: at.Y); Run(0.2); }
    }

    private static Township Town => World.Towns.First(t => t.Haven);
    private static BoatWay Ferry => Seed.Earth.Boats.First(b => !b.Lair);
    private static Vector3 Jetty(BoatLanding at) => Moorings.On(at, at.Length - 2, Seed);

    [Fact]
    public void WhoeverHasSeenAShrineCanFollowTheLeylinesThere()
    {
        var t = new Test(default); t.Asks(Passages.Ley + Town.Id); Assert.Equal((int)LeyUse.Unknown, (int)t.News(WayNews.Stays).Single().A); Assert.Empty(t.News(WayNews.Visited));
        t.Who.Led(Town.Outside.At, 0); t.Run(0.2); Assert.Equal(Town.Id, t.News(WayNews.Visited).Single().Text); t.Who.Led(new(0, 3.3f), 0); t.Run(0.2); t.Asks(Passages.Ley + Town.Id); var follows = t.News(WayNews.Follows).Single(); Assert.Equal((Town.Id, (float)C.Config.Spec.Leylines.Seconds), (follows.Text, follows.A));
        var motes = t.Who.Life.Motes; t.Run(follows.A - 0.3); Assert.InRange(t.Who.At.Length(), 0, 4); t.Run(0.6); Assert.InRange(Vector2.Distance(t.Who.At, Town.Outside.At), 0, 0.1f); Assert.InRange(motes - t.Who.Life.Motes, 1, 1000); Assert.Contains(t.Heard, e => e.Kind == EventKind.Moved && e.Text == Passages.ByLeyline);
        // One step, and nothing is lost.
        t.Asks(Passages.Ley + LiveCombat.Wayshrine); t.Run(1); motes = t.Who.Life.Motes; t.Who.Led(Town.Outside.At + new Vector2(1.5f, 0), 0); t.Run(0.2); Assert.Single(t.News(WayNews.Broken)); t.Run(follows.A); Assert.InRange(Vector2.Distance(t.Who.At, Town.Outside.At), 1, 2); Assert.True(t.Who.Life.Motes >= motes);
    }

    [Fact]
    public void OathsAreSwornAtEveryWayshrineAndNowhereElse()
    {
        var t = new Test(new Vector2(0, 40)); var n = 0; bool Swears(string oath) { t.Who.Stands(t.Region.Now, new Input(++n, Press.Swear, t.Region.Now, Input.Nobody, oath)); t.Run(0.2); return t.Who.Life.Vows.Kept.Any(o => o.Id == oath); }
        Assert.False(Swears("gentle_path")); t.Who.Led(Town.Outside.At, 0); t.Run(0.2); Assert.True(Swears("gentle_path")); t.Who.Led(new(0, 3.3f), 0); t.Run(0.2); Assert.True(Swears("open_hand"));
    }

    [Fact]
    public void ABoatTakesACoinAndAMinute()
    {
        var t = new Test(default); t.Asks(Passages.Boat); Assert.Single(t.News(WayNews.Waits)); t.Goes(Jetty(Ferry.A)); Assert.InRange(MathF.Abs(t.Who.Height - Jetty(Ferry.A).Y), 0, 0.2f);
        t.Asks(Passages.Boat); var on = t.News(WayNews.Boards).Single(); Assert.Equal((Ferry.Id, 0f), (on.Text, on.A)); Assert.Equal(50 - C.Config.Spec.Boats.Coin, t.Who.Life.Belongings!.Coin); Assert.True(t.Who.Sails);
        var last = t.Who.At; var fastest = 0f; var seconds = C.Config.Spec.Boats.Seconds; for (var i = 0; i < seconds / PlayedRegion.Seconds - 2; i++) { t.Run(0.05); if (i > 1 && MathF.Abs(i * 0.05f - (float)seconds / 2) > 0.2f) fastest = MathF.Max(fastest, Vector2.Distance(last, t.Who.At)); last = t.Who.At; Assert.True(t.Who.Sails); Assert.False(((IRival)t.Who).Here); }
        Assert.InRange(fastest / 0.05f, 3, Voyage.Fastest + 4); t.Run(0.3); Assert.False(t.Who.Sails); var to = Moorings.On(Ferry.B, Ferry.B.Length - Voyage.Ashore, Seed); Assert.InRange(Vector3.Distance(t.Who.Feet, to), 0, 0.3f); Assert.Contains(t.Heard, e => e.Kind == EventKind.Moved && e.Text == Passages.Ashore);
    }

    [Fact]
    public void WhoeverStopsOnTheWaterWakesAtTheJettyTheyPaidFor()
    {
        var t = new Test(default); t.Goes(Jetty(Ferry.B)); t.Asks(Passages.Boat); t.Run(20); Assert.Equal(1f, t.News(WayNews.Boards).Single().A); var stay = Stay.Read(t.Region.Stays(t.Who, DateTime.UnixEpoch)); var to = Moorings.On(Ferry.A, Ferry.A.Length - Voyage.Ashore, Seed); Assert.InRange(Vector3.Distance(new(stay.X, stay.Height, stay.Z), to), 0, 0.3f);
        // A game that has just started again finds the body there too.
        t.Who.Hold(anew: true); Assert.False(t.Who.Sails); Assert.InRange(Vector3.Distance(t.Who.Feet, to), 0, 0.3f);
    }
}
