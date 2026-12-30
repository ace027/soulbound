using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The last page before a life begins, where several worlds go on beside each other: which one shall it be? Each says how long it still lasts, how full it is, which lands it has and how well they suit the new body.
/// What is shown changes while the page is open, because others choose too. <see cref="Turnings"/> decides what may be chosen.
/// </summary>
public partial class WorldsScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private Container _row = null!;
    private Label _word = null!;
    private IReadOnlyList<WorldOffer>? _shown;

    /// <summary>A world by its number, or 0: let the Drift choose.</summary>
    public event Action<int>? Chosen;
    internal Dictionary<int, Button> Cards { get; } = [];
    internal Button Any { get; private set; } = null!;
    internal IReadOnlyList<WorldOffer> Offers => _shown ?? [];

    /// <param name="closed">The world chosen before takes no souls any more.</param>
    public void Setup(ContentSet content, bool closed)
    {
        _content = content; Layer = 5; Ui.Fill(this, new ColorRect { Material = Look.Of("drift") });
        var head = Ui.Centered(Hud.Title, 30, Hud.Ink); head.Text = Say("title"); _word = Ui.Centered(Hud.Body, 15, Hud.Dim); _word.Text = Say(closed ? "closed" : "intro");
        var row = Hud.Stack<HBoxContainer>(16); row.Alignment = BoxContainer.AlignmentMode.Center; _row = row; Any = Ui.Button(Say("any"), true, () => Take(0)); Any.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        var all = Hud.Stack<VBoxContainer>(18, head, _word, row, Any); all.Alignment = BoxContainer.AlignmentMode.Center; Ui.Fill(this, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }).AddChild(all); Any.GrabFocus();
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"worlds.{key}", with);
    private void Take(int number) { if (_shown is { Count: > 0 } worlds && (number == 0 || Turnings.MayChoose([.. worlds], number))) Chosen?.Invoke(number); }

    public void Show(IReadOnlyList<WorldOffer> worlds)
    {
        if (ReferenceEquals(worlds, _shown)) return; _shown = worlds; var held = Cards.FirstOrDefault(c => c.Value.HasFocus()).Key; foreach (var c in _row.GetChildren()) { _row.RemoveChild(c); c.QueueFree(); } Cards.Clear();
        Any.Disabled = worlds.Count == 0; if (worlds.Count == 0) { var none = Ui.Centered(Hud.Body, 16, Hud.Ink); none.Text = Say("none"); _row.AddChild(none); return; }
        foreach (var w in worlds)
        {
            var (suit, tint) = w.Suit switch { Suit.Well => ("suits.well", new Color("8fdca8")), Suit.Little => ("suits.little", new Color("e0a070")), _ => ("suits.fairly", new Color("c3cadb")) };
            var may = Turnings.MayChoose([.. worlds], w.Number); var name = Hud.Text(Hud.Title, 24, may ? Hud.Gold : Hud.Dim); name.Text = Say("name", w.Number); var card = new Button { CustomMinimumSize = new Vector2(300, 270), Disabled = !may, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
            card.AddThemeStyleboxOverride("focus", Ui.Ring(12)); foreach (var state in new[] { "normal", "disabled" }) card.AddThemeStyleboxOverride(state, Ui.Box(new Color("0e1322") with { A = 0.92f }, new Color("26304c"), 12, 0, 0)); foreach (var state in new[] { "hover", "pressed" }) card.AddThemeStyleboxOverride(state, Ui.Box(new Color("1a2236"), Hud.Gold, 12, 0, 0));
            var days = Math.Max(1, (int)Math.Round(w.Days)); var lines = Hud.Stack<VBoxContainer>(8, name, Ui.Para(Say(w.Phase == Phase.Dawn ? "dawn" : "age"), new Color("dde3f0"), 14), Ui.Para(Say(days == 1 ? "day" : "days", days), new Color("dde3f0"), 14), Ui.Para(Say(w.HasRoom ? "living" : "full", w.Living, w.Souls), Hud.Dim, 13), Ui.Para(Say(suit), tint, 14), Ui.Para(string.Join(", ", w.Lands.Select(l => _content.Name("land", l))), Hud.Dim, 12));
            var words = Ui.Fill(card, lines); words.OffsetLeft = 16; words.OffsetRight = -16; words.OffsetTop = 14; words.OffsetBottom = -14; Ui.Grow(card, words, 28); card.Pressed += () => Take(w.Number); Cards[w.Number] = card; _row.AddChild(card);
        }
        if (held != 0 && Cards.TryGetValue(held, out var again) && !again.Disabled) again.GrabFocus();
    }
}
