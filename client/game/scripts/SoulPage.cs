using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The page of the soul, in the Drift and behind the page of quests: its own skills, its quests that are done, and those that something was done for. A quest that is still hidden is nowhere on it, and while there is nothing to show nobody is led here.</summary>
public partial class SoulPage : CanvasLayer
{
    public event Action? Closed;
    /// <summary>What it says, one line for each panel, for the tests.</summary>
    internal List<string> Rows { get; } = [];
    internal Button Shut { get; private set; } = null!;
    private Control _all = null!;

    /// <summary>Whether there is anything to show.</summary>
    public static bool Any(ContentSet c, SoulRecord soul) => SoulQuests.Page(c, soul.Story).Count > 0 || soul.Story.Skills.Count > 0;

    /// <param name="life">The life being lived, for what an old soul remembers of its world. Null in the Drift.</param>
    public void Setup(ContentSet c, SoulRecord soul, LifeState? life)
    {
        string Say(string key, params object[] with) => Ui.Word(c, $"soul.{key}", with); Layer = 7;
        Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.97f } }); _all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var title = Hud.Text(Hud.Title, 34, Hud.Ink); title.Text = Say("title"); Ui.Pin(_all, title, 0, 0, new Vector2(28, 18), new Vector2(500, 44)); Ui.Pin(_all, Ui.Para(Say("intro"), Hud.Dim, 15), 0, 0, new Vector2(28, 64), new Vector2(700, 24));
        Shut = Ui.Button(Say("close"), false, Close); Ui.Pin(_all, Shut, 0, 1, new Vector2(28, -66), new Vector2(210, 42));
        var rows = Hud.Stack<VBoxContainer>(10); rows.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; scroll.AddChild(rows);
        Ui.Fill(_all, scroll); (scroll.OffsetLeft, scroll.OffsetRight, scroll.OffsetTop, scroll.OffsetBottom) = (28, -28, 100, -82);

        GridContainer Group(string head, Color ink) { rows.AddChild(Ui.Header(head, ink)); var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 14); grid.AddThemeConstantOverride("v_separation", 8); rows.AddChild(grid); _grids.Add(grid); return grid; }
        void Card(GridContainer to, string name, Color ink, string? count, params string[] about)
        {
            var head = Hud.Text(Hud.Title, 17, ink); head.Text = name; head.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; head.AutowrapMode = TextServer.AutowrapMode.WordSmart; var line = Hud.Stack<HBoxContainer>(14, head);
            if (count is not null) { var number = Hud.Text(Hud.Strong, 14, Hud.Gold); number.Text = count; number.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; line.AddChild(number); }
            var panel = Ui.Panel([line, .. about.Select(a => Ui.Para(a, Hud.Dim, 13))]); panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; panel.CustomMinimumSize = new Vector2(400, 0); to.AddChild(panel); Rows.Add(string.Join(" | ", about.Prepend(count).Prepend(name).OfType<string>()));
        }

        if (c.Soul.Skills.Where(s => soul.Story.Skills.Contains(s.Id)).ToList() is { Count: > 0 } has) { var grid = Group(Say("skills"), Hud.Gold); foreach (var s in has) Card(grid, c.Name("skill", s.Id), Hud.Gold, null, c.Text("skill", s.Id, "effect")); }
        var page = SoulQuests.Page(c, soul.Story);
        // One that has only begun is a silhouette: the line that hints at it, and its number.
        if (page.Where(q => q.State == SoulQuestState.Begun).ToList() is { Count: > 0 } begun) { var grid = Group(Say("begun"), Hud.Dim); foreach (var q in begun) Card(grid, c.Text("soul_quest", q.Quest.Id, "hint"), new Color("c3cadb"), Say("count", q.Have, q.Quest.Times)); }
        if (page.Where(q => q.State == SoulQuestState.Done).ToList() is { Count: > 0 } done) { var grid = Group(Say("done"), Hud.Dim); foreach (var q in done) Card(grid, c.Text("soul_quest", q.Quest.Id, "name"), Hud.Ink, null, c.Text("soul_quest", q.Quest.Id, "deed"), Gives(c, q.Quest)); }
        if (life?.SoulSkills?.HintsAtBirth(c.Skills.Values.Where(life.CanLearn).Select(s => s.Id).ToHashSet()).Where(id => c.Skills[id].Offered && !LifeEngine.Knows(life, id)).ToList() is { Count: > 0 } hints)
        {
            var grid = Group(Say("remembers"), Hud.Dim); rows.AddChild(Ui.Para(Say("remembers.intro"), Hud.Dim, 13)); rows.MoveChild(rows.GetChild(-1), rows.GetChildCount() - 2); foreach (var id in hints) Card(grid, c.Name("skill", id), new Color("c3cadb"), null, c.Text("skill", id, "unlock"));
        }
        Shut.GrabFocus();
    }

    /// <summary>What a finished quest gives, in words.</summary>
    public static string Gives(ContentSet c, SoulQuestDef q) => q.Gives switch
    {
        { Skill: { } skill } => $"{c.Name("skill", skill)}: {c.Text("skill", skill, "effect")}", { RaceSkill: { } race } => c.Name("race_skill", race),
        { Race: { } body } when !c.Config.Assumed.Slice.Races.Contains(body) => $"{c.Text("soul_quest", q.Id, "reward")}. {Ui.Word(c, "soul.later")}", _ => c.Text("soul_quest", q.Id, "reward"),
    };

    /// <summary>For an upright picture: one below the other.</summary>
    internal void MakeUpright() { foreach (var g in _grids) g.Columns = 1; }
    private readonly List<GridContainer> _grids = [];

    public void Close() => Closed?.Invoke();
    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B })) return;
        GetViewport().SetInputAsHandled(); Close();
    }
}
