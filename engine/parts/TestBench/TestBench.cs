using System.Globalization;
using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

/// <summary>
/// Plays the Godot stress test's battle to the engine, with the same rounds, cameras and timing,
/// records every frame and writes the report.
/// </summary>
[EnginePart(PartSlot.FrameSource)]
public sealed class TestBench : IFrameSource
{
    private enum Kind { Warmup, Measured, Pictures, Look }

    /// <summary>One round through the three shots.</summary>
    private sealed record Round(Kind Kind, string Mode, int Run, RenderSettings Settings);

    internal static readonly string[] Shots = ["In the fight", "Pulled back", "War view"];
    private const float Settle = 1.5f, WarmupSeconds = 2.5f, Opening = 14, LongestStep = 0.1f;
    /// <summary>Pictures use this clock instead of the real one, so they repeat exactly on any computer.</summary>
    private const float PictureStep = 1 / 60f, PictureLead = 0.5f;

    private Options _options = new();
    private FrameSourceSetup _setup = null!;
    private readonly List<GodotReport> _godot = [];
    private readonly List<string> _facts = [];
    private readonly List<Round> _rounds = [];
    private readonly List<Sample> _samples = [];
    /// <summary>Where each frame's numbers go once they arrive. Null for frames that don't count.</summary>
    private readonly Queue<Sample?> _waiting = new();
    private Sample? _sample, _lastFrameSample;
    private int _unreported;

    private BattleView _view = null!;
    private int _round = -1, _shot;
    private float _shotTime;
    private bool _newShot = true;
    private Vector3 _camera;
    private string _hud = "", _stem = "";
    private string? _finished;

    public SceneAssets Load(FrameSourceSetup setup)
    {
        _setup = setup;
        _options = Options.Parse(setup.Args);
        _godot.Add(GodotReport.BuiltIn());
        _godot.AddRange(_options.Godot.SelectMany(GodotReport.Load));
        _stem = Path.Combine(_options.Out, "engine-test-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
        PlanRounds();

        var battle = new Battle(_options.Players, _options.Squads);
        _view = new BattleView(battle);
        var scene = Scene.Build(battle);
        _facts.AddRange(setup.Facts);
        _facts.Add($"Crowd: {battle.Players} players and {battle.Squads} squads of {Battle.SquadSize}, {battle.Count} characters");
        _facts.Add($"Models: {Describe(scene.PlayerBody)}; {Describe(scene.SoldierBody)}; {Describe(scene.StandInBody)}");
        _facts.Add(string.Create(CultureInfo.InvariantCulture, $"Each shot: {_options.Seconds} s after {Settle} s to settle. Seed {Battle.Seed}."));
        return scene;

        static string Describe(BodyAsset b) => $"{b.Name} {b.Triangles} triangles in {b.Parts.Count} part(s), {b.Skeleton.Count} bones";
    }

    private void PlanRounds()
    {
        var designed = new RenderSettings();
        var everyone = designed with { EveryoneAnimated = true };
        if (_options.Shot is { } shot)
        {
            _shot = shot;
            _rounds.Add(new Round(Kind.Look, "Look", 1, _options.Look));
            return;
        }
        // The warm-up shows everything once, so first-use loading isn't measured.
        if (_options.Warmup && _options.Mode != "pictures")
        {
            _rounds.Add(new Round(Kind.Warmup, "", 0, designed));
            if (_options.Plays("worst")) _rounds.Add(new Round(Kind.Warmup, "", 0, everyone));
        }
        for (int run = 1; run <= _options.Runs; run++)
        {
            // The two modes take turns, so heat builds up evenly across both.
            if (_options.Plays("designed")) _rounds.Add(new Round(Kind.Measured, Report.Designed, run, designed));
            if (_options.Plays("worst")) _rounds.Add(new Round(Kind.Measured, Report.Everyone, run, everyone));
        }
        if (_options.Plays("costs"))
        {
            _rounds.Add(new Round(Kind.Measured, "As designed, no spells", 1, designed with { Spells = false }));
            _rounds.Add(new Round(Kind.Measured, "As designed, no shadows", 1, designed with { Shadows = false }));
            _rounds.Add(new Round(Kind.Measured, "As designed, no outlines", 1, designed with { Outlines = false }));
            _rounds.Add(new Round(Kind.Measured, "Empty battlefield", 1, designed with { Spells = false, People = false }));
        }
        // Saving a picture is slow, so it never happens in a measured round.
        if (_options.Plays("pictures"))
        {
            _rounds.Add(new Round(Kind.Pictures, Report.Designed, 1, designed));
            _rounds.Add(new Round(Kind.Pictures, Report.Everyone, 1, everyone));
        }
    }

    public FrameView? Next(in FrameInput input)
    {
        // This is how long the clock says the last frame took.
        if (_lastFrameSample != null) _lastFrameSample.ClockMs += input.Delta * 1000.0;
        _lastFrameSample = null;
        if (_finished != null) return AfterTheEnd();

        bool restarted = false;
        if (_newShot)
        {
            _newShot = false;
            restarted = BeginShot();
        }
        var round = _rounds[_round];
        string? picture = null;
        if (round.Kind == Kind.Pictures)
        {
            Advance(PictureStep);
            if (_shotTime > PictureMoment)
            {
                picture = Path.Combine(_stem + "-pictures", $"{round.Mode}-{Shots[_shot]}.png".Replace(' ', '-'));
                Directory.CreateDirectory(Path.GetDirectoryName(picture)!);
            }
        }
        // A long stall must not turn into a burst of catch-up work.
        else Advance(Math.Min(input.Delta, LongestStep));

        if (_sample == null && (round.Kind == Kind.Look || round.Kind == Kind.Measured && _shotTime >= Settle))
            _samples.Add(_sample = new Sample(round.Mode, Shots[_shot], round.Run));
        var frame = _view.Frame(round.Settings, Camera(), _hud, restarted, picture);
        if (round.Kind != Kind.Look && (_shotTime >= ShotLength(round.Kind) || picture != null)) EndShot();
        Expect(_sample);
        return frame;
    }

    /// <summary>The middle of the measured part, as in the Godot test.</summary>
    private float PictureMoment => Settle + _options.Seconds / 2;
    private float ShotLength(Kind kind) => Settle + (kind == Kind.Warmup ? WarmupSeconds : _options.Seconds);

    /// <summary>Notes where this frame's numbers go. They arrive a few frames late, but in order.</summary>
    private void Expect(Sample? sample)
    {
        _waiting.Enqueue(sample);
        _lastFrameSample = sample;
        if (sample != null) _unreported++;
    }

    private bool BeginShot()
    {
        bool newRound = _round < 0 || _shot == Shots.Length;
        if (newRound)
        {
            _round++;
            if (_rounds[_round].Kind != Kind.Look) _shot = 0;
            _view.Restart(new Battle(_options.Players, _options.Squads), Opening);
        }
        // The rest of a pictured shot still has to pass, so the next one starts at its usual point of the battle.
        else if (_rounds[_round].Kind == Kind.Pictures) Skip(ShotLength(Kind.Pictures));
        var round = _rounds[_round];
        _shotTime = 0;
        _hud = round.Kind switch
        {
            Kind.Look => Shots[_shot],
            Kind.Warmup => "Warming up",
            _ => $"{round.Mode}, run {round.Run}: {Shots[_shot]}",
        };
        if (round.Kind != Kind.Look) _hud += $"\nStep {_round + 1} of {_rounds.Count}. Please leave the PC alone until it finishes. Esc quits.";

        // Nobody needs to see how a look or a picture gets to its moment, only that it gets there the same way.
        float skipTo = round.Kind switch { Kind.Look => _options.At, Kind.Pictures => PictureMoment - PictureLead, _ => 0 };
        if (round.Kind == Kind.Look) Skip(_shot * ShotLength(Kind.Look));
        _shotTime = 0;
        Skip(skipTo);
        return newRound || skipTo > 0;
    }

    private void Skip(float until)
    {
        while (_shotTime < until - PictureStep / 2) Advance(PictureStep);
    }

    private void EndShot()
    {
        _sample = null;
        _newShot = true;
        _shot++;
        if (_shot == Shots.Length && _round + 1 == _rounds.Count) _finished = "";
    }

    private void Advance(float step)
    {
        _view.Advance(step);
        var (target, from) = View();
        // Pulled along a fifth of the way each frame, as in the Godot test.
        _camera = _shotTime == 0 ? from : Vector3.Lerp(_camera, from, 0.2f);
        _target = target;
        _shotTime += step;
    }

    private Vector3 _target;
    private CameraView Camera() => new(_camera, _target);

    private (Vector3 Target, Vector3 From) View()
    {
        float sway = MathF.Sin(_shotTime * 0.35f) * 0.5f;
        var who = _view.Position(0);
        // The followed player roams, so stay with them but keep the melee ahead.
        var (target, back, up) = _shot switch
        {
            0 => (who + new Vector3(0, 1.5f, 0), 4.5f, 1.6f),
            1 => (new Vector3(who.X * 0.5f, 0, 0), 26f, 13f),
            _ => (Vector3.Zero, 52f, 34f),
        };
        return (target, target + new Vector3(MathF.Sin(sway) * back, up, -MathF.Cos(sway) * back));
    }

    public void OnStats(FrameStats stats)
    {
        if (_waiting.Dequeue() is not { } sample) return;
        sample.Add(stats);
        _unreported--;
    }

    /// <summary>Waits for the last numbers, writes the report, then shows the answer until someone presses Esc.</summary>
    private FrameView? AfterTheEnd()
    {
        if (_finished == "" && _unreported == 0) _finished = Finish();
        if (_finished != "")
        {
            if (_options.Quit) return null;
            _hud = _finished!;
            Thread.Sleep(30); // Nothing moves any more, so let the computer rest.
        }
        Expect(null);
        _view.Hold();
        return _view.Frame(_rounds[^1].Settings, Camera(), _hud, false, null);
    }

    private string? WhyInvalid()
    {
        if (_setup.SoftwareGpu) return "this computer drew it without a graphics card";
        if (_setup.Facts.Any(f => f.StartsWith("Parts:") && f.Contains("StandIn"))) return "some parts were plain stand-ins";
        if (_options.Players != 80 || _options.Squads != 48) return "the crowd was not 80 players and 48 squads";
        if (_setup.PictureWidth != 1920 || _setup.PictureHeight != 1080) return "the picture was not 1920 x 1080";
        if (_options.Runs < 3 || _options.Seconds < 5) return "a short run is only a check that the test works";
        double real = _samples.Sum(s => s.FrameMs.Sum()), clock = _samples.Sum(s => s.ClockMs);
        if (Math.Abs(clock - real) > real * 0.05) return "the battle did not run on the real clock, as with --headless or --step";
        if (_samples.Any(s => s.LostFocus)) return "another window took over during the test, so please run it again";
        return null;
    }

    private string Finish()
    {
        if (_samples.Count == 0)
        {
            Console.WriteLine($"Pictures saved in {_stem}-pictures");
            return $"Finished. Pictures saved in {_options.Out}\nPress Esc to close.";
        }
        string? invalid = WhyInvalid();
        string text = Report.Text(_samples, _godot, invalid, _facts);
        Console.WriteLine(text);
        Directory.CreateDirectory(_options.Out);
        File.WriteAllText(_stem + ".txt", text);
        File.WriteAllText(_stem + ".csv", Report.Csv(_samples));
        File.WriteAllText(_stem + "-frames.csv", Report.FramesCsv(_samples));
        return $"Finished. {Report.Verdict([.. _samples.Select(s => s.Summary)], _godot, invalid)}\nResults saved in {_options.Out}\nPress Esc to close.";
    }

    public void Dispose()
    {
        if (_finished is not (null or "")) return;
        if (_options.Shot == null) Console.WriteLine("Stopped before the end, so there is no report.");
        else if (_samples.Count > 0 && _samples[0].Frames > 0) Console.Write(Report.Tables(_samples));
    }
}
