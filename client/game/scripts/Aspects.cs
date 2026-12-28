using System;
using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>What each kind of aether looks like (Presentation tab): always the same color, and always the same sign for those who can't tell colors apart.</summary>
public static class Aspects
{
    private static readonly Dictionary<string, Color> Colors = new()
    {
        ["fire"] = new("ff6a3a"), ["water"] = new("35c4c4"), ["earth"] = new("cf9a45"), ["wind"] = new("aee8b0"),
        ["light"] = new("ffe08a"), ["dark"] = new("8a5cd6"), ["life"] = new("6cc04a"), ["null"] = new("a9b8cc"),
    };

    public static Color Tint(string? aspect) => aspect is not null && Colors.TryGetValue(aspect, out var c) ? c : new Color("9fe6ff");
}

/// <summary>An aspect's sign: a flame, a wave, a square, a spiral, a star, a crescent, a leaf or a hollow circle.</summary>
public sealed partial class Glyph : Control
{
    private string? _aspect;
    public string? Aspect { get => _aspect; set { if (_aspect == value) return; _aspect = value; QueueRedraw(); } }

    public Glyph(string? aspect, float size)
    {
        _aspect = aspect; CustomMinimumSize = new Vector2(size, size); MouseFilter = MouseFilterEnum.Ignore; SizeFlagsHorizontal = SizeFlags.ShrinkCenter; SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    public override void _Draw()
    {
        if (_aspect is null) return;
        var r = Mathf.Min(Size.X, Size.Y) / 2; var c = Size / 2; var tint = Aspects.Tint(_aspect); var line = Mathf.Max(1.4f, r * 0.2f);
        Vector2 On(float x, float y) => c + new Vector2(x, y) * r;
        Vector2[] Round(float turns, int points, Func<float, float> far) { var p = new Vector2[points]; for (var i = 0; i < points; i++) { var t = i / (points - 1f); p[i] = c + Vector2.Up.Rotated(t * turns * Mathf.Tau) * far(t) * r; } return p; }
        void Fill(Vector2[] shape) { DrawColoredPolygon(shape, tint); DrawPolyline([.. shape, shape[0]], tint, 1, true); }
        switch (_aspect)
        {
            case "fire":
                Fill([On(0.08f, -1), On(0.32f, -0.52f), On(0.66f, -0.12f), On(0.70f, 0.36f), On(0.42f, 0.80f), On(0, 0.95f), On(-0.42f, 0.80f), On(-0.70f, 0.36f), On(-0.58f, -0.08f), On(-0.34f, -0.36f), On(-0.22f, -0.02f), On(-0.04f, -0.42f)]);
                break;
            case "water":
                foreach (var y in new[] { -0.45f, 0.05f, 0.55f }) { var wave = new Vector2[17]; for (var i = 0; i < 17; i++) { var x = i / 8f - 1; wave[i] = On(x * 0.9f, y + Mathf.Sin(x * Mathf.Pi * 2) * 0.2f); } DrawPolyline(wave, tint, line, true); }
                break;
            case "earth": Fill([On(-0.75f, -0.75f), On(0.75f, -0.75f), On(0.75f, 0.75f), On(-0.75f, 0.75f)]); break;
            case "wind": DrawPolyline(Round(2.1f, 40, t => 0.08f + t * 0.85f), tint, line, true); break;
            case "light":
                var star = new Vector2[10]; for (var i = 0; i < 10; i++) star[i] = c + Vector2.Up.Rotated(i * Mathf.Tau / 10) * r * (i % 2 == 0 ? 1 : 0.42f); Fill(star);
                break;
            case "dark":
                var moon = new List<Vector2>(); for (var i = 0; i <= 14; i++) moon.Add(c + Vector2.Up.Rotated(-Mathf.Pi * i / 14) * r * 0.95f); for (var i = 13; i > 0; i--) { var a = Mathf.Pi * i / 14; moon.Add(On(-Mathf.Sin(a) * 0.4f, -Mathf.Cos(a) * 0.95f)); } Fill([.. moon]);
                break;
            case "life":
                var leaf = new List<Vector2>(); for (var i = 0; i <= 10; i++) { var t = i / 10f; leaf.Add(On(Mathf.Sin(t * Mathf.Pi) * 0.55f, t * 1.8f - 1)); } for (var i = 9; i > 0; i--) { var t = i / 10f; leaf.Add(On(-Mathf.Sin(t * Mathf.Pi) * 0.55f, t * 1.8f - 1)); } Fill([.. leaf]);
                DrawLine(On(0, -0.5f), On(0, 1), new Color(0, 0, 0, 0.45f), Mathf.Max(1, line * 0.6f), true);
                break;
            case "null": DrawArc(c, r * 0.72f, 0, Mathf.Tau, 28, tint, line, true); break;
            default: DrawCircle(c, r * 0.42f, tint); break;   // a mote of any kind
        }
    }
}
