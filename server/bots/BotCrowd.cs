using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Soulbound.Regions;

namespace Soulbound.Bots;

/// <summary>Runs all the bots of a crowd against a server, until it says goodbye or goes silent.</summary>
public static class BotCrowd
{
    /// <param name="latestTurnMs">The longest a bot had to wait for its turn. Many milliseconds mean the bots, not the server, were too slow.</param>
    public static Bot[] Play(Scenario scenario, int seed, IPEndPoint server, double delay, double jitter, double loss, out double latestTurnMs, bool keepWorldChanges = false)
    {
        var bots = Enumerable.Range(0, scenario.Players).Select(p => new Bot(scenario, p, seed, server, delay, jitter, loss) { KeptChanges = keepWorldChanges ? [] : null }).ToArray();
        var arrivals = new ConcurrentQueue<(Bot, byte[], int, long)>(); var free = new ConcurrentBag<byte[]>();
        using var stop = new CancellationTokenSource();
        foreach (var bot in bots) _ = bot.Listen(arrivals, free, stop.Token);

        var onTheWay = new PriorityQueue<(Bot Bot, byte[] Packet, int Length, bool ToServer), long>();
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
                if (!free.TryTake(out var buffer)) buffer = new byte[Bot.BufferBytes];
                var (length, arrives) = bots[i].Next(buffer, now);
                if (arrives is { } at) onTheWay.Enqueue((bots[i], buffer, length, true), at); else free.Add(buffer);
            }
            while (arrivals.TryDequeue(out var a)) onTheWay.Enqueue((a.Item1, a.Item2, a.Item3, false), a.Item4);
            while (onTheWay.TryPeek(out _, out var at) && at <= now)
            {
                var p = onTheWay.Dequeue();
                if (p.ToServer) p.Bot.Put(p.Packet.AsSpan(0, p.Length)); else p.Bot.Read(p.Packet.AsSpan(0, p.Length), now);
                free.Add(p.Packet);
            }
            if (bots.All(b => b.Finished || (b.Playing && now - b.LastHeard > 3 * second)) || (bots.All(b => !b.Playing) && now - start > 60 * second)) break;
            Thread.Sleep(1);
        }
        stop.Cancel(); latestTurnMs = late * 1000.0 / second;
        return bots;
    }
}
