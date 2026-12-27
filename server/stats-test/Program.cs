using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Text.Json;
using Soulbound.Rules;
using Soulbound.StatsTest;

// Stat changes alone (server load test plan, step 1).
// usage: dotnet run -c Release --project server/stats-test -- [--players 1000,5000,10000] [--skills 21,1000] [--seeds 1-5] [--warmup 30] [--seconds 60] [--out reports/stats-alone]
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = new Dictionary<string, string>();
for (var i = 0; i + 1 < args.Length; i += 2) opts[args[i].TrimStart('-')] = args[i + 1];
var crowds = Numbers(opts.GetValueOrDefault("players", "1000,5000,10000"));
var catalogs = Numbers(opts.GetValueOrDefault("skills", "21,1000"));
var seeds = Numbers(opts.GetValueOrDefault("seeds", "1-5"));
var warmup = int.Parse(opts.GetValueOrDefault("warmup", "30")); var seconds = int.Parse(opts.GetValueOrDefault("seconds", "60"));

var runs = new List<Run>();
foreach (var skills in catalogs)
{
    var content = WithSkills(ContentSet.Load(FindDataDir()), skills);
    foreach (var players in crowds)
        foreach (var seed in seeds)
        {
            var run = Measure(content, players, seed); runs.Add(run);
            Console.WriteLine($"{skills} skills, {players} players, seed {seed}: median {run.MedianMs:0.00} ms, 99% {run.P99Ms:0.00} ms, worst {run.WorstMs:0.00} ms, {run.CoreShare:P1} of a core, {run.MicrosecondsPerAction:0.00} us and {run.BytesPerAction:0} bytes per action, others {run.OthersShare:P1}, {run.Fingerprint}");
        }
}

if (opts.TryGetValue("out", out var file))
{
    File.WriteAllText(file + ".json", JsonSerializer.Serialize(new { warmupSeconds = warmup, measuredSeconds = seconds, processor = Processor(), runs }, new JsonSerializerOptions { WriteIndented = true }) + "\n");
    File.WriteAllText(file + ".md", Report());
}
return 0;

Run Measure(ContentSet content, int players, int seed)
{
    var crowd = new Crowd(content, players, seed);
    for (var i = 0; i < warmup * Crowd.UpdatesPerSecond; i++) crowd.Update();
    GC.Collect();
    var ms = new double[seconds * Crowd.UpdatesPerSecond];
    var (actions, changes, unlocks) = (crowd.Actions, crowd.StatChanges, crowd.Unlocks);
    var bytes = GC.GetAllocatedBytesForCurrentThread(); var pauses = GC.GetTotalPauseDuration(); var others = StolenShare();
    for (var i = 0; i < ms.Length; i++)
    {
        var start = Stopwatch.GetTimestamp();
        crowd.Update();
        ms[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;   // includes any memory clean-up pause that lands in the update
    }
    bytes = GC.GetAllocatedBytesForCurrentThread() - bytes; pauses = GC.GetTotalPauseDuration() - pauses;
    var stolen = others(); actions = crowd.Actions - actions;
    var total = ms.Sum(); Array.Sort(ms);
    return new Run(content.Skills.Count, players, seed, ms[ms.Length / 2], ms[(int)(ms.Length * 0.99)], ms[^1], total / 1000 / seconds, total * 1000 / actions, (double)bytes / actions,
        pauses.TotalMilliseconds, (crowd.StatChanges - changes) / (double)seconds, crowd.Unlocks - unlocks, stolen, crowd.Fingerprint());
}

string Report()
{
    var md = new List<string>
    {
        "# Stat changes alone", "",
        $"Each player acts once a second and hits {Crowd.TargetsPerAction} others. The server updates {Crowd.UpdatesPerSecond} times a second, on one core. Nothing else runs: no movement, network or saving.",
        $"Each row is {seeds.Count} seeds, {warmup} s of warm-up and {seconds} s measured ({seconds * Crowd.UpdatesPerSecond:N0} updates). Updates run back to back, not in real time. Processor: {Processor()}, {(GCSettings.IsServerGC ? "server" : "workstation")} GC.", "",
        "| Skills | Players | Stat changes a second | Typical update | 99% of updates within | Slowest update (any seed) | Share of one core | Time per action | Memory per action |",
        "|---|---|---|---|---|---|---|---|---|",
    };
    foreach (var g in runs.GroupBy(r => (r.Skills, r.Players)))
        md.Add($"| {g.Key.Skills:N0} | {g.Key.Players:N0} | {Median(g, r => r.StatChangesPerSecond):N0} | {Median(g, r => r.MedianMs):0.00} ms | {Median(g, r => r.P99Ms):0.00} ms (worst seed {g.Max(r => r.P99Ms):0.00}) | {g.Max(r => r.WorstMs):0.0} ms | {Median(g, r => r.CoreShare):P1} | {Median(g, r => r.MicrosecondsPerAction):0.0} µs | {Median(g, r => r.BytesPerAction) / 1024:0.0} KB |");
    md.AddRange(["", "Medians are across seeds. The plan's speed limit for the whole server is 25 ms for 99% of updates and 100 ms for the slowest. Stats are only one part of that.",
        $"Processor time taken by other users of the machine: at most {runs.Max(r => r.OthersShare):P1} in any run.", ""]);
    return string.Join("\n", md);
}

static double Median(IEnumerable<Run> runs, Func<Run, double> of) { var v = runs.Select(of).Order().ToList(); return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2; }

static List<int> Numbers(string text) => text.Split(',').SelectMany(p => p.Split('-') is [var a, var b] ? Enumerable.Range(int.Parse(a), int.Parse(b) - int.Parse(a) + 1) : [int.Parse(p)]).ToList();

// The catalog is far smaller than the 1,000 skills the spec plans for, so the rest are copies with other thresholds.
static ContentSet WithSkills(ContentSet c, int count)
{
    if (count < c.Skills.Count) throw new ArgumentException($"the catalog already has {c.Skills.Count} skills");
    var originals = c.Skills.Values.Where(s => s.Unlock is not null).ToList();
    for (var i = 0; c.Skills.Count < count; i++)
    {
        var from = originals[i % originals.Count]; var scale = 0.1 + 2.9 * i / count; var id = $"{from.Id}_copy{i}";
        c.Skills[id] = new SkillDef
        {
            Id = id, Tier = from.Tier, Category = from.Category, System = from.System, Tags = from.Tags, Power = from.Power, Aspect = from.Aspect, Target = from.Target,
            Unlock = from.Unlock!.Select(u => new Clause { Affinity = u.Affinity, CurrentGte = u.CurrentGte * scale, Counter = u.Counter, Gte = u.Gte * scale, Distinct = u.Distinct, DistinctGte = u.DistinctGte, Race = u.Race }).ToList(),
        };
    }
    return c;
}

// The share of all processor time that the host gave to other machines since the call ("steal" on Linux; 0 elsewhere).
static Func<double> StolenShare()
{
    static (double Stolen, double All) Read()
    {
        if (!File.Exists("/proc/stat")) return (0, 1);
        var v = File.ReadLines("/proc/stat").First().Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).Select(double.Parse).ToArray();
        return (v[7], v.Sum());
    }
    var before = Read();
    return () => { var now = Read(); return (now.Stolen - before.Stolen) / Math.Max(1, now.All - before.All); };
}

static string Processor() => File.Exists("/proc/cpuinfo") ? File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"))?.Split(':')[1].Trim() ?? "unknown" : "unknown";

static string FindDataDir()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "data", "config.json"))) return Path.Combine(dir.FullName, "data");
    throw new DirectoryNotFoundException("run this inside the repository: data/config.json not found");
}

internal sealed record Run(int Skills, int Players, int Seed, double MedianMs, double P99Ms, double WorstMs, double CoreShare, double MicrosecondsPerAction, double BytesPerAction,
    double GcPauseMs, double StatChangesPerSecond, long Unlocks, double OthersShare, string Fingerprint);
