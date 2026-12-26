using System.Diagnostics;
using System.Text.Json;
using Soulbound.Rules;
using Soulbound.Sim;

// usage: dotnet run --project src/Soulbound.Sim -- [--seed 42] [--bots 100] [--days 90] [--data data] [--out out] [--first-race slime] [--personality social] [--first-life-hours 25]
var opts = ParseArgs(args);
var seed = int.Parse(opts.GetValueOrDefault("seed", "42"));
var botCount = int.Parse(opts.GetValueOrDefault("bots", "100"));
var days = int.Parse(opts.GetValueOrDefault("days", "90"));
var dataDir = opts.GetValueOrDefault("data", FindDataDir());
var outDir = opts.GetValueOrDefault("out", "out");

var content = ContentSet.Load(dataDir);
var problems = ContentValidator.Validate(content);
if (problems.Count > 0) { Console.Error.WriteLine("Content is invalid:"); problems.ForEach(p => Console.Error.WriteLine("  " + p)); return 1; }

var firstRace = opts.GetValueOrDefault("first-race");
if (firstRace is not null && !content.Races.ContainsKey(firstRace)) { Console.Error.WriteLine($"unknown race '{firstRace}'"); return 1; }
var personality = opts.GetValueOrDefault("personality");
if (personality is not null && !content.Config.Assumed.Bots.Personalities.ContainsKey(personality)) { Console.Error.WriteLine($"unknown personality '{personality}'"); return 1; }
var bots = BotFactory.Build(content, seed, botCount, firstRace, personality);
var firstLifeHours = double.Parse(opts.GetValueOrDefault("first-life-hours", "0"), System.Globalization.CultureInfo.InvariantCulture);
var sim = new Simulator(content, days, firstLifeHours);
var clock = Stopwatch.StartNew();
Parallel.ForEach(bots, bot => sim.Run(bot));   // bots are independent in Phase 1 and each owns its own Random, so order does not matter
Console.WriteLine($"Simulated {bots.Count} bots × {days} days in {clock.Elapsed.TotalSeconds:0.0}s");

// Spec: every run guarantees a minimum number of lives per race. A soul's first life is always Humanoid, so rare races
// come only from rebirth; top-up bots start as the short race and are kept out of the overall tables.
var minLives = content.Config.Assumed.Bots.MinLivesPerRace;
var topUps = new List<BotAgent>();
for (var round = 0; firstLifeHours <= 0 && round < 20; round++)   // a first-life batch compares one race at a time, so it needs no top-ups
{
    var have = bots.Concat(topUps).SelectMany(b => b.Lives).GroupBy(l => l.RaceId).ToDictionary(g => g.Key, g => g.Count());
    var added = new List<BotAgent>();
    foreach (var rid in content.Races.Keys)
    {
        var need = minLives - have.GetValueOrDefault(rid);
        if (need > 0) added.AddRange(BotFactory.BuildTopUp(content, seed, bots.Count + topUps.Count + added.Count, rid, need));
    }
    if (added.Count == 0) break;
    Parallel.ForEach(added, bot => sim.Run(bot));
    topUps.AddRange(added);
}
Console.WriteLine($"Top-up bots: {topUps.Count}");

var run = new RunInfo(seed, botCount, days,
    bots.GroupBy(b => b.Personality).ToDictionary(g => g.Key, g => g.Count()),
    bots.GroupBy(b => b.Schedule).ToDictionary(g => g.Key, g => g.Count()), topUps.Count, minLives);
var (markdown, json) = ReportBuilder.Build(content, run, bots, topUps);
Directory.CreateDirectory(outDir);
File.WriteAllText(Path.Combine(outDir, "report.md"), markdown);
File.WriteAllText(Path.Combine(outDir, "report.json"), JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals }));
Console.WriteLine(markdown);
Console.WriteLine($"Wrote {Path.Combine(outDir, "report.md")} and report.json");
return 0;

static Dictionary<string, string> ParseArgs(string[] a)
{
    var d = new Dictionary<string, string>();
    for (var i = 0; i + 1 < a.Length; i += 2) d[a[i].TrimStart('-')] = a[i + 1];
    return d;
}

static string FindDataDir()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "data", "config.json"))) return Path.Combine(dir.FullName, "data");
    throw new DirectoryNotFoundException("data/config.json not found; pass --data");
}
