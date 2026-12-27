using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A Dire Boar. It grazes until someone comes too close, then paws the ground, marks where it will strike and gores.</summary>
public partial class Boar : Actor
{
    private enum Mood { Graze, Wander, Home, Chase, WindUp, Gore, Hurt, Stagger, Dead }
    private const float WindUpSeconds = 0.70f, Impact = 0.11f, LaneLength = 3.6f, LaneWidth = 1.7f, StrikeFrom = 2.9f, Notice = 7.5f, GiveUp = 24;

    private readonly RandomNumberGenerator _rng = new();
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private Player _player = null!;
    private Mood _mood;
    private Vector3 _home, _goal, _strikeAt, _shoveWay;
    private float _timer, _shove, _speed, _sink;
    private bool _struck;
    private MeshInstance3D _lane = null!;
    private ShaderMaterial _laneLook = null!;

    public Foe Foe { get; private set; } = null!;
    public float Bulk => 0.85f;
    public bool Solid => _mood != Mood.Dead;
    public bool Angry => _mood is Mood.Chase or Mood.WindUp or Mood.Gore or Mood.Hurt or Mood.Stagger;
    /// <summary>Seconds until the blow lands, or null when none is coming. The test bot reads this the way a person reads the lane.</summary>
    public float? BlowIn => _mood == Mood.WindUp ? _timer + Impact : _mood == Mood.Gore && !_struck ? _timer - (0.6f - Impact) : null;
    public System.Action<Boar, Blow>? Attacked;

    public void Setup(World world, LiveCombat fight, Effects effects, Player player, Vector3 home, ulong seed)
    {
        _fight = fight; _effects = effects; _player = player; _home = home; _rng.Seed = seed;
        Load(world, "dire_boar", "idle", "graze", "walk", "charge");
        _laneLook = Look.Of("warning"); _lane = new MeshInstance3D { Mesh = LaneMesh(home), MaterialOverride = _laneLook, Visible = false, TopLevel = true, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(_lane);
        Reset();
    }

    public void Reset()
    {
        Foe = Combat.MakeFoe(_fight.Life.Content, _fight.Life.Content.Creatures["dire_boar"], 1);
        Position = World.On(_home.X, _home.Z); Yaw = _rng.RandfRange(0, Mathf.Tau); _sink = 0; Model.Position = Vector3.Zero; Visible = true;
        Calm();
    }

    private void Calm() { _mood = Mood.Graze; _timer = _rng.RandfRange(3, 8); _lane.Visible = false; Show(_rng.Randf() < 0.6f ? "graze" : "idle", 0.3f); }

    public void Step(float dt)
    {
        _timer -= dt; _shove = Mathf.MoveToward(_shove, 0, dt * 12);
        var to = _player.Position - Position; to.Y = 0; var gap = to.Length(); var want = 0f;
        switch (_mood)
        {
            case Mood.Graze:
                if (_timer <= 0) { _mood = Mood.Wander; _goal = _home + new Vector3(_rng.RandfRange(-7, 7), 0, _rng.RandfRange(-7, 7)); _timer = 8; }
                Watch(gap);
                break;
            case Mood.Wander:
                var way = _goal - Position; way.Y = 0;
                if (way.Length() < 0.6f || _timer <= 0) { Calm(); break; }
                TurnToward(YawTo(way), 2.2f, dt); want = 1.3f; Show("walk", 0.25f, 1.1f);
                Watch(gap);
                break;
            case Mood.Home:   // it gave up: walk back and heal, so the edge of safe ground can't be used to wear it down
                var back = _home - Position; back.Y = 0; Foe.Hp = System.Math.Min(Foe.MaxHp, Foe.Hp + Foe.MaxHp * 0.2 * dt);
                if (back.Length() < 1.5f || _timer <= 0) { Foe.Hp = Foe.MaxHp; Calm(); break; }
                TurnToward(YawTo(back), 5, dt); want = 4.5f; Show("walk", 0.2f, 2.6f);
                break;
            case Mood.Chase:
                if (_player.Down || gap > GiveUp || World.Safe(_player.Position) || (!_fight.InFight && _timer <= 0)) { GoHome(); break; }
                TurnToward(YawTo(to), 5.5f, dt);
                if (gap > StrikeFrom) { want = gap > 5 ? 7.0f : 3.4f; Show(gap > 5 ? "charge" : "walk", 0.15f, gap > 5 ? 1 : 2.1f); }
                else
                {
                    Show("idle", 0.2f);
                    if (Mathf.Abs(Mathf.AngleDifference(Yaw, YawTo(to))) < 0.5f && _fight.InFight && Foe.NextAttack - _fight.Time <= WindUpSeconds + Impact) WindUp();
                }
                break;
            case Mood.WindUp:
                if (_timer > WindUpSeconds * 0.45f) { TurnToward(YawTo(to), 4.0f, dt); LayLane(); }   // after this the lane is a promise
                _laneLook.SetShaderParameter("fill", 1 - (_timer + Impact) / (WindUpSeconds + Impact));
                if (_timer <= 0) { _mood = Mood.Gore; _timer = 0.6f; _struck = false; Show("gore", 0.03f); _effects.Dust(Position - Facing * 0.8f, 10); }
                break;
            case Mood.Gore:
                var age = 0.6f - _timer; if (age < Impact + 0.05f) want = 5.5f;
                _laneLook.SetShaderParameter("fill", 1f);
                if (!_struck && age >= Impact) Strike();
                if (_struck) _laneLook.SetShaderParameter("fade", Mathf.Clamp(1 - (age - Impact) * 6, 0, 1));
                if (_timer <= 0) Hunt();
                break;
            case Mood.Hurt or Mood.Stagger:
                if (_timer <= 0) Hunt();
                break;
            case Mood.Dead:
                if (_timer < 2.2f) { _sink += dt * 0.35f; Model.Position = new Vector3(0, -_sink, 0); }
                if (_timer <= 0) Visible = false;
                if (_timer <= -7) Reset();
                break;
        }
        _speed = Mathf.Lerp(_speed, want, 1 - Mathf.Exp(-10 * dt));
        var at = World.Clear(Position + (Facing * _speed + _shoveWay * _shove) * dt, 0.7f);
        if (Solid && !_player.Down) { var off = at - _player.Position; off.Y = 0; if (off.Length() < 1.15f) at = _player.Position + (off.LengthSquared() < 1e-4f ? -Facing : off.Normalized()) * 1.15f; }
        at.Y = World.Height(at.X, at.Z); Position = at;
        Settle(dt);
        // Lie along the slope.
        var up = World.Normal(at.X, at.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized();
        Basis = new Basis(up.Cross(f).Normalized(), up, f);
    }

    private void Watch(float gap) { if (gap < Notice && !_player.Down && !World.Safe(_player.Position)) { _fight.Engage(Foe); _effects.Notice(this); Hunt(); } }
    private void GoHome() { _mood = Mood.Home; _timer = 20; _lane.Visible = false; }
    private void Hunt() { _mood = Mood.Chase; _timer = 6; _lane.Visible = false; }
    public void Forget() { if (Solid) { Foe.Hp = Foe.MaxHp; Calm(); } }

    private void WindUp()
    {
        _mood = Mood.WindUp; _timer = WindUpSeconds; Show("windup", 0.08f);
        _laneLook.SetShaderParameter("fade", 1f); _laneLook.SetShaderParameter("fill", 0f); LayLane(); _lane.Visible = true; Flash(new Color("ff8a4a"), 0.35f);
    }

    private void Strike()
    {
        _struck = true;
        var p = (_player.Position - _strikeAt).Rotated(Vector3.Up, -_laneYaw);   // the player in the lane's own space
        var reaches = Mathf.Abs(p.X) < LaneWidth * 0.5f + 0.25f && p.Z > -0.3f && p.Z < LaneLength + 0.25f && _player.Position.Y < World.Height(_player.Position.X, _player.Position.Z) + 1.1f;
        if (_fight.FoeStrikes(Foe, reaches) is not { } blow) return;
        if (blow.Outcome is BlowOutcome.Parried) { _shove = blow.Staggers ? 6 : 3; _shoveWay = -Facing; if (blow.Staggers) { _mood = Mood.Stagger; _timer = (float)_fight.Life.Content.Config.Assumed.LiveCombat.StaggerSeconds; _lane.Visible = false; Show("stagger", 0.03f, 1.2f / _timer); } }
        Attacked?.Invoke(this, blow);
    }

    public void Hurt(Vector3 from, int step)
    {
        Flash(Colors.White, 0.45f); _shoveWay = ((Position - from) with { Y = 0 }).Normalized(); _shove = step == 2 ? 4.5f : 1.8f;
        if (!Foe.Alive) { _mood = Mood.Dead; _timer = 4; _lane.Visible = false; Show("down", 0.06f); return; }
        // It only flinches between attacks: a swing never cancels a blow that is already marked.
        if (_mood is Mood.WindUp or Mood.Gore or Mood.Stagger) return;
        _mood = Mood.Hurt; _timer = 0.28f; Show("hurt", 0.03f);
    }

    public Vector3 KeepOut(Vector3 p, float radius)
    {
        var off = p - Position; off.Y = 0; var min = Bulk + radius - 0.15f;
        return off.Length() >= min ? p : (Position + (off.LengthSquared() < 1e-4f ? Facing : off.Normalized()) * min) with { Y = p.Y };
    }

    // ---- the warning lane -------------------------------------------------------

    private float _laneYaw;

    private void LayLane()
    {
        _strikeAt = Position; _laneYaw = Yaw;
        _lane.Mesh = LaneMesh(Position); _lane.GlobalTransform = new Transform3D(Basis.Identity, Vector3.Zero);
    }

    /// <summary>A strip that follows the ground from the creature forward.</summary>
    private ArrayMesh LaneMesh(Vector3 from)
    {
        const int along = 10, across = 4; var f = Facing; var s = new Vector3(f.Z, 0, -f.X);
        var v = new Vector3[(along + 1) * (across + 1)]; var uv = new Vector2[v.Length]; var idx = new int[along * across * 6]; var t = 0;
        for (var i = 0; i <= along; i++)
            for (var j = 0; j <= across; j++)
            {
                var p = from + f * (LaneLength * i / along) + s * (LaneWidth * (j / (float)across - 0.5f)); p.Y = World.Height(p.X, p.Z) + 0.10f;
                v[i * (across + 1) + j] = p; uv[i * (across + 1) + j] = new Vector2(j / (float)across, i / (float)along);
            }
        for (var i = 0; i < along; i++)
            for (var j = 0; j < across; j++) { var k = i * (across + 1) + j; idx[t++] = k; idx[t++] = k + 1; idx[t++] = k + across + 1; idx[t++] = k + 1; idx[t++] = k + across + 2; idx[t++] = k + across + 1; }
        return Meshes.Of(v, null, null, uv, idx);
    }
}
