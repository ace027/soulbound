using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of thefts, attacks, snares and those who come for a bounty. See <see cref="Film"/>.</summary>
public partial class Main
{
    private void NobodyAbout() { _snares.Clear(); foreach (var c in _creatures.Where(c => c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); } }
    private Person Who(string id) => _folk.All.First(p => p.Def.Id == id);

    /// <summary>Where a thief walks up to a thing: free ground all the way, and as few eyes as possible.</summary>
    private Vector3 WayTo(Wares.Ware w, float off)
    {
        var at = new Vector2(w.At.X, w.At.Z); var good = Enumerable.Range(0, 32).Select(i => Vector2.FromAngle(i * Mathf.Tau / 32)).Where(d => Enumerable.Range(4, 13).All(n => _world.Free(at + d * (n * off / 16), 0.42f))).ToList();
        var d = good.Count > 0 ? good[0] : Vector2.Right; var start = _world.On(at.X + d.X * off, at.Y + d.Y * off); return start with { Y = _world.Floor(start + Vector3.Up * 0.5f) };
    }

    /// <summary>Something that belongs to somebody, taken while the words say who sees it. With a guard beside it, he asks for it back and for a fine, which the thief can't pay.</summary>
    private async Task Steals(float seconds, string from, double hour, bool seen, float walk = 4.5f)
    {
        Live("human", true); Light(hour); Quiet(); NobodyAbout(); WellThoughtOf(); _fight.Life.Belongings!.Coin = 12; Goods(("apple", 1)); foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 0 }; _stealHint = true;
        var w = _wares.All.First(x => x.Place.Id == from); await Prepare(0.2f); Stand(WayTo(w, walk), 0); _player.Yaw = YawOf(Toward(w.At)); _camera.Yaw = _player.Yaw + 0.5f; _camera.Distance = 3.4f; _camera.Pitch = -0.2f; await Prepare(0.3f);
        void Empty() { foreach (var p in _folk.All) if (p.Visible && p.Position.DistanceTo(w.At) < 26 && !(seen && Guards(p.Def))) { p.Led = p.Position + (p.Position - w.At).Normalized() * 30; } }
        Empty(); var guard = Who("maud_kersey"); 
        // She stands where nothing is between her and the thief.
        if (seen) for (var i = 0; i < 12; i++)
        {
            var post = _player.Position + (i % 2 == 0 ? 1 : -1) * new Vector3(_player.Facing.Z, 0, -_player.Facing.X).Rotated(Vector3.Up, (i / 2 - 2) * 0.35f) * 3.6f; if (!_world.Free(new Vector2(post.X, post.Z), 0.5f)) continue;
            guard.Led = post with { Y = _world.Floor(_world.On(post.X, post.Z) + Vector3.Up * 0.5f) }; guard.LedYaw = YawOf(((w.At - post) with { Y = 0 }).Normalized()); await Prepare(0.2f); if (Onlookers().Contains(guard)) break;
        }
        await Prepare(0.3f); var t = 0f; var low = seen; var begun = -1f; var done = false; _fight.Stole += _ => done = true;
        await Film(seconds, _ => { t += Step(); if (_talk is not null) Fit(); else Follow(YawOf(Toward(w.At)), 0.55f, 1.5f); }, () =>
        {
            if (!low) { low = true; return new Intent { Sneak = true }; } if (done) return new Intent();
            if (Gap3(w.At) > 1.35f && begun < 0) return new Intent { Move = Toward(w.At) * (seen ? 0.5f : 0.62f) };
            if (begun < 0) begun = t; if (t < begun + 1.8f) return new Intent();   // time to read the words
            var first = !_fight.Stealing; return new Intent { Use = first, Using = true };
        }, show: true, heal: false);
    }
    private float Gap3(Vector3 at) => ((at - _player.Position) with { Y = 0 }).Length();

    /// <summary>A figure at a locked box in the night, without a word on the screen.</summary>
    private async Task AtTheBox(float seconds)
    {
        Live("human", true); Light(22.4); Quiet(); NobodyAbout(); var w = _wares.All.First(x => x.Place.Id == "smithy_box"); await Prepare(0.2f); Stand(WayTo(w, 1.3f), 0); _player.Yaw = YawOf(Toward(w.At)); var began = false; foreach (var p in _folk.All) if (p.Visible && p.Position.DistanceTo(w.At) < 26) p.Led = p.Position + (p.Position - w.At).Normalized() * 30;
        await Prepare(0.6f, () => { var first = !began; began = true; return new Intent { Sneak = first }; }); var back = -_player.Facing; var side = new Vector3(back.Z, 0, -back.X);
        await Film(seconds, k => { var eye = _player.Position + back * Mathf.Lerp(5.5f, 3.4f, k) + side * Mathf.Lerp(2.6f, 1.6f, k) + Vector3.Up * 1.7f; _camera.Look(eye, _player.Position + Vector3.Up * 0.8f, Lens(42)); }, () => new Intent { Use = !_fight.Stealing, Using = true }, heal: false);
    }

    /// <summary>Across the square at dusk, away from the camera.</summary>
    private async Task WalksAway(float seconds)
    {
        Live("human", true); Light(19.7); Quiet(); Stand(_world.On(Land.Town.X, Land.Town.Y - 26), Mathf.Pi); await Prepare(0.4f); var eye = Over(Land.Town.X + 1.2f, 1.5f, Land.Town.Y - 21.5f);
        await Film(seconds, k => { _fight.Life.Quests.Board.Clear(); _camera.Look(eye + new Vector3(0, 0.3f * k, -2.5f * k), _player.Position + Vector3.Up * 1.1f, Lens(42)); }, () => new Intent { Move = Vector3.Forward * 0.42f }, heal: false);
    }

    /// <summary>"Attack them" at the end of a talk, with what it costs, and "No" already chosen. Nobody is struck.</summary>
    private async Task AsksOnceMore(float seconds)
    {
        Live("human", true); Light(12); Quiet(); await Prepare(0.2f); var who = Who("florian_dell"); NextTo(who, 1.4f); await Prepare(0.2f); Enlarge(1060); var begun = false; await Prepare(0.2f, () => { var use = !begun; begun = true; return new Intent { Use = use }; }); Fit(); var t = 0f;
        var cues = new Cues((3.5f, () => PushTalk("attack")), (seconds - 1.6f, () => PushTalk("no"))); await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>The guards of the town come running for the player, who gets away through the gate.</summary>
    private async Task Alarm(float seconds)
    {
        Live("human", true); Light(12); Quiet(); NobodyAbout(); await Prepare(0.2f); var at = Land.Town + new Vector2(0, -44); Stand(_world.On(at.X, at.Y), Mathf.Pi); foreach (var (id, x, z) in new[] { ("maud_kersey", -2.5f, -22f), ("jory_latch", 2f, -19f) }) { var g = Who(id); g.Led = _world.On(Land.Town.X + x, Land.Town.Y + z); g.LedYaw = Mathf.Pi; }
        await Prepare(0.3f); _fight.RaiseAlarm(); await Prepare(0.1f); _camera.Distance = 5; _camera.Pitch = -0.14f; _camera.Yaw = 0.25f; var t = 0f;
        await Film(seconds, _ => { t += Step(); Follow(0, 0.22f); }, () => t < 1.2f ? new Intent() : new Intent { Move = Vector3.Forward, Sprint = true }, show: true);
    }

    /// <summary>Outside the gate, which stays shut for a day.</summary>
    private async Task ShutOut(float seconds)
    {
        Live("human", true); Light(18.6); Quiet(); NobodyAbout(); await Prepare(0.2f); Banish(); _player.Yaw = 0; _camera.Yaw = 0.3f; _camera.Distance = 4.2f; _camera.Pitch = -0.1f; _camera.Snap(_player.Position, _world); await Film(seconds, _ => Follow(0, 0.3f), () => new Intent(), show: true, heal: false);
    }

    /// <summary>The hero alone before the gate at dusk.</summary>
    private async Task Outcast(float seconds)
    {
        Live("human", true); Light(19.7); Quiet(); NobodyAbout(); Stand(_world.On(Land.Town.X + 0.4f, Land.Town.Y - 88), 0); await Prepare(0.4f); var p = _player.Position;
        await Film(seconds, k => { var s = Mathf.SmoothStep(0, 1, k); var eye = p + new Vector3(Mathf.Lerp(1.4f, 0.4f, s), Mathf.Lerp(1.7f, 3.0f, s), Mathf.Lerp(-3.6f, -10.5f, s)); _camera.Look(eye, p + new Vector3(0, Mathf.Lerp(1.3f, 2.2f, s), Mathf.Lerp(0, 6, s)), Lens(42)); }, heal: false);
    }

    /// <summary>The day after, the one who was robbed says what would make it right.</summary>
    private async Task MakesRight(float seconds)
    {
        Live("human", true); Light(12); Quiet(); await Prepare(0.2f); var who = Who("posy_millard"); _fight.Life.Belongings!.Coin = 200; var w = _wares.All.First(x => x.Place.Id == "bakery"); _fight.Onlookers = () => ["posy_millard"]; _player.Place(WayTo(w, 1.3f), 0); _fight.Steal(w.Place); for (var i = 0; i < 200 && _fight.Stealing; i++) _fight.Advance(1 / 60.0); while (_fight.Fine > 0 && _fight.CanPayFine) _fight.PayFine();
        _fight.Life.ClockMinutes += 1.05 * _content.Config.Spec.Time.InGameDayRealMinutes; NextTo(who, 1.4f); await Prepare(0.2f); Enlarge(1060); var begun = false; await Prepare(0.2f, () => { var use = !begun; begun = true; return new Intent { Use = use }; }); Fit(); var t = 0f;
        var cues = new Cues((3.8f, () => PushTalk("amends")), (10.5f, () => PushTalk("pay"))); await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    // ---- snares ------------------------------------------------------------------------------------

    private (Vector3 At, Vector3 Way) OnTheRoad(int step = 4) { var r = Land.Roads[0]; var way = new Vector3(r[step + 1].X - r[step].X, 0, r[step + 1].Y - r[step].Y).Normalized(); return (_world.On(r[step].X, r[step].Y), way); }

    /// <summary>A snare is laid on the road.</summary>
    private async Task LaysSnare(float seconds)
    {
        Live("human", true); Light(10); NobodyAbout(); var (at, way) = OnTheRoad(); Goods(("snare", 3)); _fight.AtHand = "snare"; Stand(at - way * 2.5f, YawOf(way)); _camera.Distance = 3.1f; _camera.Pitch = -0.3f; _camera.Yaw = YawOf(way) + 0.5f; await Prepare(0.3f); var laid = false;
        await Film(seconds, _ => Follow(YawOf(way), 0.5f), () => { if (!laid && Gap3(at) > 0.5f) return new Intent { Move = way * 0.5f }; if (!laid) { laid = true; return new Intent { Take = true }; } return new Intent(); }, show: true, heal: false);
    }

    /// <summary>A raider comes running, is held by the snare, and is struck meanwhile.</summary>
    private async Task Snared(float seconds)
    {
        Live("human", true); Light(10); var (at, way) = OnTheRoad(); var foe = _creatures.First(c => c.Kind == Kind.Raider && c.Room < 0); _snares.Clear(); foreach (var c in _creatures.Where(c => c != foe && c.Room < 0).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        Goods(("snare", 1)); _fight.AtHand = "snare"; Stand(at, YawOf(way)); foe.Settle(at + way * 70); await Prepare(0.2f); var laid = false; await Prepare(3.6f, () => { var first = !laid; laid = true; return new Intent { Take = first }; });
        Stand(at - way * 1.6f, YawOf(way)); foe.Settle(at + way * 13); foe.Toughen(3); foe.Yaw = YawOf(-way); _camera.Distance = 4; _camera.Pitch = -0.2f; _camera.Yaw = YawOf(way) + 0.7f; await Prepare(0.1f); foe.Provoke(); var bot = new Bot(7, plain: true); var t = 0f; var held = -1f;
        await Film(seconds, _ => Follow(YawOf(way), 0.7f), () => { t += Step(); if (held < 0 && _fight.Traps.Count == 0) { held = t; } if (held < 0) return new Intent(); if (t < held + 0.4f) return new Intent(); return bot.Think(_player, _creatures, _fight); }, show: true);
    }

    private (RaidersSnare Snare, Vector3 At, Vector3 Way) TheirSnare()
    {
        var s = _snares[0]; var at = Spot(s.Trap); var camp = new Vector3(Wilds[0].X, 0, Wilds[0].Z); var way = ((camp - at) with { Y = 0 }).Normalized(); return (s, at, way);
    }

    /// <summary>Up to the raiders' camp, where a rag on a stick stands over a snare.</summary>
    private async Task Rag(float seconds)
    {
        Live("human", true); Light(16.5); var (s, at, way) = TheirSnare(); foreach (var c in s.Owners) c.Forget(); var from = at - way * 8; Stand(_world.On(from.X, from.Z), YawOf(way)); _camera.Distance = 3.4f; _camera.Pitch = -0.24f; _camera.Yaw = YawOf(way) + 0.4f; await Prepare(0.2f, () => new Intent { Sneak = !_fight.Sneaking });
        await Film(seconds, _ => Follow(YawOf(way), 0.4f), () => { foreach (var c in s.Owners) if (c.Angry || c.Wary) c.Forget(); return Gap3(at) > 1.9f ? new Intent { Move = Toward(at) * 0.6f } : new Intent(); }, show: true, heal: false);
    }

    /// <summary>One step too many: held, and the raiders have seen it.</summary>
    private async Task Held(float seconds)
    {
        Live("human", true); Light(16.5); var (s, at, way) = TheirSnare(); foreach (var c in s.Owners) c.Forget(); var from = at - way * 5; Stand(_world.On(from.X, from.Z), YawOf(way)); _camera.Distance = 4.2f; _camera.Pitch = -0.22f; _camera.Yaw = YawOf(way) + 0.5f; await Prepare(0.2f);
        await Film(seconds, _ => Follow(YawOf(way), 0.5f), () => { if (s.Set) foreach (var c in s.Owners) if (c.Angry || c.Wary) c.Forget(); return s.Set || !_fight.Rooted && !_fight.InFight ? new Intent { Move = way * 0.7f } : new Intent { Move = -way, Sprint = true }; }, show: true);
    }

    /// <summary>A leap over the raiders' snare, and then it is taken.</summary>
    private async Task Leaps(float seconds)
    {
        Live("human", true); Light(16.5); var (s, at, way) = TheirSnare(); foreach (var c in s.Owners) c.Settle(at + new Vector3(0, 0, 90)); _snares.RemoveAll(o => o != s); var from = at - way * 7; Stand(_world.On(from.X, from.Z), YawOf(way)); _camera.Distance = 3.6f; _camera.Pitch = -0.2f; _camera.Yaw = YawOf(way) + 0.9f; await Prepare(0.2f); var leapt = false; var past = false; var takes = false; var t = 0f; var over = 0f;
        await Film(seconds, _ => Follow(YawOf(way), 1.0f), () =>
        {
            t += Step(); if (!past) { var jump = !leapt && Gap3(at) < 2.9f; leapt |= jump; if (leapt && _player.Grounded && Gap3(at) > 1.6f && (_player.Position - at).Dot(way) > 0) { past = true; over = t; } return new Intent { Move = way, Sprint = true, Jump = jump }; }
            if (t < over + 0.5f) return new Intent(); if (!takes && Gap3(at) > 1.6f) return new Intent { Move = Toward(at) * 0.6f }; if (!takes) { takes = true; return new Intent { Use = true }; } return new Intent();
        }, show: true, heal: false); GD.Print($"Leapt {leapt}, caught {_trapped} times, {_fight.Life.Belongings!.Goods.GetValueOrDefault("snare")} snares now");
    }

    // ---- a bounty ------------------------------------------------------------------------------------

    /// <summary>Somebody the Crown hunts, in the open, with the patrol on its way. The hour it would come is not waited for.</summary>
    private Vector3 Bounty(float off, int step = 3)
    {
        Live("human", true); Light(17.8); NobodyAbout(); foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = f.Id == "the_crown" ? -85 : -10 }; _fight.Life.ClockMinutes += 6 * _content.Config.Spec.Time.InGameDayRealMinutes; _fight.Life.LastPatrol = WorldDay - 1;
        var (at, way) = OnTheRoad(step); Stand(at, YawOf(way)); _hunt = at + way * off; return way;
    }
    private Vector3 _hunt;
    private void SendPatrol(bool tell)
    {
        if (_fight.BeginPatrol(_world.Seed, WorldDay, 23) is not { } comes) throw new InvalidOperationException("No patrol came.");
        PutHunters(comes, _world.On(_hunt.X, _hunt.Z)); _lastSeen = _player.Position; _unseenFor = _lookAgain = 0; _looks = 0; if (tell) _hud.Notice("patrol.comes", _content.Name("faction", comes.Faction), Ui.Word(_content, $"way.{Compass(_hunt - _player.Position)}"), comes.Soldiers + (comes.Led ? 1 : 0));
    }

    /// <summary>The message, and four figures far down the road.</summary>
    private async Task BountyComes(float seconds)
    {
        var way = Bounty(48); _camera.Lean = 0.08f; _camera.Distance = 3.6f; _camera.Pitch = -0.1f; _camera.Yaw = YawOf(way) + 0.3f; await Prepare(0.3f); var t = 0f; var cues = new Cues((0.8f, () => SendPatrol(tell: true)));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Follow(YawOf(way), 0.4f); }, () => t < 1 ? new Intent { Move = way * 0.4f } : new Intent(), show: true);
    }

    /// <summary>Running from them, seen from the front.</summary>
    private async Task FlightFromHunters(float seconds)
    {
        var way = Bounty(11, 6); _camera.Lean = 0.08f; await Prepare(0.2f); SendPatrol(tell: false); foreach (var c in Hunters) c.Provoke(); await Prepare(0.6f, () => new Intent { Move = -way, Sprint = true }); /* an upright picture stays over the road, where no sunflower stands before it */ _camera.Distance = GetWindow().Size.X < GetWindow().Size.Y ? 3.8f : 5.2f; _camera.Pitch = -0.16f; _camera.Yaw = YawOf(way) + 0.35f; var road = Land.Roads[0]; var step = 5;
        await Film(seconds, _ => Follow(YawOf(way), 0.35f), () => { var here = new Vector2(_player.Position.X, _player.Position.Z); while (step > 0 && here.DistanceTo(road[step]) < 2) step--; var to = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(to.X, 0, to.Y), Sprint = true }; }, show: true);
    }

    /// <summary>One of them steps into the snare that lies on their way.</summary>
    private async Task HunterSnared(float seconds)
    {
        var way = Bounty(24); Goods(("snare", 1)); _fight.AtHand = "snare"; await Prepare(0.2f); var laid = false; await Prepare(3.6f, () => { var first = !laid; laid = true; return new Intent { Take = first }; }); var trap = _fight.Traps.Count > 0 ? Spot(_fight.Traps[0]) : _player.Position; Stand(_player.Position - way * 4.5f, YawOf(way));
        SendPatrol(tell: false); var hunters = Hunters.ToList(); hunters[0].MoveTo(trap + way * 12); foreach (var c in hunters) c.Provoke(); _camera.Distance = 4.6f; _camera.Pitch = -0.2f; _camera.Yaw = YawOf(way) + 0.45f; var t = 0f; var held = -1f;
        await Film(seconds, _ => Follow(YawOf(way), 0.45f), () => { t += Step(); if (held < 0 && _fight.Traps.Count == 0) { held = t; } return held > 0 && t > seconds - 1.2f ? new Intent { Move = -way, Sprint = true } : new Intent(); }, show: true);
    }

    /// <summary>They get the player.</summary>
    private async Task BountyPaid(float seconds)
    {
        var way = Bounty(9); await Prepare(0.2f); SendPatrol(tell: false); foreach (var c in Hunters) c.Provoke(); await Prepare(0.8f); _camera.Distance = 4.4f; _camera.Pitch = -0.2f; _camera.Yaw = YawOf(way) + 0.5f; var t = 0f;
        await Film(seconds, _ => { if (_fallen is null) Follow(YawOf(way), 0.5f); }, () => { t += Step(); if (t > 1) _fight.Life.Hp = Math.Min(_fight.Life.Hp, 3); return new Intent { Guard = t < 1 }; }, show: true, heal: false);
    }
}
