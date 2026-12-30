using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// Setting a spell into an item, at the station where that item is worked on: pick the item, the spell and the crystal, and the page says what comes of it. The world goes on behind it. <see cref="LiveCombat"/> does the work.
/// </summary>
public partial class EnchantScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c"), Warn = new("ffb36b");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private string _station = "";
    private Control _all = null!;
    private VBoxContainer _rows = null!;
    private Label _name = null!, _what = null!, _why = null!, _doing = null!;
    private ProgressBar _bar = null!;
    private float _age;
    private Gear? _worked;

    public event Action? Closed;
    /// <summary>The player began, or left the work. In a shared world the server has to hear it.</summary>
    public event Action<Chore>? Began;
    public event Action? Left;
    /// <summary>What can be chosen, by "item:0", "spell:ID" and "crystal:ID".</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Begin { get; private set; } = null!;
    internal Button Back { get; private set; } = null!;
    internal Gear? Item { get; private set; }
    internal string? Spell { get; private set; }
    internal string? Crystal { get; private set; }
    /// <summary>The words about the choice, for the tests.</summary>
    internal string Told => $"{_name.Text} {_what.Text} {_why.Text}";
    private string Say(string key, params object[] with) => Ui.Word(_content, $"enchant.{key}", with);

    /// <summary>What of this life's can be enchanted at a station.</summary>
    internal static List<Gear> Items(ContentSet c, LiveCombat fight, string station) => [.. fight.Life.Belongings!.All.Where(g => c.Gear[g.Kind] is { Natural: false } def && c.Imbuing.Enchanting.Slots.Contains(def.Slot) && fight.EnchantsAt(g) == station)];
    /// <summary>The spells that can go into an item. One that sleeps can't.</summary>
    private List<string> Spells() => [.. _fight.Life.Skills.Keys.Where(id => _content.WeaveOf(id) is { } w && !_content.Imbuing.Enchanting.NeverShapes.Contains(w.Shape) && !_fight.Asleep(id))];
    private IEnumerable<string> Crystals => _content.Imbuing.Enchanting.Holds.OrderBy(h => h.Value).Select(h => h.Key);
    private int Have(string id) => _fight.Life.Belongings!.Goods.GetValueOrDefault(id);

    public void Setup(ContentSet content, LiveCombat fight, string station)
    {
        _content = content; _fight = fight; _station = station; Layer = 5;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.94f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(700, 44));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = Say("intro", _content.Imbuing.Enchanting.WaitSeconds); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 64), new Vector2(1200, 22));
        _rows = Hud.Stack<VBoxContainer>(8); _rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(_rows);
        var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(room); Ui.Fill(_all, scroll); scroll.OffsetLeft = 23; scroll.OffsetTop = 100; scroll.OffsetBottom = -190; scroll.OffsetRight = -23;
        _name = Hud.Text(Hud.Title, 22, Hud.Ink); _what = Ui.Para("", new Color("dde3f0"), 15); _why = Ui.Para("", Warn, 14); _doing = Hud.Text(Hud.Strong, 13, Hud.Gold);
        _bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 9), MaxValue = 1, Step = 0.001, MouseFilter = Control.MouseFilterEnum.Ignore }; _bar.AddThemeStyleboxOverride("background", Ui.Box(new Color("1a2136"), Edge, 4, 0, 0)); _bar.AddThemeStyleboxOverride("fill", Ui.Box(Hud.Gold, Hud.Gold, 4, 0, 0));
        Ui.Pin(_all, Ui.Panel(_name, _what, _why, _doing, _bar), 1, 1, new Vector2(-988, -176), new Vector2(960, 150));
        Begin = Ui.Button(Say("begin"), true, Start); Ui.Pin(_all, Begin, 0, 1, new Vector2(28, -118), new Vector2(210, 42)); Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Item = _fight.Enchanting ?? Items(content, fight, station).FirstOrDefault(); Spell = _fight.EnchantingWith ?? Spells().FirstOrDefault(); Crystal = Crystals.FirstOrDefault(c => Have(c) > 0) ?? Crystals.First(); _worked = _fight.Enchanting;
        Lay(null); Step(0);
    }

    public void Step(float dt)
    {
        _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); if (_fight.Enchanting != _worked) { _worked = _fight.Enchanting; Lay(null); }
        _bar.Visible = _doing.Visible = _worked is not null; if (_worked is not { } g) return; _bar.Value = _fight.EnchantingShare;
        _doing.Text = Say("doing", _content.Name("skill", _fight.EnchantingWith!), Things.Name(_content, g), FallenScreen.Clock((1 - _fight.EnchantingShare) * _content.Imbuing.Enchanting.Minutes * 60));
    }

    private void Lay(string? focus)
    {
        foreach (var old in _rows.GetChildren()) { _rows.RemoveChild(old); old.QueueFree(); } Open.Clear(); var items = Items(_content, _fight, _station); if (Item is not null && !items.Contains(Item)) Item = items.FirstOrDefault();
        Group("item", items.Select((g, i) => Card($"item:{i}", Things.Name(_content, g), g.In?.Weave is { } w ? Things.Charges(_content, w) : Say("empty"), Hud.Ink, g == Item, () => Item = g)));
        Group("spell", Spells().Select(id => Card($"spell:{id}", _content.Name("skill", id), Say("power", $"{_content.WeaveOf(id)!.Power:0.#}"), Aspects.Tint(_content.Skills[id].Aspect), id == Spell, () => Spell = id)));
        Group("crystal", Crystals.Select(id => Card($"crystal:{id}", _content.Name("material", id), Say("holds", $"{_content.Imbuing.Enchanting.Holds[id]:0}", Have(id)), Have(id) > 0 ? Hud.Ink : Hud.Dim, id == Crystal, () => Crystal = id)));
        Tell(); (focus is not null && Open.TryGetValue(focus, out var there) ? there : !Begin.Disabled ? Begin : Open.Values.FirstOrDefault() ?? Back).GrabFocus();

        void Group(string what, IEnumerable<Button> cards)
        {
            _rows.AddChild(Ui.Header(Say(what), Hud.Gold)); var flow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; flow.AddThemeConstantOverride("h_separation", 10); flow.AddThemeConstantOverride("v_separation", 8); foreach (var c in cards) flow.AddChild(c);
            if (flow.GetChildCount() > 0) _rows.AddChild(flow); else { flow.Free(); _rows.AddChild(Ui.Para(Say($"no_{what}"), Hud.Dim, 14)); }
        }
    }

    private Button Card(string key, string name, string line, Color tint, bool picked, Action pick)
    {
        // A tick says which one is chosen, not only the color.
        var top = Hud.Text(Hud.Title, 17, tint); top.Text = picked ? $"✓ {name}" : name; top.ClipText = true; top.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; var sub = Hud.Text(Hud.Strong, 12, Hud.Dim); sub.Text = line;
        var words = Hud.Stack<VBoxContainer>(0, top, sub); words.Alignment = BoxContainer.AlignmentMode.Center; var b = new Button { CustomMinimumSize = new Vector2(280, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); b.Pressed += () => { pick(); Lay(key); }; return Open[key] = b;
    }

    private void Tell()
    {
        var rules = _content.Imbuing.Enchanting; Begin.Text = Say(_fight.Enchanting is null ? "begin" : "stop");
        if (Item is not { } g || Spell is not { } spell || Crystal is not { } crystal) { _name.Text = Say("nothing"); _what.Text = Say("first"); _why.Text = ""; Begin.Disabled = _fight.Enchanting is null; return; }
        var knows = LifeEngine.Knows(_fight.Life, rules.Skill); var can = _fight.CanEnchant(g, spell, crystal); var minutes = $"{rules.Minutes:0.#}";
        _name.Text = Say("what", _content.Name("skill", spell), Things.Name(_content, g)); _what.Text = Say("gives", knows ? rules.Charges : rules.ChargesUntaught, _content.Name("material", crystal), minutes) + (g.In?.Weave is { } old ? " " + Say("replaces", _content.Name("skill", old.Skill)) : "");
        _why.Text = can switch
        {
            ImbueUse.Ready => knows ? "" : Untaught(), ImbueUse.TooStrong => Say("too_strong", _content.Name("material", crystal), $"{rules.Holds[crystal]:0}", $"{_content.WeaveOf(spell)!.Power:0.#}"), ImbueUse.NeedsSkill => Say("needs_skill", _content.Name("material", crystal)) + " " + Untaught(),
            ImbueUse.TooHard => Say("too_hard", _content.Config.Spec.Crafting.GradeRanks[crystal]), ImbueUse.Lacking => Say("lacking", _content.Name("material", crystal)), ImbueUse.Asleep => Say("asleep"), _ => Say("not_now"),
        };
        Begin.Disabled = _fight.Enchanting is null && can != ImbueUse.Ready;
    }

    /// <summary>How far away the skill is.</summary>
    private string Untaught() { var (have, need) = _fight.Toward(_content.Skills[_content.Imbuing.Enchanting.Skill]); return Say("untaught", $"{have:0}", $"{need:0}"); }

    private void Start()
    {
        if (_fight.Enchanting is not null) { _fight.StopWork(); Left?.Invoke(); return; }
        if (Item is not { } g || Spell is not { } spell || Crystal is not { } crystal) return;
        if (_fight.StartEnchanting(g, spell, crystal) is not ImbueUse.Ready) Refused(); else Began?.Invoke(Chore.Enchant(_fight.Life, g, spell, crystal));
    }

    /// <summary>It can't be begun right now.</summary>
    public void Refused() => _why.Text = Say("not_now");

    /// <summary>The life the page is about has been told anew.</summary>
    public void Take(LiveCombat fight)
    {
        var at = Item is null ? -1 : _fight.Life.Belongings!.All.ToList().IndexOf(Item); var on = Open.FirstOrDefault(o => o.Value.HasFocus()).Key; _fight = fight; _worked = fight.Enchanting;
        Item = at < 0 ? null : fight.Life.Belongings!.All.ElementAtOrDefault(at); Lay(on);
    }
}
