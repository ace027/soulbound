using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// One form becoming another: the hero rises, turns to light, and comes down as something new. The rest of the world stands still meanwhile, skipped or not.
/// Four shots, cut like an anime: from low as the light gathers, close on the face, wide for the burst, and back to where the player was looking from.
/// </summary>
public partial class Transformation : Node3D
{
    public const float FaceAt = 1.9f, WideAt = 2.75f, BurstAt = 3.6f, LandAt = 4.35f, HomeAt = 6.0f, Seconds = (float)Soulbound.Played.Fighter.BecomesSeconds, SkipAfter = 1;
    private const int Motes = 72;

    private World _world = null!;
    private Player _player = null!;
    private CameraRig _camera = null!;
    private Effects _effects = null!;
    private Action _become = null!;
    private Color _tint;
    private float _age, _tall, _side, _face;
    private int _rings;
    private bool _landed;
    private (Vector3 From, Vector3 At) _home;
    private ShaderMaterial _rush = null!, _circle = null!, _light = null!;
    private MultiMesh _motes = null!;
    private Control _words = null!;
    private Label _skip = null!;
    private readonly List<(float Turn, float Far, float High, float Late, float Size)> _paths = [];

    public bool Done { get; private set; }
    /// <summary>Whether the new form has been taken.</summary>
    public bool Changed { get; private set; }
    public float Age => _age;
    /// <summary>Off while filming, so the hint about skipping isn't in the video.</summary>
    public bool ShowsSkip { set => _skip.Visible = value; }

    /// <summary>The light of a branch, by the affinity that opened it.</summary>
    public static Color Tint(string affinity) => affinity switch
    {
        "combat" or "melee" or "physical" => new Color("ff8a4c"), "defense" or "honesty" or "crafting" or "earth" => new Color("ffc65a"),
        "exploration" or "growth" or "ranged" or "wind" => new Color("7fe6a0"), "mercy" or "meditation" or "light" or "healing" => new Color("ffe9a0"),
        "stealth" or "dark" or "trickery" or "cruelty" => new Color("a884ff"), "magic" or "spirit" or "scholarship" => new Color("8aa8ff"), "social" or "trade" => new Color("ff9fc4"),
        "absorb" or "water" or "acid" or "poison" => new Color("7ff0d8"), _ => new Color("ffd98a"),
    };

    /// <param name="become">Takes the new form. Called once, at the burst or when the sequence is skipped.</param>
    public void Setup(ContentSet content, World world, Player player, CameraRig camera, Effects effects, FormDef form, string why, Color tint, Action become)
    {
        _world = world; _player = player; _camera = camera; _effects = effects; _become = become; _tint = tint; _tall = player.Tall; _face = _tall < 0.5f ? 0.85f : 1.63f; _home = camera.Pose;
        Position = player.Position; var rng = new RandomNumberGenerator { Seed = 11 };
        // Come round to the front from the side the camera is already on.
        _side = Mathf.AngleDifference(player.Yaw + Mathf.Pi, camera.Yaw) < 0 ? -1 : 1;

        _circle = Look.Of("sigil", ("tint", tint)); AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(5.6f, 5.6f) * Mathf.Sqrt(_tall), Material = _circle }, Position = Vector3.Up * 0.06f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _light = Look.Of("pillar", ("tint", tint)); AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.95f, BottomRadius = 0.75f, Height = 7, RadialSegments = 40, CapTop = false, CapBottom = false, Material = _light }, Position = Vector3.Up * 3.5f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _motes = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Meshes.Diamond(0.036f, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = tint.Lightened(0.2f) }), InstanceCount = Motes };
        AddChild(new MultiMeshInstance3D { Multimesh = _motes, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-8, -2, -8, 16, 14, 16) });
        for (var i = 0; i < Motes; i++) _paths.Add((rng.RandfRange(0, Mathf.Tau), rng.RandfRange(1.6f, 3.2f), rng.RandfRange(-0.2f, 3.2f), rng.RandfRange(0, 1), rng.RandfRange(0.6f, 1.5f)));

        var layer = new CanvasLayer { Layer = 3 }; AddChild(layer); Ui.Fill(layer, new ColorRect { Material = _rush = Look.Of("speed", ("tint", tint)), MouseFilter = Control.MouseFilterEnum.Ignore });
        var room = Ui.Fill(layer, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var name = Ui.Centered(Hud.Title, 58, Colors.White); name.Text = content.Name("form", form.Id); name.AddThemeColorOverride("font_shadow_color", tint.Darkened(0.55f) with { A = 0.85f }); name.AddThemeConstantOverride("shadow_outline_size", 14);
        var tall = room.GetViewportRect().Size.Aspect() < 1; var line = Ui.Centered(Hud.Body, tall ? 21 : 17, new Color("eef1fa")); line.Text = why;
        _words = Hud.Stack<VBoxContainer>(6, Ui.Header(Ui.Word(content, "chronicle"), tint.Lightened(0.3f), 6), name, line); Ui.Pin(room, _words, 0.5f, 1, new Vector2(-420, tall ? -330 : -236), new Vector2(840, 140));   // the bars are taller in an upright picture
        _skip = Hud.Text(Hud.Body, 13, Hud.Dim); _skip.Text = Ui.Word(content, "evolve.skip"); _skip.HorizontalAlignment = HorizontalAlignment.Right; Ui.Pin(room, _skip, 1, 1, new Vector2(-224, -42), new Vector2(200, 22));
        _player.FloatPose(); Step(0);
    }

    /// <summary>End it now. The form is taken all the same.</summary>
    public void Skip() { if (_age >= SkipAfter) Finish(); }
    /// <summary>End it at once, because something struck.</summary>
    public void Cut() => Finish();

    private void Finish()
    {
        if (Done) return;
        Change(); _player.Ground(); _effects.Shake = 0; _camera.Release(); Done = true;
    }

    private void Change() { if (Changed) return; Changed = true; _become(); }

    private static float Ease(float from, float to, float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp((t - from) / (to - from), 0, 1));

    public void Step(float dt)
    {
        if (Done) return;
        _age += dt; var t = _age;
        if (t >= Seconds) { Finish(); return; }
        var up = Ease(0.5f, 3.0f, t) * (1 - Ease(BurstAt + 0.25f, LandAt, t)) * 0.95f * Mathf.Sqrt(_tall) + (t < BurstAt ? Mathf.Sin(t * 2.4f) * 0.03f * Ease(1, 2, t) : 0);
        var lit = t < BurstAt ? 0.10f * Ease(1.0f, FaceAt, t) + 0.90f * Ease(FaceAt + 0.35f, 3.3f, t) : 1 - Ease(BurstAt + 0.35f, LandAt + 0.35f, t);
        _player.Float(Math.Max(0, up), _tint.Lerp(Colors.White, 0.25f + 0.4f * Ease(2.6f, BurstAt, t)), lit);

        // What gathers around them.
        _circle.SetShaderParameter("amount", Ease(0.1f, 1.3f, t) * (1 - Ease(LandAt, LandAt + 0.9f, t))); _circle.SetShaderParameter("turn", t * 0.9f);
        _light.SetShaderParameter("amount", Ease(1.0f, 3.0f, t) * (1 - Ease(BurstAt + 0.1f, LandAt, t))); _light.SetShaderParameter("beat", t);
        for (var i = 0; i < Motes; i++)
        {
            var (turn, far, high, late, size) = _paths[i]; Vector3 at; float big; var heart = Vector3.Up * (up + 1.05f * _tall);
            if (t < BurstAt) { var k = Mathf.PosMod(t * 0.55f + late, 1); var out1 = far * (1 - k * k); var a = turn + k * 4.2f; at = new Vector3(Mathf.Cos(a) * out1, 0, Mathf.Sin(a) * out1) + (Vector3.Up * high).Lerp(heart, k); big = size * Mathf.Sin(k * Mathf.Pi) * Ease(0, 0.8f, t); }
            else { var k = Mathf.Clamp((t - BurstAt) / 1.7f, 0, 1); var o = far * 1.35f * (1 - Mathf.Pow(1 - k, 3)); at = heart + new Vector3(Mathf.Cos(turn) * o, (high - 1.2f) * o * 0.45f - k * k * 1.6f, Mathf.Sin(turn) * o); big = size * 1.5f * (1 - k); }
            _motes.SetInstanceTransform(i, new Transform3D(new Basis(new Vector3(0.4f, 0.8f, 0.3f).Normalized(), t * 5 + i).Scaled(Vector3.One * Math.Max(big, 0.0001f)), at));
        }
        if (t < BurstAt && t > 0.4f + _rings * 0.62f) { _rings++; _effects.Ring(Position + Vector3.Up * (up + 0.9f * _tall), 1.4f + _rings * 0.35f, _tint, 0.6f, 0); }

        if (t >= BurstAt && !Changed)
        {
            Change(); var heart = Position + Vector3.Up * (up + 0.95f * _tall);
            for (var i = 0; i < 4; i++) _effects.Ring(heart, 2.2f + i * 1.9f, i % 2 == 0 ? _tint : Colors.White, 0.55f + i * 0.22f, i == 0 ? 1 : 0);
            _effects.Sparks(heart, Vector3.Up, _tint.Lightened(0.4f), 90, 10); _effects.Shake = 1;
        }
        if (t >= LandAt - 0.08f && !_landed) { _landed = true; _player.Touch(); _effects.Dust(Position, 14); _effects.Ring(Position + Vector3.Up * 0.2f, 2.2f, _tint, 0.5f, 0); }

        Shoot(t, up);
        var close = Ease(FaceAt - 0.05f, FaceAt + 0.2f, t) * (1 - Ease(WideAt - 0.1f, WideAt + 0.1f, t));
        _rush.SetShaderParameter("beat", t); _rush.SetShaderParameter("amount", Math.Max(close * 0.55f, Ease(WideAt, BurstAt, t) * 0.75f * (1 - Ease(BurstAt, BurstAt + 0.5f, t))));
        _rush.SetShaderParameter("dark", Ease(0, 1.2f, t) * 0.72f * (1 - Ease(BurstAt, LandAt, t)) + 0.30f * Ease(LandAt, LandAt + 0.4f, t) * (1 - Ease(HomeAt, Seconds, t)));
        _rush.SetShaderParameter("white", t < BurstAt ? Ease(BurstAt - 0.10f, BurstAt, t) * 0.92f : 0.92f * (1 - Ease(BurstAt + 0.04f, BurstAt + 0.5f, t)));
        _rush.SetShaderParameter("bars", 0.085f * Ease(0, 0.5f, t) * (1 - Ease(HomeAt + 0.1f, Seconds, t)));
        var said = Ease(LandAt - 0.1f, LandAt + 0.35f, t) * (1 - Ease(HomeAt + 0.2f, Seconds - 0.1f, t)); _words.Modulate = new Color(1, 1, 1, said); _words.Scale = Vector2.One * Mathf.Lerp(1.12f, 1, Ease(LandAt - 0.1f, LandAt + 0.5f, t)); _words.PivotOffset = _words.Size / 2;
        _skip.Modulate = new Color(1, 1, 1, Ease(SkipAfter, SkipAfter + 0.4f, t) * (1 - Ease(HomeAt, Seconds, t)));
    }

    private void Shoot(float t, float up)
    {
        var front = _player.Yaw + Mathf.Pi; var body = Position + Vector3.Up * (up + 0.95f * _tall); var size = 0.35f + 0.65f * _tall;   // small bodies are filmed from nearer
        if (t < FaceAt)
        {
            // From where the player stood, round to the front and down.
            var k = Ease(0, FaceAt, t); var yaw = front + _side * Mathf.Lerp(1.25f, 0.55f, k);
            if (t < 0.45f) { var g = Ease(0, 0.45f, t); _camera.Shoot(_world, _home.At.Lerp(body, g), Mathf.LerpAngle(_camera.Yaw, yaw, g), Mathf.Lerp(_camera.Pitch, 0.02f, g), Mathf.Lerp(_home.From.DistanceTo(_home.At), 4.3f * size, g), Mathf.Lerp(52, 46, g)); }
            else _camera.Shoot(_world, body, yaw, Mathf.Lerp(0.02f, 0.20f, k), Mathf.Lerp(4.3f, 3.5f, k) * size, Mathf.Lerp(46, 42, k));
        }
        else if (t < WideAt) { var k = (t - FaceAt) / (WideAt - FaceAt); _camera.Shoot(_world, Position + Vector3.Up * (up + _face * _tall), front - _side * Mathf.Lerp(0.42f, 0.24f, k), 0.05f, Mathf.Lerp(1.45f, 1.15f, k) * size * (_tall < 0.5f ? 2.6f : 1), 28); }
        else if (t < HomeAt) { var k = Ease(WideAt, HomeAt, t); var jolt = _effects.Shake * _effects.Shake * 0.10f; _camera.Shoot(_world, body + Vector3.Up * 0.25f * _tall * (1 - k) + new Vector3(Mathf.Sin(t * 61), Mathf.Sin(t * 73), 0) * jolt, front + _side * Mathf.Lerp(-0.35f, 0.45f, k), Mathf.Lerp(0.16f, -0.06f, k), Mathf.Lerp(5.6f, 4.4f, k) * size, Mathf.Lerp(48, 42, k)); }
        else { var g = Ease(HomeAt, Seconds, t); _camera.Shoot(_world, body.Lerp(_home.At, g), Mathf.LerpAngle(front + _side * 0.45f, _camera.Yaw, g), Mathf.Lerp(-0.06f, _camera.Pitch, g), Mathf.Lerp(4.4f * size, _home.From.DistanceTo(_home.At), g), Mathf.Lerp(42, 52, g)); }
    }
}
