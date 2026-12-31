using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The page of the bag that says where this life stands with the twelve factions.</summary>
public partial class BagScreen
{
    private bool _standing;
    /// <summary>Opens that page, and leads back from it. A stall doesn't have it.</summary>
    internal Button? Standing { get; private set; }
    /// <summary>The rows of that page, for the tests.</summary>
    internal System.Collections.Generic.List<string> Rows { get; } = [];

    /// <summary>The player chooses the faction that Silver Word speaks for. Null in a shared world, which doesn't have it yet.</summary>
    internal System.Func<string, bool>? SpeaksFor { get; set; }
    private string? _speaks;
    /// <summary>One that is hostile is named in a warning first.</summary>
    private void Speak(string faction)
    {
        if (_speaks != faction && Reputation.TierOf(Life, faction) <= Rules.Tier.Hostile) _speaks = faction; else { _speaks = null; SpeaksFor!(faction); }
        LayStanding(); if (Actions.GetValueOrDefault($"speak:{faction}") is { } on) on.GrabFocus();
    }

    private void LayStanding()
    {
        var chooses = SpeaksFor is not null && _fight.SpeaksForOne; _standing = true; _picked = null; _card.Visible = false; if (Forge is not null) Forge.Visible = false; _middle.OffsetBottom = -82; Beside(true); _title.Text = Say("standing"); _intro.Text = !chooses ? Say("standing.intro") : _fight.SpeaksAnewIn > 0 ? Say("standing.speaks_wait", _fight.SpeaksAnewIn) : Say("standing.speaks_free"); Standing!.Text = Say("heading"); Open.Clear(); Actions.Clear(); Rows.Clear();
        foreach (var old in _columns.GetChildren()) { _columns.RemoveChild(old); old.QueueFree(); }
        var set = _content.Factions; string Names(string[] ids) => string.Join(", ", ids.Select(id => _content.Name("faction", id)));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill }; var rows = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("h_separation", 14); rows.AddThemeConstantOverride("v_separation", 8); scroll.AddChild(rows); _columns.AddChild(scroll);
        foreach (var f in set.Factions)
        {
            var at = Reputation.Of(Life, f.Id); var tier = Reputation.TierOf(Life, f.Id); var name = Hud.Text(Hud.Title, 17, Hud.Ink); name.Text = _content.Name("faction", f.Id); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var word = Hud.Text(Hud.Strong, 14, Main.Standing.Ink(tier)); word.Text = $"{Main.Standing.Tier(_content, tier)}  ·  {Main.Standing.Number(at)}"; word.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var about = f.AgainstAll ? Say("standing.against_all") : string.Join("  ", new[] { f.Allies.Length > 0 ? Say("standing.friends", Names(f.Allies)) : "", f.Feuds.Length > 0 ? Say("standing.foes", Names(f.Feuds)) : "" }.Where(s => s != ""));
            if (Reputation.Bounty(Life, f.Id) is > 0 and var coin) about = $"{Say("standing.bounty", coin)} {about}"; if (f.Id == Reputation.TownRuler && Life.OutsideUntil > Life.WorldMinutes) about = $"{Say("standing.shut", (int)System.Math.Ceiling(Life.OutsideUntil - Life.WorldMinutes))} {about}"; foreach (var (town, until) in Life.Towns.ShutUntil) if (until > Life.WorldMinutes && Reputation.RulerOf(_content, town) == f.Id) about = $"{Say("standing.shut_town", Areas.PlaceName(_content, town), (int)System.Math.Ceiling(until - Life.WorldMinutes))} {about}"; if (about == "") about = Say("standing.alone");
            if (chooses && _fight.SpeaksFor == f.Id) about = $"{Say("standing.speaks")} {about}"; else if (_speaks == f.Id) about = Say("standing.speak_hostile", name.Text, Silver);
            var panel = Ui.Panel(Hud.Stack<HBoxContainer>(14, name, word), Ui.Para(about, Hud.Dim, 13)); if (chooses && _fight.SpeaksFor != f.Id && _fight.SpeaksAnewIn == 0) { var id = f.Id; ((Control)panel.GetChild(0)).AddChild(Actions[$"speak:{id}"] = Ui.Button(Say(_speaks == id ? "standing.speak_sure" : "standing.speak"), false, () => Speak(id))); } panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; panel.CustomMinimumSize = new Vector2(400, 0); rows.AddChild(panel); Rows.Add($"{name.Text}: {word.Text}. {about}");
        }
        Standing.GrabFocus();
    }

    /// <summary>The page of factions needs the height, so its button moves beside the other one.</summary>
    private void Beside(bool on) { Quests!.Visible = !on; (Standing!.OffsetLeft, Standing.OffsetRight, Standing.OffsetTop, Standing.OffsetBottom) = on ? (252, 462, -66, -24) : (28, 238, -118, -76); }

    /// <summary>For how many days a choice holds.</summary>
    private double Silver => _content.RaceSkills.ById["silver_word"].StandingMore!.Days;

    private void LeaveStanding() { _standing = false; _speaks = null; _card.Visible = true; if (Forge is not null) Forge.Visible = true; _middle.OffsetBottom = Low; Beside(false); _title.Text = Say("heading"); _intro.Text = Intro; Standing!.Text = Say("standing"); Lay(null); }
}
