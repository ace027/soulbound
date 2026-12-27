using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Text.Json;
using Soulbound.RegionServer;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Nearby;
using Soulbound.Regions.Saving;
using Soulbound.Rules;
using Soulbound.Server;

// One region server (server load test plan, step 2). server/run-test.py starts it together with its bots.
// usage: Soulbound.RegionServer [--crowd normal|battle|dusk] [--players n] [--seed 1] [--skills 1000] [--port 47000] [--warmup 60] [--seconds 300]
//                               [--ground field|settlements] [--squads hold|march] [--nearby none] [--saving none] [--log actions.bin] [--out result.json]
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args);
string Option(string name, string otherwise) => opts.GetValueOrDefault(name, otherwise);
var scenario = Scenario.Make(Option("crowd", "normal"), int.Parse(Option("players", "0")), Option("squads", "hold") == "march");
int seed = int.Parse(Option("seed", "1")), warmup = int.Parse(Option("warmup", "60")), seconds = int.Parse(Option("seconds", "300")), port = int.Parse(Option("port", "47000"));
var logPath = Option("log", Path.Combine(Path.GetTempPath(), $"soulbound-actions-{port}.bin"));

var content = SkillCopies.Fill(ContentSet.Load(Machine.DataDir()), int.Parse(Option("skills", "1000")));
IGround Ground() => Grounds.Make(Option("ground", "field"), scenario, seed);
var times = new StepTimes(); var measured = new Measurements(seconds * Scenario.UpdatesPerSecond, scenario.Players);
using var log = new ActionLog(logPath);
var region = new Region(content, scenario, seed, Ground(), log, times);
using var keeper = Keepers.Make(Option("saving", "none"));
using (var net = new Connections(port, scenario.Players))
{
    Console.WriteLine($"{scenario.Name}, seed {seed}: waiting for {scenario.Players} players on port {port}");
    var waited = Stopwatch.StartNew();
    while (net.Joined < scenario.Players)
    {
        if (waited.Elapsed.TotalSeconds > 60) { Console.Error.WriteLine($"only {net.Joined} players came"); return 1; }
        Thread.Sleep(20);
    }
    new Server(region, net, Nearbys.Make(Option("nearby", "none")), keeper, times, measured).Run(warmup * Scenario.UpdatesPerSecond, seconds * Scenario.UpdatesPerSecond);
}

// The run is over; now check it.
log.Dispose();
var fingerprint = region.Fingerprint();
var replayed = LogCheck.Replay(content, scenario, seed, Ground(), log.Read(), region.Updates).Fingerprint();
var wrong = LogCheck.Recount(new Region(content, scenario, seed, Ground()), region, log.Read());
if (!opts.ContainsKey("log")) File.Delete(logPath);
var report = new
{
    crowd = scenario.Name, players = scenario.Players, squads = scenario.Squads, creatures = scenario.Creatures, seed, skills = content.Skills.Count, warmupSeconds = warmup,
    parts = new { ground = Option("ground", "field"), nearby = Option("nearby", "none"), saving = Option("saving", "none") },
    processor = Machine.Processor(), cores = Environment.ProcessorCount, serverGc = GCSettings.IsServerGC, gen0Size = Environment.GetEnvironmentVariable("DOTNET_GCgen0size"),
    planned = new { scenario.PlayerHitsPerSecond, scenario.SquadHitsPerSecond, scenario.CreatureHitsPerSecond, scenario.WorldChangesPerSecond },
    squadsMarch = scenario.SquadsMarch, ground = region.Ground.Report(),
    measured = measured.Report(),
    correct = new { fingerprint, replayMatches = fingerprint == replayed, recountDifferences = wrong.Count, firstDifferences = wrong.Take(5) },
};
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
if (opts.TryGetValue("out", out var file)) File.WriteAllText(file, json + "\n"); else Console.WriteLine(json);
return fingerprint == replayed && wrong.Count == 0 ? 0 : 2;
