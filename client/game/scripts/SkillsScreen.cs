using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The page of everything a life knows. The bar in use stays in sight at the top, with the four bars a life can lay out. Below it stand six tabs, and the skills of one of them: press one, then the skill to change it with. A dot marks what the player hasn't looked at yet. The world waits while it is open, but not a shared one.</summary>
public partial class SkillsScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!;
    private VBoxContainer _rows = null!, _top = null!;
    private Container _place = null!;
    private Label _name = null!, _what = null!, _how = null!, _mastery = null!;
    private float _age;
    private float _wide = 1224;
    private Control _card = null!;

    public event Action? Closed;
    /// <summary>In a shared world the server moves a skill to a place on the bar, puts one to sleep or wakes it. The page shows it when the life comes back so. Null in the game played alone.</summary>
    public Action<string, int>? Moves { get; init; }
    public Action<string, bool>? Rests { get; init; }
    public Action<string, string?>? Carries { get; init; }
    /// <summary>Somebody else makes two skills one, such as a server. What it becomes is said here.</summary>
    public Action<string>? Fuses { get; init; }
    /// <summary>The player said yes to what this skill would become.</summary>
    public event Action<string>? Grows;
    /// <summary>Takes another of the four bars, and keeps what was looked at. In a shared world the answer comes later, through <see cref="Answered"/>, and until then it says nothing.</summary>
    public Func<Chore, ItemUse?> Does { get; set; } = _ => ItemUse.NotNow;
    /// <summary>The tab that is open. The page remembers it for the next time.</summary>
    internal static SkillGroup Tab { get; private set; }
    private static readonly SkillGroup[] Tabs = Enum.GetValues<SkillGroup>();
    /// <summary>What the player has looked at since the page was opened.</summary>
    private readonly HashSet<string> _seen = [];
    /// <summary>The buttons that always stay: the four bars as "bar:0", the tabs as "tab:Fight".</summary>
    internal Dictionary<string, Button> Fixed { get; } = [];
    private readonly Dictionary<string, Label> _dots = [];
    /// <summary>The Chronicle is asked about this skill.</summary>
    public event Action<string>? Asks;
    private bool _sure;
    private const string Ready = "grow:"; internal const string Question = "ask:", Could = "could:";
    private Prospect? Coming(string id) => id.StartsWith(Could) ? _fight.Prospects().FirstOrDefault(p => p.Skill.Id == id[Could.Length..]) : null;
    private const int MostQuestions = 6;
    private NextStep? Offered(string id) => id.StartsWith(Ready) ? _fight.Growth.Offers().Find(o => o.From == id[Ready.Length..]) : null;
    /// <summary>The buttons of the skills on the bar and on the open tab, by id.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back { get; private set; } = null!;
    /// <summary>Puts the skill that was looked at last to sleep, or wakes it.</summary>
    internal Button Rest { get; private set; } = null!;
    /// <summary>Changes the spell that a technique carries. Only there for whoever knows Spellblade.</summary>
    internal Button Carry { get; private set; } = null!;
    private string? _told;
    /// <summary>The words about it, for the tests.</summary>
    internal string Told => $"{_what.Text} {_how.Text}";
    /// <summary>What it says about its mastery, for the tests.</summary>
    internal string Mastery => _mastery.Text;
    /// <summary>What it says about the birthright, for the tests.</summary>
    internal string Birth { get; private set; } = "";
    /// <summary>What it says about the oaths, for the tests.</summary>
    internal List<string> Oaths { get; private set; } = [];
    /// <summary>The skill that was pressed first, waiting for the one to change it with.</summary>
    internal string? Picked { get; private set; }
    /// <summary>The skills this soul has found in any life: a fusion that leads to one of them is known.</summary>
    private IReadOnlySet<string> _found = new HashSet<string>();
    private FusionOffer? Together(string id) => id.StartsWith("fuse:") ? _fight.CanFuse(_found).Find(o => $"fuse:{o.Link.To}" == id) : null;

    public void Setup(ContentSet content, LiveCombat fight, SoulLight? light, IReadOnlySet<string>? found = null)
    {
        _found = found ?? _found;
        _content = content; _fight = fight; Layer = 4;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = Say("intro"); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 58), new Vector2(620, 20));
        var learns = Hud.Text(Hud.Body, 13, Hud.Dim); learns.Text = Say("learns"); Ui.Pin(_all, learns, 0, 0, new Vector2(28, 79), new Vector2(620, 18));
        if (light is not null) Ui.Pin(_all, SoulAura.Panel(content, light), 1, 0, new Vector2(-588, 8), new Vector2(560, 0));
        _top = Hud.Stack<VBoxContainer>(8); _rows = Hud.Stack<VBoxContainer>(8); var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(_rows);
        Scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill }; Scroll.AddChild(room);
        var above = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; above.AddThemeConstantOverride("margin_left", 5); above.AddChild(_top); _place = Ui.Fill(_all, Hud.Stack<VBoxContainer>(6, above, Scroll)); _place.AnchorLeft = _place.AnchorRight = 0.5f; Across(612, -180);
        _name = Hud.Text(Hud.Title, 22, Hud.Ink); _what = Ui.Para("", new Color("dde3f0"), 15); _how = Ui.Para("", Hud.Dim, 13);
        _mastery = Hud.Text(Hud.Strong, 13, Hud.Gold); _name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; _mastery.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var card = Ui.Panel(Hud.Stack<HBoxContainer>(12, _name, _mastery), _what, _how); _card = card; card.CustomMinimumSize = new Vector2(940, 124); Ui.Pin(_all, card, 1, 1, new Vector2(-968, -150), new Vector2(940, 124));
        Back = Ui.Button(Say("back"), false, Leave); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Rest = Ui.Button(Say("sleep"), false, Sleep); Ui.Pin(_all, Rest, 0, 1, new Vector2(28, -118), new Vector2(210, 42));
        Carry = Ui.Button("", false, NextSpell); Ui.Pin(_all, Carry, 0, 1, new Vector2(28, -170), new Vector2(270, 42)); Carry.Visible = false;   // the place of the button for signs: no technique is a sense
        Hides = Ui.Button("", false, () => { SignChoice.Hidden = !SignChoice.Hidden; SaySigns(); }); Ui.Pin(_all, Hides, 0, 1, new Vector2(28, -170), new Vector2(210, 42)); SaySigns();
        if (Tabs.Where(HasNew).ToList() is { Count: > 0 } fresh && !fresh.Contains(Tab)) Tab = fresh[0]; else if (!fight.Life.Skills.Keys.Any(id => Of(id) == Tab)) Tab = Tabs.FirstOrDefault(t => fight.Life.Skills.Keys.Any(id => Of(id) == t));
        Lay(null); Step(0);
    }

    /// <summary>For a sense that shows signs in the world: hides them all, or shows them again.</summary>
    internal Button Hides { get; private set; } = null!;
    private void SaySigns() => Hides.Text = Ui.Word(_content, SignChoice.Hidden ? "sense.show" : "sense.hide");

    /// <summary>For an upright picture 660 wide: four skills in a row, and the words about one above the way out.</summary>
    internal void MakeUpright()
    {
        Upright = true; _wide = 604; Across(306, -254); _card.CustomMinimumSize = new Vector2(604, 124); _card.OffsetLeft = -632; _card.OffsetRight = -28; _card.OffsetTop = -246; _card.OffsetBottom = -122; Rest.OffsetLeft = 252; Rest.OffsetRight = 462; Rest.OffsetTop = -66; Rest.OffsetBottom = -24; Hides.OffsetLeft = 476; Hides.OffsetRight = 632; Hides.OffsetTop = Carry.OffsetTop = -66; Hides.OffsetBottom = Carry.OffsetBottom = -24; Carry.OffsetLeft = 476; Carry.OffsetRight = 632; Lay(null);
    }
    /// <summary>For a film: the words about a skill large enough for a phone, and one part of them stands out: 1 how, 2 what.</summary>
    internal void Larger(int part) { _what.AddThemeFontSizeOverride("font_size", 22); _how.AddThemeFontSizeOverride("font_size", 22); _name.AddThemeFontSizeOverride("font_size", 27); _card.OffsetTop = -430; _what.Modulate = new Color(1, 1, 1, part == 2 ? 1 : 0.45f); _how.Modulate = part == 1 ? new Color(1.45f, 1.45f, 1.45f) : new Color(1, 1, 1, 0.6f); _place.OffsetBottom = -440; }
    /// <summary>The skills of the open tab. They scroll once there are more than fit.</summary>
    internal ScrollContainer Scroll { get; private set; } = null!;
    internal Control Card => _card;
    private void Across(float half, float bottom) { _place.OffsetLeft = -half - 5; _place.OffsetRight = half + 17; _place.OffsetTop = 92; _place.OffsetBottom = bottom; }
    internal bool Upright { get; private set; }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"skills.{key}", with);
    /// <summary>The life has changed on the server.</summary>
    public void Take(LiveCombat fight) { _fight = fight; _sure &= _told is { } id && (Offered(id) is not null || Together(id) is not null); if (Picked is null) Lay(Held() ?? _told); }
    /// <summary>The bar, tab or skill the player is on now.</summary>
    private string? Held() => GetViewport().GuiGetFocusOwner() is Button on ? Fixed.Concat(Open).FirstOrDefault(b => b.Value == on).Key : null;
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }

    /// <summary>One step back: first from a skill that was picked up, then out of the page.</summary>
    public void Close() { if (Picked is { } id) { Picked = null; Lay(id); } else Leave(); }
    /// <summary>Few at a time, because all that wasn't heard yet goes to a server in one packet. What is left keeps its dot.</summary>
    private void Leave() { foreach (var few in _seen.Chunk(12).Take(4)) Does(Chore.Seen(few)); _seen.Clear(); Closed?.Invoke(); }

    private SkillGroup Of(string id) => _content.GeneralSkills.Groups.Of(_content, _fight.SkillOf(id));
    private bool IsNew(string id) => _fight.IsNew(id) && !_seen.Contains(id);
    private bool HasNew(SkillGroup tab) => _fight.Life.Skills.Keys.Any(id => IsNew(id) && Of(id) == tab);

    /// <summary>The next tab, or the one before.</summary>
    internal void Turn(int by) => Show(Tabs[(Array.IndexOf(Tabs, Tab) + by + Tabs.Length) % Tabs.Length]);
    private void Show(SkillGroup tab) { Tab = tab; _told = null; Lay(null); Scroll.ScrollVertical = 0; (_rows.FindChildren("*", "Button", true, false).FirstOrDefault() as Button ?? Fixed[$"tab:{tab}"]).GrabFocus(); }
    /// <summary>The button of a skill, on whichever tab it is.</summary>
    internal Button At(string id)
    {
        var skill = id.StartsWith(Ready) ? id[Ready.Length..] : id; if (!Open.ContainsKey(id) && (_fight.Life.Skills.ContainsKey(skill) || LiveCombat.IsCharge(skill))) { Tab = Of(skill); Lay(null); }
        return Open[id];
    }
    /// <summary>What the server said to a wish. If it was done, the life comes back changed.</summary>
    public void Answered(ItemUse came) { if (came == ItemUse.NotNow) _how.Text = Say("not_now"); }
    /// <summary>Asks for something, and shows what came of it if that is known at once.</summary>
    private void Ask(Chore what, string? focus) { var came = Does(what); if (came == ItemUse.NotNow) Answered(ItemUse.NotNow); else Lay(focus); }

    private void Lay(string? focus)
    {
        foreach (var box in new[] { _top, _rows }) foreach (var old in box.GetChildren()) { box.RemoveChild(old); old.QueueFree(); }
        Open.Clear(); Fixed.Clear(); _dots.Clear(); var bar = _fight.SkillBar; List<string> Mine(IEnumerable<string> ids) => [.. ids.Where(id => Of(id) == Tab)];
        var head = Hud.Stack<HBoxContainer>(8, Ui.Header(Say("bar"), Hud.Gold)); _top.AddChild(head);
        for (var i = 0; i < SavedBars.Most; i++) { var at = i; head.AddChild(Small($"bar:{i}", Say("bar_n", i + 1), 78, i == _fight.Life.Bars.Now, () => { Picked = null; Ask(new Chore(ChoreKind.Bar, "", Place: at), $"bar:{at}"); })); }
        _top.AddChild(Flow(Enumerable.Range(0, 8).Select(i => i < bar.Count ? OnBar(bar[i], i) : Empty(i)), 8));
        var each = (_wide - 8 * (Tabs.Length - 1)) / Tabs.Length;
        _top.AddChild(Flow(Tabs.Select(t => { var b = Small($"tab:{t}", Say($"tab.{t.ToString().ToLowerInvariant()}"), each, t == Tab, () => Show(t)); Dot($"tab:{t}", b, HasNew(t)); return b; }), 8));
        if (_fight.Growth.Offers() is { Count: > 0 } offers) { _rows.AddChild(Ui.Header(Say("becomes"), Hud.Gold)); _rows.AddChild(Flow(offers.Select(Offer))); }
        if (_fight.CanFuse(_found) is { Count: > 0 } fuses) { _rows.AddChild(Ui.Header(Say("fusion"), Hud.Gold)); _rows.AddChild(Flow(fuses.Select(Fusion))); }
        if (_fight.MayAsk(MostQuestions) is { Count: > 0 } unknown) { _rows.AddChild(Ui.Header(Say("ask"), Hud.Gold)); _rows.AddChild(Flow(unknown.Select(s => Ask(s.Id)))); }
        if (_fight.Gifts.Told is { } answer)
        {
            var (have, need) = _fight.Life.Skills.ContainsKey(answer) ? (0, 0) : _fight.Toward(_content.Skills[answer]); Answer = Say(need > 0 ? "ask.told_far" : "ask.told", _content.Name("skill", answer), _content.Text("skill", answer, "unlock"), $"{Math.Floor(have):0}", $"{need:0}");
            _rows.AddChild(Ui.Header(Say("ask.answer"), Hud.Gold)); var words = Ui.Para(Answer, new Color("dde3f0"), 14); words.CustomMinimumSize = new Vector2(_wide, 0); _rows.AddChild(words);
        }
        Birth = _fight.Life.Birthright is { } born ? Birthright(born.Id, born.Level) : "";
        if (Birth != "" && Tab == SkillGroup.Body) { _rows.AddChild(Ui.Header(Say("birthright"), Hud.Gold)); var words = Ui.Para(Birth, new Color("dde3f0"), 14); words.CustomMinimumSize = new Vector2(_wide, 0); _rows.AddChild(words); }
        Oaths = [.. _fight.Vows.Kept.Select(o => OathWords.Kept(_content, _fight.Vows, o))]; if (_fight.Life.Oathbreaker) Oaths.Add(Ui.Word(_content, "oath.oathbreaker"));
        if (Oaths.Count > 0 && Tab == SkillGroup.Body) { _rows.AddChild(Ui.Header(Ui.Word(_content, "oath.heading"), Hud.Gold)); foreach (var line in Oaths) { var kept = Ui.Para(line, new Color("dde3f0"), 14); kept.CustomMinimumSize = new Vector2(_wide, 0); _rows.AddChild(kept); } }
        var usable = _fight.Usable; var off = Mine(usable.Skip(_fight.Places)); var held = Mine(_fight.Unplaced);
        if (off.Count > 0) { _rows.AddChild(Ui.Header(Say("off"), Hud.Gold)); _rows.AddChild(Flow(off.Select(id => Skill(id)))); }
        if (held.Count > 0) { _rows.AddChild(Ui.Header(Say("held"), Hud.Gold)); _rows.AddChild(Flow(held.Select(id => Skill(id)))); }
        var own = Mine(_fight.Life.Skills.Keys.Where(id => !usable.Contains(id) && !_fight.Asleep(id))); var sleeps = Mine(_fight.Life.Skills.Keys.Where(_fight.Asleep));
        if (own.Count > 0) { _rows.AddChild(Ui.Header(Say("passive"), Hud.Gold)); _rows.AddChild(Flow(own.Select(id => Skill(id, low: true)))); }
        if (sleeps.Count > 0) { _rows.AddChild(Ui.Header(Say("asleep"), Hud.Gold)); _rows.AddChild(Flow(sleeps.Select(id => Skill(id, low: true)))); }
        var could = _fight.Prospects().Where(p => Of(p.Skill.Id) == Tab).ToList();
        if (off.Count + held.Count + own.Count + sleeps.Count == 0) { var none = Ui.Para(Say(_fight.Life.Skills.Keys.Any(id => Of(id) == Tab) ? "tab_on_bar" : "tab_empty"), Hud.Dim, 14); none.CustomMinimumSize = new Vector2(_wide, 0); _rows.AddChild(none); }
        if (could.Count > 0) { _rows.AddChild(Ui.Header(Say(_fight.SeesHidden ? "could.all" : "could"), Hud.Gold)); _rows.AddChild(Flow(could.Select(p => Later(p.Skill.Id)))); }
        if (_fight.Life.Skills.Count == 0) { _name.Text = Say("none"); _what.Text = Say("none_yet"); _how.Text = _mastery.Text = ""; Rest.Disabled = true; Hides.Visible = Carry.Visible = false; }
        foreach (var row in _top.GetChildren().Concat(_rows.GetChildren()).OfType<Container>()) Chain([.. row.GetChildren().OfType<Button>()]);
        if (focus is not null && !Open.ContainsKey(focus) && _fight.Life.Skills.ContainsKey(focus) && Of(focus) != Tab) { Tab = Of(focus); Lay(focus); return; }   // it left the bar, so it stands on its tab now
        (focus is not null && (Open.TryGetValue(focus, out var there) || Fixed.TryGetValue(focus, out there)) ? there : Open.Values.FirstOrDefault() ?? Back).GrabFocus();
    }

    /// <summary>Left and right stay in one row. Left alone, a gamepad would go from the first place of the bar to the buttons above it.</summary>
    private static void Chain(List<Button> row)
    {
        for (var i = 0; i < row.Count; i++) { row[i].FocusNeighborLeft = row[i].GetPathTo(row[Math.Max(0, i - 1)]); row[i].FocusNeighborRight = row[i].GetPathTo(row[Math.Min(row.Count - 1, i + 1)]); }
    }

    /// <summary>One of the bars or tabs. A tick says which one is in use, not only the color.</summary>
    private Button Small(string key, string words, float wide, bool on, Action pressed)
    {
        var b = Ui.Button(on ? $"✓ {words}" : words, false, pressed); b.CustomMinimumSize = new Vector2(wide, 32); b.AddThemeFontSizeOverride("font_size", 14);
        foreach (var (state, fill, edge) in new[] { ("normal", on ? new Color("2c2612") : Panel, on ? Hud.Gold : Edge), ("hover", Panel.Lightened(0.08f), Hud.Gold), ("pressed", Panel, Hud.Gold) }) b.AddThemeStyleboxOverride(state, Ui.Box(fill, edge, 8, 8, 4));
        return Fixed[key] = b;
    }

    /// <summary>The mark in the corner of something new.</summary>
    private void Dot(string key, Button b, bool shown)
    {
        if (!shown) return; var l = Hud.Text(Hud.Strong, 14, Hud.Gold); l.Text = "●"; Ui.Pin(b, l, 1, 0, new Vector2(-17, -2), new Vector2(14, 18)); _dots[key] = l;
    }

    /// <summary>The words about it are on the page now, so it is no longer new.</summary>
    private void Look(string id)
    {
        if (!IsNew(id)) return; _seen.Add(id); if (_dots.Remove(id, out var dot)) dot.QueueFree(); var tab = Of(id); if (!HasNew(tab) && _dots.Remove($"tab:{tab}", out dot)) dot.QueueFree();
    }

    /// <summary>What the birthright does, and what it still takes until it awakens. Once awake, its stronger form.</summary>
    private string Birthright(string id, int mastery)
    {
        var way = _fight.Awakening; var name = _content.Name("birthright", id); var does = BirthrightCards.Effect(_content, id); if (_fight.Gifts.Rests) return $"{name}. {Say("birthright_rests")}"; if (_fight.GiftAwake) return Say("birthright_awake", name, does, BirthrightCards.Awakened(_content, id));
        return Say("birthright_grows", name, does, _content.Config.Spec.Mastery.CumulativePointsForLevel2To10.Length + 1, mastery, _content.Text("birthright", id, "deed"), $"{Math.Min(way.Done, way.Needed):0}", way.Needed);
    }

    private HFlowContainer Flow(IEnumerable<Control> items, int apart = 10) { var f = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(_wide, 0) }; f.AddThemeConstantOverride("h_separation", apart); f.AddThemeConstantOverride("v_separation", 8); foreach (var i in items) f.AddChild(i); return f; }

    private Control Empty(int place)
    {
        var l = Ui.Centered(Hud.Strong, 12, Hud.Dim); l.Text = $"{place + 1}"; var p = new PanelContainer { CustomMinimumSize = new Vector2(OneWide, OneHigh), MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.5f) }; p.AddThemeStyleboxOverride("panel", Ui.Box(Panel, Edge, 10, 12, 8)); p.AddChild(l); return p;
    }

    /// <summary>Skills that could become one. What comes of it shows only if any life of this soul has had it, or to whoever sees what is hidden.</summary>
    private Button Fusion(FusionOffer o)
    {
        var id = $"fuse:{o.Link.To}"; var b = Ui.Button(Names(o.Spends, " + "), false, () => { Tell(id); Rest.GrabFocus(); }); b.CustomMinimumSize = new Vector2(298, 40); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id); return Open[id] = b;
    }
    private string Names(IEnumerable<string> ids, string between) => string.Join(between, ids.Select(id => _content.Name("skill", id)));

    /// <summary>What a fusion takes, before anybody says yes to it.</summary>
    private void TellFusion(string id, FusionOffer o)
    {
        var known = _fight.SeesHidden || _found.Contains(o.Link.To); if (_told != id) _sure = false; _told = id; Hides.Visible = Carry.Visible = false; _name.Text = Names(o.Spends, " + "); _what.Text = known ? Say("fusion.known", _content.Name("skill", o.Link.To), Hud.Now(_content, o.Link.To)) : Say("fusion.unknown");
        _how.Text = Say("fusion.takes", Names(o.Spends, ", ")) + (o.Closes.Count > 0 ? " " + Say("fusion.closes", Names(o.Closes, ", ")) : ""); Rest.Text = Say(_sure ? "fusion.sure" : "fusion.join"); Rest.Disabled = !_fight.AtPeace;
    }

    /// <summary>One place of the bar: eight of them side by side, or four in an upright picture.</summary>
    private const float OneWide = 146, OneHigh = 74;

    private Color TintOf(string id) => _fight.IsSpell(id) ? Aspects.Tint(_content.Skills[_fight.SkillOf(id)].Aspect) : Hud.Gold;

    /// <summary>A skill on the bar.</summary>
    private Button OnBar(string id, int place)
    {
        var name = Ui.Centered(Hud.Title, 14, TintOf(id)); name.Text = _content.Name("skill", _fight.SkillOf(id)); var sub = Ui.Centered(Hud.Strong, 11, Hud.Dim);
        sub.Text = $"{place + 1}  ·  " + (id == _fight.Learning || id == _fight.Trying ? Say("learning_short") : _fight.ItemOf(id)?.In?.Weave is { } w ? Say("charges", $"{Math.Floor(w.Charges + 1e-9):0}", w.Most) : Carried(id) is { } rides ? Say("carry_short", $"{Math.Ceiling(_fight.Price(id)):0}", $"{Math.Ceiling(_fight.MoteCost(rides)):0}") : Say(_fight.TakesMotes(id) ? "motes" : "will", $"{Math.Ceiling(_fight.Price(id)):0}"));
        return Piece(id, new Vector2(OneWide, OneHigh), Hud.Stack<VBoxContainer>(0, name, sub), id != _fight.Learning && id != _fight.Trying);
    }

    /// <summary>The spell that rides on this technique, if one does.</summary>
    private string? Carried(string id) => _fight.ItemOf(id) is null ? _fight.CarriedBy(_fight.SkillOf(id)) : null;

    /// <param name="low">It works by itself or sleeps, so it is never pressed and stands smaller.</param>
    private Button Skill(string id, bool low = false)
    {
        var item = _fight.ItemOf(id); var name = Hud.Text(Hud.Title, low ? 15 : 18, low ? Hud.Ink : TintOf(id)); name.Text = _content.Name("skill", _fight.SkillOf(id)); if (low) return Piece(id, new Vector2(196, 36), Hud.Stack<VBoxContainer>(0, name), false);
        var sub = Hud.Text(Hud.Strong, 12, Hud.Dim); sub.Text = item?.In?.Weave is { } w ? Say("from", Things.Name(_content, item), $"{Math.Floor(w.Charges + 1e-9):0}", w.Most) : Carried(id) is { } rides ? Say("carry_both", $"{Math.Ceiling(_fight.Price(id)):0}", $"{Math.Ceiling(_fight.MoteCost(rides)):0}", _content.Name("skill", rides)) : Say(_fight.TakesMotes(id) ? "motes" : "will", $"{Math.Ceiling(_fight.Price(id)):0}");
        return Piece(id, new Vector2(294, 58), Hud.Stack<VBoxContainer>(0, name, sub), true);
    }

    private Button Piece(string id, Vector2 size, VBoxContainer words, bool canPick)
    {
        var picked = Picked == id; words.Alignment = BoxContainer.AlignmentMode.Center; var b = new Button { CustomMinimumSize = size, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); Dot(id, b, IsNew(id)); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id);
        if (canPick) b.Pressed += () => Press(id);
        return Open[id] = b;
    }

    /// <summary>The next spell for the technique the page tells of: from nothing through all of them, and back to nothing.</summary>
    private void NextSpell()
    {
        if (_told is not { } id || !_fight.CanCarry(id)) return; var spells = _fight.Life.Skills.Keys.Where(_fight.CanBeCarried).ToList(); var at = _fight.CarriedBy(id) is { } now ? spells.IndexOf(now) : -1;
        var next = at + 1 < spells.Count ? spells[at + 1] : null; if (Carries is { } carries) carries(id, next); else _fight.Carry(id, next); Picked = null; Lay(id); Carry.GrabFocus();
    }

    /// <summary>What a technique carries, on the button that changes it.</summary>
    private void TellCarry(string id)
    {
        Carry.Visible = !LiveCombat.IsCharge(id) && !WillPlaces.All.Contains(id) && _fight.CanCarry(id); if (!Carry.Visible) return; var spell = _fight.CarriedBy(id); Carry.Text = Say("carry", spell is null ? Say("carry_nothing") : _content.Name("skill", spell));
        Carry.Disabled = !_fight.AtPeace || spell is null && !_fight.Life.Skills.Keys.Any(_fight.CanBeCarried); if (spell is null) return;
        var (blow, magic) = _fight.PowerCarried(id, spell); _how.Text = Say("carried", _content.Name("skill", id), $"{blow:0.#}", _content.Name("skill", spell), $"{magic:0.#}", $"{Math.Ceiling(_fight.Price(id)):0}", $"{Math.Ceiling(_fight.MoteCost(spell)):0}");
    }

    /// <summary>A skill that is ready to become one that works by itself.</summary>
    private Button Offer(NextStep o)
    {
        var id = Ready + o.From; var b = Ui.Button(Say("becomes.from_to", _content.Name("skill", o.From), _content.Name("skill", o.To)), false, () => { Tell(id); Rest.GrabFocus(); }); b.CustomMinimumSize = new Vector2(400, 40); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id); return Open[id] = b;
    }

    /// <summary>What the Chronicle told, for the tests.</summary>
    internal string Answer { get; private set; } = "";
    /// <summary>A skill that the Chronicle can be asked about.</summary>
    private Button Ask(string skill)
    {
        var id = Question + skill; var b = Ui.Button(_content.Name("skill", skill), false, () => { Tell(id); Rest.GrabFocus(); }); b.CustomMinimumSize = new Vector2(196, 40); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id); return Open[id] = b;
    }
    /// <summary>A skill that this life could still earn, for whoever sees how far along it is.</summary>
    private Button Later(string skill)
    {
        var id = Could + skill; var b = Ui.Button(_content.Name("skill", skill), false, () => Tell(id)); b.CustomMinimumSize = new Vector2(196, 36); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id); return Open[id] = b;
    }
    private void TellLater(string id, Prospect p)
    {
        _told = id; Hides.Visible = Carry.Visible = false; _name.Text = _content.Name("skill", p.Skill.Id); _what.Text = Hud.Now(_content, p.Skill.Id); Rest.Disabled = true;
        var counts = string.Join(", ", p.Parts.Select(x => x.Affinity is { } of ? Say("could.affinity", _content.Name("tag", of), $"{Math.Floor(x.Have):0}", $"{Math.Ceiling(x.Need):0}") : Say("could.part", $"{Math.Floor(x.Have):0}", $"{Math.Ceiling(x.Need):0}")));
        _how.Text = $"{Hud.How(_content, p.Skill.Id)}." + (counts == "" ? "" : " " + Say("could.counts", counts));
    }
    private void TellQuestion(string id)
    {
        if (_told != id) _sure = false; _told = id; Hides.Visible = Carry.Visible = false; _name.Text = _content.Name("skill", id[Question.Length..]); _what.Text = Say("ask.what"); _how.Text = Say("ask.once"); Rest.Text = Say(_sure ? "ask.sure" : "ask.do"); Rest.Disabled = !_fight.AtPeace;
    }

    /// <summary>What becomes of it, before anybody says yes.</summary>
    private void TellOffer(string id, NextStep o)
    {
        if (_told != id) _sure = false; _told = id; Hides.Visible = Carry.Visible = false; var (old, into) = (_content.Name("skill", o.From), _content.Name("skill", o.To)); _name.Text = Say("becomes.from_to", old, into); _what.Text = $"{into}: {Hud.Now(_content, o.To)}";
        _how.Text = Say("becomes.takes", old, into); Rest.Text = Say(_sure ? "becomes.sure" : "becomes.do"); Rest.Disabled = !_fight.AtPeace;
    }

    private void Tell(string id)
    {
        Rest.Visible = !id.StartsWith(Could); _mastery.Text = "";   // only for a skill of the life itself, not for one that lies in an item or that could still come
        if (Together(id) is { } fuse) { TellFusion(id, fuse); return; }
        if (Offered(id) is { } offer) { TellOffer(id, offer); return; } if (id.StartsWith(Question)) { TellQuestion(id); return; } if (Coming(id) is { } later) { TellLater(id, later); return; }
        if (_fight.ItemOf(id) is { } item)
        {
            _told = id; Hides.Visible = Carry.Visible = false; _name.Text = $"{_content.Name("skill", _fight.SkillOf(id))}: {Things.Name(_content, item)}"; _what.Text = Hud.Now(_content, _fight.SkillOf(id)); _how.Text = Say("from_item", _content.Imbuing.Enchanting.WaitSeconds); Rest.Text = Say(_fight.Unplaced.Contains(id) ? "put_on" : "take_off"); Rest.Disabled = false; return;
        }
        if (WillPlaces.All.Contains(id)) { _told = id; Hides.Visible = Carry.Visible = false; _name.Text = _content.Name("skill", id); _what.Text = Hud.Now(_content, id); _how.Text = Say("place"); Rest.Text = Say(_fight.Unplaced.Contains(id) ? "put_on" : "take_off"); Rest.Disabled = false; return; }
        _name.Text = _content.Name("skill", id); _mastery.Text = Ui.Mastery(_content, _fight.Life, id); _what.Text = Hud.Now(_content, id); _told = id; Hides.Visible = _content.GeneralSkills.ById.GetValueOrDefault(id) is { } sense && (sense.SeesMagic > 0 || sense.Unveils is not null); Rest.Text = Say(_fight.Asleep(id) ? "wake" : "sleep"); Rest.Disabled = !_fight.Life.Skills.ContainsKey(id); Look(id);
        _how.Text = _fight.Asleep(id) ? Say("asleep_now") : Next(id) ?? Hud.How(_content, id); TellCarry(id); Hides.Visible = !Carry.Visible && (Hides.Visible || _fight.SensesByBody);
    }

    /// <summary>What a skill will become, why that and not another, and what is still missing. Null for one that never grows.</summary>
    private string? Next(string id)
    {
        var ways = _content.Growth.Evolutions.Where(e => e.From == id).ToList(); if (ways.Count == 0 || !_fight.Life.Skills.TryGetValue(id, out var s)) return null;
        if (_fight.GrowsInto(id) is not { Waits: not (Waits.Known or Waits.UsedUp or Waits.Deed or Waits.Unknown) } next) return Say("no_further");   // what this world doesn't know is never named
        var link = ways.Find(e => e.To == next.To)!; var into = _content.Name("skill", next.To); var why = link.Usage is { } use && next.Waits != Waits.Usage ? " " + Say($"because.{use}") : "";
        return next.Waits switch
        {
            Waits.Mastery => Say("grows.mastery", into, link.AtMastery, s.Level), Waits.Usage => Say("grows.usage"), Waits.Choice => Say("grows.choice", into), Waits.Rank => Say("grows.rank", into, next.RankNeeded, LifeEngine.Rank(_fight.Life, _content.Skills[next.To].System)), _ => Say("grows.soon", into),
        } + why;
    }

    private void Sleep()
    {
        if (_told is not { } id) return; if (Together(id) is { } fuse) { if (!_sure) { _sure = true; TellFusion(id, fuse); return; } _sure = false; if (Fuses is { } fuses) { fuses(fuse.Link.To); _told = fuse.Link.To; Rest.Disabled = true; } else if (_fight.Fuse(fuse)) { _told = null; Lay(fuse.Link.To); } return; }
        if (Offered(id) is { } offer) { if (!_sure) { _sure = true; TellOffer(id, offer); return; } _sure = false; Rest.Disabled = true; Grows?.Invoke(offer.From); if (!_fight.Life.Skills.ContainsKey(offer.From)) { _told = null; Lay(offer.To); } return; }
        if (id.StartsWith(Question)) { if (!_sure) { _sure = true; TellQuestion(id); return; } _sure = false; Rest.Disabled = true; Asks?.Invoke(id[Question.Length..]); if (Moves is null) { _told = null; Lay(null); } return; }
        if (_fight.Unplaced.Contains(id)) Move(id, Math.Min(_fight.Usable.Count, _fight.Places - 1)); else if (Rests is { } rests) rests(id, Comes(id) || !_fight.Asleep(id)); else if (Comes(id)) _fight.TakeOff(id); else _fight.Sleep(id, !_fight.Asleep(id)); Picked = null; Lay(id);
    }
    /// <summary>What comes onto the bar with a thing or with a rank, and is taken off it rather than put to sleep.</summary>
    private static bool Comes(string id) => LiveCombat.IsCharge(id) || WillPlaces.All.Contains(id);

    private bool Move(string what, int to) { if (Moves is not { } moves) return _fight.Arrange(what, to); moves(what, to); return true; }

    /// <summary>The first press picks a skill up. The second one lets it change places with another.</summary>
    private void Press(string id)
    {
        if (Picked is not { } first) { Picked = id; Lay(id); return; }
        Picked = null; if (first == id) { Lay(id); return; }
        // One of the two has to be on the bar. Of two that aren't, the second is simply the new choice.
        var bar = _fight.SkillBar.ToList(); int a = bar.IndexOf(first), b = bar.IndexOf(id); if (a < 0 && b < 0 || !(b >= 0 ? Move(first, b) : Move(id, a))) { Picked = id; Lay(id); return; }
        Lay(first);
    }
}
