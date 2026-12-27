using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Soulbound.Regions;

namespace Soulbound.Bots;

/// <summary>Runs all the bots of a crowd against a server, until it says goodbye or goes silent.</summary>
public static class BotCrowd
{
    /// <param name="regions">How many region servers there are, on ports one after another.</param>
    /// <param name="patienceSeconds">How long servers may be silent before a bot gives up.</param>
    /// <param name="worldKeepers">One player in this many builds the whole place they are in, so that it can be compared with the server's. 0 is nobody.</param>
    /// <param name="latestTurnMs">The longest a bot had to wait for its turn. Many milliseconds mean the bots, not the server, were too slow.</param>
    public static Bot[] Play(Scenario scenario, int seed, IPEndPoint server, double delay, double jitter, double loss, out double latestTurnMs, int worldKeepers = 0, int regions = 1, double patienceSeconds = 3)
    {
        var bots = Enumerable.Range(0, scenario.Players).Select(p => new Bot(scenario, p, seed, server, delay, jitter, loss, regions, worldKeepers > 0 && p % worldKeepers == 0)).ToArray();
        var arrivals = new ConcurrentQueue<Packet>(); var free = new ConcurrentBag<byte[]>();
        using var stop = new CancellationTokenSource();
        foreach (var bot in bots) _ = bot.Listen(arrivals, free, stop.Token);

        var onTheWay = new PriorityQueue<Packet, long>(); void Send(Packet p) => onTheWay.Enqueue(p, p.Arrives);
        long second = Stopwatch.Frequency, step = second / Scenario.UpdatesPerSecond, start = Stopwatch.GetTimestamp(), late = 0;
        var turns = new int[bots.Length];
        while (true)
        {
            var now = Stopwatch.GetTimestamp();
            for (var i = 0; i < bots.Length; i++)
            {
                var due = start + turns[i] * step + i * step / bots.Length;   // spread over the 50 ms, as players would be
                if (now < due) continue;
                late = Math.Max(late, now - due); turns[i]++;
                bots[i].Turn(now, free, Send);
            }
            while (arrivals.TryDequeue(out var a)) Send(a);
            while (onTheWay.TryPeek(out _, out var at) && at <= now)
            {
                var p = onTheWay.Dequeue();
                if (p.ToServer) p.Bot.Put(p.Link, p.Bytes.AsSpan(0, p.Length)); else p.Bot.Read(p.Link, p.Bytes.AsSpan(0, p.Length), now);
                free.Add(p.Bytes);
            }
            if (bots.All(b => b.Finished || (b.LastHeard > 0 && now - b.LastHeard > patienceSeconds * second)) || (bots.All(b => b.LastHeard == 0) && now - start > 60 * second)) break;
            Thread.Sleep(1);
        }
        stop.Cancel(); latestTurnMs = late * 1000.0 / second;
        return bots;
    }
}
