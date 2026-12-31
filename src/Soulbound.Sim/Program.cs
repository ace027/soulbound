using System.Diagnostics;
using System.Text.Json;
using Soulbound.Rules;
using Soulbound.Sim;

// usage: dotnet run --project src/Soulbound.Sim -- [--seed 42] [--bots 100] [--days 90] [--data data] [--out out] [--first-race slime] [--personality social] [--first-life-hours 25]
//        [--phase 2 [--off economy,pvp,karma,vow,gear,people,companions,hazard-kinds] [--set stalk=0.4,pvp-damage=0.3,lets-go=1]]
//        --skill-report: runs nothing and lists what the checks for generated skills say about the hand-written ones, alone and in pairs
var opts = ParseArgs(args);
var seed = int.Parse(opts.GetValueOrDefault("seed", "42"));
var botCount = int.Parse(opts.GetValueOrDefault("bots", "100"));
var days = int.Parse(opts.GetValueOrDefault("days", "90"));
var dataDir = opts.GetValueOrDefault("data", FindDataDir());
var outDir = opts.GetValueOrDefault("out", "out");

var content = ContentSet.Load(dataDir);
var problems = ContentValidator.Validate(content);
if (problems.Count > 0) { Console.Error.WriteLine("Content is invalid:"); problems.ForEach(p => Console.Error.WriteLine("  " + p)); return 1; }

if (args.Contains("--skill-report")) { foreach (var f in Gauntlet.Report(content, pairs: true)) Console.WriteLine($"check {f.Check}, {f.What}: {string.Join(" + ", f.Skills)}: {f.Why}"); return 0; }

if (opts.GetValueOrDefault("awakenings") is { } ratesFile)
{
    // --awakenings gifts-in-fights.json [--seeds 20] [--bots 100] [--days 30]: when the birthrights of simulated lives would awaken. The file comes from "gifts" in server/played-bots.
    var told = Awakenings.Report(content, ratesFile, int.Parse(opts.GetValueOrDefault("seeds", "20")), botCount, int.Parse(opts.GetValueOrDefault("days", "30"))); Console.WriteLine(told);
    if (opts.ContainsKey("out")) File.WriteAllText(outDir, told); return 0;
}

var firstRace = opts.GetValueOrDefault("first-race");
if (firstRace is not null && !content.Races.ContainsKey(firstRace)) { Console.Error.WriteLine($"unknown race '{firstRace}'"); return 1; }
var personality = opts.GetValueOrDefault("personality");
if (personality is not null && !content.Config.Assumed.Bots.Personalities.ContainsKey(personality)) { Console.Error.WriteLine($"unknown personality '{personality}'"); return 1; }
var firstLifeHours = double.Parse(opts.GetValueOrDefault("first-life-hours", "0"), System.Globalization.CultureInfo.InvariantCulture);
var shared = opts.GetValueOrDefault("phase", "1") == "2";
if (shared && firstLifeHours > 0) { Console.Error.WriteLine("--first-life-hours works only without --phase 2"); return 1; }
var off = opts.GetValueOrDefault("off", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
if (!shared && off.Length > 0) { Console.Error.WriteLine("--off works only with --phase 2"); return 1; }
if (Idle(opts.GetValueOrDefault("set"), shared, off) is { } idle) { Console.Error.WriteLine(idle); return 1; }
ApplySettings(content.Config, opts.GetValueOrDefault("set"));   // in both phases: a setting that is skipped without a word makes a comparison of nothing
var bots = BotFactory.Build(content, seed, botCount, firstRace, personality, shared ? content.Config.Assumed.SharedWorld.MixSpecShares : null);
SharedWorld? world = null;
var sim = new Simulator(content, days, firstLifeHours: firstLifeHours);
var clock = Stopwatch.StartNew();
if (shared)
{
    world = new SharedWorld(content, days, WorldSwitches.Without(off));
    world.Run(bots, seed);   // one shared world: one step at a time, in clock order
}
else Parallel.ForEach(bots, bot => sim.Run(bot));   // bots are independent in Phase 1 and each owns its own Random, so order does not matter
Console.WriteLine($"Simulated {bots.Count} bots × {days} days in {clock.Elapsed.TotalSeconds:0.0}s");

// Spec: every run guarantees a minimum number of lives per race. A soul's first life is always Humanoid, so rare races
// come only from rebirth; top-up bots start as the short race and are kept out of the overall tables.
var minLives = content.Config.Assumed.Bots.MinLivesPerRace;
var topUps = new List<BotAgent>();
for (var round = 0; round < 20 && !shared && firstLifeHours <= 0; round++)   // extra bots would change a shared world, and a first-life batch compares one race at a time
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
if (world is not null)
{
    var (worldMd, worldJson) = WorldReport.Build(content, world, bots);
    markdown += "\n" + worldMd; ((Dictionary<string, object>)json)["world"] = worldJson;
}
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

// A setting that nothing in this run reads would compare two runs that are the same. Says which one, or null when all of them count.
static string? Idle(string? text, bool shared, string[] off)
{
    var needs = new Dictionary<string, string> { ["stalk"] = "pvp", ["pvp-damage"] = "pvp", ["repair-found"] = "gear", ["meat"] = "gear", ["creature-coin"] = "economy" };
    foreach (var key in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')[0]))
        if (needs.TryGetValue(key, out var part) && (!shared || off.Contains(part)))
            return $"--set {key} would change nothing here: it belongs to '{part}', which {(shared ? "--off leaves out" : "only --phase 2 has")}";
    return null;
}

// Test settings for paired runs; the shipped values stay in config.json.
static void ApplySettings(GameConfig c, string? text)
{
    var a = c.Assumed.SharedWorld;
    foreach (var part in (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
    {
        var (key, value) = (part.Split('=')[0], part.Split('=')[1]);
        switch (key)
        {
            case "stalk": a.Pvp.StalkChance = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case "pvp-damage": c.Spec.Pvp.DamageBetweenPlayers = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case "repair-found": a.Gear.RepairFound = value != "0"; break;
            case "meat": a.Gear.Meat = value != "0"; break;
            case "elite-return": c.Assumed.Trials.EliteReturnMinutes = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case "anchor": c.Assumed.Trials.SpiritsHaveNoAnchor = value == "0"; break;
            case "spirits-free": c.Assumed.Trials.SpiritsCastFree = value == "1"; break;
            case "drive": c.Assumed.Trials.DriveOfRaces = value == "1"; break;
            case "growth-rank": c.Assumed.Trials.GrowthNeedsRank = value == "1"; break;
            case "growth-keeps": c.Assumed.Trials.GrowthKeepsRank = value == "1"; break;
            case "mastery-region": c.Assumed.Trials.MasteryForgetsRegion = value == "0"; break;
            case "champion-return": c.Assumed.Trials.ChampionReturnMinutes = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case "work-teaches": c.Assumed.People.WorkTeaches = value == "0" ? 2 : c.Assumed.People.WorkTeaches; break;
            case "creature-coin": foreach (var tier in c.Spec.Economy.CreatureCoin.Keys.ToList()) c.Spec.Economy.CreatureCoin[tier] *= double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            case "lets-go": c.Assumed.Bots.LetsGoChance = double.Parse(value, System.Globalization.CultureInfo.InvariantCulture); break;
            default: throw new ArgumentException($"unknown setting '{part}'");
        }
    }
}

static string FindDataDir()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "data", "config.json"))) return Path.Combine(dir.FullName, "data");
    throw new DirectoryNotFoundException("data/config.json not found; pass --data");
}
