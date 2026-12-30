using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The Drift, between two lives: the Chronicle tells the life just ended, the soul picks what to carry, and a new body is drawn. Laid out as in the UI mockups.
/// <see cref="SoulInTheDrift"/> decides every number; this shows them.
/// </summary>
public partial class DriftScreen : CanvasLayer
{
    private const float LineSeconds = 1.1f, DrawSeconds = 4.2f;
    private ContentSet _content = null!;
    private SoulInTheDrift _soul = null!;
    private Random _chance = null!;
    private Func<DayPart> _outside = null!;
    private Label? _when;
    private ShaderMaterial _sky = null!;
    private ColorRect _back = null!, _veil = null!;
    private Control _board = null!, _born = null!;
    private Label _left = null!, _tilt = null!, _drawing = null!, _name = null!;
    private Control _bornText = null!, _sides = null!, _death = null!, _right = null!;
    private Button _reborn = null!, _wake = null!;
    private readonly List<Label> _eulogy = [];
    private readonly List<Card> _cards = [];
    private readonly List<(ColorRect Bar, Label Percent)> _odds = [];
    private float _age, _draw = -1, _waking = -1;
    private int _shown = -1;
    private bool _light;   // whether the soul light look is on
    private BirthrightCards? _birthrights;

    private BirthrightDeal? _deal;
    /// <summary>The birthright an echo kept that does nothing for the new body.</summary>
    private string? _letGo;

    /// <summary>A server draws: it hears of every choice through <see cref="Changed"/> and of the wish to be born through <see cref="Asked"/>. What it drew comes back with <see cref="Show"/>.</summary>
    public bool Elsewhere { get; init; }
    /// <summary>An imprint was chosen or put back.</summary>
    public event Action<Imprint>? Changed;
    /// <summary>The soul wants to be born, and the server has to draw.</summary>
    public event Action? Asked;
    /// <summary>Whether that has been asked.</summary>
    public bool Asking { get; private set; }
    /// <summary>The next life, once it has been drawn.</summary>
    public LifeState? Reborn { get; private set; }
    public bool CanWake => _draw >= DrawSeconds && (_deal is null || _birthrights?.Choice is not null);
    internal BirthrightCards? Birthrights => _birthrights;
    public event Action<LifeState>? Woken;
    /// <summary>The next body is about to be drawn. Whoever saves the game does it now, before anyone sees it.</summary>
    public event Action<SoulInTheDrift>? Drawing;
    internal int Chosen => _soul.Offers.Count(o => o.Chosen);
    internal Button FirstCard => _cards[0];
    internal SoulInTheDrift Soul => _soul;

    public void Setup(ContentSet content, SoulInTheDrift soul, Random chance, Func<DayPart> outside, bool light = false)
    {
        _content = content; _light = light; _soul = soul; _chance = chance; _outside = outside; Layer = 5;
        _back = Ui.Fill(this, new ColorRect { Material = _sky = Look.Of("drift") });
        BuildBoard(); BuildBirth();
        _veil = Ui.Fill(this, new ColorRect { Color = new Color("05070d"), MouseFilter = Control.MouseFilterEnum.Ignore });
        Refresh(); Step(0);
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"drift.{key}", with);
    private string Tag(string tag) => _content.Name("tag", tag);

    // ---- every frame -------------------------------------------------------------

    public void Step(float dt)
    {
        _age += dt; var size = _back.Size; _sky.SetShaderParameter("ratio", size.X / Math.Max(1, size.Y));
        for (var i = 0; i < _eulogy.Count; i++) _eulogy[i].Modulate = new Color(1, 1, 1, Mathf.Clamp((_age - 0.8f - i * LineSeconds) * 1.4f, 0, 1));
        // The story comes first. What it left behind follows, and then the choices.
        var told = Told;
        Appear(_death, told); Appear(_sides, told + 0.6f); Appear(_right, told + 0.6f); Appear(_reborn, told + 1.0f);
        if (_age - dt < told + 1.0f && _age >= told + 1.0f) _reborn.GrabFocus();

        if (_draw >= 0) StepDraw(dt);
        if (_waking >= 0) _waking += dt;
        _veil.Color = _veil.Color with { A = Mathf.Clamp(Math.Max(1 - _age * 0.9f, _waking), 0, 1) };
        if (_waking >= 1.05f) { _waking = -1; Woken?.Invoke(Reborn!); }
    }

    private void Appear(Control c, float at) { var a = Mathf.Clamp((_age - at) * 1.6f, 0, 1); c.Modulate = new Color(1, 1, 1, a); c.Visible = true; c.ProcessMode = a < 1 ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit; }

    /// <summary>The age at which the last line of the story has begun.</summary>
    private float Told => 0.8f + _eulogy.Count * LineSeconds;
    internal bool Telling => _draw < 0 && _age < Told;

    /// <summary>A press skips to the end of the telling, for a soul that has heard enough. It is taken before the controls see it: the sky behind them, and panels not yet shown, would swallow a click.</summary>
    public override void _Input(InputEvent e)
    {
        if (!Telling || e is not (InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, Echo: false } or InputEventJoypadButton { Pressed: true })) return;
        _age = Told; GetViewport().SetInputAsHandled();
    }

    // ---- choosing ------------------------------------------------------------------

    private void Refresh()
    {
        foreach (var (card, offer) in _cards.Zip(_soul.Offers)) card.Show(this, offer);
        _left.Text = $"{_soul.EssenceLeft:0}";
        foreach (var ((bar, percent), (_, chance)) in _odds.Zip(_soul.Odds)) { bar.CustomMinimumSize = new Vector2(130 * (float)chance, 6); bar.Size = bar.CustomMinimumSize; percent.Text = $"{chance * 100:0}%"; }
        List<string> tilts = [];
        if (_soul.Influence is not null) tilts.Add(Say("tilt.influence"));
        if (_soul.Pool.Any(r => Karma(r, _soul.Soul.Mercy, 0) > 1)) tilts.Add(Say("tilt.mercy"));
        if (_soul.Pool.Any(r => Karma(r, 0, _soul.Soul.Cruelty) > 1)) tilts.Add(Say("tilt.cruelty"));
        _tilt.Text = tilts.Count == 0 ? Say("tilt.none") : Say("tilt.some", tilts.Aggregate((a, b) => Say("tilt.and", a, b)));
    }

    private double Karma(RaceDef r, double mercy, double cruelty) => Pvp.RaceWeight(_content.Config, r.Category, mercy, cruelty);

    /// <summary>For the test bot: take the first imprint that can be had.</summary>
    public void ChooseFirst() { if (!Asking && _soul.Offers.FirstOrDefault(o => !o.Chosen && o.Refusal == Refusal.None) is { } o) Choose(o.Imprint); }

    private void Choose(Imprint i) { if (Asking || !_soul.Toggle(i)) return; Changed?.Invoke(i); Refresh(); }

    /// <summary>For filming only: a chance that makes the draw land on this race.</summary>
    internal void DrawFor(string race) { for (var seed = 0; seed < 10000; seed++) if (SoulEngine.DrawRace(_content, _soul.Soul, new Random(seed), true, _soul.Pool).Id == race) { _chance = new Random(seed); return; } throw new ArgumentException($"The Drift can't draw {race} here."); }

    public void BeReborn()
    {
        if (Reborn is not null || Asking) return;
        if (Elsewhere) { Asking = true; _reborn.Disabled = true; Asked?.Invoke(); return; }
        Drawing?.Invoke(_soul); Born(_soul.BeReborn(_chance, _soul.Life.ClockMinutes));
    }

    /// <summary>Back to the body that was drawn before the game closed. It is the same one, so the wheel doesn't turn again.</summary>
    public void Again(byte[] drawn) { Born(SavedDraw.Again(_content, drawn, _soul, (SavedLuck)_chance, _soul.Life.ClockMinutes)); _draw = DrawSeconds - 0.01f; }

    /// <summary>What the server has drawn. Whoever saw it before the game was closed isn't shown the wheel again.</summary>
    public void Show(LifeState next, BirthrightDeal? deal, string? letGo) { if (Reborn is not null) return; var again = !Asking; Asking = true; Born(next, deal, letGo); if (again) _draw = DrawSeconds - 0.01f; }

    private void Born(LifeState next, BirthrightDeal? deal = null, string? letGo = null)
    {
        (_deal, _letGo) = Elsewhere ? (deal, letGo) : (_soul.Deal, _soul.LetGo);
        Reborn = next; _draw = 0;
        _board.ProcessMode = ProcessModeEnum.Disabled; _born.Visible = true; FillBirth(Reborn);
    }

    public void Wake()
    {
        if (!CanWake || _waking >= 0) return;
        if (!Elsewhere && _birthrights?.Choice is { } choice) _soul.Hold(choice);
        _waking = 0;
    }

    /// <summary>For the test bot: take one of the birthrights, a different one each time.</summary>
    public void PickBirthright() { if (_draw >= DrawSeconds && _birthrights is { Choice: null }) _birthrights.Pick(_deal!.Options[_soul.Soul.Lives % _deal.Options.Count].Birthright.Id); }

    // ---- drawing the body ------------------------------------------------------------

    private void StepDraw(float dt)
    {
        var before = _draw; _draw += dt; var t = Mathf.Clamp(_draw / DrawSeconds, 0, 1);
        _board.Modulate = new Color(1, 1, 1, Mathf.Clamp(1 - _draw * 1.6f, 0, 1)); _board.Visible = _draw < 0.7f;
        _born.Modulate = new Color(1, 1, 1, Mathf.Clamp((_draw - 0.5f) * 1.6f, 0, 1));
        _sky.SetShaderParameter("glow", _draw < DrawSeconds ? t * t * 0.85f : 0.42f + 0.43f * Mathf.Exp(-(_draw - DrawSeconds) * 2.2f));
        var landed = _draw >= DrawSeconds;
        // The names turn like a slowing wheel and stop on the body that was drawn.
        var turn = (int)(22 * (1 - Mathf.Pow(1 - t, 2.6f))); var pool = _soul.Pool;
        if (landed) _name.Text = _content.Name("race", Reborn!.Race.Id);
        else if (turn != _shown) { _shown = turn; _name.Text = _content.Name("race", pool[turn % pool.Count].Id); }
        _name.Modulate = landed ? Hud.Gold : new Color(1, 1, 1, 0.55f);
        _name.PivotOffset = _name.Size / 2; _name.Scale = Vector2.One * (landed ? 1 + 0.22f * Mathf.Exp(-(_draw - DrawSeconds) * 6) : 0.86f);
        _drawing.Text = Say(landed ? "you_are" : "drawing");
        _bornText.Modulate = new Color(1, 1, 1, Mathf.Clamp((_draw - DrawSeconds - 0.3f) * 1.8f, 0, 1)); _bornText.ProcessMode = landed ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
        if (landed) TellTheHour();
        if (landed && before < DrawSeconds) (_birthrights?.Cards[0] ?? _wake).GrabFocus();
    }

    // ---- building --------------------------------------------------------------------

    /// <summary>For filming an upright video, which has no room for three columns: the story on top, the choices and the odds below it, and nothing at the left.</summary>
    internal void MakeUpright()
    {
        _sides.GetParent().RemoveChild(_sides); TreeExiting += _sides.QueueFree;
        _right.GetParent().RemoveChild(_right); _right.SizeFlagsVertical = Control.SizeFlags.ExpandFill; _board.AddChild(_right); _board.MoveChild(_right, 2);
    }

    private void BuildBoard()
    {
        var life = _soul.Life; var record = _soul.Soul; var race = Evolution.Name(life); var region = Areas.NameOf(_content, life.CurrentRegion);
        var number = Hud.Text(Hud.Body, 13, Hud.Dim); number.Text = Say("life", record.Lives); number.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; number.HorizontalAlignment = HorizontalAlignment.Right;
        var top = Hud.Stack<HBoxContainer>(0, Ui.Header(Ui.Word(_content, "drift"), Hud.Dim, 6), number);

        // Left: what goes on, and what doesn't.
        var skills = life.Skills.Count == 0 ? Say("none") : string.Join(", ", life.Skills.Keys.Select(s => _content.Name("skill", s)));
        var left = Hud.Stack<VBoxContainer>(14,
            Ui.Panel(Ui.Header(Say("keeps"), Hud.Dim), Row(Say("depth"), $"{record.Depth}"), Row(Say("codex"), $"+{_soul.NewInCodex}"), Row(Say("lives"), $"{record.Lives}"), Row(Say("essence_earned"), $"+{_soul.Earned:0}")),
            Ui.Panel(Ui.Header(Say("left"), Hud.Dim), Ui.Para(Say("left_level", life.LifeLevel), new Color("c3cadb"), 13), Ui.Para(Say("left_skills", skills), new Color("c3cadb"), 13), Ui.Para(Say("left_gear"), new Color("c3cadb"), 13)));
        // Where the soul itself is known by now, for good or ill, the strongest first.
        if (record.Legacy.Where(l => Math.Abs(l.Value) >= 1).OrderByDescending(l => Math.Abs(l.Value)).ThenBy(l => l.Key, StringComparer.Ordinal).Take(3).ToList() is { Count: > 0 } known)
            left.AddChild(Ui.Panel([Ui.Header(Say("known"), Hud.Dim), .. known.Select(l => Row(_content.Name("faction", l.Key), Main.Standing.Number(Math.Round(l.Value))))]));
        if (_light) left.AddChild(SoulAura.Panel(_content, SoulLight.Of(_content, record, null)));
        if (_soul.FirstDeath) left.AddChild(Ui.Panel(Ui.Para(Say("lesson"), new Color("cfe0ff"), 13)));
        var gone = left.GetChild(1).GetChild(0);
        if (life.Titles.Count > 0) { var titles = Ui.Para(Say("left_titles", string.Join(", ", life.Titles.Select(t => _content.Name("title", t)))), new Color("c3cadb"), 13); gone.AddChild(titles); gone.MoveChild(titles, 3); }
        if (life.Birthright is { } born) { var held = Ui.Para(Say("left_birthright", _content.Name("birthright", born.Id)), new Color("c3cadb"), 13); gone.AddChild(held); gone.MoveChild(held, 3); }
        left.CustomMinimumSize = new Vector2(250, 0); _sides = left;

        // Middle: the eulogy and the mark the death left.
        var title = Ui.Centered(Hud.Title, 36, Hud.Ink); title.Text = Say("title", race, region);
        var line = Ui.Centered(Hud.Body, 13, Hud.Dim); line.Text = Ui.Word(_content, "life_line", race, life.LifeLevel, Eulogy.TimeLived(_content, life.PlayMinutes));
        var middle = Hud.Stack<VBoxContainer>(8, title, line, Gap(8)); middle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (var told in Eulogy.Tell(_content, life, _soul.KilledBy, _soul.EndedBy)) { var l = Ui.Centered(Hud.Title, 19, new Color("dde3f0")); l.Text = told; _eulogy.Add(l); middle.AddChild(l); }
        middle.AddChild(Gap(4)); middle.AddChild(Ui.Header(Ui.Word(_content, "chronicle"), Hud.Gold, 2)); middle.AddChild(Gap(8));
        middle.AddChild(_death = DeathCard());

        // Right: Essence, imprints and the draw.
        _left = Hud.Text(Hud.Strong, 21, Hud.Gold); var of = Hud.Text(Hud.Body, 13, Hud.Dim); of.Text = Say("essence_left", record.EssenceBank); of.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var head = Ui.Header(Say("essence"), Hud.Dim); head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var list = Hud.Stack<VBoxContainer>(6); list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        foreach (var offer in _soul.Offers) { var card = new Card(); card.Pressed += () => Choose(offer.Imprint); _cards.Add(card); list.AddChild(card); }
        var room = new MarginContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", side == "right" ? 10 : 4); room.AddChild(list);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true }; scroll.AddChild(room);
        var essence = Ui.Panel(Hud.Stack<HBoxContainer>(0, head, _left, of)); var inside = essence.GetChild<VBoxContainer>(0);
        if (_soul.FirstDeath) inside.AddChild(Ui.Para(Say("gift"), Hud.Gold, 13));
        inside.AddChild(scroll); essence.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var odds = Ui.Panel(Ui.Header(Say("odds"), Hud.Dim));
        foreach (var (drawn, _) in _soul.Odds)
        {
            var name = Hud.Text(Hud.Body, 13, new Color("c3cadb")); name.Text = _content.Name("race", drawn.Id); name.CustomMinimumSize = new Vector2(80, 0);
            var track = new ColorRect { Color = new Color("1c2338"), CustomMinimumSize = new Vector2(130, 6), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; var bar = new ColorRect { Color = new Color("9fb6d8"), MouseFilter = Control.MouseFilterEnum.Ignore }; track.AddChild(bar);
            var percent = Hud.Text(Hud.Body, 13, Hud.Dim); percent.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; percent.HorizontalAlignment = HorizontalAlignment.Right;
            odds.GetChild(0).AddChild(Hud.Stack<HBoxContainer>(8, name, track, percent)); _odds.Add((bar, percent));
        }
        odds.GetChild(0).AddChild(_tilt = Ui.Para("", Hud.Dim, 12));
        _right = Hud.Stack<VBoxContainer>(12, essence, odds); _right.CustomMinimumSize = new Vector2(320, 0);

        var columns = Hud.Stack<HBoxContainer>(28, left, middle, _right); columns.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _reborn = Ui.Button(Say("reborn"), true, BeReborn); _reborn.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        _board = Ui.Fill(this, Hud.Stack<VBoxContainer>(18, top, columns, _reborn), 34);
    }

    private static Control Gap(float height) => new() { CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore };

    private static HBoxContainer Row(string name, string value)
    {
        var n = Hud.Text(Hud.Body, 13, Hud.Ink); n.Text = name; n.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var v = Hud.Text(Hud.Strong, 13, Hud.Ink); v.Text = value; return Hud.Stack<HBoxContainer>(6, n, v);
    }

    /// <summary>How the life ended became part of the soul. Empty after a peaceful passing.</summary>
    private Control DeathCard()
    {
        if (_soul.Death is not { } death) return Gap(0);
        var killer = _content.Name("creature", death.Killer); var name = death.Skill is { } s ? _content.Name("skill", s) : Tag(death.Tag!);
        var title = Hud.Text(Hud.Strong, 15, new Color("e6dcff")); title.Text = Say("imprint", name);
        var what = Ui.Para(Say(death.Skill is null ? "imprint_tag" : "imprint_skill", killer, name), new Color("c3cadb"), 13); what.CustomMinimumSize = new Vector2(380, 0);
        var gem = new Panel { CustomMinimumSize = new Vector2(36, 36), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; gem.AddThemeStyleboxOverride("panel", Ui.Box(new Color("9b7bd4"), new Color("d9c8ff"), 18, 0, 0, 2));
        var card = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; card.AddThemeStyleboxOverride("panel", Ui.Box(new Color("17122a") with { A = 0.94f }, new Color("6a55a8"), 12, 18, 14));
        card.AddChild(Hud.Stack<HBoxContainer>(14, gem, Hud.Stack<VBoxContainer>(2, title, what)));
        return card;
    }

    private void BuildBirth()
    {
        _drawing = Ui.Centered(Hud.Body, 16, Hud.Dim); _name = Ui.Centered(Hud.Title, 64, Colors.White); _name.CustomMinimumSize = new Vector2(700, 84);
        _bornText = Hud.Stack<VBoxContainer>(12); _bornText.Modulate = Colors.Transparent;
        var all = Hud.Stack<VBoxContainer>(10, _drawing, _name, _bornText); all.Alignment = BoxContainer.AlignmentMode.Center;
        _born = Ui.Fill(this, new CenterContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore }); _born.AddChild(all);
    }

    private void FillBirth(LifeState next)
    {
        Label Line(string text, Color color, int size = 15) { var l = Ui.Centered(Hud.Body, size, color); l.Text = text; l.CustomMinimumSize = new Vector2(620, 0); _bornText.AddChild(l); return l; }
        var (traits, notes) = Body.Tell(_content, next.Race);
        Line(traits, new Color("c3cadb"));
        var carried = next.Skills.Keys.Select(s => _content.Name("skill", s)).Concat(next.Current.Keys.Select(t => Say("affinity", Tag(t)))).ToList();
        Line(carried.Count == 0 ? Say("carried_none") : Say("carried", string.Join(", ", carried)), Hud.Gold);
        _when = Line("", Hud.Dim); TellTheHour();
        Line(notes, new Color("b9a4ff"), 13);
        if (_letGo is { } gone) Line(Ui.Word(_content, "birth.let_go", _content.Name("birthright", gone), _content.Config.Assumed.Birthrights.EchoCost), Hud.Gold);
        if (_deal is { } deal) _bornText.AddChild(_birthrights = new BirthrightCards(_content, deal, firstLife: false));
        else if (next.Birthright is { } kept) Line(Ui.Word(_content, "birth.echo", _content.Name("birthright", kept.Id)), Hud.Gold);
        _wake = Ui.Button(Say("wake"), true, Wake); _wake.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _bornText.AddChild(_wake);
        if (_birthrights is null) return;
        _wake.Disabled = true; _wake.Modulate = new Color(1, 1, 1, 0.4f); _birthrights.Picked += () => { _wake.Disabled = false; _wake.Modulate = Colors.White; _wake.GrabFocus(); };
    }

    /// <summary>The world went on while the soul was away, so this says when it will really wake.</summary>
    private void TellTheHour() { if (_when is not null) _when.Text = Say("turning", Ui.Word(_content, $"day.{_outside().ToString().ToLowerInvariant()}"), Areas.NameOf(_content, _soul.Life.CurrentRegion)); }

    // ---- one imprint -------------------------------------------------------------------

    private sealed partial class Card : Button
    {
        private readonly Label _what = Hud.Text(Hud.Strong, 13, Colors.White), _detail = Hud.Text(Hud.Body, 12, Hud.Dim), _cost = Hud.Text(Hud.Strong, 13, Colors.White);

        public Card()
        {
            CustomMinimumSize = new Vector2(0, 50); MouseDefaultCursorShape = CursorShape.PointingHand; SizeFlagsHorizontal = SizeFlags.ExpandFill; AddThemeStyleboxOverride("focus", Ui.Ring(8));
            var words = Hud.Stack<VBoxContainer>(0, _what, _detail); words.SizeFlagsHorizontal = SizeFlags.ExpandFill; words.Alignment = BoxContainer.AlignmentMode.Center; _cost.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            var row = Ui.Fill(this, Hud.Stack<HBoxContainer>(8, words, _cost)); row.OffsetLeft = 12; row.OffsetRight = -12;
        }

        public void Show(DriftScreen of, Offer o)
        {
            var key = o.Imprint.Kind switch { ImprintKind.SkillEcho => "echo", ImprintKind.AffinityMemory => "memory", ImprintKind.RaceInfluence => "influence", ImprintKind.BirthrightEcho => "birthright_echo", ImprintKind.TitleInheritance => "title_keep", _ => "depth_offer" };
            var name = o.Imprint.Kind switch { ImprintKind.SkillEcho => of._content.Name("skill", o.Imprint.Id), ImprintKind.AffinityMemory => of.Tag(o.Imprint.Id), ImprintKind.RaceInfluence => of._content.Name("category", o.Imprint.Id), ImprintKind.BirthrightEcho => of._content.Name("birthright", o.Imprint.Id), ImprintKind.TitleInheritance => of._content.Name("title", o.Imprint.Id), _ => "" };
            _what.Text = of.Say(key, name);
            _detail.Text = o.Refusal switch { Refusal.TooCostly => of.Say("too_costly"), Refusal.TierTaken => of.Say("tier_taken"), Refusal.OneInfluence => of.Say("one_influence"), Refusal.DepthFull => of.Say("depth_full"), Refusal.NotTwice => of.Say("not_twice"), Refusal.OneTitle => of.Say("one_title"), _ => of.Say($"{key}.detail", name) };
            _cost.Text = o.Free ? of.Say("free") : $"{o.Cost:0}";
            var shut = o.Refusal != Refusal.None; _what.Modulate = _cost.Modulate = o.Chosen ? new Color("f2d9a6") : shut ? new Color("8791ab") : Hud.Ink;
            var fill = o.Chosen ? new Color("2a2414") : new Color("0b0f1a"); var edge = o.Chosen ? Hud.Gold : new Color("26304c");
            foreach (var state in new[] { "normal", "pressed" }) AddThemeStyleboxOverride(state, Ui.Box(fill, edge, 8, 10, 8));
            AddThemeStyleboxOverride("hover", Ui.Box(shut ? fill : fill.Lightened(0.06f), shut ? edge : Hud.Gold, 8, 10, 8));
        }
    }
}
