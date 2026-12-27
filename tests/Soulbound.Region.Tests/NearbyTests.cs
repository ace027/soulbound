using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;

namespace Soulbound.Region.Tests;

public class NearbyTests
{
    private const int Room = 1100;

    private static List<byte[]> Pieces(INearby nearby, Player to, int room = Room)
    {
        var pieces = new List<byte[]>(); var packet = new byte[room]; var more = true;
        for (var part = 0; more; part++) { var n = nearby.Write(to, part, packet, out more); pieces.Add(packet[..n]); }
        return pieces;
    }

    private static void Give(NearbyView view, int update, IEnumerable<byte[]> pieces) { foreach (var piece in pieces) Assert.Null(view.Read(update, piece)); }

    /// <summary>What the player should see, worked out the slow way.</summary>
    private static void AssertRight(Regions.Region region, Player me, NearbyView view)
    {
        bool Near(Fighter f) => f.Present && (f.X - me.X) * (f.X - me.X) + (f.Z - me.Z) * (f.Z - me.Z) <= NearbyChanges.Range * NearbyChanges.Range;
        Assert.Equal(region.Updates - 1, view.Newest);
        Assert.Equal(region.Everyone.Where(f => f != me && Near(f)).Select(f => f.Id), view.Ids);
        foreach (var (id, l) in view.Ids.Zip(view.Fighters))
        {
            var f = region.Everyone[id];
            Assert.InRange(MathF.Abs(Looks.Metres(l.X) - f.X), 0, 0.02f); Assert.InRange(MathF.Abs(Looks.Metres(l.Z) - f.Z), 0, 0.02f);
            Assert.Equal(f.Side, l.Kind >> 2); Assert.True(l.Health > 0);
            switch (f)
            {
                case Player p: Assert.Equal(p.Life.LifeLevel, l.Level); Assert.Equal(p.Life.Stage, l.Stage); Assert.Equal(Looks.Player, l.Kind & 3); break;
                case Squad s: Assert.Equal(Looks.Squad, l.Kind & 3); Assert.InRange(l.Health / 255.0 - s.Hp / s.MaxHp, 0, 1 / 254.0); Assert.InRange(l.Will / 255.0 - s.Morale, 0, 1 / 254.0); break;
                case Creature c: Assert.Equal(Looks.Creature, l.Kind & 3); Assert.InRange(l.Health / 255.0 - c.Hp / c.Foe.MaxHp, 0, 1 / 254.0); break;
            }
        }
        var hits = region.Hits.Where(h => Near(region.Everyone[h.To])).Select(h => new SeenHit(Near(region.Everyone[h.From]) ? (ushort)h.From : SeenHit.FromAfar, (ushort)h.To, (int)Math.Round(h.Damage), h.Fell));
        Assert.Equal(hits, view.Hits);
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("battle")]
    [InlineData("dusk")]
    public void PlayersSeeExactlyWhatIsNearThem(string crowd)
    {
        var region = new Regions.Region(Content.Set, Scenario.Make(crowd), 4); var nearby = new NearbyChanges();
        var views = region.Players.Select(_ => new NearbyView()).ToArray(); var rng = new Random(4); var late = new Queue<(int Player, int Update)>();
        OfflineRun.Play(region, 4, 150, after: () =>
        {
            while (late.TryPeek(out var l) && l.Update <= region.Updates - 4) { late.Dequeue(); nearby.Received(l.Player, l.Update); }   // the server hears about it three updates later
            nearby.Begin(region);
            foreach (var p in region.Players)
            {
                var pieces = Pieces(nearby, p);
                if (rng.Next(10) == 0) continue;   // lost
                Give(views[p.Id], region.Updates - 1, pieces); late.Enqueue((p.Id, region.Updates - 1));
                if (p.Id % 20 == 0) AssertRight(region, p, views[p.Id]);
            }
        });
        Assert.All(views, v => Assert.True(v.Pictures > 100 && v.LongestStep > 1));
        Assert.True(views.Sum(v => v.HitsSeen) > 0);
    }

    [Fact]
    public void OnlyChangesAreSentOnceThePlayerHasAPicture()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("battle"), 1); var nearby = new NearbyChanges(); var me = region.Players[0]; var view = new NearbyView();
        int Next() { region.Update([]); nearby.Begin(region); var pieces = Pieces(nearby, me); Give(view, region.Updates - 1, pieces); AssertRight(region, me, view); return pieces.Sum(p => p.Length); }
        var all = Next();
        Assert.InRange(Next(), all * 0.9, all * 1.5);   // nobody told the server that it arrived
        nearby.Received(0, view.Newest);
        Assert.InRange(Next(), 1, all * 0.7);
        for (var i = 0; i < NearbyChanges.Kept + 5; i++) Next();   // the last known picture is now too old, so everything comes again
        Assert.InRange(Next(), all * 0.9, all * 1.5);
    }

    [Fact]
    public void PeopleComeIntoViewAndLeaveIt()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1); var nearby = new NearbyChanges(); var (me, other) = (region.Players[0], region.Players[^1]); var view = new NearbyView();
        void Next() { region.Update([]); nearby.Begin(region); Give(view, region.Updates - 1, Pieces(nearby, me)); nearby.Received(0, view.Newest); AssertRight(region, me, view); }
        Next(); Assert.DoesNotContain(other.Id, view.Ids);
        float x = other.X, z = other.Z; (other.X, other.Z) = (me.X + 100, me.Z);
        Next(); Assert.Contains(other.Id, view.Ids);
        (other.X, other.Z) = (me.X + 50, me.Z - 50);   // farther than a small step can say
        Next(); Assert.Contains(other.Id, view.Ids);
        (other.X, other.Z) = (x, z);
        Next(); Assert.DoesNotContain(other.Id, view.Ids);
    }

    [Fact]
    public void PlayersArriveLeaveAndComeBack()
    {
        var before = new Regions.Region(Content.Set, Scenario.Make("battle"), 2); before.Update([]); var records = new PlayerRecord();
        var region = new Regions.Region(Content.Set, WorldMap.Region(0) with { Fights = before.Scenario.Fights }, 2, empty: true); var nearby = new NearbyChanges(); var views = region.Players.Select(_ => new NearbyView()).ToArray();
        int Next(params int[] arriving)
        {
            region.Update([], arriving.Select(id => new Arrival(id, records.Write(before.Players[id], region.Updates))).ToList()); nearby.Begin(region); var bytes = 0;
            foreach (var p in region.Players.Where(p => p.Present))
            {
                var pieces = Pieces(nearby, p); bytes += pieces.Sum(b => b.Length);
                Give(views[p.Id], region.Updates - 1, pieces); nearby.Received(p.Id, region.Updates - 1); AssertRight(region, p, views[p.Id]);
            }
            return bytes;
        }
        Next(); Next(3); Assert.DoesNotContain(views[3].Ids, id => id < region.Players.Count);   // nobody else is here
        var everyone = Enumerable.Range(0, 80).Where(id => id != 3).ToArray(); Next(everyone);   // those in the battle
        Assert.Equal(everyone, views[3].Ids.Where(id => id < region.Players.Count));
        // Their places here held someone else's life until they came, so the race must be theirs.
        var races = views[3].Ids.Zip(views[3].Fighters).Where(f => f.First < region.Players.Count).GroupBy(f => before.Players[f.First].Life.Race.Id, f => f.Second.What).ToList();
        Assert.True(races.Count > 2); Assert.All(races, r => Assert.Single(r.Distinct())); Assert.Equal(races.Count, races.Select(r => r.First()).Distinct().Count());

        foreach (var away in new[] { 5, NearbyChanges.Kept + 5 })   // back while the server still has their last picture, and after that
        {
            region.Players[4].X = Scenario.Size / 2; Next(); Assert.False(region.Players[4].Present); Assert.DoesNotContain(4, views[3].Ids);
            var last = views[4].Newest; for (var i = 1; i < away; i++) Next();
            Next(4); Assert.Contains(4, views[3].Ids); Assert.Equal(last + away + 1, views[4].Newest);
        }
    }

    [Fact]
    public void PiecesCanComeInAnyOrderAndTwice()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("dusk"), 1); region.Update([]);
        var nearby = new NearbyChanges(); nearby.Begin(region); var pieces = Pieces(nearby, region.Players[3], 200); var view = new NearbyView();
        Assert.True(pieces.Count > 5);
        pieces.Reverse(); foreach (var piece in pieces.SkipLast(1)) { Assert.Null(view.Read(0, piece)); Assert.Null(view.Read(0, piece)); }
        Assert.Equal(-1, view.Newest);   // one is still missing
        Assert.Null(view.Read(0, pieces[^1]));
        AssertRight(region, region.Players[3], view);
        Assert.Equal(1, view.Pictures);
    }

    [Fact]
    public void APacketWithoutRoomWaitsForTheNextOne()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1); region.Update([]);
        var nearby = new NearbyChanges(); nearby.Begin(region); var view = new NearbyView();
        Assert.Equal(0, nearby.Write(region.Players[0], 0, new byte[2], out var more)); Assert.True(more);
        Give(view, 0, Pieces(nearby, region.Players[0]));
        AssertRight(region, region.Players[0], view);
    }

    [Fact]
    public void AWrongPictureIsNoticed()
    {
        var region = new Regions.Region(Content.Set, Scenario.Make("battle"), 1); region.Update([]);
        var nearby = new NearbyChanges(); nearby.Begin(region); var whole = Pieces(nearby, region.Players[0], 60_000).Single();
        var view = new NearbyView(); Assert.Null(view.Read(0, whole));
        var hitsAt = whole.Length - 4 - 6 * view.Hits.Count - 2;   // the check covers everything before the hits
        var noticed = 0;
        for (var i = 5; i < hitsAt; i++)
        {
            var bad = (byte[])whole.Clone(); bad[i] ^= 1; var got = new NearbyView();
            if (got.Read(0, bad) is not null) noticed++;
            else { Assert.Equal(view.Ids, got.Ids); Assert.Equal(view.Fighters, got.Fighters); }   // a flag that means nothing for someone new
        }
        Assert.True(noticed > 0.9 * (hitsAt - 5));
        for (var length = 2; length < whole.Length; length += 50) Assert.NotNull(new NearbyView().Read(0, whole.AsSpan(0, length)));
    }
}
