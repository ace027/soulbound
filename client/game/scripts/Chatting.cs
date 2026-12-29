using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Accounts;

namespace Soulbound.Game;

/// <summary>
/// Writing to others, for whoever signed in at a gate, see server/accounts/README.md. The world goes on while somebody writes.
/// "--chat-trial=OTHER" with "--sign-in-trial" lets two games talk to each other. Without "--play" that one also tries the keys and the mouse, saves a picture with "--chat-shots=FOLDER", and ends.
/// </summary>
public partial class Main
{
    private ChatBox? _chat;
    private bool _chatHeld;

    private void BeginChat()
    {
        AddChild(_chat = new ChatBox()); _chat.Setup(_content, () => _gate); _chat.Closes += () => OpenChat(false); _chat.Note(Ui.Word(_content, "chat.first"));
        if (Asked("--chat-trial") is { } other) TryChat(other);
    }

    private void OpenChat(bool open) { if (open) _chatHeld = _held; _chat!.Show(open); Hold(!open && _chatHeld); }
    private void StepChat(float dt) => _chat?.Step(dt);

    /// <summary>While somebody writes, no key moves the body.</summary>
    private Intent Unless(Intent want) => _chat is { Open: true } ? new Intent { Aim = want.Aim } : want;

    /// <returns>Whether the chat took it.</returns>
    private bool ChatInput(InputEvent e)
    {
        if (_chat!.Open) { if (e is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B }) OpenChat(false); return true; }
        if (e is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Enter or Key.KpEnter }) return false; OpenChat(true); GetViewport().SetInputAsHandled(); return true;
    }

    private async void TryChat(string other)
    {
        var chat = _chat!; var me = _gate!.Name!; var first = string.CompareOrdinal(me, other) < 0; var fine = true; void Must(bool so, string what) { GD.Print($"{(so ? "ok  " : "FAIL")} chat: {what}{(so ? "" : $" ({chat.Noted})")}"); fine &= so; }
        async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        async Task<bool> Until(Func<bool> so, double seconds = 12) { for (var t = 0.0; t < seconds; t += 0.1) { if (so()) return true; await Wait(0.1); } return so(); }
        async Task Settle() { do await Wait(0.05); while (chat.Asking); }
        async Task Write(string text) { chat.Entry.Text = text; chat.Entry.EmitSignal(LineEdit.SignalName.TextSubmitted, text); await Settle(); }
        async Task Click(string button) { chat.Buttons[button].EmitSignal(BaseButton.SignalName.Pressed); await Settle(); }
        bool Heard(string text) => chat.Lines.Any(l => l.From == other && l.Text == text);
        try
        {
            OpenChat(true); Must(await Until(() => _partner is not null, 40), "the other one is here"); await Wait(2); await Write($"hello from {me}"); Must(chat.Entry.Text == "", "a line is sent"); Must(await Until(() => Heard($"hello from {other}")), "and the other's is heard");
            await Write($"/w {other} psst"); Must(await Until(() => chat.Lines.Any(l => l.Channel == Channel.Whisper && l.Text == "psst" && l.From == other)), "a whisper arrives"); await Wait(1);
            if (first)
            {
                await Write("/w Nobody hey"); Must(chat.Noted == ChatBox.Words(_content, Why.ChatNobody, 0), "a whisper to nobody says so"); Must(chat.Entry.Text.Length > 0, "and what was written stays");
                chat.Click(chat.Lines.First(l => l.Text == $"hello from {other}")); await Click("report"); await Click("why_Spam"); Must(chat.Noted == Ui.Word(_content, "chat.reported"), "a line is reported");
                chat.Click(chat.Lines.First(l => l.Text == $"hello from {other}")); await Click("block"); Must(_gate.Blocked.SequenceEqual([other]), "the other one is blocked"); await Write($"/w {other} go on"); await Wait(4); Must(!Heard("can you hear me?"), "and isn't heard");
                await Click("blocked"); await Click($"un_{other}"); Must(_gate.Blocked.Count == 0, "and unblocked"); await Click("whispers"); await Click("strict"); Must(_gate.Wishes == new ChatWishes(Whispers.Known, true), "wishes are kept");
            }
            else { Must(await Until(() => Heard("go on"), 20), "the other one goes on"); await Write($"/w {other} can you hear me?"); Must(chat.Noted == ChatBox.Words(_content, Why.ChatNobody, 0), "whoever blocked me can't be reached"); while (chat.Buttons["where"].Text != Ui.Word(_content, "chat.channel.say")) await Click("where"); await Write("can you hear me?"); }
        }
        catch (Exception e) { Must(false, $"{e.GetType().Name}: {e.Message}"); }
        if (IsInstanceValid(chat) && chat == _chat) OpenChat(false);
        if (_bot is null && fine) try
        {
            async Task Press(Key key, char letter = '\0') { foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Unicode = down ? letter : 0, Pressed = down }); await Wait(0.05); } }
            async Task Point(Vector2 to) { var at = GetWindow().GetFinalTransform() * to; Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at }); await Wait(0.05); foreach (var down in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = down, Position = at, GlobalPosition = at }); await Wait(0.05); } }
            Hold(true); await Press(Key.Enter); Must(chat.Open && !_held, "Enter opens it and frees the mouse"); while (chat.Buttons["where"].Text != Ui.Word(_content, "chat.channel.say")) await Click("where"); chat.Entry.GrabFocus(); var stood = _player.GlobalPosition; Input.ParseInputEvent(new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Unicode = 'w', Pressed = true }); await Wait(1); Input.ParseInputEvent(new InputEventKey { Keycode = Key.W, PhysicalKeycode = Key.W, Pressed = false }); await Press(Key.E, 'e');
            Must(chat.Entry.Text == "we", $"letters are written: {chat.Entry.Text}"); Must(_player.GlobalPosition.DistanceTo(stood) < 0.05f, "and nobody walks off"); await Press(Key.Tab); Must(chat.Buttons["where"].Text == Ui.Word(_content, "chat.channel.region"), "Tab changes who hears it"); await Press(Key.Enter); await Settle(); Must(chat.Lines.Any(l => l.Channel == Channel.Region && l.Text == "we"), "Enter sends it");
            await Point(chat.Buttons["where"].GetGlobalRect().GetCenter()); Must(chat.Buttons["where"].Text == Ui.Word(_content, "chat.channel.world"), "a click works too"); await Point(chat.NameOf(other)); Must(chat.Buttons.ContainsKey("report"), "a click on a name offers what can be done");
            await Point(new Vector2(900, 300)); Must(!chat.Open && _held, "a click outside goes on playing"); await Press(Key.Enter); await Press(Key.Escape); Must(!chat.Open && _held, "and so does Escape");
            if (Asked("--chat-shots") is { } folder)
            {
                Directory.CreateDirectory(folder); OpenChat(true); GetViewport().Disable3D = false; RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder, "chat-world.png")); GD.Print("Saved chat-world");
            }
            if (fine) Closing.Quit(GetTree());
        }
        catch (Exception e) { Must(false, $"{e.GetType().Name}: {e.Message}"); }
        if (!fine) { SetProcess(false); Closing.Quit(GetTree(), 1); }
    }

    /// <summary>Pictures of the chat as it looks with a few lines in it, without any server.</summary>
    private async Task ShootChat(Func<string, Task> save)
    {
        var back = Ui.Fill(this, new ColorRect { Color = new Color("4a6a4c") }); AddChild(_chat = new ChatBox()); _chat.Setup(_content, () => null); void Line(long id, Channel c, string from, string text, string to = "") => _chat!.Hear(new(id, c, from, to, text));
        Line(1, Channel.Say, "Brom", "Is that the mill over there?"); Line(2, Channel.Region, "Wilhelmina", "Looking for two more against the boar by the river. [b]Not bold.[/b]"); Line(3, Channel.World, "Ada", "What a ******!"); Line(4, Channel.Whisper, "Zoë", "I found something. Come to the shrine when you can, and bring a lantern, it is dark in there."); Line(5, Channel.Whisper, "Ada", "On my way", "Zoë"); _chat.Step(0);
        await save("chat"); _chat.Show(true); _chat.Entry.Text = "Yes, that's Agna's."; await save("chat-open"); _chat.Click(_chat.Lines.First()); await save("chat-name"); _chat.Buttons["report"].EmitSignal(BaseButton.SignalName.Pressed); await save("chat-report"); _chat.QueueFree(); _chat = null; back.QueueFree();
    }
}
