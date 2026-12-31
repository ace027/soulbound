using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What can be made at a station: the choices on the left, and on the right what goes into one, how it can turn out and what that gives. The world goes on behind it. <see cref="LiveCombat"/> does the work.</summary>
public partial class CraftScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private string _station = "";
    private Control _all = null!, _left = null!, _card = null!;
    private VBoxContainer _list = null!, _parts = null!, _ways = null!;
    private HBoxContainer _actions = null!;
    private Label _name = null!, _time = null!, _answer = null!, _rank = null!, _doing = null!;
    private ProgressBar _bar = null!;
    private Recipe? _picked;
    private (int, string?, int) _drawn;
    private float _age;

    public event Action? Closed;
    /// <summary>Work has begun, by its recipe and how many; or the player has stopped it.</summary>
    public event Action<string, int>? Began;
    public event Action? Left;
    /// <summary>What can be made here, in order, by recipe.</summary>
    internal List<(Recipe What, Button On)> Open { get; } = [];
    /// <summary>What can be done with the one that was pressed: "one", "all" and "stop".</summary>
    internal Dictionary<string, Button> Actions { get; } = [];
    internal Button Back { get; private set; } = null!;
    /// <summary>Opens the page for setting a spell into an item, where this station works on something of the player's.</summary>
    internal Button? Enchant { get; private set; }
    internal Button? Carve { get; private set; }
    public event Action? ToEnchant, ToCarve;
    internal string Told => _answer.Text;
    internal string Intro { get; private set; } = "";
    internal string Ways => string.Join(" | ", _ways.GetChildren().OfType<Label>().Select(l => l.Text));
    internal string Parts => string.Join(" | ", _parts.GetChildren().OfType<Label>().Select(l => l.Text));
    internal string Rank => _rank.Text;
    private LifeState Life => _fight.Life;
    private Belongings Own => Life.Belongings!;
    private string Say(string key, params object[] with) => Ui.Word(_content, $"craft.{key}", with);

    public void Setup(ContentSet content, LiveCombat fight, string station, bool anywhere = false)
    {
        _content = content; _fight = fight; _station = station; Layer = 4;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.86f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = content.Text("station", station, "name"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(500, 44));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = Intro = anywhere ? Say("anywhere") : content.Text("station", station, "now"); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 64), new Vector2(900, 22));
        _rank = Hud.Text(Hud.Strong, 13, Hud.Gold); _rank.HorizontalAlignment = HorizontalAlignment.Right; Ui.Pin(_all, _rank, 1, 0, new Vector2(-628, 26), new Vector2(600, 50));
        _list = Hud.Stack<VBoxContainer>(8); _list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(_list);
        var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(room); _left = scroll; Ui.Fill(_all, scroll); scroll.OffsetLeft = 23; scroll.OffsetTop = 100; scroll.OffsetBottom = -84; scroll.AnchorRight = 0.5f; scroll.OffsetRight = -10;
        _name = Hud.Text(Hud.Title, 24, Hud.Ink); _time = Hud.Text(Hud.Strong, 13, Hud.Dim); _parts = Hud.Stack<VBoxContainer>(3); _ways = Hud.Stack<VBoxContainer>(6); _actions = Hud.Stack<HBoxContainer>(10); _actions.CustomMinimumSize = new Vector2(0, 42); _answer = Ui.Para("", new Color("ffb36b"), 14);
        _doing = Hud.Text(Hud.Strong, 13, Hud.Gold); _bar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 9), MaxValue = 1, Step = 0.001, MouseFilter = Control.MouseFilterEnum.Ignore }; _bar.AddThemeStyleboxOverride("background", Ui.Box(new Color("1a2136"), Edge, 4, 0, 0)); _bar.AddThemeStyleboxOverride("fill", Ui.Box(Hud.Gold, Hud.Gold, 4, 0, 0));
        var card = Ui.Panel(_name, _time, _parts, _ways, _doing, _bar, _actions, _answer); _card = card; Ui.Pin(_all, card, 0.5f, 0, new Vector2(10, 104), new Vector2(0, 300)); card.AnchorRight = 1; card.OffsetRight = -28;
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        if (EnchantScreen.Items(content, fight, station).Count > 0 && _fight.Life.Skills.Keys.Any(id => content.WeaveOf(id) is not null)) { Enchant = Ui.Button(Ui.Word(content, "enchant.open"), false, () => ToEnchant?.Invoke()); Ui.Pin(_all, Enchant, 0, 1, new Vector2(252, -66), new Vector2(260, 42)); }
        if (CarveScreen.Items(fight, station).Count > 0 || CarveScreen.Pieces(content, fight, station).Count > 0) { Carve = Ui.Button(Ui.Word(content, "carve.open"), false, () => ToCarve?.Invoke()); Ui.Pin(_all, Carve, 0, 1, new Vector2(Enchant is null ? 252 : 526, -66), new Vector2(200, 42)); }
        _picked = _fight.Work; Lay(); Step(0);
    }

    /// <summary>For an upright film, as wide as a phone: the choices on top, and the one that is picked below them.</summary>
    internal void MakeUpright()
    {
        Upright = true; _left.AnchorRight = 1; _left.OffsetRight = -20; _left.AnchorBottom = 0; _left.OffsetTop = 170; _left.OffsetBottom = 530; _card.AnchorLeft = 0; _card.OffsetLeft = 28; _card.OffsetTop = 560; _card.OffsetBottom = 860;
        _rank.OffsetTop = 112; _rank.OffsetBottom = 160; foreach (var line in _all.GetChildren().OfType<Label>()) if (line.Text == Intro) { line.AutowrapMode = TextServer.AutowrapMode.WordSmart; line.AnchorRight = 1; line.OffsetRight = -28; }
    }
    internal bool Upright { get; private set; }

    /// <summary>For a film: closer to the last way it can turn out, up to twice as large.</summary>
    internal void Nearer(float share)
    {
        if (_ways.GetChildren().OfType<Label>().LastOrDefault(l => l.Modulate == Colors.White && l.Text.Contains('%')) is not { } line) return;
        if (_all.Size.X < _all.Size.Y) _card.OffsetRight = _all.Size.X / 1.7f - _all.Size.X;   // its lines still fit once they are larger
        _all.Scale = Vector2.One; _all.Position = Vector2.Zero; var at = _all.GetGlobalTransform().AffineInverse() * line.GetGlobalRect().GetCenter(); var to = _all.Size / 2; if (_all.Size.X < _all.Size.Y) { at.X = (_all.GetGlobalTransform().AffineInverse() * line.GlobalPosition).X; to.X = 22; }
        _all.PivotOffset = at; _all.Scale = Vector2.One * Mathf.Lerp(1, 1.7f, share); _all.Position = (to - at) * share;
    }

    /// <summary>One step back: first from the thing that was pressed, then out of the page. The work goes on.</summary>
    public void Close() { if (_picked is { } was && _fight.Work is null) { _picked = null; Lay(was); } else if (_with is { } with) { _with = null; Lay(with); } else Closed?.Invoke(); }

    /// <summary>The life the page is about has been told anew.</summary>
    public void Take(LiveCombat fight) => _fight = fight;
    public void Tell(string words) { _answer.Text = words; }
    public void Stopped(WorkUse why) { if (why is not WorkUse.Ready) _answer.Text = _answer.Text == "" ? Why(why) : $"{_answer.Text} {Why(why)}"; }
    private string Why(WorkUse why) => Say(why switch { WorkUse.TooHard => "too_hard", WorkUse.Lacking => "lacking", WorkUse.Unknown => "unknown", WorkUse.NoRoom => "no_room", _ => "not_now" });

    public void Step(float dt)
    {
        _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1));
        // What is carried changes while the work goes on.
        var now = (Own.Goods.Values.Sum() * 1000 + Own.Bag.Count, _fight.Work?.Id, _fight.WorkLeft); if (now != _drawn) Lay(_picked);
        var work = _fight.Work; var r = work ?? _picked; var share = r is null ? 0 : _fight.WorkShare(r); _bar.Visible = _doing.Visible = work is not null || share > 0; _bar.Value = share;
        if (_bar.Visible) _doing.Text = work is null ? Say("begun", $"{share * 100:0}") : Say(_fight.WorkLeft > 1 ? "doing_more" : "doing", Named(work), FallenScreen.Clock((1 - share) * work.Minutes * 60), _fight.WorkLeft - 1);
    }

    // ---- the choices ------------------------------------------------------------------

    /// <summary>What a piece of work makes, in words. What is swapped for a better material is told apart.</summary>
    private string Named(Recipe r)
    {
        if (Golems.Makes(r)) return Say(r.Makes, _content.Name("material", r.Takes[0].Id)); var name = r.Gear is { } g ? Things.Name(_content, g) : Things.Name(_content, r.Makes, r.Count);
        return r.Daring ? Say("daring", name, _content.Name("material", r.Takes.Last(t => _content.Materials[t.Id].Kind != "crystal").Id)) : r.Gear is null && r.Takes.Count == 1 && r.Id.Contains(':') ? Say("from", name, _content.Name("material", r.Takes[0].Id)) : name;
    }
    private bool New(Recipe r) => r.Station == Crafting.CookingFire && !Life.HasMet(Crafting.Dishes, Crafting.DishKind(r.Takes[0].Id, r.Takes[1].Id));

    /// <summary>The potion that a second one is being picked for. Then the list shows what it can be brewed with.</summary>
    private Recipe? _with;
    private bool Mixes(Recipe r) => r.Mixes is null && _content.Recipes.Values.Any(m => m.Mixes is { } two && (two.One == r || two.Other == r) && Crafting.Knows(Life, m));

    /// <summary>What this life knows how to make here. Dishes and daring work are many, so only those it has the materials for are shown.</summary>
    private List<Recipe> Choices() => [.. _content.Recipes.Values.Where(r => r.Station == _station && (_with is { } w ? r.Mixes is { } two && (two.One == w || two.Other == w) : r.Mixes is null || Life.Begun.ContainsKey(r.Id) || _fight.Work?.Id == r.Id) && Crafting.Knows(Life, r) && (!r.Daring && r.Station != Crafting.CookingFire || _fight.HasMaterials(r) || Life.Begun.ContainsKey(r.Id))).OrderBy(r => _fight.CanMake(r) is WorkUse.Ready ? 0 : 1).ThenBy(r => New(r) ? 0 : 1)];

    private void Lay(Recipe? focus = null)
    {
        _drawn = (Own.Goods.Values.Sum() * 1000 + Own.Bag.Count, _fight.Work?.Id, _fight.WorkLeft); var held = GetViewport().GuiGetFocusOwner(); var on = Open.Find(o => o.On == held).What; var act = Actions.FirstOrDefault(a => a.Value == held).Key; focus ??= on;
        foreach (var old in _list.GetChildren()) { _list.RemoveChild(old); old.QueueFree(); } Open.Clear();
        foreach (var group in Choices().GroupBy(r => r.Craft ?? "").OrderBy(g => g.Key == "" ? 1 : 0))
        {
            _list.AddChild(Ui.Header(group.Key == "" ? Say("simple") : _content.Name("skill", group.Key).ToUpperInvariant(), Hud.Gold)); var flow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; flow.AddThemeConstantOverride("h_separation", 10); flow.AddThemeConstantOverride("v_separation", 8); _list.AddChild(flow);
            foreach (var r in group) { var b = Piece(r); Open.Add((r, b)); flow.AddChild(b); }
        }
        if (Open.Count == 0) _list.AddChild(Ui.Para(Say(_station == Crafting.CookingFire ? "no_food" : "nothing"), Hud.Dim, 15));
        var unknown = _content.Recipes.Values.Where(r => r.Station == _station && !r.Waits && !r.Daring && r.Learn is not null && !Crafting.Knows(Life, r)).Select(r => r.Learn).Distinct().Count(); if (unknown > 0) _list.AddChild(Ui.Para(Say("more", unknown), Hud.Dim, 14));
        foreach (var group in _content.Recipes.Values.Where(r => r.Station == _station && r.OnlyWithSkill && Crafting.Skill(Life, r) is null).GroupBy(r => r.Craft!)) _list.AddChild(Ui.Para(Say("needs", _content.Name("skill", group.Key), string.Join(", ", group.Select(r => _content.Name("material", r.Makes)))), Hud.Dim, 14));
        var points = Crafting.RankPoints(Life); _rank.Text = string.Join("\n", _content.Recipes.Values.Where(r => r.Station == _station && r.Craft is not null && (!Golems.Makes(r) || Crafting.Skill(Life, r) is not null)).Select(r => r.Craft!).Distinct().Select(Practice).Append(Say("rank", Crafting.Rank(Life), points)));
        if (_picked is { } was && Open.All(o => o.What.Id != was.Id)) _picked = _fight.Work;
        Show(_picked ?? focus ?? Open.FirstOrDefault().What); Offer(act);
        if (_picked is not null && Actions.Count > 0) return;
        (Open.Find(o => o.What.Id == focus?.Id).On ?? Open.FirstOrDefault().On ?? Back).GrabFocus();
    }

    /// <summary>How far along a craft skill is.</summary>
    private string Practice(string craft)
    {
        if (Life.Growth.UsedUp.TryGetValue(craft, out var used) && !Life.Skills.ContainsKey(Crafting.SkillIn(Life, craft) ?? "")) return Say("skill", _content.Name("skill", craft), used.Mastery);
        if (Crafting.SkillIn(Life, craft) is { } own) return Say("skill", _content.Name("skill", own), Life.Skills[own].Level);
        var (have, need) = _fight.Toward(_content.Skills[craft]); return Say("toward", _content.Name("skill", craft), $"{Math.Floor(have):0}", $"{need:0}");
    }

    private Button Piece(Recipe r)
    {
        var picked = _picked?.Id == r.Id; var can = _fight.CanMake(r); var name = Hud.Text(Hud.Title, 17, can is WorkUse.Ready ? Hud.Ink : Hud.Dim); name.Text = Named(r); name.AutowrapMode = TextServer.AutowrapMode.WordSmart; name.CustomMinimumSize = new Vector2(230, 0);
        var sub = Hud.Text(Hud.Strong, 12, can is WorkUse.Ready ? Hud.Gold : Hud.Dim); sub.Text = _fight.Work?.Id == r.Id ? Say("working") : Life.Begun.ContainsKey(r.Id) ? Say("left_off") : can is WorkUse.Ready ? Say(New(r) ? "ready_new" : "ready", Most(r)) : Say(can is WorkUse.TooHard ? "short.too_hard" : can is WorkUse.NoRoom ? "short.no_room" : "short.lacking");
        var words = Hud.Stack<VBoxContainer>(0, name, sub); words.Alignment = BoxContainer.AlignmentMode.Center; var b = new Button { CustomMinimumSize = new Vector2(258, 52), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); Ui.Grow(b, words, 12); b.FocusEntered += () => { if (_picked is null) Show(r); }; b.MouseEntered += () => { if (_picked is null) Show(r); }; b.Pressed += () => { _picked = r; _answer.Text = ""; Lay(r); };
        return b;
    }

    /// <summary>How many the materials are enough for.</summary>
    private int Most(Recipe r) => r.Takes.Min(t => Own.Goods.GetValueOrDefault(t.Id) / t.Count) + (Life.Begun.ContainsKey(r.Id) ? 1 : 0);

    // ---- one of them ------------------------------------------------------------------------

    private void Show(Recipe? r)
    {
        foreach (var on in new Container[] { _parts, _ways }) foreach (var old in on.GetChildren()) { on.RemoveChild(old); old.QueueFree(); }
        _name.Text = r is null ? Say("nothing_picked") : Named(r); _time.Text = r is null ? "" : Say("time", FallenScreen.Clock(r.Minutes * 60).TrimStart('0')); if (r is null) return;
        foreach (var (id, count) in r.Takes) { var have = Own.Goods.GetValueOrDefault(id); var line = Hud.Text(Hud.Strong, 14, have >= count ? Hud.Ink : new Color("ff9d7a")); line.Text = Say(have >= count ? "part" : "part_lacks", _content.Name("material", id), count, have); _parts.AddChild(line); }
        if (_fight.OathAgainstDish(r) is { } oath) _ways.AddChild(Ui.Para(Say("oath", OathWords.Name(_content, oath)), new Color("ffb36b"), 14));
        if (_fight.CarriesVita(r)) _ways.AddChild(Ui.Para(Say("vita"), Hud.Gold, 14));
        if (_fight.CanMake(r) is WorkUse.TooHard) { _ways.AddChild(Ui.Para(Why(WorkUse.TooHard), new Color("ffb36b"), 14)); return; }
        var ways = _fight.Chances(r).ToList(); if (ways.Exists(w => w.Quality is null)) _ways.AddChild(Ui.Para(Say("risky"), new Color("ffb36b"), 14));
        foreach (var (quality, chance) in ways) _ways.AddChild(Ui.Para(Say("way", $"{chance * 100:0}", quality is null ? Say("ruin") : Gives(r, quality)), quality is null ? Hud.Dim : Hud.Ink, 14));
        if (_fight.OneLower(r) is { } low && !_fight.Gifts.Chances(r).SequenceEqual(ways)) _ways.AddChild(Ui.Para(Say("workshop", $"{low * 100:0}", $"{_content.Config.Spec.Crafting.Safe.OneLower * 100:0}"), Hud.Gold, 14));
        if (r.Craft is { } craft && Crafting.Skill(Life, r) is null) _ways.AddChild(Ui.Para(Say(r.Station == Crafting.CookingFire ? "no_skill_dish" : "no_skill", _content.Name("skill", craft)), Hud.Dim, 14));
    }

    /// <summary>What one way it can turn out gives, with its numbers.</summary>
    private string Gives(Recipe r, string quality)
    {
        if (Golems.Makes(r)) { var made = new Golem { Material = r.Takes[0].Id, Quality = quality, Mount = r.Makes == "golem_mount" }; var of = _content.Materials[made.Material].Kind; return Say("golem_gives", _content.Name("quality", quality), $"{_fight.Pack.Golems.MaxHp(made):0}", Say($"golem.{of}", $"{_content.Golems.Bodies[of].Armor:0}")); }
        if (r.Gear is { } like) { var g = new Gear { Kind = like.Kind, Material = like.Material, Aspect = like.Aspect, Quality = quality }; return Say("gives", Things.Full(_content, g), Things.Tell(Life, g).Facts); }
        var id = Crafting.Variant(_content.Materials[r.Makes], quality); return Say("gives", Things.Name(_content, id, r.Count), Things.Tell(_content, id).What);
    }

    private void Offer(string? focus)
    {
        foreach (var old in _actions.GetChildren()) { _actions.RemoveChild(old); old.QueueFree(); }
        Actions.Clear(); if (_picked is not { } r) return;
        void Add(string id, string words, Action act) { var b = Ui.Button(words, Actions.Count == 0, act); Actions[id] = b; _actions.AddChild(b); }
        void Begin(int count) { var came = _fight.StartWork(r.Id, count); _answer.Text = came is WorkUse.Ready ? "" : Why(came); if (came is WorkUse.Ready) Began?.Invoke(r.Id, count); Lay(r); }
        if (_fight.Work is { } work) { if (work.Id == r.Id || _picked is null) Add("stop", Say("stop"), () => { _fight.StopWork(); Left?.Invoke(); Lay(r); }); else Add("one", Say("instead"), () => Begin(1)); }
        else if (_fight.CanMake(r) is WorkUse.Ready and var _) { Add("one", Say(Life.Begun.ContainsKey(r.Id) ? "go_on" : "one"), () => Begin(1)); if (Most(r) > 1 && !Golems.Makes(r)) Add("all", Say("all", Most(r)), () => Begin(Most(r))); }
        else if (_answer.Text == "") _answer.Text = Why(_fight.CanMake(r));
        if (_with is null && Mixes(r) && _fight.Work is null) Add("with", Say("with"), () => { _with = r; _picked = null; _answer.Text = ""; Lay(); });
        if (Actions.Count > 0) (focus is not null && Actions.TryGetValue(focus, out var same) ? same : Actions.Values.First()).GrabFocus();
    }
}
