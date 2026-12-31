using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The birthrights dealt to a soul, side by side, with the odds behind them. A press picks one; the caller decides when the choice is final.</summary>
internal sealed partial class BirthrightCards : VBoxContainer
{
    private readonly List<(Button Card, string Id, Color Tint)> _cards = [];
    private static readonly Dictionary<string, Color> Tints = new() { ["common"] = new("9fb6d8"), ["rare"] = new("b9a4ff"), ["fabled"] = new("ffcf6a") };

    public string? Choice { get; private set; }
    public event Action? Picked;
    public IReadOnlyList<Button> Cards => _cards.Select(c => c.Card).ToList();

    /// <summary>For the tests: shown instead of what was dealt.</summary>
    internal static BirthrightDeal? Instead { get; set; }

    /// <summary>For the tests: every birthright that can be dealt, the longest texts first, with all the notes a card can carry.</summary>
    internal static List<BirthrightOption> Longest(ContentSet content) => content.Birthrights.Values.Where(b => b.Playable).OrderByDescending(b => Effect(content, b.Id).Length).Select(b => new BirthrightOption(b, true, true)).ToList();

    public BirthrightCards(ContentSet content, BirthrightDeal deal, bool firstLife)
    {
        string Say(string key, params object[] with) => Ui.Word(content, $"birth.{key}", with);
        deal = Instead ?? deal; MouseFilter = MouseFilterEnum.Ignore; AddThemeConstantOverride("separation", 10);
        var head = Ui.Centered(Hud.Title, 22, Hud.Ink); head.Text = Say("choose"); AddChild(head);
        var row = Hud.Stack<HBoxContainer>(16); row.Alignment = AlignmentMode.Center; AddChild(row); _row = row;
        foreach (var option in deal.Options)
        {
            var b = option.Birthright; var tint = Tints[b.Rarity];
            var kind = Ui.Header($"{content.Name("rarity", b.Rarity)} · {content.Name("birthright_group", b.Group)}", tint);
            var name = Hud.Text(Hud.Title, 21, Hud.Ink); name.Text = content.Name("birthright", b.Id);
            var what = Ui.Para(Effect(content, b.Id), new Color("dde3f0"), 13); what.SizeFlagsVertical = SizeFlags.ExpandFill;
            var deed = Ui.Para(Say("awakens", content.Text("birthright", b.Id, "deed")), Hud.Dim, 12);
            var use = Hud.Text(Hud.Strong, 12, b.Active ? Hud.Gold : Hud.Dim); use.Text = b.Active ? Say("active", Say("key")) : Say("passive");
            List<string> notes = []; if (option.DrawnByLastLife) notes.Add(Say("drawn")); if (option.NeverHeld && !firstLife) notes.Add(Say("new")); if (b.AloneOnly) notes.Add(Say("alone"));
            var note = Hud.Text(Hud.Body, 12, new Color("a9d8ff")); note.Text = string.Join(" · ", notes);
            var card = new Button { CustomMinimumSize = new Vector2(264, 176), MouseDefaultCursorShape = CursorShape.PointingHand };
            card.AddThemeStyleboxOverride("focus", Ui.Ring(12));
            var words = Ui.Fill(card, Hud.Stack<VBoxContainer>(5, kind, name, what, deed, note, use)); words.OffsetLeft = 16; words.OffsetRight = -16; words.OffsetTop = 12; words.OffsetBottom = -12; Ui.Grow(card, words, 24);
            card.Pressed += () => Pick(b.Id); _cards.Add((card, b.Id, tint)); row.AddChild(card);
        }
        var odds = Ui.Centered(Hud.Body, 12, Hud.Dim); odds.Text = string.Join("   ", deal.GroupOdds.OrderByDescending(o => o.Chance).Select(o => $"{content.Name("birthright_group", o.Group)} {o.Chance * 100:0}%".Replace(' ', '\u00a0'))); odds.CustomMinimumSize = new Vector2(830, 0);
        var why = Ui.Centered(Hud.Body, 12, Hud.Dim); why.Text = $"{Say("odds_note")} {Say(firstLife ? "why_first" : "why")}";
        _odds = odds; AddChild(Hud.Stack<VBoxContainer>(2, Ui.Header(Say("odds"), Hud.Dim, 2), odds, why));
        Paint();
    }

    /// <summary>What a birthright does in this game so far, which can be less than its full text in the spec.</summary>
    public static string Effect(ContentSet c, string id) => c.Strings.TryGetValue($"birthright.{id}.now", out var now) ? now : c.Text("birthright", id, "effect");
    /// <summary>The same for its stronger form.</summary>
    public static string Awakened(ContentSet c, string id) => c.Strings.TryGetValue($"birthright.{id}.awakened_now", out var now) ? now : c.Text("birthright", id, "awakened");

    /// <summary>For an upright picture 720 wide: one below the other.</summary>
    internal void MakeUpright()
    {
        var below = Hud.Stack<VBoxContainer>(12); AddChild(below); MoveChild(below, _row.GetIndex()); foreach (var (card, _, _) in _cards) { _row.RemoveChild(card); card.CustomMinimumSize = new Vector2(600, 150); below.AddChild(card); } _row.Visible = false; _odds.CustomMinimumSize = new Vector2(600, 0); _odds.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }
    private readonly HBoxContainer _row;
    private readonly Label _odds;

    public void Pick(string id) { Choice = id; Paint(); Picked?.Invoke(); }

    private void Paint()
    {
        foreach (var (card, id, tint) in _cards)
        {
            var on = id == Choice; var fill = on ? new Color("2a2414") with { A = 0.95f } : new Color("0e1322") with { A = 0.92f };
            foreach (var state in new[] { "normal", "pressed" }) card.AddThemeStyleboxOverride(state, Ui.Box(fill, on ? Hud.Gold : tint with { A = 0.45f }, 12, 0, 0, on ? 2 : 1));
            card.AddThemeStyleboxOverride("hover", Ui.Box(fill.Lightened(0.06f), Hud.Gold, 12, 0, 0, on ? 2 : 1)); card.Modulate = Choice is null || on ? Colors.White : new Color(1, 1, 1, 0.62f);
        }
    }
}
