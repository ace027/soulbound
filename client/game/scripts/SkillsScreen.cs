using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The page where a player chooses the eight skills on the bar: press one, then the place or skill to change it with. It also shows the skills that work by themselves. The world waits while it is open.</summary>
public partial class SkillsScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!;
    private VBoxContainer _rows = null!;
    private Label _name = null!, _what = null!, _how = null!;
    private float _age;
    private int _inRow = 4;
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
    /// <summary>The Chronicle is asked about this skill.</summary>
    public event Action<string>? Asks;
    private bool _sure;
    private const string Ready = "grow:"; internal const string Question = "ask:";
    private const int MostQuestions = 6;
    private NextStep? Offered(string id) => id.StartsWith(Ready) ? _fight.Growth.Offers().Find(o => o.From == id[Ready.Length..]) : null;
    /// <summary>The buttons of the skills this life knows, by id.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back { get; private set; } = null!;
    /// <summary>Puts the skill that was looked at last to sleep, or wakes it.</summary>
    internal Button Rest { get; private set; } = null!;
    /// <summary>Changes the spell that a technique carries. Only there for whoever knows Spellblade.</summary>
    internal Button Carry { get; private set; } = null!;
    private string? _told;
    /// <summary>The words about it, for the tests.</summary>
    internal string Told => $"{_what.Text} {_how.Text}";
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
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = Say("intro"); Ui.Pin(_all, intro, 0, 0, new Vector2(28, 64), new Vector2(620, 22));
        if (light is not null) Ui.Pin(_all, SoulAura.Panel(content, light), 1, 0, new Vector2(-588, 8), new Vector2(560, 0));
        _rows = Hud.Stack<VBoxContainer>(8); var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(_rows);
        Scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; Scroll.AddChild(room); Ui.Fill(_all, Scroll); Scroll.AnchorLeft = Scroll.AnchorRight = 0.5f; Across(612, -180);
        _name = Hud.Text(Hud.Title, 22, Hud.Ink); _what = Ui.Para("", new Color("dde3f0"), 15); _how = Ui.Para("", Hud.Dim, 13);
        var card = Ui.Panel(_name, _what, _how); _card = card; card.CustomMinimumSize = new Vector2(940, 124); Ui.Pin(_all, card, 1, 1, new Vector2(-968, -150), new Vector2(940, 124));
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Rest = Ui.Button(Say("sleep"), false, Sleep); Ui.Pin(_all, Rest, 0, 1, new Vector2(28, -118), new Vector2(210, 42));
        Carry = Ui.Button("", false, NextSpell); Ui.Pin(_all, Carry, 0, 1, new Vector2(28, -222), new Vector2(270, 42)); Carry.Visible = false;
        Hides = Ui.Button("", false, () => { SignChoice.Hidden = !SignChoice.Hidden; SaySigns(); }); Ui.Pin(_all, Hides, 0, 1, new Vector2(28, -170), new Vector2(210, 42)); SaySigns();
        Lay(null); Step(0);
    }

    /// <summary>For a sense that shows signs in the world: hides them all, or shows them again.</summary>
    internal Button Hides { get; private set; } = null!;
    private void SaySigns() => Hides.Text = Ui.Word(_content, SignChoice.Hidden ? "sense.show" : "sense.hide");

    /// <summary>For an upright picture 660 wide: two skills in a row, and the words about one above the way out.</summary>
    internal void MakeUpright()
    {
        Upright = true; _inRow = 2; Across(306, -282); _card.CustomMinimumSize = new Vector2(604, 124); _card.OffsetLeft = -632; _card.OffsetRight = -28; _card.OffsetTop = -274; _card.OffsetBottom = -150; Carry.OffsetTop = -112; Carry.OffsetBottom = -70; Rest.OffsetLeft = 252; Rest.OffsetRight = 462; Rest.OffsetTop = -66; Rest.OffsetBottom = -24; Hides.OffsetLeft = 476; Hides.OffsetRight = 632; Hides.OffsetTop = -66; Hides.OffsetBottom = -24; Lay(null);
    }
    /// <summary>Everything above the words of a skill. It scrolls once there is more than fits.</summary>
    internal ScrollContainer Scroll { get; private set; } = null!;
    internal Control Card => _card;
    private void Across(float half, float bottom) { Scroll.OffsetLeft = -half - 5; Scroll.OffsetRight = half + 17; Scroll.OffsetTop = 95; Scroll.OffsetBottom = bottom; }
    internal bool Upright { get; private set; }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"skills.{key}", with);
    /// <summary>The life has changed on the server.</summary>
    public void Take(LiveCombat fight) { _fight = fight; _sure &= _told is { } id && (Offered(id) is not null || Together(id) is not null); if (Picked is null) Lay(_told); }
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }

    /// <summary>One step back: first from a skill that was picked up, then out of the page.</summary>
    public void Close() { if (Picked is { } id) { Picked = null; Lay(id); } else Closed?.Invoke(); }

    private void Lay(string? focus)
    {
        foreach (var old in _rows.GetChildren()) { _rows.RemoveChild(old); old.QueueFree(); }
        Open.Clear(); var usable = _fight.Usable; var bar = _fight.SkillBar;
        _rows.AddChild(Ui.Header(Say("bar"), Hud.Gold));
        for (var set = 0; set < 8 / _inRow; set++)
        {
            var row = Hud.Stack<HBoxContainer>(10); _rows.AddChild(row);
            for (var i = set * _inRow; i < (set + 1) * _inRow; i++) row.AddChild(i < bar.Count ? Skill(bar[i], i) : Empty(i));
        }
        Oaths = [.. _fight.Vows.Kept.Select(o => OathWords.Kept(_content, _fight.Vows, o))]; if (_fight.Life.Oathbreaker) Oaths.Add(Ui.Word(_content, "oath.oathbreaker")); if (Oaths.Count > 0) _rows.AddChild(Ui.Header(Ui.Word(_content, "oath.heading"), Hud.Gold)); foreach (var line in Oaths) { var kept = Ui.Para(line, new Color("dde3f0"), 14); kept.CustomMinimumSize = new Vector2(_inRow * 306, 0); _rows.AddChild(kept); }
        if (_fight.Life.Birthright is { } born) { _rows.AddChild(Ui.Header(Say("birthright"), Hud.Gold)); Birth = Birthright(born.Id, born.Level); var words = Ui.Para(Birth, new Color("dde3f0"), 14); words.CustomMinimumSize = new Vector2(_inRow * 306, 0); _rows.AddChild(words); }
        var off = usable.Skip(_fight.Places).ToList();
        if (off.Count > 0) { _rows.AddChild(Ui.Header(Say("off"), Hud.Gold)); _rows.AddChild(Flow(off.Select(id => Skill(id, -1)))); }
        if (_fight.Unplaced.Count > 0) { _rows.AddChild(Ui.Header(Say("held"), Hud.Gold)); _rows.AddChild(Flow(_fight.Unplaced.Select(id => Skill(id, -1)))); }
        var own = _fight.Life.Skills.Keys.Where(id => !usable.Contains(id) && !_fight.Asleep(id)).ToList(); var sleeps = _fight.Life.Skills.Keys.Where(_fight.Asleep).ToList();
        if (own.Count > 0) { _rows.AddChild(Ui.Header(Say("passive"), Hud.Gold)); _rows.AddChild(Flow(own.Select(id => Skill(id, -2)))); }
        if (_fight.CanFuse(_found) is { Count: > 0 } fuses) { _rows.AddChild(Ui.Header(Say("fusion"), Hud.Gold)); _rows.AddChild(Flow(fuses.Select(Fusion))); }
        if (sleeps.Count > 0) { _rows.AddChild(Ui.Header(Say("asleep"), Hud.Gold)); _rows.AddChild(Flow(sleeps.Select(id => Skill(id, -3)))); }
        if (_fight.MayAsk(MostQuestions) is { Count: > 0 } unknown) { _rows.AddChild(Ui.Header(Say("ask"), Hud.Gold)); _rows.AddChild(Flow(unknown.Select(s => Ask(s.Id)))); }
        if (_fight.Gifts.Told is { } answer)
        {
            var (have, need) = _fight.Life.Skills.ContainsKey(answer) ? (0, 0) : _fight.Toward(_content.Skills[answer]); Answer = Say(need > 0 ? "ask.told_far" : "ask.told", _content.Name("skill", answer), _content.Text("skill", answer, "unlock"), $"{Math.Floor(have):0}", $"{need:0}");
            _rows.AddChild(Ui.Header(Say("ask.answer"), Hud.Gold)); var words = Ui.Para(Answer, new Color("dde3f0"), 14); words.CustomMinimumSize = new Vector2(_inRow * 306, 0); _rows.AddChild(words);
        }
        if (_fight.Growth.Offers() is { Count: > 0 } offers) { _rows.AddChild(Ui.Header(Say("becomes"), Hud.Gold)); _rows.AddChild(Flow(offers.Select(Offer))); }
        (focus is not null && Open.TryGetValue(focus, out var there) ? there : Open.Values.FirstOrDefault() ?? Back).GrabFocus();
        if (Open.Count == 0) { _name.Text = Say("none"); _what.Text = Say("none_yet"); Rest.Disabled = true; }
    }

    /// <summary>What the birthright does, and what it still takes until it awakens. Once awake, its stronger form.</summary>
    private string Birthright(string id, int mastery)
    {
        var way = _fight.Awakening; var name = _content.Name("birthright", id); var does = BirthrightCards.Effect(_content, id); if (_fight.GiftAwake) return Say("birthright_awake", name, does, BirthrightCards.Awakened(_content, id));
        return Say("birthright_grows", name, does, _content.Config.Spec.Mastery.CumulativePointsForLevel2To10.Length + 1, mastery, _content.Text("birthright", id, "deed"), $"{Math.Min(way.Done, way.Needed):0}", way.Needed);
    }

    private HFlowContainer Flow(IEnumerable<Control> items) { var f = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(_inRow * 306, 0) }; f.AddThemeConstantOverride("h_separation", 10); f.AddThemeConstantOverride("v_separation", 8); foreach (var i in items) f.AddChild(i); return f; }

    private Control Empty(int place)
    {
        var l = Ui.Centered(Hud.Strong, 12, Hud.Dim); l.Text = $"{place + 1}"; var p = new PanelContainer { CustomMinimumSize = new Vector2(298, 58), MouseFilter = Control.MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.5f) }; p.AddThemeStyleboxOverride("panel", Ui.Box(Panel, Edge, 10, 12, 8)); p.AddChild(l); return p;
    }

    /// <summary>Skills that could become one. What comes of it shows only if any life of this soul has had it.</summary>
    private Button Fusion(FusionOffer o)
    {
        var id = $"fuse:{o.Link.To}"; var b = Ui.Button(Names(o.Spends, " + "), false, () => { Tell(id); Rest.GrabFocus(); }); b.CustomMinimumSize = new Vector2(298, 40); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id); return Open[id] = b;
    }
    private string Names(IEnumerable<string> ids, string between) => string.Join(between, ids.Select(id => _content.Name("skill", id)));

    /// <summary>What a fusion takes, before anybody says yes to it.</summary>
    private void TellFusion(string id, FusionOffer o)
    {
        var known = _found.Contains(o.Link.To); if (_told != id) _sure = false; _told = id; Carry.Visible = false; _name.Text = Names(o.Spends, " + "); _what.Text = known ? Say("fusion.known", _content.Name("skill", o.Link.To), Hud.Now(_content, o.Link.To)) : Say("fusion.unknown");
        _how.Text = Say("fusion.takes", Names(o.Spends, ", ")) + (o.Closes.Count > 0 ? " " + Say("fusion.closes", Names(o.Closes, ", ")) : ""); Rest.Text = Say(_sure ? "fusion.sure" : "fusion.join"); Rest.Disabled = !_fight.AtPeace;
    }

    /// <param name="place">Its place on the bar, -1 for one that isn't on it, and -2 for one that works by itself.</param>
    private Button Skill(string id, int place)
    {
        var item = _fight.ItemOf(id); var skill = _fight.SkillOf(id); var learning = id == _fight.Learning || id == _fight.Trying; var spell = _fight.IsSpell(id); var tint = spell ? Aspects.Tint(_content.Skills[skill].Aspect) : Hud.Gold; var picked = Picked == id;
        var name = Hud.Text(Hud.Title, 18, place <= -2 ? Hud.Ink : tint); name.Text = _content.Name("skill", skill); var low = place <= -2;
        var sub = Hud.Text(Hud.Strong, 12, Hud.Dim); sub.Text = low ? "" : learning ? Say("learning", place + 1) : (place >= 0 ? $"{place + 1}  ·  " : "") + (item?.In?.Weave is { } w ? Say("from", Things.Name(_content, item), $"{Math.Floor(w.Charges + 1e-9):0}", w.Most) : Say(_fight.TakesMotes(id) ? "motes" : "will", $"{Math.Ceiling(_fight.Price(id)):0}")); if (item is null && !low && !learning && _fight.CarriedBy(skill) is { } rides) sub.Text = (place >= 0 ? $"{place + 1}  ·  " : "") + Say("carry_both", $"{Math.Ceiling(_fight.Price(id)):0}", $"{Math.Ceiling(_fight.MoteCost(rides)):0}", _content.Name("skill", rides)); sub.Visible = sub.Text != "";
        var words = Hud.Stack<VBoxContainer>(0, name, sub); words.Alignment = BoxContainer.AlignmentMode.Center;
        var b = new Button { CustomMinimumSize = new Vector2(low ? 196 : 298, low ? 40 : 58), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(picked ? new Color("2c2612") : Panel, picked ? Hud.Gold : Edge, 10, 14, 6, picked ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 8); b.FocusEntered += () => Tell(id); b.MouseEntered += () => Tell(id);
        if (!low && !learning) b.Pressed += () => Press(id);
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
    private void TellQuestion(string id)
    {
        if (_told != id) _sure = false; _told = id; Hides.Visible = false; _name.Text = _content.Name("skill", id[Question.Length..]); _what.Text = Say("ask.what"); _how.Text = Say("ask.once"); Rest.Text = Say(_sure ? "ask.sure" : "ask.do"); Rest.Disabled = !_fight.AtPeace;
    }

    /// <summary>What becomes of it, before anybody says yes.</summary>
    private void TellOffer(string id, NextStep o)
    {
        if (_told != id) _sure = false; _told = id; Hides.Visible = Carry.Visible = false; var (old, into) = (_content.Name("skill", o.From), _content.Name("skill", o.To)); _name.Text = Say("becomes.from_to", old, into); _what.Text = $"{into}: {Hud.Now(_content, o.To)}";
        _how.Text = Say("becomes.takes", old, into); Rest.Text = Say(_sure ? "becomes.sure" : "becomes.do"); Rest.Disabled = !_fight.AtPeace;
    }

    private void Tell(string id)
    {
        if (Together(id) is { } fuse) { TellFusion(id, fuse); return; }
        if (Offered(id) is { } offer) { TellOffer(id, offer); return; } if (id.StartsWith(Question)) { TellQuestion(id); return; }
        if (_fight.ItemOf(id) is { } item)
        {
            _told = id; Hides.Visible = Carry.Visible = false; _name.Text = $"{_content.Name("skill", _fight.SkillOf(id))}: {Things.Name(_content, item)}"; _what.Text = Hud.Now(_content, _fight.SkillOf(id)); _how.Text = Say("from_item", _content.Imbuing.Enchanting.WaitSeconds); Rest.Text = Say(_fight.Unplaced.Contains(id) ? "put_on" : "take_off"); Rest.Disabled = false; return;
        }
        if (WillPlaces.All.Contains(id)) { _told = id; Hides.Visible = Carry.Visible = false; _name.Text = _content.Name("skill", id); _what.Text = Hud.Now(_content, id); _how.Text = Say("place"); Rest.Text = Say(_fight.Unplaced.Contains(id) ? "put_on" : "take_off"); Rest.Disabled = false; return; }
        _name.Text = _content.Name("skill", id); _what.Text = Hud.Now(_content, id); _told = id; Hides.Visible = _content.GeneralSkills.ById.GetValueOrDefault(id) is { } sense && (sense.SeesMagic > 0 || sense.Unveils is not null); Rest.Text = Say(_fight.Asleep(id) ? "wake" : "sleep"); Rest.Disabled = !_fight.Life.Skills.ContainsKey(id);
        _how.Text = _fight.Asleep(id) ? Say("asleep_now") : Next(id) ?? Hud.How(_content, id); TellCarry(id);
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
        if (_told is not { } id) return; if (Together(id) is { } fuse) { if (!_sure) { _sure = true; TellFusion(id, fuse); return; } _sure = false; if (Fuses is { } fuses) { fuses(fuse.Link.To); _told = null; } else if (_fight.Fuse(fuse)) { _told = null; Lay(fuse.Link.To); } return; }
        if (Offered(id) is { } offer) { if (!_sure) { _sure = true; TellOffer(id, offer); return; } _sure = false; Rest.Disabled = true; Grows?.Invoke(offer.From); if (Moves is null) { _told = null; Lay(offer.To); } return; }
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
        Picked = null; List<string> order = [.. _fight.Usable, .. _fight.Unplaced]; int a = order.IndexOf(first), b = order.IndexOf(id);
        // One of the two has to be on the bar. Of two that aren't, the second is simply the new choice.
        if (a != b && !(b < _fight.Places && !_fight.Unplaced.Contains(id) ? Move(first, b) : Moves is null || a < _fight.Places && !_fight.Unplaced.Contains(first) ? Move(id, a) : false)) Picked = id;
        Lay(first == id || Picked is not null ? id : first);
    }
}
