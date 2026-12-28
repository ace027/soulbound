using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>A dressed model that plays clips, flashes when hit and stands on the ground.</summary>
public abstract partial class Actor : Node3D
{
    private readonly HashSet<string> _loops = [];
    private AnimationPlayer _clips = null!;
    private List<MeshInstance3D> _parts = [];
    protected IReadOnlyList<MeshInstance3D> Parts => _parts;
    private float _flash;
    private Color _flashColor;

    protected Node3D Model { get; private set; } = null!;
    protected Skeleton3D Bones { get; private set; } = null!;
    protected World World { get; private set; } = null!;
    protected string Clip { get; private set; } = "";
    public float Yaw { get; set; }
    public Vector3 Facing => new(Mathf.Sin(Yaw), 0, Mathf.Cos(Yaw));   // models face +Z

    protected void Load(World world, string model, params string[] loops)
    {
        World = world;
        Model = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>(); AddChild(Model);
        _parts = Look.Dress(Model);
        _clips = (AnimationPlayer)Model.FindChild("AnimationPlayer", true, false); Bones = (Skeleton3D)Model.FindChild("Skeleton3D", true, false);
        foreach (var loop in loops) { _loops.Add(loop); _clips.GetAnimation(loop).LoopMode = Animation.LoopModeEnum.Linear; }
    }

    /// <summary>Loops keep going when asked for again; everything else starts over.</summary>
    protected void Show(string clip, float blend = 0.12f, float speed = 1)
    {
        if (Clip == clip && _loops.Contains(clip)) { _clips.SpeedScale = speed; return; }
        Clip = clip; _clips.SpeedScale = speed;
        _clips.Play(clip, blend); if (!_loops.Contains(clip)) _clips.Seek(0, false);
    }

    /// <summary>Change how fast the current clip plays.</summary>
    protected void Pace(float speed) => _clips.SpeedScale = speed;

    protected MeshInstance3D? Part(string name) => _parts.Find(p => p.Name.ToString().StartsWith(name));

    public void Flash(Color color, float strength = 0.75f) { _flashColor = color; _flash = strength; }

    /// <summary>Turn the whole body toward one color, eyes and outline too, until told otherwise. 0 is its own look, 1 is all light.</summary>
    protected void Shine(Color color, float amount)
    {
        _flash = 0; foreach (var p in _parts) { p.SetInstanceShaderParameter("flash", new Color(color, amount)); p.SetInstanceShaderParameter("shine", new Color(color, amount)); }
    }

    protected void Settle(float dt)
    {
        Rotation = new Vector3(0, Yaw, 0);
        if (_flash <= 0) return;
        _flash = Mathf.Max(0, _flash - dt * 5);
        foreach (var p in _parts) p.SetInstanceShaderParameter("flash", new Color(_flashColor, _flash));
    }

    protected static float YawTo(Vector3 d) => Mathf.Atan2(d.X, d.Z);
    protected void TurnToward(float yaw, float rate, float dt) => Yaw += Mathf.Clamp(Mathf.AngleDifference(Yaw, yaw), -rate * dt, rate * dt);
}
