using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The oaths, in words. <see cref="Oaths"/> knows what each asks and gives.</summary>
public static class OathWords
{
    private static string Say(ContentSet c, string key, params object[] with) => Ui.Word(c, $"oath.{key}", with);
    public static string Name(ContentSet c, string id) => c.Text("oath", id, "name");
    public static string NameOf(ContentSet c, SwornOath o) => o.Chosen is { } chosen ? Say(c, "of", Name(c, o.Id), Chosen(c, c.Oaths.ById[o.Id], chosen)) : Name(c, o.Id);
    private static string Chosen(ContentSet c, OathDef def, string chosen) => c.Name(def.Chooses switch { "aspect" => "tag", "foe" => "creature", _ => "faction" }, chosen);

    /// <summary>How much faster what it favors grows.</summary>
    public static string Gives(ContentSet c, OathDef def, string? chosen = null)
    {
        var on = def.Tags.Select(t => t switch { "any" => Say(c, "any"), "aspects" => Say(c, "aspects"), "chosen" => chosen is null ? Say(c, "chosen") : Chosen(c, def, chosen), "foe" => Say(c, "foe"), _ => c.Name("tag", t) })
            .Concat(def.Intents.Select(i => i == "any" ? Say(c, "techniques") : Say(c, "intent", c.Name("intent", i)))).ToList();
        return Say(c, "gives", $"{def.Bonus * 100:0}", string.Join(", ", on)) + (def.NewLandDays is { } days ? ". " + Say(c, "gives.new_land", $"{days:0.#}") : "");
    }

    /// <summary>What it opens, and how far that is once it has been sworn.</summary>
    public static string Opens(ContentSet c, OathDef def, SwornOath? sworn = null, double days = 0)
    {
        var opens = Say(c, "opens", c.Text("oath", def.Id, "opens")); if (def.Opens is not { } to || sworn is null && opens.Any(char.IsDigit)) return opens;   // its own words say how many
        return $"{opens}. " + (to.Counts is { } what ? Say(c, $"count.{what}", sworn?.Count ?? 0, to.Times) : Say(c, "count.days", $"{Math.Floor(days):0}", $"{to.Days:0}"));
    }

    /// <summary>One that is kept, in a line or two for a page: what breaks it, what it gives and how far it is.</summary>
    public static string Kept(ContentSet c, Oaths of, SwornOath o)
    {
        var def = c.Oaths.ById[o.Id]; var days = of.DaysKept(o);
        return string.Join(" ", [$"{NameOf(c, o)}:", Say(c, days < 1 ? "kept_today" : "kept", $"{Math.Floor(days):0}"), Breaks(c, o.Id) + ".", Gives(c, def, o.Chosen) + ".", .. How(c, of, o), Opens(c, def, o, days) + (o.Warned ? $". {Say(c, "was_warned")}." : "."), .. of.Rests(o) ? [Say(c, "rests")] : Array.Empty<string>()]);
    }
    /// <summary>How it stands with one that hangs on nights or on a foe.</summary>
    public static IEnumerable<string> How(ContentSet c, Oaths of, SwornOath o)
    {
        var def = c.Oaths.ById[o.Id]; if (of.Rests(o)) yield break;
        if (of.NewLandLeft(o) is { } left) yield return left > 0 ? Say(c, "new_land.left", $"{left:0.0}") : Say(c, "new_land.rests"); if (def.NewLands > 0) yield return Say(c, "new_land.count", o.Count, def.NewLands);
        if (def.Chooses != "foe") yield break; if (o.Fulfilled) yield return Say(c, "foe.fallen"); else if (def.WearyAfterDays is { } days && of.DaysKept(o) >= days) yield return Say(c, "foe.weary");
    }
    public static string Breaks(ContentSet c, string id) => Say(c, "breaks", c.Text("oath", id, "broken"));

    public static string Refused(ContentSet c, Oaths of, string id, OathRefusal why) => why switch
    {
        OathRefusal.Full => Say(c, "refused.full"), OathRefusal.Oathbreaker => Say(c, "refused.oathbreaker"), OathRefusal.CostsNothing => Say(c, "refused.costs_nothing"),
        OathRefusal.NotWithAnother => Say(c, "refused.not_with", string.Join(", ", of.Kept.Where(o => c.Oaths.ById[id].NotWith.Contains(o.Id)).Select(o => Name(c, o.Id)))), OathRefusal.Waits => c.Strings.TryGetValue($"oath.{id}.waits", out var waits) ? waits : Say(c, c.Oaths.ById[id].AloneOnly ? "refused.only_alone" : "refused.alone"), OathRefusal.HasAHome => Say(c, "refused.has_home"),
        OathRefusal.FirstLife => Say(c, "refused.first_life"), OathRefusal.Choose when c.Oaths.ById[id].Chooses == "aspect" => Say(c, "refused.no_spell"), OathRefusal.Choose when c.Oaths.ById[id].Chooses == "foe" => Say(c, "refused.no_foe", c.Oaths.ById[id].LevelsBelow), _ => Say(c, "refused.not_now"),
    };
}

/// <summary>The page where oaths are sworn: before a life begins, where one can be laid down again until the life wakes, and at a wayshrine, where it is final and asks twice. What isn't in the game yet is shown with what it waits for.</summary>
public partial class OathScreen : CanvasLayer
{
    public event Action? Closed;
    /// <summary>Something was sworn or laid down before the birth.</summary>
    public event Action? Changed;
    /// <summary>Swears it at a shrine. In a shared world the answer comes later, through <see cref="Answered"/>, and until then this says nothing.</summary>
    public Func<string, string?, OathRefusal?> Swears { get; set; } = (_, _) => OathRefusal.NotFree;
    /// <summary>Others play in this world too.</summary>
    public bool Others { get; init; }
    /// <summary>The buttons, by oath, and by oath and aspect: "one_flame:fire".</summary>
    internal Dictionary<string, Button> Choices { get; } = [];
    /// <summary>What it says, one line for each oath, for the tests.</summary>
    internal List<string> Rows { get; } = [];
    internal Button Shut { get; private set; } = null!;

    private ContentSet _content = null!;
    private LifeState _life = null!;
    private bool _birth;
    private VBoxContainer _rows = null!;
    private Label _told = null!;
    private ScrollContainer _scroll = null!;
    private Control _intro = null!;
    private string? _aspect, _foe, _sure, _waits;

    private string Say(string key, params object[] with) => Ui.Word(_content, $"oath.{key}", with);

    /// <param name="birth">The life hasn't begun yet.</param>
    public void Setup(ContentSet content, LifeState life, bool birth)
    {
        (_content, _life, _birth) = (content, life, birth); Layer = 7; Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } }); var all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("title"); Ui.Pin(all, title, 0, 0, new Vector2(28, 18), new Vector2(500, 44)); Ui.Pin(all, Ui.Para(Say(birth ? "intro_birth" : "intro_shrine"), Hud.Dim, 15), 0, 0, new Vector2(28, 64), new Vector2(1000, 24));
        Shut = Ui.Button(Say(birth ? "done" : "close"), birth, Close); Ui.Pin(all, Shut, 0, 1, new Vector2(28, -66), new Vector2(210, 42)); _told = Ui.Para("", Hud.Gold, 15); Ui.Pin(all, _told, 0, 1, new Vector2(262, -58), new Vector2(760, 26));
        _rows = Hud.Stack<VBoxContainer>(10); _rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; scroll.AddChild(_rows); _scroll = scroll; _intro = all.GetChild<Control>(1); Ui.Fill(all, scroll); (scroll.OffsetLeft, scroll.OffsetRight, scroll.OffsetTop, scroll.OffsetBottom) = (28, -28, 100, -82);
        Lay(null);
    }

    /// <summary>The life has come back from the server.</summary>
    internal void Take(LiveCombat fight) { if (_life == fight.Life) return; _life = fight.Life; if (_waits is null) Lay(null); }

    private OathRefusal Refusal(OathDef o) => !Oaths.Offered(_content, Others).Contains(o) ? OathRefusal.Waits : _life.Vows.CanSwear(o.Id, _birth, Chosen(o) ?? Names(o).FirstOrDefault(), firstLife: _birth && _life.Soul is { Lives: 0 });

    /// <summary>What an oath can name: aspects, or foes.</summary>
    private IReadOnlyList<string> Names(OathDef o) => o.Chooses switch { "aspect" => [.. _life.Vows.Aspects(_birth)], "foe" => _life.Vows.Foes(o.Id), _ => [] };
    /// <summary>What was picked for it.</summary>
    private string? Chosen(OathDef o) => o.Chooses switch { "aspect" => _aspect, "foe" => _foe, _ => null };

    private void Lay(string? focus)
    {
        foreach (var old in _rows.GetChildren()) old.QueueFree(); Choices.Clear(); Rows.Clear();
        var grid = new GridContainer { Columns = Upright ? 1 : 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 14); grid.AddThemeConstantOverride("v_separation", 12); _rows.AddChild(grid);
        // Those that are held stand first, then what can be sworn, then the rest.
        foreach (var o in _content.Oaths.Oaths.OrderBy(o => Held(o) is not null ? 0 : Refusal(o) switch { OathRefusal.None or OathRefusal.Full => 1, OathRefusal.Waits => 3, _ => 2 })) grid.AddChild(Card(o));
        (focus is not null && Choices.TryGetValue(focus, out var on) && !on.Disabled ? on : Shut).CallDeferred(Control.MethodName.GrabFocus);
    }

    private SwornOath? Held(OathDef o) => _life.Vows.Kept.FirstOrDefault(s => s.Id == o.Id);

    private Control Card(OathDef o)
    {
        var held = Held(o); var refused = held is null ? Refusal(o) : OathRefusal.None; var can = refused == OathRefusal.None; var ink = held is not null ? Hud.Gold : can ? Hud.Ink : Hud.Dim;
        var head = Hud.Text(Hud.Title, 18, ink); head.Text = held is null ? OathWords.Name(_content, o.Id) : OathWords.NameOf(_content, held); head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        List<Control> rows = [head, Ui.Para(_content.Text("oath", o.Id, "vow"), new Color("dde3f0"), 15)]; var told = new List<string> { head.Text };
        void Line(string text, Color color) { rows.Add(Ui.Para(text, color, 13)); told.Add(text); }
        Line(OathWords.Breaks(_content, o.Id), new Color("e0a49a")); Line(OathWords.Gives(_content, o, held?.Chosen ?? (_sure == o.Id ? Chosen(o) : null)), new Color("a9d6b4")); Line(OathWords.Opens(_content, o, held, held is null ? 0 : _life.Vows.DaysKept(held)), new Color("a9c4ff"));
        if (held is not null) foreach (var line in OathWords.How(_content, _life.Vows, held)) Line(line, Hud.Dim);
        // The two together leave a fight against people only one way out.
        if (can && Hard(o.Id) is { } other && _life.Vows.Kept.Any(s => s.Id == other)) Line(Say("hard_together", OathWords.Name(_content, other)), Hud.Gold);
        if (held is not null) { if (_birth) rows.Add(Pressed(o.Id, Say("take_back"), false, () => { _life.Vows.TakeBack(o.Id); _told.Text = ""; Changed?.Invoke(); Lay(o.Id); })); else Line(Say(_life.Vows.Rests(held) ? "rests" : "sworn"), Hud.Gold); }
        else if (!can) Line(OathWords.Refused(_content, _life.Vows, o.Id, refused), Hud.Dim);
        else if (o.Chooses is not null && _sure != o.Id) rows.Add(Named(o));
        else rows.Add(Pressed(o.Id, Say(_birth ? "swear" : _sure == o.Id ? "sure" : "swear"), _sure == o.Id, () => Press(o, null)));
        var panel = Ui.Panel([.. rows]); panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; panel.CustomMinimumSize = new Vector2(400, 0); if (!can && held is null) panel.Modulate = new Color(1, 1, 1, 0.75f); Rows.Add(string.Join(" | ", told)); return panel;
    }

    private static string? Hard(string id) => id switch { "gentle_path" => "unbowed_oath", "unbowed_oath" => "gentle_path", _ => null };

    private Button Pressed(string id, string text, bool gold, Action does) { var b = Ui.Button(text, gold, does); b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; b.Disabled = _waits is not null; Choices[id] = b; return b; }

    /// <summary>One button for each aspect it can name, any before the birth and later those of the spells this life knows, or for each foe.</summary>
    private Control Named(OathDef o)
    {
        var row = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("h_separation", 6); row.AddThemeConstantOverride("v_separation", 6);
        foreach (var name in Names(o))
        {
            var b = new Button { Text = _content.Name(o.Chooses == "foe" ? "creature" : "tag", name), MouseDefaultCursorShape = Control.CursorShape.PointingHand, Disabled = _waits is not null }; b.AddThemeFontOverride("font", Hud.Strong); b.AddThemeFontSizeOverride("font_size", 13); b.AddThemeColorOverride("font_color", o.Chooses == "foe" ? Hud.Ink : Aspects.Tint(name));
            b.AddThemeStyleboxOverride("normal", Ui.Box(new Color("0e1322"), new Color("3a4566"), 8, 12, 6)); foreach (var state in new[] { "hover", "pressed" }) b.AddThemeStyleboxOverride(state, Ui.Box(new Color("1a2236"), Hud.Gold, 8, 12, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(8)); b.Pressed += () => Press(o, name); Choices[$"{o.Id}:{name}"] = b; row.AddChild(b);
        }
        return row;
    }

    private void Press(OathDef o, string? name)
    {
        if (_waits is not null) return; if (name is not null) { if (o.Chooses == "foe") _foe = name; else _aspect = name; } var chosen = Chosen(o);
        if (_birth) { if (_life.Vows.Swear(o.Id, true, chosen) == OathRefusal.None) Changed?.Invoke(); Lay(o.Id); return; }
        if (_sure != o.Id) { _sure = o.Id; _told.Text = Say("final"); Lay(o.Id); return; }
        _waits = o.Id; if (Swears(o.Id, chosen) is { } came) Answered(came); else Lay(null);
    }

    /// <summary>What came of it at the shrine.</summary>
    public void Answered(OathRefusal came)
    {
        if (_waits is not { } id) return; _waits = _sure = null; _told.Text = came == OathRefusal.None ? Say("is_sworn", OathWords.Name(_content, id)) : OathWords.Refused(_content, _life.Vows, id, came); Lay(null);
    }

    /// <summary>For an upright film, as wide as a phone: one oath below the other.</summary>
    internal void MakeUpright()
    {
        Upright = true; _intro.OffsetRight = 512; _scroll.OffsetTop = 150; _scroll.OffsetBottom = -130; _told.OffsetLeft = 28; _told.OffsetRight = 512; _told.OffsetTop = -122; _told.OffsetBottom = -74; Lay(null);
    }
    internal bool Upright { get; private set; }
    private float _glides;
    /// <summary>For a film: goes slowly to one of the oaths. <paramref name="by"/> is how much of the way in one picture.</summary>
    internal void Glide(string id, float by)
    {
        _scroll.FollowFocus = false; var to = 0f; if (Choices.TryGetValue(id, out var b)) { Node n = b; while (n.GetParent() is not GridContainer) n = n.GetParent(); var card = (Control)n; to = Mathf.Max(0, card.Position.Y - (_scroll.Size.Y - card.Size.Y) * 0.4f); }
        _glides = Mathf.Lerp(_glides, to, Mathf.Clamp(by, 0, 1)); _scroll.ScrollVertical = Mathf.RoundToInt(_glides);
    }

    public void Close() => Closed?.Invoke();
    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B })) return;
        GetViewport().SetInputAsHandled(); if (_sure is not null && _waits is null) { _sure = null; _told.Text = ""; Lay(null); return; } Close();
    }
}
