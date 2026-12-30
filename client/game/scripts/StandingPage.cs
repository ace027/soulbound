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

    private void LayStanding()
    {
        _standing = true; _picked = null; _card.Visible = false; if (Forge is not null) Forge.Visible = false; _middle.OffsetBottom = -82; Beside(true); _title.Text = Say("standing"); _intro.Text = Say("standing.intro"); Standing!.Text = Say("heading"); Open.Clear(); Actions.Clear(); Rows.Clear();
        foreach (var old in _columns.GetChildren()) { _columns.RemoveChild(old); old.QueueFree(); }
        var set = _content.Factions; string Names(string[] ids) => string.Join(", ", ids.Select(id => _content.Name("faction", id)));
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill }; var rows = new GridContainer { Columns = 2, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("h_separation", 14); rows.AddThemeConstantOverride("v_separation", 8); scroll.AddChild(rows); _columns.AddChild(scroll);
        foreach (var f in set.Factions)
        {
            var at = Reputation.Of(Life, f.Id); var tier = Reputation.TierOf(Life, f.Id); var name = Hud.Text(Hud.Title, 17, Hud.Ink); name.Text = _content.Name("faction", f.Id); name.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            var word = Hud.Text(Hud.Strong, 14, Main.Standing.Ink(tier)); word.Text = $"{Main.Standing.Tier(_content, tier)}  ·  {Main.Standing.Number(at)}"; word.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            var about = f.AgainstAll ? Say("standing.against_all") : string.Join("  ", new[] { f.Allies.Length > 0 ? Say("standing.friends", Names(f.Allies)) : "", f.Feuds.Length > 0 ? Say("standing.foes", Names(f.Feuds)) : "" }.Where(s => s != ""));
            if (Reputation.Bounty(Life, f.Id) is > 0 and var coin) about = $"{Say("standing.bounty", coin)} {about}"; if (f.Id == Reputation.TownRuler && Life.OutsideUntil > Life.ClockMinutes) about = $"{Say("standing.shut", (int)System.Math.Ceiling(Life.OutsideUntil - Life.ClockMinutes))} {about}"; foreach (var (town, until) in Life.Towns.ShutUntil) if (until > Life.ClockMinutes && Reputation.RulerOf(_content, town) == f.Id) about = $"{Say("standing.shut_town", Areas.PlaceName(_content, town), (int)System.Math.Ceiling(until - Life.ClockMinutes))} {about}"; if (about == "") about = Say("standing.alone");
            var panel = Ui.Panel(Hud.Stack<HBoxContainer>(14, name, word), Ui.Para(about, Hud.Dim, 13)); panel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; panel.CustomMinimumSize = new Vector2(400, 0); rows.AddChild(panel); Rows.Add($"{name.Text}: {word.Text}. {about}");
        }
        Standing.GrabFocus();
    }

    /// <summary>The page of factions needs the height, so its button moves beside the other one.</summary>
    private void Beside(bool on) { Quests!.Visible = !on; (Standing!.OffsetLeft, Standing.OffsetRight, Standing.OffsetTop, Standing.OffsetBottom) = on ? (252, 462, -66, -24) : (28, 238, -118, -76); }

    private void LeaveStanding() { _standing = false; _card.Visible = true; if (Forge is not null) Forge.Visible = true; _middle.OffsetBottom = Low; Beside(false); _title.Text = Say("heading"); _intro.Text = Intro; Standing!.Text = Say("standing"); Lay(null); }
}
