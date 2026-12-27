using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The vertical slice so far: one Human, part of the Sunfields, Dire Boars, Parry to earn, and death and rebirth.
/// Test modes, after "--" on the command line: "--play=SECONDS" lets the bot play and prints a report; "--shots=FOLDER" saves pictures; "--controls" presses every key and button and says what happened. "--careless" makes the bot forget to guard. "--rescue" lets a call for help be answered. "--death-shots=FOLDER" saves pictures from a fall to the next life. "--hour=22.5" starts the world at another time of day. "--tour" and "--walk" are explained in <see cref="Tour"/>.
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
    private ContentSet _content = null!;
    private Texture2D _portrait = null!;
    private readonly SoulRecord _soul = new();
    private Random _chance = null!;
    private FallenScreen? _fallen;
    private DriftScreen? _drift;
    private bool _rescue;
    private string? _deathShots;
    private float _idle;
    private Bot? _bot;
    private string? _shots, _tour;
    private bool _tryControls, _held, _inTown;
    private double _playFor, _played;
    private readonly List<double> _frames = [];
    private int _fights, _won, _falls;
    private readonly Dictionary<BlowOutcome, int> _blows = new();

    public override void _Ready()
    {
        double? hour = null;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--play=")) { _playFor = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture); _bot = new Bot(7, OS.GetCmdlineUserArgs().Contains("--careless")); }
            if (arg == "--rescue") _rescue = true;
            if (arg.StartsWith("--death-shots=")) { _deathShots = arg[14..]; _bot = new Bot(7, careless: true); }
            if (arg == "--controls") _tryControls = true;
            if (arg.StartsWith("--shots=")) _shots = arg[8..];
            if (arg.StartsWith("--tour=")) _tour = arg[7..];
            if (arg == "--walk") _tour = "";
            if (arg.StartsWith("--hour=")) hour = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture);
        }
        _content = ContentSet.Load(DataFolder());
        _chance = new Random(_bot is null && _shots is null && _tour is null ? System.Environment.TickCount : 7);
        AddChild(_world = new World { Days = _content.Config.Assumed.LiveWorld, Age = hour is { } h ? WorldClock.AgeAt(_content.Config.Assumed.LiveWorld, h) : 0 }); AddChild(_effects = new Effects()); AddChild(_camera = new CameraRig());
        _portrait = Portrait();
        BeginLife(LifeEngine.Create(_content, _content.Races["human"], 0));
        if (_tryControls) { _held = true; TryControls(); }
        else if (_bot is null && _shots is null && _tour is null) Hold(true);
        else DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if (_shots is not null) TakeShots();
        if (_deathShots is not null) TakeDeathShots();
        if (_tour is "") Tour.Walk(this, _world, _player, _boars); else if (_tour is not null) Tour.Take(this, _world, _camera, _hud, _tour);
    }

    /// <summary>Put a new life into the world at the wayshrine. The creatures are new, but the world itself goes on: its day and weather never start over.</summary>
    private void BeginLife(LifeState life)
    {
        life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields");
        foreach (var old in _boars) old.QueueFree();
        _boars.Clear(); _player?.QueueFree(); _hud?.QueueFree();
        _fight = new LiveCombat(_content, life, _content.Regions["sunfields"], _chance);
        AddChild(_player = new Player()); _player.Setup(_world, _fight, _effects); _player.Place(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0.1f); _player.Boars = _boars; _player.Struck += OnStruck; _inTown = false;
        for (var i = 0; i < Herd.Length; i++)
        {
            var home = Herd[i]; if (_soul.Lives > 0) home += new Vector3(_chance.NextSingle() * 14 - 7, 0, _chance.NextSingle() * 14 - 7);   // a new turning is never quite the same
            var boar = new Boar { Attacked = OnAttacked }; AddChild(boar);
            boar.Setup(_world, _fight, _effects, _player, _world.Clear(home, 1.2f), (ulong)(i + 1 + _soul.Lives * 100)); _boars.Add(boar);
        }
        _camera.Yaw = 0.1f; _camera.Pitch = -0.20f; _camera.Snap(_player.Position);
        AddChild(_hud = new Hud()); _hud.Setup(_content, life, _portrait);
    }

    /// <summary>The game's data: next to the program in a finished build, in the repository while developing.</summary>
    private static string DataFolder()
    {
        var beside = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "data");
        return File.Exists(Path.Combine(beside, "config.json")) ? beside : ProjectSettings.GlobalizePath("res://../../data");
    }

    /// <summary>Clear up before the game closes. Otherwise the clean-up thread can still be freeing old meshes while Godot shuts C# down, which now and then crashes the closing game.</summary>
    public override void _ExitTree() { GC.Collect(); GC.WaitForPendingFinalizers(); }

    public override void _Process(double delta)
    {
        if (_shots is null && _deathShots is null && _tour is null) Tick((float)Math.Min(delta, 0.05), _bot is null ? Read() : _bot.Think(_player, _boars, _fight), delta);
        if (_bot is null || _shots is not null || _deathShots is not null) return;
        _played += delta; if (_played > 3) _frames.Add(delta);
        if (_played >= _playFor) { Report(); GetTree().Quit(); }
    }

    /// <param name="real">Seconds that really passed. A slow frame may shorten a step of the fight, but never the hour a fallen soul has.</param>
    private void Tick(float dt, Intent want, double? real = null)
    {
        if (_drift is not null) { _drift.Step(dt); if (_drift is not null && _bot is not null && _deathShots is null) DriftForTheBot(dt); return; }
        _player.Step(dt, want);
        foreach (var b in _boars) b.Step(dt);
        if (_fight.Advance(_fallen is null ? dt : real ?? dt) is { } end) OnFightOver(end);
        if (_fallen is not null) StepFall(dt);
        var inTown = World.InTown(_player.Position); if (inTown && !_inTown && _fallen is null) _hud.Notice("place.sunfields_town"); _inTown = inTown;
        var foe = Focus();
        _camera.Follow(dt, _world, _player.Position + Vector3.Up * (_fallen is null ? 0 : 0.15f), foe?.Position, _effects.Shake);
        if (_bot is not null && _fallen is null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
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
        if (_fight.Fallen) Fall();
    }

    // ---- death and rebirth ---------------------------------------------------------

    private void Fall()
    {
        _falls++; _idle = 0; _hud.Visible = false;
        AddChild(_fallen = new FallenScreen()); _fallen.Setup(_content, _fight, _player.Position);
        _fallen.WatchingChanged += watching => { if (_bot is null) Hold(watching); };
        if (_bot is null) Hold(false);
    }

    private void StepFall(float dt)
    {
        var screen = _fallen!; screen.Step(dt);
        if (!screen.Watching) { _camera.Yaw += dt * 0.06f; _camera.Pitch = Mathf.Lerp(_camera.Pitch, -0.42f, 1 - Mathf.Exp(-0.7f * dt)); }
        _idle += dt;
        if (_bot is not null && _deathShots is null) { if (_rescue) { if (_idle > 3) screen.Call(); } else if (_idle > 4) _fight.LetGo(); }
        if (_rescue && screen.CalledFor > 4 && _fight.Revive()) { Rescue(); return; }
        if (_fight.LifeOver && screen.FadeOut(dt)) EnterDrift();
    }

    private void Rescue()
    {
        CloseFallen(); _hud.Visible = true; _hud.Notice("fallen.revived"); _player.Rise(); if (_bot is null) Hold(true);
        _effects.Ring(_player.Position + Vector3.Up * 0.4f, 2.4f, new Color("b9a4ff"), 0.9f, 0);
        foreach (var b in _boars) b.Forget();
        GD.Print($"Revived with {_fight.Life.Hp:0} HP, Drift-touched.");
    }

    private void CloseFallen() { _fallen?.QueueFree(); _fallen = null; }

    private void EnterDrift()
    {
        CloseFallen(); _idle = 0;
        GetViewport().Disable3D = true;   // the Drift covers everything
        AddChild(_drift = new DriftScreen()); _drift.Setup(_content, new SoulInTheDrift(_content, _soul, _fight.Life, _fight.KilledBy), _chance, () => _world.Sky.Part);
        _drift.Woken += life => { _drift!.QueueFree(); _drift = null; GetViewport().Disable3D = false; BeginLife(life); GD.Print($"Life {_soul.Lives + 1}: {life.Race.Id}, carrying [{string.Join(", ", life.Skills.Keys)}], {_soul.EssenceBank:0} Essence left, {_world.Sky.Part} at {_world.Sky.Hour:0.0} h"); _hud.Notice("born", _soul.Lives + 1); if (_bot is null) Hold(true); };
        if (_bot is null) Hold(false);
    }

    /// <summary>The test bot takes the first thing it can afford, then is reborn.</summary>
    private void DriftForTheBot(float dt)
    {
        _idle += dt; var drift = _drift!;
        if (drift.Reborn is not null) drift.Wake();
        else if (_idle > 3) { drift.ChooseFirst(); drift.BeReborn(); }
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
        if (_bot is not null || _shots is not null || _tour is not null || _drift is not null) return;
        if (_fallen is { } fallen)
        {
            if (fallen.Watching && e is InputEventMouseMotion look) _camera.Turn(look.Relative * 0.0026f);
            if (fallen.Watching && e is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) fallen.Watch(false);
            return;
        }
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
        var camera = new Camera3D { Fov = 22 }; view.AddChild(camera); camera.LookAtFromPosition(new Vector3(0.42f, 1.58f, 1.15f), new Vector3(0, 1.545f, 0)); camera.Current = true;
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

        // Fall to a boar, then go through every button between two lives.
        async System.Threading.Tasks.Task Push(Node screen, string word)
        {
            var button = screen.FindChildren("*", "Button", true, false).Cast<Button>().First(b => b.Text == Ui.Word(_content, word)); var at = GetWindow().GetFinalTransform() * button.GetGlobalRect().GetCenter();
            Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Wait(0.05);
            foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); await Wait(0.05); }
        }
        async System.Threading.Tasks.Task Until(Func<bool> done) { for (var i = 0; i < 300 && !done(); i++) await Wait(0.1); }
        _fight.Life.Hp = 1; _player.Place(_boars[1].Position + new Vector3(2.4f, 0, 0), 0); await Until(() => _fallen is not null); await Wait(3); GD.Print($"Fell to {_fight.KilledBy}, {FallenScreen.Clock(_fight.RevivalSecondsLeft)} left");
        await Push(_fallen!, "fallen.help"); GD.Print($"Help called {_fallen!.CalledFor >= 0}");
        await Push(_fallen, "fallen.watch"); var watching = _fallen.Watching; Press(Key.Escape, true); Press(Key.Escape, false); await Wait(0.1); GD.Print($"Watching {watching}, after Esc {_fallen.Watching}");
        await Push(_fallen, "fallen.let_go"); var early = _fight.LifeOver; await Push(_fallen, "fallen.sure"); GD.Print($"Let go once ends the life {early}, twice {_fight.LifeOver}");
        await Until(() => _drift is not null); await Wait(1); Click(MouseButton.Left, true); Click(MouseButton.Left, false); await Wait(2);   // a click skips the telling
        var left = _drift!.Chosen; var card = GetWindow().GetFinalTransform() * _drift.FirstCard.GetGlobalRect().GetCenter();
        foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = card, GlobalPosition = card }); await Wait(0.05); }
        GD.Print($"Imprints chosen {left}, after a click {_drift.Chosen}");
        await Push(_drift, "drift.reborn"); GD.Print($"Reborn {_drift.Reborn is not null}"); await Until(() => _drift.CanWake); await Wait(1);
        Press(Key.Enter, true); Press(Key.Enter, false); await Until(() => _drift is null); await Wait(0.3); w = await Walk(Key.W);
        GD.Print($"Woke as {_fight.Life.Race.Id} with {_fight.Life.Hp:0} HP, life {_soul.Lives + 1}, W {w.Length():0.0}");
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

    /// <summary>From a fall to the next life, one picture at each step.</summary>
    private async void TakeDeathShots()
    {
        Directory.CreateDirectory(_deathShots!);
        async System.Threading.Tasks.Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async System.Threading.Tasks.Task Save(string name) { RenderingServer.RenderLoopEnabled = true; await Frames(3); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_deathShots!, name + ".png")); GD.Print($"Saved {name} after {Time.GetTicksMsec() / 1000} s"); RenderingServer.RenderLoopEnabled = false; }   // nothing is drawn between pictures: on a machine without a graphics card that takes most of the time
        async System.Threading.Tasks.Task Run(float seconds, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 1 / 30f) { Tick(1 / 30f, _bot!.Think(_player, _boars, _fight)); if (until is null) await Frames(1); } await Frames(2); }
        RenderingServer.RenderLoopEnabled = false; await Frames(20);
        await Run(300, () => _fallen is not null); await Run(2.5f); await Save("1-fallen");
        _fallen!.Call(); await Run(3); await Save("2-called");
        _fallen!.Watch(true); await Run(1); await Save("3-watching"); _fallen!.Watch(false);
        _fight.Advance(52 * 60); await Run(0.5f); await Save("4-thin-thread");
        _fight.LetGo(); await Run(5, () => _drift is not null); await Run(1.2f); await Save("5-eulogy-begins");
        await Run(9); await Save("6-drift"); _drift!.ChooseFirst(); await Run(0.4f); await Save("7-chosen");
        _drift!.BeReborn(); await Run(1.2f); await Save("8-drawing"); await Run(20, () => _drift.CanWake); await Run(1.5f); await Save("9-born");
        _drift!.Wake(); await Run(1.2f); await Save("10-second-life");
        GetTree().Quit();
    }
}
