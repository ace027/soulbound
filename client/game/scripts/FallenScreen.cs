using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What a fallen player sees: the drained world, the soul above the body, and the hour in which someone can still bring them back. Laid out as in the UI mockups.</summary>
public partial class FallenScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _root = null!, _panels = null!;
    private ShaderMaterial _drain = null!;
    private ColorRect _veil = null!;
    private Dial _dial = null!;
    private Label _time = null!, _chronicle = null!, _watching = null!;
    private Button _let = null!, _call = null!;
    private MeshInstance3D _soul = null!;
    private Vector3 _body;
    private float _age, _sure, _dark, _answer = -1;
    private bool _shown;

    /// <summary>In a shared world: what is pressed here is for the server.</summary>
    public event Action? Called, HasLetGo;
    /// <summary>In a shared world others may hear a call. It says how many did, see <see cref="Heard"/>.</summary>
    public bool Among { get; init; }
    private Label _near = null!;
    /// <summary>What it says while nobody is near.</summary>
    private string _nobody = "";
    private int _heardBy;
    public bool Watching { get; private set; }
    public event Action<bool>? WatchingChanged;
    /// <summary>Seconds since the last call for help, or -1.</summary>
    public float CalledFor => _answer;

    public void Setup(ContentSet content, LiveCombat fight, Vector3 body, Color? soul)
    {
        var glow = soul ?? new Color("62c8ff"); var cast = soul?.Lightened(0.4f) ?? new Color("a9d8ff");
        _content = content; _fight = fight; _body = body; var life = fight.Life;
        var drained = new ColorRect { Material = _drain = Look.Of("fallen"), MouseFilter = Control.MouseFilterEnum.Ignore }; Ui.Fill(this, drained);
        _root = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _panels = Ui.Fill(_root, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }); _panels.Modulate = Colors.Transparent;

        _dial = new Dial { CustomMinimumSize = new Vector2(210, 210), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
        _time = Ui.Centered(Hud.Title, 50, Hud.Gold); var left = Ui.Centered(Hud.Body, 13, Hud.Dim); left.Text = Ui.Word(content, "fallen.left");
        var inside = Hud.Stack<VBoxContainer>(0, _time, left); inside.Alignment = BoxContainer.AlignmentMode.Center; Ui.Fill(_dial, inside);
        _chronicle = Ui.Centered(Hud.Title, 20, Hud.Ink); _chronicle.CustomMinimumSize = new Vector2(560, 58);
        var middle = Hud.Stack<VBoxContainer>(12, Ui.Header(Ui.Word(content, "fallen.title"), new Color("a9bcd4"), 4), _dial, _chronicle, Ui.Header(Ui.Word(content, "chronicle"), Hud.Gold, 2));
        Ui.Pin(_panels, middle, 0.5f, 0, new Vector2(-300, 54), new Vector2(600, 380));

        Ui.Pin(_panels, Ui.Panel(Ui.Header(Ui.Word(content, "fallen.reach"), Hud.Dim), _near = Ui.Para(_nobody = Ui.Word(content, fight.CrawlSpeed > 0 ? "fallen.crawls" : "fallen.alone"))), 0, 0, new Vector2(32, 64), new Vector2(280, 0));
        var line = Ui.Word(content, "life_line", Evolution.Name(life), life.LifeLevel, Eulogy.TimeLived(content, life.PlayMinutes));
        Ui.Pin(_panels, Hud.Stack<VBoxContainer>(12, Ui.Panel(Ui.Header(Ui.Word(content, "fallen.if_revived"), Hud.Dim), Ui.Para(Ui.Word(content, "fallen.touched"))), Ui.Panel(Ui.Header(Ui.Word(content, "fallen.life"), Hud.Dim), Ui.Para(line))), 1, 0, new Vector2(-312, 64), new Vector2(280, 0));

        _call = Ui.Button(Ui.Word(content, "fallen.help"), true, Call); var watch = Ui.Button(Ui.Word(content, "fallen.watch"), false, () => Watch(true)); _let = Ui.Button(Ui.Word(content, "fallen.let_go"), false, LetGo);
        var row = Hud.Stack<HBoxContainer>(14, _call, watch, _let); row.Alignment = BoxContainer.AlignmentMode.Center;
        var explain = Ui.Centered(Hud.Body, 13, Hud.Dim); explain.Text = Ui.Word(content, "fallen.explain");
        Ui.Pin(_panels, Hud.Stack<VBoxContainer>(12, row, explain), 0.5f, 1, new Vector2(-400, -112), new Vector2(800, 84));

        _watching = Ui.Centered(Hud.Body, 14, Hud.Ink); _watching.Visible = false; Ui.Pin(_root, _watching, 0.5f, 1, new Vector2(-300, -48), new Vector2(600, 24));
        _veil = Ui.Fill(this, new ColorRect { Color = new Color("05070d") with { A = 0 }, MouseFilter = Control.MouseFilterEnum.Ignore });

        _soul = new MeshInstance3D { Mesh = Meshes.Diamond(0.13f, Look.Of("toon", ("base_color", glow), ("shade_color", Colors.White), ("glow", 1.0f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_soul); _soul.AddChild(new OmniLight3D { LightColor = cast, LightEnergy = 1.1f, OmniRange = 4.5f });
        _soul.AddChild(new GpuParticles3D
        {
            Amount = 18, Lifetime = 2.6, LocalCoords = false, VisibilityAabb = new Aabb(-3, -3, -3, 6, 6, 6), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, DrawPass1 = Meshes.Diamond(0.026f, Look.Of("toon", ("base_color", glow), ("glow", 1.0f))),
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.35f, Direction = Vector3.Down, Spread = 25, Gravity = Vector3.Zero, InitialVelocityMin = 0.15f, InitialVelocityMax = 0.45f, ScaleMin = 0.4f, ScaleMax = 1.2f, ScaleCurve = Meshes.Swell() },
        });
        Step(0);
    }

    /// <summary>A body that can still crawl takes its soul along.</summary>
    public void Lies(Vector3 body) => _body = body;

    public void Step(float dt)
    {
        _age += dt; if (_answer >= 0) _answer += dt;
        var seen = Mathf.Clamp((_age - 1.6f) * 1.2f, 0, 1);
        if (seen > 0 && !_shown) { _shown = true; Focus(); }
        _panels.Visible = !Watching; _panels.Modulate = new Color(1, 1, 1, Math.Max(seen, 0.001f)); _panels.ProcessMode = seen < 1 ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        _drain.SetShaderParameter("amount", Mathf.Clamp(_age * 0.8f, 0, 1)); _drain.SetShaderParameter("dim", Watching ? 0 : seen);
        _soul.Position = _body + new Vector3(0, 0.35f + Mathf.SmoothStep(0.4f, 3.4f, _age) * 0.95f + Mathf.Sin(_age * 1.5f) * 0.06f, 0); _soul.Rotation = new Vector3(0, _age * 0.9f, 0); _soul.Scale = Vector3.One * Mathf.Clamp(_age - 0.3f, 0.001f, 1);

        if (GetViewport().GetCamera3D() is { } eye)
        {
            var at = eye.UnprojectPosition(_soul.Position) / GetViewport().GetVisibleRect().Size; var far = eye.GlobalPosition.DistanceTo(_soul.Position);
            _drain.SetShaderParameter("soul_at", new Vector3(at.X, at.Y, eye.IsPositionBehind(_soul.Position) ? 0 : 1.6f / (2 * far * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2))));
        }

        var left = _fight.RevivalSecondsLeft; var thin = left < 600;
        _time.Text = Clock(left); _time.Modulate = thin ? new Color("ffb0a0") : Colors.White;
        _dial.Set((float)(left / _fight.RevivalWindowSeconds), thin ? new Color("c96a6a") : Hud.Gold);
        _chronicle.Text = Ui.Word(_content, _answer is >= 0 and < 2 ? "fallen.calling" : _answer is >= 2 and < 8 ? _heardBy > 0 ? "fallen.heard" : "fallen.no_answer" : thin ? "fallen.thin" : "fallen.chronicle");
        _watching.Text = Ui.Word(_content, "fallen.watching", Clock(left));
        if (_sure > 0 && (_sure -= dt) <= 0) _let.Text = Ui.Word(_content, "fallen.let_go");
    }

    /// <summary>Go on from the same moment: the screen doesn't fade in a second time, and a call stays called.</summary>
    public void Keep(Keeper k) { _age = k.It(_age); _answer = k.It(_answer); _dark = k.It(_dark); }

    public static string Clock(double seconds) { var s = (int)Math.Ceiling(seconds); return $"{s / 60:00}:{s % 60:00}"; }

    /// <summary>Nobody else is in the world yet, so a call goes unanswered unless a test answers it.</summary>
    public void Call() { if (_answer is >= 0 and <= 8) return; _answer = 0; _heardBy = 0; Called?.Invoke(); }
    /// <summary>So many others have heard the call.</summary>
    public void Heard(int others) => _heardBy = others;
    /// <summary>Who could reach the body, in words. Nothing if nobody is there.</summary>
    public void Near(string? who) => _near.Text = who ?? _nobody;
    /// <summary>A life the server has sent anew takes the place of the one before.</summary>
    internal void Take(LiveCombat fight) => _fight = fight;

    /// <summary>Clear the screen and look around, or come back to the choices.</summary>
    public void Watch(bool watching)
    {
        if (Watching == watching) return;
        Watching = watching; _watching.Visible = watching; _panels.Visible = !watching; Focus();
        WatchingChanged?.Invoke(watching);
    }

    /// <summary>Letting go can't be undone, so it asks twice.</summary>
    private void LetGo()
    {
        if (_sure <= 0) { _sure = 4; _let.Text = Ui.Word(_content, "fallen.sure"); return; }
        if (!Among) _fight.LetGo(); HasLetGo?.Invoke();   // among others the server says when it is over
    }

    /// <summary>Go dark. True once nothing can be seen.</summary>
    public bool FadeOut(float dt) { Watch(false); _dark += dt / 1.6f; _veil.Color = _veil.Color with { A = Mathf.Clamp(_dark, 0, 1) }; return Dark; }
    public bool Dark => _dark >= 1.1f;
    internal Button HelpButton => _call;
    internal Button LetGoButton => _let;
    /// <summary>Begin with the first choice, so that keys and gamepads have somewhere to go from.</summary>
    public void Focus() { if (_shown && !Watching) _call.GrabFocus(); }

    /// <summary>The hour, as a ring that empties.</summary>
    private sealed partial class Dial : Control
    {
        private float _share = 1; private Color _tint;
        public Dial() => MouseFilter = MouseFilterEnum.Ignore;
        public void Set(float share, Color tint) { _share = share; _tint = tint; QueueRedraw(); }
        public override void _Draw()
        {
            var c = Size / 2; var r = Math.Min(c.X, c.Y) - 8;
            DrawCircle(c, r, new Color("090c16") with { A = 0.86f }); DrawArc(c, r, 0, Mathf.Tau, 128, new Color("26304c"), 9, true);
            if (_share > 0.001f) DrawArc(c, r, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * _share, 128, _tint, 9, true);
        }
    }
}
