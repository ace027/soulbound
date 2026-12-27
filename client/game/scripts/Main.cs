using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Step one of the vertical slice: one Human, a patch of the Sunfields, Dire Boars, and Parry to earn.
/// Test modes, after "--" on the command line: "--play=SECONDS" lets the bot play and prints a report; "--shots=FOLDER" saves pictures; "--model=FOLDER" saves close pictures of the Human from all sides; "--controls" presses every key and button and says what happened. "--careless" makes the bot forget to guard.
/// </summary>
public partial class Main : Node3D
{
    private static readonly Vector3[] Herd = [new(-15, 0, 25), new(13, 0, 31), new(27, 0, 11), new(-31, 0, 6), new(2, 0, 53), new(-24, 0, -30), new(22, 0, -34)];
    private readonly List<Boar> _boars = [];
    private World _world = null!;
    private Player _player = null!;
    private CameraRig _camera = null!;
    private Effects _effects = null!;
    private Hud _hud = null!;
    private LiveCombat _fight = null!;
    private float _fallen = -1;
    private Bot? _bot;
    private string? _shots, _turntable, _tour;
    private bool _tryControls, _held, _inTown;
    private double _playFor, _played;
    private readonly List<double> _frames = [];
    private int _fights, _won, _falls;
    private readonly Dictionary<BlowOutcome, int> _blows = new();

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--play=")) { _playFor = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture); _bot = new Bot(7, OS.GetCmdlineUserArgs().Contains("--careless")); }
            if (arg == "--controls") _tryControls = true;
            if (arg.StartsWith("--shots=")) _shots = arg[8..];
            if (arg.StartsWith("--model=")) _shots = _turntable = arg[8..];
            if (arg.StartsWith("--tour=")) _tour = arg[7..];
            if (arg == "--walk") _tour = "";
        }
        var content = ContentSet.Load(DataFolder());
        var life = LifeEngine.Create(content, content.Races["human"], 0); life.CurrentRegion = "sunfields";
        _fight = new LiveCombat(content, life, content.Regions["sunfields"], new Random(_bot is null && _shots is null ? System.Environment.TickCount : 7));

        AddChild(_world = new World { Days = content.Config.Assumed.LiveWorld }); AddChild(_effects = new Effects()); AddChild(_player = new Player()); AddChild(_camera = new CameraRig());
        _player.Setup(_world, _fight, _effects); _player.Place(new Vector3(1, 0, 8.6f), 0.1f); _player.Boars = _boars; _player.Struck += OnStruck;
        for (var i = 0; i < Herd.Length; i++)
        {
            var boar = new Boar { Attacked = OnAttacked }; AddChild(boar);
            boar.Setup(_world, _fight, _effects, _player, _world.Clear(Herd[i], 1.2f), (ulong)i + 1); _boars.Add(boar);
        }
        _camera.Yaw = 0.1f; _camera.Snap(_player.Position);
        AddChild(_hud = new Hud()); _hud.Setup(content, life, Portrait());
        if (_tryControls) { _held = true; TryControls(); }
        else if (_bot is null && _shots is null && _tour is null) Hold(true);
        else DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if (_turntable is not null) TakeTurntable(); else if (_shots is not null) TakeShots();
        if (_tour is "") Tour.Walk(this, _world, _player, _boars); else if (_tour is not null) Tour.Take(this, _world, _camera, _hud, _tour);
    }

    /// <summary>The game's data: next to the program in a finished build, in the repository while developing.</summary>
    private static string DataFolder()
    {
        var beside = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "data");
        return File.Exists(Path.Combine(beside, "config.json")) ? beside : ProjectSettings.GlobalizePath("res://../../data");
    }

    public override void _Process(double delta)
    {
        if (_shots is null && _tour is null) Tick((float)Math.Min(delta, 0.05), _bot is null ? Read() : _bot.Think(_player, _boars, _fight));
        if (_bot is null || _shots is not null) return;
        _played += delta; if (_played > 3) _frames.Add(delta);
        if (_played >= _playFor) { Report(); GetTree().Quit(); }
    }

    private void Tick(float dt, Intent want)
    {
        _player.Step(dt, want);
        foreach (var b in _boars) b.Step(dt);
        if (_fight.Advance(dt) is { } end) OnFightOver(end);
        if (_fallen >= 0) StepFall(dt);
        var inTown = World.InTown(_player.Position); if (inTown && !_inTown) _hud.Notice("place.sunfields_town"); _inTown = inTown;
        var foe = Focus();
        _camera.Follow(dt, _world, _player.Position, foe?.Position, _effects.Shake);
        if (_bot is not null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
        RenderingServer.GlobalShaderParameterSet("walker", _player.Position);
        _hud.Refresh(dt, _fight, foe);
    }

    private Boar? Focus()
    {
        Boar? best = null; var near = 16f;
        foreach (var b in _boars) if (b.Angry && b.Position.DistanceTo(_player.Position) < near) { near = b.Position.DistanceTo(_player.Position); best = b; }
        return best;
    }

    // ---- what happens in a fight -------------------------------------------------

    private void OnStruck(Boar boar, double damage, int step)
    {
        var at = boar.Position + Vector3.Up * 0.95f - (boar.Position - _player.Position).Normalized() * 0.5f; var heavy = step == 2;
        boar.Hurt(_player.Position, step);
        _effects.Sparks(at, _player.Facing, heavy ? new Color("ffd98a") : new Color("bdf0ff"), heavy ? 18 : 10, heavy ? 8 : 6); _effects.Ring(at, heavy ? 1.0f : 0.6f, heavy ? new Color("ffcf6a") : new Color("9fe6ff"), 0.22f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", heavy ? new Color("ffd56b") : Colors.White, heavy ? 1.15f : 0.9f); _effects.Shake = Math.Max(_effects.Shake, heavy ? 0.75f : 0.4f);
    }

    private void OnAttacked(Boar boar, Blow blow)
    {
        _blows[blow.Outcome] = _blows.GetValueOrDefault(blow.Outcome) + 1;
        if (blow.Outcome == BlowOutcome.Missed) return;
        _player.Take(blow, boar.Position);
        var at = _player.Position + Vector3.Up * 1.1f + boar.Facing * -0.45f; var over = _player.Position + Vector3.Up * 1.9f;
        switch (blow.Outcome)
        {
            case BlowOutcome.Parried: _effects.Ring(at, 1.7f, new Color("ffd56b"), 0.38f); _effects.Sparks(at, -boar.Facing, new Color("ffe9a8"), 26, 9); _effects.Number(over, _hud.Word(blow.Staggers ? "parried" : "stopped"), new Color("ffd56b"), 0.5f); _effects.Shake = 0.7f; break;
            case BlowOutcome.Blocked: _effects.Ring(at, 0.8f, new Color("a9c4ff"), 0.22f); _effects.Sparks(at, -boar.Facing, new Color("cfe0ff"), 10, 5); _effects.Number(over, $"-{Math.Max(1, blow.Damage):0}", new Color("ff9d7a"), 0.7f); _effects.Shake = 0.5f; break;
            case BlowOutcome.Hit: _effects.Ring(at, 0.9f, new Color("ff6a4a"), 0.25f); _effects.Number(over, $"-{Math.Max(1, blow.Damage):0}", new Color("ff5a4a"), 1); _effects.Shake = 0.95f; break;
            case BlowOutcome.PerfectDodge: _effects.Ring(at, 1.2f, new Color("9fe6ff"), 0.35f); _effects.Number(over, _hud.Word("perfect_dodge"), new Color("9fe6ff"), 0.5f); break;
            case BlowOutcome.Dodged: _effects.Number(over, _hud.Word("dodged"), new Color("d5def2"), 0.45f); break;
        }
    }

    private void OnFightOver(EncounterSummary end)
    {
        _fights++; if (end.Kills > 0) _won++;
        if (end.LevelsGained > 0) { _hud.Notice("level_up", _fight.Life.LifeLevel); _effects.Ring(_player.Position + Vector3.Up, 2.0f, new Color("ffd56b"), 0.8f, 0); }
        foreach (var skill in end.NewSkills) { _hud.Earned(skill); GD.Print($"Earned {skill} after {_fights} fights, {_fight.Life.Counter(Counters.BlocksMade):0} blocks, {_fight.Time:0} seconds."); }
        if (_fight.Fallen) { _fallen = 0; _falls++; }
    }

    /// <summary>No death in this step: the screen darkens and the player gets up at the shrine, whole again.</summary>
    private void StepFall(float dt)
    {
        var before = _fallen; _fallen += dt;
        _hud.Veil(Mathf.Clamp(Mathf.Min((_fallen - 1.2f) * 1.2f, (5.0f - _fallen) * 1.1f), 0, 1));
        if (before < 3.4f && _fallen >= 3.4f)
        {
            _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
            _player.Place(new Vector3(1, 0, 8.6f), 0.1f); _player.Rise(); _camera.Yaw = 0.1f; _camera.Snap(_player.Position);
            foreach (var b in _boars) b.Forget();
        }
        if (_fallen > 5.2f) { _fallen = -1; _hud.Veil(0); }
    }

    // ---- controls ------------------------------------------------------------------

    private bool _attack, _dodge, _jump;

    private void Hold(bool held) { _held = held; Input.MouseMode = held ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; }

    private Intent Read()
    {
        var x = Axis(Key.D, Key.A, JoyAxis.LeftX); var y = Axis(Key.W, Key.S, JoyAxis.LeftY, -1);
        var look = new Vector2(Stick(JoyAxis.RightX), Stick(JoyAxis.RightY)); if (look != Vector2.Zero) _camera.Turn(look * 0.045f);
        var want = new Intent
        {
            Move = _camera.Forward * y + _camera.Right * x, Attack = _attack, Dodge = _dodge, Jump = _jump, Sprint = Input.IsKeyPressed(Key.Shift) || Input.IsJoyButtonPressed(0, JoyButton.LeftStick),
            Guard = _held && Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder),
        };
        _attack = _dodge = _jump = false;
        return want;
    }

    private static float Stick(JoyAxis axis) { var v = Input.GetJoyAxis(0, axis); return Math.Abs(v) < 0.18f ? 0 : v; }
    private static float Axis(Key plus, Key minus, JoyAxis stick, float sign = 1) => Math.Clamp((Input.IsPhysicalKeyPressed(plus) ? 1 : 0) - (Input.IsPhysicalKeyPressed(minus) ? 1 : 0) + Stick(stick) * sign, -1, 1);

    public override void _UnhandledInput(InputEvent e)
    {
        if (_bot is not null || _shots is not null || _tour is not null) return;
        switch (e)
        {
            case InputEventMouseMotion m when _held: _camera.Turn(m.Relative * 0.0026f); break;
            case InputEventMouseButton { Pressed: true } b:
                if (!_held) { Hold(true); break; }
                if (b.ButtonIndex == MouseButton.Left) _attack = true;
                if (b.ButtonIndex == MouseButton.WheelUp) _camera.Zoom(-0.4f);
                if (b.ButtonIndex == MouseButton.WheelDown) _camera.Zoom(0.4f);
                break;
            case InputEventKey { Pressed: true, Echo: false } k:
                if (k.PhysicalKeycode == Key.Space) _jump = true;
                if (k.PhysicalKeycode is Key.Q or Key.Ctrl) _dodge = true;
                if (k.PhysicalKeycode == Key.Escape) Hold(!_held);
                break;
            case InputEventJoypadButton { Pressed: true } j:
                if (j.ButtonIndex == JoyButton.X) _attack = true;
                if (j.ButtonIndex == JoyButton.A) _jump = true;
                if (j.ButtonIndex == JoyButton.B) _dodge = true;
                break;
        }
    }

    // ---- pictures and tests ---------------------------------------------------------

    /// <summary>The Human's own face, drawn once for the portrait.</summary>
    private Texture2D Portrait()
    {
        var view = new SubViewport { Size = new Vector2I(256, 256), OwnWorld3D = true, TransparentBg = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        GetTree().CreateTimer(1.5).Timeout += () => view.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;   // one good picture is enough
        AddChild(view);
        var model = GD.Load<PackedScene>("res://models/human.glb").Instantiate<Node3D>(); view.AddChild(model); Look.Dress(model);
        if (model.FindChild("sword*", true, false) is Node3D sword) sword.Visible = false;
        view.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-30, 35, 0) });
        var camera = new Camera3D { Fov = 22 }; view.AddChild(camera); camera.LookAtFromPosition(new Vector3(0.42f, 1.74f, 1.15f), new Vector3(0, 1.70f, 0)); camera.Current = true;
        return view.GetTexture();
    }

    private void Report()
    {
        _frames.Sort(); double At(double share) => _frames.Count == 0 ? 0 : _frames[(int)Math.Min(_frames.Count - 1, _frames.Count * share)] * 1000;
        GD.Print($"Played {_played:0} s: {_fights} fights, {_won} won, {_falls} falls, level {_fight.Life.LifeLevel}, blocks {_fight.Life.Counter(Counters.BlocksMade):0}, skills [{string.Join(", ", _fight.Life.Skills.Keys)}]");
        GD.Print("Blows: " + string.Join(", ", _blows.Select(b => $"{b.Key} {b.Value}")));
        GD.Print($"Frames: {_frames.Count / Math.Max(_frames.Sum(), 1e-9):0} a second on average, median {At(0.5):0.0} ms, slowest 1% {At(0.99):0.0} ms, worst {At(1):0.0} ms, at {GetViewport().GetVisibleRect().Size}, window {DisplayServer.WindowGetSize()}");
    }

    private async void TryControls()
    {
        async System.Threading.Tasks.Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        void Press(Key key, bool down) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down });
        void Click(MouseButton button, bool down) => Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = button, Pressed = down, Position = new Vector2(400, 400) });
        async System.Threading.Tasks.Task<Vector3> Walk(Key key) { var from = _player.Position; Press(key, true); await Wait(0.5); Press(key, false); var moved = _player.Position - from; await Wait(0.4); return moved; }
        await Wait(1); var f = _camera.Forward; var r = _camera.Right;
        var w = await Walk(Key.W); var s = await Walk(Key.S); var d = await Walk(Key.D); var a = await Walk(Key.A);
        GD.Print($"W {w.Dot(f):0.0} forward, S {s.Dot(f):0.0} forward, D {d.Dot(r):0.0} right, A {a.Dot(r):0.0} right");
        Press(Key.Shift, true); w = await Walk(Key.W); Press(Key.Shift, false); GD.Print($"Shift+W {w.Dot(f):0.0} forward");
        var yaw = _camera.Yaw; Input.ParseInputEvent(new InputEventMouseMotion { Relative = new Vector2(100, 0) }); await Wait(0.1); GD.Print($"Mouse right turns the view {Mathf.RadToDeg(_camera.Yaw - yaw):0} degrees, to the {(_camera.Forward.Dot(r) > 0 ? "right" : "left")}");
        var y = _player.Position.Y; Press(Key.Space, true); Press(Key.Space, false); await Wait(0.25); GD.Print($"Space lifts {_player.Position.Y - y:0.0}"); await Wait(1);
        for (var i = 0; i < 3; i++) { Click(MouseButton.Left, true); Click(MouseButton.Left, false); await Wait(0.15); GD.Print($"Click {i + 1}: swing {_fight.CurrentSwing?.Step + 1}"); await Wait(0.32); }
        await Wait(1); Click(MouseButton.Right, true); await Wait(0.2); var guarding = _fight.Guarding; Click(MouseButton.Right, false); await Wait(0.2); GD.Print($"Right button guards {guarding}, let go {_fight.Guarding}");
        Press(Key.Q, true); Press(Key.Q, false); await Wait(0.1); GD.Print($"Q dodges {_fight.Dodging}"); await Wait(0.6);
        GetTree().Quit();
    }

    /// <summary>The Human in the game's own light, near and from all sides, for judging the model.</summary>
    private async void TakeTurntable()
    {
        Directory.CreateDirectory(_turntable!); _hud.Visible = false;
        void Sky(double hour, Weather weather) => _world.Hold = new SkyNow(hour, weather, weather, 1);
        Sky(10, Weather.Clear);
        for (var i = 0; i < 20; i++) { Tick(1 / 60f, new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        var p = _player.Position; var sun = Mathf.DegToRad(20);
        foreach (var (name, turn, height, look, back, fov) in new[] {
            ("face-front", 0f, 1.71f, 1.71f, 1.6f, 21f), ("face-three", 38f, 1.72f, 1.71f, 1.6f, 21f), ("face-side", 90f, 1.72f, 1.71f, 1.6f, 21f), ("face-other", -42f, 1.74f, 1.71f, 1.6f, 21f), ("face-back", 160f, 1.76f, 1.70f, 1.6f, 22f),
            ("body-front", 0f, 1.05f, 0.94f, 5.0f, 25f), ("body-three", 35f, 1.2f, 0.94f, 5.0f, 25f), ("body-side", -90f, 1.05f, 0.94f, 5.0f, 25f), ("body-back", 150f, 1.2f, 0.94f, 5.0f, 25f),
            ("night-face", 38f, 1.72f, 1.71f, 1.6f, 21f), ("night-body", 35f, 1.2f, 0.94f, 5.0f, 25f), ("sunset-body", 35f, 1.2f, 0.94f, 5.0f, 25f), ("rain-body", 35f, 1.2f, 0.94f, 5.0f, 25f) })
        {
            Sky(name.StartsWith("night") ? 23 : name.StartsWith("sunset") ? 18.2 : 10, name.StartsWith("rain") ? Weather.Rain : Weather.Clear);
            // The body turns, not the camera, so every picture has the same sun.
            _player.Rotation = new Vector3(0, sun - Mathf.DegToRad(turn), 0);
            _camera.Look(p + new Vector3(Mathf.Sin(sun), 0, Mathf.Cos(sun)) * back + Vector3.Up * height, p + Vector3.Up * look, fov);
            for (var i = 0; i < 4; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_turntable!, name + ".png"));
        }
        Sky(10, Weather.Clear);
        // Every move at its telling moments, as one sheet.
        var clips = (AnimationPlayer)_player.FindChild("AnimationPlayer", true, false); var tiles = new List<Image>();
        _player.Rotation = new Vector3(0, sun - 0.7f, 0); _camera.Look(p + new Vector3(Mathf.Sin(sun), 0, Mathf.Cos(sun)) * 5.2f + Vector3.Up * 1.3f, p + Vector3.Up * 0.9f, 28);
        foreach (var (clip, at) in new[] { ("walk", 0.12), ("run", 0.0), ("run", 0.15), ("sprint", 0.12), ("jump", 0.2), ("fall", 0.2), ("ready", 0.0), ("swing1", 0.1), ("swing1", 0.21), ("swing2", 0.09), ("swing2", 0.21), ("swing3", 0.21), ("swing3", 0.36), ("guard", 0.0), ("parry", 0.09), ("dodge", 0.16), ("hurt", 0.09), ("rise", 0.0) })
        {
            if (_player.FindChild("sword*", true, false) is Node3D sword) sword.Visible = clip is not ("walk" or "run" or "sprint" or "jump" or "fall" or "rise");
            clips.Play(clip); clips.Seek(at, true); clips.Pause();
            for (var i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var tile = GetViewport().GetTexture().GetImage(); tile.Resize(tile.GetWidth() * 440 / tile.GetHeight(), 440, Image.Interpolation.Lanczos); tiles.Add(tile);
        }
        var size = tiles[0].GetSize(); var sheet = Image.CreateEmpty(size.X * 6, size.Y * 3, false, tiles[0].GetFormat());
        for (var i = 0; i < tiles.Count; i++) sheet.BlitRect(tiles[i], new Rect2I(Vector2I.Zero, size), new Vector2I(i % 6 * size.X, i / 6 * size.Y));
        sheet.SavePng(Path.Combine(_turntable!, "moves.png"));
        GetTree().Quit();
    }

    private async void TakeShots()
    {
        Directory.CreateDirectory(_shots!);
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_shots!, name + ".png")); }
        async System.Threading.Tasks.Task Run(float seconds, Func<Intent> want, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 60f) { Tick(1 / 60f, want()); await Frames(1); } }
        var none = new Intent(); await Frames(30);
        await Run(1, () => none); await Save("1-shrine");
        _hud.Visible = false;
        var p = _player.Position;
        _camera.Look(p + new Vector3(0.75f, 1.62f, 1.9f), p + new Vector3(0, 1.36f, 0), 32); await Save("2-face");
        _camera.Look(p + new Vector3(2.2f, 1.2f, 3.6f), p + new Vector3(0, 0.86f, 0), 34); await Save("3-body");
        _camera.Look(p + new Vector3(-9, 5.5f, -13), p + new Vector3(4, 0.5f, 14), 55); await Save("4-land");
        var b = _boars[1]; _camera.Look(b.Position + b.Facing * 3.4f + b.Facing.Rotated(Vector3.Up, 1.57f) * 3.0f + Vector3.Up * 1.4f, b.Position + Vector3.Up * 0.75f, 38); await Save("5-boar");
        _camera.Release(); _hud.Visible = true;
        await Run(2.2f, () => new Intent { Move = new Vector3(0.12f, 0, 1).Normalized(), Sprint = true }); await Save("6-run");
        _bot = new Bot(7); var bot = _bot; Intent Play() => bot.Think(_player, _boars, _fight);
        await Run(30, Play, () => _boars.Exists(x => x.BlowIn is < 0.35f)); await Save("7-warning");
        await Run(20, Play, () => _blows.GetValueOrDefault(BlowOutcome.Parried) > 0); await Run(0.05f, Play); await Save("8-stopped");
        await Run(60, Play, () => _fight.Life.Counter(Counters.BlocksMade) + _fight.BlocksThisFight >= 12); await Save("8b-hint");
        var hits = 0; _player.Struck += (_, _, step) => { if (step == 2) hits++; };
        await Run(20, Play, () => hits > 0); await Run(0.05f, Play); await Save("9-heavy");
        await Run(600, Play, () => _fight.Life.Skills.ContainsKey("parry")); await Run(1.2f, Play); await Save("10-parry-earned");
        Report(); GetTree().Quit();
    }
}
