using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The race's whole tree, what the next forms ask for, and the choice to become one. The world waits while it is open. <see cref="Evolution"/> decides what is true; this only shows it.</summary>
public partial class EvolutionScreen : CanvasLayer
{
    private const float ColumnWidth = 119, NodeWide = 108, NodeTall = 50, TreeTall = 420;
    private static readonly Color Ground = new("0b0f1a"), Panel = new("121828"), Edge = new("26304c"), Path = new("b9a4ff"), Shut = new("6b7694");
    private ContentSet _content = null!;
    private LifeState _life = null!;
    private bool _canEvolve;
    private Control _all = null!;
    private Button _back = null!;
    private Button? _sure;
    private float _age, _sureFor;

    public event Action<FormDef>? Chosen;
    public event Action? Closed;
    /// <summary>The buttons that evolve, by form.</summary>
    internal Dictionary<string, Button> Open { get; } = [];
    internal Button Back => _back;

    /// <param name="canEvolve">Whether the player may take a form right now.</param>
    public void Setup(ContentSet content, LifeState life, bool canEvolve)
    {
        _content = content; _life = life; _canEvolve = canEvolve; Layer = 4;
        Ui.Fill(this, new ColorRect { Color = Ground with { A = 0.97f } });
        _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var next = Evolution.Next(life);
        BuildHead(); BuildTree(next); BuildSide(next);
        _back = Ui.Button(Say("back"), false, () => Closed?.Invoke()); Ui.Pin(_all, _back, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        (Open.Values.FirstOrDefault() ?? _back).GrabFocus(); Step(0);
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"evolve.{key}", with);

    public void Step(float dt)
    {
        _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 5, 0, 1));
        if (_sure is not null && (_sureFor -= dt) <= 0) { _sure.Text = Say("become"); _sure = null; }
    }

    public void Close() => Closed?.Invoke();

    /// <summary>The first press asks, the second one means it: a form can't be given back.</summary>
    private void Press(FormDef form)
    {
        var b = Open[form.Id]; if (_sure == b) { Chosen?.Invoke(form); return; }
        if (_sure is not null) _sure.Text = Say("become");
        _sure = b; _sureFor = 5; b.Text = Say("sure");
    }

    // ---- the tree ----------------------------------------------------------------

    private void BuildHead()
    {
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("heading"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(400, 44));
        var where = Hud.Text(Hud.Body, 14, Hud.Dim); where.Text = Say("where", _content.Name("race", _life.Race.Id), _life.Stage, Stages, Evolution.Name(_life)); Ui.Pin(_all, where, 0, 0, new Vector2(28, 62), new Vector2(600, 22));
        var legend = Hud.Stack<HBoxContainer>(18);
        foreach (var (key, color) in new[] { ("now", Hud.Gold), ("open", new Color("8fe0a4")), ("shut", Path), ("unreachable", Shut), ("apex", new Color("3a4566")) })
        {
            var dot = new Panel { CustomMinimumSize = new Vector2(11, 11), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; dot.AddThemeStyleboxOverride("panel", Ui.Box(color, color, 6, 0, 0));
            var word = Hud.Text(Hud.Body, 12, Hud.Dim); word.Text = Say($"legend.{key}"); legend.AddChild(Hud.Stack<HBoxContainer>(6, dot, word));
        }
        Ui.Pin(_all, legend, 0, 0, new Vector2(28, 92), new Vector2(820, 20));
    }

    private int Stages => Math.Max(1, _life.Race.Forms.Max(f => f.Stage));

    /// <summary>Where each form sits: a column for each stage, its forms spread evenly, near the ones they grow from.</summary>
    private Dictionary<string, Vector2> Places()
    {
        var at = new Dictionary<string, Vector2> { [_life.Race.Id] = new(ColumnWidth / 2, TreeTall / 2) };
        foreach (var column in _life.Race.Forms.GroupBy(f => f.Stage).OrderBy(g => g.Key))
        {
            var forms = column.OrderBy(f => f.From.Where(at.ContainsKey).Select(p => at[p].Y).DefaultIfEmpty(TreeTall / 2).Average()).ToList();   // a stable sort: siblings keep the order of the data
            for (var i = 0; i < forms.Count; i++) at[forms[i].Id] = new Vector2((column.Key - 0.5f) * ColumnWidth, TreeTall * (i + 0.5f) / forms.Count);
        }
        return at;
    }

    private void BuildTree(List<FormChoice> next)
    {
        var tree = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; Ui.Pin(_all, tree, 0, 0, new Vector2(28, 150), new Vector2(ColumnWidth * Stages, TreeTall)); var at = Places();
        var walked = new List<string> { _life.Race.Id }; walked.AddRange(_life.FormsTaken);
        for (var s = 1; s <= Stages; s++) { var head = Ui.Header(Say("stage", s), s == _life.Stage ? Hud.Gold : Hud.Dim, 2); Ui.Pin(_all, head, 0, 0, new Vector2(28 + (s - 1) * ColumnWidth, 126), new Vector2(ColumnWidth, 18)); }

        // Lines first, so the forms lie over them.
        foreach (var form in _life.Race.Forms)
            foreach (var from in form.From.Where(at.ContainsKey))
            {
                var trod = walked.Contains(form.Id) && walked.Contains(from); var near = from == _life.FormId; Vector2 a = at[from] + new Vector2(NodeWide / 2, 0), b = at[form.Id] - new Vector2(NodeWide / 2, 0);
                var line = new Line2D { Width = trod ? 2.5f : near ? 2 : 1.2f, DefaultColor = trod ? Hud.Gold : near ? Path : new Color("2f3a58"), Antialiased = true };
                for (var i = 0; i <= 12; i++) { var t = i / 12f; line.AddPoint(new Vector2(Mathf.Lerp(a.X, b.X, t), Mathf.Lerp(a.Y, b.Y, Mathf.SmoothStep(0, 1, t)))); }
                tree.AddChild(line);
            }

        void Node(string id, string name, Color fill, Color edge, Color ink, int border = 1)
        {
            var box = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore, Position = at[id] - new Vector2(NodeWide, NodeTall) / 2, Size = new Vector2(NodeWide, NodeTall) }; box.AddThemeStyleboxOverride("panel", Ui.Box(fill, edge, 9, 4, 4, border));
            var word = Ui.Centered(Hud.Title, 13, ink); word.Text = name; Ui.Fill(box, word, 4); tree.AddChild(box);
        }
        Node(_life.Race.Id, _content.Name("race", _life.Race.Id), _life.Stage == 1 ? new Color("2a2414") : Panel, Hud.Gold, Hud.Ink, _life.Stage == 1 ? 2 : 1);
        foreach (var form in _life.Race.Forms)
        {
            // The last form of a tree stays a secret until someone reaches it.
            var name = form.Stage == Stages && !walked.Contains(form.Id) ? Say("apex") : _content.Name("form", form.Id); var choice = next.Find(n => n.Form == form);
            if (form.Id == _life.FormId) Node(form.Id, name, new Color("2a2414"), Hud.Gold, Hud.Ink, 2);
            else if (walked.Contains(form.Id)) Node(form.Id, name, Panel, Hud.Gold, Hud.Ink);
            else if (choice is { Met: true }) Node(form.Id, name, new Color("14251e"), new Color("8fe0a4"), Hud.Ink, 2);
            else if (form.Stage == Stages) Node(form.Id, name, new Color("0e1322"), Edge, Shut);
            else if (form.Stage > _life.Stage && !Evolution.CanBeReached(_content, _life.Race, form)) Node(form.Id, name, new Color("0e1322"), Edge, Shut);
            else Node(form.Id, name, Panel, choice is null ? new Color("4a4470") : Path, choice is null ? Hud.Dim : Hud.Ink);
        }
    }

    // ---- the right side -------------------------------------------------------------

    private void BuildSide(List<FormChoice> next)
    {
        var side = Hud.Stack<VBoxContainer>(9); side.CustomMinimumSize = new Vector2(360, 0); Ui.Pin(_all, side, 1, 0, new Vector2(-388, 18), new Vector2(360, 684));
        var gate = Evolution.Gate(_life); var life = Hud.Text(Hud.Body, 13, Hud.Dim); life.Text = Say("life_level", _life.LifeLevel);
        var level = Hud.Text(Hud.Title, 18, Hud.Ink); level.Text = gate is { } need ? Say("form_level", _life.FormLevel, need) : Say("form_level_apex", _life.FormLevel);
        var head = Hud.Stack<VBoxContainer>(5, level, Meter(gate is { } g ? (double)_life.FormLevel / g : 1, 330, Hud.Gold), life); side.AddChild(Ui.Panel(head));

        var strongest = Evolution.Strongest(_life); var top = Hud.Text(Hud.Title, 16, strongest.Count == 0 ? Hud.Dim : Hud.Ink); top.AutowrapMode = TextServer.AutowrapMode.WordSmart; top.CustomMinimumSize = new Vector2(60, 0);
        top.Text = strongest.Count == 0 ? Say("none") : string.Join(" · ", strongest.Select(t => _content.Name("tag", t)));
        side.AddChild(Ui.Panel(Ui.Header(Say("strongest"), Hud.Gold), top, Ui.Para(Say("strongest_note"), Hud.Dim, 12)));

        side.AddChild(Ui.Header(next.Count == 0 ? Say("no_next") : Say("next"), Hud.Gold));
        foreach (var choice in next.OrderByDescending(c => c.Met).ThenByDescending(c => c.Here)) side.AddChild(Card(choice));
        if (next.Count > 0) { var gain = Ui.Para($"{Say("gain")} {Say("body")}", Hud.Dim, 12); side.AddChild(gain); }
    }

    /// <summary>A plain bar. It never animates, so it can be read at a glance.</summary>
    private static Control Meter(double share, float width, Color tint)
    {
        var back = new Panel { CustomMinimumSize = new Vector2(width, 7), SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; back.AddThemeStyleboxOverride("panel", Ui.Box(new Color("0a0e1a"), Edge, 4, 0, 0));
        var full = width * (float)Math.Clamp(share, 0, 1); if (full < 1) return back;
        var front = new Panel { Size = new Vector2(full, 7), MouseFilter = Control.MouseFilterEnum.Ignore }; front.AddThemeStyleboxOverride("panel", Ui.Box(tint, tint, 4, 0, 0)); back.AddChild(front); return back;
    }

    private Control Card(FormChoice choice)
    {
        var form = choice.Form; var apex = form.Stage == Stages; var can = choice.Met && _canEvolve;
        var name = Hud.Text(Hud.Title, 19, choice.Here || choice.Met ? Hud.Ink : Shut); name.Text = apex ? Say("apex") : _content.Name("form", form.Id); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var top = Hud.Stack<HBoxContainer>(8, name); var words = Hud.Stack<VBoxContainer>(3, top);
        if (can)
        {
            var b = Ui.Button(Say("become"), true, () => Press(form)); b.AddThemeFontSizeOverride("font_size", 13); foreach (var state in new[] { "normal", "hover", "pressed" }) { var box = (StyleBoxFlat)b.GetThemeStylebox(state).Duplicate(); box.ContentMarginTop = box.ContentMarginBottom = 5; box.ContentMarginLeft = box.ContentMarginRight = 16; b.AddThemeStyleboxOverride(state, box); }
            Open[form.Id] = b; top.AddChild(b);
        }
        words.AddChild(Ui.Para(_content.Text("form", form.Id, "condition"), choice.Met ? new Color("8fe0a4") : new Color("dde3f0"), 13));
        if (!choice.Here && !choice.Met) words.AddChild(Ui.Para(Say("unreachable"), Shut, 12));
        else
        {
            // Counts show how far along they are. For an affinity the list above says it.
            foreach (var need in choice.Needs.SelectMany(g => g).Where(n => n.AnyOf.Length == 0 && n.Need > 0 && n.What != "pacifism").Take(1))
            {
                var count = Hud.Text(Hud.Strong, 12, Hud.Ink); count.Text = Say("progress", $"{need.Have:0}", $"{need.Need:0}"); words.AddChild(Hud.Stack<HBoxContainer>(10, Meter(need.Have / need.Need, 200, need.Met ? new Color("8fe0a4") : Path), count));
            }
            if (!apex) { words.AddChild(Ui.Para(_content.Text("form", form.Id, "gains"), new Color("c3cadb"), 13)); words.AddChild(Ui.Para(Now(_content, form.Id), Hud.Dim, 12)); }
        }
        var card = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; card.AddThemeStyleboxOverride("panel", Ui.Box(choice.Met ? new Color("14251e") : Panel, choice.Met ? new Color("8fe0a4") with { A = 0.7f } : Edge, 11, 14, 9)); card.AddChild(words); return card;
    }

    /// <summary>What a form's skill does in this game so far.</summary>
    public static string Now(ContentSet c, string form) => c.Strings.TryGetValue($"form.{form}.now", out var now) ? now : Ui.Word(c, "evolve.nothing_here");
}
