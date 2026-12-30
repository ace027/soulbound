using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>A dressed model that plays clips, flashes when hit and stands on the ground.</summary>
public abstract partial class Actor : Node3D
{
    private readonly HashSet<string> _loops = [];
    private AnimationPlayer _clips = null!;
    private string _model = "";
    private List<MeshInstance3D> _parts = [];
    protected IReadOnlyList<MeshInstance3D> Parts => _parts;
    private float _flash;
    private Color _flashColor;

    /// <summary>Holds the model, so that a freeze can keep it in place while the actor moves on. Everything else moves the model inside it.</summary>
    private readonly Node3D _stage = new() { Name = "stage" };
    protected Node3D Model { get; private set; } = null!;
    protected Skeleton3D Bones { get; private set; } = null!;
    protected World World { get; private protected set; } = null!;
    protected string Clip { get; private set; } = "";
    public float Yaw { get; set; }
    public Vector3 Facing => new(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw));   // models face +Z

    private static readonly Dictionary<string, PackedScene> Scenes = [];
    /// <summary>A model from the disk. It is kept, because reading the Human again takes 70 ms, and creatures come and go while the player walks.</summary>
    internal static PackedScene Scene(string model) => Scenes.TryGetValue(model, out var known) ? known : Scenes[model] = GD.Load<PackedScene>($"res://models/{model}.glb");
    /// <summary>Let go of them all, before the game closes.</summary>
    internal static void ForgetScenes() => Scenes.Clear();

    protected void Load(World world, string model, params string[] loops)
    {
        World = world; _model = model;
        Model = Scene(model).Instantiate<Node3D>(); AddChild(_stage); _stage.AddChild(Model);
        _parts = Look.Dress(Model); Look.Quicken(_parts);
        _clips = (AnimationPlayer)Model.FindChild("AnimationPlayer", true, false); Bones = (Skeleton3D)Model.FindChild("Skeleton3D", true, false);
        foreach (var loop in loops) { _loops.Add(loop); _clips.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear; }
    }

    /// <summary>Loops keep going when asked for again; everything else starts over.</summary>
    protected void Show(string clip, float blend = 0.12f, float speed = 1)
    {
        if (Clip == clip && _loops.Contains(clip)) { Pace(speed); return; }
        Clip = clip; _lead = _hold = _behind = 0; _rate = 1; _sinceShown = 0; Pace(speed);   // a new move ends a freeze: nothing the player asks for waits for it
        _clips.Play(clip, blend); if (!_loops.Contains(clip)) _clips.Seek(0, false);
    }

    /// <summary>How many seconds of the current clip have been shown.</summary>
    protected float ClipAt => (float)_clips.CurrentAnimationPosition;

    /// <summary>Change how fast the current clip plays.</summary>
    protected void Pace(float speed) { _pace = speed; _clips.SpeedScale = speed * _rate; }

    /// <summary>The move being shown and how far along it is. Looks only.</summary>
    public void KeepLook(Keeper k)
    {
        var clip = k.It(Clip) ?? ""; var at = k.It(_clips.IsPlaying() ? _clips.CurrentAnimationPosition : 99); var pace = k.It(_pace); if (!k.Loading || !_clips.HasAnimation(clip)) return;
        Clip = ""; Show(clip, 0, pace); _clips.Seek(Math.Min(at, _clips.CurrentAnimationLength), true);
    }

    /// <summary>A second body that looks like this one and only stands there.</summary>
    public Node3D Double()
    {
        var other = (Node3D)Scene(_model).Instantiate(); var parts = Look.Dress(other); for (var i = 0; i < parts.Count && i < _parts.Count; i++) { parts[i].Visible = _parts[i].Visible; for (var s = 0; s < _parts[i].GetSurfaceOverrideMaterialCount(); s++) parts[i].SetSurfaceOverrideMaterial(s, _parts[i].GetSurfaceOverrideMaterial(s)); }
        return other;
    }

    protected MeshInstance3D? Part(string name) => _parts.Find(p => p.Name.ToString().StartsWith(name));

    public void Flash(Color color, float strength = 0.75f) { _flashColor = color; _flash = strength; }

    /// <summary>Turn the whole body toward one color, eyes and outline too, until told otherwise. 0 is its own look, 1 is all light.</summary>
    protected void Shine(Color color, float amount)
    {
        _flash = 0; foreach (var p in _parts) { p.SetInstanceShaderParameter(Names.Of("flash"), new Color(color, amount)); p.SetInstanceShaderParameter(Names.Of("shine"), new Color(color, amount)); }
    }

    protected void Settle(float dt)
    {
        Rotation = new Vector3(0, Yaw, 0);
        if (_flash <= 0) return;
        _flash = Mathf.Max(0, _flash - dt * 5);
        foreach (var p in _parts) p.SetInstanceShaderParameter(Names.Of("flash"), new Color(_flashColor, _flash));
    }

    // ---- the freeze when a blow lands --------------------------------------------

    private const float Rush = 2, Recoil = 0.033f, Tremble = 0.035f, Farthest = 1.2f;   // how fast it goes to catch up; seconds the struck one gets to start recoiling; meters it shakes; meters the picture may lag behind
    private float _pace = 1, _rate = 1, _sinceShown, _lead, _hold, _behind, _shaking;
    private Vector3 _heldAt, _lag;
    private bool _aside;

    /// <summary>Whether the picture stands still right now.</summary>
    public bool Frozen => _hold > 1e-4f && _lead <= 1e-4f;

    /// <summary>
    /// Stop the picture of this body for a moment, then let it catch up. Only the picture: where it is, what it does and when its blow lands go on as if nothing happened, because other players will share the fight.
    /// The one who was <paramref name="struck"/> also shakes, and if the blow made it recoil it first gets there.
    /// </summary>
    public void Freeze(float seconds, bool struck)
    {
        if (seconds <= _lead + _hold) return;
        _lead = struck && _sinceShown <= 0 ? Recoil : 0; _hold = seconds - _lead; _shaking = struck ? Tremble : 0; _heldAt = Position;
    }

    /// <summary>End a freeze at once, for a body that is suddenly somewhere else.</summary>
    protected void Thaw() { _lead = _hold = _behind = 0; _rate = 1; _lag = Vector3.Zero; _aside = false; _stage.Position = Vector3.Zero; Pace(_pace); }

    /// <summary>Keep the picture still, or behind, or let it catch up. Call it last in a step, once the body stands where it will.</summary>
    protected void Hang(float dt)
    {
        if (dt <= 0) return;
        _sinceShown += dt; var rate = 1f; var frozen = Frozen;
        if (_lead > 1e-4f) { _lead -= dt; rate = Rush; }
        else if (frozen) { _hold -= dt; rate = 0; }
        else if (_behind > 1e-4f) rate = Mathf.Min(Rush, 1 + _behind / dt);
        _behind += (1 - rate) * dt;
        if (rate != _rate) { _rate = rate; Pace(_pace); }
        if (!frozen && !_aside) return;
        _lag = frozen ? _heldAt - Position : _lag * Mathf.Exp(-22 * dt); if (_lag.Length() is < 0.002f or > Farthest) _lag = Vector3.Zero;
        var at = Basis.Inverse() * _lag; if (frozen) at.X += _shaking * Mathf.Cos(_hold * 60 * Mathf.Pi);   // from side to side, sixty times a second
        _aside = at != Vector3.Zero; _stage.Position = at;
    }

    /// <summary>Where a hand is, for a body that has hands.</summary>
    public Vector3 HandPosition(bool right = true) => Bones.GlobalTransform * Bones.GetBoneGlobalPose(Bones.FindBone(right ? "hand_R" : "hand_L")).Origin;

    protected static float YawTo(Vector3 d) => Mathf.Atan2(d.X, d.Z);
    protected void TurnToward(float yaw, float rate, float dt) => Yaw += Mathf.Clamp(Mathf.AngleDifference(Yaw, yaw), -rate * dt, rate * dt);

    /// <summary>Whether the face is the front of the head, and not only eyes and a mouth drawn on it. Hiding it would leave a hole.</summary>
    private static bool Closes(MeshInstance3D face) { for (var i = 0; i < face.Mesh.GetSurfaceCount(); i++) if (face.Mesh.SurfaceGetMaterial(i).ResourceName.EndsWith("_face")) return true; return false; }

    /// <summary>One plain color all over, for whoever wears the body of another until it has its own.</summary>
    protected void PaintPlain(Color color)
    {
        var main = Look.Alive(Look.Plain(color)); var dark = Look.Alive(Look.Plain(color.Darkened(0.30f))); var pale = Look.Alive(Look.Plain(color.Lightened(0.45f)));
        foreach (var part in Parts)
        {
            var name = part.Name.ToString(); if (name.StartsWith("face") && !Closes(part)) { part.Visible = false; continue; }
            if (name.StartsWith("sword")) continue;
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++) part.SetSurfaceOverrideMaterial(i, name.StartsWith("hair") ? dark : part.Mesh.SurfaceGetMaterial(i).ResourceName is "skin" ? pale : part.Mesh.SurfaceGetMaterial(i).ResourceName is "leather" or "cloth_slate" or "cloth_sash" ? dark : main);
        }
    }
}
