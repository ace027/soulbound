using System.Diagnostics;
using System.Runtime.InteropServices;
using Soulbound.Regions;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;

namespace Soulbound.RegionServer;

/// <summary>Runs one region in real time: takes in what players sent, updates the region 20 times a second, saves, and answers.</summary>
public sealed class Server(Region region, Connections net, INearby nearby, IKeeper keeper, StepTimes times, Measurements measured)
{
    private sealed class Seat
    {
        public Outbox Outbox { get; } = new();
        public uint Sequence; public float MoveX, MoveZ; public int LastAction, UpdateSeen = -1; public long AskedAt;
    }

    private readonly Seat[] _seats = Enumerable.Range(0, region.Players.Count).Select(_ => new Seat()).ToArray();
    private readonly List<Input> _inputs = [];
    private readonly List<long> _firstSent = [];
    private long _nearbyTicks;
    private readonly byte[] _packet = new byte[Packets.MostBytes];

    public void Run(int warmupUpdates, int updates)
    {
        var start = Stopwatch.GetTimestamp(); var length = Stopwatch.Frequency / Scenario.UpdatesPerSecond;
        for (var u = 0; u < warmupUpdates + updates; u++)
        {
            if (u == warmupUpdates) measured.Begin(region.Totals);
            var due = start + u * length;
            for (long wait; (wait = due - Stopwatch.GetTimestamp()) > 0;) Thread.Sleep(TimeSpan.FromSeconds((double)wait / Stopwatch.Frequency));
            var began = Stopwatch.GetTimestamp();
            times.Clear();
            One(began);
            if (u >= warmupUpdates) measured.Update(began - due, Stopwatch.GetTimestamp() - began, times);
        }
        measured.End(region.Totals);
        Span<byte> bye = [(byte)PacketKind.Bye];
        for (var again = 0; again < 5; again++) { for (var p = 0; p < _seats.Length; p++) net.Send(p, bye); Thread.Sleep(20); }
    }

    private void One(long t)
    {
        var firstAsked = long.MaxValue; _inputs.Clear();
        foreach (var r in net.Take())
        {
            var seat = _seats[r.Player];
            if (r.ActionId == 0)
            {
                seat.Outbox.Received(r.MessagesReceived);
                if (r.UpdateSeen > seat.UpdateSeen && r.UpdateSeen < region.Updates) nearby.Received(r.Player, seat.UpdateSeen = r.UpdateSeen);
                if (r.Sequence <= seat.Sequence) continue;   // overtaken on the way
                seat.Sequence = r.Sequence;
                if (r.MoveX == seat.MoveX && r.MoveZ == seat.MoveZ) continue;
                seat.MoveX = r.MoveX; seat.MoveZ = r.MoveZ; _inputs.Add(Input.Walk(r.Player, r.MoveX, r.MoveZ));
            }
            else if (r.ActionId == seat.LastAction + 1)   // players repeat actions until the server confirms them, so each must count once
            {
                seat.LastAction = r.ActionId; seat.AskedAt = r.At; firstAsked = Math.Min(firstAsked, r.At);
                _inputs.Add(new Input(r.Player, r.Action, r.ActionId, r.ChangesWorld, r.X, r.Z));
            }
        }
        t = times.Add(Step.Receive, t);

        region.Update(CollectionsMarshal.AsSpan(_inputs));

        t = Stopwatch.GetTimestamp();
        keeper.Keep(region, region.Gains);
        t = times.Add(Step.Saving, t);

        foreach (var r in region.Results) _seats[r.Player].Outbox.Add(new Message(MessageKind.Result, r.ActionId, r.Hits, (float)r.Damage, 0, 0, null), _seats[r.Player].AskedAt, 0);
        // A death comes from someone else's action, or from a squad or creature. It is timed from the first action of this update, which is never too kind.
        foreach (var g in region.Gains) _seats[g.Player].Outbox.Add(new Message(MessageKind.Gain, 0, 0, 0, g.Kind, g.Value, g.What), g.Kind == GainKind.Death ? Math.Min(firstAsked, t) : _seats[g.Player].AskedAt, g.Number);
        TellOfWorldChanges();
        measured.Gained(region.Gains);
        var tell = Stopwatch.GetTimestamp();
        nearby.Begin(region);
        _nearbyTicks = Stopwatch.GetTimestamp() - tell;
        foreach (var p in region.Players) Answer(p);
        times.Add(Step.Sending, t); times.Take(Step.Sending, _nearbyTicks); times.Take(Step.Nearby, -_nearbyTicks);
    }

    /// <summary>
    /// Everyone in a place hears of every change to it. These aren't timed: the player who acted gets the result, which is, in the same packets.
    /// Someone who arrives later would need the place as it is now first; here nobody does.
    /// </summary>
    private void TellOfWorldChanges()
    {
        if (region.Ground.Changed.Count == 0) return;
        foreach (var p in region.Players)
        {
            var place = region.Ground.PlaceAt(p.X, p.Z);
            if (place < 0) continue;
            foreach (var c in region.Ground.Changed) if (c.Place == place) _seats[p.Id].Outbox.Add(Message.Of(c), 0, 0);
        }
    }

    private void Answer(Player p)
    {
        var seat = _seats[p.Id]; var more = true; var moreNearby = true;
        seat.Outbox.Saved(keeper.SavedThrough);
        for (var part = 0; more || moreNearby; part++)
        {
            var w = new PacketWriter(_packet); _firstSent.Clear();
            w.Put((byte)PacketKind.State); w.Put(region.Updates - 1); w.Put((byte)Math.Min(part, 255)); w.Put(seat.LastAction);
            w.Put(p.X); w.Put(p.Z); w.Put((float)p.Hp); w.Put((float)p.Will);
            var at = w.Length; w.Skip(1);
            more = seat.Outbox.Write(ref w, region.Updates, out var count, _firstSent); w.PutAt(at, count);
            if (!more && moreNearby)
            {
                var tell = Stopwatch.GetTimestamp();
                w.Skip(nearby.Write(p, part, w.Rest, out moreNearby));
                _nearbyTicks += Stopwatch.GetTimestamp() - tell;
            }
            net.Send(p.Id, _packet.AsSpan(0, w.Length));
            measured.Sent(p.Id, w.Length + Packets.HeaderBytes);
            var now = Stopwatch.GetTimestamp();
            foreach (var asked in _firstSent) measured.Answered(now - asked);
        }
    }
}
