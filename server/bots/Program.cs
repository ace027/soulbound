using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Server;

// Bots that play over the network like real players (server load test plan, step 2).
// usage: Soulbound.Bots [--crowd normal|battle|dusk] [--players n] [--seed 1] [--port 27000] [--delay 40] [--jitter 10] [--loss 1] [--patience 3] [--warmup 0] [--out bots.json]
// With --crowd world there are nine servers, on --port and the eight ports after it. Patience is how many seconds the servers may be silent before a bot gives up.
// Crossings in the first --warmup seconds are not timed.
// Delay and jitter are milliseconds one way; loss is the percentage of packets lost each way. All three are assumptions for the test.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args);
double Number(string name, double otherwise) => opts.TryGetValue(name, out var v) ? double.Parse(v) : otherwise;
var crowd = opts.GetValueOrDefault("crowd", "normal"); var world = crowd == WorldMap.Name;
var scenario = world ? WorldMap.Region(0) : Scenario.Make(crowd, (int)Number("players", 0));
var seed = (int)Number("seed", 1); var server = new IPEndPoint(IPAddress.Loopback, (int)Number("port", 27000));
double delay = Number("delay", 40), jitter = Number("jitter", 10), loss = Number("loss", 1);

var bots = BotCrowd.Play(scenario, seed, server, delay, jitter, loss, out var latest, regions: world ? WorldMap.Regions : 1, patienceSeconds: Number("patience", 3));

var end = Stopwatch.GetTimestamp(); var crossings = bots.SelectMany(b => b.CrossingMs.Where(c => c.At - b.FirstState >= Number("warmup", 0) * Stopwatch.Frequency)).Select(c => c.Ms).Order().ToArray(); var restarts = bots.Where(b => b.ShownBeforeRestart is not null).ToList(); var answers = bots.SelectMany(b => b.AnswerMs).Order().ToArray(); var problems = bots.SelectMany(b => b.Problems).ToList();
var forgotten = bots.Sum(b => b.Forgotten(end)); var unfinished = bots.Count(b => !b.Finished);
var views = bots.SelectMany(b => b.Views).Where(v => v.Pictures > 0).ToArray();
var report = new
{
    delayMs = delay, jitterMs = jitter, lossPercent = loss, actionsAsked = bots.Sum(b => b.ActionsAsked), results = bots.Sum(b => b.Results), gains = bots.Sum(b => b.Gains), worldChanges = bots.Sum(b => b.WorldChanges), forgotten, unfinished,
    problems = problems.Count, firstProblems = problems.Take(5),
    seenAnswerMs = answers.Length == 0 ? null : new { median = answers[answers.Length / 2], p99 = answers[(int)(answers.Length * 0.99)], worst = answers[^1] },
    // What the players saw around them, over the whole run. A picture is one complete nearby update; a wrong one counts as a problem.
    view = views.Length == 0 ? null : new
    {
        players = views.Length, pictures = views.Sum(v => (long)v.Pictures), fightersInView = views.Sum(v => v.FightersSeen) / (double)views.Sum(v => (long)v.Pictures), hitsPerSecond = views.Average(v => v.HitsSeen * (double)Scenario.UpdatesPerSecond / (v.Newest - v.First + 1)),
        updatesSeenShare = views.Average(v => v.Pictures / (double)(v.Newest - v.First + 1)), leastUpdatesSeenShare = views.Min(v => v.Pictures / (double)(v.Newest - v.First + 1)), longestStepMs = views.Max(v => v.LongestStep) * 1000 / Scenario.UpdatesPerSecond,
    },
    packetsLostShare = bots.Sum(b => b.PacketsLost) / (double)Math.Max(1, bots.Sum(b => b.PacketsLost + b.PacketsPassed)),
    latestTurnMs = latest,
    seenCrossingMs = crossings.Length == 0 ? null : new { count = crossings.Length, median = crossings[crossings.Length / 2], p99 = crossings[(int)(crossings.Length * 0.99)], worst = crossings[^1] },
    restarted = restarts.Count, restartedAt = restarts.Select(b => b.RestartedAt).DefaultIfEmpty(0).Max(), lastUpdateBeforeRestart = restarts.Select(b => b.LastUpdateBeforeRestart).DefaultIfEmpty(0).Max(),
    crossings = bots.Select(b => b.Crossings), shown = bots.Select(b => b.Shown.Copy()), shownBeforeRestart = bots.Select(b => b.ShownBeforeRestart),
};
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
if (opts.TryGetValue("out", out var file)) File.WriteAllText(file, json + "\n"); else Console.WriteLine(json);
return forgotten == 0 && unfinished == 0 && problems.Count == 0 ? 0 : 2;
