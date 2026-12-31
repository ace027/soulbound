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
    /// <summary>Does what the player wants done with a thing, and says what came of it. In a shared world the answer comes later, through <see cref="Answered"/>, and until then it says nothing.</summary>
    public Func<Chore, ItemUse?> Does { get; set; } = _ => ItemUse.NotNow;
    /// <summary>Eats, drinks or uses one of these.</summary>
    /// <summary>The numbers on the card, for the tests.</summary>
    internal string Numbers => _facts.Text;
    /// <summary>The card of a thing was opened.</summary>
    public Action<Chore>? Looks { get; set; }
    public Func<string, ItemUse> Uses { get; set; } = _ => ItemUse.NotNow;
    /// <summary>Puts something on the belt to be thrown, or takes it off.</summary>
    public Func<string, ItemUse> Throws { get; set; } = _ => ItemUse.NotNow;
    /// <summary>Lay a trap where the player stands.</summary>
    public Func<string, ItemUse>? Lays { get; set; }
    /// <summary>Choose a place for a camp or a claim stone. Null where nothing can be built.</summary>
    public Func<string, ItemUse>? Builds { get; set; }
    /// <summary>The player wants to see the quests they hold.</summary>
    public event Action? AsksQuests;
    internal Button? Quests { get; private set; }
    /// <summary>The buttons of the things on the page, in order, by their names.</summary>
    internal List<(string Name, Button On)> Open { get; } = [];
    /// <summary>What the stall writes under each of its things.</summary>
    internal List<string> Prices { get; } = [];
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

    /// <summary>For an upright picture: everything below each other, and the weight where it can be read.</summary>
    internal void MakeUpright()
    {
        Upright = true; _weight.AnchorLeft = 0; _weight.OffsetLeft = 28; _weight.OffsetRight = -28; _weight.OffsetTop = 112; _weight.OffsetBottom = 180; _weight.HorizontalAlignment = HorizontalAlignment.Left; _weight.AutowrapMode = TextServer.AutowrapMode.WordSmart; _weight.AddThemeFontSizeOverride("font_size", 22);
        _middle.OffsetTop = 190; _middle.OffsetBottom = -400; _card.AnchorLeft = 0; _card.OffsetLeft = 28; _card.OffsetRight = -28; _card.OffsetTop = -390; _card.OffsetBottom = -190; _facts.AutowrapMode = TextServer.AutowrapMode.WordSmart; _facts.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
    }
    internal bool Upright { get; private set; }

    /// <summary>Why this merchant doesn't trade, if they don't.</summary>
    internal string? Refused { get; private set; }
    /// <summary>The line under the heading.</summary>
    internal string Intro { get; private set; } = "";
    internal string What => _what.Text;
    private string Say(string key, params object[] with) => Ui.Word(_content, $"bag.{key}", with);
    /// <summary>What the last meal still does, or when hunger comes.</summary>
    private string? Fed() => Life.Meal is { } m && Life.PlayMinutes < m.UntilMinute ? Say($"meal.{m.What}", Short(m.Share * 100), $"{Math.Ceiling(m.UntilMinute - Life.PlayMinutes):0}") + (Life.Powers.Lent is { } lent ? Say("meal.lent", _content.Name("skill", lent.Skill)) : "") : !Food.GetsHungry(Life) ? null : Food.Hungry(Life) ? Ui.Word(_content, "food.hungry") : Say("hungry_in", $"{Math.Ceiling(Food.HungryIn(Life)):0}");
    /// <summary>What was drunk against the dangers of this land.</summary>
    private string? Prepared() => _fight.PreparedFor is > 0 and var left ? Say("prepared", $"{Math.Ceiling(left):0}") : null;
    private string Shop(string key, params object[] with) => Ui.Word(_content, $"shop.{key}", with);
    internal static string Short(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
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
        Open.Clear(); Prices.Clear(); Count(); Button? there = null; var buttons = new List<(Thing Thing, Button On)>();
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
    private string Named(Thing t) => t.Gear is { } g ? _fight.Gifts.Known(g).Name ?? Things.Name(_content, g) : t.Material is { } m ? _content.Name("material", m) : Say(t.Where switch { Lies.Suit => "none", Lies.Main => Outfit.CanHold(Life) ? "bare" : "own", _ => "none" });
    private string Slot(Lies where) => Say(where switch { Lies.Main => "main", Lies.Off => "off", _ => "suit" });
    /// <summary>What a thing on the stall costs somebody who doesn't haggle.</summary>
    private int Full(Thing t) => t.Gear is { } g ? Merchant.Asks(Life, g, haggled: false) : Merchant.Asks(Life, _content.Materials[t.Material!], haggled: false);
    private int Price(Thing t) => t.Where == Lies.Stock ? t.Gear is { } g ? Merchant.Asks(Life, g) : Merchant.Asks(Life, _content.Materials[t.Material!]) : t.Gear is { } mine ? Merchant.Pays(_content, mine) : Merchant.Pays(_content, _content.Materials[t.Material!]);

    private Button Piece(Thing t, float wide)
    {
        var picked = Same(t, _picked); var worn = t.Where is Lies.Main or Lies.Off or Lies.Suit;
        var name = Hud.Text(Hud.Title, 17, t.Gear is null && t.Material is null ? Hud.Dim : Hud.Ink); name.Text = t.Material is { } m ? Things.Name(_content, m, t.Count) : Named(t); name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        var line = t.Where == Lies.Stock ? (Full(t) is var full && full > Price(t) ? Shop("price.less", Price(t), full) : Shop("price", Price(t))) : t.Gear is { } g ? Things.State(_content, g) : t.Material is { } of ? _content.Name("grade", _content.Materials[of].Grade) : ""; if (t.Where == Lies.Stock) Prices.Add(line); if (worn) line = line == "" ? Slot(t.Where) : $"{Slot(t.Where)}  ·  {line}";
        var sub = Hud.Text(Hud.Strong, 12, t.Gear is { Broken: true } ? new Color("ff9d7a") : t.Where == Lies.Stock && Price(t) <= Own.Coin ? Hud.Gold : Hud.Dim); sub.Text = line; var words = Hud.Stack<VBoxContainer>(0, name, sub); words.Alignment = BoxContainer.AlignmentMode.Center;
        var b = new Button { CustomMinimumSize = new Vector2(wide, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); b.FocusEntered += () => { if (_picked is null) Tell(t); }; b.MouseEntered += () => { if (_picked is null) Tell(t); }; b.Pressed += () => { _picked = t; if ((t.Material ?? (t.Gear is { } its ? Chore.Like(its) : null)) is { } id) Looks?.Invoke(Chore.Look(id, t.Where == Lies.Stock)); Lay(t); };
        return b;
    }

    private void Tell(Thing t)
    {
        _name.Text = t.Material is { } m ? Things.Name(_content, m, t.Count) : t.Gear is { } g ? Things.Full(_content, g) : Named(t);
        (_what.Text, _facts.Text) = t.Gear is { } piece ? Things.Tell(Life, piece) : t.Material is { } id ? Things.Tell(_content, id) : ("", ""); if (t.Material is { } trap && t.Where != Lies.Stock && _fight.BoltFor(trap) is { } bolt) _what.Text += " " + Say("trap_bolt", _content.Name("skill", bolt)); if (t.Material is { } dish && t.Where == Lies.Goods && _fight.IsDish(dish) && _fight.Powers.LendsToTheCook) _what.Text += " " + (_fight.Lending is { } lends ? Say("lends.now", _content.Name("skill", lends)) : Say("lends.none")); if (_fight.Gifts.Appraises && Things.Worth(_content, t.Gear, t.Material) is { } worth) _facts.Text = _facts.Text == "" ? worth : $"{_facts.Text}   ·   {worth}"; _answer.Text = "";
        if (t.Material is { } own && t.Where == Lies.Goods)
        {
            if (_fight.Vows.Kept.Any(o => _content.Oaths.ById[o.Id].BrokenBy == OathAct.AteOther) && (_content.Materials[own].Kind is "meat" or "fish" || _fight.IsDish(own))) _what.Text += " " + Say("hunted", _fight.HasHunted(own));
            if (_fight.HasVita(own) is > 0 and var vita) _what.Text += " " + Say("vita", vita, $"{(_fight.Gifts.Vita - 1) * 100:0}");
        }
        if (t.Gear is { } its && _fight.Gifts.Known(its) is { Level: > 0 } known) { if (known.Name is { } called) _name.Text = called; _what.Text = Say("grown", Things.Full(_content, its), known.Level) + " " + _what.Text; }
        if (_fight.Gifts.SeesMaker && t.Gear is { } made) _what.Text += " " + Ui.Word(_content, $"thing.by.{made.By.ToString().ToLowerInvariant()}");
    }

    // ---- what can be done with it ----------------------------------------------------------

    /// <summary>The buttons under the thing that was pressed.</summary>
    private void Offer()
    {
        foreach (var old in _actions.GetChildren()) { _actions.RemoveChild(old); old.QueueFree(); }
        Actions.Clear(); if (_picked is not { } t) return;
        Tell(t); var gear = t.Gear;
        void Add(string id, string words, Func<ItemUse?> act) { var b = Ui.Button(words, Actions.Count == 0, () => { if (!_waits) Done(act()); }); Actions[id] = b; _actions.AddChild(b); }
        ItemUse? With(ChoreKind what) => Does(Chore.With(what, Life, gear!));
        if (_shop)
        {
            if (t.Where == Lies.Stock) Add("buy", Shop("buy_one", Price(t)), () => Does(gear is not null ? Chore.Buy(gear) : new(ChoreKind.Buy, t.Material!)));
            else if (t.Material is { } id)
            {
                Add("sell", Shop("sell_one", Price(t)), () => Does(new(ChoreKind.Sell, id))); if (t.Count > 1) Add("sell_all", Shop("sell_all", Price(t) * t.Count), () => Does(new(ChoreKind.Sell, id, t.Count)));
            }
            else
            {
                if (t.Where == Lies.Bag && !gear!.Starting) Add("sell", Shop("sell_one", Price(t)), () => With(ChoreKind.Sell));
                if (gear!.Condition < 1) Add("repair", Shop("repair", Merchant.RepairCost(Life, gear)), () => With(ChoreKind.Mend));
            }
        }
        else if (t.Material is { } id) { if (_content.Materials[id].Use is { Trap: true }) Add("lay", Say("lay"), () => { Closed?.Invoke(); return Lays?.Invoke(id) ?? ItemUse.NotNow; }); else if (_fight.UseOf(id) is { Revives: 0 } use && _content.Materials[id].Kind != "kit") Add("use", Say(use.Meal is null ? "use" : "eat"), () => Uses(id)); if (_fight.ToThrow == id || _fight.CanBeThrown(id)) Add("throw", Say(_fight.ToThrow == id ? "throw_not" : "throw"), () => Throws(id)); if (Builds is { } builds && (id == "claim_stone" || _content.Settlements.Camp.Takes.ContainsKey(id))) Add(id == "claim_stone" ? "claim" : "camp", Say(id == "claim_stone" ? "claim" : "camp"), () => { Closed?.Invoke(); return builds(id); }); if (_fight.IsDish(id) && _fight.Shared is null && _fight.Lendable is { Count: > 1 } lendable && _fight.Lending is { } picked) Add("lends", Say("lends"), () => { _fight.PickToLend(lendable[(lendable.ToList().IndexOf(picked) + 1) % lendable.Count]); return ItemUse.Done; }); Add("drop", Say("drop"), () => Does(new(ChoreKind.Drop, id))); if (t.Count > 1) Add("drop_all", Say("drop_all"), () => Does(new(ChoreKind.Drop, id, t.Count))); }
        else if (t.Where == Lies.Bag)
        {
            var def = _content.Gear[gear!.Kind]; if (Outfit.CanHold(Life)) Add("wear", Say("wear"), () => With(ChoreKind.Wear));
            if (Outfit.CanHold(Life) && def is { Slot: "weapon", Hands: 1 } && Own.Main is { } main && _content.Gear[main.Kind].Hands == 1) Add("second", Say("second"), () => With(ChoreKind.Second));
            Kit(gear); Fill(gear); if (!gear.Starting && Crafting.Salvage(Life, gear) is > 0 and var back) Add("salvage", Say("salvage", back, _content.Name("material", gear.Material)), () => With(ChoreKind.Salvage));
            Add("drop", Say("drop"), () => With(ChoreKind.Drop));
        }
        else if (gear is not null) { Add("off", Say("off_now"), () => With(ChoreKind.TakeOff)); Kit(gear); Fill(gear); }
        if (!_shop && gear is not null && _fight.Gifts.Known(gear).Level > 0) { var b = Ui.Button(Say("name_it"), Actions.Count == 0, () => { if (!_waits) AsksName(gear); }); Actions["name"] = b; _actions.AddChild(b); }
        void Kit(Gear g) { if (g.Condition < 1 && Crafting.Kit(_content, g) is { } kit && Own.Goods.ContainsKey(kit.Id)) Add("kit", Say("kit", _content.Name("material", kit.Id)), () => { var came = With(ChoreKind.Kit); if (came == ItemUse.Done) Closed?.Invoke(); return came; }); }
        void Fill(Gear g) { if (g.In?.Weave is { } w && w.Charges < w.Most) Add("fill", Say("fill", _content.WeaveOf(w.Skill)!.Cost), () => With(ChoreKind.Fill)); }
        if (Actions.Count > 0) Actions.Values.First().GrabFocus(); else if (_shop && t.Gear is not null) _answer.Text = Shop("whole");
    }

    /// <summary>Where the player writes the name of a piece that has grown.</summary>
    internal LineEdit? Naming { get; private set; }
    private void AsksName(Gear g)
    {
        foreach (var old in _actions.GetChildren()) { _actions.RemoveChild(old); old.QueueFree(); } Actions.Clear();
        Naming = new LineEdit { MaxLength = (int)_content.Birthrights["living_workshop"].Values["letters"], Text = _fight.Gifts.Known(g).Name ?? "", PlaceholderText = Things.Name(_content, g), CustomMinimumSize = new Vector2(300, 40) }; Naming.AddThemeFontOverride("font", Hud.Body);
        Naming.TextSubmitted += text => { if (_waits) return; if (GiftPowers.Clean(text) == "") { Offer(); return; } Done(Does(Chore.Call(Life, g, text))); }; _actions.AddChild(Naming); Naming.GrabFocus();
        Actions["ok"] = Ui.Button(Say("name_ok"), true, () => Naming.EmitSignal(LineEdit.SignalName.TextSubmitted, Naming.Text)); _actions.AddChild(Actions["ok"]);
    }

    /// <summary>The server hasn't answered yet, so nothing else is asked of it.</summary>
    private bool _waits;
    /// <summary>The server's answer to the last wish. What was done shows with the life that comes after it, see <see cref="Take"/>.</summary>
    public void Answered(ItemUse use) { if (use == ItemUse.Done || !_waits) return; _waits = false; if (_picked is not null) Done(use); }

    /// <summary>The life the page is about has been told anew. What was pressed stays pressed, if it is still there.</summary>
    public void Take(LiveCombat fight)
    {
        var on = Open.FindIndex(o => o.On.HasFocus()); var pressed = Actions.FirstOrDefault(a => a.Value.HasFocus()).Key; var was = _fight; _fight = fight; _waits = false; if (_standing || !_card.Visible) { Count(); return; }
        if (_picked is { Gear: { } had, Where: not Lies.Stock } t)
        {
            var now = Own.All.ToList(); var at = was.Life.Belongings!.All.ToList().IndexOf(had); var same = now.ElementAtOrDefault(at) is { } there && Chore.Like(there) == Chore.Like(had) ? there : now.Find(g => Chore.Like(g) == Chore.Like(had) && !was.Life.Belongings.All.Any(o => ReferenceEquals(o, g)));
            _picked = same is null ? null : t with { Gear = same };
        }
        var said = _answer.Text; Lay(_picked); if (_picked is not null) { _answer.Text = said; if (pressed is not null && Actions.TryGetValue(pressed, out var button)) button.GrabFocus(); } else if (on >= 0 && Open.Count > 0) Open[Math.Min(on, Open.Count - 1)].On.GrabFocus();
    }

    /// <summary>Show what came of it. A refusal is said in words, beside the button.</summary>
    private void Done(ItemUse? came)
    {
        if (!IsInsideTree() || IsQueuedForDeletion()) return; if (came is not { } use) { _waits = true; return; } var t = _picked!; if (use == ItemUse.Done) { Lay(t); return; }
        _answer.Text = use switch
        {
            ItemUse.TooPoor when !_shop => Say("no_motes"),
            ItemUse.TooPoor => Shop("poor", (t.Where == Lies.Stock ? Price(t) : Merchant.RepairCost(Life, t.Gear!)) - Own.Coin), ItemUse.TooHeavy => Shop("too_heavy"), ItemUse.NoNeed => Shop("whole"), ItemUse.CantHold => Say("cant_hold"), _ when Actions.ContainsKey("use") => Main.Refusal(_content, _fight, t.Material!, use), _ => Say("not_now"),
        };
    }
}
