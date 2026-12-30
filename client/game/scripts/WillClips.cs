using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of Battle Will ("will-"): the page where a technique is built, techniques in a fight, a counter, a stance, a cut spell and a Surge. The hero starts with the rank a shot needs.</summary>
public partial class Main
{
    private static string Built(string form, params string[] intents) => new WillTechnique { Form = form, Intents = intents }.Id;

    /// <summary>A hero of this Will rank with these on the bar, in this order, and nothing else.</summary>
    private void Willed(int rank, params string[] bar)
    {
        Live("human", true); HasWill(rank, bar);
    }
    private void HasWill(int rank, params string[] bar)
    {
        var life = _fight.Life; life.Skills.Clear(); Teach(life, [.. bar.Where(id => !WillPlaces.All.Contains(id))]); WillArts.Train(life, rank); life.BarOrder.Clear(); life.BarOrder.AddRange(bar); foreach (var place in WillPlaces.All) life.Will.Told.Add(place); _fight.FillWill();
    }

    // ---- the page ---------------------------------------------------------------------------

    /// <summary>The page with one technique on it, and then one press after the other. A form takes the place of the last one, and so does an intent, unless its name begins with "+".</summary>
    private async Task WillPage(float seconds, int rank, string form, string intent, float opens = 0, params (float At, string What)[] presses)
    {
        Willed(rank); Light(10); var has = "crush"; _camera.Distance = 3.4f; _camera.Yaw = Mathf.Pi - 0.5f; await Prepare(0.4f); if (opens > 0) _hud.Visible = true; else await Opened(); var t = 0f;
        async Task Opened() { Turn(); await Prepare(0.2f); }
        void Turn() { OpenTechniques(); if (_techniques is null) throw new InvalidOperationException("The page didn't open."); Fit(); Take($"intent:{intent}"); Take($"form:{form}"); }
        void Take(string what)
        {
            var more = what.StartsWith('+'); what = what.TrimStart('+'); if (what.StartsWith("form:")) { Push(_techniques!.Open[what]); return; }
            var id = what[7..]; if (id != has) { if (!more) Push(_techniques!.Open[$"intent:{has}"]); Push(_techniques!.Open[what]); if (!more && _techniques.Made.Intents.Contains(has)) Push(_techniques.Open[$"intent:{has}"]); }
            _techniques!.Open[what].GrabFocus(); if (!more) has = id;
        }
        var cues = new Cues([.. opens > 0 ? new (float, Action)[] { (opens, Turn) } : [], .. presses.Select(p => (p.At, (Action)(() => { Take(p.What); GD.Print(_techniques!.Told); })))]);
        await Film(seconds, _ => { t += Step(); cues.Step(t); if (_techniques is not null) Fit(); }, show: opens > 0, heal: false);
    }

    // ---- techniques in a fight ----------------------------------------------------------------

    /// <summary>Raiders come from the front, and the hero sweeps when at least three are in reach.</summary>
    private async Task WillSweep(float seconds, int landed)
    {
        var sweep = Built("sweep", "crush"); Willed(1); var life = _fight.Life; _fight.Try(WillTechnique.Of(sweep)); if (landed > 0) life.Will.Landed[sweep] = landed; Light(10); var foes = BandOf(4); var foe = foes[0]; Stand(_world.On(foe.Position.X, foe.Position.Z - 4.6f), 0); await Prepare(0.2f); foreach (var c in foes) c.Provoke();
        _camera.Distance = 4.8f; _camera.Pitch = -0.24f; _camera.Yaw = 0.5f; var t = 0f; var done = false; bool Near(Creature c) => c.Position.DistanceTo(_player.Position) < 2.5f + c.Bulk && Toward(c.Position).Dot(Vector3.Back) > 0.1f; _fight.Learned += ids => GD.Print($"{t:0.0}: learned {string.Join(' ', ids)}");
        await Film(seconds, _ => Follow(0, 0.5f), () =>
        {
            t += Step(); var there = foes.Count(Near); if (!done && (there >= 3 && t > 1.3f || there >= 2 && t > 2.6f)) { done = true; GD.Print($"{t:0.0}: sweeps with {there} in reach, {_fight.TimesLanded(sweep)} landed before"); return new Intent { Skill = Slot(sweep), Aim = Vector3.Back }; }
            return done && !_player.Attacking && t > 3.4f && landed == 0 ? new Intent { Attack = true, Aim = Toward(foe.Position) } : new Intent { Guard = !done && foes.Any(c => c.BlowIn is < 0.3f), Aim = Vector3.Back };
        }, show: true);
    }

    /// <summary>A lunge into the group, a flurry and a sweep, and blows in between that bring Will back.</summary>
    private async Task WillThree(float seconds)
    {
        string[] built = [Built("lunge", "pierce"), Built("flurry", "swift"), Built("sweep", "crush")]; Willed(2, built); Light(10); var foes = BandOf(4); Stand(_world.On(foes[0].Position.X, foes[0].Position.Z - 9), 0); await Prepare(0.2f); foreach (var c in foes) c.Provoke();
        _camera.Distance = 4.4f; _camera.Pitch = -0.18f; _camera.Yaw = 0.5f; var t = 0f; var n = 0; var next = 0.9f; var pressed = 0f; var bot = new Bot(7, plain: true);
        await Film(seconds, _ => { var at = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (at is not null) Follow(YawOf(Toward(at.Position)), 0.5f, 1.4f); }, () =>
        {
            t += Step(); var foe = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (foe is null) return new Intent();
            if (t > next && !_player.Attacking) { var gap = foe.Position.DistanceTo(_player.Position); if (n % 3 == 0 && n == 0 ? gap < 8 : gap < 2.8f) { if (pressed == 0) pressed = t; if (t - pressed < 0.1f) return new Intent { Skill = n % 3 + 1, Aim = Toward(foe.Position) }; GD.Print($"{pressed:0.0}: {built[n % 3]}, Will {_fight.Will:0}"); n++; pressed = 0; next = t + (n < 3 ? 2.2f : 2.8f); } }
            return bot.Think(_player, _creatures, _fight);
        }, show: true);
    }

    /// <summary>The shield up, and as soon as it has stopped a blow, the counter. The bar says when.</summary>
    private async Task WillCounter(float seconds)
    {
        var counter = Built("counter", "crush"); Willed(2, counter); Light(10); var foe = Meadow(Kind.Bandit); foe.Toughen(9); Stand(_world.On(foe.Position.X, foe.Position.Z - 3), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 4; _camera.Pitch = -0.16f; _camera.Yaw = 0.75f; var t = 0f; var open = -1f; var n = 0; var blows = 0;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.75f), () =>
        {
            t += Step(); _fight.Effort.Recover(); var aim = Toward(foe.Position); if (_fight.WindowLeft(counter) > 0) { if (open < 0) { open = t; GD.Print($"{t:0.0}: NOW, {_fight.WindowLeft(counter):0.00} s, Will {_fight.Will:0}"); } if (t - open > 0.28f && blows == 0 && _fight.Will >= 12) { n++; blows = 2; return new Intent { Skill = 1, Aim = aim }; } return new Intent { Guard = true, Aim = aim }; }
            open = -1; if (blows > 0 && _player.Attacking) return new Intent { Aim = aim }; if (blows > 0 && foe.BlowIn is null or > 0.7f && foe.Position.DistanceTo(_player.Position) < 2.8f) { blows--; return new Intent { Attack = true, Aim = aim }; } if (foe.BlowIn is < 0.5f) blows = 0; if (foe.Position.DistanceTo(_player.Position) > 3) return new Intent { Move = aim * 0.6f }; return new Intent { Guard = foe.BlowIn is < 0.45f, Aim = aim };
        }, show: true);
        GD.Print($"{n} counters");
    }

    /// <summary>A few plain blows, then the stance, and the blows go on until the Will is gone.</summary>
    private async Task WillStance(float seconds)
    {
        var stance = Built("stance", "swift", "crush"); Willed(2, stance); Light(17); var foes = BandOf(2); Stand(_world.On(foes[0].Position.X, foes[0].Position.Z - 3), 0); await Prepare(0.2f); foreach (var c in foes) c.Provoke(); _camera.Distance = 4.2f; _camera.Pitch = -0.17f; _camera.Yaw = 0.6f; var t = 0f; var bot = new Bot(7, plain: true); _fight.StanceChanged += id => GD.Print($"{t:0.0}: stance {id}, Will {_fight.Will:0}");
        await Film(seconds, _ => { var at = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (at is not null) Follow(YawOf(Toward(at.Position)), 0.6f); }, () =>
        {
            t += Step(); if (t > 1.6f && _fight.Stance is null && t < 4) return new Intent { Skill = 1 }; return bot.Think(_player, _creatures, _fight);
        }, show: true);
    }

    /// <summary>Will goes into the sword, and a severing strike cuts what the caster is weaving.</summary>
    private async Task WillCut(float seconds)
    {
        var cut = Built("strike", "sever"); Willed(3, WillPlaces.Imbue, cut); Light(18.2); var boar = Meadow(); var mage = Spawn(Kind.InTheWild("wight"), boar.Position, Mathf.Pi, level: 6); _creatures.Remove(boar); boar.QueueFree(); mage.Toughen(6); Stand(_world.On(mage.Position.X, mage.Position.Z - 5), 0); await Prepare(0.2f); mage.Provoke(); _camera.Distance = 4; _camera.Pitch = -0.16f; _camera.Yaw = 0.7f; var t = 0f; var had = _cutsSeen; var since = 0f;
        await Film(seconds, _ => { if (_cutsSeen > had) { had = _cutsSeen; GD.Print($"{t:0.0}: spell cut"); } Follow(YawOf(Toward(mage.Position)), 0.7f); }, () =>
        {
            t += Step(); if (_fight.Will < 40) _fight.FillWill(); var aim = Toward(mage.Position); var gap = mage.Position.DistanceTo(_player.Position); since = mage.Foe.Casting ? since + Step() : 0;
            if (t > 1.2f && !_fight.WeaponImbued) return new Intent { Skill = 1, Aim = aim }; if (gap > 3.5f) return new Intent { Move = aim, Aim = aim }; return since > 0.2f ? new Intent { Skill = 2, Aim = aim } : new Intent { Aim = aim };
        }, show: true);
    }

    /// <summary>The meter is full: a Surge, and techniques for nothing while it lasts.</summary>
    private async Task WillSurge(float seconds)
    {
        string[] built = [Built("sweep", "crush"), Built("flurry", "swift")]; Willed(3, [WillPlaces.Surge, .. built]); Light(10); var foes = BandOf(4); Stand(_world.On(foes[0].Position.X, foes[0].Position.Z - 4.5f), 0); await Prepare(0.2f); foreach (var c in foes) c.Provoke(); _fight.FillWill(); _camera.Distance = 4.6f; _camera.Pitch = -0.2f; _camera.Yaw = 0.5f; var t = 0f; var n = 0; var next = 0f; var bot = new Bot(7, plain: true); var surged = false;
        await Film(seconds, _ => { var at = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (at is not null) Follow(YawOf(Toward(at.Position)), 0.5f, 1.4f); }, () =>
        {
            t += Step(); if (_fight.Surging && !surged) { surged = true; GD.Print($"{t:0.0}: Surge"); }
            if (t > 1.7f && !surged) return new Intent { Skill = 1 }; if (surged && !_fight.Surging) return bot.Think(_player, _creatures, _fight); if (!surged) { _fight.FillWill(); return new Intent { Guard = foes.Any(c => c.BlowIn is < 0.3f), Aim = Toward(foes[0].Position) }; }
            var foe = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (foe is null) return new Intent(); if (_player.Attacking || t < next || foe.Position.DistanceTo(_player.Position) > 2.6f) return bot.Think(_player, _creatures, _fight); n++; next = t + 0.2f; return new Intent { Skill = 2 + n % 2, Aim = Toward(foe.Position) };
        }, show: true);
        GD.Print($"{n} presses in the Surge");
    }

    /// <summary>The first rooms of the smallest dungeon, with a stance and two techniques, as the test bot plays them.</summary>
    private async Task WillDungeon(float seconds)
    {
        In(FirstWorld); Quiet(); var door = DoorsTo(PlaceKind.Dungeon).MinBy(d => _doors.Plan(d.Place).Rooms.Count * 100 + _doors.Plan(d.Place).Levels.Most)!; await Before(door, 2); await Inside(door); HasWill(3, Built("stance", "steel"), Built("sweep", "crush"), "power_strike"); var den = _den!; var bot = new Bot(7) { Deep = den }; Toughen(den.All); var t = 0f; _fight.StanceChanged += id => GD.Print($"{t:0.0}: stance {id}");
        await Prepare(3, () => bot.Think(_player, _creatures, _fight)); _fight.FillWill(); await Film(seconds, _ => { t += Step(); LeadOn(0.3f); }, () => bot.Think(_player, _creatures, _fight), show: true);
    }

    // ---- the two cinematic ones --------------------------------------------------------------

    /// <summary>The hero draws the sword, Will goes into it, and then the Surge.</summary>
    private async Task WillAura(float seconds)
    {
        In(FirstWorld); var life = _fight.Life; WillArts.Train(life, 3); foreach (var place in WillPlaces.All) life.Will.Told.Add(place); life.BarOrder.Clear(); life.BarOrder.AddRange(WillPlaces.All); Light(17.6); Quiet(); Stand(_world.Shrines[0] + new Vector3(1, 0, 3), 0.4f); _fight.FillWill(); await Prepare(0.6f); var p = _player.Position; var t = 0f;
        await Film(seconds, k => { var a = 0.4f + Mathf.Lerp(-0.9f, 0.5f, Mathf.SmoothStep(0, 1, k)); p = p.Lerp(_player.Position, 1 - Mathf.Exp(-6 * Step())); var look = p + Vector3.Up * Mathf.Lerp(1.05f, 1.35f, Mathf.SmoothStep(0.08f, 0.26f, k)); _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(-0.14f, 0.05f, k), Mathf.Cos(a)) * Mathf.Lerp(3.0f, 4.6f, Mathf.SmoothStep(0.02f, 0.5f, k)), look, Lens(40)); }, () =>
        {
            t += Step(); if (t > 6 && !_fight.Surging && t < 7) _fight.FillWill(); var place = t is > 3.2f and < 3.5f && !_fight.WeaponImbued ? WillPlaces.Imbue : t is > 6.4f and < 6.8f && !_fight.Surging ? WillPlaces.Surge : null; return place is not null ? new Intent { Skill = Slot(place) } : new Intent { Attack = t is > 1.2f and < 1.3f or > 8.6f and < 8.7f or > 10.6f and < 10.7f };
        });
    }

    /// <summary>From behind, in the last light.</summary>
    private async Task WillEvening(float seconds)
    {
        In(FirstWorld); Light(18.7); Quiet(); Stand(_world.Shrines[0] + new Vector3(1, 0, 3), -Mathf.Pi / 2); await Prepare(0.6f);
        await Film(seconds, k => { Light(18.7 + 0.4 * k); var a = _player.Yaw + Mathf.Pi + Mathf.Lerp(0.5f, 0.1f, k); var look = _player.Position + Vector3.Up * 1.35f; _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(0.02f, 0.16f, k), Mathf.Cos(a)) * Mathf.Lerp(2.8f, 5.4f, k), look, Lens(46)); });
    }
}
