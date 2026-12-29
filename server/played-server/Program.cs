using System.Globalization;
using Soulbound.Played;
using Soulbound.Server;

// The played region of the two-player test, for this machine only.
// dotnet run -c Release --project server/played-server -- --port 7777 --seed 1
// "--weaken 20" leaves the first player 1 health at 20 s, to see a fall.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args); var seconds = double.Parse(opts.GetValueOrDefault("seconds", "0")); var region = new PlayedRegion(PlayedRegion.Rules(Machine.DataDir()), Map.Load(), ulong.Parse(opts.GetValueOrDefault("seed", "1")));
using var server = new UdpServer(region, int.Parse(opts.GetValueOrDefault("port", "7777"))); var stop = false; Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
Console.WriteLine($"The Sunfields for two, on 127.0.0.1:{server.Port}. Nobody outside this machine can join. Ctrl+C ends it, and nothing is saved.");
var known = 0; var adrift = 0; var weaken = double.Parse(opts.GetValueOrDefault("weaken", "0"));
var t = server.Run(() => !stop && (seconds <= 0 || region.Now < seconds), () =>
{
    if (weaken > 0 && region.Now >= weaken && region.Fighters is [{ Fight.InFight: true } first, ..]) { first.Life.Hp = 1; weaken = 0; }
    if (region.Fighters.Count > known) Console.WriteLine($"{region.Now:0.0} s: {region.Fighters[known++].Name} joined");
    var now = region.Fighters.Count(f => f.Adrift); if (now != adrift) Console.WriteLine($"{region.Now:0.0} s: {(now > adrift ? "somebody lost the connection" : "somebody is back")}"); adrift = now;
});
string Mark(bool good) => good ? "pass" : "**miss**";
var report = $"""
    # Two players in the Sunfields: the server on a real network

    {region.Now:0} s with {region.Fighters.Count} players on 127.0.0.1, {region.Beasts.Count} creatures, {region.Journal.Lines.Count(l => l.What == What.Left)} kills. The first 5 s aren't counted.

    | Row 5: does the server keep up? | Result | Limit | |
    |---|---|---|---|
    | 99% of updates | within {t.P99:0.00} ms (median {t.Median:0.00}) | 25 ms | {Mark(t.P99 <= 25)} |
    | The slowest of {t.Updates} updates | {t.Worst:0.0} ms | 100 ms | {Mark(t.Worst <= 100)} |
    | Sent to each player | {t.KilobytesEach:0.0} kB a second | 60 kB | {Mark(t.KilobytesEach <= 60)} |

    99% of updates began within {t.P99Late:0.0} ms of their time, the latest {t.WorstLate:0.0} ms.

    """;
Console.WriteLine(report); if (opts.GetValueOrDefault("out") is { } file) File.WriteAllText(file + ".md", report);
return t.P99 <= 25 && t.Worst <= 100 && t.KilobytesEach <= 60 ? 0 : 1;
