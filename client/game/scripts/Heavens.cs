using System;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The sun, the moon, the painted sky and the weather. <see cref="WorldClock"/> says what the sky is doing; this makes it look that way.</summary>
public sealed partial class Heavens : Node3D
{
    /// <summary>The look of one hour. Sunlit is how clearly things are lit from one side: it falls to 0 while the sun gives way to the moon, so the change of light is never seen.</summary>
    private readonly record struct Hour(float At, string Light, float Strength, float Sunlit, string Shade, string Top, string Middle, string Horizon, string Cloud, string CloudShade, string Hills, string Glow, float Stars);

    private static readonly Hour[] Day =
    [
        new(0.0f, "9db4ff", 0.50f, 1, "7d86c8", "0b1440", "1c2f6b", "3b568f", "6f86c4", "2b3a75", "24376f", "6f86c4", 1),
        new(4.4f, "9db4ff", 0.50f, 1, "7d86c8", "0e1a4c", "263d7c", "5a6ea6", "7f92cc", "33427f", "2c4079", "8a90cc", 1),
        new(5.4f, "f0b8b8", 0.62f, 0, "a58fc8", "26407f", "7f7fbe", "f7b59a", "ffc9b0", "8578ab", "6a6ca4", "ffb08a", 0.25f),
        new(6.6f, "ffd3a0", 0.90f, 1, "8f8fd0", "3a74c4", "8fb4e6", "ffe0b8", "ffe9cf", "b3a5cf", "8ea2cf", "ffc98a", 0),
        new(8.5f, "fff1d6", 1.02f, 1, "758cc7", "2b72dc", "6cb8f7", "e6f3f0", "fffdf5", "b3cbf0", "86b0de", "ffd98c", 0),
        new(15.5f, "fff1d6", 1.02f, 1, "758cc7", "2b72dc", "6cb8f7", "edf2e6", "fffdf5", "b3cbf0", "86b0de", "ffd98c", 0),
        new(17.4f, "ffd08a", 1.00f, 1, "8f80c0", "3468be", "8bb0dc", "ffe2ae", "fff0d0", "c0a5c8", "8d9dca", "ffc06a", 0),
        new(18.5f, "ffb088", 0.92f, 1, "8f74b8", "33509c", "b088b8", "ffa873", "ffc79a", "95709f", "7d6fa6", "ff9a55", 0),
        new(19.3f, "c89cc8", 0.62f, 0, "9a88c8", "1f2f73", "6a5a9e", "e08a8a", "c98fae", "54498a", "4c4a86", "e88a6a", 0.35f),
        new(20.4f, "9db4ff", 0.50f, 1, "7d86c8", "0b1440", "1c2f6b", "3b568f", "6f86c4", "2b3a75", "24376f", "6f86c4", 1),
        new(24.0f, "9db4ff", 0.50f, 1, "7d86c8", "0b1440", "1c2f6b", "3b568f", "6f86c4", "2b3a75", "24376f", "6f86c4", 1),
    ];

    private ShaderMaterial _sky = null!, _rain = null!, _rings = null!;
    private Godot.Environment _air = null!;
    private MultiMeshInstance3D _drops = null!, _splashes = null!;
    private double _drift, _seconds;
    private float _gust = 1;

    public DirectionalLight3D Sun { get; private set; } = null!;
    /// <summary>0 by day, 1 at night: what lamps and windows go by.</summary>
    public float Night { get; private set; }
    public float Rain { get; private set; }
    public Godot.Environment Air => _air;
    /// <summary>The sky's colors above the hills and at their foot, for the air in front of them.</summary>
    public Color High { get; private set; }
    /// <summary>The light of the hour, and how closed the sky is, from 0 to 1.</summary>
    public Color Daylight { get; private set; } = Colors.White;
    public float Overcast { get; private set; }
    public Color Low { get; private set; }

    public void Setup(Texture2D noise, Func<string, (string, Variant)[], ShaderMaterial> look)
    {
        Sun = new DirectionalLight3D
        {
            ShadowEnabled = true, DirectionalShadowMaxDistance = 150, DirectionalShadowSplit1 = 0.06f, DirectionalShadowSplit2 = 0.17f, DirectionalShadowSplit3 = 0.42f, DirectionalShadowBlendSplits = true, DirectionalShadowFadeStart = 0.85f,
            ShadowBias = 0.03f, ShadowNormalBias = 1.2f, ShadowBlur = 0.7f,
        };
        AddChild(Sun);
        _air = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.4f, ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Linear, FogEnabled = true, FogDensity = 0.0012f, FogSunScatter = 0.10f,
            GlowEnabled = true, GlowIntensity = 0.55f, GlowBloom = 0.04f, GlowHdrThreshold = 1.0f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
            AdjustmentEnabled = true, AdjustmentSaturation = 1.10f, AdjustmentContrast = 1.03f,
        };
        AddChild(new WorldEnvironment { Environment = _air });
        _sky = Look.Of("heavens", ("noise_map", noise)); _sky.RenderPriority = -100;
        AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _sky, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f), IgnoreOcclusionCulling = true });
        _rain = look("rain", []); _rings = look("rain", [("rings", true)]);
        _drops = Scatter(1700, _rain); _splashes = Scatter(260, _rings);
    }

    private MultiMeshInstance3D Scatter(int count, Material material)
    {
        var rng = new RandomNumberGenerator { Seed = 5 };
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2) }, InstanceCount = count };
        for (var i = 0; i < count; i++) { mm.SetInstanceTransform(i, Transform3D.Identity); mm.SetInstanceCustomData(i, new Color(rng.Randf(), rng.Randf(), rng.Randf(), rng.Randf())); }
        var node = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f), Visible = false };
        AddChild(node); return node;
    }

    private static (float Cloud, float Rain, float Wind) Mood(Weather w) => w switch { Weather.Cloudy => (0.55f, 0, 1.3f), Weather.Rain => (0.90f, 0.55f, 1.6f), Weather.Storm => (1, 1, 2.4f), _ => (0, 0, 1) };

    /// <summary>Under the land: how strongly the dungeon's core shines, or null under the open sky.</summary>
    public float? Below { get; set; }
    /// <summary>In the caverns of the Underdeep: no sky either, but one sees much farther than in a dungeon.</summary>
    public bool Cavern { get; set; }
    /// <summary>Something has put out the light: only what is close can be seen, and what glows.</summary>
    public bool Out { get; set; }

    /// <summary>How much of the usual haze lies in the air. Films from high up take less of it, or the land would be lost in blue.</summary>
    public float Haze { get; set; } = 1;
    /// <summary>Somebody who sees in the dark looks: nights, caves and dungeons are as bright as a grey morning. Their colors stay cold, so everybody can still tell the hour.</summary>
    public bool DarkSight { get; set; }
    private static readonly Color Morning = new(0.46f, 0.52f, 0.62f);
    private static Color Lift(Color c, Color least, float share) => new(Mathf.Lerp(c.R, Math.Max(c.R, least.R), share), Mathf.Lerp(c.G, Math.Max(c.G, least.G), share), Mathf.Lerp(c.B, Math.Max(c.B, least.B), share));

    public void Show(SkyNow now, float dt) { ShowSky(now, dt); if (Below is { } power) ShowBelow(power); else if (Cavern) { ShowBelow(0.4f); _air.FogDensity = 0.0055f; } else Sun.ShadowEnabled = true; if (Out) { ShowBelow(0.1f); _air.FogDensity = 0.07f; } }

    /// <summary>No sky, no weather: a soft light from above gives things their shape, and the lamps do the rest.</summary>
    private void ShowBelow(float power)
    {
        Color Mix(string dead, string alive) => new Color(dead).SrgbToLinear().Lerp(new Color(alive).SrgbToLinear(), power);
        var light = Mix("7f8cc8", "c9b8d8"); var strength = Mathf.Lerp(0.42f, 0.62f, power); var level = light * strength; if (DarkSight) level = Lift(level, Morning, 1); var dark = Mix("0a0d1c", "2a2140");
        Sun.ShadowEnabled = false; Sun.LightColor = light.LinearToSrgb(); Sun.LightEnergy = strength; var way = new Vector3(0.35f, 0.80f, -0.49f).Normalized(); Sun.Basis = Basis.LookingAt(-way, Vector3.Up);
        Set("daylight", V(level)); Set("shade_tint", V(Mix("5a64a8", "7a70b0"))); Set("sunlit", 0.85f); Set("night", 1f); Set("gust", 0f); Set("wet", 0f); Set("sun_way", way);
        _air.FogLightColor = dark.LinearToSrgb(); _air.FogDensity = DarkSight ? 0.005f : 0.012f; _drops.Visible = _splashes.Visible = false;
    }

    private void ShowSky(SkyNow now, float dt)
    {
        _seconds += dt;
        // Rain falls only once the clouds have closed, and stops before they part.
        var (c0, r0, w0) = Mood(now.Before); var (c1, r1, w1) = Mood(now.Now); var k = (float)now.Share;
        var cloud = Mathf.Lerp(c0, c1, Mathf.SmoothStep(0, 1, k)); Rain = r1 > r0 ? Mathf.Lerp(r0, r1, Mathf.SmoothStep(0.6f, 1, k)) : Mathf.Lerp(r0, r1, Mathf.SmoothStep(0, 0.4f, k)); _gust = Mathf.Lerp(w0, w1, k);
        _drift += dt * _gust;

        var h = (float)now.Hour; var i = 0; while (i + 2 < Day.Length && Day[i + 1].At <= h) i++;
        var (a, b) = (Day[i], Day[i + 1]); var t = Mathf.Clamp((h - a.At) / (b.At - a.At), 0, 1);
        Color Mix(string x, string y) => new Color(x).SrgbToLinear().Lerp(new Color(y).SrgbToLinear(), t);
        // Under clouds every color moves toward grey, and the light loses its direction.
        var dim = 1 - 0.28f * cloud - 0.20f * Rain;
        Color Grey(Color c, float dark = 1) { var g = c.Luminance; return c.Lerp(new Color(g * 0.92f, g * 0.97f, g * 1.06f), cloud * 0.72f) * Mathf.Lerp(1, dark, cloud); }
        var light = Grey(Mix(a.Light, b.Light)); var strength = Mathf.Lerp(a.Strength, b.Strength, t) * dim; var sunlit = Mathf.Lerp(a.Sunlit, b.Sunlit, t); sunlit = Mathf.SmoothStep(0, 1, sunlit) * (1 - cloud * 0.88f);
        var shade = Mix(a.Shade, b.Shade).Lerp(new Color(0.62f, 0.70f, 0.86f), cloud * 0.75f);
        var top = Grey(Mix(a.Top, b.Top), 0.95f); var middle = Grey(Mix(a.Middle, b.Middle), 0.82f); var horizon = Grey(Mix(a.Horizon, b.Horizon), 0.72f);
        var lit = Grey(Mix(a.Cloud, b.Cloud), 0.72f); var under = Grey(Mix(a.CloudShade, b.CloudShade), 0.62f); if (Rain > 0) { var heavy = 1 - 0.38f * Rain; top *= heavy; middle *= heavy; horizon *= heavy; lit *= heavy; under *= heavy; }
        Overcast = cloud; High = middle.Lerp(horizon, 0.30f); Low = horizon.Lerp(middle, 0.35f);
        var hills = Grey(Mix(a.Hills, b.Hills), 0.7f); var glow = Mix(a.Glow, b.Glow);
        Night = Mathf.Clamp(Mathf.SmoothStep(18.3f, 19.6f, h) + 1 - Mathf.SmoothStep(4.9f, 6.2f, h), 0, 1); var stars = Mathf.Lerp(a.Stars, b.Stars, t) * (1 - Mathf.SmoothStep(0.1f, 0.6f, cloud));

        var toSun = Arc(h, 5.0f, 14.6f, -0.50f); var toMoon = Arc((h + 24 - 19.0f) % 24, 0, 10.8f, 0.55f); var bySun = h is > 5.4f and < 19.3f; var way = bySun ? toSun : toMoon;
        way.Y = Math.Max(way.Y, 0.20f); way = way.Normalized();   // very long shadows look torn
        Sun.Basis = Basis.LookingAt(-way, Vector3.Up);

        // Lightning: two soft pulses, never more often than one strike in nine seconds.
        var flash = 0f; var strike = Math.Floor(_seconds / 9);
        if (Rain > 0.8f && Hash(strike) < 0.75) { var at = (float)(_seconds - strike * 9 - Hash(strike + 0.5) * 6); if (at is > 0 and < 0.7f) flash = Mathf.Max(Pulse(at, 0.08f), Pulse(at, 0.36f) * 0.6f); }
        Sun.LightColor = light.LinearToSrgb(); Sun.LightEnergy = strength + flash * 0.55f;

        var level = light * (strength + flash * 0.4f); if (DarkSight) { level = Lift(level, Morning, Night); shade = Lift(shade, Morning, Night); } Daylight = new Color(Math.Min(level.R, 1), Math.Min(level.G, 1), Math.Min(level.B, 1)); Set("daylight", V(Daylight));
        Set("shade_tint", V(shade)); Set("sunlit", sunlit); Set("night", Night); Set("gust", _gust); Set("wet", Rain); Set("sun_way", way); Set("sky_low", V(horizon.Lerp(middle, 0.45f)));
        _air.FogLightColor = horizon.Lerp(middle, 0.55f).LinearToSrgb(); _air.FogDensity = (0.0010f + 0.0006f * cloud + 0.0008f * Rain) * Haze;
        void Paint(string name, Color c) => _sky.SetShaderParameter(Names.Of(name), V(c));
        Paint("top", top); Paint("middle", middle); Paint("horizon", horizon); Paint("cloud_lit", lit); Paint("cloud_shade", under); Paint("far_hills", hills); Paint("glow_color", glow);
        _sky.SetShaderParameter(Names.Of("to_sun"), toSun); _sky.SetShaderParameter(Names.Of("to_moon"), toMoon); _sky.SetShaderParameter(Names.Of("sun_up"), Mathf.SmoothStep(-0.10f, 0.02f, toSun.Y)); _sky.SetShaderParameter(Names.Of("stars"), stars); _sky.SetShaderParameter(Names.Of("overcast"), cloud);
        _sky.SetShaderParameter(Names.Of("drift"), (float)_drift); _sky.SetShaderParameter(Names.Of("flash"), flash); _sky.SetShaderParameter(Names.Of("bolt_at"), (float)Hash(strike + 0.25));
        _drops.Visible = _splashes.Visible = Rain > 0.02f; _rain.SetShaderParameter(Names.Of("amount"), Rain); _rings.SetShaderParameter(Names.Of("amount"), Rain);
    }

    /// <summary>A path across the sky from east to west that leans to one side. Below the horizon outside its hours.</summary>
    private static Vector3 Arc(float hour, float rise, float length, float lean)
    {
        var a = (hour - rise) / length * Mathf.Pi; return new Vector3(MathF.Cos(a), a is < 0 or > Mathf.Pi ? -MathF.Abs(MathF.Sin(a)) : MathF.Sin(a) * 0.95f, lean).Normalized();
    }

    private static float Pulse(float at, float peak) => at < peak ? Mathf.SmoothStep(peak - 0.08f, peak, at) : 1 - Mathf.SmoothStep(peak, peak + 0.22f, at);
    private static double Hash(double n) { var x = Math.Sin(n * 127.1 + 11.7) * 43758.5453; return x - Math.Floor(x); }
    private static Vector3 V(Color c) => new(c.R, c.G, c.B);
    private static void Set(string name, Variant value) => RenderingServer.GlobalShaderParameterSet(Names.Of(name), value);
}
