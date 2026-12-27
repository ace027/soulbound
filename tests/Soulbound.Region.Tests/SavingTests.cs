using System.Diagnostics;
using Npgsql;
using Soulbound.Bots;
using Soulbound.Regions;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;

namespace Soulbound.Region.Tests;

/// <summary>Skipped on a machine without PostgreSQL.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute() { if (TestPostgres.Programs is null) Skip = "PostgreSQL is not installed"; }
}

/// <summary>A PostgreSQL in a temporary folder for these tests. It can be stopped the hard way and started again.</summary>
public sealed class TestPostgres : IDisposable
{
    public static readonly string? Programs = Directory.Exists("/usr/lib/postgresql") ? Directory.GetDirectories("/usr/lib/postgresql").Select(d => Path.Combine(d, "bin")).Where(d => File.Exists(Path.Combine(d, "initdb"))).Order().LastOrDefault() : null;
    private readonly string _folder = Directory.CreateTempSubdirectory("soulbound-test-db-").FullName;
    private int _databases;

    public TestPostgres()
    {
        if (Programs is null) return;
        if (Environment.IsPrivilegedProcess) Run("chown", "postgres", _folder);
        Pg("initdb", "-D", $"{_folder}/data", "-U", "soulbound", "-A", "trust", "-E", "UTF8"); Start();
    }

    public void Start() => Pg("pg_ctl", "-D", $"{_folder}/data", "-l", $"{_folder}/log", "-w", "-o", $"-c listen_addresses='' -c unix_socket_directories={_folder}", "start");
    public void Stop() => Pg("pg_ctl", "-D", $"{_folder}/data", "-m", "immediate", "-w", "stop");
    /// <summary>A new, empty database.</summary>
    public string New() { var name = $"test{++_databases}"; Pg("createdb", "-h", _folder, "-U", "soulbound", name); return $"Host={_folder};Username=soulbound;Database={name}"; }

    private static void Pg(string program, params string[] args) { var path = Path.Combine(Programs!, program); if (Environment.IsPrivilegedProcess) Run("runuser", ["-u", "postgres", "--", path, .. args]); else Run(path, args); }

    private static void Run(string program, params string[] args)
    {
        using var p = Process.Start(new ProcessStartInfo(program, args) { WorkingDirectory = "/" })!;   // its output goes with the test's; a pipe would never close, because the database keeps it open
        p.WaitForExit(); if (p.ExitCode != 0) throw new InvalidOperationException($"{program} {string.Join(' ', args)} ended with {p.ExitCode}");
    }

    public void Dispose() { if (Programs is null) return; Stop(); Directory.Delete(_folder, recursive: true); }
}

public class SavingTests(TestPostgres postgres) : IClassFixture<TestPostgres>
{
    private static void Until(Func<bool> done, string what) { for (var i = 0; !done(); i++) { Assert.True(i < 1000, $"waited 10 s for {what}"); Thread.Sleep(10); } }
    private static Player Loaded(SavedPlayer s) { var p = new Player { Id = s.Player, Side = 0, Radius = 0, Life = null! }; new PlayerRecord().Read(Content.Set, s.Record, p, 0); return p; }

    /// <summary>Plays a region with its keeper, as the server does.</summary>
    private static void Play(Regions.Region region, IKeeper keeper, int seed, int updates, Action? after = null)
    {
        var minds = region.Players.Select(p => new BotMind(region.Scenario, p.Id, seed)).ToArray(); var inputs = new List<Input>();
        for (var u = 0; u < updates; u++)
        {
            inputs.Clear();
            foreach (var p in region.Players) { var action = minds[p.Id].Step(p.X, p.Z, p.Id, out var x, out var z); inputs.Add(Input.Walk(p.Id, x / 100f, z / 100f)); if (action is { } a) inputs.Add(a); }
            region.Update(inputs.ToArray()); keeper.Keep(region, region.Gains); after?.Invoke();
        }
    }

    [PostgresFact]
    public void EveryGainThatCountsAsSavedIsThereAfterACrash()
    {
        var where = postgres.New(); var scenario = Scenario.Make("battle") with { NearEvolution = true }; var region = new Regions.Region(Content.Set, scenario, 1); var gains = new List<Gain>(); long safe; List<SavedPlayer> saved;
        using (var keeper = new PostgresKeeper(where, 0))
        {
            Assert.Null(keeper.Recover()); keeper.Begin(region);
            Play(region, keeper, 1, 300, () => gains.AddRange(region.Gains));
            safe = keeper.SavedThrough;   // nothing is waited for: the server stops here
            using var db = new Database(where); saved = db.Load(0);
        }
        Assert.True(gains.Count(g => g.Update < safe) > 100, $"only the first {safe} updates were saved"); Assert.Equal(region.Players.Count, saved.Count);
        var players = saved.Select(Loaded).ToArray();
        Assert.All(gains.Where(g => g.Update < safe), g => Assert.True(g.Kind switch
        {
            GainKind.Level => players[g.Player].Life.LifeLevel >= g.Value, GainKind.Evolution => players[g.Player].Life.Stage >= g.Value, GainKind.Death => players[g.Player].Deaths >= g.Value, _ => players[g.Player].Life.Skills.ContainsKey(g.What!),
        }, $"{g} is lost"));
        using var next = new PostgresKeeper(where, 0);
        Assert.Equal(region.Players.Select(p => p.Id), next.Recover()!.Select(a => a.Player));
    }

    [PostgresFact]
    public void EveryoneIsSavedAtLeastEveryFiveSeconds()
    {
        var where = postgres.New(); var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1);
        using var keeper = new PostgresKeeper(where, 0); keeper.Recover(); keeper.Begin(region);
        using var db = new Database(where); var before = db.Load(0).ToDictionary(p => p.Player, p => p.At);
        for (var u = 0; u < PostgresKeeper.SaveEvery; u++) { region.Update([]); keeper.Keep(region, region.Gains); }
        Until(() => db.Load(0).All(p => p.At > before[p.Player]), "everyone to be saved again");
    }

    /// <summary>Changes a place 40 times a second, as in a battle, and nothing else.</summary>
    private static void Change(Regions.Region region, IKeeper keeper, int updates, Action? after = null)
    {
        var rng = new Random(region.Updates);
        for (var u = 0; u < updates; u++)
        {
            region.Update([.. Enumerable.Range(0, 2).Select(i => rng.Next(80)).Distinct().Select(p => new Input(p, ActionKind.Burst, region.Players[p].LastAction + 1, true, rng.Next(-15, 15), rng.Next(-15, 15)))]);
            keeper.Keep(region, region.Gains); after?.Invoke();
        }
    }

    [PostgresFact]
    public void EveryWorldChangeThatCountsAsSavedIsThereAfterACrash()
    {
        var where = postgres.New(); var scenario = Scenario.Make("battle"); var ground = new Settlements(scenario, 1); var region = new Regions.Region(Content.Set, scenario, 1, ground);
        var trails = new Dictionary<int, string>(); long safe;
        using (var keeper = new PostgresKeeper(where, 0))
        {
            Assert.Null(keeper.Recover()); keeper.Begin(region);
            Change(region, keeper, 900, () => trails[region.Updates] = ground.Places[0].Trail.ToString("x16"));   // enough for the place to be saved whole on the way
            safe = keeper.SavedThrough;
        }
        Assert.True(safe > 100 && ground.Places[0].Changes > PostgresKeeper.ChangesPerState);
        using var next = new PostgresKeeper(where, 0); next.Recover(); var saved = Assert.Single(next.RecoveredPlaces);
        Assert.NotNull(saved.State); Assert.True(saved.Since.Count < PostgresKeeper.ChangesPerState + 100);
        var back = new Settlements(scenario, 1, next.RecoveredPlaces).Places[0];
        // What came back is the place as it was at some moment, and not one before the last that players may have been shown.
        var at = trails.First(t => t.Value == back.Trail.ToString("x16")).Key; Assert.True(at >= safe, $"{safe} updates count as saved, but {at} came back");
        Assert.Contains(trails[(int)safe], saved.Trails().Trails);
    }

    [PostgresFact]
    public void AServerThatStartsAgainGoesOnChangingTheSamePlace()
    {
        var where = postgres.New(); var scenario = Scenario.Make("battle"); string before = ""; ActionLog log = new();
        for (var life = 0; life < 3; life++)
        {
            using var keeper = new PostgresKeeper(where, 0); var recovered = keeper.Recover(); Assert.Equal(life > 0, recovered is not null); var places = keeper.RecoveredPlaces;
            var ground = new Settlements(scenario, 1, places); log = new ActionLog(); var region = new Regions.Region(Content.Set, scenario, 1, ground, log, empty: life > 0);
            if (life == 0) keeper.Begin(region); else { Assert.Equal(before, ground.Places[0].World.Fingerprint()); region.Update([], recovered); keeper.Keep(region, region.Gains); }
            Change(region, keeper, 300); keeper.Finish(region); before = ground.Places[0].World.Fingerprint();
            Assert.Equal(region.Fingerprint(), LogCheck.Replay(Content.Set, scenario, 1, new Settlements(scenario, 1, places), log.Read(), region.Updates, empty: life > 0).Fingerprint());
            using var db = new Database(where); Assert.Equal(ground.Fingerprint(), new Settlements(scenario, 1, db.LoadPlaces(0)).Fingerprint());
        }
    }

    [PostgresFact]
    public void ACrossingChangesTheOwnerOnce()
    {
        var where = postgres.New(); const int id = 0;
        var (a, b) = (new Regions.Region(Content.Set, WorldMap.Region(0), 1), new Regions.Region(Content.Set, WorldMap.Region(1), 1));
        using var west = new PostgresKeeper(where, 0); using var east = new PostgresKeeper(where, 1);
        west.Recover(); west.Begin(a); east.Recover(); east.Begin(b);
        using var db = new Database(where); SavedPlayer Row() => db.Load(null).Single(p => p.Player == id);
        void Cross(Regions.Region from, PostgresKeeper fromKeeper, Regions.Region to, PostgresKeeper toKeeper, float edge, int region)
        {
            from.Players[id].X = edge; from.Update([]); fromKeeper.Keep(from, from.Gains); Assert.Equal(id, Assert.Single(from.Departures).Player);
            IReadOnlyList<Arrival> arrived = []; Until(() => (arrived = toKeeper.Arrivals()).Count > 0, "the player to arrive");
            Assert.Equal(from.Departures[0].Record, Assert.Single(arrived).Record); Assert.Equal(region, Row().To); Assert.True(toKeeper.LeftAt(id) > 0);
            to.Update([], arrived); toKeeper.Keep(to, to.Gains);
            Until(() => db.Load(region, onlyMoving: true).Count == 0, "the arrival to be saved");
            Thread.Sleep(50); Assert.Empty(toKeeper.Arrivals());
        }
        for (var i = 0; i < 3; i++) { Cross(a, west, b, east, Scenario.Size, 1); Cross(b, east, a, west, -Scenario.Size, 0); }
        Assert.Equal(6, a.Players[id].Crossings); Assert.False(b.Players[id].Present);
    }

    [PostgresFact]
    public void APlayerOnTheWayIsNotLostWhenTheNextServerIsDown()
    {
        var where = postgres.New(); var a = new Regions.Region(Content.Set, WorldMap.Region(0), 1);
        using (var east = new PostgresKeeper(where, 1)) { east.Recover(); east.Begin(new Regions.Region(Content.Set, WorldMap.Region(1), 1)); }
        using var west = new PostgresKeeper(where, 0); west.Recover(); west.Begin(a);
        a.Players[0].X = Scenario.Size; a.Update([]); west.Keep(a, a.Gains);
        using var db = new Database(where); Until(() => db.Load(1).Any(p => p.Player == 0), "the crossing to be saved");
        using var back = new PostgresKeeper(where, 1); var region = new Regions.Region(Content.Set, WorldMap.Region(1), 1, empty: true);
        var here = back.Recover()!; Assert.Contains(here, p => p.Player == 0);
        region.Update([], here); back.Keep(region, region.Gains); Thread.Sleep(200);
        Assert.Empty(back.Arrivals());   // not a second time
    }

    [PostgresFact]
    public void AnOldServerCannotSaveOnceAnotherHasTakenOver()
    {
        var where = postgres.New(); var region = new Regions.Region(Content.Set, Scenario.Make("normal"), 1);
        using var old = new PostgresKeeper(where, 0); old.Recover(); old.Begin(region);
        using var next = new PostgresKeeper(where, 0); next.Recover();
        var e = Assert.Throws<InvalidOperationException>(() => { for (var i = 0; i < 1000; i++) { region.Update([]); old.Keep(region, region.Gains); Thread.Sleep(5); } });
        Assert.IsType<LostRegionException>(e.InnerException); Assert.Equal(0, old.SavedThrough);
    }

    [PostgresFact]
    public void GainsWaitWhileTheDatabaseIsDown()
    {
        var where = postgres.New(); var region = new Regions.Region(Content.Set, Scenario.Make("battle"), 1);
        using var keeper = new PostgresKeeper(where, 0); keeper.Recover(); keeper.Begin(region);
        long last = 0; void Note() { if (region.Gains.Count > 0) last = region.Updates; }
        Play(region, keeper, 1, 100, Note); Until(() => keeper.SavedThrough == last, "the first gains to be saved"); var before = last;
        postgres.Stop();
        try { Play(region, keeper, 2, 100, Note); Thread.Sleep(300); Assert.True(last > before); Assert.Equal(before, keeper.SavedThrough); Assert.True(keeper.Behind > TimeSpan.FromMilliseconds(250)); }
        finally { postgres.Start(); }
        Until(() => keeper.SavedThrough == last, "the rest to be saved"); Assert.Equal(TimeSpan.Zero, keeper.Behind);
        keeper.Finish(region);
        using var db = new Database(where);
        Assert.Equal(region.Players.Select(p => p.Life.XpEarned), db.Load(0).Select(p => Loaded(p).Life.XpEarned));
    }
}
