using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The small page of a bed: until when to sleep, what it costs, which oath it would break, and why one can't lie down now. <see cref="LiveCombat"/> decides all of it.</summary>
public partial class SleepScreen : CanvasLayer
{
    public event Action? Closed;
    /// <summary>Lies down until then. What comes back says why it can't be.</summary>
    public Func<WakeAt, SleepUse> Sleeps { get; set; } = _ => SleepUse.NotNow;
    /// <summary>The buttons: "morning", "dusk".</summary>
    internal Dictionary<string, Button> Choices { get; } = [];
    /// <summary>What it says, for the tests.</summary>
    internal List<string> Rows { get; } = [];
    internal Button Shut { get; private set; } = null!;
    internal string Told => _told.Text;

    private ContentSet _content = null!;
    private LiveCombat _fight = null!;
    private Label _told = null!;
    private bool _waits;

    /// <summary>In words for whoever sleeps, or for a body that only waits.</summary>
    private string Say(string key, params object[] with) => Ui.Word(_content, $"sleep.{key}{(_waits && _content.Strings.ContainsKey($"ui.sleep.{key}.wait") ? ".wait" : "")}", with);
    public static string Clock(double hour) { var minutes = (int)Math.Round(hour * 60) % (24 * 60); return $"{minutes / 60}:{minutes % 60:00}"; }

    /// <param name="town">The town of the inn.</param>
    public void Setup(ContentSet content, LiveCombat fight, SleepPlace bed, string? town, double hour)
    {
        (_content, _fight, _waits) = (content, fight, !Sleeping.Sleeps(fight.Life)); Layer = 7; Ui.Fill(this, new ColorRect { Color = new Color("0b0f1a") with { A = 0.9f } }); var all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var head = Hud.Text(Hud.Title, 30, Hud.Ink); head.Text = Say($"title.{bed.ToString().ToLowerInvariant()}"); List<Control> rows = [head]; Rows.Add(head.Text);
        void Line(string text, Color color, int size = 15) { Rows.Add(text); rows.Add(Ui.Para(text, color, size)); }
        Line(Say("intro"), Hud.Dim); var coin = fight.BedCoin(bed); Line($"{Say("hour", Clock(hour))} {(coin > 0 ? Say("coin", coin, fight.Life.Belongings?.Coin ?? 0) : Say("free"))}", Hud.Ink);
        var why = fight.MaySleep(bed, town); foreach (var id in fight.OathsAgainstSleep) Line(Say("oath", OathWords.Name(content, id)), new Color("e0a49a"));
        foreach (var (id, until, at) in new[] { ("morning", WakeAt.Morning, content.Config.Spec.Sleep.Morning), ("dusk", WakeAt.Dusk, content.Config.Spec.Sleep.Dusk) })
        {
            var hours = Sleeping.Minutes(content, hour, until) / content.Config.Spec.Time.InGameDayRealMinutes * WorldClock.Hours; var b = Ui.Button(Say("hours", Say(id), Clock(at), $"{hours:0.#}"), id == "morning", () => Press(until)); b.Disabled = why != SleepUse.Done; Choices[id] = b; Rows.Add(b.Text); rows.Add(b);
        }
        _told = Ui.Para(why == SleepUse.Done ? "" : Why(why), Hud.Gold, 15); _told.Visible = why != SleepUse.Done; rows.Add(_told); Rows.Add(_told.Text); Shut = Ui.Button(Say("close"), false, Close); rows.Add(Shut);
        var panel = Ui.Panel([.. rows]); panel.CustomMinimumSize = new Vector2(520, 0); var middle = Ui.Fill(all, new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore }); middle.AddChild(panel);
        (Choices.Values.FirstOrDefault(b => !b.Disabled) ?? Shut).CallDeferred(Control.MethodName.GrabFocus);
    }

    private string Why(SleepUse why) => Say($"no.{why.ToString().ToLowerInvariant()}", $"{Math.Ceiling(_fight.SleepIn):0}");
    private void Press(WakeAt until)
    {
        var came = Sleeps(until); if (came == SleepUse.Done) return;
        _told.Text = came == SleepUse.Oath ? Ui.Word(_content, "oath.warned", string.Join(", ", _fight.OathsAgainstSleep.Select(id => OathWords.Name(_content, id)))) + "." : Why(came); _told.Visible = true;
    }

    public void Close() => Closed?.Invoke();
    public override void _Input(InputEvent e)
    {
        if (e is not (InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.B })) return; GetViewport().SetInputAsHandled(); Close();
    }
}
