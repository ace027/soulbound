using System.Diagnostics;
using System.Runtime.InteropServices;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;

namespace Soulbound.RegionServer;

/// <summary>Runs one region in real time: takes in what players sent, updates the region 20 times a second, saves, and answers.</summary>
public sealed class Server(Region region, Connections net, INearby nearby, IKeeper keeper, StepTimes times, Measurements measured)
{
    /// <summary>The world stands still while saving is further behind than this. With everyone saved every five seconds, a crash can then undo at most about nine seconds of play. The plan allows ten.</summary>
    private static readonly TimeSpan MostBehind = TimeSpan.FromSeconds(4);

    private sealed class Seat
    {
        public Outbox Outbox { get; } = new();
        public uint Sequence; public float MoveX, MoveZ; public int LastAction, UpdateSeen = -1, ActedIn = -1; public long AskedAt;
        /// <summary>When a player who has just come over a border left the other region, until they are sent their first update here.</summary>
        public long LeftAt;
        /// <summary>See <see cref="Player.MaySkip"/>.</summary>
        public bool MaySkip;
        /// <summary>The place whose changes the player hears about, or -1. They got it as it was when they came in.</summary>
        public int Place = -1;
    }

    private readonly Seat[] _seats = Enumerable.Range(0, region.Players.Count).Select(_ => new Seat()).ToArray();
    private readonly List<Input> _inputs = [];
    private readonly List<(long AskedAt, MessageKind Kind)> _firstSent = [];
    private readonly HashSet<int> _holding = [];   // players with messages that wait for something to be saved
    private readonly Dictionary<int, (int Changes, PlacePart[] Parts)> _places = [];   // each place as it was last sent to someone
    private long _savedThrough, _between, _news;   // _news: how many updates there had been after the last one with something to save
    private int _sendings;
    private long _nearbyTicks;
    private readonly byte[] _packet = new byte[Packets.MostBytes];

    /// <param name="recovered">Players an earlier server of this region saved. They come in with the first update.</param>
    public void Run(int warmupUpdates, int updates, IReadOnlyList<Arrival>? recovered = null)
    {
        var start = Stopwatch.GetTimestamp(); var length = Stopwatch.Frequency / Scenario.UpdatesPerSecond;
        for (var u = 0; u < warmupUpdates + updates; u++)
        {
            if (u == warmupUpdates) measured.Begin(region.Totals);
            if (keeper.Behind > MostBehind)
            {
                var stopped = Stopwatch.GetTimestamp();
                while (keeper.Behind > MostBehind) Thread.Sleep(5);
                stopped = Stopwatch.GetTimestamp() - stopped; start += stopped; measured.Paused(stopped);
            }
            var due = start + u * length;
            for (long wait; (wait = due - Stopwatch.GetTimestamp()) > 0;) { keeper.WaitForMore(TimeSpan.FromSeconds((double)wait / Stopwatch.Frequency)); ShowSaved(); }
            var began = Stopwatch.GetTimestamp();
            times.Clear();
            One(began, u == 0 ? recovered : null);
            if (u >= warmupUpdates) measured.Update(began - due, Stopwatch.GetTimestamp() - began + _between, times);
            _between = 0;
            measured.Look(keeper.NotesBytes);
        }
        measured.End(region.Totals);
        keeper.Finish(region);
        // The world stands still, but everyone still gets what they were owed.
        for (var turn = 0; turn < Scenario.UpdatesPerSecond && (turn == 0 || _seats.Any(s => s.Outbox.Waiting > 0)); turn++)
        {
            Thread.Sleep(1000 / Scenario.UpdatesPerSecond);
            foreach (var r in net.Take()) if (r.ActionId == 0) _seats[r.Player].Outbox.Received(r.MessagesReceived);
            SendAll(nearbyToo: false);
        }
        Span<byte> bye = [(byte)PacketKind.Bye];
        for (var again = 0; again < 5; again++) { for (var p = 0; p < _seats.Length; p++) net.Send(p, bye); Thread.Sleep(20); }
    }

    /// <summary>Between two updates: gains and world changes are shown as soon as they are saved, because waiting for the next update could take another 50 ms. The time counts towards the next update.</summary>
    private void ShowSaved()
    {
        if (keeper.SavedThrough == _savedThrough || _holding.Count == 0) return;
        var t = Stopwatch.GetTimestamp(); _savedThrough = keeper.SavedThrough;
        foreach (var id in _holding) if (_seats[id].Outbox.Saved(_savedThrough)) Answer(region.Players[id], nearbyToo: false);
        _holding.RemoveWhere(id => _seats[id].Outbox.Held == 0);
        _between += Stopwatch.GetTimestamp() - t;
    }

    private void One(long t, IReadOnlyList<Arrival>? recovered)
    {
        var firstAsked = long.MaxValue; _inputs.Clear();
        var arrivals = recovered is null ? keeper.Arrivals() : [.. recovered, .. keeper.Arrivals()];
        foreach (var r in net.Take())
        {
            var seat = _seats[r.Player];
            if (r.ActionId == 0)
            {
                seat.Outbox.Received(r.MessagesReceived);
                if (r.UpdateSeen > seat.UpdateSeen && r.UpdateSeen < region.Updates) nearby.Received(r.Player, seat.UpdateSeen = r.UpdateSeen);
                if (r.Sequence <= seat.Sequence || !region.Players[r.Player].Present) continue;   // overtaken on the way, or meant for the region they left
                seat.Sequence = r.Sequence;
                if (r.MoveX == seat.MoveX && r.MoveZ == seat.MoveZ) continue;
                seat.MoveX = r.MoveX; seat.MoveZ = r.MoveZ; _inputs.Add(Input.Walk(r.Player, r.MoveX, r.MoveZ));
            }
            else if (region.Players[r.Player].Present && (r.ActionId == seat.LastAction + 1 || (seat.MaySkip && r.ActionId > seat.LastAction)))   // players repeat actions until the server confirms them, so each must count once
            {
                if (r.ActionId != seat.LastAction + 1) measured.Skipped++;
                seat.LastAction = r.ActionId; seat.MaySkip = false; seat.AskedAt = r.At; seat.ActedIn = region.Updates; firstAsked = Math.Min(firstAsked, r.At);
                _inputs.Add(new Input(r.Player, r.Action, r.ActionId, r.ChangesWorld, r.X, r.Z));
            }
        }
        t = times.Add(Step.Receive, t);

        region.Update(CollectionsMarshal.AsSpan(_inputs), arrivals);
        foreach (var a in arrivals)
        {
            var (seat, p) = (_seats[a.Player], region.Players[a.Player]);
            seat.MoveX = p.MoveX; seat.MoveZ = p.MoveZ; seat.LastAction = p.LastAction; seat.MaySkip = p.MaySkip;
            if (recovered is null) seat.LeftAt = keeper.LeftAt(a.Player);
        }

        t = Stopwatch.GetTimestamp();
        keeper.Keep(region, region.Gains); if (IKeeper.HasNews(region)) _news = region.Updates;
        t = times.Add(Step.Saving, t);

        foreach (var r in region.Results) _seats[r.Player].Outbox.Add(new Message(MessageKind.Result, r.ActionId, r.Hits, (float)r.Damage, 0, 0, null), _seats[r.Player].AskedAt, 0);
        // A death comes from someone else's action, or from a squad or creature, and planned gains from nobody's. They are timed from the first action of this update, which is never too kind.
        foreach (var g in region.Gains) _seats[g.Player].Outbox.Add(new Message(MessageKind.Gain, 0, 0, 0, g.Kind, g.Value, g.What), g.Kind == GainKind.Death || _seats[g.Player].ActedIn != region.Updates - 1 ? Math.Min(firstAsked, t) : _seats[g.Player].AskedAt, _news);
        foreach (var g in region.Gains) _holding.Add(g.Player);
        TellOfPlaces(Math.Min(firstAsked, t));
        measured.Gained(region.Gains);
        var tell = Stopwatch.GetTimestamp();
        nearby.Begin(region);
        _nearbyTicks = Stopwatch.GetTimestamp() - tell;
        SendAll(nearbyToo: true);
        times.Add(Step.Sending, t); times.Take(Step.Sending, _nearbyTicks); times.Take(Step.Nearby, -_nearbyTicks);
    }

    /// <summary>
    /// Whoever comes into a place, on foot, over a border or after a crash, gets it as it is now. After that they hear of every change to it.
    /// Both wait until they are saved. They are timed from the first action of this update, like deaths.
    /// </summary>
    private void TellOfPlaces(long askedAt)
    {
        foreach (var p in region.Players)
        {
            var seat = _seats[p.Id]; var before = seat.Place;
            seat.Place = p.Present ? region.Ground.PlaceAt(p.X, p.Z) : -1;
            if (seat.Place < 0) continue;
            if (seat.Place != before) foreach (var part in PlaceNow(seat.Place)) seat.Outbox.Add(Message.Of(part), 0, _news);
            else foreach (var c in region.Ground.Changed) if (c.Place == seat.Place) seat.Outbox.Add(Message.Of(c), askedAt, _news);
            if (seat.Outbox.Held > 0) _holding.Add(p.Id);
        }
    }

    /// <summary>Players who come in one after another, or all at once after a crash, get the same bytes as long as nothing changed.</summary>
    private PlacePart[] PlaceNow(int place)
    {
        var changes = region.Ground.ChangesOf(place); long made = 0;
        if (!_places.TryGetValue(place, out var known) || known.Changes != changes)
        {
            var began = Stopwatch.GetTimestamp(); _places[place] = known = (changes, PlacePart.Cut(region.Ground.StateOf(place))); made = Stopwatch.GetTimestamp() - began;
        }
        measured.PlaceSent(known.Parts.Sum(p => p.Bytes.Length), made);
        return known.Parts;
    }

    /// <summary>Everyone here gets their update. Whoever left is only sent the messages they don't have yet.</summary>
    private void SendAll(bool nearbyToo)
    {
        _sendings++;
        foreach (var p in region.Players)
        {
            var outbox = _seats[p.Id].Outbox; outbox.Saved(keeper.SavedThrough);
            if (p.Present || outbox.Waiting > 0) Answer(p, nearbyToo && p.Present);
        }
    }

    private void Answer(Player p, bool nearbyToo)
    {
        var seat = _seats[p.Id]; var more = true; var moreNearby = nearbyToo;
        for (var part = 0; more || moreNearby; part++)
        {
            var w = new PacketWriter(_packet); _firstSent.Clear();
            w.Put((byte)(p.Present ? PacketKind.State : PacketKind.Left)); w.Put(net.KeyOf(p.Id)); w.Put(p.Crossings); w.Put(region.Updates - 1); w.Put((byte)Math.Min(part, 255)); w.Put(seat.LastAction);
            w.Put(p.X); w.Put(p.Z); w.Put((float)p.Hp); w.Put((float)p.Will);
            var at = w.Length; w.Skip(1);
            more = seat.Outbox.Write(ref w, _sendings, out var count, _firstSent); w.PutAt(at, count);
            if (!more && moreNearby)
            {
                var tell = Stopwatch.GetTimestamp();
                w.Skip(nearby.Write(p, part, w.Rest, out moreNearby));
                _nearbyTicks += Stopwatch.GetTimestamp() - tell;
            }
            if (!net.Send(p.Id, _packet.AsSpan(0, w.Length))) return;   // the messages are sent again
            measured.Sent(p.Id, w.Length + Packets.HeaderBytes);
            var now = Stopwatch.GetTimestamp();
            foreach (var (asked, kind) in _firstSent) measured.Answered(now - asked, kind);
            if (seat.LeftAt != 0 && p.Present) { measured.Crossed(now - seat.LeftAt); seat.LeftAt = 0; }
        }
    }
}
