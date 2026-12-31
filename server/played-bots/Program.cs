using System.Diagnostics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Server;
using Soulbound.Rules;

// dotnet run -c Release --project server/played-bots -- trials --seeds 1-20 --times 5 --out reports/two-players
var mode = args.FirstOrDefault() ?? "trials"; var opts = Machine.Options(args.Skip(1)); var seeds = Machine.Numbers(opts.GetValueOrDefault("seeds", "1-20"));
var content = ContentSet.Load(Machine.DataDir()); var map = Map.Load().Above; var watch = Stopwatch.StartNew();
switch (mode)
{
    case "trials":
        var (report, passed) = Trials.Report(content, map, seeds, int.Parse(opts.GetValueOrDefault("times", "5"))); Console.WriteLine(report); Console.WriteLine($"{watch.Elapsed.TotalSeconds:0} s");
        if (opts.GetValueOrDefault("out") is { } file) File.WriteAllText(file + ".md", "# Two players in the Sunfields: fights over a made-up network\n\n" + report);
        return passed ? 0 : 1;
    case "spots":
        // dotnet run -c Release --project server/played-bots -- spots --seeds 1-20 --kinds dire_boar,knight
        Console.WriteLine(Spots.Report(content, map, seeds, opts.GetValueOrDefault("kinds", "dire_boar,knight").Split(','))); return 0;
    case "play":
        // dotnet run -c Release --project server/played-bots -- play --server 127.0.0.1:7777 --seconds 60 --players 2
        var to = System.Net.IPEndPoint.Parse(opts.GetValueOrDefault("server", "127.0.0.1:7777")); var until = double.Parse(opts.GetValueOrDefault("seconds", "60"));
        var hands = Enumerable.Range(0, int.Parse(opts.GetValueOrDefault("players", "2"))).Select(i => new Thread(() =>
        {
            var link = new Link(content, map, (ulong)Random.Shared.NextInt64(1, long.MaxValue), $"Bot {i + 1}", opts.GetValueOrDefault("race", "goblin")); using var line = new UdpLine(link, to); var body = new Body(link, map); var bot = new Bot((ulong)(seeds[0] * 10 + i)) { Drinks = true }; var next = UdpLine.Here; double hurt = 0, xp = 0; int kills = 0, falls = 0;
            while (watch.Elapsed.TotalSeconds < until)
            {
                line.Hear(); var dt = link.Pass(UdpLine.Here);
                while (link.Happened.TryDequeue(out var e)) switch (e.Kind) { case EventKind.Moved: body.Place(new(e.A, e.B)); break; case EventKind.Hit: hurt += e.A; break; case EventKind.Blow: var (came, ago) = e.Blow(link.Time); link.Fight!.ShowBlow(came, ago); if (e.Who < link.Beasts.Count) body.Take(came.Outcome, link.Beasts[e.Who].At); break; case EventKind.Paid: kills += e.Who; xp += e.A; if (link.Me is { Health: <= 0 }) falls++; break; }
                if (link.Ready && dt > 0) body.Step((float)dt, bot.Think(link, body));
                line.Talk(); next += 1 / 60.0; var wait = next - UdpLine.Here; if (wait > 0) Thread.Sleep((int)(wait * 1000)); else next = UdpLine.Here;
            }
            line.Send(link.Bye()); Console.WriteLine($"Bot {i + 1}: ready {link.Ready}, {hurt:0} damage, {kills} kills, {xp:0} experience, fell {falls}, {link.BadPackets} bad packets");
        })).ToList();
        hands.ForEach(h => h.Start()); hands.ForEach(h => h.Join()); return 0;
    case "gifts":
        // dotnet run -c Release --project server/played-bots -- gifts --seeds 1-20 --hunts 6 --out reports/gifts-in-fights
        // --blows 3 makes every creature strike three times as hard, because an average player is never in danger from the creatures of the Sunfields.
        if (opts.GetValueOrDefault("blows") is { } harder) foreach (var tier in content.Config.Assumed.Combat.CreatureTiers.Values) tier.Power *= double.Parse(harder, System.Globalization.CultureInfo.InvariantCulture);
        var gifts = GiftFights.Report(content, map, [.. seeds.Select(s => (ulong)s)], int.Parse(opts.GetValueOrDefault("hunts", "6")), opts.ContainsKey("good"), opts.GetValueOrDefault("only")?.Split(','), out var rates); Console.WriteLine(gifts); Console.WriteLine($"{watch.Elapsed.TotalSeconds:0} s");
        if (opts.GetValueOrDefault("out") is { } to2) { File.WriteAllText(to2 + ".md", "# Birthrights in fights, from birth and awake\n\n" + gifts); File.WriteAllText(to2 + ".json", rates); }
        return 0;
    case "voices":
        // dotnet run -c Release --project server/played-bots -- voices --seeds 1-20 --times 10 --players 4
        Console.WriteLine(Voices.Report(content, map, seeds, int.Parse(opts.GetValueOrDefault("times", "10")), int.Parse(opts.GetValueOrDefault("players", "4")))); return 0;
    default: Console.Error.WriteLine("trials, spots, play, gifts or voices"); return 2;
}
