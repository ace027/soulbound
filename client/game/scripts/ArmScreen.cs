using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The weapon a life begins with, chosen before it wakes. A life saved before there were things to carry is asked the same, once, before it goes on.</summary>
public partial class ArmScreen : CanvasLayer
{
    private Control _all = null!;
    private Button _take = null!;
    private Gear? _chosen;
    private float _age;

    public event Action<Gear>? Taken;
    internal List<Button> Choices { get; } = [];
    internal Button Take => _take;

    public void Setup(ContentSet content, bool old)
    {
        Layer = 5; Ui.Fill(this, new ColorRect { Material = Look.Of("drift", ("ratio", 1.78f), ("glow", 0.4f)) }); var room = Ui.Fill(this, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        var all = Hud.Stack<VBoxContainer>(12); _all = all; room.AddChild(all); string Say(string key) => Ui.Word(content, $"first.{key}");
        var head = Ui.Centered(Hud.Title, 34, Hud.Ink); head.Text = Say("heading"); all.AddChild(head); var intro = Ui.Centered(Hud.Body, 15, new Color("dde3f0")); intro.Text = Say(old ? "old" : "intro"); intro.CustomMinimumSize = new Vector2(760, 0); intro.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; all.AddChild(intro);
        var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore }; grid.AddThemeConstantOverride("h_separation", 12); grid.AddThemeConstantOverride("v_separation", 12); 
        var edge = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; foreach (var side in new[] { "left", "right", "top", "bottom" }) edge.AddThemeConstantOverride($"margin_{side}", 6); edge.AddChild(grid);
        var scroll = new ScrollContainer { FollowFocus = true, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, CustomMinimumSize = new Vector2(1240, 510) }; scroll.AddChild(edge); all.AddChild(scroll);   // there is a staff and a wand for every element
        var fill = new Color("0e1322") with { A = 0.92f }; var made = new List<(Gear Gear, Button On)>();
        void Mark() { foreach (var (gear, on) in made) foreach (var state in new[] { "normal", "pressed" }) on.AddThemeStyleboxOverride(state, Ui.Box(gear == _chosen ? new Color("2c2612") : fill, gear == _chosen ? Hud.Gold : new Color("3a4566"), 12, 0, 0, gear == _chosen ? 2 : 1)); }
        foreach (var gear in Outfit.FirstWeapons(content))
        {
            var title = Hud.Text(Hud.Title, 19, gear.Aspect is null ? Hud.Ink : Aspects.Tint(gear.Aspect)); title.Text = Things.Name(content, gear); var words = Hud.Stack<VBoxContainer>(3, title, Ui.Para(content.Strings[$"gear.{gear.Kind}.now"], new Color("c3cadb"), 13)); words.Alignment = BoxContainer.AlignmentMode.Center;
            var b = new Button { CustomMinimumSize = new Vector2(292, 112), MouseDefaultCursorShape = Control.CursorShape.PointingHand }; b.AddThemeStyleboxOverride("hover", Ui.Box(fill.Lightened(0.06f), Hud.Gold, 12, 0, 0)); b.AddThemeStyleboxOverride("focus", Ui.Ring(12));
            Ui.Fill(b, words); words.OffsetLeft = 16; words.OffsetRight = -16; words.OffsetTop = 6; words.OffsetBottom = -6; Ui.Grow(b, words, 12);
            b.Pressed += () => { _chosen = gear; Mark(); _take.Disabled = false; _take.Modulate = Colors.White; _take.GrabFocus(); }; grid.AddChild(b); made.Add((gear, b)); Choices.Add(b);
        }
        Mark(); _take = Ui.Button(Say("take"), true, () => { if (_chosen is { } chosen) Taken?.Invoke(chosen); }); _take.Disabled = true; _take.Modulate = new Color(1, 1, 1, 0.4f); _take.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; all.AddChild(_take);
        Choices[0].GrabFocus(); Step(0);
    }

    public void Step(float dt) { _age += dt; _all.Modulate = new Color(1, 1, 1, Mathf.Clamp(_age * 2.5f, 0, 1)); }
}
