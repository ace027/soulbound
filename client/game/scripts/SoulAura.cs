using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The light of a soul, as a thin, faint line of light around the body. It never touches the colors of hair, clothes or skin, and it keeps still in a fight: the large, moving aura belongs to Battle Will.
/// <see cref="SoulLight"/> decides what is in it; this gives it colors and draws it.
/// </summary>
public sealed class SoulAura
{
    /// <summary>One color for each way of playing. None of them is an aspect's.</summary>
    private static readonly Dictionary<string, Color> Colors = new()
    {
        ["battle"] = new("ff3a72"), ["weaving"] = new("3f55fa"), ["making"] = new("d3e83a"), ["wandering"] = new("14e6a0"), ["bonds"] = new("fa7df0"), ["peace"] = new("62a8ff"),
    };
    private static readonly Color Pale = new("eaf0fa"), Char = new("1c1a1d");   // a new soul, and the edge cruelty leaves

    // Each band: how far it reaches from the body in meters, and how strong it is. The first is the one cruelty darkens.
    private static readonly (float Width, float Strength)[] Bands = [(0.007f, 0.70f), (0.014f, 0.46f), (0.024f, 0.26f), (0.038f, 0.12f)];
    private const float Every = 0.5f, Ease = 0.5f;   // seconds between looks at the life, and how fast the color follows

    private readonly ShaderMaterial _mask = Look.Of("aura_mask");
    private readonly ShaderMaterial[] _bands;
    private readonly List<MeshInstance3D> _worn;
    private readonly Func<SoulLight> _light;
    private float _wait, _mercy, _cruelty;
    private bool _shown;
    private Vector3 _now, _next;   // the color of the strongest way and of the one after it, as Oklab
    private float _share;   // how much there is of the second

    /// <param name="parts">The body the light goes around. What it holds in its hand is left out.</param>
    public SoulAura(IEnumerable<MeshInstance3D> parts, Func<SoulLight> light)
    {
        _light = light; _worn = parts.Where(p => !p.Name.ToString().StartsWith("sword")).ToList();
        _bands = Bands.Select(_ => Look.Of("aura")).ToArray();
        // After the body, whose painted eyes go up to 5. Each band waits for the narrower one.
        ShaderMaterial before = _mask; _mask.RenderPriority = 6;
        for (var i = 0; i < _bands.Length; i++) { _bands[i].RenderPriority = 7 + i; before.NextPass = _bands[i]; before = _bands[i]; }
        Settle();
    }

    /// <summary>Whether the light shows. It must not while whoever has it is hidden, unseen or in disguise, or it would give them away.</summary>
    public bool Shown
    {
        get => _shown;
        set { if (_shown == value) return; _shown = value; if (value) Settle(); foreach (var p in _worn) p.MaterialOverlay = value ? _mask : null; }
    }

    /// <summary>The soul's color right now, for its blade's trail and the light it leaves behind when it falls.</summary>
    public Color Tint { get; private set; }

    /// <summary>Take on the light as it is, without easing into it.</summary>
    public void Settle() { var l = _light(); (_now, _next, _share) = Read(l); _mercy = (float)l.Mercy; _cruelty = (float)l.Cruelty; Paint(l); }

    public void Step(float dt)
    {
        if (!_shown || (_wait -= dt) > 0) return;
        _wait += Every; var l = _light(); var by = 1 - Mathf.Exp(-Ease * Every);
        var (now, next, share) = Read(l); _now = _now.Lerp(now, by); _next = _next.Lerp(next, by); _share = Mathf.Lerp(_share, share, by); _mercy = Mathf.Lerp(_mercy, (float)l.Mercy, by); _cruelty = Mathf.Lerp(_cruelty, (float)l.Cruelty, by); Paint(l);
    }

    private void Paint(SoulLight l)
    {
        var first = Rgb(_now); var second = Rgb(_next); Tint = first.LinearToSrgb();
        var strong = Mathf.Lerp(0.75f, 1, Mathf.Min(1, (float)l.Fullness)) * (1 + 0.75f * _mercy);
        for (var i = 0; i < _bands.Length; i++)
        {
            // The outermost band belongs to the second way. The two are never mixed: rose and blue would make the violet of Umbra.
            var outer = i == 3 ? Mathf.Min(1, _share * 3) : 0; var c = outer > 0 ? second : first;
            var lit = c.Lerp(Godot.Colors.White, 0.35f * _mercy * (1 - i / 3f)) * (1 + 0.5f * _mercy); var a = Mathf.Min(0.92f, Bands[i].Strength * strong * (1 + 1.6f * outer));
            // Cruelty takes the inner bands and leaves the light outside them, a little farther out, so it also shows at night.
            var dark = Mathf.Min(1, _cruelty * 2); var edge = i == 0 ? dark : i == 1 ? dark * dark : 0;
            lit = lit.Lerp(Char.SrgbToLinear(), edge); a = Mathf.Lerp(a, 0.92f, edge);
            _bands[i].SetShaderParameter(Names.Of("tint"), new Vector3(lit.R, lit.G, lit.B)); _bands[i].SetShaderParameter(Names.Of("strength"), a); _bands[i].SetShaderParameter(Names.Of("width"), Bands[i].Width * (1 + 0.6f * dark));
        }
    }

    // ---- colors ------------------------------------------------------------------------

    /// <summary>The colors of a light's strongest way and of the next, for a page that shows them. They are the same when there is no second.</summary>
    public static (Color First, Color Second) ColorsOf(SoulLight l) { var (first, second, _) = Read(l); return (Rgb(first).LinearToSrgb(), Rgb(second).LinearToSrgb()); }

    /// <summary>A soul fills with color as it lives: pale at first, and its own by the time it is half full.</summary>
    private static (Vector3 First, Vector3 Second, float Share) Read(SoulLight l)
    {
        var full = Mathf.SmoothStep(0, 0.55f, (float)l.Fullness); Vector3 Of(string? way) => way is null ? Lab(Pale) : Lab(Pale).Lerp(Lab(Colors[way]), full);
        return (Of(l.First), Of(l.Second ?? l.First), l.Second is { } way ? (float)l.Mix[way] : 0);
    }

    private static Vector3 Lab(Color srgb)
    {
        var c = srgb.SrgbToLinear();
        var l = MathF.Cbrt(0.4122214708f * c.R + 0.5363325363f * c.G + 0.0514459929f * c.B); var m = MathF.Cbrt(0.2119034982f * c.R + 0.6806995451f * c.G + 0.1073969566f * c.B); var s = MathF.Cbrt(0.0883024619f * c.R + 0.2817188376f * c.G + 0.6299787005f * c.B);
        return new Vector3(0.2104542553f * l + 0.7936177850f * m - 0.0040720468f * s, 1.9779984951f * l - 2.4285922050f * m + 0.4505937099f * s, 0.0259040371f * l + 0.7827717662f * m - 0.8086757660f * s);
    }

    private static Color Rgb(Vector3 lab)
    {
        float Cube(float x) => x * x * x;
        var l = Cube(lab.X + 0.3963377774f * lab.Y + 0.2158037573f * lab.Z); var m = Cube(lab.X - 0.1055613458f * lab.Y - 0.0638541728f * lab.Z); var s = Cube(lab.X - 0.0894841775f * lab.Y - 1.2914855480f * lab.Z);
        return new Color(4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s, -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s, -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s).Clamp(Godot.Colors.Black, Godot.Colors.White);
    }

    /// <summary>A small panel with the light's color and what it means.</summary>
    public static Control Panel(ContentSet content, SoulLight l)
    {
        var dot = new Panel { CustomMinimumSize = new Vector2(26, 26), SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, MouseFilter = Control.MouseFilterEnum.Ignore }; var (tint, second) = ColorsOf(l);
        dot.AddThemeStyleboxOverride("panel", Ui.Box(tint, l.Cruelty > ToldCruelty ? Char : l.Second is null ? tint.Lightened(0.5f) : second, 13, 0, 0, 3));
        var words = Ui.Para(Tell(content, l), new Color("c3cadb"), 13); words.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return Ui.Panel(Ui.Header(Ui.Word(content, "soul.heading"), Hud.Dim), Hud.Stack<HBoxContainer>(12, dot, words));
    }

    private const double ToldMercy = 0.2, ToldCruelty = 0.1;   // below these there is too little to speak of

    /// <summary>The same in words, because color alone must never carry a meaning.</summary>
    public static string Tell(ContentSet content, SoulLight l)
    {
        string Say(string key, params object[] with) => Ui.Word(content, $"soul.{key}", with);
        List<string> said = [l.First is not { } first || l.Fullness < 0.15 ? Say("new") : l.Second is { } second ? Say("two", Say($"way.{first}"), Say($"touch.{second}")) : Say("one", Say($"way.{first}"))];
        if (l.Mercy > ToldMercy) said.Add(Say("mercy")); if (l.Cruelty > ToldCruelty) said.Add(Say("cruelty"));
        return string.Join(" ", said);
    }
}
