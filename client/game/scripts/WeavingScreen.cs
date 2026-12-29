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
    /// <summary>The buttons that take up a spell, by its id.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back { get; private set; } = null!;

    public void Setup(ContentSet content, LiveCombat fight)
    {
        _content = content; _fight = fight; Layer = 4; var life = fight.Life;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var rank = LifeEngine.Rank(life, "magic"); var where = Hud.Text(Hud.Body, 14, Hud.Dim); where.Text = Say("rank", rank, Say($"rank_name.{rank}")); Ui.Pin(_all, where, 0, 0, new Vector2(28, 62), new Vector2(600, 22));
        var intro = Hud.Text(Hud.Body, 15, new Color("dde3f0")); intro.Text = $"{Say("intro")}\n{Say("keep")}"; Ui.Pin(_all, intro, 0, 0, new Vector2(28, 92), new Vector2(900, 44));

        var row = Hud.Stack<HBoxContainer>(14); row.Alignment = BoxContainer.AlignmentMode.Center; foreach (var spell in fight.Weavable) row.AddChild(Card(spell));
        Ui.Pin(_all, row, 0.5f, 0.5f, new Vector2(-560, -190), new Vector2(1120, 420));
        var later = Hud.Text(Hud.Body, 13, Hud.Dim); later.Text = Say("later"); later.HorizontalAlignment = HorizontalAlignment.Right; Ui.Pin(_all, later, 1, 1, new Vector2(-628, -54), new Vector2(600, 22));
        Back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, Back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        (Open.Values.FirstOrDefault() ?? Back).GrabFocus(); Step(0);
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
        var what = Ui.Para(Hud.Now(_content, spell.Id), new Color("c3cadb"), 14); what.CustomMinimumSize = new Vector2(238, 104);
        var facts = Hud.Stack<VBoxContainer>(2); foreach (var fact in new[] { $"{Say("power", $"{weave.Power:0}")}     {Say("cost", weave.Cost)}", Say("stable") }) { var l = Hud.Text(Hud.Strong, 12, Hud.Gold); l.Text = fact; facts.AddChild(l); }

        var need = (int)_fight.Toward(spell).Need; var have = known ? need : (int)Math.Min(need, _fight.CastsOf(spell.Id));
        var pips = Hud.Stack<HBoxContainer>(6); for (var i = 0; i < need; i++) { var pip = new Panel { CustomMinimumSize = new Vector2(24, 7), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; pip.AddThemeStyleboxOverride("panel", Ui.Box(i < have ? tint : new Color("0a0e1a"), i < have ? tint : Edge, 4, 0, 0)); pips.AddChild(pip); }
        var told = Hud.Text(Hud.Strong, 12, Hud.Ink); told.Text = known ? Say("known") : Say("progress", have, need); pips.AddChild(told);

        var words = Hud.Stack<VBoxContainer>(11, new Glyph(aspect, 54), Hud.Stack<VBoxContainer>(0, name, kind), motes, what, facts, pips);
        if (!known)
        {
            var b = Ui.Button(Say(learning ? "learning" : "take"), !learning, () => Chosen?.Invoke(spell.Id)); b.Disabled = learning; if (!learning) Open[spell.Id] = b; words.AddChild(b);
        }
        var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.Fill }; card.AddThemeStyleboxOverride("panel", Ui.Box(known ? new Color("14251e") : Panel, known ? Done with { A = 0.7f } : learning ? Hud.Gold : tint with { A = 0.45f }, 12, 15, 18, learning ? 2 : 1)); card.AddChild(words); return card;
    }
}
