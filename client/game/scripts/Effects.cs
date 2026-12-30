using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>Short-lived things: blade arcs, sparks, dust, numbers and flashes.</summary>
public partial class Effects : Node3D
{
    private readonly List<(Node3D Node, float Life, Action<float>? Tick)> _live = [];
    private readonly List<float> _ages = [];
    private readonly Dictionary<Node3D, Actor> _swungBy = [];
    private readonly ArrayMesh _arc = Meshes.Crescent(0.55f, 2.35f, 175);
    private readonly QuadMesh _quad = new() { Size = new Vector2(2, 2) };
    private static readonly Font Numbers = new SystemFont { FontNames = ["Segoe UI", "Noto Sans", "Arial"], FontWeight = 800 };

    /// <summary>How hard the camera should shake right now, 0 to 1.</summary>
    public float Shake { get; set; }

    private T Add<T>(T node, Vector3 at, float life, Action<float>? tick = null) where T : Node3D
    {
        AddChild(node); node.GlobalPosition = at; _live.Add((node, life, tick)); _ages.Add(0); tick?.Invoke(0);
        return node;
    }

    public override void _Process(double delta)
    {
        Shake = Mathf.Max(0, Shake - (float)delta * 3.2f);
        for (var i = _live.Count - 1; i >= 0; i--)
        {
            var (node, life, tick) = _live[i]; if (_swungBy.TryGetValue(node, out var by) && IsInstanceValid(by) && by.Frozen) continue;   // the arc hangs in the air with the blade
            _ages[i] += (float)delta;
            if (_ages[i] >= life) { _swungBy.Remove(node); node.QueueFree(); _live.RemoveAt(i); _ages.RemoveAt(i); }
            else tick?.Invoke(_ages[i] / life);
        }
    }

    /// <param name="tint">The color of the arc, or null for the usual: gold for a heavy blow, pale blue for the rest.</param>
    public void Slash(Actor by, int step, float size = 1, Color? tint = null)
    {
        var look = Look.Of("slash", ("tint", tint ?? (step == 2 ? new Color("ffd98a") : new Color("9fe6ff"))));
        var arc = Add(new MeshInstance3D { Mesh = _arc, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }, by.GlobalPosition + Vector3.Up * 1.02f * size, 0.24f, t => look.SetShaderParameter("age", t)); _swungBy[arc] = by;
        // First from the right shoulder down, then back up, then straight down from above.
        var tilt = step switch { 0 => new Basis(Vector3.Back, 0.55f) * Basis.FromScale(new Vector3(1, 1, 1)), 1 => new Basis(Vector3.Back, 0.30f) * Basis.FromScale(new Vector3(-1, 1, 1)), _ => new Basis(Vector3.Back, 1.45f) };
        arc.GlobalBasis = (new Basis(Vector3.Up, by.Rotation.Y) * tilt).Scaled(Vector3.One * size);
    }

    /// <summary>A spell crossing the field.</summary>
    public void Bolt(Vector3 from, Vector3 to, float seconds, Color tint)
    {
        var orb = new MeshInstance3D { Mesh = Meshes.Diamond(0.22f, Look.Of("toon", ("base_color", tint.Lightened(0.35f)), ("glow", 2.2f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        var trail = 0; Add(orb, from, seconds, t => { orb.GlobalPosition = from.Lerp(to, t); orb.Rotation = new Vector3(t * 9, t * 14, 0); if ((int)(t * 9) > trail) { trail++; Ring(orb.GlobalPosition, 0.45f, tint, 0.25f); } });
    }

    public void Glint(Vector3 at) => Ring(at, 0.35f, new Color("9fe6ff"), 0.25f);

    public void Ring(Vector3 at, float size, Color tint, float seconds, float burst = 1)
    {
        var look = Look.Of("ring", ("tint", tint), ("burst", burst));
        Add(new MeshInstance3D { Mesh = _quad, MaterialOverride = look, Scale = Vector3.One * size, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 2 }, at, seconds, t => look.SetShaderParameter("age", t));
    }

    /// <summary>Light drawn in to a point.</summary>
    public void Gather(Vector3 at, float size, Color tint)
    {
        var look = Look.Of("ring", ("tint", tint), ("burst", 0.7f)); var ring = new MeshInstance3D { Mesh = _quad, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 2 };
        Add(ring, at, 0.3f, t => { ring.Scale = Vector3.One * size * (1.05f - t); look.SetShaderParameter("age", 0.25f + t * 0.35f); });
    }

    /// <summary>A heavy attack is being charged: light runs into the hand, a full charge bursts once, and then the hand beats steadily. So it can be told from its movement as well as from its color.</summary>
    /// <param name="charge">From 0 to 1.</param>
    /// <param name="just">It became full just now.</param>
    public void Charge(Vector3 hand, Vector3 feet, float tall, float charge, bool just)
    {
        var gold = new Color("ffc24a"); if (charge < 1) { Gather(hand, (0.5f + 0.9f * charge) * tall, gold); return; }
        Ring(hand, (just ? 1.6f : 0.9f) * tall, gold, 0.35f, just ? 1 : 0); if (just) Wave(feet, 1.8f * tall, gold, 0.4f);
    }

    /// <summary>A ring that runs out over the ground.</summary>
    public void Wave(Vector3 at, float meters, Color tint, float seconds)
    {
        var look = Look.Of("wave", ("tint", tint)); var sheet = new MeshInstance3D { Mesh = _quad, MaterialOverride = look, RotationDegrees = new Vector3(-90, 0, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Add(sheet, at + Vector3.Up * 0.25f, seconds, t => { sheet.Scale = Vector3.One * meters * (1 - Mathf.Pow(1 - t, 2.5f)); look.SetShaderParameter("age", t); });
    }

    /// <summary>A shaft of light from the sky to a point, gone in a moment.</summary>
    public void Pillar(Vector3 at, Color tint)
    {
        var look = Look.Of("toon", ("base_color", tint), ("glow", 3f)); var shaft = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 0.12f, Height = 40, RadialSegments = 6, Rings = 0 }, MaterialOverride = look, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        Add(shaft, at + Vector3.Up * 20, 0.35f, t => shaft.Scale = new Vector3(1 - t, 1, 1 - t)); Ring(at + Vector3.Up * 0.8f, 3.4f, tint, 0.4f);
    }

    public void Sparks(Vector3 at, Vector3 way, Color tint, int count, float speed)
    {
        var p = new GpuParticles3D
        {
            Amount = count, Lifetime = 0.45, OneShot = true, Explosiveness = 1, DrawPass1 = Meshes.Diamond(0.045f, Look.Of("toon", ("base_color", tint), ("glow", 1.8f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { Direction = (way + Vector3.Up * 0.5f).Normalized(), Spread = 55, InitialVelocityMin = speed * 0.4f, InitialVelocityMax = speed, Gravity = new Vector3(0, -9, 0), DampingMin = 3, DampingMax = 6, ScaleMin = 0.5f, ScaleMax = 1.3f, ScaleCurve = Meshes.Shrink() },
        };
        Add(p, at, 0.7f); p.Emitting = true;
    }

    public void Dust(Vector3 at, int count)
    {
        var p = new GpuParticles3D
        {
            Amount = count, Lifetime = 0.55, OneShot = true, Explosiveness = 0.9f, DrawPass1 = Puff, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.25f, Direction = Vector3.Up, Spread = 80, InitialVelocityMin = 0.8f, InitialVelocityMax = 2.2f, Gravity = Vector3.Zero, DampingMin = 3, DampingMax = 5, ScaleMin = 0.5f, ScaleMax = 1.2f, ScaleCurve = Meshes.Swell() },
        };
        Add(p, at + Vector3.Up * 0.12f, 0.8f); p.Emitting = true;
    }

    private static readonly SphereMesh Puff = new() { Radius = 0.13f, Height = 0.26f, RadialSegments = 10, Rings = 6, Material = Look.Of("toon", ("base_color", new Color("f2e2bd")), ("shade_color", new Color("d8c4d8")), ("rim", 0f)) };

    public void Number(Vector3 at, string text, Color color, float size = 1, float scatter = 0.3f)
    {
        var label = new Label3D { Text = text, Font = Numbers, FontSize = (int)(64 * size), OutlineSize = 16, Modulate = color, OutlineModulate = color.Darkened(0.75f), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true, PixelSize = 0.0048f, RenderPriority = 10, OutlineRenderPriority = 9 };
        var start = at + new Vector3((float)GD.RandRange(-scatter, scatter), 0, (float)GD.RandRange(-scatter, scatter));
        Add(label, start, 0.95f, t =>
        {
            label.GlobalPosition = start + Vector3.Up * (0.75f * (1 - Mathf.Pow(1 - t, 3)));
            label.Scale = Vector3.One * (t < 0.12f ? Mathf.Lerp(1.7f, 1, t / 0.12f) : 1);
            var a = Mathf.Clamp((1 - t) * 3.5f, 0, 1); label.Modulate = color with { A = a }; label.OutlineModulate = color.Darkened(0.75f) with { A = a };
        });
    }

    private readonly List<(Vector3 At, ulong When)> _words = [];
    /// <summary>A name that has to be read. Those said at the same moment stand under each other, never over each other.</summary>
    public void Word(Vector3 at, string text, Color color, float size)
    {
        var now = Time.GetTicksMsec(); _words.RemoveAll(w => now - w.When > 700); var row = 0.62f * size;
        while (_words.Exists(w => new Vector2(w.At.X - at.X, w.At.Z - at.Z).Length() < 2 && Mathf.Abs(w.At.Y - at.Y) < row * 0.9f)) at.Y -= row;
        _words.Add((at, now)); Number(at, text, color, size, scatter: 0);
    }

    public void Wonder(Node3D over) => Number(over.GlobalPosition + Vector3.Up * 1.9f, "?", new Color("cfe0ff"), 1.6f);
    public void Notice(Node3D over) => Number(over.GlobalPosition + Vector3.Up * 1.9f, "!", new Color("ffcf4a"), 1.8f);
}
