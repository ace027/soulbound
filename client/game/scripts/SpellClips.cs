using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of marks, reactions and the newer bolts, and of a strong foe that Power Strike throws off balance for less and less time. See <see cref="Film"/>.</summary>
public partial class Main
{
    /// <summary>Raiders on the open meadow and nobody else near: the first is the one the spells go to, the others stand around it.</summary>
    private List<Creature> BandOf(int count, double tough = 8)
    {
        var spot = OnMeadow; var band = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).Take(count).ToList(); foreach (var c in _creatures.Where(c => !band.Contains(c) && c.Room < 0 && c.Position.DistanceTo(spot) < 70).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _snares.Clear(); for (var i = 0; i < band.Count; i++) { band[i].Toughen(tough); band[i].Settle(spot + (i == 0 ? Vector3.Zero : new Vector3(i % 2 == 0 ? -2.1f : 2.1f, 0, 1.1f))); band[i].Yaw = Mathf.Pi; } return band;
    }

    /// <summary>Spells at the first raider, each at its second. Between them the player holds the shield up against whoever comes near.</summary>
    /// <param name="near">How far to stand from it.</param>
    /// <param name="after">What the player does once the last spell has landed, from the seconds since then.</param>
    private async Task Mix(float seconds, int band, float near, (float At, string Spell)[] spells, Func<Creature, float, Intent>? after = null, bool sign = false, double hour = 10)
    {
        Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, [.. spells.Select(s => s.Spell).Distinct()]); Light(hour); var foes = BandOf(band); var foe = foes[0]; Stand(_world.On(foe.Position.X, foe.Position.Z - near), 0); await Prepare(0.3f); _camera.Distance = 3.9f; _camera.Pitch = -0.16f; _camera.Yaw = 0.3f; var t = 0f; var n = 0; var began = false; var last = -1f; var from = _cast; var had = _reactions; var eye = Vector3.Zero;
        await Film(seconds, _ =>
        {
            if (!sign) { var gap = foe.Position.DistanceTo(_player.Position); Follow(YawOf(Toward(foe.Position)), Mathf.Lerp(1.05f, 0.3f, Mathf.SmoothStep(2, 8, gap)), 3); return; }   // from the side as soon as it is near, so that the player doesn't hide it
            // Close to the one that is marked, with the sign over it.
            var way = Toward(foe.Position); var want = foe.Position - way * 1.6f + new Vector3(way.Z, 0, -way.X) * 4.6f + Vector3.Up * 1.5f; eye = eye == Vector3.Zero ? want : eye.Lerp(want, 1 - Mathf.Exp(-3 * Step())); _camera.Look(eye, foe.Position + Vector3.Up * 1.5f, Lens(34));
        }, () =>
        {
            t += Step(); FillMotes(); if (_reactions > had) { had = _reactions; GD.Print($"Reaction at {t:0.0}"); } if (last < 0 && n == spells.Length && _cast - from >= n && _bolts.Flying == 0) last = t;
            var close = foes.Where(c => c.Solid && c.BlowIn is < 0.35f && c.Position.DistanceTo(_player.Position) < 4.5f).MinBy(c => c.BlowIn); if (n < spells.Length && t >= spells[n].At && !_fight.Casting) { if (_cast - from < n + 1 && !began) { began = true; return new Intent { Skill = Slot(spells[n].Spell), Aim = Toward(foe.Position) }; } }
            if (began && _cast - from > n) { began = false; n++; } else if (began && !_fight.Casting) began = false;
            if (close is not null && !_fight.Casting) return new Intent { Guard = true, Aim = Toward(close.Position) }; return last >= 0 && after is not null ? after(foe, t - last) : new Intent { Aim = Toward(foe.Position) };
        }, show: true);
    }

    /// <summary>Into the steam, and a few blows from there.</summary>
    private Intent OutOfSteam(Creature foe, float since)
    {
        var gap = foe.Position.DistanceTo(_player.Position); if (since < 1.2f) return new Intent { Aim = Toward(foe.Position) }; return gap > 1.9f ? new Intent { Move = Toward(foe.Position) * 0.75f } : new Intent { Attack = true, Aim = Toward(foe.Position) };
    }

    /// <summary>The five bolts of a beginner in the evening light, seen from the side, one after the other.</summary>
    private async Task AllBolts(float seconds)
    {
        Live("human", false); _fight.Life.Skills.Clear(); string[] order = ["ember_bolt", "stone_bolt", "tide_bolt", "radiant_bolt", "gale_bolt"]; Teach(_fight.Life, order); Light(17.6); var foe = BandOf(1, 30)[0]; Stand(_world.On(foe.Position.X, foe.Position.Z - 11), 0); await Prepare(0.3f); var t = 0f; var next = 0.6f; var n = 0; var home = _player.Position;
        await Film(seconds, k => { var eye = home + new Vector3(Mathf.Lerp(-5.2f, -4.2f, k), 0, Mathf.Lerp(-3.4f, -4.4f, k)); eye.Y = _world.Height(eye.X, eye.Z) + 1.9f; _camera.Look(eye, home + new Vector3(0, 1.2f, 4), Lens(50)); }, () =>
        {
            t += Step(); FillMotes(); if (foe.Position.DistanceTo(home) < 7) foe.MoveTo(foe.Position + new Vector3(0, 0, 6)); if (t < next || _fight.Casting) return new Intent(); next = t + 1.15f; return new Intent { Skill = Slot(order[n++ % order.Length]), Aim = Toward(foe.Position) };
        });
    }

    /// <summary>In the dungeon: the light of the wisps leaves its mark on the player.</summary>
    private async Task MarkedByFoe(float seconds)
    {
        Live("human", true); Descend(); await Prepare(0.2f); var foe = _dungeon.All.First(c => c.Kind == Kind.Wisps); foreach (var c in _dungeon.All.Where(c => c != foe).ToList()) c.MoveTo(c.Position + new Vector3(0, 0, 300)); Stand(foe.Position + new Vector3(5.5f, 0, 1), -Mathf.Pi / 2); await Prepare(0.2f); foe.Toughen(6); foe.Provoke(); _camera.Distance = 4.2f; _camera.Pitch = -0.22f; _camera.Yaw = -1.2f; var t = 0f; var marked = -1f;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.75f), () => { t += Step(); if (marked < 0 && _fight.MarkOnMe is not null) { marked = t; GD.Print($"Marked by {_fight.MarkOnMe} at {t:0.0}"); } return marked >= 0 && t > marked + 2 && foe.Position.DistanceTo(_player.Position) is var gap ? gap > 2 ? new Intent { Move = Toward(foe.Position) } : new Intent { Attack = true, Aim = Toward(foe.Position) } : new Intent { Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>The page with every bolt there is, from the first to the last.</summary>
    private async Task AllOnThePage(float seconds)
    {
        Live("human", false); Light(10); await Prepare(0.3f); OpenWeaving(); var t = 0f; var ids = _weaving!.Pieces.Keys.ToList(); var pace = (seconds - 3) / ids.Count; var cues = new Cues([.. ids.Select((id, i) => (1.5f + i * pace, (Action)(() => _weaving!.Pieces[id].GrabFocus())))]);
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>Spells in a suit of plate, until one comes apart and another strikes back.</summary>
    private async Task InPlate(float seconds)
    {
        _chance = new SavedLuck(ulong.Parse(Asked("--luck") ?? "3")); Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, "ember_bolt"); Light(10); var suit = new Gear { Kind = "plate", Material = "iron", Quality = "standard" }; _fight.Life.Belongings!.Bag.Add(suit); if (_fight.Wear(suit) != ItemUse.Done) throw new InvalidOperationException("The plate can't be worn.");
        var foe = BandOf(1)[0]; Stand(_world.On(foe.Position.X, foe.Position.Z - 13), 0); await Prepare(0.3f); _camera.Distance = 3.8f; _camera.Pitch = -0.15f; _camera.Yaw = 0.5f; var t = 0f; var next = 0.7f; _fight.Fizzled += () => GD.Print($"Came apart at {t:0.0}, health {_fight.Life.Hp:0}"); var hp = _fight.Life.Hp;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.5f), () => { t += Step(); FillMotes(); if (_fight.Life.Hp < hp - 1) GD.Print($"Lost {hp - _fight.Life.Hp:0} at {t:0.0}"); hp = _fight.Life.Hp; if (foe.BlowIn is < 0.35f) return new Intent { Guard = true, Aim = Toward(foe.Position) }; if (t < next || _fight.Casting) return new Intent { Aim = Toward(foe.Position) }; next = t + 1.5f; return new Intent { Skill = 1, Aim = Toward(foe.Position) }; }, show: true, heal: false);
    }

    /// <summary>Four Power Strikes on the Knight: each one holds it for a shorter time, and against the fourth it stands firm. Then it strikes back.</summary>
    private async Task StandsFirm(float seconds, int strikes)
    {
        Live("human", true); Teach(_fight.Life, "power_strike"); Light(10); var foe = Alone(Kind.Knight); foe.Toughen(12); Stand(_world.On(foe.Position.X, foe.Position.Z - 3.2f), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 4; _camera.Pitch = -0.2f; _camera.Yaw = 0.6f; var t = 0f; var n = 0; var next = 0.6f; var used = _skillsUsed;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.62f), () =>
        {
            t += Step(); _fight.FillWill(); var gap = foe.Position.DistanceTo(_player.Position); if (_skillsUsed > used) { used = _skillsUsed; n++; next = t + 1.1f; GD.Print($"Strike {n} at {t:0.0}, held for {_fight.StrikeThrew:0.00}"); }
            if (n >= strikes) return new Intent { Aim = Toward(foe.Position) };
            if (gap > 2.1f) return new Intent { Move = Toward(foe.Position), Aim = Toward(foe.Position) }; return t >= next && _fight.CurrentTechnique is null ? new Intent { Skill = Slot("power_strike"), Aim = Toward(foe.Position) } : new Intent { Aim = Toward(foe.Position) };
        }, show: true);
    }

    /// <summary>A number and what it means, large on a dark ground.</summary>
    private async Task Card(float seconds, string id, int numbers = 2)
    {
        Live("human", false); await Prepare(0.1f); var all = Ui.Fill(Over(30), new ColorRect { Color = new Color("0b101c") }); var upright = GetWindow().Size.X < GetWindow().Size.Y; Enlarge(upright ? 720 : 1060); var lines = Hud.Stack<VBoxContainer>(26); lines.Alignment = BoxContainer.AlignmentMode.Center; Ui.Fill(all, lines); var shown = new List<Control>();
        for (var i = 1; i <= numbers; i++) foreach (var (key, size, color) in new[] { ("number", 92, i < numbers ? Hud.Ink : Hud.Gold), ("words", 28, Hud.Dim) }) { var l = Hud.Text(key == "number" ? Hud.Title : Hud.Body, size, color); l.Text = Ui.Word(_content, $"film.{id}.{key}_{i}"); l.HorizontalAlignment = HorizontalAlignment.Center; l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; lines.AddChild(l); shown.Add(l); }
        await Film(seconds, k => { for (var i = 0; i < shown.Count; i++) shown[i].Modulate = new Color(1, 1, 1, Mathf.Clamp((k * seconds - (i < 2 ? 0.4f : i / 2 * seconds * 0.84f / numbers)) * 2.5f, 0, 1)); }, heal: false);
    }
}
