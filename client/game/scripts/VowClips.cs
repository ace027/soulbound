using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of an oath ("vow-"): sworn at a wayshrine, held through a fight, warned about, and broken. See <see cref="Film"/>.</summary>
public partial class Main
{
    private const string Promise = "iron_body";

    /// <summary>Somebody who has sworn it, badly hurt, with draughts on the belt and a boar that waits for its moment.</summary>
    private async Task<Creature> Hurt(double hour, float gap)
    {
        Live("human", true); Light(hour); var foe = Meadow(); foe.Toughen(8); var life = _fight.Life; life.Belongings!.Goods["healing_draught"] = 2; Stand(_world.On(foe.Position.X, foe.Position.Z - gap), 0); foe.Yaw = Mathf.Pi; await Prepare(0.2f);
        if (life.Vows.Swear(Promise, false, null) is not OathRefusal.None and var why) GD.PrintErr($"It can't be sworn: {why}"); await Prepare(1.2f); life.Hp = LifeEngine.Derive(life).MaxHp * 0.07; return foe;
    }

    /// <summary>A draught is chosen and held back.</summary>
    /// <param name="press">When.</param>
    /// <param name="close">Near the words, which stay for as long as they are read out.</param>
    /// <param name="again">It has been held back once already, and this time it is drunk.</param>
    private async Task VowHeld(float seconds, float press, bool close = false, bool again = false)
    {
        var foe = await Hurt(again ? 19.4 : 19.2, 6.5f); var life = _fight.Life; var low = life.Hp; var t = 0f; var pressed = false; var from = foe.Position; if (again) NobodyAbout(); else foe.Provoke(); if (again) { await Prepare(Step(), () => new Intent { Take = true }); await Prepare(3.2f, () => { life.Hp = low; return new Intent(); }); }
        var yaw = YawOf(Toward(from)); _camera.Distance = close ? 2.7f : 3.6f; _camera.Pitch = -0.1f; _camera.Yaw = yaw + (again ? 2.5f : close ? 0.5f : 0.75f); _camera.Snap(_player.Position, _world);
        await Film(seconds, k => { _hud.Narrow(close ? 740 : 900); if (close) { if (GetWindow().Size.X < GetWindow().Size.Y) Enlarge(DiceAcross); if (pressed && t < seconds - 0.6f) _hud.Stay(); } Follow(yaw, Mathf.Lerp(again ? 2.5f : close ? 0.5f : 0.75f, again ? 2.9f : close ? 0.35f : 0.45f, k)); }, () =>
        {
            t += Step(); if (!again) Waits(foe, 9); if (!pressed) life.Hp = low; if (pressed || t < press) return new Intent { Aim = Toward(from) }; pressed = true; GD.Print($"{t:0.0}: reaches for the draught"); return new Intent { Take = true };
        }, show: true, heal: false); GD.Print($"\"{_hud.Noticed}\", health {life.Hp:0}, oathbreaker: {life.Oathbreaker}");
    }

    /// <summary>One blow after the other, all of them on the shield.</summary>
    private async Task VowBlocks(float seconds)
    {
        var foe = await Hurt(15.5, 3.4f); foe.Provoke(); Heal(); var n = 0; _camera.Distance = 3.8f; _camera.Pitch = -0.14f; _camera.Yaw = 1.15f; Intent Go() { if (foe.Foe.NextAttack > _fight.Time + 0.55) { Waits(foe, 0.5); n++; } return new Intent { Guard = true, Aim = Toward(foe.Position) }; }
        await Prepare(1.2f, Go); n = 0; var before = _fight.Life.Counter(Counters.BlocksMade); await Film(seconds, k => Follow(YawOf(Toward(foe.Position)), Mathf.Lerp(1.15f, 0.8f, k)), Go, show: true); GD.Print($"{_fight.Life.Counter(Counters.BlocksMade) - before:0} blocks, {n} blows");
    }

    /// <summary>The page of the oaths at a wayshrine. It goes down to one of them, asks, and asks again.</summary>
    private async Task VowPage(float seconds)
    {
        In(FirstWorld); Light(17); Quiet(); await Drawn(); _fight.Life.Belongings!.Goods["healing_draught"] = 2; Stand(_world.On(0, 4.2f), Mathf.Pi); await Prepare(0.4f); _camera.Release(); _camera.Distance = 4.2f; _camera.Pitch = -0.12f; _camera.Yaw = Mathf.Pi + 0.35f; _camera.Snap(_player.Position, _world); var t = 0f;
        void Press() { if (_vowing?.Choices.GetValueOrDefault(Promise) is { } b) { GD.Print($"{t:0.0}: \"{b.Text}\""); Push(b); } else GD.PrintErr($"{t:0.0}: the oath can't be pressed"); }
        var cues = new Cues((1.3f, OpenOaths), (5.8f, Press), (8.2f, Press));
        await Film(seconds, k => { t += Step(); cues.Step(t); Fit(); if (_vowing is not null) _vowing.Glide(Promise, t < 2.4f ? 0 : 2.4f * Step()); else Follow(Mathf.Pi + 0.35f, 0); }, show: true, heal: false); GD.Print($"sworn: {string.Join(", ", _fight.Vows.Named)}");
    }

    /// <summary>Alone at the shrine in the evening.</summary>
    private async Task VowAlone(float seconds)
    {
        In(FirstWorld); Light(18.2); Quiet(); await Drawn(); Stand(_world.On(0.6f, 3.6f), Mathf.Pi); await Prepare(0.6f); var p = _player.Position;
        await Film(seconds, k => { var a = Mathf.Lerp(0.55f, 0.35f, k); var look = p + new Vector3(-0.2f, Mathf.Lerp(1.5f, 1.35f, k), -1.2f); _camera.Look(p + new Vector3(Mathf.Sin(a), 0.42f, Mathf.Cos(a)) * Mathf.Lerp(4.2f, 5.2f, k) + Vector3.Up * 0.6f, look, Lens(40)); }, heal: false);
    }
}
