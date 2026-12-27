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
// usage: Soulbound.RegionServer [--crowd normal|battle|dusk] [--players n] [--seed 1] [--skills 1000] [--port 27000] [--warmup 60] [--seconds 300]
//                               [--ground field|settlements] [--squads hold|march] [--nearby none] [--saving none|postgres --database "<Npgsql connection>"] [--log actions.bin] [--out result.json]
//                               [--gains earned|simulator10] [--start fresh|near-evolution]   simulator10: 10 times the simulator's rate of permanent gains; copied skills can't be earned then
//                               [--crowd world --region 0-8]                                  one of nine servers whose players cross borders; its port is --port plus its region
//                               [--recovered players.json]                                    writes what was loaded when the server takes over from an earlier one
//                               [--together yes]                                              for several servers at once: prints "ready" and waits for a line before it starts, and "played" and waits for another before it checks its log
//        Soulbound.RegionServer --show-saved players.json --database "<Npgsql connection>"    writes every saved player and stops
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args);
string Option(string name, string otherwise) => opts.GetValueOrDefault(name, otherwise);
int seed = int.Parse(Option("seed", "1")), warmup = int.Parse(Option("warmup", "60")), seconds = int.Parse(Option("seconds", "300")), number = int.Parse(Option("region", "0")), port = int.Parse(Option("port", "27000")) + number;
opts.TryGetValue("database", out var database);
var logPath = Option("log", Path.Combine(Path.GetTempPath(), $"soulbound-actions-{port}.bin"));

bool Choice(string name, string no, string yes) => Option(name, no) is var chosen && chosen == yes || (chosen == no ? false : throw new ArgumentException($"--{name} is {no} or {yes}, not {chosen}"));
bool planned = Choice("gains", "earned", "simulator10"), nearEvolution = Choice("start", "fresh", "near-evolution"), together = Choice("together", "no", "yes");
var content = SkillCopies.Fill(ContentSet.Load(Machine.DataDir()), int.Parse(Option("skills", "1000")), earnable: !planned);
if (opts.TryGetValue("show-saved", out var show)) { using var saved = new Database(database!); SavedPlayers.Write(content, saved.Load(null), show); return 0; }

var crowd = Option("crowd", "normal"); const int QuietEnd = 3 * Scenario.UpdatesPerSecond;
var scenario = (crowd == WorldMap.Name ? WorldMap.Region(number, (warmup + seconds) * Scenario.UpdatesPerSecond - QuietEnd) : Scenario.Make(crowd, int.Parse(Option("players", "0")), Option("squads", "hold") == "march"))
    with { PlannedGains = planned ? GainRates.Simulator.Times(10) : null, NearEvolution = nearEvolution };
IGround Ground() => Grounds.Make(Option("ground", "field"), scenario, seed);
var times = new StepTimes(); var measured = new Measurements(seconds * Scenario.UpdatesPerSecond, scenario.Players);
using var log = new ActionLog(logPath);
using var keeper = Keepers.Make(Option("saving", "none"), database, number);
var recovered = keeper.Recover();
var region = new Region(content, scenario, seed, Ground(), log, times, empty: recovered is not null);
if (recovered is null) keeper.Begin(region);
else if (opts.TryGetValue("recovered", out var recoveredFile)) SavedPlayers.Write(content, keeper.Recovered, recoveredFile);
using (var net = new Connections(port, scenario.Players))
{
    Console.WriteLine($"{scenario.Name}, seed {seed}: waiting for {scenario.Players} players on port {port}");
    var waited = Stopwatch.StartNew();
    while (net.Joined < scenario.Players)
    {
        if (waited.Elapsed.TotalSeconds > 60) { Console.Error.WriteLine($"only {net.Joined} players came"); return 1; }
        Thread.Sleep(20);
    }
    if (together) { Console.WriteLine("ready"); Console.ReadLine(); }
    Console.WriteLine("started");
    new Server(region, net, Nearbys.Make(Option("nearby", "none")), keeper, times, measured).Run(warmup * Scenario.UpdatesPerSecond, seconds * Scenario.UpdatesPerSecond, recovered);
}

// The run is over; now check it. That takes a whole core for a while, which servers that are still running would notice.
if (together) { Console.WriteLine("played"); Console.ReadLine(); }
log.Dispose();
var fingerprint = region.Fingerprint();
var replayed = LogCheck.Replay(content, scenario, seed, Ground(), log.Read(), region.Updates, empty: recovered is not null).Fingerprint();
var wrong = LogCheck.Recount(new Region(content, scenario, seed, Ground(), empty: recovered is not null), region, log.Read());
if (!opts.ContainsKey("log")) File.Delete(logPath);
var report = new
{
    crowd = scenario.Name, region = number, players = scenario.Players, playersHere = region.Players.Count(p => p.Present), gains = Option("gains", "earned"), start = Option("start", "fresh"), squads = scenario.Squads, creatures = scenario.Creatures, seed, skills = content.Skills.Count, warmupSeconds = warmup,
    parts = new { ground = Option("ground", "field"), nearby = Option("nearby", "none"), saving = Option("saving", "none") },
    processor = Machine.Processor(), cores = Environment.ProcessorCount, serverGc = GCSettings.IsServerGC, gen0Size = Environment.GetEnvironmentVariable("DOTNET_GCgen0size"),
    planned = new { scenario.PlayerHitsPerSecond, scenario.SquadHitsPerSecond, scenario.CreatureHitsPerSecond, scenario.WorldChangesPerSecond },
    squadsMarch = scenario.SquadsMarch, ground = region.Ground.Report(),
    measured = measured.Report(), saving = keeper.Report(),
    correct = new { fingerprint, replayMatches = fingerprint == replayed, recountDifferences = wrong.Count, firstDifferences = wrong.Take(5) },
};
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
if (opts.TryGetValue("out", out var file)) File.WriteAllText(file, json + "\n"); else Console.WriteLine(json);
return fingerprint == replayed && wrong.Count == 0 ? 0 : 2;
