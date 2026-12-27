using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>
/// A small patch of the Sunfields: rolling meadow inside a ring of hills, with the shrine in the middle.
/// The ground is one grid of heights. The mesh is built from it and everything that walks reads it, so feet always meet the ground.
/// </summary>
public partial class World : Node3D
{
    public const float PlayRadius = 84;
    private const float Cell = 2, Half = 260;
    private const int Side = (int)(Half * 2 / Cell) + 1;
    private readonly float[] _heights = new float[Side * Side];
    private readonly List<(Vector2 At, float Radius)> _solid = [];
    private readonly FastNoiseLite _hills = new() { Seed = 11, Frequency = 0.011f, FractalOctaves = 3 };
    private readonly RandomNumberGenerator _rng = new() { Seed = 20261227 };
    private NoiseTexture2D _noise = null!;
    private Node3D _soul = null!;
    private double _time;

    private static readonly Vector2[] Trail = [new(0, 3), new(1, 10), new(-5, 19), new(-3, 31), new(8, 41), new(7, 56), new(-6, 70), new(-4, 96), new(4, 130)];

    public DirectionalLight3D Sun { get; private set; } = null!;

    public override void _Ready()
    {
        _noise = new NoiseTexture2D { Width = 512, Height = 512, Seamless = true, GenerateMipmaps = true, Normalize = true, Noise = new FastNoiseLite { Seed = 4, Frequency = 0.012f, FractalOctaves = 4 } };
        Shape();
        AddChild(new MeshInstance3D { Name = "Ground", Mesh = GroundMesh(), MaterialOverride = Look.Of("ground", ("noise_map", _noise)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Light();
        PlaceShrine();
        PlantTrees();
        PlantGrass();
        PlantSunblooms();
    }

    public override void _Process(double delta)
    {
        _time += delta;
        _soul.Position = _soul.Position with { Y = 1.72f + MathF.Sin((float)_time * 1.4f) * 0.07f };
        _soul.Rotation = new Vector3(0, (float)_time * 0.7f, 0);
    }

    // ---- the ground ----------------------------------------------------------

    /// <summary>The height of the ground, on the same triangles the mesh is drawn with.</summary>
    public float Height(float x, float z)
    {
        var fx = Math.Clamp((x + Half) / Cell, 0, Side - 1.001f); var fz = Math.Clamp((z + Half) / Cell, 0, Side - 1.001f);
        int i = (int)fx, j = (int)fz; fx -= i; fz -= j;
        float a = _heights[j * Side + i], b = _heights[j * Side + i + 1], c = _heights[(j + 1) * Side + i], d = _heights[(j + 1) * Side + i + 1];
        return fx + fz <= 1 ? a + (b - a) * fx + (c - a) * fz : d + (c - d) * (1 - fx) + (b - d) * (1 - fz);
    }

    /// <summary>The height of what a foot stands on: the ground, or the steps of the shrine.</summary>
    public float Floor(Vector3 p)
    {
        var r = new Vector2(p.X, p.Z).Length(); var h = Height(p.X, p.Z);
        return h + (r < 1.3f ? 0.42f : r < 1.72f ? 0.34f : r < 2.32f ? 0.16f : 0);
    }

    public Vector3 On(float x, float z) => new(x, Height(x, z), z);

    public Vector3 Normal(float x, float z) => new Vector3(Height(x - 1, z) - Height(x + 1, z), 2, Height(x, z - 1) - Height(x, z + 1)).Normalized();

    /// <summary>Keep something round inside the meadow and out of trees and rocks.</summary>
    public Vector3 Clear(Vector3 p, float radius)
    {
        var at = new Vector2(p.X, p.Z);
        foreach (var (center, r) in _solid)
        {
            var away = at - center; var min = r + radius;
            if (away.LengthSquared() < min * min) at = center + (away.LengthSquared() < 1e-6f ? Vector2.Right : away.Normalized()) * min;
        }
        if (at.Length() > PlayRadius) at = at.Normalized() * PlayRadius;
        return new Vector3(at.X, p.Y, at.Y);
    }

    private float PathWear(float x, float z)
    {
        var p = new Vector2(x, z); var best = 99f;
        for (var i = 0; i + 1 < Trail.Length; i++) best = Math.Min(best, Geometry2D.GetClosestPointToSegment(p, Trail[i], Trail[i + 1]).DistanceTo(p));
        best = Math.Min(best, Math.Max(0, p.Length() - 2.6f));
        return 1 - Mathf.SmoothStep(0.5f, 2.0f, best);
    }

    private void Shape()
    {
        for (var j = 0; j < Side; j++)
            for (var i = 0; i < Side; i++)
            {
                float x = i * Cell - Half, z = j * Cell - Half; var r = MathF.Sqrt(x * x + z * z);
                var roll = _hills.GetNoise2D(x, z) * 5.5f * Mathf.SmoothStep(4, 26, r);
                var ridge = 0.55f + 0.75f * _hills.GetNoise2D(x * 0.45f + 500, z * 0.45f);
                var rim = Mathf.SmoothStep(80, 210, r) * 62 * Math.Max(0.12f, ridge);
                _heights[j * Side + i] = roll + rim - PathWear(x, z) * 0.12f * Mathf.SmoothStep(3, 8, r);
            }
    }

    private ArrayMesh GroundMesh()
    {
        var v = new Vector3[Side * Side]; var n = new Vector3[v.Length]; var c = new Color[v.Length]; var idx = new int[(Side - 1) * (Side - 1) * 6];
        for (var j = 0; j < Side; j++)
            for (var i = 0; i < Side; i++)
            {
                float x = i * Cell - Half, z = j * Cell - Half; var k = j * Side + i;
                v[k] = new Vector3(x, _heights[k], z); n[k] = Normal(x, z); c[k] = new Color(PathWear(x, z), 0, 0);
            }
        var t = 0;
        for (var j = 0; j < Side - 1; j++)
            for (var i = 0; i < Side - 1; i++)
            {
                var a = j * Side + i;
                idx[t++] = a; idx[t++] = a + 1; idx[t++] = a + Side;
                idx[t++] = a + 1; idx[t++] = a + Side + 1; idx[t++] = a + Side;
            }
        return Meshes.Of(v, n, c, null, idx);
    }

    // ---- sky and sun ---------------------------------------------------------

    private void Light()
    {
        Sun = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-46, 142, 0), LightColor = new Color("fff1d6"), LightEnergy = 1.02f, ShadowEnabled = true, DirectionalShadowMaxDistance = 85,
            DirectionalShadowSplit1 = 0.09f, DirectionalShadowSplit2 = 0.24f, DirectionalShadowSplit3 = 0.52f, DirectionalShadowBlendSplits = true, ShadowBias = 0.03f, ShadowNormalBias = 1.2f, ShadowBlur = 0.7f,
        };
        AddChild(Sun);
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = Look.Of("sky", ("noise_map", _noise)), ProcessMode = Sky.ProcessModeEnum.Quality, RadianceSize = Sky.RadianceSizeEnum.Size32 },
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.4f, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                TonemapMode = Godot.Environment.ToneMapper.Linear, FogEnabled = true, FogLightColor = new Color("bfe0f5"), FogDensity = 0.0034f, FogSkyAffect = 0, FogSunScatter = 0.12f,
                GlowEnabled = true, GlowIntensity = 0.55f, GlowBloom = 0.04f, GlowHdrThreshold = 1.0f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
                AdjustmentEnabled = true, AdjustmentSaturation = 1.10f, AdjustmentContrast = 1.03f,
            },
        });
    }

    // ---- things that stand and grow --------------------------------------------

    private void PlaceShrine()
    {
        var shrine = GD.Load<PackedScene>("res://models/shrine.glb").Instantiate<Node3D>();
        AddChild(shrine); shrine.Position = On(0, 0); Look.Dress(shrine);
        _soul = (Node3D)shrine.FindChild("soul*", true, false);
        _solid.Add((Vector2.Zero, 0.42f)); _solid.Add((new Vector2(1.02f, 0), 0.32f)); _solid.Add((new Vector2(-1.02f, 0), 0.32f));
        shrine.AddChild(new OmniLight3D { Position = new Vector3(0, 1.7f, 0), LightColor = new Color("8fe9ff"), LightEnergy = 0.35f, OmniRange = 4.0f });
        var motes = new GpuParticles3D
        {
            Amount = 26, Lifetime = 5, Preprocess = 5, Position = new Vector3(0, 0.6f, 0), VisibilityAabb = new Aabb(-4, -1, -4, 8, 8, 8), DrawPass1 = Meshes.Diamond(0.035f, Look.Of("toon", ("base_color", new Color("b8f5ff")), ("glow", 2.0f))), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ProcessMaterial = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingRadius = 2.1f, EmissionRingInnerRadius = 0.4f, EmissionRingHeight = 0.4f, EmissionRingAxis = Vector3.Up, Gravity = new Vector3(0, 0.10f, 0), InitialVelocityMin = 0.05f, InitialVelocityMax = 0.25f, Direction = Vector3.Up, Spread = 40, ScaleMin = 0.4f, ScaleMax = 1.1f, ScaleCurve = Meshes.Swell() },
        };
        shrine.AddChild(motes);
    }

    private bool Free(Vector2 at, float gap)
    {
        if (at.Length() < 9 || PathWear(at.X, at.Y) > 0.02f) return false;
        foreach (var (c, r) in _solid) if (c.DistanceTo(at) < r + gap) return false;
        return true;
    }

    private void PlantTrees()
    {
        var kinds = new Dictionary<string, List<Transform3D>>();
        void Put(string model, Vector2 at, float scale, float solid, float sink = 0)
        {
            if (!kinds.TryGetValue(model, out var list)) kinds[model] = list = [];
            list.Add(new Transform3D(new Basis(Vector3.Up, _rng.RandfRange(0, Mathf.Tau)).Scaled(Vector3.One * scale), On(at.X, at.Y) - new Vector3(0, sink, 0)));
            if (solid > 0) _solid.Add((at, solid * scale));
        }
        // Small groves in the meadow, then woods thickening up the hills.
        Vector2[] groves = [new(-24, -14), new(27, -20), new(-40, 30), new(38, 26), new(-18, 58), new(30, 64), new(-58, -8), new(60, -6), new(4, -44)];
        for (var g = 0; g < groves.Length; g++)
            for (var i = 0; i < 7; i++)
            {
                var at = groves[g] + Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(0, 9);
                if (Free(at, 2.6f)) Put(g % 3 == 1 || _rng.Randf() < 0.15f ? "tree_gold" : "tree_green", at, _rng.RandfRange(0.85f, 1.35f), 0.42f);
                at = groves[g] + Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(3, 12);
                if (Free(at, 1.4f)) Put("bush", at, _rng.RandfRange(0.8f, 1.6f), 0);
            }
        for (var i = 0; i < 260; i++)
        {
            var at = Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(PlayRadius + 3, 175);
            if (PathWear(at.X, at.Y) < 0.02f) Put(_rng.Randf() < 0.25f ? "tree_gold" : "tree_green", at, _rng.RandfRange(1.1f, 2.0f), 0);
        }
        for (var i = 0; i < 46; i++)
        {
            var at = Vector2.FromAngle(_rng.RandfRange(0, Mathf.Tau)) * _rng.RandfRange(12, 105); var s = _rng.RandfRange(0.6f, 1.6f);
            if (!Free(at, 1.6f)) continue;
            var kind = i % 3; Put(kind == 0 ? "rock_a" : kind == 1 ? "rock_b" : "rock_c", at, s, kind == 0 ? 1.05f : kind == 1 ? 0.65f : 0.35f, 0.28f * s);
        }
        foreach (var (model, places) in kinds)
        {
            var scene = GD.Load<PackedScene>($"res://models/{model}.glb").Instantiate<Node3D>();
            foreach (var part in Look.Dress(scene))
                for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++)
                {
                    // Split into a near and a far set so the far woods cast no shadows.
                    foreach (var near in new[] { true, false })
                    {
                        var set = places.FindAll(p => new Vector2(p.Origin.X, p.Origin.Z).Length() < PlayRadius + 14 == near);
                        if (set.Count == 0) continue;
                        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Meshes.Surface(part.Mesh, i), InstanceCount = set.Count };
                        for (var k = 0; k < set.Count; k++) mm.SetInstanceTransform(k, set[k] * part.Transform);
                        AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = part.GetSurfaceOverrideMaterial(i), CastShadow = near ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off });
                    }
                }
            scene.Free();
        }
    }

    private void PlantGrass()
    {
        const float chunk = 14; const int each = 1150;
        var material = Look.Of("grass", ("noise_map", _noise)); var tuft = Meshes.Tuft(_rng);
        for (var cx = -7; cx <= 7; cx++)
            for (var cz = -7; cz <= 7; cz++)
            {
                var corner = new Vector2(cx - 0.5f, cz - 0.5f) * chunk; var middle = On(cx * chunk, cz * chunk);
                if (new Vector2(middle.X, middle.Z).Length() > PlayRadius + 18) continue;
                var at = new List<(Transform3D, Color)>();
                for (var i = 0; i < each; i++)
                {
                    var p = corner + new Vector2(_rng.Randf(), _rng.Randf()) * chunk; var wear = PathWear(p.X, p.Y);
                    if (wear > 0.35f + _rng.Randf() * 0.25f || p.Length() < 2.5f) continue;
                    var n = Normal(p.X, p.Y); if (n.Y < 0.80f) continue;
                    var s = _rng.RandfRange(0.75f, 1.3f) * (1 - wear * 0.6f);
                    at.Add((new Transform3D(new Basis(Vector3.Up, _rng.RandfRange(0, Mathf.Tau)).Scaled(new Vector3(1.1f, s, 1.1f)), On(p.X, p.Y) - middle), new Color(n.X * 0.5f + 0.5f, n.Y * 0.5f + 0.5f, n.Z * 0.5f + 0.5f)));
                }
                if (at.Count == 0) continue;
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = tuft, InstanceCount = at.Count };
                for (var i = 0; i < at.Count; i++) { mm.SetInstanceTransform(i, at[i].Item1); mm.SetInstanceCustomData(i, at[i].Item2); }
                AddChild(new MultiMeshInstance3D { Multimesh = mm, Position = middle, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 74 });
            }
    }

    /// <summary>The flower the Sunfields are named for: tall, gold and always turned to the sun.</summary>
    private void PlantSunblooms()
    {
        var towardSun = Sun.Basis.Z with { Y = 0 }; var yaw = MathF.Atan2(towardSun.X, towardSun.Z);
        var spots = new List<Transform3D>();
        Vector2[] beds = [new(12, 9), new(-13, 12), new(18, 34), new(-16, 38), new(-30, -2), new(20, 52), new(-9, -16), new(44, 8), new(-46, 16)];
        foreach (var bed in beds)
            for (var i = 0; i < 62; i++)
            {
                var p = bed + new Vector2(_rng.Randfn(0, 3.2f), _rng.Randfn(0, 2.4f)); if (!Free(p, 0.3f)) continue;
                spots.Add(new Transform3D(new Basis(Vector3.Up, yaw + _rng.RandfRange(-0.3f, 0.3f)).Scaled(Vector3.One * _rng.RandfRange(0.65f, 1.15f)), On(p.X, p.Y)));
            }
        (Mesh Mesh, Material Material)[] parts =
        [
            (Meshes.BloomStem(), Look.Of("leaves", ("base_color", new Color("6f9f3e")), ("light_color", new Color("9cc653")), ("deep_color", new Color("3c7a4a")), ("sway", 0.025f))),
            (Meshes.BloomPetals(), Look.Of("leaves", ("base_color", new Color("ffc22e")), ("light_color", new Color("ffe27a")), ("deep_color", new Color("f08a2c")), ("sway", 0.025f))),
            (Meshes.BloomHeart(), Look.Of("leaves", ("base_color", new Color("9a4f2c")), ("light_color", new Color("c06c36")), ("deep_color", new Color("6d3030")), ("sway", 0.025f))),
        ];
        foreach (var (mesh, material) in parts)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = spots.Count };
            for (var i = 0; i < spots.Count; i++) mm.SetInstanceTransform(i, spots[i]);
            AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material });
        }
    }
}
