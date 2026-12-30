using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of skills that grow with use, of dark magic, and of skills that sleep. See <see cref="Film"/>.</summary>
public partial class Main
{
    /// <summary>Skills at a band of raiders, each at its second. Between them the player keeps its distance or guards.</summary>
    /// <param name="line">They stand one behind the other instead of around the first.</param>
    /// <param name="health">The share of its health the player begins with. Below 1 nothing heals it but its own skills.</param>
    private async Task Grown(float seconds, int band, float near, (float At, string Skill)[] uses, bool line = false, float health = 1, double hour = 10, float side = 0.25f, string? asleep = null)
    {
        if (_filmLuck is { } luck) _chance = new SavedLuck(luck); Live("human", false); var life = _fight.Life; life.Skills.Clear(); Teach(life, [.. uses.Select(u => u.Skill).Distinct()]); if (asleep is not null) { Teach(life, asleep); _fight.Sleep(asleep, true); } _clashes = _fight.Growth.Clashes().Count > 0; Light(hour); var foes = BandOf(band); var foe = foes[0]; if (line) for (var i = 1; i < foes.Count; i++) foes[i].Settle(foe.Position + new Vector3(0, 0, 1.9f * i));
        Stand(_world.On(foe.Position.X, foe.Position.Z - near), 0); await Prepare(0.3f); life.Hp = LifeEngine.Derive(life).MaxHp * health; _camera.Distance = 4; _camera.Pitch = -0.17f; _camera.Yaw = side; var t = 0f; var n = 0; var asked = false; var struck = -9f; var melee = uses.Any(u => u.Skill is "ember_touch" or "light_flare" or "radiant_burst"); var had = foes.Select(f => f.Foe.Hp).ToArray(); var hp = life.Hp;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), melee ? 0.75f : Mathf.Lerp(0.85f, side, Mathf.SmoothStep(2, 8, foe.Position.DistanceTo(_player.Position))), 3), () =>
        {
            t += Step(); if (foe.BlowIn is not null) struck = t; for (var i = 0; i < foes.Count; i++) if (foes[i].Foe.Hp < had[i] - 0.5) { GD.Print($"{t:0.0}: raider {i + 1} loses {had[i] - foes[i].Foe.Hp:0.0}, {foes[i].Mind.Mood}, reactions {_reactions}, ails {string.Join(",", _fight.Ails(foes[i].Foe))}"); had[i] = foes[i].Foe.Hp; } if (life.Hp > hp + 0.5) GD.Print($"{t:0.0}: healed {life.Hp - hp:0.0}"); hp = life.Hp; if (life.Hp < LifeEngine.Derive(life).MaxHp * 0.15) life.Hp = hp = LifeEngine.Derive(life).MaxHp * 0.15;
            if (asked && life.Motes < _fight.MaxMotes - 0.5) { asked = false; n++; GD.Print($"{t:0.0}: {uses[n - 1].Skill}"); } if (!asked || !_fight.Casting) FillMotes();
            var gap = foe.Position.DistanceTo(_player.Position); var next = n < uses.Length && t >= uses[n].At ? uses[n].Skill : null; var close = foes.Where(c => c.Solid && c.BlowIn is < 0.35f && c.Position.DistanceTo(_player.Position) < 4.5f).MinBy(c => c.BlowIn);
            if (close is not null && !_fight.Casting) return new Intent { Guard = true, Aim = Toward(close.Position) };
            if (melee && gap > (next == "ember_touch" || band == 1 ? 1.8f : 2.4f)) return new Intent { Move = Toward(foe.Position) * 0.8f };
            if (next is not null && !_fight.Casting && (_filmLuck is null || gap > 5 || foe.BlowIn is null && t < struck + 0.4f)) { asked = true; return new Intent { Skill = Slot(next), Aim = Toward(foe.Position) }; } return new Intent { Aim = Toward(foe.Position) };
        }, show: true, heal: health >= 1);
    }

    /// <summary>Badly hurt, away from three raiders, with fire where the player ran. They are filmed from the front, so that the fire can be seen.</summary>
    private async Task TrailOfFire(float seconds)
    {
        Live("human", false); var life = _fight.Life; life.Skills.Clear(); Teach(life, "ember_trail"); Light(17.2); var foes = BandOf(3, 20); Stand(_world.On(foes[0].Position.X, foes[0].Position.Z - 4), Mathf.Pi); await Prepare(0.3f); foreach (var c in foes) c.Provoke(); var least = LifeEngine.Derive(life).MaxHp * 0.18; life.Hp = least; _camera.Distance = 5.5f; _camera.Pitch = -0.28f; _camera.Yaw = Mathf.Pi + 2.3f; var t = 0f; var yaw = Mathf.Pi;
        await Film(seconds, _ => Follow(yaw, 2.35f, 3), () =>
        {
            t += Step(); life.Hp = least; FillMotes(); if (t > 1.5f) yaw += Step() * 0.42f; var way = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); if (t > 0.8f && _fight.TrailSecondsLeft <= 0.1 && !_fight.Casting) return new Intent { Skill = Slot("ember_trail"), Move = way }; return new Intent { Move = way * (foes.Min(c => c.Position.DistanceTo(_player.Position)) > 5 ? 0.75f : 1) };
        }, show: true, heal: false);
    }

    /// <summary>One raider falls to Ember Touch, the fight is over, and the skill has become another one.</summary>
    private async Task HasGrown(float seconds, string into)
    {
        Live("human", false); var life = _fight.Life; life.Skills.Clear(); Teach(life, "ember_touch", "ember_bolt"); life.Skills["ember_bolt"].Level = 10; var touch = life.Skills["ember_touch"]; touch.Points = 1e6; touch.Level = 10; if (into == "flame_burst") touch.UsesGroup = 9; else touch.UsesSingle = 9; Light(10); var foe = BandOf(1, 1)[0]; foe.Foe.Hp = 26; Stand(_world.On(foe.Position.X, foe.Position.Z - 7), 0); await Prepare(0.3f); _camera.Distance = 3.8f; _camera.Pitch = -0.16f; _camera.Yaw = 0.7f; var t = 0f; var done = false;
        await Film(seconds, _ => Follow(0, foe.Solid ? 0.7f : 0.35f), () =>
        {
            t += Step(); FillMotes(); if (!done && life.Skills.ContainsKey(into)) { done = true; GD.Print($"Grew at {t:0.0}"); } if (!foe.Solid || !foe.Foe.Alive) return t > 4 && !done ? new Intent { Move = Vector3.Back * 0.45f } : new Intent();
            return foe.Position.DistanceTo(_player.Position) > 1.8f ? new Intent { Move = Toward(foe.Position) * 0.8f } : _fight.Casting ? new Intent() : new Intent { Skill = Slot("ember_touch"), Aim = Toward(foe.Position) };
        }, show: true, heal: false);
    }

    /// <summary>The Skills page: what Ember Touch and Light Flare will become, and what they still wait for.</summary>
    private async Task WhatItBecomes(float seconds)
    {
        Live("human", false); var life = _fight.Life; Teach(life, "ember_touch", "light_flare", "ember_bolt", "power_strike", "parry", "endurance"); var touch = life.Skills["ember_touch"]; touch.UsesGroup = 9; touch.UsesSingle = 2; touch.Level = 4; life.Skills["light_flare"].Level = 7; Light(10); await Prepare(0.3f); OpenSkills(); var t = 0f; void See(string id) => _skills!.Open[id].GrabFocus(); See("ember_bolt");
        var cues = new Cues((1.2f, () => See("ember_touch")), (seconds * 0.62f, () => See("light_flare"))); await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>The Skills page: Umbra Bolt is put to sleep, and lies there.</summary>
    private async Task PutToSleep(float seconds)
    {
        Live("human", false); var life = _fight.Life; life.Skills.Clear(); Teach(life, "radiant_bolt", "umbra_bolt", "ember_touch", "power_strike"); Light(10); await Prepare(0.3f); OpenSkills(); var t = 0f; _skills!.Open["radiant_bolt"].GrabFocus();
        var cues = new Cues((1.4f, () => _skills!.Open["umbra_bolt"].GrabFocus()), (3.4f, () => _skills!.Rest.GrabFocus()), (4.4f, () => { Push(_skills!.Rest); GD.Print($"Asleep: {_fight.Asleep("umbra_bolt")}"); })); await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    private ulong? _filmLuck;

    /// <summary>Light against dark: with both awake each bolt has half its strength, and with the dark one asleep the light one has all of it.</summary>
    private async Task Opposed(float seconds, bool sleeps)
    {
        _filmLuck = ulong.Parse(Asked("--luck") ?? "2");   // without a critical hit, and far enough apart that the two don't react, so that the numbers can be compared
        if (!sleeps) { await Grown(seconds, 1, 13, [(0.7f, "radiant_bolt"), (4.9f, "umbra_bolt"), (9, "radiant_bolt")]); return; }
        await Grown(seconds, 1, 13, [(0.7f, "radiant_bolt"), (3.4f, "radiant_bolt")], asleep: "umbra_bolt");
    }
}
