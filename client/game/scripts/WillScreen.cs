using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What a technique built from a form and intents does, in words, with the numbers of the content. It is said the same way on every page.</summary>
internal static class WillWords
{
    private static string Say(ContentSet c, string key, params object[] with) => Ui.Word(c, $"will.{key}", with);
    private static string Percent(double share) => $"{share * 100:0}";

    /// <summary>What a skill of Will does if the player built it, or if it is a Surge or imbuing. Null for every other skill.</summary>
    public static string? Now(ContentSet c, string id, string family = "")
    {
        var w = c.Will;
        if (id == WillPlaces.Surge) return Say(c, "surge.now", w.Surge.Seconds, Percent(w.Surge.Damage), Percent(w.Surge.Speed), w.Surge.RestSeconds, w.Surge.HalfRank);
        if (id == WillPlaces.Imbue) return Say(c, "imbue.now", w.Imbuing.Seconds);
        return WillTechnique.Of(id) is { } t && w.Fits(t) ? What(c, w.Plan(c.Config.Spec.Will, t, family)) : null;
    }

    public static string What(ContentSet c, TechniquePlan p)
    {
        var form = c.Will.Forms[p.Technique.Form]; var stance = p.WillPerSecond > 0;
        var said = new List<string> { Say(c, $"form.{p.Technique.Form}", form.Hits, form.Seconds, Percent(form.Share), form.Degrees, form.Meters, form.WithinSeconds, Percent(form.Times - 1)) };
        foreach (var i in p.Technique.Intents)
        {
            var d = c.Will.Intents[i]; var counter = p.Technique.Form == "counter"; if (i == "ward" && !stance && !counter) { said.Add(Say(c, "intent.ward.idle")); continue; }
            said.Add(Say(c, $"intent.{i}{(stance ? ".stance" : "")}", Percent(d.Bleeds), Percent(d.IgnoresArmor), d.Reach, Percent(d.Wards), d.Sooner, d.SteadySeconds, Percent(d.StanceFaster)));
        }
        return string.Join(" ", said);
    }
}

/// <summary>The page where a technique is put together from a form and one to three intents, beside the page for weaving. The world waits while it is open. <see cref="LiveCombat"/> decides what is true; this only shows it.</summary>
public partial class WillScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c"), Done = new("8fe0a4"), Warn = new("ffb36b");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!, _told = null!;
    private VBoxContainer _parts = null!;
    private float _age;
    private string _form = "strike";
    private readonly List<string> _intents = ["crush"];

    public event Action<WillTechnique?>? Chosen;
    public event Action? Closed;
    /// <summary>To the page for weaving.</summary>
    public event Action? Turned;
    /// <summary>The forms and intents, by "form:" or "intent:" and their id.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back { get; private set; } = null!;
    internal Button Other { get; private set; } = null!;
    internal Button Take { get; private set; } = null!;
    internal WillTechnique Made => new() { Form = _form, Intents = [.. _intents] };
    internal string Told => string.Join(" | ", _told.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text));

    public void Setup(ContentSet content, LiveCombat fight)
    {
        _content = content; _fight = fight; Layer = 4; var life = fight.Life; if (fight.Trying is { } now && WillTechnique.Of(now) is { } trying) { _form = trying.Form; _intents.Clear(); _intents.AddRange(trying.Intents); }
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var rank = fight.Arts.Rank; var where = Hud.Text(Hud.Body, 14, Hud.Dim); where.Text = Say("rank", rank, Say($"rank_name.{rank}")) + Ui.TowardRank(_content, life, "will", rank) + Ui.FromTheSoul(_content, fight.Life, "will"); Ui.Pin(_all, where, 0, 0, new Vector2(28, 62), new Vector2(600, 22));
        var intro = _intro = Hud.Text(Hud.Body, 14, new Color("dde3f0")); intro.Text = $"{Say("intro", _content.Will.SavedAfter)}\n{Say("meter")}"; intro.AutowrapMode = TextServer.AutowrapMode.WordSmart; Ui.Pin(_all, intro, 0, 0, new Vector2(28, 92), new Vector2(750, 60));
        _parts = Hud.Stack<VBoxContainer>(10); Ui.Pin(_all, _parts, 0, 0, new Vector2(28, 176), new Vector2(760, 420));
        _told = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; Ui.Pin(_all, _told, 1, 0, new Vector2(-448, 92), new Vector2(420, 500));
        Take = Ui.Button(Say("take"), true, () => Chosen?.Invoke(_fight.Trying == Made.Id ? null : Made)); Ui.Pin(_all, Take, 1, 1, new Vector2(-448, -66), new Vector2(420, 42));
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Other = Ui.Button(Say("other"), false, () => Turned?.Invoke()); Ui.Pin(_all, Other, 0, 1, new Vector2(250, -66), new Vector2(250, 42));
        Lay($"form:{_form}"); Step(0);
    }

    /// <summary>For an upright picture 660 wide: three choices in a row, and the technique below them.</summary>
    internal void MakeUpright()
    {
        Upright = true; _intro.OffsetRight = 632; _parts.OffsetTop = 196; _parts.OffsetRight = 632; _told.AnchorLeft = _told.AnchorRight = 0; _told.OffsetLeft = 120; _told.OffsetRight = 540; _told.OffsetTop = 690; _told.OffsetBottom = 1000;
        Take.AnchorLeft = Take.AnchorRight = 0; Take.OffsetLeft = 120; Take.OffsetRight = 540; Take.OffsetTop = -118; Take.OffsetBottom = -76; Lay($"form:{_form}");
    }
    internal bool Upright { get; private set; }
    private Label _intro = null!;

    private string Say(string key, params object[] with) => Ui.Word(_content, $"will.{key}", with);
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }
    public void Close() => Closed?.Invoke();
    public void Turn() => Turned?.Invoke();

    private void Lay(string focus)
    {
        foreach (var old in _parts.GetChildren()) { _parts.RemoveChild(old); old.QueueFree(); } Open.Clear(); var will = _content.Will;
        _parts.AddChild(Ui.Header(Say("forms"), Hud.Gold)); _parts.AddChild(Grid(will.Forms.Keys.Select(f => Part("form", f, _form == f, will.Forms[f].Rank, () => _form = f))));
        _parts.AddChild(Ui.Header(Say("intents", will.PowerByIntents.Length), Hud.Gold)); _parts.AddChild(Grid(will.Intents.Keys.Select(i => Part("intent", i, _intents.Contains(i), 1, () =>
        {
            if (!_intents.Remove(i)) { if (_intents.Count == will.PowerByIntents.Length) _intents.RemoveAt(0); _intents.Add(i); } else if (_intents.Count == 0) _intents.Add(i);   // one always stays
        }))));
        Open[focus].GrabFocus(); Tell();
    }

    private GridContainer Grid(IEnumerable<Button> parts) { var g = new GridContainer { Columns = Upright ? 3 : 4, MouseFilter = Control.MouseFilterEnum.Ignore }; g.AddThemeConstantOverride("h_separation", 10); g.AddThemeConstantOverride("v_separation", 10); foreach (var p in parts) g.AddChild(p); return g; }

    /// <summary>One form or intent. A chosen one has a check mark and a thick edge, so color isn't all there is.</summary>
    private Button Part(string kind, string id, bool chosen, int rank, Action pressed)
    {
        var may = _fight.Arts.Rank >= rank; var favored = kind == "intent" && _content.Will.Favored.GetValueOrDefault(_fight.WillFamily)?.Contains(id) == true;
        var name = Hud.Text(Hud.Title, 18, chosen ? Hud.Gold : may ? Hud.Ink : Hud.Dim); name.Text = (chosen ? "✓ " : "") + _content.Name(kind == "form" ? "form_of_will" : "intent", id);
        var sub = Hud.Text(Hud.Strong, 12, may ? favored ? Done : Hud.Dim : Warn); sub.Text = !may ? Say("needs_rank", rank) : favored ? Say("favored") : Say($"{kind}_short.{id}");
        var words = Hud.Stack<VBoxContainer>(0, name, sub); words.Alignment = BoxContainer.AlignmentMode.Center; var b = new Button { CustomMinimumSize = new Vector2(180, 62), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(chosen ? new Color("2c2612") : Panel, chosen ? Hud.Gold : Edge, 10, 14, 6, chosen ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 12); b.Pressed += () => { pressed(); Lay($"{kind}:{id}"); }; return Open[$"{kind}:{id}"] = b;
    }

    private void Tell()
    {
        foreach (var old in _told.GetChildren()) { _told.RemoveChild(old); old.QueueFree(); }
        var t = Made; var plan = _fight.PlanOf(t); var may = _fight.MayTry(t); var known = _fight.Life.Skills.ContainsKey(t.Id); var trying = _fight.Trying == t.Id; var landed = _fight.TimesLanded(t.Id); var need = _content.Will.SavedAfter;
        Label Line(string words, Color ink, int size = 14) { var l = Ui.Para(words, ink, size); l.CustomMinimumSize = new Vector2(380, 0); return l; }
        var name = Ui.Centered(Hud.Title, 24, Hud.Ink); name.Text = _content.Name("skill", t.Id); name.CustomMinimumSize = new Vector2(380, 0);
        var stance = plan.WillPerSecond > 0; var facts = Hud.Text(Hud.Strong, 13, Hud.Gold); facts.Text = stance ? Say("price_second", $"{plan.WillPerSecond:0.#}") : $"{Say("price", $"{Math.Ceiling(plan.Will):0}")}     {Say("power", $"{plan.Power:0.#}")}";
        var words = Hud.Stack<VBoxContainer>(11, name, facts, Line(_fight.Arts.Knows(t) ? WillWords.What(_content, plan) : Say("unknown"), new Color("c3cadb")));
        if (_content.Will.Favors(_fight.WillFamily, t)) words.AddChild(Line(Say("cheaper"), Done, 13));
        if (_fight.Arts.Divided) words.AddChild(Line(Say("divided"), Warn, 13));
        words.AddChild(Line(may == WillUse.NoBody ? Say("no_body") : may == WillUse.Rank ? Say("needs_rank", _content.Will.RankFor(t)) : known ? Say("known") : trying ? Say("trying", landed, need) : landed > 0 ? Say("landed", landed, need) : Say("press"), may != WillUse.Ready ? Warn : known ? Done : Hud.Gold, 13));
        if (known) words.AddChild(Line(Ui.Mastery(_content, _fight.Life, t.Id), Hud.Gold, 13));
        var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; card.AddThemeStyleboxOverride("panel", Ui.Box(known ? new Color("14251e") : Panel, known ? Done with { A = 0.7f } : trying ? Hud.Gold : Edge, 12, 15, 18, trying ? 2 : 1)); card.AddChild(words); _told.AddChild(card); card.Size = new Vector2(420, 0);
        Take.Text = Say(trying ? "stop" : "take"); Take.Disabled = may != WillUse.Ready || known;
    }
}
