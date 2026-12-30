using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Before a soul's first life: the Chronicle asks three questions about a life it barely remembers, then the player picks a body and a birthright. <see cref="FirstBirth"/> decides what is dealt.</summary>
public partial class FirstBirthScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private FirstBirth _birth = null!;
    private Random _chance = null!;
    private ShaderMaterial _sky = null!;
    private ColorRect _back = null!, _veil = null!;
    private CenterContainer _room = null!;
    private Control _page = null!;
    private BirthrightCards? _cards;
    private Button? _begin;
    private float _age, _pageAge, _waking = -1;
    private int _at;

    public event Action<LifeState>? Born;
    /// <summary>The birthrights are about to be dealt, for this race. Whoever saves the game does it now, before anyone sees them.</summary>
    public event Action<FirstBirth, string>? Dealing;
    /// <summary>A server deals the birthrights: it hears of the wish through <see cref="Dealing"/>, and what it dealt comes back with <see cref="Show"/>.</summary>
    public bool Elsewhere { get; init; }
    /// <summary>The buttons that choose something on this page, in order.</summary>
    internal IReadOnlyList<Button> Choices { get; private set; } = [];
    internal Button? Begin => _begin;
    internal BirthrightDeal? Dealt => _birth.Deal;
    internal int Page => _at;

    public void Setup(ContentSet content, SoulRecord soul, Random chance)
    {
        _content = content; _birth = new FirstBirth(content, soul); _chance = chance; Layer = 5;
        _back = Ui.Fill(this, new ColorRect { Material = _sky = Look.Of("drift") });
        _room = Ui.Fill(this, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        _veil = Ui.Fill(this, new ColorRect { Color = new Color("05070d"), MouseFilter = Control.MouseFilterEnum.Ignore });
        Turn(0); Step(0);
    }

    /// <summary>Back to the cards that were dealt before the game closed. They are the same ones.</summary>
    public void Again(byte[] dealt) { SavedDraw.Again(_content, dealt, _birth, (SavedLuck)_chance); Turn(_birth.Questions.Count + 1); }

    /// <summary>What the server has dealt, now or before the game was closed.</summary>
    public void Show(Dealt dealt) { if (_birth.Deal is not null) return; _birth.Shown(dealt.Race, dealt.For(_content)); Turn(_birth.Questions.Count + 1); }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"birth.{key}", with);

    public void Step(float dt)
    {
        _age += dt; _pageAge += dt; if (_waking >= 0) _waking += dt;
        var size = _back.Size; _sky.SetShaderParameter("ratio", size.X / Math.Max(1, size.Y)); _sky.SetShaderParameter("glow", 0.10f + 0.09f * _at);
        _page.Modulate = new Color(1, 1, 1, Mathf.Clamp(_pageAge * 2.5f, 0, 1));
        _veil.Color = _veil.Color with { A = Mathf.Clamp(Math.Max(1 - _age * 0.8f, _waking), 0, 1) };
        if (_waking >= 1.05f) { _waking = -1; Born?.Invoke(_birth.BeBorn(_cards!.Choice!, 0)); }
    }

    /// <summary>Show a page: the questions come first, then the body, then the birthright.</summary>
    private void Turn(int page)
    {
        _page?.QueueFree(); _at = page; _pageAge = 0;
        var asked = page < _birth.Questions.Count; var all = Hud.Stack<VBoxContainer>(14); all.Alignment = BoxContainer.AlignmentMode.Center; _page = all; _room.AddChild(all);
        all.AddChild(Ui.Header(Say("heading"), Hud.Gold, 5));
        if (asked) Ask(all, _birth.Questions[page]); else if (page == _birth.Questions.Count) AskRace(all); else Deal(all);
        // A birthright, once dealt, can't be dealt again; everything before that can be changed.
        if (page > 0 && _birth.Deal is null) { var back = Ui.Button(Say("back"), false, () => Turn(page - 1)); back.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; all.AddChild(back); }
        Choices[0].GrabFocus();
    }

    private Label Line(Control on, Font font, int size, Color color, string text) { var l = Ui.Centered(font, size, color); l.Text = text; l.CustomMinimumSize = new Vector2(760, 0); on.AddChild(l); return l; }

    private void Ask(Control all, SoulQuestion q)
    {
        if (_at == 0) Line(all, Hud.Title, 22, new Color("dde3f0"), Say("intro"));
        Line(all, Hud.Body, 13, Hud.Dim, $"{Say("question", _at + 1, _birth.Questions.Count)} · {Say("there_is_no_wrong")}");
        Line(all, Hud.Title, 34, Hud.Ink, _content.Strings[$"question.{q.Id}"]);
        Lay(all, q.Answers.Select(a =>
        {
            string Group(string g) => _content.Name("birthright_group", g); var empty = a.Groups.Where(g => !_birth.CanBeDealt(g)).ToList();
            return (_content.Strings[$"question.{q.Id}.{a.Id}"], Say("leans", Join(a.Groups.Select(Group))), empty.Count == 0 ? "" : Say(empty.Count == 1 ? "not_yet" : "not_yet_both", Join(empty.Select(Group))), (Action)(() => { _birth.Answer(q.Id, a.Id); Turn(_at + 1); }));
        }));
    }

    private string Join(IEnumerable<string> names) => names.Aggregate((a, b) => Say("and", a, b));

    private void AskRace(Control all)
    {
        Line(all, Hud.Title, 34, Hud.Ink, Say("race")); Line(all, Hud.Body, 13, Hud.Dim, Say("race_note"));
        Lay(all, _birth.Races.Select(r =>
        {
            var (traits, notes) = Body.Tell(_content, r);
            return (_content.Name("race", r.Id), traits, notes, (Action)(() => { Dealing?.Invoke(_birth, r.Id); if (Elsewhere) { foreach (var b in Choices) b.Disabled = true; return; } _birth.ChooseRace(r.Id, _chance); Turn(_at + 1); }));
        }), 196);
    }

    private void Deal(Control all)
    {
        all.AddChild(_cards = new BirthrightCards(_content, _birth.Deal!, firstLife: true)); Choices = _cards.Cards;
        _begin = Ui.Button(Ui.Word(_content, "drift.wake"), true, () => { if (_cards.Choice is not null && _waking < 0) _waking = 0; }); _begin.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _begin.Disabled = true; _begin.Modulate = new Color(1, 1, 1, 0.4f); all.AddChild(_begin);
        _cards.Picked += () => { _begin.Disabled = false; _begin.Modulate = Colors.White; _begin.GrabFocus(); };
    }

    /// <summary>Two rows of big buttons, each with a name, a line and a note.</summary>
    private void Lay(Control all, IEnumerable<(string Name, string Line, string Note, Action Pick)> choices, float tall = 0)
    {
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 16); grid.AddThemeConstantOverride("v_separation", 14); var made = new List<Button>();
        foreach (var (name, line, note, pick) in choices)
        {
            var b = new Button { CustomMinimumSize = new Vector2(400, tall > 0 ? tall : note == "" ? 92 : 112), MouseDefaultCursorShape = Control.CursorShape.PointingHand }; var fill = new Color("0e1322") with { A = 0.92f };
            foreach (var state in new[] { "normal", "pressed" }) b.AddThemeStyleboxOverride(state, Ui.Box(fill, new Color("3a4566"), 12, 0, 0));
            b.AddThemeStyleboxOverride("hover", Ui.Box(fill.Lightened(0.06f), Hud.Gold, 12, 0, 0)); b.AddThemeStyleboxOverride("focus", Ui.Ring(12));
            var title = Hud.Text(Hud.Title, 21, Hud.Ink); title.Text = name; var words = Hud.Stack<VBoxContainer>(3, title, Ui.Para(line, new Color("c3cadb"), 13)); if (note != "") words.AddChild(Ui.Para(note, Hud.Dim, 12));
            words.Alignment = BoxContainer.AlignmentMode.Center; Ui.Fill(b, words); words.OffsetLeft = 20; words.OffsetRight = -20; words.OffsetTop = 6; words.OffsetBottom = -6; Ui.Grow(b, words, 12);
            b.Pressed += pick; made.Add(b); grid.AddChild(b);
        }
        all.AddChild(grid); Choices = made;
    }
}
