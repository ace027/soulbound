using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of what the first big playtest changed: heavy attacks ("heavy-"), who gives up ("last-"), and the start of the game ("start-"). A spell on a sword move ("blade-") is here as well.</summary>
public partial class Main
{
    // ---- heavy attacks -----------------------------------------------------------------------

    private void Wields(string kind) => _fight.Life.Belongings!.Main = new Gear { Kind = kind, Material = "iron", Quality = "standard" };
    /// <summary>One foe right in front of a hero with this weapon.</summary>
    private Creature Facing(string weapon, Kind? kind = null, float gap = 2.1f, double tough = 9, bool trained = true)
    {
        Live("human", trained); Light(10); Wields(weapon); var foe = Meadow(kind); foe.Toughen(tough); Stand(_world.On(foe.Position.X, foe.Position.Z - gap), 0); return foe;
    }
    /// <summary>It stands there and doesn't strike before then.</summary>
    private void Waits(Creature foe, double seconds) => foe.Foe.NextAttack = _fight.Time + seconds;
    private void HearHeavy(Func<float> t) { _player.Charged += () => GD.Print($"{t():0.0}: fully charged"); _player.BrokeOff += () => GD.Print($"{t():0.0}: broken off"); _player.Struck += (_, d, _) => GD.Print($"{t():0.0}: hits for {d:0}{(_fight.SwingThrew ? ", staggers" : "")}"); }

    /// <summary>Quick swings, one click after the other.</summary>
    private async Task HeavyLight(float seconds)
    {
        var foe = Facing("warhammer", Kind.Bandit); await Prepare(0.2f); foe.Provoke(); await Prepare(0.1f); Waits(foe, 20); _camera.Distance = 3.8f; _camera.Pitch = -0.16f; _camera.Yaw = 0.75f; var t = 0f; HearHeavy(() => t);
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.75f), () => { t += Step(); return new Intent { Attack = t > 0.3f && !_player.Attacking, Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>The weapon is held back until this moment, and then it falls.</summary>
    private async Task HeavyHeld(float seconds, string weapon, float gap, float from, float until, float side = 0.75f, float far = 3.8f, float then = 99)
    {
        var foe = Facing(weapon, Kind.Bandit, gap); await Prepare(0.2f); foe.Provoke(); await Prepare(0.1f); Waits(foe, 30); _camera.Distance = far; _camera.Pitch = -0.14f; _camera.Yaw = side; var t = 0f; HearHeavy(() => t);
        if (from <= 0) await Prepare(0.6f, () => new Intent { Heavy = true, Aim = Toward(foe.Position) });
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), side), () => { t += Step(); return new Intent { Heavy = t > from && t < until || t > then, Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>A blow comes while the weapon is held back, and that was that. The second time it works out.</summary>
    private async Task HeavyBroken(float seconds)
    {
        var foe = Facing("warhammer", Kind.Bandit); await Prepare(0.2f); foe.Provoke(); await Prepare(0.1f); Waits(foe, 1.5); _camera.Distance = 3.9f; _camera.Pitch = -0.16f; _camera.Yaw = 0.75f; var t = 0f; var broke = -1f; HearHeavy(() => t); _player.BrokeOff += () => { if (broke < 0) broke = t; };
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.75f), () => { t += Step(); if (broke > 0) Waits(foe, 5); return new Intent { Heavy = t > 0.8f && broke < 0 || broke > 0 && t > broke + 1.4f && t < broke + 3.3f, Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>The same with three weapons, five seconds each.</summary>
    private async Task HeavyWeapons(float seconds)
    {
        string[] all = ["sword", "warhammer", "spear"]; var foe = Facing(all[0], Kind.Bandit); await Prepare(0.2f); foe.Provoke(); await Prepare(0.1f); _camera.Distance = 3.9f; _camera.Pitch = -0.15f; _camera.Yaw = 0.75f; var t = 0f; var n = 0; var at = foe.Position; HearHeavy(() => t);
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.75f), () =>
        {
            t += Step(); Waits(foe, 5); _fight.Effort.Recover(); var part = Math.Min((int)(t / (seconds / all.Length)), all.Length - 1); var into = t - part * seconds / all.Length;
            if (part != n) { n = part; Wields(all[n]); foe.Settle(at); foe.Provoke(); Stand(_world.On(at.X, at.Z - 2.1f), 0); _camera.Yaw = 0.75f; _camera.Snap(_player.Position, _world); }
            return new Intent { Heavy = into is > 0.5f and < 2.9f, Aim = Toward(foe.Position) };
        }, show: true);
    }

    // ---- a spell on a sword move ---------------------------------------------------------------

    private void Spellblade()
    {
        var life = _fight.Life; life.Skills.Clear(); TrainSpells(life); life.Skills.Clear(); Teach(life, "power_strike", "ember_bolt", "tide_bolt", "spellblade"); WillArts.Train(life, 3); foreach (var place in WillPlaces.All) life.Will.Told.Add(place); life.BarOrder.Clear(); life.BarOrder.AddRange(["power_strike", "ember_bolt", "tide_bolt"]); _fight.FillWill(); FillMotes();
    }

    /// <summary>Strikes at these moments, the last one perhaps without a mote left.</summary>
    private async Task BladeStrikes(float seconds, int foes, bool dry, params float[] when)
    {
        Live("human", true); Light(10); var band = foes > 1 ? BandOf(foes) : [Meadow(Kind.Bandit)]; var foe = band[0]; if (foes == 1) foe.Toughen(9); Spellblade(); _fight.Carry("power_strike", "ember_bolt"); _toldOfMarks = true; Stand(_world.On(foe.Position.X, foe.Position.Z - 2.3f), 0); await Prepare(0.2f); foreach (var c in band) c.Provoke(); _camera.Distance = foes > 1 ? 4.6f : 3.7f; _camera.Pitch = -0.17f; _camera.Yaw = 0.75f; var t = 0f; var n = 0; GD.Print($"Carries {_fight.CarriedBy("power_strike")}"); var had = _carriedSeen;
        await Film(seconds, _ => { if (dry) Enlarge(DiceAcross); if (_carriedSeen != had) { had = _carriedSeen; GD.Print($"{t:0.0}: blow and spell, motes {_fight.Life.Motes:0}"); } if (foe.Foe.Alive) Follow(YawOf(Toward(foe.Position)), 0.75f); }, () =>
        {
            t += Step(); if (foes == 1) Waits(foe, 5); if (_fight.Will < 30) _fight.FillWill(); if (dry && n == when.Length - 1 && t > when[^1] - 0.5f) _fight.Life.Motes = Math.Min(_fight.Life.Motes, 0.5); else if (!dry) FillMotes(); var aim = Toward(foe.Position);
            if (n < when.Length && t >= when[n]) { if (_fight.CurrentTechnique is not null) { n++; GD.Print($"{t:0.0}: strikes"); } else return new Intent { Skill = Slot("power_strike"), Aim = aim }; }
            return new Intent { Guard = foes > 1 && band.Any(c => c.BlowIn is < 0.35f), Aim = aim };
        }, show: true);
    }

    /// <summary>The Skills page: the sword move is picked, and a spell set onto it.</summary>
    private async Task BladePage(float seconds)
    {
        Live("human", true); Light(10); await Prepare(0.3f); Spellblade(); OpenSkills(); Fit(); await Prepare(0.2f); var t = 0f; void Pick() { _skills!.Open["power_strike"].GrabFocus(); } void Next() { Push(_skills!.Carry); GD.Print($"{t:0.0}: {_skills.Carry.Text}"); }
        var cues = new Cues((1.4f, Pick), (3.6f, Next), (5.6f, () => { while (_fight.CarriedBy("power_strike") != "ember_bolt") Next(); }));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>The hero and the blade, from close up.</summary>
    private async Task BladeClose(float seconds)
    {
        Live("human", true); Light(17.6); NobodyAbout(); Stand(_world.On(3, 6), 0.4f); await Prepare(0.6f); var p = _player.Position; var t = 0f;
        await Film(seconds, k => { p = p.Lerp(_player.Position, 1 - Mathf.Exp(-16 * Step())); var a = 0.4f + Mathf.Lerp(-0.85f, -0.35f, k); var look = p + Vector3.Up * Mathf.Lerp(1.05f, 1.3f, k); _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(-0.1f, 0.05f, k), Mathf.Cos(a)) * Mathf.Lerp(3.3f, 3.0f, k), look, Lens(30)); }, () => { t += Step(); return new Intent { Attack = t is > 0.3f and < 0.4f }; }, heal: false);
    }

    // ---- who gives up -----------------------------------------------------------------------------

    /// <summary>A boar that is nearly beaten and doesn't care. It falls at a moment, or never.</summary>
    private async Task LastBoar(float seconds, float falls)
    {
        Live("human", true); Light(10); var foe = Meadow(); foe.Toughen(6); Stand(_world.On(foe.Position.X, foe.Position.Z - 5), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 3.9f; _camera.Pitch = -0.17f; _camera.Yaw = 0.7f; var t = 0f; foe.Foe.Hp = foe.Foe.MaxHp * 0.12; var bot = new Bot(7, plain: true);
        await Film(seconds, _ => { if (foe.Foe.Alive) Follow(YawOf(Toward(foe.Position)), 0.7f); }, () =>
        {
            t += Step(); Heal(); if (foe.Yields) GD.Print("It gives up!"); if (!foe.Foe.Alive) return new Intent(); foe.Foe.Hp = t < falls ? Math.Max(foe.Foe.Hp, foe.Foe.MaxHp * 0.08) : Math.Min(foe.Foe.Hp, 2);
            return t < falls ? new Intent { Guard = foe.BlowIn is < 0.4f, Attack = foe.BlowIn is null && !_player.Attacking && foe.Position.DistanceTo(_player.Position) < 2.4f, Aim = Toward(foe.Position) } : bot.Think(_player, _creatures, _fight);
        }, show: true, heal: false);
    }

    /// <summary>A bandit is nearly beaten: he kneels, or he fights on.</summary>
    private async Task LastBandit(float seconds, bool kneels, float when)
    {
        _content.Config.Spec.Sparing.FightsOnChance = kneels ? 0 : 1; Live("human", true); Light(16.8); var foe = Meadow(Kind.Bandit); foe.Toughen(5); Stand(_world.On(foe.Position.X, foe.Position.Z - 2.6f), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 3.7f; _camera.Pitch = -0.16f; _camera.Yaw = 0.65f; var t = 0f; var said = -1f; var bot = new Bot(7, plain: true); _fight.FightsOn += _ => { said = t; GD.Print($"{t:0.0}: fights on"); }; _fight.GaveUp += _ => { said = t; GD.Print($"{t:0.0}: gives up"); };
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 0.65f), () =>
        {
            t += Step(); var max = foe.Foe.MaxHp; if (said < 0) { if (t < when) foe.Foe.Hp = Math.Max(foe.Foe.Hp, max * 0.4); else if (foe.Foe.Hp > max * 0.21) { foe.Foe.Hp = max * 0.201; _fight.Inflict(foe.Foe, "bleed", 1); } }
            else if (!kneels) foe.Foe.Hp = Math.Max(foe.Foe.Hp, max * 0.1); if (kneels && said > 0) return new Intent { Aim = Toward(foe.Position) };
            return bot.Think(_player, _creatures, _fight);
        }, show: true, heal: false);
    }

    /// <summary>The one who kneels and the one with the sword, from the side.</summary>
    private async Task LastFaces(float seconds)
    {
        var foe = await Kneeling(17.6); var way = Toward(foe.Position); var side = new Vector3(way.Z, 0, -way.X); await Prepare(2);
        await Film(seconds, k => { var at = (foe.Position + _player.Position) / 2 + Vector3.Up * 0.95f; _camera.Look(at + (side + way * Mathf.Lerp(-0.45f, -0.15f, k)).Normalized() * Mathf.Lerp(5.4f, 4.8f, k) + Vector3.Up * 0.15f, at, Lens(40)); }, () => new Intent { Aim = way }, show: true, heal: false);
    }

    // ---- the start of the game ------------------------------------------------------------------

    /// <summary>A brand new life in the Old Ruin, until it is over.</summary>
    private async Task StartFalls(float seconds, string race, int room)
    {
        Live(race, false); Descend(); await Prepare(0.2f); var bot = new Bot(7) { Den = _dungeon }; if (room > 0) { Stand(_dungeon.Middle(room) + new Vector3(0, 0, room == 4 ? -3 : -2), 0); await Prepare(0.2f); } foreach (var c in _dungeon.All.Where(d => d.Room == room && !d.Hidden)) c.Provoke(); var t = 0f; var life = _fight.Life;
        await Play(seconds, () => { t += Step(); if (t < seconds - 4) life.Hp = Math.Max(life.Hp, 4); else life.Hp = Math.Min(life.Hp, 3); return t > seconds - 4 ? new Intent { Attack = !_player.Attacking } : bot.Think(_player, _creatures, _fight); });
    }

    /// <summary>Over the meadow to the door of the Old Ruin.</summary>
    private async Task StartRuin(float seconds)
    {
        Live("human", false); Light(16.5); NobodyAbout(); var way = new Vector3(0, 0, 1).Rotated(Vector3.Up, _dungeon.DoorYaw); var from = _dungeon.Door + way * 27; Stand(_world.On(from.X, from.Z), _dungeon.DoorYaw + Mathf.Pi); _camera.Distance = 5; _camera.Pitch = -0.06f; await Prepare(0.6f);
        await Film(seconds, k => Follow(_dungeon.DoorYaw + Mathf.Pi, Mathf.Lerp(0.55f, 0.1f, k)), () => WalkTo(_dungeon.Door + way * 3, 0.55f), heal: false);
    }

    /// <summary>The door says what is behind it. The hero thinks about it, and goes in.</summary>
    private async Task StartDoor(float seconds)
    {
        Live("human", false); Light(16.5); NobodyAbout(); var before = new Vector3(0, 0, 13).Rotated(Vector3.Up, _dungeon.DoorYaw); Stand(_dungeon.Door + before, _dungeon.DoorYaw + Mathf.Pi); var t = 0f; var bot = new Bot(7);
        await Play(seconds, () => { t += Step(); if (_travel >= 0 || Dungeon.Under(_player.Position)) return new Intent(); var want = _hud.Offered == Ui.Word(_content, "enter.strong", _dungeon.Levels.Least, _dungeon.Levels.Most) ? new Intent() : bot.Go(_player, _dungeon.Door) with { Sprint = false }; want.Move *= 0.45f; want.Use = t > seconds - 3; if (want.Use) GD.Print($"{t:0.0}: {_hud.Offered}"); return want; });
    }

    /// <summary>A long way, and nobody on it.</summary>
    private async Task StartEmpty(float seconds)
    {
        Live("human", false); Light(11); NobodyAbout(); var road = Land.Roads[0]; var step = 4; Stand(_world.On(road[3].X, road[3].Y), 0); Intent walk() { var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++; var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y) }; } await Prepare(0.8f, walk); var p = _player.Position;
        await Film(seconds, k => { p = p.Lerp(_player.Position, 1 - Mathf.Exp(-5 * Step())); var a = _player.Yaw + Mathf.Pi + Mathf.Lerp(0.7f, 0.25f, k); var look = p + Vector3.Up * 1.5f; _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(0.12f, 0.45f, k), Mathf.Cos(a)) * Mathf.Lerp(4.5f, 13, Mathf.SmoothStep(0, 1, k)), look, Lens(56)); }, () => { var i = walk(); return i with { Move = i.Move * 0.6f }; }, heal: false);
    }

    /// <summary>Three of the new groups around Dawnwick, one after the other.</summary>
    private async Task StartGroups(float seconds)
    {
        _trained = false; In(FirstWorld); Light(10); Quiet(); _lookIn = 1e9f; Nobody(1e6f); int[] numbers = [2, 1, 3]; var three = new List<List<Creature>>(); foreach (var i in numbers) { var g = _herds![WorldLife.HomeNumbers + i]; await Settle(_world.Wide!.Here(g.X, g.Z), 0); PutHerd(g, g.Count); three.Add(OfHerd(g.Number).ToList()); GD.Print($"{g.Count} {g.Creature} of level {g.Level}"); }
        var bot = new Bot(7); var t = 0f; var n = -1; List<Creature> foes = [];
        async Task Go(int i) { n = i; foes = three[i]; var at = foes[0].Position; var yaw = foes[0].Yaw; await Settle(new Vector2(at.X, at.Z) - new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)) * -9, yaw + Mathf.Pi); }
        await Go(0); foreach (var c in three.SelectMany(g => g)) c.Toughen(2); await Prepare(0.4f); _camera.Release(); _camera.Distance = 4.8f; _camera.Pitch = -0.24f; _camera.Yaw = YawOf(Toward(foes[0].Position)) + 0.4f;
        await Film(seconds, _ => { var at = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); Follow(at is null ? _player.Yaw : YawOf(Toward(at.Position)), 0.45f); }, () =>
        {
            t += Step(); var part = Math.Min((int)(t / (seconds / three.Count)), three.Count - 1); if (part != n) { n = part; foes = three[n]; var at = foes[0].Position; var yaw = foes[0].Yaw; Stand(_world.On(at.X + Mathf.Sin(yaw) * 9, at.Z + Mathf.Cos(yaw) * 9), yaw + Mathf.Pi); _camera.Yaw = yaw + Mathf.Pi + 0.45f; _camera.Snap(_player.Position, _world); }
            var into = t - part * seconds / three.Count; var near = foes.Where(c => c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); if (near is null) return new Intent(); if (!near.Angry && near.Position.DistanceTo(_player.Position) > 2.2f) return new Intent { Move = Toward(near.Position) * (into < 1.4f ? 0.6f : 1) }; return bot.Think(_player, _creatures, _fight);
        }, show: true);
    }

    /// <summary>A fight with a few blocks in it, and what they were worth once it is over.</summary>
    private async Task StartSkill(float seconds)
    {
        _trained = false; var life = Holding(null); life.Counters[Counters.BlocksMade] = 47; BeginLife(life); Light(10); var foe = Meadow(); foe.Toughen(4); Stand(_world.On(foe.Position.X, foe.Position.Z - 5), 0); await Prepare(0.2f); foe.Provoke(); _camera.Distance = 4; _camera.Pitch = -0.17f; _camera.Yaw = 0.7f; var t = 0f; var said = false;
        await Film(seconds, _ => { if (!said && _fight.Life.Skills.ContainsKey("parry")) { said = true; GD.Print($"{t:0.0}: learned"); } if (foe.Foe.Alive) Follow(YawOf(Toward(foe.Position)), 0.7f); }, () => { t += Step(); if (t > 5 && foe.Foe.Alive) foe.Foe.Hp = Math.Min(foe.Foe.Hp, 3); return new Intent { Guard = foe.Foe.Alive && foe.BlowIn is < 0.9f && t < 5, Attack = (foe.BlowIn is null || t > 5) && !_player.Attacking && foe.Foe.Alive && foe.Position.DistanceTo(_player.Position) < 2.4f, Aim = Toward(foe.Position) }; }, show: true);
    }

    /// <summary>In front of the ruin, in the evening.</summary>
    private async Task StartEvening(float seconds)
    {
        Live("human", false); Light(18.2); NobodyAbout(); var way = new Vector3(0, 0, 1).Rotated(Vector3.Up, _dungeon.DoorYaw); var at = _dungeon.Door + way * 11; Stand(_world.On(at.X, at.Z), _dungeon.DoorYaw + Mathf.Pi); await Prepare(0.6f);
        await Film(seconds, k => { Light(18.2 + 0.3 * k); var a = _dungeon.DoorYaw + Mathf.Lerp(0.5f, 0.2f, k); var look = _player.Position + Vector3.Up * Mathf.Lerp(1.4f, 1.9f, k); _camera.Look(look + new Vector3(Mathf.Sin(a), Mathf.Lerp(0.03f, 0.2f, k), Mathf.Cos(a)) * Mathf.Lerp(3, 7.5f, Mathf.SmoothStep(0, 1, k)), look, Lens(50)); }, heal: false);
    }
}
