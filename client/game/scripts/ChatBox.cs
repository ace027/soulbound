using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Accounts;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The chat in the corner. Closed, it shows the newest lines for a while. Open, the player writes, and a click on a name offers to whisper, block or report. It only shows and asks; the gate decides.</summary>
public partial class ChatBox : CanvasLayer
{
    private const int MostLines = 100, Across = 430;
    private const float Fresh = 12;
    private static readonly Dictionary<Channel, Color> Inks = new() { [Channel.Say] = new("e9ecf5"), [Channel.Region] = new("a9d6a4"), [Channel.World] = new("e8c27a"), [Channel.Whisper] = new("d7a9f2") };

    private readonly List<(ChatLine? Line, string Text, Color Ink)> _lines = [];
    private ContentSet _content = null!;
    private Func<GateLine?> _gate = null!;
    private VBoxContainer _all = null!, _extra = null!;
    private RichTextLabel _log = null!;
    private PanelContainer _back = null!;
    private Button _where = null!;
    private float _age = Fresh;
    private Channel _channel = Channel.Say;
    private string _to = "";

    public bool Open { get; private set; }
    /// <summary>What the player writes in, for the tests.</summary>
    internal LineEdit Entry { get; private set; } = null!;
    /// <summary>The buttons that are there now, by their word.</summary>
    internal Dictionary<string, Button> Buttons { get; } = [];
    internal IEnumerable<ChatLine> Lines => _lines.Select(l => l.Line).OfType<ChatLine>();
    /// <summary>What the chat itself last said, such as why a line wasn't sent.</summary>
    internal string Noted { get; private set; } = "";
    internal bool Asking { get; private set; }

    public void Setup(ContentSet content, Func<GateLine?> gate)
    {
        _content = content; _gate = gate; Layer = 3; var room = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        _all = Hud.Stack<VBoxContainer>(6); _all.Alignment = BoxContainer.AlignmentMode.End; _all.GrowVertical = Control.GrowDirection.Begin; Ui.Pin(room, _all, 0, 1, new Vector2(24, -390), new Vector2(Across, 176));
        _log = new RichTextLabel { ScrollFollowing = true, CustomMinimumSize = new Vector2(Across, 118), FitContent = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, MetaUnderlined = false, BbcodeEnabled = false, SelectionEnabled = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        _log.AddThemeFontOverride("normal_font", Hud.Body); _log.AddThemeFontSizeOverride("normal_font_size", 14); _log.AddThemeConstantOverride("outline_size", 4); _log.AddThemeColorOverride("font_outline_color", new Color("05070d")); _log.MetaClicked += meta => Offer(_lines.FirstOrDefault(l => l.Line?.Id == meta.AsInt64()).Line);
        _back = new PanelContainer(); _back.AddChild(_log); _all.AddChild(_back); _all.AddChild(_extra = Hud.Stack<VBoxContainer>(6));
        Entry = new LineEdit { MaxLength = ChatRules.MostLetters, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, KeepEditingOnTextSubmit = true }; Entry.AddThemeFontOverride("font", Hud.Body); Entry.AddThemeFontSizeOverride("font_size", 15); foreach (var state in new[] { "normal", "focus" }) Entry.AddThemeStyleboxOverride(state, Ui.Box(new Color("0b0f1a"), state == "focus" ? Hud.Gold : new Color("3a4566"), 8, 10, 5));
        Entry.TextSubmitted += Send; Entry.GuiInput += e => { if (e is InputEventKey { Pressed: true, PhysicalKeycode: Key.Tab }) { Entry.AcceptEvent(); Turn(); } else if (e is InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape }) { Entry.AcceptEvent(); Closes?.Invoke(); } };
        Show(false);
    }

    /// <summary>The player wants to go on playing.</summary>
    public event Action? Closes;

    private string Say(string key, params object[] with) => Ui.Word(_content, $"chat.{key}", with);
    private Button Small(string word, string text, Action pressed) { var b = Ui.Button(text, false, pressed); b.AddThemeFontSizeOverride("font_size", 13); foreach (var state in new[] { "normal", "hover", "pressed", "disabled" }) if (b.GetThemeStylebox(state).Duplicate() is StyleBoxFlat box) { box.ContentMarginLeft = box.ContentMarginRight = 10; box.ContentMarginTop = box.ContentMarginBottom = 4; b.AddThemeStyleboxOverride(state, box); } Buttons[word] = b; return b; }

    public void Show(bool open)
    {
        Open = open; _age = 0; _back.AddThemeStyleboxOverride("panel", open ? Ui.Box(new Color("0b0f1a") with { A = 0.86f }, new Color("26304c"), 10, 10, 8) : new StyleBoxEmpty { ContentMarginLeft = 10, ContentMarginTop = 8, ContentMarginRight = 10, ContentMarginBottom = 8 });
        _log.MouseFilter = open ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore; _log.ScrollActive = open; Basics(); if (open) Entry.GrabFocus();
    }

    public override void _ExitTree() { if (Entry.GetParent() is null) Entry.QueueFree(); }

    private void Clear() { if (Entry.GetParent() is { } row) row.RemoveChild(Entry); Buttons.Clear(); foreach (var c in _extra.GetChildren()) { _extra.RemoveChild(c); c.QueueFree(); } }

    /// <summary>The line to write in, and how the player wants to be written to.</summary>
    private void Basics()
    {
        Clear(); if (!Open) return; var write = Hud.Stack<HBoxContainer>(6); write.AddChild(_where = Small("where", "", Turn)); write.AddChild(Entry); _extra.AddChild(write); ShowName();
        var wishes = _gate()?.Wishes ?? default; var row = Flow(); _extra.AddChild(row);
        row.AddChild(Small("whispers", Say($"whispers.{wishes.Whispers.ToString().ToLowerInvariant()}"), () => Ask(g => g.Wish(wishes with { Whispers = (Whispers)(((int)wishes.Whispers + 1) % 3) }))));
        row.AddChild(Small("strict", Say(wishes.Strict ? "strict.on" : "strict.off"), () => Ask(g => g.Wish(wishes with { Strict = !wishes.Strict }))));
        row.AddChild(Small("off", Say(wishes.Off ? "off.on" : "off.off"), () => Ask(g => g.Wish(wishes with { Off = !wishes.Off })))); if (_gate()?.Blocked is { Count: > 0 } blocked) row.AddChild(Small("blocked", Say("blocked", blocked.Count), () => Unblock(blocked)));
    }

    /// <summary>A row that begins a new line when it is full.</summary>
    private static HFlowContainer Flow() { var flow = new HFlowContainer { CustomMinimumSize = new Vector2(Across, 0) }; flow.AddThemeConstantOverride("h_separation", 6); flow.AddThemeConstantOverride("v_separation", 6); return flow; }

    private void ShowName() { _where.Text = _channel == Channel.Whisper ? Say("to", _to) : Say($"channel.{_channel.ToString().ToLowerInvariant()}"); Entry.AddThemeColorOverride("font_color", Inks[_channel]); }
    private void Turn() { _channel = _channel switch { Channel.Say => Channel.Region, Channel.Region => Channel.World, Channel.World when _to.Length > 0 => Channel.Whisper, _ => Channel.Say }; ShowName(); }

    private void Send(string text)
    {
        text = text.Trim(); if (text.Length == 0) { Closes?.Invoke(); return; }
        // "/w Ada hello" whispers without a click.
        if (text.StartsWith("/w ", StringComparison.OrdinalIgnoreCase)) { var parts = text[3..].TrimStart().Split(' ', 2); _to = parts[0]; _channel = Channel.Whisper; ShowName(); text = parts.Length > 1 ? parts[1].Trim() : ""; if (text.Length == 0) { Entry.Text = ""; return; } }
        var channel = _channel; var to = _to; Ask(async g => { await g.Say(channel, text, to); Entry.Text = ""; }, again: false);
    }

    /// <summary>Somebody's name was clicked.</summary>
    private void Offer(ChatLine? line)
    {
        if (line is null || !Open) return; var who = line.To.Length > 0 ? line.To : line.From; if (line.To.Length == 0 && line.From == _gate()?.Name) return;
        Clear(); _extra.AddChild(Ui.Para(who, Inks[line.Channel], 14)); var row = Hud.Stack<HBoxContainer>(6); _extra.AddChild(row);
        row.AddChild(Small("whisper", Say("whisper"), () => { _to = who; _channel = Channel.Whisper; Basics(); Entry.GrabFocus(); })); row.AddChild(Small("block", Say("block"), () => Ask(async g => { await g.Block(who); Note(Say("blocked_now", who)); })));
        // A whisper of one's own can't be reported, but the soul it went to can.
        row.AddChild(Small("report", Say("report"), () => Reasons(line.To.Length > 0 ? 0 : line.Id, who))); row.AddChild(Small("back", Say("back"), Basics)); Buttons["whisper"].GrabFocus();
    }

    private void Reasons(long line, string who)
    {
        Clear(); _extra.AddChild(Ui.Para(Say("report_why", who), Hud.Gold, 14)); var flow = Flow(); _extra.AddChild(flow);
        foreach (var why in Enum.GetValues<Reason>()) flow.AddChild(Small($"why_{why}", Say($"reason.{why.ToString().ToLowerInvariant()}"), () => Ask(async g => { await g.Report(why, line, who); Note(Say("reported")); })));
        flow.AddChild(Small("back", Say("back"), Basics)); _extra.AddChild(Ui.Para(Say(line == 0 ? "report_name_hint" : "report_hint"), Hud.Dim, 12));
    }

    private void Unblock(IReadOnlyList<string> blocked)
    {
        Clear(); _extra.AddChild(Ui.Para(Say("unblock"), Hud.Gold, 14)); var flow = Flow();
        foreach (var name in blocked) flow.AddChild(Small($"un_{name}", name, () => Ask(g => g.Block(name, false)))); flow.AddChild(Small("back", Say("back"), Basics)); var room = new ScrollContainer { CustomMinimumSize = new Vector2(Across, Math.Min(150, 36 * (1 + blocked.Count / 4))) }; room.AddChild(flow); _extra.AddChild(room);
    }

    /// <summary>One question at a time, and its answer is shown here.</summary>
    private async void Ask(Func<GateLine, System.Threading.Tasks.Task> what, bool again = true)
    {
        if (Asking) return; if (_gate() is not { Lost: false } gate) { Note(Say("away")); return; } Asking = true;
        try { await what(gate); } catch (RefusedException e) { Note(Words(_content, e.Why, e.Seconds)); } finally { Asking = false; }
        if (IsInstanceValid(this) && Open && again) { Basics(); Entry.GrabFocus(); }
    }

    /// <summary>Why the gate said no, for the player.</summary>
    public static string Words(ContentSet content, Why why, int seconds) => Ui.Word(content, $"sign.why.{why.ToString().ToLowerInvariant()}", seconds >= 7200 ? Ui.Word(content, "sign.hours", (seconds + 3599) / 3600) : seconds >= 120 ? Ui.Word(content, "sign.minutes", (seconds + 59) / 60) : Ui.Word(content, "sign.seconds", seconds));

    public void Note(string text) { Noted = text; Add(null, text, Hud.Dim); }

    private void Add(ChatLine? line, string text, Color ink)
    {
        _age = 0; _lines.Add((line, text, ink)); if (_lines.Count > MostLines) { _lines.RemoveAt(0); _log.Clear(); foreach (var l in _lines) Print(l.Line, l.Text, l.Ink); } else Print(line, text, ink);
    }

    /// <summary>Written piece by piece and never as markup, so that nobody can write in colors, sizes or pictures.</summary>
    private void Print(ChatLine? line, string text, Color ink)
    {
        if (_log.GetParagraphCount() > 1 || _log.GetTotalCharacterCount() > 0) _log.Newline(); _log.PushColor(ink);
        if (line is not null) { if (line.Channel != Channel.Say) _log.AddText(Say($"mark.{line.Channel.ToString().ToLowerInvariant()}") + " "); _log.PushMeta(line.Id); _log.PushFont(Hud.Strong); _log.AddText(line.To.Length > 0 ? Say("to", line.To) : line.From); _log.Pop(); _log.Pop(); _log.AddText(": "); }
        _log.AddText(text); _log.Pop();
    }

    public void Hear(ChatLine line) => Add(line, line.Text, Inks[line.Channel]);
    internal void Click(ChatLine line) => Offer(line);
    /// <summary>Where the last line of this soul has its name, for the tests. Say has no mark before the name.</summary>
    internal Vector2 NameOf(string who) { var n = _lines.FindLastIndex(l => l.Line is { Channel: Channel.Say } line && line.From == who); _log.ScrollFollowing = false; _log.ScrollToParagraph(n); _log.GetVScrollBar().Value = _log.GetParagraphOffset(n); return _log.GetGlobalRect().Position + new Vector2(12, _log.GetParagraphOffset(n) - (float)_log.GetVScrollBar().Value + 8); }

    public void Step(float dt)
    {
        if (_gate() is { } gate) while (gate.Heard.TryDequeue(out var line)) Hear(line);
        _age = Open ? 0 : _age + dt; _back.Modulate = Colors.White with { A = Mathf.Clamp(Fresh + 1 - _age, 0, 1) };
    }
}
