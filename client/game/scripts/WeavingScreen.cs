using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The spells a beginner can weave, what goes into each one, and the choice of which to learn. The world waits while it is open. <see cref="LiveCombat"/> decides what is true; this only shows it.</summary>
public partial class WeavingScreen : CanvasLayer
{
    private static readonly Color Panel = new("121828"), Edge = new("26304c"), Done = new("8fe0a4");
    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Control _all = null!;
    private float _age;

    public event Action<string>? Chosen;
    public event Action? Closed;
    /// <summary>To the page for techniques.</summary>
    public event Action? Turned;
    internal Button Other { get; private set; } = null!;
    public void Turn() => Turned?.Invoke();
    private Control _told = null!;
    /// <summary>What is said about the rank, for the tests.</summary>
    internal string Where { get; private set; } = "";
    /// <summary>Every spell on the page, also those that are known, being learned or still out of reach.</summary>
    internal Dictionary<string, Button> Pieces { get; } = [];
    /// <summary>What is said about the chosen spell, for the tests.</summary>
    internal string Told => string.Join(" | ", _told.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text));
    /// <summary>The buttons that take up a spell, by its id.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back { get; private set; } = null!;

    public void Setup(ContentSet content, LiveCombat fight)
    {
        _content = content; _fight = fight; Layer = 4; var life = fight.Life;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var rank = LifeEngine.Rank(life, "magic"); var where = Hud.Text(Hud.Body, 14, Hud.Dim); where.Text = Say("rank", rank, Say($"rank_name.{rank}")) + Ui.TowardRank(content, life, "magic", rank) + Ui.FromTheSoul(content, life, "magic") + (fight.Powers.SteadyMotes() is > 0 and var steady ? steady > 99 ? Say("control_all") : Say("control", steady) : ""); Where = where.Text; Ui.Pin(_all, where, 0, 0, new Vector2(28, 62), new Vector2(600, 22));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = $"{Say("intro")}\n{Say("keep")}\n{Say("marks", $"{content.Magic.Reactions.MarkSeconds:0}")}"; Ui.Pin(_all, intro, 0, 0, new Vector2(28, 92), new Vector2(780, 70)); intro.AutowrapMode = TextServer.AutowrapMode.WordSmart; intro.AddThemeFontSizeOverride("font_size", 14);

        var grid = new GridContainer { Columns = 3, MouseFilter = Control.MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 10); foreach (var spell in fight.Weavable.OrderBy(s => fight.RankToWeave(s.Id))) grid.AddChild(Piece(spell));
        var room = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; foreach (var side in new[] { "left", "right", "top", "bottom" }) room.AddThemeConstantOverride($"margin_{side}", 5); room.AddChild(grid);
        var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(room); Ui.Fill(_all, scroll); scroll.OffsetLeft = 23; scroll.OffsetTop = 186; scroll.OffsetRight = -470; scroll.OffsetBottom = -84;
        _told = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; Ui.Pin(_all, _told, 1, 0, new Vector2(-448, 92), new Vector2(420, 560));
        var later = Hud.Text(Hud.Body, 13, Hud.Dim); later.Text = Say("later"); later.HorizontalAlignment = HorizontalAlignment.Right; Ui.Pin(_all, later, 1, 1, new Vector2(-688, -54), new Vector2(660, 22));
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        Other = Ui.Button(Say("other"), false, () => Turned?.Invoke()); Ui.Pin(_all, Other, 0, 1, new Vector2(250, -66), new Vector2(250, 42));
        (Open.Values.FirstOrDefault() ?? Pieces.Values.FirstOrDefault() ?? Back).GrabFocus(); Step(0);
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"weave.{key}", with);
    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1)); }
    public void Close() => Closed?.Invoke();

    /// <summary>A line of motes, each with its sign, and what they are for.</summary>
    private static HBoxContainer Motes(string aspect, int count, string words)
    {
        var signs = Hud.Stack<HBoxContainer>(3); signs.CustomMinimumSize = new Vector2(84, 0); for (var i = 0; i < count; i++) signs.AddChild(new Glyph(aspect, 18));
        var said = Hud.Text(Hud.Body, 14, Hud.Ink); said.Text = words; return Hud.Stack<HBoxContainer>(10, signs, said);
    }

    private string State(SkillDef spell) => _fight.Life.Skills.TryGetValue(spell.Id, out var has) ? Say("known_at", has.Level) : !_fight.MayWeave(spell.Id) ? Say("needs_rank", _fight.RankToWeave(spell.Id)) : _fight.Learning == spell.Id ? Say("learning") : _fight.CastsOf(spell.Id) is > 0 and var casts ? Say("progress", $"{casts:0}", $"{_fight.Toward(spell).Need:0}") : _content.Name("aspect", spell.Aspect!);

    /// <summary>One spell in the list. Looking at it tells more, pressing it takes it up.</summary>
    private Button Piece(SkillDef spell)
    {
        var known = _fight.Life.Skills.ContainsKey(spell.Id); var learning = _fight.Learning == spell.Id; var may = _fight.MayWeave(spell.Id); var tint = Aspects.Tint(spell.Aspect);
        var name = Hud.Text(Hud.Title, 17, may || known ? Hud.Ink : Hud.Dim); name.Text = _content.Name("skill", spell.Id); var state = Hud.Text(Hud.Strong, 12, known ? Done : learning ? Hud.Gold : may ? tint : Hud.Dim); state.Text = State(spell);
        var words = Hud.Stack<HBoxContainer>(12, new Glyph(spell.Aspect, 30), Hud.Stack<VBoxContainer>(1, name, state)); ((BoxContainer)words.GetChild(1)).Alignment = BoxContainer.AlignmentMode.Center;
        var edge = known ? Done with { A = 0.7f } : learning ? Hud.Gold : may ? tint with { A = 0.45f } : Edge; var b = new Button { CustomMinimumSize = new Vector2(248, 66), MouseDefaultCursorShape = Control.CursorShape.PointingHand };
        b.AddThemeStyleboxOverride("normal", Ui.Box(known ? new Color("14251e") : Panel, edge, 10, 14, 6, learning ? 2 : 1)); b.AddThemeStyleboxOverride("hover", Ui.Box(Panel.Lightened(0.08f), Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("pressed", Ui.Box(Panel, Hud.Gold, 10, 14, 6)); b.AddThemeStyleboxOverride("focus", Ui.Ring(10));
        Ui.Fill(b, words, 12); b.FocusEntered += () => Tell(spell); b.MouseEntered += () => Tell(spell); Pieces[spell.Id] = b;
        if (!known && !learning && may) { Open[spell.Id] = b; b.Pressed += () => Chosen?.Invoke(spell.Id); }
        return b;
    }

    private void Tell(SkillDef spell)
    {
        foreach (var old in _told.GetChildren()) { _told.RemoveChild(old); old.QueueFree(); }
        var card = Card(spell); _told.AddChild(card); card.Size = new Vector2(420, 0);
    }

    private Control Card(SkillDef spell)
    {
        var weave = spell.Weave!; var known = _fight.Life.Skills.ContainsKey(spell.Id); var learning = _fight.Learning == spell.Id; var tint = Aspects.Tint(spell.Aspect); var aspect = spell.Aspect!;
        string Aspect(string id) => _content.Name("aspect", id);
        var name = Ui.Centered(Hud.Title, 24, Hud.Ink); name.Text = _content.Name("skill", spell.Id); name.AutowrapMode = TextServer.AutowrapMode.Off;
        var kind = Ui.Centered(Hud.Strong, 13, tint); kind.Text = Aspect(aspect);
        var motes = Hud.Stack<VBoxContainer>(6); motes.CustomMinimumSize = new Vector2(0, 78);
        foreach (var part in weave.Core) motes.AddChild(Motes(part.Aspect, part.Count, Say("core", part.Count, Aspect(part.Aspect))));
        foreach (var (anchor, count) in Weave.Anchors[weave.Shape]) motes.AddChild(Motes(anchor, count, Say(weave.Shape == "bolt" ? "anchor" : "anchor_self", count, Aspect(anchor))));
        foreach (var more in weave.Modifiers) motes.AddChild(Motes("any", more.Motes, Say(more.Kind, more.Motes)));
        var what = Ui.Para(Hud.Now(_content, spell.Id), new Color("c3cadb"), 14); what.CustomMinimumSize = new Vector2(380, 0);
        var holds = _fight.StabilityOf(spell.Id); var risk = Ui.Para(holds < 1 ? Say("unsure", $"{(1 - holds) * 100:0}", $"{(1 - _content.Magic.GoingWrong.Fizzle) * 100:0}") : Say("sure"), holds < 1 ? new Color("ffb36b") : Hud.Dim, 13); risk.CustomMinimumSize = new Vector2(380, 0);
        var facts = Hud.Stack<VBoxContainer>(2); foreach (var fact in new[] { $"{Say("power", $"{weave.Power:0}")}     {Say("cost", weave.Cost)}     {Say("stability", $"{holds * 100:0}")}" }) { var l = Hud.Text(Hud.Strong, 12, Hud.Gold); l.Text = fact; facts.AddChild(l); }

        var need = (int)_fight.Toward(spell).Need; var have = known ? need : (int)Math.Min(need, _fight.CastsOf(spell.Id));
        var pips = Hud.Stack<HBoxContainer>(6); for (var i = 0; i < need; i++) { var pip = new Panel { CustomMinimumSize = new Vector2(24, 7), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; pip.AddThemeStyleboxOverride("panel", Ui.Box(i < have ? tint : new Color("0a0e1a"), i < have ? tint : Edge, 4, 0, 0)); pips.AddChild(pip); }
        var told = Hud.Text(Hud.Strong, 12, Hud.Ink); told.Text = known ? Say("known") : Say("progress", have, need); pips.AddChild(told);

        var words = Hud.Stack<VBoxContainer>(11, new Glyph(aspect, 54), Hud.Stack<VBoxContainer>(0, name, kind), motes, what, facts, risk, pips);
        if (_fight.Arts.Divided) { var torn = Ui.Para(Ui.Word(_content, "will.divided"), new Color("ffb36b"), 13); torn.CustomMinimumSize = new Vector2(380, 0); words.AddChild(torn); }
        if (_fight.Clashing(spell.Id)) { var clash = Ui.Para(Say("clash"), new Color("ffb36b"), 13); clash.CustomMinimumSize = new Vector2(380, 0); words.AddChild(clash); }
        if (known) { var grown = Hud.Text(Hud.Strong, 13, Hud.Gold); grown.Text = Ui.Mastery(_content, _fight.Life, spell.Id); words.AddChild(grown); }
        if (!known) { var next = Hud.Text(Hud.Strong, 13, Hud.Gold); next.Text = !_fight.MayWeave(spell.Id) ? Say("needs_rank", _fight.RankToWeave(spell.Id)) : learning ? Say("learning") : Say("press"); words.AddChild(next); }
        var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.Fill }; card.AddThemeStyleboxOverride("panel", Ui.Box(known ? new Color("14251e") : Panel, known ? Done with { A = 0.7f } : learning ? Hud.Gold : tint with { A = 0.45f }, 12, 15, 18, learning ? 2 : 1)); card.AddChild(words); return card;
    }
}
