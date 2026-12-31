using System;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The pieces the full-screen pages are built from, in the same style as the <see cref="Hud"/>.</summary>
internal static class Ui
{
    private static readonly Color Night = new Color("0e1322") with { A = 0.92f }, Edge = new("26304c");

    /// <summary>Behind a rank that a life hasn't earned itself: which skill of its soul gave it.</summary>
    public static string FromTheSoul(ContentSet c, LifeState life, string system) => LifeEngine.Rank(life, system) > Formulas.Rank(c.Config.Spec.Ranks, LifeEngine.RankPoints(life, system)) ? Word(c, "rank_of_the_soul", c.Name("skill", "twin_soul")) : "";
    /// <summary>How far a skill is on its way to its next mastery. Empty for one the life doesn't have.</summary>
    public static string Mastery(ContentSet c, LifeState life, string skill) => MasteryProgress.Of(life, skill) is not { } m ? "" : m.Need is { } need ? Word(c, "mastery", m.Level, m.Highest, $"{Math.Floor(m.Points + 1e-9):0}", $"{need:0}", m.Level + 1) : Word(c, "mastery_highest", m.Level);
    /// <summary>Behind a rank: the mastery a life has in all, and what the next rank takes.</summary>
    public static string TowardRank(ContentSet c, LifeState life, string system, int rank)
    {
        var p = RankProgress.Of(life, system, rank); if (p.Next is not { } next) return Word(c, "rank_last", p.Points);
        return Word(c, p.TakesDeed ? "rank_deed" : "rank_next", p.Points, $"{p.Need:0}", next) + (life.Skills.Keys.Count(id => WillTechnique.IsBuilt(id) && c.Skills[id].System == system) > 3 ? Word(c, "rank_best_three") : "");
    }
    public static string Word(ContentSet c, string key, params object[] with) => c.Strings.TryGetValue($"ui.{key}", out var s) ? with.Length > 0 ? string.Format(s, with) : s : key;

    public static T Fill<T>(Node parent, T child, float margin = 0) where T : Control
    {
        parent.AddChild(child); child.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.Minsize, (int)margin); return child;
    }

    /// <summary>A button is not a container, so nothing makes room for its words. This makes it as tall as they need.</summary>
    public static void Grow(Button card, Container words, float margin)
    {
        var least = card.CustomMinimumSize.Y;
        void Fit() => card.CustomMinimumSize = card.CustomMinimumSize with { Y = Mathf.Max(least, words.GetCombinedMinimumSize().Y + margin) };
        words.MinimumSizeChanged += Fit; Fit();
    }

    /// <summary>The buttons under a node whose words reach past their edges.</summary>
    public static System.Collections.Generic.List<Button> Spilling(Node under) => under.FindChildren("*", "Button", true, false).Cast<Button>().Where(b => b.GetChildren().OfType<Container>().Any(w => !b.GetGlobalRect().Grow(0.5f).Encloses(w.GetGlobalRect())) || b.FindChildren("*", "Label", true, false).Cast<Label>().Any(Cut)).ToList();
    /// <summary>A line that ends in dots, because its words are wider than the room they have.</summary>
    private static bool Cut(Label l) => l.ClipText && l.GetThemeFont("font").GetStringSize(l.Text, fontSize: l.GetThemeFontSize("font_size")).X > l.Size.X + 1;

    public static void Pin(Control parent, Control c, float ax, float ay, Vector2 offset, Vector2 size)
    {
        parent.AddChild(c); c.AnchorLeft = c.AnchorRight = ax; c.AnchorTop = c.AnchorBottom = ay;
        c.OffsetLeft = offset.X; c.OffsetTop = offset.Y; c.OffsetRight = offset.X + size.X; c.OffsetBottom = offset.Y + size.Y;
    }

    public static Label Centered(Font font, int size, Color color)
    {
        var l = Hud.Text(font, size, color); l.HorizontalAlignment = HorizontalAlignment.Center; l.VerticalAlignment = VerticalAlignment.Center; l.AutowrapMode = TextServer.AutowrapMode.WordSmart; return l;
    }

    /// <summary>A small spaced-out heading.</summary>
    public static Label Header(string text, Color color, int spacing = 1)
    {
        var l = Hud.Text(new FontVariation { BaseFont = Hud.Strong, SpacingGlyph = spacing }, 11, color); l.Text = text; if (spacing > 1) l.HorizontalAlignment = HorizontalAlignment.Center; return l;
    }

    public static Label Para(string text, Color? color = null, int size = 14)
    {
        var l = Hud.Text(Hud.Body, size, color ?? new Color("dde3f0")); l.Text = text; l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(60, 0); return l;
    }

    public static PanelContainer Panel(params Control[] items)
    {
        var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; p.AddThemeStyleboxOverride("panel", Box(Night, Edge, 12, 14, 12)); p.AddChild(Hud.Stack<VBoxContainer>(8, items)); return p;
    }

    public static StyleBoxFlat Box(Color fill, Color edge, int radius, int across, int down, int border = 1)
    {
        var s = new StyleBoxFlat { BgColor = fill, BorderColor = edge, ContentMarginLeft = across, ContentMarginRight = across, ContentMarginTop = down, ContentMarginBottom = down }; s.SetBorderWidthAll(border); s.SetCornerRadiusAll(radius); return s;
    }

    public static Button Button(string text, bool gold, Action pressed)
    {
        var b = new Button { Text = text, MouseDefaultCursorShape = Control.CursorShape.PointingHand }; var ink = gold ? new Color("14110a") : Hud.Ink;
        b.AddThemeFontOverride("font", gold ? Hud.Strong : Hud.Body); b.AddThemeFontSizeOverride("font_size", 15);
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color" }) b.AddThemeColorOverride(state, ink);
        var fill = gold ? Hud.Gold : new Color("0e1322"); var edge = gold ? Hud.Gold : new Color("3a4566");
        b.AddThemeStyleboxOverride("normal", Box(fill, edge, 10, 28, 11)); b.AddThemeStyleboxOverride("hover", Box(fill.Lightened(gold ? 0.25f : 0.1f), Hud.Gold, 10, 28, 11)); b.AddThemeStyleboxOverride("pressed", Box(fill.Darkened(0.12f), edge, 10, 28, 11));
        b.AddThemeStyleboxOverride("disabled", Box(new Color("0e1322"), new Color("3a4566"), 10, 28, 11)); b.AddThemeColorOverride("font_disabled_color", Hud.Ink);
        b.AddThemeStyleboxOverride("focus", Ring(10)); b.Pressed += pressed;
        return b;
    }

    /// <summary>Marks what a gamepad or the arrow keys would press.</summary>
    public static StyleBoxFlat Ring(int radius)
    {
        var s = Box(Colors.Transparent, new Color("fff2cf"), radius + 3, 0, 0, 2); s.DrawCenter = false; s.SetExpandMarginAll(3); return s;
    }

    /// <summary>One thing to choose on a page: its name and a line below it.</summary>
    public static Button Choice(string name, string line, Color tint, bool picked, float wide = 280)
    {
        var calm = new Color("121828");
        // A tick says which one is chosen, not only the color.
        var top = Hud.Text(Hud.Title, 17, tint); top.Text = picked ? $"✓ {name}" : name; top.ClipText = true; top.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; var sub = Hud.Text(Hud.Strong, 12, Hud.Dim); sub.Text = line;
        var words = Hud.Stack<VBoxContainer>(0, top, sub); words.Alignment = BoxContainer.AlignmentMode.Center; var b = new Button { CustomMinimumSize = new Vector2(wide, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Box(picked ? new Color("2c2612") : calm, picked ? Hud.Gold : new Color("26304c"), 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Box(calm.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Box(calm, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ring(10));
        Fill(b, words, 8); return b;
    }
}
