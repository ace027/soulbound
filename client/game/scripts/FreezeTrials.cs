using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--freezes": lands each kind of blow in the real world and prints how long the picture stopped on both sides, and that nothing but the picture did. Needs "--fixed-fps 60".</summary>
public partial class Main
{
    private async void TryFreezes()
    {
        try { Closing.Quit(GetTree(), await PlayFreezes()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async Task<int> PlayFreezes()
    {
        var bad = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        static AnimationPlayer Clips(Actor a) => (AnimationPlayer)a.FindChild("AnimationPlayer", true, false);
        Creature? one = null;
        // One frame: the world moves, then Godot moves the pictures. Others of its camp stay out of it, because a blow of theirs would stop the picture as well.
        async Task Step(Intent want) { if (one is not null) foreach (var c in _creatures) if (c != one && c.Angry) c.Forget(); _fight.Life.Hp = Math.Max(_fight.Life.Hp, LifeEngine.Derive(_fight.Life).MaxHp * 0.9); Tick(Beat, want); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { await Step(want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; } return until is null; }
        int Slot(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1;
        async Task<Creature> Against(Kind kind, float gap)
        {
            foreach (var c in _creatures) c.Forget(); await Run(0.8f); _fight.Advance(30); _fight.FillWill(); _fight.Life.Motes = _fight.MaxMotes;
            var foe = _creatures.First(c => c.Kind == kind && c.Room < 0 && c.Solid); Stand(foe.Position + new Vector3(0, 0, -gap), 0); foe.Foe.Hp = 5000; one = foe; foe.Provoke(); await Run(0.05f); return foe;
        }
        // From the blow on: how many frames each side stands still, and whether the clock kept going. Whoever recoils spends two of them on that, and a creature that starts its next move is free at once.
        async Task Watch(string what, Creature foe, float seconds, bool both)
        {
            var (mine, its) = (0, 0); var clock = _fight.Time; const int frames = 24;
            for (var i = 0; i < frames; i++) { if (_player.Frozen) mine++; if (foe.Frozen) its++; await Step(new Intent()); }
            var want = Mathf.RoundToInt(seconds * 60); var passed = _fight.Time - clock;
            Check($"{what}: stops for {mine} frames, the other side for {its}, while the fight goes on for {passed * 60:0}", (both ? mine >= want - 2 && mine <= want + 1 : mine == 0) && its > 0 && its <= want + 1 && Math.Abs(passed - frames * Beat) < 1e-4);
        }
        RenderingServer.RenderLoopEnabled = false; await Run(0.2f);

        var boar = await Against(Kind.Boar, 2.2f); var hits = 0; var step = -1; _player.Struck += (_, _, n) => { hits++; step = n; };
        foreach (var (name, seconds, n) in new[] { ("a light hit", Freezes.Light, 0), ("a heavy hit", Freezes.Heavy, 2) })
        {
            boar = await Against(Kind.Boar, 2.2f); step = -1; var landed = await Run(4, () => new Intent { Attack = true }, () => step == n); if (!landed) { Check($"{name} never landed", false); continue; }
            await Watch(name, boar, seconds, both: true);
        }
        boar = await Against(Kind.Boar, 2.4f); var strong = false; _player.StruckHard += (_, _, _) => strong = true; await Run(2, () => new Intent { Skill = strong ? 0 : Slot("power_strike") }, () => strong); await Watch("Power Strike", boar, Freezes.Strike, both: true);
        var raider = await Against(Kind.Raider, 2.2f); var stops = _blows.GetValueOrDefault(BlowOutcome.Parried); await Run(8, () => new Intent { Guard = raider.BlowIn is < 0.15f }, () => _blows.GetValueOrDefault(BlowOutcome.Parried) > stops); await Watch("a parry", raider, Freezes.Parry, both: true);
        raider = await Against(Kind.Raider, 2.2f); stops = _blows.GetValueOrDefault(BlowOutcome.Hit); await Run(8, null, () => _blows.GetValueOrDefault(BlowOutcome.Hit) > stops); await Watch("being hit", raider, Freezes.Hurt, both: true);
        boar = await Against(Kind.Boar, 9); var life = boar.Foe.Hp; await Run(3, () => new Intent { Skill = _bolts.Flying == 0 && !_fight.Casting ? Slot("tide_bolt") : 0 }, () => boar.Foe.Hp < life); await Watch("a bolt, thrown from afar", boar, Freezes.Spell, both: false);

        // The picture has to catch up: a swing that landed ends on the same frame of its clip as one that missed.
        async Task<double> EndOfSwing(bool hit)
        {
            if (hit) await Against(Kind.Boar, 2.2f); else { foreach (var c in _creatures) c.Forget(); await Run(0.8f); _fight.Advance(30); Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0); await Run(0.1f); }
            var before = hits; await Step(new Intent { Attack = true }); var at = 0.0; var from = _fight.Time; while (_fight.Time < from + _content.Config.Assumed.LiveCombat.SwingSeconds[0] - 3 * Beat) { await Step(new Intent()); at = Clips(_player).CurrentAnimationPosition; }
            if (hits > before != hit) Check($"the swing should {(hit ? "land" : "miss")}", false); return at;
        }
        var (missed, struck) = (await EndOfSwing(false), await EndOfSwing(true)); Check($"a swing that hit has caught up before it ends: {struck:0.000} s into its clip, against {missed:0.000}", Math.Abs(struck - missed) < 1.5 * Beat);

        // Nothing the player asks for waits for the picture.
        stops = _blows.GetValueOrDefault(BlowOutcome.Hit); raider = await Against(Kind.Raider, 2.2f); await Run(8, null, () => _blows.GetValueOrDefault(BlowOutcome.Hit) > stops); await Run(0.5f, null, () => _player.Frozen); var still = _player.Frozen; await Step(new Intent { Dodge = true, Move = Vector3.Forward }); Check($"a dodge breaks the stop: frozen {still}, then {_player.Frozen}, dodging {_fight.Dodging}", still && !_player.Frozen && _fight.Dodging);

        // A creature about to strike is never held back.
        raider = await Against(Kind.Raider, 2.2f); await Run(8, null, () => raider.BlowIn is < 0.25f); Freeze(Freezes.Strike, raider, _player); await Step(new Intent()); await Step(new Intent()); await Step(new Intent()); Check("a creature about to strike keeps moving", _player.Frozen && !raider.Frozen);

        // Someone who doesn't move an inch must not be left standing where the shaking stopped.
        foreach (var c in _creatures) c.Forget(); await Run(0.8f); Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0); await Run(1); _player.Freeze(Freezes.Strike, struck: true); await Run(1); Check("a body that stands still ends up where it was", _player.GetNode<Node3D>("stage").Position == Vector3.Zero);

        // And once it is over, every body is back where it stands.
        await Run(1); Check("afterwards the pictures stand where the bodies do", _creatures.Append<Actor>(_player).All(a => a.GetNode<Node3D>("stage").Position.Length() < 0.01f || !a.Visible));
        GD.Print(bad == 0 ? "All of the freezes work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
