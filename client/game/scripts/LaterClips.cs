using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of what came after the second set of videos: beasts, quests, raids and work. See <see cref="Film"/>.</summary>
public partial class Main
{
    private Creature HomeBoar(Vector3 at, float yaw)
    {
        var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0); foreach (var c in _creatures.Where(c => c != boar && c.Room < 0 && c.Position.DistanceTo(at) < 70).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        boar.Settle(at); boar.Yaw = yaw; return boar;
    }

    /// <summary>The open meadow where no sunflowers stand in the picture.</summary>
    private Vector3 OnMeadow => _creatures.First(c => c.Kind == Kind.Raider && c.Room < 0).Position;
    private Intent WalkTo(Vector3 at, float pace = 0.6f, float near = 0.3f) => ((at - _player.Position) with { Y = 0 }).Length() > near ? new Intent { Move = Toward(at) * pace } : new Intent();
    private void Knows(string skill) => _fight.Life.Skills[skill] = new SkillState { Id = skill, LastUsedMinute = _fight.Life.ClockMinutes };
    private void Goods(params (string Id, int Count)[] all) { foreach (var (id, n) in all) _fight.Life.Belongings!.Goods[id] = n; }

    /// <summary>Up behind a boar, something to eat laid down, and the minute beside it, which runs by quickly.</summary>
    private async Task Feeding(float seconds)
    {
        Live("human", false); Light(9.5); var boar = HomeBoar(OnMeadow, 0.4f); Goods(("apple", 5)); var way = new Vector3(Mathf.Sin(0.4f), 0, Mathf.Cos(0.4f)); var from = boar.Position - way * 8.5f; Stand(_world.On(from.X, from.Z), 0.4f);
        _camera.Distance = 3.6f; _camera.Pitch = -0.2f; _camera.Yaw = 0.4f + 0.4f; var t = 0f; var began = false; var fed = -1f; var home = boar.Position; var friend = -1f; _fight.CourtEnded += (_, _, _) => friend = t;
        await Prepare(0.2f, () => { boar.Yaw = 0.4f; return new Intent(); });
        await Film(seconds, _ =>
        {
            // The rest of the minute, many steps in one picture, until the last few seconds of the shot.
            if (fed > 0 && friend < 0 && t > fed + 1.6f) for (var i = 0; i < Mathf.CeilToInt(60 / Math.Max(1, seconds - 3 - fed - 1.6f)) && friend < 0; i++) Tick(Step(), new Intent());
            Follow(0.4f, fed < 0 ? 0.4f : 0.4f + (t - fed) * 0.02f);
        }, () =>
        {
            t += Step(); if (!began) { began = true; return new Intent { Sneak = true }; }
            if (fed < 0) { if (boar.Angry || boar.Wary) boar.Forget(); boar.Yaw = 0.4f; if (boar.Position.DistanceTo(home) > 0.6f) boar.MoveTo(home); }
            if (fed < 0 && _player.Position.DistanceTo(boar.Position) > 2.9f) return new Intent { Move = Toward(boar.Position) * 0.6f };
            if (fed < 0 && _fight.Courting is not null) fed = t;
            if (fed < 0 && t > 4 && boar.Calmly) return new Intent { Use = true };
            return new Intent();
        }, show: true, heal: false);
    }

    /// <summary>A boar at the player's side, against a raider.</summary>
    private async Task WithCompanion(float seconds)
    {
        Live("human", true); Light(15.5); var foe = Meadow(Kind.Raider); foe.Toughen(4); Stand(_world.On(foe.Position.X, foe.Position.Z - 10), 0); _snares.Clear(); StartWith(1); await Prepare(0.8f); foe.Yaw = Mathf.Pi; var bot = new Bot(7, plain: true); var t = 0f; _camera.Distance = 3.8f; _camera.Pitch = -0.2f; _camera.Yaw = 1.45f;
        await Film(seconds, _ => Follow(YawOf(Toward(foe.Position)), 1.45f), () => { t += Step(); if (t < 1.4f) return new Intent { Move = Toward(foe.Position) * 0.8f }; if (!foe.Angry && foe.Foe.Alive) foe.Provoke(); return foe.Foe.Alive ? bot.Think(_player, _creatures, _fight) : new Intent(); }, show: true);
    }

    /// <summary>The mount is called, comes running, and carries the player over the fields. The hero stands on its back, so the camera goes to the side.</summary>
    private async Task Riding(float seconds, bool show, bool golem = false)
    {
        Live("human", true); Light(show ? 10 : 17.2); var road = Land.Roads[0]; foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        var step = 2; Stand(_world.On(road[1].X, road[1].Y), YawOf(new Vector3(road[2].X - road[1].X, 0, road[2].Y - road[1].Y))); if (golem) WithGolem("iron", mount: true); else { StartWith(1); _fight.Saddle(_fight.Pack.Companions[0]); GatherBeasts(); } var called = false; var t = 0f;
        Intent Along()
        {
            var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 3) step++;
            var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = true };
        }
        Intent Go() { t += Step(); if (!called) { called = true; return new Intent { Ride = true }; } return _fight.Riding ? Along() : new Intent(); }
        _camera.Distance = 4.6f; _camera.Pitch = -0.1f; _camera.Yaw = _player.Yaw + 2.2f; if (!show || golem) await Prepare(show ? 4 : 5, Go);
        if (show) await Film(seconds, _ => Follow(_player.Yaw, _fight.Riding ? 1.35f : 2.2f, 1.6f), Go, show: true, heal: false);
        else await Film(seconds, k => { var side = new Vector3(_player.Facing.Z, 0, -_player.Facing.X); var p = _player.Position; var eye = p + side * Mathf.Lerp(-5.5f, -4.2f, k) + _player.Facing * Mathf.Lerp(3.5f, 0.5f, k); eye.Y = _world.Height(eye.X, eye.Z) + 1.0f; _camera.Look(eye, p + Vector3.Up * 1.25f, Lens(46)); }, Go, heal: false);
    }

    // ---- quests ------------------------------------------------------------------------------------

    private void WellThoughtOf() { foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 30 }; }
    private void OnBoard(params string[] ids) { var board = _fight.Life.Quests.Board; foreach (var id in ids.Reverse()) { board.Remove(id); board.Insert(0, id); } }
    private void PushQuest(string id) { if (_quests?.Choices.GetValueOrDefault(id) is { } b) Push(b); }
    private void PushTalk(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { } b) Push(b); }

    /// <summary>The board in the square, from near, with the people of the town around it.</summary>
    private async Task BoardInTheSquare(float seconds)
    {
        Light(9.5); Quiet(); Stand(_world.On(Land.Town.X, Land.Town.Y - 48), 0); await Prepare(0.3f); var at = Over(Land.Town.X - 6.4f, 1.3f, Land.Town.Y - 15.5f); var (begin, end) = (Over(BoardAt.X + 3.5f, 1.7f, BoardAt.Y + 7), Over(BoardAt.X + 0.9f, 1.4f, BoardAt.Y + 3.6f));
        await Film(seconds, t => { _player.Visible = false; _camera.Look(begin.Lerp(end, Mathf.SmoothStep(0, 1, t)), at, Lens(44)); });
    }

    /// <summary>Up to the board, and through its list. The Fence That Lost is taken, with a promise if there is time.</summary>
    private async Task ReadsBoard(float seconds)
    {
        Live("human", false); Light(9.5); Quiet(); WellThoughtOf(); var from = new Vector2(BoardAt.X + 1.2f, BoardAt.Y + 5.5f); Stand(_world.On(from.X, from.Y), Mathf.Pi); await Prepare(0.3f); LookAtBoard(); OnBoard("fence", "third", "before_sun"); var opened = -1f; var t = 0f; _camera.Distance = 3.4f; _camera.Pitch = -0.1f; _camera.Yaw = Mathf.Pi - 0.5f;
        var cues = new Cues((6.2f, () => PushQuest("third")), (9.2f, () => PushQuest("fence")), (11f, () => PushQuest("promise")));
        await Film(seconds, _ => { t += Step(); if (_quests is not null) { if (opened < 0) opened = t; Fit(); cues.Step(t - opened); } else Follow(Mathf.Pi - 0.35f, 0); }, () =>
        {
            var gap = new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(BoardAt); if (gap > 2.0f) return new Intent { Move = Toward(_world.On(BoardAt.X, BoardAt.Y)) * 0.6f };
            if (_quests is null && opened < 0) { OnBoard("fence", "third", "before_sun"); return new Intent { Use = true }; } return new Intent();
        }, show: true, heal: false);
    }

    /// <summary>A quest's boar grazes on the far meadow, and the player lays the turnips down at its edge.</summary>
    private async Task Turnips(float seconds)
    {
        Live("human", false); Light(10.5); WellThoughtOf(); foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        LookAtBoard(); OnBoard("fence"); _fight.Take(_content.Quests.ById["fence"], false); QuestTouched(); await Prepare(0.3f); var spot = SpotAt("far_meadow_edge"); var boar = FoesOf("fence").First(); var away = ((spot - boar.Position) with { Y = 0 }).Normalized(); var from = spot + away * 17; Stand(_world.On(from.X, from.Z), YawOf(-away));
        _camera.Distance = 3.8f; _camera.Pitch = -0.16f; _camera.Yaw = YawOf(-away) + 0.35f; var used = false; await Prepare(0.2f);
        await Film(seconds, _ => Follow(YawOf(Toward(boar.Position)), 0.3f), () => { if (_player.Position.DistanceTo(spot) > 1.2f && !used) return WalkTo(spot, 0.62f); if (!used) { used = true; return new Intent { Use = true }; } return new Intent(); }, show: true, heal: false);
    }

    /// <summary>What the farmer hears about the three piglets.</summary>
    private async Task Piglets(float seconds, string? says, string? gift = null)
    {
        if (gift is null) Live("human", false); else { Gifted(gift, awake: false); await Prepare(9); } Light(12); Quiet(); WellThoughtOf(); LookAtBoard(); OnBoard("fence"); _fight.Take(_content.Quests.ById["fence"], false); QuestTouched(); await Prepare(0.2f); var q = _fight.Life.Quests.Held[0]; _fight.Use(q, Quests.Open(_fight.Life, q).First(w => w.Id == "turnips"), "far_meadow_edge");
        var who = _folk.All.First(p => p.Def.Id == "hollis_furrow"); NextTo(who, 1.4f); await Prepare(0.2f); var t = 0f; var begun = false; Enlarge(1060);
        await Prepare(0.2f, () => { var use = !begun; begun = true; return new Intent { Use = use }; }); PushTalk("quest.fence"); Fit(); var cues = new Cues((says is null ? 999 : 3.5f, () => PushTalk("end." + says)));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>Right in front of somebody, where there is room to stand.</summary>
    private void NextTo(Person who, float off)
    {
        var at = who.At(_world.Sky.Hour).At; for (var i = 0; i < 24; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 24) * off; if (!_world.Free(p, 0.45f) || _folk.All.Any(o => o != who && o.Visible && new Vector2(o.Position.X, o.Position.Z).DistanceTo(p) < 1)) continue; var land = _world.On(p.X, p.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); return; }
    }

    /// <summary>The farmer from near, without a word on the screen.</summary>
    private async Task Farmer(float seconds)
    {
        Light(17.2); Quiet(); await Prepare(0.2f); var who = _folk.All.First(p => p.Def.Id == "hollis_furrow"); NextTo(who, 12); await Prepare(0.2f); var side = new Vector3(who.Facing.Z, 0, -who.Facing.X);
        await Film(seconds, k => { _player.Visible = false; _fight.Life.Quests.Board.Clear(); var eye = who.Position + who.Facing * Mathf.Lerp(3.6f, 2.0f, Mathf.SmoothStep(0, 1, k)) + side * Mathf.Lerp(-1.4f, 0.5f, k) + Vector3.Up * 1.55f; _camera.Look(eye, who.Position + Vector3.Up * 1.45f, Lens(36)); }, heal: false);
    }

    /// <summary>A band on the road is talked into going home.</summary>
    private async Task TalksBand(float seconds)
    {
        _chance = new SavedLuck(3); Live("human", false); Light(16); WellThoughtOf(); foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        LookAtBoard(); OnBoard("third"); _fight.Take(_content.Quests.ById["third"], false); QuestTouched(); await Prepare(0.3f); var band = FoesOf("third").ToList(); var near = band[0]; var to = new Vector3(0, 0, -1); var from = near.Position + to * 9; Stand(_world.On(from.X, from.Z), 0); _camera.Distance = 3.8f; _camera.Pitch = -0.16f; _camera.Yaw = 0.4f; var t = 0f; var opened = -1f;
        await Film(seconds, _ => { t += Step(); if (_talk is not null) { if (opened < 0) { opened = t; } foreach (var c in band) { c.Yaw = YawOf(-Toward(c.Position)); c.Rotation = new Vector3(0, c.Yaw, 0); } /* the world stands still while they talk */ Fit(); if (t > opened + 4 && opened < 900) { PushTalk("warm"); opened = 999; } } else Follow(YawOf(Toward(near.Position)), 0.4f); }, () => _hud.Offered is not null && _talk is null && opened < 0 && near.Position.DistanceTo(_player.Position) < 4 ? new Intent { Use = true } : near.Position.DistanceTo(_player.Position) > 3.4f && opened < 0 ? WalkTo(near.Position) : new Intent(), show: true, heal: false);
    }

    /// <summary>The bell of a raid, the goblins on the north road, and the fight before the gate. "Bell" is the beginning of it, up to the first of them on the road.</summary>
    private async Task RaidAtTheGate(float seconds, bool bell)
    {
        Live("human", true); WellThoughtOf(); foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        _bellRungOn = _raidOver = -1; var day = RaidRules.EveryDays - 1; var hours = _world.Days.DayMinutes * 60 / WorldClock.Hours; double At(double h) { var none = WorldClock.AgeAt(_world.Days, 0); var first = (int)Math.Floor((none / (_world.Days.DayMinutes * 60) * WorldClock.Hours + _world.Days.StartHour) / WorldClock.Hours); return none + (day - first) * _world.Days.DayMinutes * 60 + h * hours; }
        var comes = Raids.Hour(_content, _world.Seed, day); var rings = Raids.BellHour(_content, _world.Seed, day); Light(bell ? rings - 0.02 : comes); var stand = Land.Town + new Vector2(1.5f, -84); Stand(_world.On(stand.X, stand.Y), Mathf.Pi); _camera.Distance = 4.4f; _camera.Pitch = -0.16f; _camera.Yaw = Mathf.Pi + 0.6f; var t = 0f; var rung = false; var jumped = false; var bot = new Bot(7);
        _world.Age = At(Raids.BellHour(_content, _world.Seed, day)) + 1; if (!bell) { Light(rings + 0.01); await Prepare(12); _world.Age = At(comes) + 0.5; _bellFor = RaidRules.AfterArrival; Light(comes + 0.01); await Prepare(17); } else { _world.Age = At(Raids.BellHour(_content, _world.Seed, day)) - 1.2; for (var i = 0; i < RaidRules.Guards.Length; i++) { Guard(i).Led = _world.On(Posts[i].X, Posts[i].Y); Guard(i).LedYaw = Mathf.Pi; } await Prepare(0.2f); }
        await Film(seconds, _ => { t += Step(); if (bell && !rung && t > 1) { rung = true; _world.Age = At(rings) + 0.5; Light(rings + 0.01); } if (bell && !jumped && t > seconds * 0.5f) { jumped = true; _world.Age = At(comes) + 0.5; _bellFor = RaidRules.AfterArrival; Light(comes + 0.01); } var foe = Raiders.Where(c => c.Solid && c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position)); Follow(foe is null || foe.Position.DistanceTo(_player.Position) > 20 ? Mathf.Pi : YawOf(Toward(foe.Position)), 0.6f, 1.4f); }, () =>
        {
            foreach (var c in Raiders) if (c.Foe.Alive && t < seconds - 2) c.Foe.Hp = Math.Max(c.Foe.Hp, c.Foe.MaxHp * 0.45);
            if (bell) return new Intent(); var foe = Raiders.Where(c => c.Solid && c.Foe.Fights).MinBy(c => c.Position.DistanceTo(_player.Position)); if (foe is null) return new Intent(); if (!foe.Angry && foe.Position.DistanceTo(_player.Position) > 2.4f) return new Intent { Move = Toward(foe.Position) }; if (!foe.Angry) foe.Provoke(); return bot.Think(_player, _creatures, _fight);
        }, show: true);
    }

    // ---- gathering and work ------------------------------------------------------------------------

    /// <summary>A few steps to something that grows or lies there, and it is taken.</summary>
    private async Task Gathers(float seconds, string material, float walk = 5)
    {
        Live("human", false); Light(9.5); foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        var spot = _growing.All.First(s => s.Material == material && !Dungeon.Under(s.At)); await Prepare(0.2f); var way = Enumerable.Range(0, 24).Select(i => Vector2.FromAngle(i * Mathf.Tau / 24)).FirstOrDefault(d => Enumerable.Range(3, 10).All(n => new Vector2(spot.At.X, spot.At.Z) + d * (n * walk / 10 + 0.4f) is var p && _world.Free(p, 0.4f) && _world.Water(_world.On(p.X, p.Y)) < -900));
        var from = _world.On(spot.At.X + way.X * walk, spot.At.Z + way.Y * walk); Stand(from, YawOf(Toward(spot.At))); _player.Yaw = YawOf(Toward(spot.At)); _camera.Distance = 3.2f; _camera.Pitch = -0.22f; _camera.Yaw = _player.Yaw + 0.8f; var used = false; await Prepare(0.2f);
        await Film(seconds, _ => Follow(YawOf(Toward(spot.At)), 0.75f), () => { if (used) return new Intent(); if (Growing.Gap(spot, _player.Position) > spot.Reach - 0.5f) return new Intent { Move = Toward(spot.At) * 0.65f }; used = true; Pick(spot); return new Intent(); }, show: true, heal: false);
    }

    /// <summary>At the forge, or another place to work, with what is needed and the skill for it.</summary>
    private Stations.Station AtStation(string id, ulong luck = 3)
    {
        _chance = new SavedLuck(luck); Live("human", true); Light(14); Quiet(); Knows("smithing"); Knows("cooking"); var at = _stations.All.First(s => s.Id == id); Goods(("iron", 4), ("steel", 1), ("apple", 3), ("boar_meat", 2), ("wild_onion", 2)); var front = at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f; Stand(front, YawOf(((at.At - front) with { Y = 0 }).Normalized())); return at;
    }
    private void PickWork(string id) { if (_craft?.Open.Find(o => o.What.Id == id).On is { } b) Push(b); }
    private void DoWork(string id) { if (_craft?.Actions.GetValueOrDefault(id) is { } b) Push(b); }

    /// <summary>The page of the forge, and a sword of iron with one bar of steel in it. "close" goes in on the odds.</summary>
    private async Task ForgePage(float seconds, bool close)
    {
        AtStation(Crafting.Forge); await Prepare(0.3f); Enlarge(1060); var used = false; await Prepare(0.2f, () => { var use = !used; used = true; return new Intent { Use = use }; }); Fit(); var t = 0f; if (close) { PickWork("sword:iron+steel"); await Prepare(0.3f); }
        var cues = new Cues((3f, () => { if (!close) PickWork("sword:iron+steel"); }));
        await Film(seconds, k => { t += Step(); cues.Step(t); Fit(); if (close) _craft!.Nearer(Mathf.SmoothStep(0, 1, Math.Min(1, k * 1.6f))); }, heal: false);
    }

    /// <summary>The work itself, with its bar, and the moment it is done.</summary>
    private async Task Forging(float seconds, bool done)
    {
        var at = AtStation(Crafting.Forge, done ? 5UL : 3UL); await Prepare(0.3f); _station = at; var work = _content.Recipes["sword:iron+steel"]; if (done) _fight.Life.Begun[work.Id] = work.Minutes * 60 - seconds * 0.45; var came = _fight.StartWork(work.Id); _workAt = _player.Position; _camera.Distance = 3.2f; _camera.Pitch = -0.12f; _camera.Yaw = _player.Yaw + 0.9f; await Prepare(0.4f); var yaw = _player.Yaw; var t = 0f;
        await Film(seconds, k => { t += Step(); Follow(yaw, 0.9f + k * 0.5f); }, show: true, heal: false);
    }

    /// <summary>A meal at the fire: two things go in, it is done a moment later, and it is eaten.</summary>
    private async Task Cooks(float seconds)
    {
        var at = AtStation(Crafting.CookingFire); await Prepare(0.3f); Enlarge(1060); var dish = Crafting.DishId("boar_meat", "apple"); _fight.Life.Begun[dish] = _content.Recipes[dish].Minutes * 60 - 3; var used = false; await Prepare(0.2f, () => { var use = !used; used = true; return new Intent { Use = use }; }); Fit(); var t = 0f; _camera.Distance = 3.2f; _camera.Yaw = _player.Yaw + 0.8f;
        var cues = new Cues((1.6f, () => PickWork(dish)), (4.2f, () => DoWork("one")), (5.4f, () => { if (_craft is not null) CloseCraft(); }), (9.4f, () => { OpenBag(); }), (10.4f, () => { if (_bag!.Open.LastOrDefault(p => p.Name.Contains("Boar and")).On is { } b) Push(b); }), (12.0f, () => { if (_bag!.Actions.GetValueOrDefault("use") is { } b) Push(b); }), (13.4f, () => { if (_bag is not null) CloseBag(); }));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); if (_craft is null && _bag is null) Follow(_player.Yaw, 0.8f); }, show: true, heal: false);
    }
}
