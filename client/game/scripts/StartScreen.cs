using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What a returning player sees first: the soul they left, or what is wrong with its save. A new soul never replaces the old one, which is only set aside.</summary>
public partial class StartScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private ShaderMaterial _sky = null!;
    private ColorRect _back = null!, _veil = null!;
    private VBoxContainer _all = null!;
    private Button? _anew;
    private float _age, _sure;
    private SavedGame? _going;
    private int _shownFor;

    public event Action<SavedGame>? Continued;
    /// <summary>Whether what the life needs is worked out. Until then the page stays alive and says that it is loading.</summary>
    public Func<bool> Ready { get; set; } = () => true;
    public event Action? Anew, Retried, Unsaved, Closed;
    /// <summary>The buttons on the page by their word, for the tests.</summary>
    internal Dictionary<string, Button> Buttons { get; } = [];
    internal List<string> Lines { get; } = [];

    /// <param name="mine">False if another window has the soul open, or the folder can't be used.</param>
    /// <param name="why">Why the folder can't be used, or null.</param>
    /// <param name="peek">Reads the fight a save holds.</param>
    public void Setup(ContentSet content, SoulStore store, bool mine, string? why, Func<SavedGame, LiveCombat?> peek)
    {
        _content = content; Layer = 5;
        _back = Ui.Fill(this, new ColorRect { Material = _sky = Look.Of("drift") }); var room = Ui.Fill(this, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        _all = Hud.Stack<VBoxContainer>(16); _all.Alignment = BoxContainer.AlignmentMode.Center; room.AddChild(_all); _all.AddChild(Ui.Header(Say("title"), Hud.Gold, 5));
        var row = Hud.Stack<HBoxContainer>(14); row.Alignment = BoxContainer.AlignmentMode.Center;
        void Add(string word, bool gold, Action pressed) { var b = Ui.Button(Say(word), gold, pressed); Buttons[word] = b; row.AddChild(b); }

        if (!mine)
        {
            Line(why is null ? Say("elsewhere") : Say("no_folder", why), 24, Hud.Ink);
            Add("again", true, () => Retried?.Invoke()); if (why is not null) Add("unsaved", false, () => Unsaved?.Invoke()); Add("close", false, () => Closed?.Invoke());
        }
        else
        {
            var game = store.Now.Game ?? store.Before.Game;
            if (store.Now.State == SaveState.Good) Line(Say("welcome"), 34, Hud.Ink);
            else { Line(Say(store.Now.State.ToString().ToLowerInvariant()), 24, Hud.Ink); if (game is not null) Line(Say("before"), 16, Hud.Gold); Line(Say("kept", store.Folder), 13, Hud.Dim); }
            if (game is not null) { _all.AddChild(Card(game, peek)); Add("continue", true, () => Go(game)); }
            Add("new", false, AskAnew); _anew = Buttons["new"]; Add("close", false, () => Closed?.Invoke());
        }
        _all.AddChild(row); ((Button)row.GetChild(0)).GrabFocus();
        _veil = Ui.Fill(this, new ColorRect { Color = new Color("05070d"), MouseFilter = Control.MouseFilterEnum.Ignore }); Step(0);
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"start.{key}", with);
    private Label Made(string text, int size, Color color) { var l = Ui.Centered(size > 18 ? Hud.Title : Hud.Body, size, color); l.Text = text; l.CustomMinimumSize = new Vector2(680, 0); Lines.Add(text); return l; }
    private void Line(string text, int size, Color color) => _all.AddChild(Made(text, size, color));

    /// <summary>Who is waiting there, and in what state.</summary>
    private Control Card(SavedGame game, Func<SavedGame, LiveCombat?> peek)
    {
        var words = Hud.Stack<VBoxContainer>(6); var dim = new Color("c3cadb");
        if (game.Life is not { } life) words.AddChild(Made(Say("unborn"), 22, Hud.Ink));
        else
        {
            words.AddChild(Made(Ui.Word(_content, "life_line", Evolution.Name(life), life.LifeLevel, Eulogy.TimeLived(_content, life.PlayMinutes)), 22, Hud.Ink));
            words.AddChild(Made(Say("life", game.Soul.Lives + 1, Areas.NameOf(_content, life.CurrentRegion)), 14, dim));
            // In the Drift the choice is already made. A fallen life may have lost its hour while the game was closed.
            if (life.Hp <= 0) words.AddChild(Made(game.Parts.ContainsKey("draw") ? Say("drift") : peek(game) is { LifeOver: false } fight ? Say("fallen", FallenScreen.Clock(fight.RevivalSecondsLeft)) : Say("fallen_over"), 15, new Color("ffb0a0")));
        }
        words.AddChild(Made(Say("saved", game.SavedAtUtc.ToLocalTime().ToString("g")), 13, Hud.Dim));
        var card = Ui.Panel(words); card.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
        return card;
    }

    /// <summary>The old soul is only set aside, but for a player it is gone, so this asks twice.</summary>
    private void AskAnew()
    {
        if (_sure > 0) { Anew?.Invoke(); return; }
        _sure = 4; _anew!.Text = Say("new_sure");
    }

    /// <summary>The world takes a moment to fill, and nothing is drawn meanwhile. So the page says so first.</summary>
    private void Go(SavedGame game) { if (_going is not null) return; _going = game; _shownFor = 0; Buttons["continue"].Text = Say("loading"); foreach (var b in Buttons.Values) b.Disabled = true; }

    public void Step(float dt)
    {
        if (_going is { } game && ++_shownFor > 2 && Ready()) { Continued?.Invoke(game); return; }
        _age += dt; var size = _back.Size; _sky.SetShaderParameter("ratio", size.X / Math.Max(1, size.Y)); _sky.SetShaderParameter("glow", 0.12f); _veil.Color = _veil.Color with { A = Mathf.Clamp(1 - _age * 1.2f, 0, 1) };
        if (_sure > 0 && (_sure -= dt) <= 0) _anew!.Text = Say("new");
    }
}
