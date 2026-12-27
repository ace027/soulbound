using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.StressTest;

/// <summary>Pooled spell effects: a bolt with a trail, a ground warning, a burst and a light.</summary>
public partial class Effects : Node3D, IEffects
{
    // The eight aspect colors the Presentation tab names.
    public static readonly Color[] Aspects =
    {
        new(1f, 0.35f, 0.1f), new(0.1f, 0.8f, 0.75f), new(0.8f, 0.6f, 0.2f), new(0.65f, 1f, 0.7f),
        new(1f, 0.95f, 0.65f), new(0.45f, 0.15f, 0.8f), new(0.3f, 0.85f, 0.25f), new(0.55f, 0.65f, 0.75f),
    };

    internal const int PoolSize = 96, LightCount = 24;
    internal const float BoltTime = 0.6f, WarnTime = 0.9f, BurstTime = 1.1f;

    private sealed class Slot
    {
        public required MeshInstance3D Bolt, Warning;
        public required GpuParticles3D Trail, Burst;
        public SpellCast Cast;
        public float Start = -100;
        public bool Exploded = true;
    }

    private readonly List<Slot> _slots = new();
    private readonly List<(OmniLight3D Light, float[] Until)> _lights = new();
    private int _next, _nextLight;

    public int Active { get; private set; }

    public override void _Ready()
    {
        var glow = GlowTexture();
        var quad = Quad(glow, 0.35f);
        var bolt = new SphereMesh { Radius = 0.18f, Height = 0.36f, RadialSegments = 16, Rings = 8 };
        var plane = new PlaneMesh { Size = Vector2.One * 6f };
        var warn = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/telegraph.gdshader") };
        var boltMats = new StandardMaterial3D[Aspects.Length];
        for (int a = 0; a < Aspects.Length; a++)
            boltMats[a] = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Aspects[a] * 2f,
            };

        for (int i = 0; i < PoolSize; i++)
        {
            // Each slot keeps one aspect, so nothing is rebuilt while the test runs.
            int a = i % Aspects.Length;
            var s = new Slot
            {
                Bolt = new MeshInstance3D { Mesh = bolt, MaterialOverride = boltMats[a], Visible = false },
                Warning = new MeshInstance3D { Mesh = plane, MaterialOverride = warn, Visible = false },
                Trail = Particles(quad, a, 32, 0.45f, false),
                Burst = Particles(quad, a, 64, 0.9f, true),
            };
            foreach (var g in new GeometryInstance3D[] { s.Bolt, s.Warning })
                g.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            s.Warning.SetInstanceShaderParameter("tint", Aspects[a]);
            s.Bolt.AddChild(s.Trail);
            AddChild(s.Bolt); AddChild(s.Warning); AddChild(s.Burst);
            _slots.Add(s);
        }
        for (int i = 0; i < LightCount; i++)
        {
            var l = new OmniLight3D { OmniRange = 7, LightEnergy = 0, ShadowEnabled = false, Visible = false };
            AddChild(l);
            _lights.Add((l, new[] { 0f }));
        }
    }

    public void Launch(SpellCast cast, float time)
    {
        var s = _slots[_next];
        _next = (_next + 1) % _slots.Count;
        s.Cast = cast;
        s.Start = time;
        s.Exploded = false;
        s.Bolt.Visible = true;
        s.Trail.Emitting = true;
        s.Bolt.Position = cast.From;
        s.Warning.Visible = cast.Area;
        s.Warning.Position = cast.To + new Vector3(0, 0.12f, 0);
    }

    public void Advance(float time)
    {
        Active = 0;
        for (int i = 0; i < _slots.Count; i++)
        {
            var s = _slots[i];
            float age = time - s.Start, flight = s.Cast.Area ? WarnTime : BoltTime;
            if (age > flight + BurstTime) continue;
            Active++;
            if (!s.Exploded)
            {
                float t = Mathf.Clamp(age / flight, 0, 1);
                s.Bolt.Position = s.Cast.From.Lerp(s.Cast.To, t) + new Vector3(0, MathF.Sin(t * MathF.PI) * 2.5f, 0);
                if (s.Cast.Area) s.Warning.SetInstanceShaderParameter("progress", t);
                if (t < 1) continue;
                s.Exploded = true;
                s.Bolt.Visible = false;
                s.Trail.Emitting = false;
                s.Warning.Visible = false;
                s.Burst.Position = s.Cast.To + new Vector3(0, 0.4f, 0);
                s.Burst.Restart();
                var (light, until) = _lights[_nextLight];
                _nextLight = (_nextLight + 1) % _lights.Count;
                light.Position = s.Cast.To + new Vector3(0, 1.2f, 0);
                light.LightColor = Aspects[i % Aspects.Length];
                light.Visible = true;
                until[0] = time + 0.5f;
            }
        }
        foreach (var (light, until) in _lights)
        {
            if (!light.Visible) continue;
            light.LightEnergy = MathF.Max(0, (until[0] - time) * 8f);
            if (time >= until[0]) light.Visible = false;
        }
    }

    /// <summary>Clears every effect. Runs restart the clock, so old ones must not linger.</summary>
    public void Clear()
    {
        foreach (var s in _slots)
        {
            s.Start = -100;
            s.Exploded = true;
            s.Bolt.Visible = s.Warning.Visible = s.Trail.Emitting = s.Burst.Emitting = false;
        }
        foreach (var (light, until) in _lights) { light.Visible = false; until[0] = 0; }
    }

    /// <summary>The Battle Will aura each player carries.</summary>
    public static GpuParticles3D Aura(QuadMesh quad, int aspect)
    {
        var p = Particles(quad, aspect, 24, 0.8f, false);
        var m = (ParticleProcessMaterial)p.ProcessMaterial;
        m.EmissionSphereRadius = 0.5f;
        m.Gravity = new Vector3(0, 2.5f, 0);
        p.Emitting = true;
        return p;
    }

    private static GpuParticles3D Particles(QuadMesh quad, int aspect, int amount, float life, bool burst)
    {
        var fade = new Gradient();
        fade.SetColor(0, Aspects[aspect] * 1.6f);
        fade.SetColor(1, new Color(Aspects[aspect], 0));
        var m = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = burst ? 0.6f : 0.1f,
            Direction = Vector3.Up,
            Spread = burst ? 85 : 180,
            InitialVelocityMin = burst ? 3f : 0.2f,
            InitialVelocityMax = burst ? 8f : 0.6f,
            Gravity = burst ? new Vector3(0, -9, 0) : Vector3.Zero,
            ScaleMin = 0.5f,
            ScaleMax = 1.4f,
            ColorRamp = new GradientTexture1D { Gradient = fade },
        };
        return new GpuParticles3D
        {
            Amount = amount, Lifetime = life, OneShot = burst, Explosiveness = burst ? 0.95f : 0f,
            Emitting = false, ProcessMaterial = m, DrawPass1 = quad,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityAabb = new Aabb(new Vector3(-6, -3, -6), new Vector3(12, 9, 12)),
        };
    }

    public static QuadMesh Quad(Texture2D glow, float size) => new()
    {
        Size = Vector2.One * size,
        Material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = glow,
        },
    };

    public static Texture2D GlowTexture()
    {
        var g = new Gradient();
        g.SetColor(0, Colors.White);
        g.SetColor(1, new Color(1, 1, 1, 0));
        return new GradientTexture2D
        {
            Gradient = g, Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f),
        };
    }
}
