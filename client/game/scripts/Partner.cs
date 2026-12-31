using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Another player, with a plate over their head. Their game moves them; this one shows what the server says of it, a moment later.</summary>
public sealed partial class Partner : Actor
{
    private Label3D _plate = null!;
    /// <summary>From nearer than this the plate says more than a name.</summary>
    private const float Close = 15;
    private MeshInstance3D? _sword;
    private Body _body = null!;
    private Doing _doing;
    private double _since = -1;
    private float _lift, _speed, _busy;
    private bool _seen;

    public string Called { get; private set; } = "";
    public string Race { get; private set; } = "";
    /// <summary>Tells them from whoever had their number before.</summary>
    public byte Came { get; private set; }
    public bool Down => _doing == Doing.Down;
    /// <summary>On the deck of a boat.</summary>
    public bool Sails => _doing == Doing.Sail;
    public float Pace => _speed;
    /// <summary>How high the beast that carries them does so, or 0.</summary>
    public float Saddle { get; set; }
    /// <summary>How high above the ground they are now.</summary>
    public float Seat => Model.Position.Y;
    private List<string> _ails = [];
    public bool Suffers(string effect) => _ails.Contains(effect);
    /// <summary>What the plate says, for the tests.</summary>
    internal string Plate => _plate.Text;

    public float Tall => _body.Tall;
    /// <summary>They charge a heavy attack: whether it is full, whether it is time for the next sign, and whether it became full just now.</summary>
    public event Action<bool, bool, bool>? Gathers;
    private const float PulseEvery = 0.25f;
    private float _chargeAge;
    private bool _full;
    /// <summary>A projection left the hand, a Surge began, or they took a stance or left it.</summary>
    public event Action<string>? Waved;
    public event Action? Surged;
    public event Action<string?>? Stood;
    private bool _surging;
    private string _stance = "";
    private double _wavedAt = -1;

    private void Wields(FighterView v, ContentSet content, double time)
    {
        if (v.Surging && !_surging) Surged?.Invoke(); _surging = v.Surging; if (v.Stance != _stance) { _stance = v.Stance; Stood?.Invoke(v.Stance == "" ? null : v.Stance); } if (_sword is not null) _sword.MaterialOverlay = v.Imbued ? Held.Line : null;
        if (v.Doing == Doing.Strike && v.Since != _wavedAt && time - v.Since >= content.Config.Assumed.LiveCombat.WaveLeavesAt * content.Config.Assumed.Combat.PlayerAttackIntervalSeconds && WillTechnique.Of(v.Skill) is { } t && content.Will.Forms[t.Form].Ranged) { _wavedAt = v.Since; Waved?.Invoke(v.Skill); }
    }

    public void Setup(World world, ContentSet content, FighterView v)
    {
        Called = v.Name; Race = v.Race; Came = v.Came; Name = $"player_{v.Number}"; _body = Body.Of(content, content.Races[v.Race]); Load(world, _body.Model, "idle", "ready", "walk", "run", "sprint", "guard", "fall"); Model.Scale = _body.Stretch; _sword = Part("sword");
        AddChild(_plate = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, PixelSize = 0.0011f, FontSize = 30, OutlineSize = 10, Position = Vector3.Up * (2.05f * _body.Tall + 0.15f), Font = Hud.Strong, NoDepthTest = true });
    }

    public void Follow(FighterView v, double heard, double time, ContentSet content, float dt)
    {
        _ails = Suffering.Read(content, v.Ails).Ails; var late = (float)Math.Clamp(time - heard, 0, 0.25); var to = v.At + v.Velocity * late; var on = World.On(to.X, to.Y); var lift = v.Height - World.Floor(new(v.At.X, v.Height, v.At.Y)); if (lift < 0.6f) lift = 0; on.Y = World.Floor(on with { Y = Math.Max(on.Y, v.Height) }); if (v.Doing == Doing.Sail) (on.Y, lift) = (v.Height, 0); var off = ((on - Position) with { Y = 0 }).Length();
        _lift = Mathf.Lerp(_lift, lift, 1 - Mathf.Exp(-18 * dt)); var ease = 1 - Mathf.Exp(-16 * dt); var stand = Position - Vector3.Up * _lift;
        Position = (!_seen || off > 4 ? on : stand.Lerp(on, ease)) + Vector3.Up * _lift; if (_seen) TurnToward(v.Yaw, 16, dt); else Yaw = v.Yaw; _seen = true;
        _speed = Mathf.Lerp(_speed, v.Velocity.Length(), ease); _busy -= dt; Act(v, (float)(time - v.Since), content);
        if (_sword is not null) _sword.Visible = v.Doing is Doing.Guard or Doing.Swing or Doing.Strike or Doing.Charge || _armed > time && v.Doing != Doing.Cast; if (v.Doing is Doing.Guard or Doing.Swing or Doing.Strike or Doing.Charge or Doing.Dodge) _armed = time + 2.5;
        // Many names in one place would cover each other. Far off only the name is left, unless they are hurt.
        var near = v.Health < v.MostHealth / 2 || (GetViewport().GetCamera3D() is { } eye ? eye.GlobalPosition.DistanceTo(Position) : 0) < Close;
        _plate.Text = v.Name + (v.Wanted ? $", {content.Name("title", "wanted")}" : "") + (v.Oathbreaker ? $", {content.Name("title", "oathbreaker")}" : "") + (!near ? "" : "\n" + Ui.Word(content, "together.plate", content.Name("race", v.Race), v.Level, $"{Math.Ceiling(v.Health):0}", $"{v.MostHealth:0}")) + (v.Health <= 0 ? "\n" + Ui.Word(content, "together.down") : v.Adrift ? "\n" + Ui.Word(content, "together.adrift") : "") + (v.Ails == 0 ? "" : "\n" + string.Join(" ", Suffering.Read(content, v.Ails).Ails.Select(a => $"{Marks.Sign(a)} {content.Name("effect", a)}")));
        Wields(v, content, time); if (near && v.Surging) _plate.Text += "\n" + Ui.Word(content, "will.plate_surge"); if (near && v.Stance != "") _plate.Text += "\n" + content.Name("skill", v.Stance);
        _plate.Modulate = v.Health <= 0 ? Hud.Foe : v.Adrift ? Hud.Dim : Hud.Ink; Model.Position = Vector3.Up * Mathf.MoveToward(Model.Position.Y, Saddle, dt * 8); Settle(dt); Hang(dt);
    }
    private double _armed;

    /// <summary>A strike against a spell comes sooner.</summary>
    private static StrikeLook Blow(FighterView v, ContentSet content) => StrikeLook.Of(v.Skill) is var look && v.Step > 0 ? look.In(content.Will.Imbuing.StrikesCastersInSeconds) : look;

    /// <param name="age">For how long it has been doing this.</param>
    private void Act(FighterView v, float age, ContentSet content)
    {
        var threw = _doing == Doing.Cast && v.Doing == Doing.Nothing;
        var began = v.Doing != _doing || v.Since != _since; var rose = _doing == Doing.Down && v.Doing != Doing.Down; _doing = v.Doing; _since = v.Since; if (v.Doing == Doing.Charge) Gathers?.Invoke(v.Step > 0, (int)(age / PulseEvery) != (int)(_chargeAge / PulseEvery), v.Step > 0 && !_full); _full = v.Doing == Doing.Charge && v.Step > 0; _chargeAge = age;
        if (rose) { Show("rise", 0); _busy = 1.6f; return; }
        if (began)
            switch (v.Doing)
            {
                case Doing.Swing: Show($"swing{v.Step + 1}", 0.05f); return;
                case Doing.Strike: var look = Blow(v, content); Show(look.Clip, 0.06f, look.TopOfClip / look.Wind); return;
                case Doing.Cast: Show("guard", 0.12f); return;
                case Doing.Charge: Show("swing3", 0.08f, Player.RaisedAt / Player.RaisedIn); return;
                case Doing.Leap: Show(v.Skill == "tactical_retreat" ? "dodge" : "sprint", 0.04f, 1.6f); return;
                case Doing.Raise: Show(v.Skill is "light_flare" or "radiant_burst" ? "parry" : "guard", 0.08f, 0.6f); return;
                case Doing.Cry: Show("parry", 0.05f, 0.55f); return;
                case Doing.Dodge: Show("dodge", 0.04f, 1.2f); return;
                case Doing.Jump: Show("jump", 0.06f, 1.4f); return;
                case Doing.Down: Show("down", 0.08f); return;
            }
        if (threw) { Show("swing2", 0.03f, 1.5f); _busy = 0.32f; return; }
        if (v.Doing == Doing.Charge && age >= Player.RaisedIn) Pace(0);
        if (v.Doing == Doing.Strike && age >= Blow(v, content).Wind) Pace(1);
        if (v.Doing is Doing.Guard or Doing.Help) { Show("guard", 0.05f); return; }
        if (v.Doing == Doing.Sail) { Show("idle", 0.2f); return; }
        if (v.Doing != Doing.Nothing || _busy > 0) return;
        if (Saddle > 0) { Show("idle", 0.25f); return; }   // there is no clip for riding yet
        if (_speed > 6.4f) Show("sprint", 0.15f, _speed / 8 / _body.Step); else if (_speed > 2.6f) Show("run", 0.12f, _speed / 5 / _body.Step); else if (_speed > 0.35f) Show("walk", 0.15f, _speed / 1.6f / _body.Step); else Show("idle", 0.22f);
    }
}
