using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of Loaded Dice ("dice-") and of the senses for the way ("sense-").</summary>
public partial class Main
{
    // ---- Loaded Dice -------------------------------------------------------------------------

    /// <summary>The key goes from a hit to a find to a tame, while the hero stands there.</summary>
    private async Task DiceKey(float seconds)
    {
        Gifted("loaded_dice", awake: false); Light(10); var foe = Meadow(); var at = foe.Position; _creatures.Remove(foe); foe.QueueFree(); Stand(_world.On(at.X, at.Z - 8), 0); await Prepare(8); _camera.Distance = 2.7f; _camera.Pitch = -0.06f; _camera.Yaw = Mathf.Pi - 0.5f; var t = 0f; var n = 0; float[] when = [4.2f, 5.6f, 6.8f];
        await Film(seconds, _ => { Enlarge(DiceAcross); Follow(Mathf.Pi, -0.5f + t * 0.03f); }, () => { t += Step(); var press = n < when.Length && t >= when[n]; if (press) { n++; return new Intent { Gift = true }; } GD.PrintRaw(n > 0 && Mathf.Abs(t - when[n - 1] - 0.3f) < Step() / 2 ? $"{t:0.0}: {_fight.DiceFor}\n" : ""); return new Intent(); }, show: true);
    }
    /// <summary>The bar is what this is about, so an upright picture shows it larger.</summary>
    private int DiceAcross => GetWindow().Size.X < GetWindow().Size.Y ? 820 : 1060;

    /// <summary>Far from the boar until the note about the gift is gone, so that it doesn't notice the hero again and again, and then right in front of it.</summary>
    private async Task FarFrom(Creature foe) { Stand(_world.On(foe.Position.X, foe.Position.Z - 45), 0); await Prepare(8); Stand(_world.On(foe.Position.X, foe.Position.Z - 2.7f), 0); }

    /// <summary>The blow that was chosen before lands as a critical one.</summary>
    private async Task DiceHit(float seconds)
    {
        Gifted("loaded_dice", awake: false); Light(10); var foe = Meadow(); foe.Toughen(8); await FarFrom(foe); _camera.Distance = 3.7f; _camera.Pitch = -0.16f; _camera.Yaw = 0.7f; await Prepare(Step(), () => new Intent { Gift = true }); foe.Provoke(); var t = 0f; var had = _fight.DiceFor; GD.Print($"Set for {had}");
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.7f), () => { t += Step(); if (_fight.DiceFor != had) { had = _fight.DiceFor; GD.Print($"{t:0.0}: rolled, critical {_fight.CriticalBlow}"); } return new Intent { Attack = t > 0.9f && !_player.Attacking && had == LuckFor.Hit, Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>The last blows on a boar, and the find that was chosen.</summary>
    private async Task DiceFind(float seconds)
    {
        Gifted("loaded_dice", awake: false); Light(10); var foe = Meadow(); foe.Toughen(3); await FarFrom(foe); await Prepare(Step(), () => new Intent { Gift = true }); await Prepare(0.2f); await Prepare(Step(), () => new Intent { Gift = true }); foe.Provoke(); _camera.Distance = 3.7f; _camera.Pitch = -0.18f; _camera.Yaw = 0.7f; var t = 0f; var had = _fight.DiceFor; var bot = new Bot(7, plain: true); GD.Print($"Set for {had}");
        await Film(seconds, _ => { if (foe.Foe.Alive) Follow(YawOf(Toward(foe.Position)), 0.7f); }, () =>
        {
            t += Step(); if (_fight.DiceFor != had) { had = _fight.DiceFor; GD.Print($"{t:0.0}: rolled, {string.Join(", ", _fight.Life.Belongings!.Goods.Select(g => $"{g.Key} {g.Value}"))}"); }
            if (t > 1.4f && foe.Foe.Alive) foe.Foe.Hp = Math.Min(foe.Foe.Hp, 3); return foe.Foe.Alive ? bot.Think(_player, _creatures, _fight) : new Intent();
        }, show: true, heal: false);
    }

    /// <summary>The hero, and the key that can be pressed again.</summary>
    private async Task DiceEnd(float seconds)
    {
        Gifted("loaded_dice", awake: false); Light(17.4); var foe = Meadow(); var at = foe.Position; _creatures.Remove(foe); foe.QueueFree(); Stand(_world.On(at.X, at.Z - 8), 0.3f); await Prepare(8); _camera.Distance = 3; _camera.Pitch = -0.04f; _camera.Yaw = 2.5f;
        await Film(seconds, k => { Enlarge(DiceAcross); Follow(Mathf.Lerp(2.5f, 2.9f, k), 0); }, show: true);
    }

    // ---- the senses for the way ----------------------------------------------------------------

    /// <summary>The hero on a road of the big world while the sky closes.</summary>
    private async Task SenseSky(float seconds)
    {
        In(FirstWorld); _world.Hold = new SkyNow(15.5, Weather.Clear, Weather.Storm, 0); Quiet(); Stand(_world.On(3, 6), 2.6f); await Drawn(); await Prepare(0.6f);
        await Film(seconds, k => { _world.Hold = new SkyNow(15.5, Weather.Clear, Weather.Storm, 0.85 * Mathf.SmoothStep(0, 1, k)); _hud.Visible = false; var a = 2.6f + Mathf.Pi + Mathf.Lerp(0.5f, 0.15f, k); var look = _player.Position + Vector3.Up * Mathf.Lerp(1.4f, 1.9f, k); _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(0.1f, -0.12f, k), Mathf.Cos(a)) * Mathf.Lerp(4.6f, 3.6f, k), look, Lens(52)); });
    }

    /// <summary>The map, with the next changes of the weather beside it.</summary>
    private async Task SenseMap(float seconds)
    {
        In(FirstWorld); Quiet(); Teach(_fight.Life, "weather_sense"); Stand(_world.On(3, 6), 0.4f); await Drawn(); await Prepare(0.6f); while (_fight.SkyAhead(_world.Clock, _world.Now).ToList() is var sky && (_world.Sky.Night || sky.Select(w => w.What).Append(_world.Sky.Now).Distinct().Count() < 3)) _world.Age += 60; OpenMap(); if (_map is null) throw new InvalidOperationException("The map didn't open."); if (GetWindow().Size.X < GetWindow().Size.Y) { Enlarge(600); _map.MakeUpright(); } await Prepare(0.2f); GD.Print(_map.Side); await Film(seconds, _ => { });
    }

    /// <summary>Towards a snare that lies in the grass, until its sign shows.</summary>
    private async Task SenseSign(float seconds)
    {
        Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, "keen_eye"); SignChoice.Hidden = false; Light(10); var snare = _snares.First(s => s.Set); var at = Spot(snare.Trap); foreach (var c in _creatures.Where(c => c.Room < 0 && c.Position.DistanceTo(at) < 60).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _snares.RemoveAll(s => s != snare); Stand(_world.On(at.X - 2, at.Z - 29), Mathf.Atan2(2, 29)); await Prepare(0.4f); _camera.Distance = 3.4f; _camera.Pitch = -0.2f; _camera.Yaw = _player.Yaw + 0.25f; var t = 0f; var said = false;
        await Film(seconds, _ => { if (!said && _sensed.Exists(s => s.Kind == SenseKind.Thing)) { said = true; GD.Print($"{t:0.0}: the sign, {_player.Position.DistanceTo(at):0.0} m away"); } Follow(YawOf(Toward(at)), 0.25f); }, () => { t += Step(); return WalkTo(at, 0.9f, 2.6f); }, show: true);
    }

    /// <summary>Ten seconds of looking for food, shortened, and what comes of it.</summary>
    private async Task SenseFood(float seconds)
    {
        In(FirstWorld); Light(16.5); Quiet(); _fight.Life.Skills.Clear(); Teach(_fight.Life, "foraging"); var place = Wide.Earth.Places.First(p => p.Kind == PlaceKind.Dungeon && !Wide.Earth.IsDeep(p.Z)); var at = Wide.Here(place.X + place.Radius + 90, place.Z + 30); await Settle(at, Mathf.Pi); await Drawn(); await Prepare(1.6f); foreach (var c in _creatures.Where(c => c.Position.DistanceTo(_player.Position) < 60).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _camera.Distance = 3.6f; _camera.Pitch = -0.16f; _camera.Yaw = -0.74f; var t = 0f; var got = false;
        await Film(seconds, k => Follow(-0.74f + 0.4f * k, 0), () =>
        {
            t += Step(); if (_fight.Foraging) _fight.Advance(Step() * 2.2f); if (!got && _fight.Life.Belongings!.Goods.ContainsKey(LiveCombat.WildFood)) { got = true; GD.Print($"{t:0.0}: found"); } return new Intent { Using = t > 1 && !got };
        }, show: true);
    }

    /// <summary>The hero looks over the land.</summary>
    private async Task SenseView(float seconds)
    {
        In(FirstWorld); Light(17.8); Quiet(); Stand(_world.On(3, 6), 2.6f); await Drawn(); await Prepare(0.6f);
        await Film(seconds, k => { var a = _player.Yaw + Mathf.Pi + Mathf.Lerp(-0.35f, 0.2f, k); var look = _player.Position + Vector3.Up * Mathf.Lerp(1.5f, 1.9f, k); _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(0.05f, 0.3f, k), Mathf.Cos(a)) * Mathf.Lerp(3.2f, 7.5f, Mathf.SmoothStep(0, 1, k)), look, Lens(52)); });
    }
}
