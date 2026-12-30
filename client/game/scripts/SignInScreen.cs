using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Signing in to a shared world, making an account, and naming the soul. It only shows and asks; what comes of it, the gate says.</summary>
public partial class SignInScreen : CanvasLayer
{
    public enum Page { SignIn, New, Name, Taken }

    private ContentSet _content = null!;
    private ShaderMaterial _sky = null!;
    private ColorRect _back = null!;
    private VBoxContainer _all = null!;
    private Label _wrong = null!;
    private Button _go = null!;
    private string _signIn = "";
    private Why? _why;

    /// <summary>What the player asks for: the sign-in name and password, or the soul's name alone.</summary>
    public event Action<string, string>? Signs, Joins;
    public event Action<string>? Names;
    public event Action? Closed;
    public Page Now { get; private set; }
    /// <summary>What is on the page by its word, for the tests.</summary>
    private bool _idle;
    internal Dictionary<string, LineEdit> Fields { get; } = [];
    internal Dictionary<string, Button> Buttons { get; } = [];
    internal string Wrong => _wrong.Text;
    internal bool Busy { get; private set; }

    /// <param name="why">For the last page: why the player is signed out, if it wasn't somebody else who signed in.</param>
    /// <param name="idle">It is because nobody pressed anything for an hour.</param>
    public void Setup(ContentSet content, Page first = Page.SignIn, Why? why = null, bool idle = false)
    {
        _content = content; _why = why; _idle = idle; Layer = 5; _back = Ui.Fill(this, new ColorRect { Material = _sky = Look.Of("drift") }); var room = Ui.Fill(this, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore });
        _all = Hud.Stack<VBoxContainer>(14); _all.Alignment = BoxContainer.AlignmentMode.Center; room.AddChild(_all); Show(first);
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"sign.{key}", with);

    public void Show(Page page)
    {
        Now = page; Busy = false; Fields.Clear(); Buttons.Clear(); foreach (var old in _all.GetChildren()) { _all.RemoveChild(old); old.QueueFree(); }
        _all.AddChild(Line(Say(page switch { Page.New => "new_title", Page.Name => "name_title", Page.Taken => "taken_title", _ => "title" }), 32, Hud.Ink));
        var form = Hud.Stack<VBoxContainer>(6); form.CustomMinimumSize = new Vector2(430, 0);
        void Field(string word, bool secret, int most, string? hint = null, string holds = "")
        {
            var f = new LineEdit { Secret = secret, MaxLength = most, Text = holds, CustomMinimumSize = new Vector2(430, 44), ContextMenuEnabled = !secret }; f.AddThemeFontOverride("font", Hud.Body); f.AddThemeFontSizeOverride("font_size", 17); f.AddThemeColorOverride("font_color", Hud.Ink);
            f.AddThemeStyleboxOverride("normal", Ui.Box(new Color("0b0f1a"), new Color("3a4566"), 8, 14, 8)); f.AddThemeStyleboxOverride("focus", Ui.Box(new Color("0b0f1a"), Hud.Gold, 8, 14, 8)); f.TextSubmitted += _ => Go();
            form.AddChild(Ui.Para(Say(word), Hud.Gold, 13)); form.AddChild(f); if (hint is not null) form.AddChild(Ui.Para(Say(hint), Hud.Dim, 13)); form.AddChild(new Control { CustomMinimumSize = new Vector2(0, 4) }); Fields[word] = f;
        }
        if (page is Page.SignIn or Page.New) { Field("sign_in", false, 32, page == Page.New ? "new_hint" : null, _signIn); Field("password", true, 128, page == Page.New ? "password_hint" : null); if (page == Page.New) Field("repeat", true, 128); }
        if (page == Page.Name) Field("name", false, SoulNames.Most, "name_hint");
        if (page == Page.Taken) form.AddChild(Ui.Para(_why is { } why ? ChatBox.Words(_content, why, 0) : Say(_idle ? "idle" : "taken"), size: 16)); else { var card = Ui.Panel(form); card.MouseFilter = Control.MouseFilterEnum.Pass; card.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _all.AddChild(card); }
        if (page == Page.Taken) { form.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter; _all.AddChild(form); }
        _wrong = Line("", 16, new Color("ffb4a0")); _wrong.CustomMinimumSize = new Vector2(560, 44); _all.AddChild(_wrong);

        var row = Hud.Stack<HBoxContainer>(14); row.Alignment = BoxContainer.AlignmentMode.Center; _all.AddChild(row);
        Button Add(string word, bool gold, Action pressed) { var b = Ui.Button(Say(word), gold, pressed); Buttons[word] = b; row.AddChild(b); return b; }
        if (page != Page.Taken) _go = Add(page switch { Page.New => "join", Page.Name => "enter", _ => "go" }, true, Go);
        if (page == Page.SignIn) Add("new", false, () => Turn(Page.New)); if (page == Page.New) Add("back", false, () => Turn(Page.SignIn));
        var close = Add("close", page == Page.Taken, () => Closed?.Invoke());
        // Whoever has typed the sign-in name already goes on with the password.
        if (Fields.Count == 0) close.GrabFocus(); else (Fields.Values.FirstOrDefault(f => f.Text.Length == 0) ?? Fields.Values.First()).GrabFocus();
    }

    private static Label Line(string text, int size, Color color) { var l = Ui.Centered(size > 18 ? Hud.Title : Hud.Body, size, color); l.Text = text; l.CustomMinimumSize = new Vector2(560, 0); return l; }
    private void Turn(Page page) { _signIn = Fields["sign_in"].Text; Show(page); }

    private void Go()
    {
        if (Busy) return; _wrong.Text = "";
        if (Now == Page.Name) { var name = Fields["name"].Text.Trim().Normalize(); if (SoulNames.Letters(name) is { } bad) { Refuse(bad); return; } Wait(); Names?.Invoke(name); return; }
        _signIn = Fields["sign_in"].Text.Trim(); var password = Fields["password"].Text; if (_signIn.Length == 0) { Fields["sign_in"].GrabFocus(); return; } if (password.Length == 0) { Fields["password"].GrabFocus(); return; }
        if (Now == Page.New && password != Fields["repeat"].Text) { _wrong.Text = Say("unequal"); Fields["repeat"].GrabFocus(); return; }
        Wait(); if (Now == Page.New) Joins?.Invoke(_signIn, password); else Signs?.Invoke(_signIn, password);
    }

    private void Wait() { Busy = true; _go.Text = Say("busy"); foreach (var b in Buttons.Values) if (b != Buttons["close"]) b.Disabled = true; foreach (var f in Fields.Values) f.Editable = false; }

    /// <summary>The gate said no, so the player can change what they typed and try again.</summary>
    /// <param name="seconds">How long to wait, if that is why.</param>
    public void Refuse(Why why, int seconds = 0)
    {
        if (Busy) { Busy = false; foreach (var b in Buttons.Values) b.Disabled = false; foreach (var f in Fields.Values) f.Editable = true; _go.Text = Say(Now switch { Page.New => "join", Page.Name => "enter", _ => "go" }); }
        _wrong.Text = ChatBox.Words(_content, why, seconds);
        if (why == Why.WrongPair) { Fields["password"].Text = ""; Fields["password"].GrabFocus(); }
    }

    public void Step() { var size = _back.Size; _sky.SetShaderParameter("ratio", size.X / Math.Max(1, size.Y)); _sky.SetShaderParameter("glow", 0.12f); }
}
