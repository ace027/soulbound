using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Carving runes, at the station where an item is worked on: pick the item and the rune, and in a full item the one that is lost for it. The page says who can carve, and has a plain piece to practice on. <see cref="LiveCombat"/> does the work.
/// </summary>
public partial class CarveScreen : CanvasLayer
{
    private static readonly Color Edge = new("26304c"), Warn = new("ffb36b");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private string _station = "";
    private Control _all = null!;
    private VBoxContainer _rows = null!;
    private Label _name = null!, _what = null!, _why = null!, _doing = null!;
    private ProgressBar _bar = null!;
    private float _age;
    private bool _working;

    public event Action? Closed;
    /// <summary>The player began, or left the work. In a shared world the server has to hear it.</summary>
    public event Action<Chore>? Began;
    public event Action? Left;
    /// <summary>What can be chosen, by "item:0", "rune:ID", "instead:ID" and "plain:ID".</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Begin { get; private set; } = null!;
    internal Button Back { get; private set; } = null!;
    internal Gear? Item { get; private set; }
    /// <summary>A plain piece to practice on, in place of an item.</summary>
    internal string? Plain { get; private set; }
    internal string? Rune { get; private set; }
    internal string? Instead { get; private set; }
    /// <summary>The words about the choice, for the tests.</summary>
    internal string Told => $"{_name.Text} {_what.Text} {_why.Text}";
    private string Say(string key, params object[] with) => Ui.Word(_content, $"carve.{key}", with);
    private RuneRules Rules => _content.Imbuing.Runes;

    /// <summary>What of this life's takes a rune at a station.</summary>
    internal static List<Gear> Items(LiveCombat fight, string station) => [.. fight.Life.Belongings!.All.Where(g => fight.RuneSlots(g) > 0 && fight.EnchantsAt(g) == station)];
    /// <summary>The plain pieces this life can practice on at a station.</summary>
    internal static List<string> Pieces(ContentSet c, LiveCombat fight, string station) => [.. fight.Life.Belongings!.Goods.Keys.Where(id => fight.CanPractice(id) is ImbueUse.Ready or ImbueUse.Lacking && Crafting.For(c.Materials[id].Kind).Station == station)];
    private bool Busy => _fight.Carving is not null || _fight.Practicing is not null;
    private bool Full => Item is { } g && (g.In?.Runes.Count ?? 0) >= _fight.RuneSlots(g);

    public void Setup(ContentSet content, LiveCombat fight, string station)
    {
        _content = content; _fight = fight; _station = station; Layer = 5;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.94f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(700, 44));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = Say("intro"); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 64), new Vector2(1200, 22));
        _rows = Hud.Stack<VBoxContainer>(8); _rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(_rows);
        var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(room); Ui.Fill(_all, scroll); scroll.OffsetLeft = 23; scroll.OffsetTop = 100; scroll.OffsetBottom = -190; scroll.OffsetRight = -23;
        _name = Hud.Text(Hud.Title, 22, Hud.Ink); _what = Ui.Para("", new Color("dde3f0"), 15); _why = Ui.Para("", Warn, 14); _doing = Hud.Text(Hud.Strong, 13, Hud.Gold);
        _bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 9), MaxValue = 1, Step = 0.001, MouseFilter = Control.MouseFilterEnum.Ignore }; _bar.AddThemeStyleboxOverride("background", Ui.Box(new Color("1a2136"), Edge, 4, 0, 0)); _bar.AddThemeStyleboxOverride("fill", Ui.Box(Hud.Gold, Hud.Gold, 4, 0, 0));
        Ui.Pin(_all, Ui.Panel(_name, _what, _why, _doing, _bar), 1, 1, new Vector2(-988, -176), new Vector2(960, 150));
        Begin = Ui.Button(Say("begin"), true, Start); Ui.Pin(_all, Begin, 0, 1, new Vector2(28, -118), new Vector2(210, 42)); Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Plain = _fight.Practicing; Item = Plain is not null ? null : _fight.CarvingInto ?? Items(fight, station).FirstOrDefault(); if (Item is null) Plain ??= Pieces(content, fight, station).FirstOrDefault(); Rune = _fight.Carving ?? Free().FirstOrDefault(); _working = Busy;
        Lay(null); Step(0);
    }

    /// <summary>The runes that aren't on the item yet.</summary>
    private IEnumerable<string> Free() => Rules.Kinds.Keys.Where(id => Item?.In?.Runes.Contains(id) != true);

    public void Step(float dt)
    {
        _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); if (Busy != _working) { _working = Busy; Lay(null); }
        _bar.Visible = _doing.Visible = _working; if (!_working) return; _bar.Value = _fight.CarvingShare; var left = FallenScreen.Clock((1 - _fight.CarvingShare) * Rules.Minutes * 60);
        _doing.Text = _fight.Practicing is { } plain ? Say("practicing", _content.Name("material", plain), left) : Say("doing", _content.Name("rune", _fight.Carving!), Things.Name(_content, _fight.CarvingInto!), left);
    }

    private void Lay(string? focus)
    {
        foreach (var old in _rows.GetChildren()) { _rows.RemoveChild(old); old.QueueFree(); } Open.Clear(); var items = Items(_fight, _station); var plain = Pieces(_content, _fight, _station);
        if (Item is not null && !items.Contains(Item)) Item = items.FirstOrDefault(); if (Plain is not null && !plain.Contains(Plain)) Plain = null; if (Item is null && Plain is null) { Item = items.FirstOrDefault(); if (Item is null) Plain = plain.FirstOrDefault(); }
        if (Rune is null || Item?.In?.Runes.Contains(Rune) == true && !Busy) Rune = Free().FirstOrDefault(); if (!Full || Item!.In!.Runes.Contains(Instead!) != true) Instead = Full ? Item!.In!.Runes[0] : null;
        Group("item", items.Select((g, i) => Card($"item:{i}", Things.Name(_content, g), Places(g), Hud.Ink, g == Item, () => { Item = g; Plain = null; })));
        if (plain.Count > 0) Group("plain", plain.Select(id => Card($"plain:{id}", _content.Name("material", id), Say("have", _fight.Life.Belongings!.Goods.GetValueOrDefault(id)), Hud.Ink, id == Plain, () => { Plain = id; Item = null; })));
        if (Item is not null) Group("rune", Rules.Kinds.Select(k => Card($"rune:{k.Key}", _content.Name("rune", k.Key), Item.In?.Runes.Contains(k.Key) == true ? Say("already") : Does(k.Key), Aspects.Tint(k.Value.Aspect), k.Key == Rune, () => Rune = k.Key)));
        if (Full) Group("instead", Item!.In!.Runes.Select(id => Card($"instead:{id}", _content.Name("rune", id), Does(id), Aspects.Tint(Rules.Kinds[id].Aspect), id == Instead, () => Instead = id)));
        Tell(); (focus is not null && Open.TryGetValue(focus, out var there) ? there : !Begin.Disabled ? Begin : Open.Values.FirstOrDefault() ?? Back).GrabFocus();

        void Group(string what, IEnumerable<Button> cards)
        {
            _rows.AddChild(Ui.Header(Say(what), Hud.Gold)); var flow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; flow.AddThemeConstantOverride("h_separation", 10); flow.AddThemeConstantOverride("v_separation", 8); foreach (var c in cards) flow.AddChild(c);
            if (flow.GetChildCount() > 0) _rows.AddChild(flow); else { flow.Free(); _rows.AddChild(Ui.Para(Say($"no_{what}"), Hud.Dim, 14)); }
        }
    }

    private string Does(string rune) => _content.Strings[$"rune.{rune}.now"];
    private string Places(Gear g) => Say("places", g.In?.Runes.Count ?? 0, _fight.RuneSlots(g));
    private Button Card(string key, string name, string line, Color tint, bool picked, Action pick) { var b = Ui.Choice(name, line, tint, picked, 398); b.Pressed += () => { pick(); Lay(key); }; return Open[key] = b; }

    private void Tell()
    {
        Begin.Text = Say(Busy ? "stop" : "begin"); var minutes = $"{Rules.Minutes:0.#}"; var crystal = _content.Name("material", Rules.Crystal);
        if (Plain is { } plain) { var may = _fight.CanPractice(plain); _name.Text = Say("practice", _content.Name("material", plain)); _what.Text = Say("practice_gives", _content.Name("material", Rules.Practice.Crystal), _content.Name("material", plain), minutes); _why.Text = may == ImbueUse.Lacking ? Say("lacking", _content.Name("material", Rules.Practice.Crystal)) : ""; Begin.Disabled = !Busy && may != ImbueUse.Ready; return; }
        if (Item is not { } g || Rune is not { } rune) { _name.Text = Say("nothing"); _what.Text = Say("first"); _why.Text = ""; Begin.Disabled = !Busy; return; }
        var can = _fight.CanCarve(g, rune, Instead); _name.Text = Say("what", _content.Name("rune", rune), Things.Name(_content, g)); _what.Text = $"{Does(rune)}. {Say("gives", crystal, minutes)}" + (Instead is { } lost ? " " + Say("replaces", _content.Name("rune", lost)) : "") + (_fight.RunesWorn.Contains(rune) ? " " + Say("twice") : "");
        _why.Text = can switch { ImbueUse.Ready => "", ImbueUse.NeedsSkill => Say("needs_skill"), ImbueUse.AlreadyOn => Say("already"), ImbueUse.TooHard => Say("too_hard", _content.Config.Spec.Crafting.GradeRanks[Rules.Crystal]), ImbueUse.Lacking => Say("lacking", crystal), _ => Say("not_now") };
        Begin.Disabled = !Busy && can != ImbueUse.Ready;
    }

    private void Start()
    {
        if (Busy) { _fight.StopWork(); Left?.Invoke(); return; }
        var wish = Plain is { } piece ? new Chore(ChoreKind.Practice, piece) : Item is { } on && Rune is { } what ? Chore.Carve(_fight.Life, on, what, Instead) : null;
        if ((Plain is { } plain ? _fight.StartPractice(plain) : Item is { } g && Rune is { } rune ? _fight.StartCarving(g, rune, Instead) : ImbueUse.NotNow) is not ImbueUse.Ready) Refused(); else Began?.Invoke(wish!);
    }

    /// <summary>It can't be begun right now.</summary>
    public void Refused() => _why.Text = Say("not_now");

    /// <summary>The life the page is about has been told anew.</summary>
    public void Take(LiveCombat fight)
    {
        var at = Item is null ? -1 : _fight.Life.Belongings!.All.ToList().IndexOf(Item); var on = Open.FirstOrDefault(o => o.Value.HasFocus()).Key; _fight = fight; _working = Busy;
        Item = at < 0 ? null : fight.Life.Belongings!.All.ElementAtOrDefault(at); if (Item is not null && Instead is { } lost && Item.In?.Runes.Contains(lost) != true) Instead = null; if (Rune is { } rune && Item?.In?.Runes.Contains(rune) == true) Rune = Free().FirstOrDefault(); Lay(on);
    }
}
