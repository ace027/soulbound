using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The page of a home. At the claim stone it says how long the upkeep is paid, takes more of it, and has a list of what can be raised. At the chest it shows what lies in it beside what is carried. <see cref="LiveCombat"/> decides whether any of it can be done.</summary>
public partial class HomeScreen : CanvasLayer
{
    public event Action? Closed;
    /// <summary>The player wants to choose a place for this building. A workshop is for one craft.</summary>
    public Action<string, string?>? Builds { get; set; }
    /// <summary>What was carried off a site and is too heavy.</summary>
    public Action<Find>? TooHeavy { get; set; }
    /// <summary>The buttons, by what they do: "pay", "pay_all", "build.house", "build.workshop.smithing", "carry.house", "in.oak", "in_all.oak", "out.oak".</summary>
    internal Dictionary<string, Button> Choices { get; } = [];
    /// <summary>What it says, for the tests.</summary>
    internal List<string> Rows { get; } = [];
    internal Button Shut { get; private set; } = null!;
    internal string Told => _told.Text;

    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private bool _chest;
    private HBoxContainer _columns = null!;
    private Label _told = null!, _weight = null!;

    private string Say(string key, params object[] with) => Ui.Word(_content, $"home.{key}", with);
    private Belongings Own => _fight.Life.Belongings!;

    public void Setup(ContentSet content, LiveCombat fight, bool chest)
    {
        (_content, _fight, _chest) = (content, fight, chest); Layer = 7; Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } }); var all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say(chest ? "chest_title" : "title"); Ui.Pin(all, title, 0, 0, new Vector2(28, 18), new Vector2(500, 44)); Ui.Pin(all, Ui.Para(Say(chest ? "chest_intro" : "intro"), Hud.Dim, 15), 0, 0, new Vector2(28, 64), new Vector2(1000, 24));
        _weight = Hud.Text(Hud.Strong, 14, Hud.Ink); _weight.HorizontalAlignment = HorizontalAlignment.Right; Ui.Pin(all, _weight, 1, 0, new Vector2(-628, 30), new Vector2(600, 20));
        Shut = Ui.Button(Say("close"), false, Close); Ui.Pin(all, Shut, 0, 1, new Vector2(28, -66), new Vector2(210, 42)); _told = Ui.Para("", Hud.Gold, 15); Ui.Pin(all, _told, 0, 1, new Vector2(262, -58), new Vector2(760, 26));
        _columns = Hud.Stack<HBoxContainer>(24); var middle = Ui.Fill(all, new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }); (middle.OffsetLeft, middle.OffsetRight, middle.OffsetTop, middle.OffsetBottom) = (28, -28, 104, -84); middle.AddChild(_columns); Lay(null);
    }

    private void Lay(string? focus)
    {
        foreach (var old in _columns.GetChildren()) { _columns.RemoveChild(old); old.QueueFree(); } Choices.Clear(); Rows.Clear();
        _weight.Text = $"{Ui.Word(_content, "bag.coin", Own.Coin)}   ·   {Ui.Word(_content, "bag.weight", $"{Outfit.Load(_fight.Life):0.#}", $"{Outfit.Limit(_fight.Life):0.#}")}"; if (_chest) LayChest(); else LayStone();
        (focus is not null && Choices.TryGetValue(focus, out var on) && !on.Disabled ? on : Choices.Values.FirstOrDefault(b => !b.Disabled) ?? Shut).CallDeferred(Control.MethodName.GrabFocus);
    }

    private VBoxContainer Column(string heading)
    {
        var rows = Hud.Stack<VBoxContainer>(8); rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        scroll.AddChild(rows); _columns.AddChild(scroll); var head = Hud.Text(Hud.Title, 20, Hud.Gold); head.Text = heading; rows.AddChild(head); Rows.Add(heading); return rows;
    }

    private Label Line(string text, Color? color = null) { Rows.Add(text); return Ui.Para(text, color ?? new Color("dde3f0"), 15); }
    private Button Choice(string id, string text, bool gold, bool can, Action does) { var b = Ui.Button(text, gold, does); b.Disabled = !can; b.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin; Choices[id] = b; return b; }

    // ---- at the claim stone -------------------------------------------------------------------------

    private void LayStone()
    {
        var rows = Column(Say("upkeep")); var paid = _fight.PaidDays; var minutes = _content.Config.Spec.Time.InGameDayRealMinutes; var unpaidFor = _content.Settlements.Decline.UnpaidDaysAlone;
        rows.AddChild(Line(paid > 0 ? Say("paid", $"{paid:0.#}", $"{Math.Ceiling(paid * minutes):0}") : Say("not_paid", $"{Math.Max(0, unpaidFor + paid):0.#}"), paid > 1 ? null : new Color("ffb36b"))); var most = _fight.DaysToPay;
        foreach (var (id, days) in most > 1 ? new[] { ("pay", 1), ("pay_all", most) } : most == 1 ? [("pay", 1)] : [])
        {
            var (coin, goods) = _fight.UpkeepFor(days); rows.AddChild(Choice(id, Say(days == 1 ? "pay_one" : "pay_more", days, coin, goods), id == "pay", true, () => { var came = _fight.PayUpkeep(days); _told.Text = came == HomeUse.Done ? Say("thanks") : Say(came == HomeUse.PaidUp ? "paid_up" : "cant_pay"); Lay(id); }));
        }
        if (most == 0) rows.AddChild(Line(Say("paid_up"), Hud.Dim));

        rows = Column(Say("buildings")); if (_fight.Home is not { } home) return;
        foreach (var b in home.Buildings) rows.AddChild(Ui.Panel(Head(b.Id, b.Craft), Line(_fight.Works(b) ? Gives(b.Id, b.Craft) : Say("rests"))));
        foreach (var s in home.Sites.ToList())
        {
            var lacks = string.Join(", ", _fight.Lacks(s).Select(l => Things.Name(_content, l.Material, l.Count))); rows.AddChild(Ui.Panel(Head(s.Id, s.Craft), Line(Say(lacks == "" ? "site" : "site_lacks", $"{_fight.RaisedShare(s) * 100:0}", lacks)), Choice($"carry.{s.Id}", Say("carry_off"), false, true, () => { if (_fight.CarryOff(s) is { } left && !left.Empty) TooHeavy?.Invoke(left); _told.Text = Say("carried"); Lay(null); })));
        }
        // Only what the played game can show yet. The others follow with their own part.
        foreach (var id in new[] { "house", "workshop" }.Where(id => !home.Buildings.Concat<object>(home.Sites).Any(b => (b as Building)?.Id == id || (b as BuildingSite)?.Id == id)))
            rows.AddChild(Ui.Panel(Head(id), Line(Gives(id)), Line(Say("takes", string.Join(", ", _content.Settlements.BuildingById[id].Takes.Select(t => Things.Name(_content, t.Key, t.Value))), $"{Math.Ceiling(_content.Settlements.BuildingById[id].Units / _content.Settlements.Raising.UnitsPerMinute):0}"), Hud.Dim), id == "workshop" ? Crafts() : Choice($"build.{id}", Say("choose"), true, true, () => Builds?.Invoke(id, null))));
    }

    /// <summary>One button for each craft that a workshop can be for.</summary>
    private HFlowContainer Crafts()
    {
        var row = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("h_separation", 8); row.AddThemeConstantOverride("v_separation", 8); foreach (var (craft, _) in Crafting.ForWorkshops(_content)) row.AddChild(Choice($"build.workshop.{craft}", _content.Name("skill", craft), true, true, () => Builds?.Invoke("workshop", craft))); return row;
    }

    /// <summary>What a building gives, in words.</summary>
    private string Gives(string id, string? craft = null)
    {
        if (id != "workshop") return Say($"gives.{id}"); var low = $"{_content.Settlements.BuildingById[id].Gives!.OneLower * 100:0}"; var usual = $"{_content.Config.Spec.Crafting.Safe.OneLower * 100:0}";
        return craft is null ? Say("gives.workshop", low, usual) : Say("gives.workshop_of", _content.Text("station", Crafting.ForWorkshops(_content).First(w => w.Craft == craft).Station, "name"), _content.Name("skill", craft), low, usual);
    }

    private Label Head(string building, string? craft = null) { var l = Hud.Text(Hud.Title, 18, Hud.Ink); l.Text = craft is null ? _content.Name("building", building) : Say("for_craft", _content.Name("building", building), _content.Name("skill", craft)); Rows.Add(l.Text); return l; }

    // ---- at the chest ---------------------------------------------------------------------------------

    private void LayChest()
    {
        if (_fight.House is not { } house) return; var works = _fight.HouseWorks; var mine = Column(Say("carried_now")); if (!works) mine.AddChild(Line(Say("chest_unpaid"), new Color("ffb36b")));
        foreach (var (id, n) in Own.Goods.Where(g => g.Value > 0).OrderBy(g => _content.Name("material", g.Key)).ToList()) mine.AddChild(Row(Things.Name(_content, id, n), n, works, "in", id, count => _fight.Store(id, count)));
        var nth = 0; foreach (var g in Own.Bag.Where(g => !g.Starting).ToList()) mine.AddChild(Row(Things.Full(_content, g), 1, works, "in", $"gear{nth++}", _ => _fight.Store(g))); if (mine.GetChildCount() == 1) mine.AddChild(Line(Say("nothing"), Hud.Dim));
        var there = Column(Say("in_chest")); foreach (var (id, n) in house.Chest.Goods.OrderBy(g => _content.Name("material", g.Key)).ToList()) there.AddChild(Row(Things.Name(_content, id, n), n, true, "out", id, count => _fight.Fetch(id, count)));
        nth = 0; foreach (var g in house.Chest.Gear.ToList()) there.AddChild(Row(Things.Full(_content, g), 1, true, "out", $"gear{nth++}", _ => _fight.Fetch(g))); if (there.GetChildCount() == 1) there.AddChild(Line(Say("nothing"), Hud.Dim));
    }

    private HBoxContainer Row(string name, int count, bool can, string way, string id, Func<int, HomeUse> does)
    {
        var row = Hud.Stack<HBoxContainer>(8); var l = Hud.Text(Hud.Body, 16, Hud.Ink); l.Text = name; l.ClipText = true; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(l); Rows.Add(name);
        void Do(string key, int n) { var came = does(n); _told.Text = came switch { HomeUse.Done => "", HomeUse.TooHeavy => Say("too_heavy"), HomeUse.Unpaid => Say("chest_unpaid"), _ => Say("not_now") }; Lay(key); }
        row.AddChild(Choice($"{way}.{id}", Say(way), false, can, () => Do($"{way}.{id}", 1))); if (count > 1) row.AddChild(Choice($"{way}_all.{id}", Say("all"), false, can, () => Do($"{way}_all.{id}", count))); return row;
    }

    public void Close() => Closed?.Invoke();
    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B })) return; GetViewport().SetInputAsHandled(); Close();
    }
}
