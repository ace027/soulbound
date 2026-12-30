using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What a life carries and wears, and the same page at a market stall, where it can also buy, sell and repair. The world waits while it is open. <see cref="LiveCombat"/> decides what can be done; this shows it and asks.</summary>
public partial class BagScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c");
    private enum Lies { Main, Off, Suit, Bag, Goods, Stock }
    /// <summary>One thing on the page: a piece of gear, or some of a material.</summary>
    private sealed record Thing(Lies Where, Gear? Gear, string? Material, int Count = 1);

    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!;
    private HBoxContainer _columns = null!, _actions = null!;
    private Label _name = null!, _what = null!, _facts = null!, _coin = null!, _weight = null!, _answer = null!;
    private Thing? _picked;
    private float _age;
    private bool _shop;
    private Label _title = null!, _intro = null!;
    private Control _card = null!, _middle = null!;

    public event Action? Closed;
    /// <summary>Lay a trap where the player stands.</summary>
    public Func<string, ItemUse>? Lays { get; set; }
    /// <summary>The player wants to see the quests they hold.</summary>
    public event Action? AsksQuests;
    internal Button? Quests { get; private set; }
    /// <summary>Something was laid on the ground.</summary>
    public event Action<Find>? Laid;
    /// <summary>The buttons of the things on the page, in order, by their names.</summary>
    internal List<(string Name, Button On)> Open { get; } = [];
    /// <summary>What can be done with the thing that was pressed, by the ids below.</summary>
    internal Dictionary<string, Button> Actions { get; } = [];
    internal Button Back { get; private set; } = null!;
    /// <summary>Opens the forge's page, for a race that needs no forge.</summary>
    internal Button? Forge { get; private set; }
    /// <summary>Where the rows end: above the buttons, of which a Dwarf has one more.</summary>
    private float Low => Forge is null ? -196 : -234;
    public event Action? ToForge;
    internal string Told => _answer.Text;
    private LifeState Life => _fight.Life;
    private Belongings Own => Life.Belongings!;

    public void Setup(ContentSet content, LiveCombat fight, bool shop, bool outside = false)
    {
        _content = content; _fight = fight; _shop = shop; Layer = 4; var serves = !shop || Merchant.Serves(Life, outside);
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = _title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = shop ? Shop(outside ? "heading.outside" : "heading") : Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var intro = _intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = !serves ? "" : shop ? Shop(Reputation.TierOf(Life, Reputation.RulerHere(Life)) >= Tier.Trusted ? "intro.trusted" : "intro") : string.Join("   ·   ", new[] { Fed(), Prepared() }.Where(t => t is not null)) is { Length: > 0 } now ? now : Say("intro"); Intro = intro.Text; Ui.Pin(_all, intro, 0, 0, new Vector2(28, 64), new Vector2(900, 22));
        _coin = Hud.Text(Hud.Title, 22, Hud.Gold); _weight = Hud.Text(Hud.Strong, 13, Hud.Ink); foreach (var l in new[] { _coin, _weight }) l.HorizontalAlignment = HorizontalAlignment.Right;
        Ui.Pin(_all, _coin, 1, 0, new Vector2(-428, 20), new Vector2(400, 30)); Ui.Pin(_all, _weight, 1, 0, new Vector2(-628, 54), new Vector2(600, 20));
        _columns = Hud.Stack<HBoxContainer>(24); var middle = _middle = Ui.Fill(_all, new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }); middle.OffsetTop = 100; middle.OffsetBottom = -196; middle.OffsetLeft = 28; middle.OffsetRight = -28; middle.AddChild(_columns);
        _name = Hud.Text(Hud.Title, 22, Hud.Ink); _what = Ui.Para("", new Color("dde3f0"), 15); _facts = Hud.Text(Hud.Strong, 13, Hud.Gold); _answer = Hud.Text(Hud.Strong, 13, new Color("ffb36b")); _actions = Hud.Stack<HBoxContainer>(10); _actions.CustomMinimumSize = new Vector2(0, 42);
        var card = _card = Ui.Panel(Hud.Stack<HBoxContainer>(18, _name, _facts), _what, Hud.Stack<HBoxContainer>(18, _actions, _answer)); _facts.SizeFlagsVertical = _answer.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; Ui.Pin(_all, card, 1, 1, new Vector2(-988, -176), new Vector2(960, 150));
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        if (!shop) { Standing = Ui.Button(Say("standing"), false, () => { if (_standing) LeaveStanding(); else LayStanding(); }); Ui.Pin(_all, Standing, 0, 1, new Vector2(28, -118), new Vector2(210, 42)); Quests = Ui.Button(Say("quests"), false, () => AsksQuests?.Invoke()); Ui.Pin(_all, Quests, 0, 1, new Vector2(28, -170), new Vector2(210, 42)); }
        if (!shop && Crafting.Anywhere(Life, Crafting.Forge)) { Forge = Ui.Button(content.Name("skill", Life.Race.LockedSkill.Id), false, () => ToForge?.Invoke()); Ui.Pin(_all, Forge, 0, 1, new Vector2(28, -222), new Vector2(210, 42)); _middle.OffsetBottom = Low; }
        if (serves) Lay(null);
        else { var no = Ui.Centered(Hud.Title, 26, Hud.Gold); no.Text = Shop(outside ? "refused.outside" : "refused"); no.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; _columns.AddChild(no); card.Visible = false; Count(); Refused = no.Text; Back.GrabFocus(); }
        Step(0);
    }

    /// <summary>Why this merchant doesn't trade, if they don't.</summary>
    internal string? Refused { get; private set; }
    /// <summary>The line under the heading.</summary>
    internal string Intro { get; private set; } = "";
    private string Say(string key, params object[] with) => Ui.Word(_content, $"bag.{key}", with);
    /// <summary>What the last meal still does, or when hunger comes.</summary>
    private string? Fed() => Life.Meal is { } m && Life.PlayMinutes < m.UntilMinute ? Say($"meal.{m.What}", Short(m.Share * 100), $"{Math.Ceiling(m.UntilMinute - Life.PlayMinutes):0}") : !Food.GetsHungry(Life) ? null : Food.Hungry(Life) ? Ui.Word(_content, "food.hungry") : Say("hungry_in", $"{Math.Ceiling(Food.HungryIn(Life)):0}");
    /// <summary>What was drunk against the dangers of this land.</summary>
    private string? Prepared() => _fight.PreparedFor is > 0 and var left ? Say("prepared", $"{Math.Ceiling(left):0}") : null;
    private string Shop(string key, params object[] with) => Ui.Word(_content, $"shop.{key}", with);
    private static string Short(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }

    /// <summary>One step back: first from the thing that was pressed, then out of the page.</summary>
    public void Close() { if (_standing) LeaveStanding(); else if (_picked is { } thing) { _picked = null; Lay(thing); } else Closed?.Invoke(); }

    // ---- what lies on the page ----------------------------------------------------------

    private void Count()
    {
        _coin.Text = Say("coin", Own.Coin); var heavy = Outfit.Overloaded(Life); _weight.Text = Say(heavy ? "heavy" : "weight", Short(Outfit.Load(Life)), Short(Outfit.Limit(Life))); _weight.Modulate = heavy ? new Color("ff9d7a") : Colors.White;
    }

    private void Lay(Thing? focus)
    {
        foreach (var old in _columns.GetChildren()) { _columns.RemoveChild(old); old.QueueFree(); }
        Open.Clear(); Count(); Button? there = null; var buttons = new List<(Thing Thing, Button On)>();
        Button On(Thing t, float wide) { var b = Piece(t, wide); buttons.Add((t, b)); Open.Add((Named(t), b)); if (Same(t, focus)) there = b; return b; }
        VBoxContainer Column(float share)
        {
            var rows = Hud.Stack<VBoxContainer>(8); rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(rows);
            var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = share }; scroll.AddChild(room); _columns.AddChild(scroll); return rows;
        }
        static HFlowContainer Flow() { var f = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; f.AddThemeConstantOverride("h_separation", 10); f.AddThemeConstantOverride("v_separation", 8); return f; }
        void Group(VBoxContainer on, string head, IEnumerable<Control> items, string? empty = null)
        {
            on.AddChild(Ui.Header(head, Hud.Gold)); var flow = Flow(); foreach (var i in items) flow.AddChild(i); if (flow.GetChildCount() > 0) on.AddChild(flow); else { flow.Free(); on.AddChild(Ui.Para(empty ?? "", Hud.Dim, 14)); }
        }
        IEnumerable<Thing> Goods() => Own.Goods.Keys.OrderBy(id => _content.Materials.Keys.ToList().IndexOf(id)).Select(id => new Thing(Lies.Goods, null, id, Own.Goods[id]));

        if (_shop)
        {
            var stall = Column(1); Group(stall, Shop("buy"), Merchant.Materials(_content).Select(m => On(new Thing(Lies.Stock, null, m.Id), 280)).Concat(Merchant.Gear(_content).Select(g => On(new Thing(Lies.Stock, g, null), 280))));
        }
        var mine = Column(1);
        if (_shop) Group(mine, Shop("sell"), Worn().Where(t => t.Gear is not null).Concat(Own.Bag.Select(g => new Thing(Lies.Bag, g, null))).Concat(Goods()).Select(t => On(t, 280)), Say("empty"));
        else
        {
            Group(mine, Say("worn"), Worn().Select(t => On(t, 380))); if (!Outfit.CanHold(Life)) mine.AddChild(Ui.Para(Say("cant_hold"), Hud.Gold, 14));
            Group(mine, Say("gear"), Own.Bag.Select(g => On(new Thing(Lies.Bag, g, null), 280)), Say(Own.Goods.Count == 0 ? "empty" : "none")); Group(mine, Say("goods"), Goods().Select(t => On(t, 220)), Say("none"));
        }
        if (_picked is not null) _picked = buttons.Find(b => Same(b.Thing, _picked)).Thing;   // there may be fewer of it now, or none
        Offer(); if (_picked is not null && Actions.Count > 0) return;
        (there ?? Open.Select(o => o.On).FirstOrDefault() ?? Back).GrabFocus();
    }

    private IEnumerable<Thing> Worn() => [new(Lies.Main, Own.Main, null), new(Lies.Off, Own.Off, null), new(Lies.Suit, Own.Suit, null)];
    private static bool Same(Thing a, Thing? b) => b is not null && (a.Gear is not null && b.Gear is not null && a.Where != Lies.Stock && b.Where != Lies.Stock ? ReferenceEquals(a.Gear, b.Gear) : a.Where == b.Where && a.Material == b.Material && (a.Gear?.Kind, a.Gear?.Aspect) == (b.Gear?.Kind, b.Gear?.Aspect));
    private string Named(Thing t) => t.Gear is { } g ? Things.Name(_content, g) : t.Material is { } m ? _content.Name("material", m) : Say(t.Where switch { Lies.Suit => "none", Lies.Main => Outfit.CanHold(Life) ? "bare" : "own", _ => "none" });
    private string Slot(Lies where) => Say(where switch { Lies.Main => "main", Lies.Off => "off", _ => "suit" });
    private int Price(Thing t) => t.Where == Lies.Stock ? t.Gear is { } g ? Merchant.Asks(Life, g) : Merchant.Asks(Life, _content.Materials[t.Material!]) : t.Gear is { } mine ? Merchant.Pays(_content, mine) : Merchant.Pays(_content, _content.Materials[t.Material!]);

    private Button Piece(Thing t, float wide)
    {
        var picked = Same(t, _picked); var worn = t.Where is Lies.Main or Lies.Off or Lies.Suit;
        var name = Hud.Text(Hud.Title, 17, t.Gear is null && t.Material is null ? Hud.Dim : Hud.Ink); name.Text = t.Material is { } m ? Things.Name(_content, m, t.Count) : Named(t); name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var line = t.Where == Lies.Stock ? Shop("price", Price(t)) : t.Gear is { } g ? Things.State(_content, g) : t.Material is { } of ? _content.Name("grade", _content.Materials[of].Grade) : ""; if (worn) line = line == "" ? Slot(t.Where) : $"{Slot(t.Where)}  ·  {line}";
        var sub = Hud.Text(Hud.Strong, 12, t.Gear is { Broken: true } ? new Color("ff9d7a") : t.Where == Lies.Stock && Price(t) <= Own.Coin ? Hud.Gold : Hud.Dim); sub.Text = line; var words = Hud.Stack<VBoxContainer>(0, name, sub); words.Alignment = BoxContainer.AlignmentMode.Center;
        var b = new Button { CustomMinimumSize = new Vector2(wide, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); b.FocusEntered += () => { if (_picked is null) Tell(t); }; b.MouseEntered += () => { if (_picked is null) Tell(t); }; b.Pressed += () => { _picked = t; Lay(t); };
        return b;
    }

    private void Tell(Thing t)
    {
        _name.Text = t.Material is { } m ? Things.Name(_content, m, t.Count) : t.Gear is { } g ? Things.Full(_content, g) : Named(t);
        (_what.Text, _facts.Text) = t.Gear is { } piece ? Things.Tell(Life, piece) : t.Material is { } id ? Things.Tell(_content, id) : ("", ""); _answer.Text = "";
    }

    // ---- what can be done with it ----------------------------------------------------------

    /// <summary>The buttons under the thing that was pressed.</summary>
    private void Offer()
    {
        foreach (var old in _actions.GetChildren()) { _actions.RemoveChild(old); old.QueueFree(); }
        Actions.Clear(); if (_picked is not { } t) return;
        Tell(t); var gear = t.Gear;
        void Add(string id, string words, Func<ItemUse> act) { var b = Ui.Button(words, Actions.Count == 0, () => Done(act())); Actions[id] = b; _actions.AddChild(b); }
        ItemUse Down(Find? find) { if (find is null) return ItemUse.NotNow; Laid?.Invoke(find); return ItemUse.Done; }
        if (_shop)
        {
            if (t.Where == Lies.Stock) Add("buy", Shop("buy_one", Price(t)), () => gear is not null ? _fight.Buy(gear) : _fight.Buy(_content.Materials[t.Material!]));
            else if (t.Material is { } id)
            {
                Add("sell", Shop("sell_one", Price(t)), () => _fight.Sell(id, 1)); if (t.Count > 1) Add("sell_all", Shop("sell_all", Price(t) * t.Count), () => _fight.Sell(id, t.Count));
            }
            else
            {
                if (t.Where == Lies.Bag && !gear!.Starting) Add("sell", Shop("sell_one", Price(t)), () => _fight.Sell(gear));
                if (gear!.Condition < 1) Add("repair", Shop("repair", Merchant.RepairCost(Life, gear)), () => _fight.Repair(gear));
            }
        }
        else if (t.Material is { } id) { if (_content.Materials[id].Use is { Trap: true }) Add("lay", Say("lay"), () => { Closed?.Invoke(); return Lays?.Invoke(id) ?? ItemUse.NotNow; }); else if (_content.Materials[id].Use is { Revives: 0 } use && _content.Materials[id].Kind != "kit") Add("use", Say(use.Meal is null ? "use" : "eat"), () => _fight.Use(id)); Add("drop", Say("drop"), () => Down(_fight.LayDown(id, 1))); if (t.Count > 1) Add("drop_all", Say("drop_all"), () => Down(_fight.LayDown(id, t.Count))); }
        else if (t.Where == Lies.Bag)
        {
            var def = _content.Gear[gear!.Kind]; if (Outfit.CanHold(Life)) Add("wear", Say("wear"), () => _fight.Wear(gear));
            if (Outfit.CanHold(Life) && def is { Slot: "weapon", Hands: 1 } && Own.Main is { } main && _content.Gear[main.Kind].Hands == 1) Add("second", Say("second"), () => _fight.Wear(gear, second: true));
            Kit(gear); if (!gear.Starting && Crafting.Salvage(Life, gear) is > 0 and var back) Add("salvage", Say("salvage", back, _content.Name("material", gear.Material)), () => _fight.Salvage(gear));
            Add("drop", Say("drop"), () => Down(_fight.LayDown(gear)));
        }
        else if (gear is not null) { Add("off", Say("off_now"), () => _fight.TakeOff(gear)); Kit(gear); }
        void Kit(Gear g) { if (g.Condition < 1 && Crafting.Kit(_content, g) is { } kit && Own.Goods.ContainsKey(kit.Id)) Add("kit", Say("kit", _content.Name("material", kit.Id)), () => { var came = _fight.RepairWithKit(g); if (came == ItemUse.Done) Closed?.Invoke(); return came; }); }
        if (Actions.Count > 0) Actions.Values.First().GrabFocus(); else if (_shop && t.Gear is not null) _answer.Text = Shop("whole");
    }

    /// <summary>Show what came of it. A refusal is said in words, beside the button.</summary>
    private void Done(ItemUse use)
    {
        if (!IsInsideTree() || IsQueuedForDeletion()) return; var t = _picked!; if (use == ItemUse.Done) { Lay(t); return; }
        _answer.Text = use switch
        {
            ItemUse.TooPoor => Shop("poor", (t.Where == Lies.Stock ? Price(t) : Merchant.RepairCost(Life, t.Gear!)) - Own.Coin), ItemUse.TooHeavy => Shop("too_heavy"), ItemUse.NoNeed => Shop("whole"), ItemUse.CantHold => Say("cant_hold"), _ when Actions.ContainsKey("use") => Main.Refusal(_content, _fight, t.Material!, use), _ => Say("not_now"),
        };
    }
}
