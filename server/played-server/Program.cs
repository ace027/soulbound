using System.Globalization;
using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.Server;

// The played region of the two-player test, for this machine only.
// dotnet run -c Release --project server/played-server -- --port 7777 --seed 1
// "--gate 7700" opens a gate on that port, so that players have to sign in, see server/accounts/README.md. Its accounts are gone at the end, unless "--database" says where to keep them. With "--database" alone, a gate that runs by itself lets them in, and "--gate-at 7700" tells it who stands where, for the chat.
// "--also gust_step,ember_bolt,bow,blink" gives every new life these skills, first weapon or birthright as well, to try them.
// "--weaken 20" leaves the first player 1 health at 20 s, to see a fall.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args); var seconds = double.Parse(opts.GetValueOrDefault("seconds", "0")); var region = new PlayedRegion(ContentSet.Load(Machine.DataDir()), Map.Load(), ulong.Parse(opts.GetValueOrDefault("seed", "1"))) { Also = opts.GetValueOrDefault("also", "").Split(',', StringSplitOptions.RemoveEmptyEntries) };
try { region.NewLife("human"); } catch (ArgumentException e) { Console.Error.WriteLine($"--also: {e.Message}"); return 2; }   // else nobody could join, and nothing would say why
// What the program does for the first time has to be compiled, which can hold everybody up for a twentieth of a second. So it plays a few made-up fights before anybody can join.
var clock = System.Diagnostics.Stopwatch.StartNew();
foreach (var spells in new[] { ["ember_bolt"], ["tide_bolt"], region.Also.ToArray() }) { var table = new Table(region.Content, region.Map, Network.Usual, 1, spells); for (var i = 0; i < 2; i++) table.Sit($"Warm {i}", "human", (ulong)i, true); table.Run(30); table.Settle(); }
Console.WriteLine($"Warmed up in {clock.Elapsed.TotalSeconds:0.0} s.");
var data = Machine.DataDir(); var signIn = opts.ContainsKey("gate") || opts.ContainsKey("database");
IKept? accounts = !signIn ? null : opts.GetValueOrDefault("database") is { } where ? await PostgresAccounts.Open(where) : new PassingAccounts();
using var server = new UdpServer(region, int.Parse(opts.GetValueOrDefault("port", "7777")), accounts is null ? null : accounts.Look); var stop = false; Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
Console.WriteLine($"The Sunfields for two, on 127.0.0.1:{server.Port}. Nobody outside this machine can join. Ctrl+C ends it, and {(accounts is PostgresAccounts ? "only accounts are saved" : "nothing is saved")}.");
Action<(Guid, float, float)[]>? stand = null; var state = opts.GetValueOrDefault("state") ?? GateLine.Folder;
if (accounts is not null && opts.GetValueOrDefault("gate") is { } door)
{
    foreach (var missing in Lists.Missing(data)) Console.WriteLine($"data/{missing} is missing, so only the built-in rules apply.");
    var gate = new Gate(accounts, Lists.Names(data), Lists.Passwords(data), Lists.Filter(data), Certificate.In(state), $"127.0.0.1:{server.Port}", int.Parse(door), told: Console.WriteLine); Console.WriteLine($"Players sign in on 127.0.0.1:{gate.Port}.");
    stand = places => gate.Chat.Stand("sunfields", places);
}
else if (accounts is not null && opts.GetValueOrDefault("gate-at") is { } at) stand = new RegionLine("127.0.0.1", int.Parse(at), Certificate.In(state), Certificate.Pass(state), "sunfields").Stand;
var known = 0; var adrift = 0; var weaken = double.Parse(opts.GetValueOrDefault("weaken", "0"));
var t = server.Run(() => !stop && (seconds <= 0 || region.Now < seconds), () =>
{
    if (stand is not null && region.Steps % 20 == 0) stand(server.Host.Places());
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
    The slowest: {string.Join("; ", t.Slow.Select(s => $"{s.Ms:0.0} ms at {s.At:0.0} s, {s.Compiling:0.0} of them compiling{(s.Told.Length > 0 ? $" ({s.Told})" : "")}"))}.
    Bodies put back: {(region.RefusedSteps == 0 ? "none" : string.Join(", ", region.RefusedWhy.Select(w => $"{w.Value} {w.Key}")))}.

    """;
Console.WriteLine(report); if (opts.GetValueOrDefault("out") is { } file) File.WriteAllText(file + ".md", report);
return t.P99 <= 25 && t.Worst <= 100 && t.KilobytesEach <= 60 ? 0 : 1;
