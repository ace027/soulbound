using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>
/// The first test's battle while players change the settlement, the ground and themselves. It plays the shared library's
/// lists, records every frame and every change, and checks at the end of each shot that the right world is drawn.
/// </summary>
public partial class ChangingTest : Node3D
{
    /// <param name="Arrives">A player arrives at a town that is already heavily changed. No list is played.</param>
    private sealed record Shot(string Mode, Scenario Scenario, int Camera, int Run, bool Warmup = false, bool Arrives = false);

    private enum Stage { Playing, Draining, Checking, Done }

    /// <summary>A change that was given to the program but isn't fully shown yet.</summary>
    /// <param name="Cell">Its pieces' cell, or -1.</param>
    /// <param name="Tick">For ground, the update whose patch must be shown first, or -1.</param>
    private readonly record struct Pending(double Due, int Cell, int Tick);

    private const int BattleSeed = 20261226, Players = World.Players, Squads = World.Soldiers / Battle.SquadSize, WarmupReplays = 5;
    private const float Settle = 1.5f, Opening = 14, ArrivesAt = 2, BreakSeconds = 32, FallSeconds = 5, ArrivalSeconds = 5, LongestDrain = 3;

    private readonly List<Shot> _shots = [];
    private readonly List<ChangingSample> _samples = [];
    private readonly Dictionary<Scenario, (ChangeList List, string Print, string World)> _lists = [];
    private readonly Stopwatch _clock = new(), _script = new();

    private int _runs = 5;
    private float _seconds = 15, _pictureAt = 9;
    private string? _pictures;
    private string _outDir = "";

    private Battle _battle = null!;
    private ChangingArena _arena = null!;
    private PieceField _pieces = null!;
    private ChangingCrowd _crowd = null!;
    private TunedEffects _effects = null!;
    private Dust _dust = null!;
    private GroundWorker _worker = null!;
    private NearbyCollision _collision = null!;
    private Camera3D _camera = null!;
    private Label _hud = null!;

    private int _at = -1, _focusLosses, _nextUpdate;
    private Stage _stage;
    private float _shotTime, _time, _length, _drained;
    private double _lastFrame, _logicMs, _measuredFrom;
    private ChangingSample? _sample;
    private ChangeList _changes = null!;
    private World? _arrival;
    private Vector3 _feet;
    private bool _pictureTaken, _arrived;

    private readonly List<Pending> _pending = new(32768);
    /// <summary>Changes that the frame now being made shows.</summary>
    private readonly List<double> _showing = new(32768);
    private int _groundShown;
    /// <summary>Chunks that still need their collision, and the ground updates (after From, up to To) that wait for it.</summary>
    private readonly List<(ChunkKey Key, int From, int To)> _groundNear = [];

    private Shot Now => _shots[_at];

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string? Arg(string name) => args.FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..];
        float Number(string name, float fallback) => Arg(name) is { } v ? float.Parse(v, CultureInfo.InvariantCulture) : fallback;
        _runs = (int)Number("--runs", _runs);
        _seconds = Number("--seconds", _seconds);
        _pictures = Arg("--pictures");
        _pictureAt = Number("--at", _pictureAt);
        _outDir = Arg("--out") ?? Path.Combine(OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!, "results");
        // A smaller picture makes a trial without a graphics card bearable.
        if (Arg("--picture")?.Split('x') is [var wide, var high]) GetWindow().ContentScaleSize = new Vector2I(int.Parse(wide), int.Parse(high));
        bool warm = !args.Contains("--no-warmup");
        PlanShots(Arg("--mode")?.Split(',') ?? ["all"], Arg("--shot") is { } only ? [int.Parse(only)] : [0, 1, 2], warm);

        if (RenderingServer.GetRenderingDevice() is not { } device)
        {
            GD.PushError("This test needs a Vulkan or Direct3D 12 graphics device.");
            _stage = Stage.Done;
            GetTree().Quit(1);
            return;
        }
        foreach (var scenario in _shots.Where(s => !s.Arrives).Select(s => s.Scenario).Distinct())
        {
            var list = ChangeList.Make(scenario, Length(scenario, false));
            _lists[scenario] = (list, list.Fingerprint(), list.Play().Fingerprint());
        }

        _battle = NewBattle();
        var detail = Arena.DetailTextures(8, 1024);
        AddChild(_arena = new ChangingArena(device));
        _arena.Build(detail[0]);
        _arena.ReadyGrass();
        AddChild(_pieces = new PieceField());
        _pieces.Build(device, detail[1]);
        AddChild(_crowd = new ChangingCrowd(device, _arena.Ground));
        _crowd.Build(device, _battle, detail);
        AddChild(_effects = new TunedEffects());
        _effects.Build(device);
        AddChild(_dust = new Dust());
        _dust.Build(device);
        _worker = new GroundWorker(_arena.Blades);
        _collision = new NearbyCollision(GetWorld3D(), _pieces, _arena.Ground);
        _camera = new Camera3D { Fov = 70, Far = 600 };
        AddChild(_camera);
        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(24, 18) };
        _hud.AddThemeFontSizeOverride("font_size", 26);
        _hud.AddThemeConstantOverride("outline_size", 8);
        layer.AddChild(_hud);
        AddChild(layer);
        if (warm) Replay();

        // Runs before every other node, so the time from here to drawing covers all code.
        ProcessPriority = -1000;
        RenderingServer.FramePreDraw += BeforeDrawing;
        RenderingServer.FramePostDraw += HandedOver;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        // Collections during a run stay short. The large ones happen between shots.
        GCSettings.LatencyMode = GCLatencyMode.SustainedLowLatency;
        _clock.Start();
        NextShot();
    }

    public override void _ExitTree()
    {
        RenderingServer.FramePreDraw -= BeforeDrawing;
        RenderingServer.FramePostDraw -= HandedOver;
        _collision?.Dispose();
        _worker?.Dispose();
    }

    private void PlanShots(string[] modes, int[] cameras, bool warm)
    {
        bool Wants(string mode) => modes.Contains("all") || modes.Contains(mode);
        const int pulledBack = 1;
        if (warm) foreach (int c in cameras) _shots.Add(new Shot("Warm-up", Scenario.WorstCase, c, 0, Warmup: true));
        for (int run = 1; run <= _runs; run++)
        {
            foreach (var (name, mode, scenario) in new[]
            {
                ("still", "Still", Scenario.Still), ("normal", "Normal", Scenario.Normal), ("worst", "Worst case", Scenario.WorstCase),
            })
                if (Wants(name)) foreach (int c in cameras) _shots.Add(new Shot(mode, scenario, c, run));
            if (Wants("atonce")) _shots.Add(new Shot("All at once", Scenario.AllAtOnce, pulledBack, run));
        }
        if (Wants("stats")) foreach (int c in cameras) _shots.Add(new Shot("Stats only", Scenario.StatsOnly, c, 1));
        if (Wants("break")) _shots.Add(new Shot("Build and break", Scenario.BuildAndBreak, pulledBack, 1));
        if (Wants("arrival")) _shots.Add(new Shot("Arrival", Scenario.Still, pulledBack, 1, Arrives: true));
    }

    private static Battle NewBattle()
    {
        var battle = new Battle(Players, Squads, BattleSeed);
        while (battle.Time < Opening) battle.Tick();
        battle.Casts.Clear();
        return battle;
    }

    /// <summary>
    /// Plays the whole worst case several times on a throwaway world, on the thread that will do it later. The first time
    /// .NET runs a piece of code it still has to compile it, and that must not look like a slow program.
    /// </summary>
    private void Replay()
    {
        var list = ChangeList.Make(Scenario.WorstCase, Settle + 15);
        for (int i = 0; i < WarmupReplays; i++)
        {
            _worker.Begin(new World(list.Town), town: true);
            foreach (var u in list.Updates) _worker.Change(u);
            _worker.Finish();
            while (_worker.TryTake(out var patch)) patch.Free();
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationApplicationFocusOut) return;
        _focusLosses++;
        if (_sample != null) _sample.LostFocus = true;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) GetTree().Quit();
    }

    /// <summary>Every shot starts from an untouched world and the same moment of the battle.</summary>
    private void NextShot()
    {
        if (++_at >= _shots.Count) { Finish(); return; }
        var shot = Now;
        _stage = Stage.Playing;
        _shotTime = _drained = 0;
        _nextUpdate = 0;
        _sample = null;
        _pictureTaken = _arrived = false;
        _pending.Clear();
        _showing.Clear();
        _groundShown = -1;
        _groundNear.Clear();
        _length = shot.Warmup ? 5 : Length(shot.Scenario, shot.Arrives);

        _battle = NewBattle();
        _time = _battle.Time;
        _feet = _battle.Now[0];
        _effects.Clear();
        _dust.Clear();
        _crowd.Reset(_battle, false);
        var town = shot.Arrives ? new Town(TownSize.Large) : _lists[shot.Scenario].List.Town;
        var world = new World(town);
        _arrival = shot.Arrives ? ChangeList.Arrival() : null;
        if (!shot.Arrives) _changes = _lists[shot.Scenario].List;
        _crowd.Show(world);
        _arena.MakeRoom(shot.Arrives ? null : town.Size);
        if (shot.Arrives) _pieces.ShowNothing();
        else _pieces.Show(world);
        _arena.Ground.Clear();
        _worker.Begin(world, !shot.Arrives);
        _worker.Finish();
        while (_worker.TryTake(out var first)) _arena.Apply(first);
        _collision.Clear();

        _hud.Text = shot.Warmup ? "Warming up" : $"{shot.Mode}, run {shot.Run}: {Cameras.Shots[shot.Camera]}";
        _hud.Text += $"\nStep {_at + 1} of {_shots.Count}. Please leave the PC alone until it finishes. Esc quits.";
        GC.Collect();
        _lastFrame = _clock.Elapsed.TotalMilliseconds;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_stage == Stage.Done) return;
        if (_stage == Stage.Checking)
        {
            Check();
            NextShot();
            return;
        }
        _collision.Step(_feet with { Y = _arena.Ground.StandHeight(_feet.X, _feet.Z) });
    }

    public override void _Process(double delta)
    {
        if (_stage is Stage.Done or Stage.Checking) return;
        double now = _clock.Elapsed.TotalMilliseconds, frame = now - _lastFrame;
        _lastFrame = now;
        if (_sample != null && _stage == Stage.Playing) Record(_sample, frame);

        _script.Restart();
        // A long stall must not turn into a burst of catch-up work.
        float step = (float)Math.Min(delta, 0.1);
        _shotTime += step;
        _time += step;
        if (_stage == Stage.Playing) Receive(now);
        TakeGround();

        while (_battle.Time < _time) _battle.Tick();
        float blend = Mathf.Clamp(1 - (_battle.Time - _time) / Battle.Step, 0, 1);
        // Everyone is shown one update late, so there are always two updates to blend between.
        float shown = _time - Battle.Step;
        _feet = _battle.Prev[0].Lerp(_battle.Now[0], blend);
        Cameras.Place(_camera, Now.Camera, _shotTime - step, _feet);
        var view = new View(_camera);
        _pieces.Advance(view);
        _arena.Ground.Advance(view);
        _crowd.Advance(shown, blend, step, _camera);
        foreach (var c in _battle.Casts) _effects.Launch(c, shown);
        _effects.Advance(shown);
        _battle.Casts.Clear();
        _dust.Advance(_shotTime);
        FindShown();
        _script.Stop();

        TakePicture();
        if (_stage == Stage.Playing) Continue(step);
        else if (_pending.Count == 0 && !_collision.AnyWaiting || (_drained += step) > LongestDrain) _stage = Stage.Checking;
    }

    private void Continue(float step)
    {
        var shot = Now;
        if (_sample == null && _shotTime >= Settle && !shot.Warmup)
        {
            _sample = new ChangingSample { Mode = shot.Mode, Scenario = shot.Arrives ? "Arrival" : shot.Scenario.ToString(), Shot = Cameras.Shots[shot.Camera], Run = shot.Run };
            _samples.Add(_sample);
            _collision.TakeSpent();
            _measuredFrom = _lastFrame - (_shotTime - Settle) * 1000;
            if (shot.Scenario == Scenario.BuildAndBreak) _sample.MemoryBefore = Memory();
        }
        // The last update may still be on its way. Those frames aren't measured, but the changes are.
        if (_shotTime >= _length) _stage = Stage.Draining;
    }

    /// <summary>Gives the program every update that is due by now, and none before its time.</summary>
    private void Receive(double now)
    {
        // The moment on the real clock when something due at this time of the shot arrived.
        double Arrived(float due) => now - (_shotTime - due) * 1000;
        if (_arrival is { } world)
        {
            if (_arrived || _shotTime < ArrivesAt) return;
            _arrived = true;
            double due = Arrived(ArrivesAt);
            _arena.MakeRoom(world.Town.Size);
            _pieces.Show(world);
            _crowd.Show(world);
            _collision.NewTown();
            _worker.Arrive(world);
            _pending.Add(new Pending(due, -1, 0));
            return;
        }
        for (; _nextUpdate < _changes.Updates.Count && _changes.Updates[_nextUpdate].Time <= _shotTime; _nextUpdate++)
        {
            var u = _changes.Updates[_nextUpdate];
            double due = Arrived(u.Time);
            foreach (var c in u.Pieces)
            {
                int cell = _pieces.Set(c.Id, c.Now);
                _collision.PiecesChanged(cell);
                _pending.Add(new Pending(due, cell, -1));
            }
            foreach (var c in u.Stats)
            {
                _crowd.Set(c.Character, c.Now);
                _pending.Add(new Pending(due, -1, -1));
            }
            foreach (var d in u.Dust) _dust.Add(d, u.Time);
            foreach (var _ in u.Ground) _pending.Add(new Pending(due, -1, u.Tick));
            _worker.Change(u);
        }
    }

    private void TakeGround()
    {
        while (_worker.TryTake(out var patch))
        {
            _arena.Apply(patch);
            foreach (var mesh in patch.Chunks)
            {
                _collision.GroundChanged(mesh.Key);
                if (_collision.IsWaiting(mesh.Key)) _groundNear.Add((mesh.Key, _groundShown, patch.Tick));
            }
            _groundShown = patch.Tick;
        }
    }

    /// <summary>Finds the changes this frame shows in full. A change near the player also needs its collision.</summary>
    private void FindShown()
    {
        _groundNear.RemoveAll(g => !_collision.IsWaiting(g.Key));
        int kept = 0;
        for (int i = 0; i < _pending.Count; i++)
        {
            var p = _pending[i];
            bool ready = p.Tick >= 0 ? _groundShown >= p.Tick && !GroundWaits(p.Tick) && !(Now.Arrives && _collision.AnyWaiting) : p.Cell < 0 || !_collision.IsWaiting(p.Cell);
            if (ready) _showing.Add(p.Due);
            else _pending[kept++] = p;
        }
        _pending.RemoveRange(kept, _pending.Count - kept);
    }

    private bool GroundWaits(int tick)
    {
        foreach (var (_, from, to) in _groundNear)
            if (tick > from && tick <= to) return true;
        return false;
    }

    private void BeforeDrawing() => _logicMs = _clock.Elapsed.TotalMilliseconds - _lastFrame;

    private void HandedOver()
    {
        if (_showing.Count == 0) return;
        double now = _clock.Elapsed.TotalMilliseconds;
        // Changes that were due before the measuring began don't count.
        if (_sample != null)
            foreach (double due in _showing)
                if (due >= _measuredFrom) _sample.ChangeMs.Add(now - due);
        _showing.Clear();
    }

    private void Record(ChangingSample s, double frame)
    {
        var view = GetViewport().GetViewportRid();
        s.FrameMs.Add(frame);
        s.ScriptMs.Add(_script.Elapsed.TotalMilliseconds);
        s.LogicMs.Add(_logicMs);
        s.DrawCpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu());
        s.GpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
        var (rebuild, sweep) = _collision.TakeSpent();
        s.CollisionMs.Add(rebuild + sweep);
        s.SweepMs.Add(sweep);
        s.DrawCalls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        s.Triangles += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        s.FullBodies += _crowd.FullBodies;
        s.StandIns += _crowd.StandIns;
        s.Pieces += _pieces.Shown;
    }

    private static (long, long) Memory()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        using var me = Process.GetCurrentProcess();
        return (me.PrivateMemorySize64, (long)Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed));
    }

    private void TakePicture()
    {
        if (_pictures == null || _pictureTaken || Now.Warmup || _shotTime < _pictureAt) return;
        _pictureTaken = true;
        Directory.CreateDirectory(_pictures);
        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_pictures, $"{Now.Mode}-{Now.Run}-{Cameras.Shots[Now.Camera]}.png".Replace(' ', '-')));
    }

    /// <summary>Compares what is drawn with what the list leads to.</summary>
    private void Check()
    {
        if (_sample is not { } s) return;
        int n = Math.Max(1, s.FrameMs.Count);
        s.DrawCalls /= n; s.Triangles /= n; s.FullBodies /= n; s.StandIns /= n; s.Pieces /= n;
        s.Hits = _collision.Hits;
        s.NeverShown = _pending.Count;
        if (Now.Scenario == Scenario.BuildAndBreak) s.MemoryAfter = Memory();
        var world = _worker.Finish();
        s.WorldPrint = world.Fingerprint();
        if (Now.Arrives) s.ListPrint = "none";
        else
        {
            s.ListPrint = _lists[Now.Scenario].Print;
            if (_nextUpdate != _changes.Updates.Count) s.Problems.Add($"Only {_nextUpdate} of {_changes.Updates.Count} updates were played.");
            if (s.WorldPrint != _lists[Now.Scenario].World) s.Problems.Add("The list led to another world than it should.");
        }
        var shown = new ShownWorld(world);
        _pieces.Report(shown);
        _arena.Ground.Report(shown, s.Problems);
        _crowd.Report(shown, s.Problems);
        _collision.Report(world, s.Problems);
        s.Problems.AddRange(shown.Problems());
    }

    /// <summary>
    /// Seconds a shot plays, settling included. The fall and the arrival are over in a moment, so they are measured for as
    /// long as in the engine's program. A shorter --seconds shortens them too.
    /// </summary>
    private float Length(Scenario scenario, bool arrives) =>
        arrives ? Settle + Math.Min(_seconds, ArrivalSeconds)
        : scenario == Scenario.BuildAndBreak ? BreakSeconds
        : Settle + (scenario == Scenario.AllAtOnce ? Math.Min(_seconds, FallSeconds) : _seconds);

    private string? WhyInvalid()
    {
        if (DisplayServer.GetName() == "headless") return "nothing was drawn";
        if (RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu) return "this computer drew it without a graphics card";
        if (GetViewport().GetVisibleRect().Size != new Vector2(1920, 1080)) return "the picture was not 1920 x 1080";
        if (_pictures != null) return "saving pictures slows the run down";
        if (OS.GetCmdlineUserArgs().Contains("--no-warmup")) return "it was not warmed up, so the first changes also pay for .NET compiling the code";
        if (_runs < 5 || _seconds < 15) return "a short run is only a check that the test works";
        if (_samples.Any(s => s.LostFocus)) return "another window took over during the test, so please run it again";
        return null;
    }

    private void Finish()
    {
        _stage = Stage.Done;
        var memory = OS.GetMemoryInfo();
        var facts = new[]
        {
            $"Graphics card: {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterApiVersion()})",
            $"Processor: {OS.GetProcessorName()}, {OS.GetProcessorCount()} threads",
            $"Memory: {memory["physical"].AsInt64() / 1073741824.0:F0} GB. System: {OS.GetName()} {OS.GetVersion()}",
            $"Godot {Engine.GetVersionInfo()["string"]}, {(OS.IsDebugBuild() ? "debug" : "release")} build, {GetViewport().GetVisibleRect().Size} picture, 2x MSAA",
            $"Each shot: {_seconds} s after {Settle} s to settle (All at once {Math.Min(_seconds, FallSeconds)} s, Arrival {Math.Min(_seconds, ArrivalSeconds)} s, Build and break {BreakSeconds - Settle} s). Battle seed {BattleSeed}, change seed {ChangeList.Seed}. Focus lost {_focusLosses} time(s).",
        };
        string text = ChangingResults.Report(_samples, WhyInvalid(), facts);
        GD.Print(text);
        Directory.CreateDirectory(_outDir);
        string stem = Path.Combine(_outDir, "godot-changes-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        File.WriteAllText(stem + ".txt", text);
        File.WriteAllText(stem + ".csv", ChangingResults.Csv(_samples));
        File.WriteAllText(stem + "-frames.csv", ChangingResults.FramesCsv(_samples));
        if (OS.GetCmdlineUserArgs().Contains("--quit")) { GetTree().Quit(); return; }
        _hud.Text = $"Finished.\nResults saved in {_outDir}\nPress Esc to close.";
    }
}
