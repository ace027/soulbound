using System.Globalization;
using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.Server;

// The played region of the two-player test, for this machine only.
// dotnet run -c Release --project server/played-server -- --port 7777 --seed 1
// "--gate 7700" opens a gate on that port, so that players have to sign in, see server/accounts/README.md. Its accounts and lives are gone at the end, unless "--database" says where to keep them. With "--database" alone, a gate that runs by itself lets them in, and "--gate-at 7700" tells it who stands where, for the chat.
// With accounts a soul that has never lived chooses its first life, and every life goes on where it was left. Without them everybody gets a trained test life.
// "--also gust_step,ember_bolt,bow,blink" gives every test life these skills, first weapon or birthright as well, to try them. "held:ember_bolt" sets that spell into the weapon, "ready:power_strike" gives a skill that is ready to grow, "took:runesmith" lets a life carve runes, "begun:golem:oak" leaves 8 s of that work.
// "--coin 40" gives it coin, and "--at 31,250" lets it begin there: beside the stalls, for example.
// With "--world", "--at town" begins at the shrine of another town, and "--at jetty" before a boat.
// "--ripe 8" gives everybody at 8 s what the first open form asks for, to see them evolve.
// "--fell 15" lets everybody fall down dead every 15 s, to see many lives in a short time.
// "--quick 1" brings beaten creatures back after seconds instead of minutes, "--idle 30" signs out whoever pressed nothing for 30 s instead of an hour.
// "--world 7" keeps the whole world of that seed, and not only the ground around Dawnwick.
// "--place 2" runs the second of several worlds beside each other, each with a program of its own. It needs "--database". A world begins, grows old and ends after ninety days, and the next one begins in its place with another land. "--faster 1000" lets that take a thousandth of the time. It has to be the same for all of them.
// "--players 2" lets no more than that in, instead of eight.
// "--raid 45" makes the world so old that the first raid is there in 45 s.
// "--hunted NAME" lets the Crown hunt this player. Their patrol sets out at once.
// "--frail 0.3" leaves whoever of the town is attacked only that share of their health.
// "--at lair:cloudbreaker" begins in the lair of a great one, "--level 40" gives everybody that level, and "--soft 20" makes every blow against a great one count that many times.
// "--tended" makes everybody whole again whenever they run low, to see a long way through and not a fight.
// "--weaken 20" leaves the first player 1 health at 20 s, to see a fall.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var opts = Machine.Options(args); var seconds = double.Parse(opts.GetValueOrDefault("seconds", "0")); var content = ContentSet.Load(Machine.DataDir()); var data = Machine.DataDir(); var signIn = opts.ContainsKey("gate") || opts.ContainsKey("database");
IKept? accounts = !signIn ? null : opts.GetValueOrDefault("database") is { } where ? await PostgresAccounts.Open(where) : new PassingAccounts(); var faster = double.Parse(opts.GetValueOrDefault("faster", "1"));
if (opts.GetValueOrDefault("place") is not { } spot) return (await Live(null)).Code;
if (accounts is not PostgresAccounts) { Console.Error.WriteLine("--place needs --database, because the worlds beside each other know of each other only from there."); return 2; }
while (true) { var place = int.Parse(spot); var next = await accounts.TakePlace(place, (ulong)System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue), TimeSpan.FromDays((place - 1) * content.Config.Assumed.Turnings.ApartDays / faster)); if (await Live(next) is { Next: false } done) return done.Code; }

async Task<(int Code, bool Next)> Live(HeldWorld? world)
{
var map = Map.Load(); if (world is not null) map = map.In(new Soulbound.World.SeedLand(content, world.Seed)); else if (opts.GetValueOrDefault("world") is { } whole) map = map.In(new Soulbound.World.SeedLand(content, ulong.Parse(whole))); if (opts.GetValueOrDefault("at") is "town" or "jetty" && map.Wide is { } land) map = map with { Start = opts["at"] == "town" ? map.Towns.First(t => t.Haven).Outside.At : land.Earth.Boats.First(b => !b.Lair).A.On(-4) is var (jx, jz) ? land.Here(jx, jz) : default }; else if (opts.GetValueOrDefault("at") is { } deep && deep.StartsWith("den:") && map.Dens is { } dens) map = map with { Start = new(dens.Door(dens.Behind(deep[4..])).Front.X, dens.Door(dens.Behind(deep[4..])).Front.Z) }; else if (opts.GetValueOrDefault("at") is { } den && den.StartsWith("lair:") && map.Wide is { } wild) { var g = new WorldLife(content, wild.Earth).Groups.First(g => g.Creature == den[5..]); map = map with { Start = map.Within(wild.Here(g.X, g.Z) + new System.Numerics.Vector2(0, 11)) }; } else if (opts.GetValueOrDefault("at")?.Split(',').Select(float.Parse).ToArray() is [var x, var z]) map = map with { Start = new(x, z) };
var region = new PlayedRegion(content, map, ulong.Parse(opts.GetValueOrDefault("seed", "1"))) { Also = opts.GetValueOrDefault("also", "").Split(',', StringSplitOptions.RemoveEmptyEntries), Coin = int.Parse(opts.GetValueOrDefault("coin", "0")), Level = int.Parse(opts.GetValueOrDefault("level", "1")), RealReturns = (opts.ContainsKey("gate") || opts.ContainsKey("database")) && !opts.ContainsKey("quick"), IdleSeconds = double.Parse(opts.GetValueOrDefault("idle", "3600")), Room = int.Parse(opts.GetValueOrDefault("players", "8")) };
try { region.NewLife("human"); } catch (ArgumentException e) { Console.Error.WriteLine($"--also: {e.Message}"); return (2, false); }   // else nobody could join, and nothing would say why
if (opts.GetValueOrDefault("raid") is { } soon) region.Age = Raids.NextIn(region.Content, region.WorldSeed, double.Parse(soon));
if (opts.GetValueOrDefault("frail") is { } share) region.Assaults.Frail = double.Parse(share);
if (opts.GetValueOrDefault("hunted") is { } prey)
{
    var days = region.Content.Config.Assumed.LiveWorld; region.Age = (10 * WorldClock.Hours + Patrols.Hour(region.Content, region.WorldSeed, 10) + 0.05 - days.StartHour) / WorldClock.Hours * days.DayMinutes * 60;
    region.Joined += f => { if (f.Name != prey || f.Life.LastPatrol >= 0) return; f.Life.BornClockMinutes = f.Life.ClockMinutes - 1e4; f.Life.Standings["the_crown"].Now = -65; };
}
// What the program does for the first time has to be compiled, which can hold everybody up for a twentieth of a second. So it plays a few made-up fights before anybody can join.
var clock = System.Diagnostics.Stopwatch.StartNew();
foreach (var spells in new[] { ["ember_bolt"], ["tide_bolt"], region.Also.ToArray() }) { var table = new Table(region.Content, region.Map, Network.Usual, 1, spells); for (var i = 0; i < 2; i++) table.Sit($"Warm {i}", "human", (ulong)i, true); table.Run(30); table.Settle(); }
Console.WriteLine($"Warmed up in {clock.Elapsed.TotalSeconds:0.0} s.");
// Everything that was loaded stays for good. Moving it to where the program's memory is hardly ever looked through takes a tenth of a second, so that happens now and not in the middle of somebody's fight.
for (var i = 0; i < 2; i++) GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true); System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency;
// Whoever ran this world before can't write it any more from here on, and stops.
if (world is null && accounts is not null) world = await accounts.TakeWorld("sunfields");
using var server = new UdpServer(region, int.Parse(opts.GetValueOrDefault("port", "7777")), accounts, world, faster); var stop = false; Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop = true; };
Console.WriteLine($"The Sunfields for {region.Room}, on 127.0.0.1:{server.Port}. Nobody outside this machine can join. Ctrl+C ends it, and {(accounts is PostgresAccounts ? "everybody's life is kept in the database" : "nothing is kept")}.");
if (world is { Number: > 0 }) Console.WriteLine($"This is world {world.Number}, of the seed {world.Seed}. It ends in {server.Host.WorldLeft:0} s.");
if (world is not null) Console.WriteLine($"The world is {region.Age:0} s old, {region.Beasts.Count(b => !b.Foe.Alive)} creatures are away, and {world.Finds.Count} things that are there once are taken.");
Action<(Guid, float, float)[]>? stand = null; var called = world is { Number: > 0 } ? $"world {world.Number}/sunfields" : "sunfields"; var state = opts.GetValueOrDefault("state") ?? GateLine.Folder;
if (accounts is not null && opts.GetValueOrDefault("gate") is { } door)
{
    foreach (var missing in Lists.Missing(data)) Console.WriteLine($"data/{missing} is missing, so only the built-in rules apply.");
    var gate = new Gate(accounts, Lists.Names(data), Lists.Passwords(data), Lists.Filter(data), Certificate.In(state), $"127.0.0.1:{server.Port}", int.Parse(door), told: Console.WriteLine); Console.WriteLine($"Players sign in on 127.0.0.1:{gate.Port}.");
    stand = places => gate.Chat.Stand(called, places);
}
else if (accounts is not null && opts.GetValueOrDefault("gate-at") is { } at) stand = new RegionLine("127.0.0.1", int.Parse(at), Certificate.In(state), Certificate.Pass(state), called).Stand;
region.Joined += f => Console.WriteLine($"{region.Now:0.0} s: {f.Name} joined"); server.Host.Unread += (name, e) => Console.WriteLine($"{region.Now:0.0} s: {name}'s soul can't be read, so it is left as it is: {e.Message}");
var fell = double.Parse(opts.GetValueOrDefault("fell", "0")); var ripe = double.Parse(opts.GetValueOrDefault("ripe", "0")); var adrift = 0; var weaken = double.Parse(opts.GetValueOrDefault("weaken", "0"));
var t = server.Run(() => !stop && (seconds <= 0 || region.Now < seconds), () =>
{
    if (stand is not null && region.Steps % 20 == 0) stand(server.Host.Places());
    if (ripe > 0 && region.Now >= ripe) { ripe = 0; foreach (var f in region.Fighters.ToList()) { f.Ripen(); region.Over(f, new EncounterSummary()); } }
    if (fell > 0 && region.Steps % (int)(fell / PlayedRegion.Seconds) == 0) foreach (var f in region.Fighters.ToList()) f.Fell();
    if (weaken > 0 && region.Now >= weaken && region.Fighters is [{ Fight.InFight: true } first, ..]) { first.Life.Hp = 1; weaken = 0; }
    if (opts.GetValueOrDefault("soft") is { } times) foreach (var (great, fight) in region.Lairs.All) if (fight.Fighting && fight.OpenFor <= 0) great.Foe.TakesMore = double.Parse(times);
    if (opts.ContainsKey("tended")) foreach (var f in region.Fighters) if (!f.Fight.Fallen && LifeEngine.Derive(f.Life).MaxHp is var full && f.Life.Hp < full * 0.6) f.Life.Hp = full;
    var now = region.Fighters.Count(f => f.Adrift && !f.Gone); if (now != adrift) Console.WriteLine($"{region.Now:0.0} s: {(now > adrift ? "somebody lost the connection" : "somebody is back")}"); adrift = now;
});
if (server.Host.WorldOver) Console.WriteLine($"World {world!.Number} has ended.");
if (server.Host.WorldLost) Console.WriteLine("Another server has taken this world, so this one has stopped.");
string Mark(bool good) => good ? "pass" : "**miss**";
var report = $"""
    # Players together in the Sunfields: the server on a real network

    {region.Now:0} s with {region.Fighters.Count} players on 127.0.0.1, {region.Beasts.Count} creatures, {region.Journal.Lines.Count(l => l.What == What.Left)} kills. The first 5 s aren't counted.

    | Row 5: does the server keep up? | Result | Limit | |
    |---|---|---|---|
    | 99% of updates | within {t.P99:0.00} ms (median {t.Median:0.00}) | 25 ms | {Mark(t.P99 <= 25)} |
    | The slowest of {t.Updates} updates | {t.Worst:0.0} ms | 100 ms | {Mark(t.Worst <= 100)} |
    | Sent to each player | {t.KilobytesEach:0.0} kB a second | 60 kB | {Mark(t.KilobytesEach <= 60)} |

    99% of updates began within {t.P99Late:0.0} ms of their time, the latest {t.WorstLate:0.0} ms.
    {(accounts is null ? "Nobody signed in, so nobody was kept." : $"The region stood still {server.Halted} times to wait for the database{(server.Unkept ? ", and **the last changes are not safe**" : ", and everything is safe")}.")}
    The slowest: {string.Join("; ", t.Slow.Select(s => $"{s.Ms:0.0} ms at {s.At:0.0} s, {s.Compiling:0.0} of them compiling, {s.Collecting:0.0} clearing memory{(s.Told.Length > 0 ? $" ({s.Told})" : "")}"))}.
    Bodies put back: {(region.RefusedSteps == 0 ? "none" : string.Join(", ", region.RefusedWhy.Select(w => $"{w.Value} {w.Key}")))}.

    """;
Console.WriteLine(report); if (opts.GetValueOrDefault("out") is { } file) File.WriteAllText(file + ".md", report);
return (t.P99 <= 25 && t.Worst <= 100 && t.KilobytesEach <= 60 && !server.Unkept ? 0 : 1, server.Host.Finished && !stop);
}
