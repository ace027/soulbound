using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.World;
using Soulbound.WorldChanges;

namespace Soulbound.Engine.TestBench;

/// <summary>
/// The changing-world test: the same battle and cameras, beside a settlement that players build, break and dig up.
/// It plays the shared list of changes at the server's pace, records every frame and every change, and checks the world at the end.
/// The timing is agreed with the Godot version: see the README.
/// </summary>
internal sealed class ChangeBench : IDisposable
{
    private enum Kind { Warmup, Measured, Picture, Look }

    /// <param name="Changes">Null is arriving at a settlement that has already changed.</param>
    /// <param name="Seconds">After settling.</param>
    private sealed record Step(Kind Kind, Scenario? Changes, int Shot, int Run, float Seconds)
    {
        public string Name => Changes?.ToString() ?? "Arrival";
    }

    public const float Settle = 1.5f, WarmupSeconds = 2.5f, Opening = 14, LongestStep = 0.1f, ArrivesAt = 2, ArrivalSeconds = 5, CollapseSeconds = 32 - Settle, FallSeconds = 5;
    public const int Replays = 5, PulledBack = 1;
    private const float PictureStep = 1 / 60f;
    /// <summary>What is pictured, from which camera and how far into the shot. The Godot version takes the same.</summary>
    private static readonly (Scenario Changes, int Shot, float At)[] Pictures =
        [(Scenario.WorstCase, 0, 9), (Scenario.WorstCase, 1, 9), (Scenario.WorstCase, 2, 9), (Scenario.WorstCase, 1, 16), (Scenario.AllAtOnce, 1, 2.4f), (Scenario.AllAtOnce, 1, 5)];

    private ChangeOptions _options = new();
    private FrameSourceSetup _setup = null!;
    private WorldKeeper _keeper = null!;
    private readonly List<string> _facts = [];
    private readonly List<Step> _steps = [];
    private readonly Dictionary<(Scenario Changes, float Seconds), (ChangeList List, WorldChanges.World End, string Fingerprint)> _lists = [];
    private readonly List<ChangeRun> _runs = [];
    private string _stem = "", _hud = "";
    private string? _finished;

    // The shot being played.
    private BattleView _view = null!;
    private readonly ShotCamera _camera = new();
    private int _step = -1;
    private float _shotTime;
    /// <summary>Seconds of the measured part that the battle's clock left out because a frame took too long. Waiting changes still feel them.</summary>
    private float _lost;
    private bool _newShot = true, _arrived;
    private int _nextUpdate;
    private double _collisionBefore, _sweepMs;
    private Town? _town;
    private Vector3 _player, _told;
    private readonly CharacterStats[] _stats = new CharacterStats[WorldChanges.World.Players + WorldChanges.World.Soldiers];
    private readonly List<(DustCloud Cloud, float From)> _dust = [];
    private ChangeRun? _run;
    /// <summary>The world the last frame showed, which the host fills in after drawing it.</summary>
    private (ChangeRun Run, ShownWorld Shown)? _check;
    private bool _memoryRead;

    /// <summary>A frame on its way through the card, and what to do with its numbers.</summary>
    private sealed record Awaited(ChangeRun? Run, ChangeRun? Lags, (double Ms, int Changes)[] Shown, double SweepMs, Action<FrameStats>? Then);
    private readonly Queue<Awaited> _waiting = new();
    private ChangeRun? _lastFrameRun;
    private static readonly Awaited AfterEnd = new(null, null, [], 0, null);

    public SceneAssets Load(FrameSourceSetup setup)
    {
        _setup = setup;
        _options = ChangeOptions.Parse(setup.Args);
        _stem = Path.Combine(_options.Out, "engine-changes-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        Plan();
        foreach (var s in _steps)
            if (s.Changes is { } scenario && !_lists.ContainsKey((scenario, s.Seconds)))
            {
                var list = ChangeList.Make(scenario, s.Seconds + Settle);
                _lists[(scenario, s.Seconds)] = (list, list.Play(), list.Fingerprint());
            }
        _keeper = new WorldKeeper();
        if (_options.Warmup && !_options.Look && _options.Mode != "pictures") Replay();

        var battle = NewBattle();
        _view = new BattleView(battle);
        var scene = Scene.Build(battle);
        _facts.AddRange(setup.Facts);
        _facts.Add($"Crowd: {battle.Players} players and {battle.Squads} squads of {Battle.SquadSize}, {battle.Count} characters");
        _facts.Add(string.Create(CultureInfo.InvariantCulture, $"Each shot: {_options.Seconds} s after {Settle} s to settle. Battle seed {Battle.Seed}, change seed {ChangeList.Seed}."));
        _facts.Add($"Warm-up: {(_options.Warmup ? $"the whole worst case {Replays} times on a throwaway world, then one shot of each camera" : "none")}");
        return new SceneAssets
        {
            Characters = scene.Characters, Squads = scene.Squads, PlayerBody = scene.PlayerBody, SoldierBody = scene.SoldierBody, StandInBody = scene.StandInBody, Details = scene.Details,
            MostPieces = new Town(TownSize.Large).Pieces.Count + WorldChanges.World.RaisedPieces,
        };
    }

    private static Battle NewBattle() => new(WorldChanges.World.Players, WorldChanges.World.Soldiers / Battle.SquadSize);

    private void Plan()
    {
        if (_options.Look)
        {
            _steps.Add(new Step(Kind.Look, ChangeOptions.ScenarioOf(_options.Scenario ?? nameof(Scenario.WorstCase)), _options.Shot ?? PulledBack, 1, MathF.Max(60, _options.At * 2)));
            return;
        }
        int shots = TestBench.Shots.Length;
        if (_options.Warmup && _options.Mode != "pictures")
            for (int shot = 0; shot < shots; shot++) _steps.Add(new Step(Kind.Warmup, Scenario.WorstCase, shot, 0, WarmupSeconds));
        if (_options.Plays("scored"))
            for (int run = 1; run <= _options.Runs; run++)
            {
                foreach (var scenario in (Scenario[])[Scenario.Still, Scenario.Normal, Scenario.WorstCase])
                    for (int shot = 0; shot < shots; shot++) _steps.Add(new Step(Kind.Measured, scenario, shot, run, _options.Seconds));
                _steps.Add(new Step(Kind.Measured, Scenario.AllAtOnce, PulledBack, run, FallSeconds));
            }
        if (_options.Plays("extra"))
        {
            for (int shot = 0; shot < shots; shot++) _steps.Add(new Step(Kind.Measured, Scenario.StatsOnly, shot, 1, _options.Seconds));
            _steps.Add(new Step(Kind.Measured, Scenario.BuildAndBreak, PulledBack, 1, CollapseSeconds));
            _steps.Add(new Step(Kind.Measured, null, PulledBack, 1, ArrivalSeconds));
        }
        // Saving a picture is slow, so it never happens in a measured shot.
        if (_options.Plays("pictures"))
            foreach (var (changes, shot, at) in Pictures) _steps.Add(new Step(Kind.Picture, changes, shot, 1, at - Settle));
        _steps.RemoveAll(s => s.Kind != Kind.Warmup && (_options.Shot is { } only && s.Shot != only || _options.Scenario is { } name && !s.Name.Equals(name, StringComparison.OrdinalIgnoreCase)));
        if (_steps.All(s => s.Kind == Kind.Warmup)) throw new ArgumentException("No shot fits these options.\n" + ChangeOptions.Help);
    }

    /// <summary>
    /// .NET compiles code while it is used at first, which shows as slow moments. So the world's thread plays the whole worst case
    /// a few times before anything is measured. The Godot version does the same, equally often.
    /// </summary>
    private void Replay()
    {
        var list = ChangeList.Make(Scenario.WorstCase, 16.5f);
        for (int i = 0; i < Replays; i++)
        {
            _keeper.Start(list.Town, Vector3.Zero, 0);
            foreach (var u in list.Updates) _keeper.Apply(u, 0);
            _keeper.Take(wait: true);
        }
    }

    public FrameView? Next(in FrameInput input)
    {
        if (_lastFrameRun != null) _lastFrameRun.Frames.ClockMs += input.Delta * 1000.0;
        _lastFrameRun = null;
        ReadCheck();
        if (_finished != null) return AfterTheEnd();

        bool restarted = _newShot;
        if (_newShot) BeginShot();
        var step = _steps[_step];
        bool exact = step.Kind is Kind.Picture or Kind.Look;
        // A long stall must not turn into a burst of catch-up work.
        if (step.Kind != Kind.Picture)
        {
            float played = Math.Min(input.Delta, LongestStep);
            Advance(played);
            _lost += input.Delta - played;
        }

        if (step.Kind == Kind.Measured && _run == null && _shotTime >= Settle)
        {
            _run = new ChangeRun(step.Name, TestBench.Shots[step.Shot], step.Run, (int)(step.Seconds * 500)) { ListFingerprint = FingerprintOf(step) };
            _runs.Add(_run);
            _lost = 0;
            _sweepMs = 0;
            _collisionBefore = _keeper.CollisionMs;
        }
        bool over = step.Kind != Kind.Look && _shotTime >= Settle + step.Seconds - PictureStep / 100;
        var run = _run;
        if (over && step.Kind == Kind.Measured)
        {
            // This frame isn't measured. It shows the very last changes, and is checked against the shared library's world.
            _check = (run!, new ShownWorld(EndOf(step)));
            run = null;
        }

        var world = TakeNews(wait: exact || over, out var shown);
        double sweep = MovePlayer(run);
        _view.Stand(_keeper.StandHeight, _stats);
        string? picture = null;
        if (step.Kind == Kind.Picture)
        {
            string name = string.Create(CultureInfo.InvariantCulture, $"{step.Name}-{TestBench.Shots[step.Shot]}-{step.Seconds + Settle}s.png");
            picture = Path.Combine(_stem + "-pictures", name.Replace(' ', '-'));
            Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
        }
        var frame = _view.Frame(new RenderSettings(), _camera.View, _hud, restarted, picture, world, _check?.Shown);
        _waiting.Enqueue(new Awaited(run, _run, [.. shown.Where(s => s.Due >= Settle && s.Changes > 0).Select(s => ((_shotTime + _lost - s.Due) * 1000.0, s.Changes))], sweep, Memory(step, over)));
        _lastFrameRun = run;
        if (over)
        {
            _newShot = true;
            _run = null;
            if (_step + 1 == _steps.Count) _finished = "";
        }
        return frame;
    }

    private WorldChanges.World EndOf(Step step) => step.Changes is { } scenario ? _lists[(scenario, step.Seconds)].End : _arrivalEnd ??= ChangeList.Arrival();
    private string FingerprintOf(Step step) => step.Changes is { } scenario ? _lists[(scenario, step.Seconds)].Fingerprint : "";

    private void BeginShot()
    {
        _newShot = false;
        _step++;
        var step = _steps[_step];
        // Leftovers of the last shot must not be cleaned up in the middle of this one.
        GC.Collect();
        _view.Restart(NewBattle(), Opening);
        (_shotTime, _lost, _nextUpdate, _arrived, _memoryRead) = (0, 0, 0, false, false);
        _dust.Clear();
        _player = _told = _view.Position(0);
        for (int i = 0; i < _stats.Length; i++) _stats[i] = CharacterStats.Start(i, WorldChanges.World.Players);
        if (step.Changes == null) (_arriving, _arrivalEnd) = (ChangeList.Arrival(), _arrivalEnd ?? ChangeList.Arrival());
        _keeper.Start(step.Changes is { } scenario ? _lists[(scenario, step.Seconds)].List.Town : null, _player, 0);
        // The untouched town may be loaded before the run, so nobody is timed on it.
        _hold.AddRange(_keeper.Take(wait: true));
        _hud = step.Kind switch
        {
            Kind.Warmup => "Warming up",
            Kind.Look or Kind.Picture => $"{step.Name}: {TestBench.Shots[step.Shot]}",
            _ => $"{step.Name}, run {step.Run}: {TestBench.Shots[step.Shot]}",
        };
        if (step.Kind is Kind.Warmup or Kind.Measured) _hud += $"\nStep {_step + 1} of {_steps.Count}. Please leave the PC alone until it finishes. Esc quits.";
        float skipTo = step.Kind switch { Kind.Look => _options.At, Kind.Picture => step.Seconds + Settle, _ => 0 };
        while (_shotTime < skipTo - PictureStep / 2) Advance(PictureStep);
    }

    /// <summary>News that was finished before the frame that will show it.</summary>
    private readonly List<FinishedStep> _hold = [];

    /// <summary>Moves the battle, the camera and the clock, and sends every update whose time has come.</summary>
    private void Advance(float seconds)
    {
        _view.Advance(seconds);
        _camera.Follow(_steps[_step].Shot, _view.Position(0), _shotTime);
        _shotTime += seconds;
        var step = _steps[_step];
        if (step.Changes is { } scenario)
        {
            var updates = _lists[(scenario, step.Seconds)].List.Updates;
            for (; _nextUpdate < updates.Count && updates[_nextUpdate].Time <= _shotTime; _nextUpdate++)
            {
                var u = updates[_nextUpdate];
                _keeper.Apply(u, Due(u.Time));
                foreach (var d in u.Dust) _dust.Add((d, u.Time));
            }
        }
        else if (!_arrived && _shotTime >= ArrivesAt)
        {
            _arrived = true;
            _keeper.Arrive(_arriving!, _view.Position(0), Due(ArrivesAt));
        }
        _dust.RemoveAll(d => _shotTime - d.From >= DustCloud.Life);
        float Due(float time) => _run == null ? time : time + _lost;
    }

    /// <summary>Made before the shot, because making it takes a while.</summary>
    private WorldChanges.World? _arriving, _arrivalEnd;

    private WorldView TakeNews(bool wait, out IReadOnlyList<FinishedStep> shown)
    {
        _hold.AddRange(_keeper.Take(wait));
        FinishedStep[] steps = [.. _hold];
        _hold.Clear();
        shown = steps;
        int start = Array.FindLastIndex(steps, s => s.Starts);
        if (start >= 0) _town = steps[start].Town;
        var news = steps[Math.Max(0, start)..].Select(s => s.News).ToArray();
        foreach (var n in news)
            foreach (var s in n.Stats) _stats[s.Character] = s.Now;
        return new WorldView { Town = _town, News = news, Started = start >= 0, Dust = [.. _dust.Select(d => (d.Cloud, _shotTime - d.From))] };
    }

    /// <summary>Asks what the followed player touches on the way to where they are now. The answer is only counted.</summary>
    private double MovePlayer(ChangeRun? run)
    {
        var to = _view.Position(0);
        // The world's thread allows for the half metre it may not have heard of yet.
        if (Vector3.Distance(to, _told) > 0.5f) _keeper.Follow(_told = to);
        to.Y = _keeper.StandHeight(to.X, to.Z);
        long start = Stopwatch.GetTimestamp();
        int touches = _keeper.Sweep(_player, to);
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        _player = to;
        if (run != null && touches > 0) run.Touches++;
        if (run != null) _sweepMs += ms;
        return ms;
    }

    /// <summary>In the build and break run, reads the memory once early on and once at the end.</summary>
    private Action<FrameStats>? Memory(Step step, bool over)
    {
        if (step is not { Kind: Kind.Measured, Changes: Scenario.BuildAndBreak } || _run is not { } run) return null;
        if (over)
        {
            run.MemoryAfter = PrivateBytes();
            return s => run.GpuAfter = s.GpuBytes;
        }
        if (_memoryRead) return null;
        _memoryRead = true;
        run.MemoryBefore = PrivateBytes();
        return s => run.GpuBefore = s.GpuBytes;
    }

    private static long PrivateBytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var me = Process.GetCurrentProcess();
        return me.PrivateMemorySize64;
    }

    private void ReadCheck()
    {
        if (_check is not var (run, shown)) return;
        _check = null;
        run.Problems = shown.Problems();
        run.WorldFingerprint = _keeper.World!.Fingerprint();
        run.CollisionMs = _keeper.CollisionMs - _collisionBefore + _sweepMs;
    }

    public void OnStats(FrameStats stats)
    {
        var frame = _waiting.Dequeue();
        frame.Then?.Invoke(stats);
        // From the start of the frame until the driver had it.
        double handedOver = stats.WaitMs + stats.CodeAndAnimationMs + stats.DrawCpuMs + stats.SubmitMs;
        if (frame.Lags != null) foreach (var (ms, changes) in frame.Shown) frame.Lags.Lags.Add((ms + handedOver, changes));
        if (frame.Run is not { } run) return;
        run.Frames.Add(stats);
        run.SweepMs.Add(frame.SweepMs);
    }

    /// <summary>Waits for the last numbers, writes the report, then shows the answer until someone presses Esc.</summary>
    private FrameView? AfterTheEnd()
    {
        if (_finished == "" && _waiting.All(f => ReferenceEquals(f, AfterEnd))) _finished = Finish();
        if (_finished != "")
        {
            if (_options.Quit) return null;
            _hud = _finished!;
            Thread.Sleep(30); // Nothing moves any more, so let the computer rest.
        }
        _view.Hold();
        _waiting.Enqueue(AfterEnd);
        return _view.Frame(new RenderSettings(), _camera.View, _hud, false, null, TakeNews(wait: true, out _));
    }

    private string? WhyInvalid()
    {
        List<string> why = [];
        if (_setup.SoftwareGpu) why.Add("this computer drew it without a graphics card");
        if (_setup.Facts.Any(f => f.StartsWith("Parts:") && f.Contains("StandIn"))) why.Add("some parts were plain stand-ins");
        if (_setup.PictureWidth != 1920 || _setup.PictureHeight != 1080) why.Add("the picture was not 1920 x 1080");
        // A repeat of one camera is scored if this is the only reason, so every reason must be named.
        if (_options.Shot != null || _options.Scenario != null || !_options.Plays("scored") || !_options.Plays("extra")) why.Add(ChangeResult.OnlySome);
        if (_options.Runs < 5 || _options.Seconds < 15 || !_options.Warmup) why.Add("a short run is only a check that the test works");
        double real = _runs.Sum(r => r.Frames.FrameMs.Sum()), clock = _runs.Sum(r => r.Frames.ClockMs);
        if (Math.Abs(clock - real) > real * 0.05) why.Add("the battle did not run on the real clock, as with --headless or --step");
        if (_runs.Any(r => r.Frames.LostFocus)) why.Add("another window took over during the test, so please run it again");
        return why.Count == 0 ? null : string.Join("; ", why);
    }

    private string Finish()
    {
        if (_runs.Count == 0)
        {
            Console.WriteLine($"Pictures saved in {_stem}-pictures");
            return $"Finished. Pictures saved in {_options.Out}\nPress Esc to close.";
        }
        string? invalid = WhyInvalid();
        string text = ChangeReport.Text(_runs, invalid, _facts);
        Console.WriteLine(text);
        Directory.CreateDirectory(_options.Out);
        File.WriteAllText(_stem + ".txt", text);
        File.WriteAllText(_stem + ".csv", ChangeReport.Csv(_runs));
        File.WriteAllText(_stem + "-frames.csv", ChangeReport.FramesCsv(_runs));
        return $"Finished. {ChangeReport.Verdict(_runs, invalid)}\nResults saved in {_options.Out}\nPress Esc to close.";
    }

    public void Dispose()
    {
        _keeper?.Dispose();
        if (_finished is null or "" && !_options.Look) Console.WriteLine("Stopped before the end, so there is no report.");
    }
}
