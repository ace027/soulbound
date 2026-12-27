using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Step one of the vertical slice: one Human, a patch of the Sunfields, Dire Boars, and Parry to earn.
/// Test modes, after "--" on the command line: "--play=SECONDS" lets the bot play and prints a report; "--shots=FOLDER" saves pictures; "--controls" presses every key and button and says what happened. "--careless" makes the bot forget to guard.
/// </summary>
public partial class Main : Node3D
{
    private static readonly Vector3[] Herd = [new(-15, 0, 25), new(13, 0, 31), new(27, 0, 11), new(-31, 0, 6), new(2, 0, 53), new(-24, 0, -30), new(22, 0, -34)];
    /// <summary>Who else lives in the open. The Knight and the Slayer are far beyond a new soul, so they stand far from the wayshrine.</summary>
    private static readonly (Kind Kind, float X, float Z)[] Wilds = [(Kind.Raider, -150, 80), (Kind.Raider, -153, 84), (Kind.Raider, -147, 85), (Kind.Bandit, 128, 154), (Kind.Bandit, 132, 151), (Kind.Knight, 150, 244), (Kind.Slayer, -95, 420)];
    private static readonly Vector3 MageAt = new(9, 0, 282);
    private readonly List<Creature> _creatures = [];
    private Dungeon _dungeon = null!;
    private float _travel = -1;
    private World _world = null!;
    private Player _player = null!;
    private CameraRig _camera = null!;
    private Effects _effects = null!;
    private Hud _hud = null!;
    private LiveCombat _fight = null!;
    private float _fallen = -1;
    private Bot? _bot;
    private string? _shots, _tour;
    private Delve? _delve;
    private bool _tryControls, _held, _inTown;
    private double _playFor, _played;
    private readonly List<double> _frames = [];
    private int _fights, _won, _falls;
    private readonly Dictionary<BlowOutcome, int> _blows = new();

    public override void _Ready()
    {
        if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--studio=")) is { } studio) { SetProcess(false); SetProcessUnhandledInput(false); Studio.Take(this, studio[9..]); return; }
        string? meet = null;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--play=")) { _playFor = double.Parse(arg[7..], System.Globalization.CultureInfo.InvariantCulture); _bot = new Bot(7, OS.GetCmdlineUserArgs().Contains("--careless")); }
            if (arg == "--controls") _tryControls = true;
            if (arg.StartsWith("--shots=")) _shots = arg[8..];
            if (arg.StartsWith("--tour=")) _tour = arg[7..];
            if (arg == "--walk") _tour = "";
            if (arg.StartsWith("--meet=")) meet = arg[7..];
            if (arg == "--delve") { _delve = new Delve(); _bot = new Bot(7); _playFor = 600; }
        }
        var content = ContentSet.Load(DataFolder());
        var life = LifeEngine.Create(content, content.Races["human"], 0); life.CurrentRegion = "sunfields";
        _fight = new LiveCombat(content, life, content.Regions["sunfields"], new Random(_bot is null && _shots is null ? System.Environment.TickCount : 7));

        AddChild(_world = new World { Days = content.Config.Assumed.LiveWorld }); AddChild(_effects = new Effects()); AddChild(_player = new Player()); AddChild(_camera = new CameraRig());
        _player.Setup(_world, _fight, _effects); _player.Place(new Vector3(1, 0, 8.6f), 0.1f); _player.Creatures = _creatures; _player.Struck += OnStruck;
        foreach (var at in Herd) Spawn(Kind.Boar, _world.Clear(at, 1.2f));
        foreach (var (kind, x, z) in Wilds) Spawn(kind, _world.Clear(new Vector3(x, 0, z), 1));
        AddChild(_dungeon = new Dungeon()); _dungeon.Setup(_world, _effects, content.Config.Assumed.LiveCreatures);
        // The physics engine only knows about new walls after its first step, and these stand among walls.
        ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame).OnCompleted(() => { Spawn(Kind.Battlemage, MageAt with { Y = _world.Floor(MageAt) }, Mathf.Pi); });
        _dungeon.Fill((kind, at, yaw, room) => Spawn(kind, at, yaw, room));
        if (meet is not null && _creatures.Find(c => c.Kind.Id == meet) is { } first) Stand(first.Position + new Vector3(0, 0, -11), 0);
        else if (_delve is not null) Stand(_dungeon.Door + new Vector3(0, 0, 4).Rotated(Vector3.Up, _dungeon.DoorYaw), _dungeon.DoorYaw + Mathf.Pi);
        else { _camera.Yaw = 0.1f; _camera.Snap(_player.Position); }
        AddChild(_hud = new Hud()); _hud.Setup(content, life, Portrait());
        if (_tryControls) { _held = true; TryControls(); }
        else if (_bot is null && _shots is null && _tour is null) Hold(true);
        else DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if (_shots is not null) TakeShots();
        if (_tour is "") Tour.Walk(this, _world, _player, _creatures); else if (_tour is not null) Tour.Take(this, _world, _camera, _hud, _dungeon, _tour);
    }

    private Creature Spawn(Kind kind, Vector3 at, float yaw = 0, int room = -1)
    {
        var c = new Creature { Attacked = OnAttacked, Others = _creatures, Warned = w => _hud.Notice("warned", _fight.Life.Content.Name("creature", w.Kind.Id)) }; AddChild(c);
        c.Setup(kind, _world, _fight, _effects, _player, at, yaw, (ulong)_creatures.Count + 1, room < 0 ? null : _dungeon, room); _creatures.Add(c);
        return c;
    }

    /// <summary>The game's data: next to the program in a finished build, in the repository while developing.</summary>
    private static string DataFolder()
    {
        var beside = Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath()) ?? "", "data");
        return File.Exists(Path.Combine(beside, "config.json")) ? beside : ProjectSettings.GlobalizePath("res://../../data");
    }

    public override void _Process(double delta)
    {
        if (_shots is null && _tour is null) Tick((float)Math.Min(delta, 0.05), _bot is null ? Read() : _delve is not null ? _delve.Think(_bot, _player, _creatures, _dungeon, _fight) : _bot.Think(_player, _creatures, _fight));
        if (_delve is { Done: true } or { Stuck: true }) { Report(); GetTree().Quit(_delve.Done ? 0 : 1); return; }
        if (_bot is null || _shots is not null) return;
        _played += delta; if (_played > 3) _frames.Add(delta);
        if (_played >= _playFor) { Report(); GetTree().Quit(); }
    }

    private void Tick(float dt, Intent want)
    {
        _player.Step(dt, want);
        foreach (var b in _creatures) b.Step(dt);
        if (_fight.Advance(dt) is { } end) OnFightOver(end);
        if (_fallen >= 0) StepFall(dt);
        if (_travel >= 0) StepTravel(dt);
        _dungeon.Step(dt, _world.Age, _player.Position); if (_world.Below is not null) _world.Below = _dungeon.Power;
        var offer = _travel >= 0 || _player.Down ? null : _dungeon.Offer(_player.Position, _fight.InFight, () => _travel = 0, OnFound);
        _hud.Offer(offer?.Word); if (want.Use) offer?.Use();
        var inTown = World.InTown(_player.Position); if (inTown && !_inTown) _hud.Notice("place.sunfields_town"); _inTown = inTown;
        var foe = Focus();
        _camera.Follow(dt, _world, _player.Position, foe?.Position, _effects.Shake);
        if (_bot is not null) _camera.Yaw = Mathf.LerpAngle(_camera.Yaw, foe is null ? _player.Yaw : Mathf.Atan2(foe.Position.X - _player.Position.X, foe.Position.Z - _player.Position.Z) + 0.5f, 1 - Mathf.Exp(-1.6f * dt));
        RenderingServer.GlobalShaderParameterSet("walker", _player.Position);
        _hud.Refresh(dt, _fight, foe);
    }

    // ---- the dungeon ---------------------------------------------------------------

    private void OnFound(string what, int crystals) { _hud.Notice(what == "core" ? "core.dark" : "chest"); _hud.Crystals(_dungeon.State.Crystals); }

    /// <summary>Through the ruin's door: a short fade, and the player stands on the other side.</summary>
    private void StepTravel(float dt)
    {
        var before = _travel; _travel += dt; _hud.Fade(Mathf.Clamp(Mathf.Min(_travel * 3.5f, (1.0f - _travel) * 3.5f), 0, 1));
        if (before < 0.45f && _travel >= 0.45f) { if (Dungeon.Under(_player.Position)) Surface(_dungeon.Door + new Vector3(0, 0, 1).Rotated(Vector3.Up, _dungeon.DoorYaw), _dungeon.DoorYaw); else Descend(); }
        if (_travel > 1) { _travel = -1; _hud.Fade(0); }
    }

    private void Descend() { _dungeon.Visible = true; _world.Below = _dungeon.Power; Stand(_dungeon.Landing + new Vector3(0, 0, 1.2f), 0); _hud.Place("place.sunfields_dungeon"); }
    private void Surface(Vector3 at, float yaw) { _dungeon.Visible = false; _world.Below = null; Stand(at, yaw); _hud.Place(null); }
    private void Stand(Vector3 at, float yaw) { _player.Place(at, yaw); _camera.Yaw = yaw; _camera.Snap(_player.Position); }

    private Creature? Focus()
    {
        Creature? best = null; var near = 16f;
        foreach (var b in _creatures) if (b.Angry && b.Position.DistanceTo(_player.Position) < near) { near = b.Position.DistanceTo(_player.Position); best = b; }
        return best;
    }

    // ---- what happens in a fight -------------------------------------------------

    private void OnStruck(Creature by, double damage, int step)
    {
        var at = by.Middle - (by.Position - _player.Position).Normalized() * Math.Min(by.Bulk, 0.5f); var heavy = step == 2;
        by.Hurt(_player.Position, step);
        _effects.Sparks(at, _player.Facing, heavy ? new Color("ffd98a") : new Color("bdf0ff"), heavy ? 18 : 10, heavy ? 8 : 6); _effects.Ring(at, heavy ? 1.0f : 0.6f, heavy ? new Color("ffcf6a") : new Color("9fe6ff"), 0.22f);
        _effects.Number(at + Vector3.Up * 0.5f, $"{Math.Max(1, damage):0}", heavy ? new Color("ffd56b") : Colors.White, heavy ? 1.15f : 0.9f); _effects.Shake = Math.Max(_effects.Shake, heavy ? 0.75f : 0.4f);
    }

    private void OnAttacked(Creature by, Blow blow)
    {
        _blows[blow.Outcome] = _blows.GetValueOrDefault(blow.Outcome) + 1;
        if (blow.Outcome == BlowOutcome.Missed) return;
        _player.Take(blow, by.Position);
        var at = _player.Position + Vector3.Up * 1.1f + by.Facing * -0.45f; var over = _player.Position + Vector3.Up * 1.9f;
        switch (blow.Outcome)
        {
            case BlowOutcome.Parried: _effects.Ring(at, 1.7f, new Color("ffd56b"), 0.38f); _effects.Sparks(at, -by.Facing, new Color("ffe9a8"), 26, 9); _effects.Number(over, _hud.Word(blow.Staggers ? "parried" : "stopped"), new Color("ffd56b"), 0.5f); _effects.Shake = 0.7f; break;
            case BlowOutcome.Blocked: _effects.Ring(at, 0.8f, new Color("a9c4ff"), 0.22f); _effects.Sparks(at, -by.Facing, new Color("cfe0ff"), 10, 5); _effects.Number(over, $"-{Math.Max(1, blow.Damage):0}", new Color("ff9d7a"), 0.7f); _effects.Shake = 0.5f; break;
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
            Surface(new Vector3(1, 0, 8.6f), 0.1f); _player.Rise();
            foreach (var b in _creatures) b.Forget();
        }
        if (_fallen > 5.2f) { _fallen = -1; _hud.Veil(0); }
    }

    // ---- controls ------------------------------------------------------------------

    private bool _attack, _dodge, _jump, _use;

    private void Hold(bool held) { _held = held; Input.MouseMode = held ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible; }

    private Intent Read()
    {
        var x = Axis(Key.D, Key.A, JoyAxis.LeftX); var y = Axis(Key.W, Key.S, JoyAxis.LeftY, -1);
        var look = new Vector2(Stick(JoyAxis.RightX), Stick(JoyAxis.RightY)); if (look != Vector2.Zero) _camera.Turn(look * 0.045f);
        var want = new Intent
        {
            Move = _camera.Forward * y + _camera.Right * x, Attack = _attack, Dodge = _dodge, Jump = _jump, Use = _use, Sprint = Input.IsKeyPressed(Key.Shift) || Input.IsJoyButtonPressed(0, JoyButton.LeftStick),
            Guard = _held && Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsJoyButtonPressed(0, JoyButton.LeftShoulder),
        };
        _attack = _dodge = _jump = _use = false;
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
                if (k.PhysicalKeycode == Key.E) _use = true;
                if (k.PhysicalKeycode == Key.Escape) Hold(!_held);
                break;
            case InputEventJoypadButton { Pressed: true } j:
                if (j.ButtonIndex == JoyButton.X) _attack = true;
                if (j.ButtonIndex == JoyButton.A) _jump = true;
                if (j.ButtonIndex == JoyButton.B) _dodge = true;
                if (j.ButtonIndex == JoyButton.Y) _use = true;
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
        var b = _creatures[1]; _camera.Look(b.Position + b.Facing * 3.4f + b.Facing.Rotated(Vector3.Up, 1.57f) * 3.0f + Vector3.Up * 1.4f, b.Position + Vector3.Up * 0.75f, 38); await Save("5-boar");
        _camera.Release(); _hud.Visible = true;
        await Run(2.2f, () => new Intent { Move = new Vector3(0.12f, 0, 1).Normalized(), Sprint = true }); await Save("6-run");
        _bot = new Bot(7); var bot = _bot; Intent Play() => bot.Think(_player, _creatures, _fight);
        await Run(30, Play, () => _creatures.Exists(x => x.BlowIn is < 0.35f)); await Save("7-warning");
        await Run(20, Play, () => _blows.GetValueOrDefault(BlowOutcome.Parried) > 0); await Run(0.05f, Play); await Save("8-stopped");
        await Run(60, Play, () => _fight.Life.Counter(Counters.BlocksMade) + _fight.BlocksThisFight >= 12); await Save("8b-hint");
        var hits = 0; _player.Struck += (_, _, step) => { if (step == 2) hits++; };
        await Run(20, Play, () => hits > 0); await Run(0.05f, Play); await Save("9-heavy");
        await Run(600, Play, () => _fight.Life.Skills.ContainsKey("parry")); await Run(1.2f, Play); await Save("10-parry-earned");
        Report(); GetTree().Quit();
    }
}
