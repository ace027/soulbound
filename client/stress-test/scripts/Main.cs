using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace Soulbound.StressTest;

/// <summary>Plays the same battle several times and records every frame.</summary>
public partial class Main : Node3D
{
    private sealed record Pass(string Mode, int Run, bool Tuned, bool AllFull, bool Effects = true, bool Shadows = true, bool Outlines = true, bool People = true, bool Warmup = false);

    private static readonly string[] Shots = { "In the fight", "Pulled back", "War view" };
    private const int Seed = 20261226;
    private const float Settle = 1.5f, Opening = 14f;

    private readonly List<Pass> _passes = new();
    private readonly List<Sample> _samples = new();
    private readonly Stopwatch _clock = new(), _script = new();

    private int _players = 80, _squads = 48, _runs = 5;
    private float _shotSeconds = 8;
    private string? _pictures;
    private string _outDir = "";

    private Battle _battle = null!;
    // The version now playing, and both versions. One is null when only the other was asked for.
    private ICrowd _crowd = null!;
    private IEffects _effects = null!;
    private Crowd? _firstCrowd;
    private Effects? _firstEffects;
    private TunedCrowd? _tunedCrowd;
    private TunedEffects? _tunedEffects;
    private Arena _arena = null!;
    private Camera3D _camera = null!;
    private Label _hud = null!;
    private int _pass = -1, _shot, _focusLosses;
    private float _shotTime, _time;
    private double _lastFrame, _logicMs;
    private Sample? _sample;
    private bool _done, _pictureTaken;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        string? Arg(string name) => args.FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..];
        int Int(string name, int fallback) => Arg(name) is { } v ? int.Parse(v, CultureInfo.InvariantCulture) : fallback;
        _players = Math.Max(1, Int("--players", _players));
        _squads = Int("--squads", _squads);
        _runs = Int("--runs", _runs);
        _shotSeconds = Arg("--seconds") is { } sec ? float.Parse(sec, CultureInfo.InvariantCulture) : _shotSeconds;
        _pictures = Arg("--pictures");
        string mode = Arg("--mode") ?? "all";
        _outDir = Arg("--out") ?? DefaultFolder();

        // The warm-up shows everything once, so first-use loading isn't measured.
        bool warm = !args.Contains("--no-warmup");
        string version = Arg("--version") ?? "both";
        var versions = version switch
        {
            "original" => new[] { false },
            "tuned" => new[] { true },
            _ => new[] { false, true },
        };
        foreach (bool t in versions)
        {
            if (warm) _passes.Add(new Pass("Warm-up", 0, t, false, Warmup: true));
            if (warm && mode is ("all" or "worst")) _passes.Add(new Pass("Warm-up", 0, t, true, Warmup: true));
        }
        for (int r = 1; r <= _runs; r++)
            // Versions and modes take turns, so heat builds up evenly across all of them.
            foreach (bool t in versions)
            {
                if (mode is "all" or "designed") _passes.Add(new Pass(Results.Name(Results.Designed, t), r, t, false));
                if (mode is "all" or "worst") _passes.Add(new Pass(Results.Name(Results.Worst, t), r, t, true));
            }
        if (mode is "all" or "costs")
        {
            // What costs the most, in the newest version asked for.
            bool t = versions[^1];
            _passes.Add(new Pass(Results.Name("As designed, no spells", t), 1, t, false, Effects: false));
            _passes.Add(new Pass(Results.Name("As designed, no shadows", t), 1, t, false, Shadows: false));
            _passes.Add(new Pass(Results.Name("As designed, no outlines", t), 1, t, false, Outlines: false));
            _passes.Add(new Pass("Empty battlefield", 1, t, false, Effects: false, People: false));
        }

        _battle = new Battle(_players, _squads, Seed);
        var detail = Arena.DetailTextures(8, 1024);
        _arena = new Arena();
        AddChild(_arena);
        _arena.Build(detail[0]);
        if (versions.Contains(false))
        {
            AddChild(_firstCrowd = new Crowd());
            _firstCrowd.Build(_battle, detail);
            AddChild(_firstEffects = new Effects());
        }
        if (versions.Contains(true) && RenderingServer.GetRenderingDevice() is { } device)
        {
            AddChild(_tunedCrowd = new TunedCrowd());
            _tunedCrowd.Build(device, _battle, detail);
            AddChild(_tunedEffects = new TunedEffects());
            _tunedEffects.Build(device);
        }
        else if (versions.Contains(true))
        {
            GD.PushError("The tuned version needs a Vulkan or Direct3D 12 graphics device. Use --version=original without one.");
            _done = true;
            GetTree().Quit(1);
            return;
        }
        _camera = new Camera3D { Fov = 70, Far = 600 };
        AddChild(_camera);
        var layer = new CanvasLayer();
        _hud = new Label { Position = new Vector2(24, 18) };
        _hud.AddThemeFontSizeOverride("font_size", 26);
        _hud.AddThemeConstantOverride("outline_size", 8);
        layer.AddChild(_hud);
        AddChild(layer);

        // Runs before every other node, so the time from here to drawing covers all code and animation.
        ProcessPriority = -1000;
        RenderingServer.FramePreDraw += () => _logicMs = _clock.Elapsed.TotalMilliseconds - _lastFrame;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _clock.Start();
        NextPass();
    }

    private static string DefaultFolder()
    {
        string root = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!;
        return Path.Combine(root, "results");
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

    private void NextPass()
    {
        if (++_pass >= _passes.Count) { Finish(); return; }
        var p = _passes[_pass];
        _battle = new Battle(_players, _squads, Seed);
        while (_battle.Time < Opening) _battle.Tick();
        _battle.Casts.Clear();
        _time = _battle.Time;
        _crowd = p.Tuned ? _tunedCrowd! : _firstCrowd!;
        _effects = p.Tuned ? _tunedEffects! : _firstEffects!;
        _effects.Clear();
        _arena.Sun.ShadowEnabled = p.Shadows;
        _crowd.ShowOutlines(p.Outlines);
        _crowd.Reset(_battle, p.AllFull);
        // The version that isn't playing is hidden and does no work.
        Use(_firstCrowd, p.People && !p.Tuned);
        Use(_tunedCrowd, p.People && p.Tuned);
        Use(_firstEffects, p.Effects && !p.Tuned);
        Use(_tunedEffects, p.Effects && p.Tuned);
        BeginShot(0);
    }

    private static void Use(Node3D? version, bool on)
    {
        if (version == null) return;
        version.Visible = on;
        version.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    }

    private void BeginShot(int shot)
    {
        _shot = shot;
        _shotTime = 0;
        _sample = null;
        _pictureTaken = false;
        var p = _passes[_pass];
        _hud.Text = p.Warmup ? "Warming up" : $"{p.Mode}, run {p.Run}: {Shots[shot]}";
        _hud.Text += $"\nStep {_pass + 1} of {_passes.Count}. Please leave the PC alone until it finishes. Esc quits.";
    }

    public override void _Process(double delta)
    {
        if (_done) return;
        double now = _clock.Elapsed.TotalMilliseconds, frame = now - _lastFrame;
        _lastFrame = now;
        var p = _passes[_pass];
        if (_sample != null) Record(_sample, frame);

        _script.Restart();
        // A long stall must not turn into a burst of catch-up work.
        float step = (float)Math.Min(delta, 0.1);
        _time += step;
        while (_battle.Time < _time) _battle.Tick();
        float blend = Mathf.Clamp(1 - (_battle.Time - _time) / Battle.Step, 0, 1);
        // Everyone is shown one update late, so there are always two updates to blend between.
        float shown = _time - Battle.Step;
        PlaceCamera(blend);
        if (p.People) _crowd.Advance(shown, blend, step, _camera);
        if (p.Effects)
        {
            foreach (var c in _battle.Casts) _effects.Launch(c, shown);
            _effects.Advance(shown);
        }
        _battle.Casts.Clear();
        _script.Stop();

        _shotTime += step;
        if (_sample == null && _shotTime >= Settle && !p.Warmup)
        {
            _sample = new Sample { Mode = p.Mode, Shot = Shots[_shot], Run = p.Run };
            _samples.Add(_sample);
        }
        if (_pictures != null && !_pictureTaken && !p.Warmup && _shotTime > Settle + _shotSeconds / 2)
        {
            _pictureTaken = true;
            Directory.CreateDirectory(_pictures);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_pictures, $"{p.Mode}-{p.Run}-{Shots[_shot]}.png".Replace(": ", "-").Replace(' ', '-')));
        }
        if (_shotTime < Settle + (p.Warmup ? 2.5f : _shotSeconds)) return;
        Close(_sample);
        if (_shot + 1 < Shots.Length) BeginShot(_shot + 1);
        else NextPass();
    }

    private void Record(Sample s, double frame)
    {
        var view = GetViewport().GetViewportRid();
        s.FrameMs.Add(frame);
        s.ScriptMs.Add(_script.Elapsed.TotalMilliseconds);
        s.LogicMs.Add(_logicMs);
        s.DrawCpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(view) + RenderingServer.GetFrameSetupTimeCpu());
        s.GpuMs.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(view));
        s.DrawCalls += Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
        s.Triangles += Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame);
        s.FullBodies += _passes[_pass].People ? _crowd.FullBodies : 0;
        s.StandIns += _passes[_pass].People ? _crowd.StandIns : 0;
        s.Spells += _passes[_pass].Effects ? _effects.Active : 0;
    }

    private static void Close(Sample? s)
    {
        if (s == null) return;
        int n = Math.Max(1, s.FrameMs.Count);
        s.DrawCalls /= n; s.Triangles /= n; s.FullBodies /= n; s.StandIns /= n; s.Spells /= n;
    }

    private void PlaceCamera(float blend)
    {
        float sway = MathF.Sin(_shotTime * 0.35f) * 0.5f;
        var who = _battle.Prev[0].Lerp(_battle.Now[0], blend);
        // The followed player roams, so stay with them but keep the melee ahead.
        var (target, back, up) = _shot switch
        {
            0 => (who + new Vector3(0, 1.5f, 0), 4.5f, 1.6f),
            1 => (new Vector3(who.X * 0.5f, 0, 0), 26f, 13f),
            _ => (Vector3.Zero, 52f, 34f),
        };
        var from = target + new Vector3(MathF.Sin(sway) * back, up, -MathF.Cos(sway) * back);
        _camera.Position = _shotTime == 0 ? from : _camera.Position.Lerp(from, 0.2f);
        _camera.LookAt(target, Vector3.Up);
    }

    private string? WhyInvalid()
    {
        if (DisplayServer.GetName() == "headless") return "nothing was drawn";
        if (RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.Cpu) return "this computer drew it without a graphics card";
        if (_players != 80 || _squads != 48) return "the crowd was not 80 players and 48 squads";
        if (GetViewport().GetVisibleRect().Size != new Vector2(1920, 1080)) return "the picture was not 1920 x 1080";
        if (_runs < 3 || _shotSeconds < 5) return "a short run is only a check that the test works";
        if (_samples.Any(s => s.LostFocus)) return "another window took over during the test, so please run it again";
        return null;
    }

    private void Finish()
    {
        _done = true;
        string? invalid = WhyInvalid();
        var memory = OS.GetMemoryInfo();
        var facts = new[]
        {
            $"Graphics card: {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterApiVersion()})",
            $"Processor: {OS.GetProcessorName()}, {OS.GetProcessorCount()} threads",
            $"Memory: {memory["physical"].AsInt64() / 1073741824.0:F0} GB. System: {OS.GetName()} {OS.GetVersion()}",
            $"Godot {Engine.GetVersionInfo()["string"]}, {(OS.IsDebugBuild() ? "debug" : "release")} build, {GetViewport().GetVisibleRect().Size} picture, 2x MSAA",
            $"Crowd: {_players} players and {_squads} squads of {Battle.SquadSize}, {_players + _squads * Battle.SquadSize} characters",
            $"Models: {_firstCrowd?.MeshSummary ?? "as in the original version"}",
            $"Tuned version: {_tunedCrowd?.MeshSummary ?? "not run"}",
            $"Each shot: {_shotSeconds} s after {Settle} s to settle. Seed {Seed}. Focus lost {_focusLosses} time(s).",
        };
        string text = Results.Report(_samples, invalid, facts);
        GD.Print(text);
        Directory.CreateDirectory(_outDir);
        string stem = Path.Combine(_outDir, "stress-test-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        File.WriteAllText(stem + ".txt", text);
        File.WriteAllText(stem + ".csv", Results.Csv(_samples));
        if (OS.GetCmdlineUserArgs().Contains("--quit")) { GetTree().Quit(); return; }
        _hud.Text = $"Finished. {Results.Verdict(_samples, invalid)}\nResults saved in {_outDir}\nPress Esc to close.";
    }
}
