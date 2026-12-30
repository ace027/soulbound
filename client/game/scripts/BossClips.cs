using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>Staged shots of the Calamities in their lairs ("lair-", "boss-", "wyrm-"). All of them are in one world that has the five which the videos tell of. The test player walks out of what it sees and does what opens the boss.</summary>
public partial class Main
{
    private const ulong BossWorld = 3;
    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>To the lair of that boss, to the edge of it, with nobody else around.</summary>
    private async Task<(Lair Lair, Vector3 Middle, Vector2 Out)> AtLair(string id, double hour)
    {
        _trained = true; _race = "human"; In(BossWorld); Light(hour); Quiet(); var group = Wide.Life.Groups.First(g => g.Creature == id); var here = PlaceAt(group); var middle = _world.On(here.X, here.Y); var rim = (float)_content.Bosses.ById[id].Lair;
        var side = new Vector2[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) }.MinBy(o => { var p = here + o * (rim + 14); return Math.Abs(_world.Height(p.X, p.Y) - middle.Y); }); _fight.Life.LifeLevel = group.Level; Heal();
        await Settle(here + side * (rim + 14), Mathf.Atan2(-side.X, -side.Y)); await Prepare(0.5f); foreach (var c in _creatures.Where(c => c.Mind.Herd != group.Number && c.Position.DistanceTo(middle) < 90).ToList()) { _creatures.Remove(c); c.QueueFree(); }
        var lair = _lairs.Find(l => l.Boss.Mind.Herd == group.Number) ?? throw new InvalidOperationException($"{id} isn't at home."); lair.Told += (what, _) => { _told.Add(what); if (_bossRolls) GD.Print($"{lair.Fight.Time:0.0}: {what}"); }; return (lair, middle, side);
    }
    private readonly List<string> _told = [];
    private bool _bossRolls;
    private Vector2 PlaceAt(WorldGroup g) => Wide.Here(g.X, g.Z);

    /// <summary>The fight has begun, in that part of it, with the hero some way from the middle.</summary>
    private async Task Begin(Lair lair, Vector3 middle, Vector2 side, int part, float away)
    {
        var boss = lair.Boss; Stand(_world.On(middle.X + side.X * away, middle.Z + side.Y * away), Mathf.Atan2(-side.X, -side.Y)); await Prepare(0.1f); boss.Provoke(); await PrepareUntil(4, () => lair.Fight.Fighting, () => { Heal(); return new Intent(); });
        for (var next = 2; next <= part; next++) { boss.Foe.Hp = boss.Foe.MaxHp * (next == 2 ? 0.62 : 0.3); lair.Counted(); await PrepareUntil(12, () => lair.Fight.Part >= next, () => Careful(lair, opens: false, strikes: false)); }
        _camera.Release(); _camera.Distance = 7.5f; _camera.Pitch = -0.26f; _camera.Yaw = YawOf(Toward(boss.Position)) + 0.25f; _camera.Snap(_player.Position, _world);
    }

    /// <summary>What a careful player does: out of the marks, then whatever opens the boss, then blows.</summary>
    /// <param name="opens">Whether it does what opens the boss.</param>
    /// <param name="strikes">Whether it goes up to the boss and strikes.</param>
    private Intent Careful(Lair lair, bool opens = true, bool strikes = true)
    {
        Heal(); _fight.Effort.Recover(); var fight = lair.Fight; var boss = lair.Boss; var me = _player.Position; var plain = me.Plain();
        Vector3 Way(System.Numerics.Vector3 to) { var way = (to.Seen() - me) with { Y = 0 }; return way.Length() < 0.25f ? Vector3.Zero : way.Normalized(); }
        Intent Near(System.Numerics.Vector3 at, float bulk) => Space.Length(Space.Flat(at - plain)) - bulk < 1.8f ? new Intent { Attack = !_player.Attacking, Aim = Way(at) } : new Intent { Move = Way(at) };
        foreach (var k in fight.Marks) if (k is { Shown: true, False: false } && k.Reaches(plain)) return new Intent { Move = Way(k.WayOut(plain)), Sprint = k.Move.Big };
        if (fight.Grounds.Find(b => b.Power > 0 && b.Reaches(plain)) is { } hot) return new Intent { Move = Way(plain + (Space.Length(Space.Flat(plain - hot.At)) > 0.1f ? plain - hot.At : new(1, 0, 0))) };
        if (opens && fight.Advice(lair.PlayerSeen) is { } tip) { if (tip.Strike is { } thing) return Near(thing.At, thing.Radius); if (Space.Length(Space.Flat(tip.To - plain)) > 0.4f) return new Intent { Move = Way(tip.To) }; return new Intent { Aim = Toward(boss.Position) }; }
        return strikes && boss.Visible ? Near(boss.Position.Plain(), boss.Bulk) : new Intent { Aim = Toward(boss.Position) };
    }

    /// <summary>The display and the player's own camera, a little farther back, because these are large. The part of the fight doesn't change while it is filmed.</summary>
    private async Task FilmBattle(Lair lair, float seconds, Func<float, Intent> want, float side = 0.25f, Action<float>? also = null)
    {
        var t = 0f; var boss = lair.Boss; var least = boss.Foe.Hp * 0.75; _bossRolls = true; var yaw = _camera.Yaw;
        await Film(seconds, _ => { also?.Invoke(t); if (boss.Visible && Flat(boss.Position, _player.Position) > 2) yaw = YawOf(Toward(boss.Position)) + side; Follow(yaw, 0, 1.6f); }, () => { t += Step(); boss.Foe.Hp = Math.Max(boss.Foe.Hp, least); return want(t); }, show: true, heal: false); _bossRolls = false;
    }

    // ---- without the player -------------------------------------------------------------

    /// <summary>Around a lair whose boss waits in it.</summary>
    private async Task LairView(string id, float seconds, double hour, float dusk = 0)
    {
        var (lair, middle, side) = await AtLair(id, hour); var rim = lair.Fight.Radius; var from = Mathf.Atan2(side.X, side.Y) - (id == "old_dragon" ? 0.35f : 0); var near = Math.Min(rim, 7 + lair.Boss.Kind.Bulk * 4.2f);
        await Film(seconds, k => { if (dusk > 0) Light(hour + dusk * k); _player.Visible = false; var a = from + Mathf.Lerp(-0.25f, 0.25f, k); var eye = middle + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (dusk > 0 ? Mathf.Lerp(near * 1.1f, rim * 1.3f, k) : near); eye.Y = Math.Max(_world.Height(eye.X, eye.Z) + 1.6f, middle.Y + (dusk > 0 ? Mathf.Lerp(3, 7, k) : 2.2f)); _camera.Look(eye, middle + Vector3.Up * lair.Boss.Kind.Bulk * 0.9f, Lens(dusk > 0 ? 52 : 42)); }, heal: false);
    }

    // ---- the fights -----------------------------------------------------------------------

    /// <summary>Marks on the ground, and a hero who walks out of them and strikes back.</summary>
    private async Task BossMarks(float seconds)
    {
        var (lair, middle, side) = await AtLair("old_dragon", 10); await Begin(lair, middle, side, 1, 9); await PrepareUntil(30, () => lair.Fight.Marks.Exists(k => k.Shown && k.Move.Big), () => Careful(lair, strikes: false)); await FilmBattle(lair, seconds, _ => Careful(lair));
    }

    /// <summary>The storm falls on everything but the standing stones, and later once more.</summary>
    private async Task BossStorm(float seconds)
    {
        var (lair, middle, side) = await AtLair("storm_king", 17); await Begin(lair, middle, side, 2, 12); _told.Clear(); await PrepareUntil(20, () => _told.Contains("storm"), () => Careful(lair)); await Prepare(2.6f, () => Careful(lair)); await FilmBattle(lair, seconds, _ => Careful(lair, opens: false), side: 1.0f);
    }

    /// <summary>Three Huntsmen, of whom one is real. The hero looks for a while before it strikes that one.</summary>
    private async Task BossHunt(float seconds)
    {
        var (lair, middle, side) = await AtLair("wild_hunt", 10); await Begin(lair, middle, side, 2, 22); _camera.Distance = 8.5f; await FilmBattle(lair, seconds, t => Careful(lair, strikes: t > 8), side: 0.12f);
    }

    /// <summary>To a banner, two seconds beside it, and then he comes.</summary>
    private async Task BossBanner(float seconds)
    {
        var (lair, middle, side) = await AtLair("warlord_of_ten_banners", 10); await Begin(lair, middle, side, 2, 10); LairThing? Banner() => lair.Fight.Things.Find(t => t.Kind == "banner"); await PrepareUntil(20, () => Banner() is not null, () => Careful(lair, opens: false, strikes: false)); await PrepareUntil(20, () => Banner() is { } b && Flat(b.At.Seen(), _player.Position) < 7, () => Careful(lair)); await FilmBattle(lair, seconds, _ => Careful(lair));
    }

    /// <summary>At the grave with the chest, while the skeletons get up.</summary>
    private async Task BossGrave(float seconds)
    {
        var (lair, middle, side) = await AtLair("bone_regent", 8); await Begin(lair, middle, side, 2, 10); var chest = lair.Fight.Things.First(t => t.Kind == "chest"); await PrepareUntil(20, () => Flat(chest.At.Seen(), _player.Position) < 6, () => Careful(lair));
        await FilmBattle(lair, seconds, t => { if (chest.Foe is { Alive: true } f) f.Hp = t < seconds * 0.7f ? Math.Max(f.Hp, f.MaxHp * 0.15) : Math.Min(f.Hp, 2); return Careful(lair); });
    }

    /// <summary>He falls, and then there is only the place where he lived.</summary>
    private async Task BossFalls(float seconds)
    {
        var (lair, middle, side) = await AtLair("warlord_of_ten_banners", 17.6); await Begin(lair, middle, side, 3, 8); var boss = lair.Boss; await PrepareUntil(20, () => Flat(boss.Position, _player.Position) - boss.Bulk < 2.2f, () => Careful(lair, opens: false)); boss.Foe.Hp = 1; var t = 0f; var cut = seconds * 0.5f; var from = Mathf.Atan2(side.X, side.Y); var rim = lair.Fight.Radius; _camera.Distance = 6; var emptied = false;
        await Film(seconds, k =>
        {
            if (t < cut) { if (boss.Foe.Alive || IsInstanceValid(boss)) Follow(YawOf(Toward(boss.Position)) + 0.5f, 0); return; }
            if (!emptied) { emptied = true; foreach (var c in _creatures.Where(c => Flat(c.Position, middle) < 60).ToList()) { _creatures.Remove(c); c.QueueFree(); } }
            _hud.Visible = _player.Visible = false; var s = (t - cut) / (seconds - cut); var a = from + Mathf.Lerp(-0.2f, 0.25f, s); var eye = middle + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * rim * 1.1f; eye.Y = Math.Max(_world.Height(eye.X, eye.Z) + 3, middle.Y + rim * 0.3f); _camera.Look(eye, middle + Vector3.Up, Lens(52));
        }, () => { t += Step(); Heal(); return t < 0.8f || !boss.Foe.Alive ? new Intent() : Careful(lair, opens: false); }, show: true, heal: false);
    }

    // ---- the one that hears ---------------------------------------------------------------

    /// <summary>In a circle around the lair, where every step can be heard.</summary>
    private Intent Circles(Lair lair)
    {
        Heal(); _fight.Effort.Recover(); var middle = lair.Fight.Middle.Seen(); var off = (_player.Position - middle) with { Y = 0 }; var out_ = off.Normalized(); var way = out_.Rotated(Vector3.Up, Mathf.Pi / 2) + out_ * (11 - off.Length()) * 0.25f;
        foreach (var k in lair.Fight.Marks) if (k.Shown && k.Reaches(_player.Position.Plain())) return new Intent { Move = Toward(k.WayOut(_player.Position.Plain()).Seen()), Sprint = true };
        return new Intent { Move = way.Normalized(), Sprint = true };
    }

    /// <summary>It goes under the ground and comes up below whoever runs.</summary>
    private async Task WyrmHunts(float seconds, bool stops)
    {
        var (lair, middle, side) = await AtLair("glass_wyrm", 10); await Begin(lair, middle, side, 1, 11); await PrepareUntil(12, () => lair.Fight.Time > 9.2f, () => Careful(lair, opens: false, strikes: false)); var up = -1f; await FilmBattle(lair, seconds, t => { if (up < 0 && _told.Contains("surface")) up = t; return stops && up > 0 && t > up + 2.5f ? Careful(lair, strikes: false) : Circles(lair); }, side: 0.4f);
    }

    /// <summary>The second time it dives nobody makes a sound, and it comes up elsewhere.</summary>
    private async Task<Lair> WyrmUnder(double hour, float quiet)
    {
        var (lair, middle, side) = await AtLair("glass_wyrm", hour); await Begin(lair, middle, side, 1, 11); await PrepareUntil(12, () => lair.Boss.Foe.OutOfReach, () => Careful(lair, opens: false, strikes: false)); await Prepare(quiet, () => { Heal(); return new Intent(); }); return lair;
    }
    private async Task WyrmLost(float seconds)
    {
        var lair = await WyrmUnder(10, 1); await FilmBattle(lair, seconds, _ => { Heal(); return new Intent(); }, side: 0);
    }
    private async Task WyrmOpen(float seconds)
    {
        var lair = await WyrmUnder(10, 1); await PrepareUntil(12, () => lair.Fight.OpenFor > 0, () => { Heal(); return new Intent(); }); var boss = lair.Boss; var way = Toward(boss.Position); var at = boss.Position - way * (boss.Bulk + 1.5f); Stand(_world.On(at.X, at.Z), YawOf(way)); _camera.Distance = 6; _camera.Yaw = YawOf(way) + 0.6f; _camera.Snap(_player.Position, _world); await FilmBattle(lair, seconds, _ => Careful(lair), side: 0.6f);
    }

    /// <summary>The hero alone on the glass, not moving, while it is somewhere below.</summary>
    private async Task WyrmWait(float seconds)
    {
        var lair = await WyrmUnder(18.3, 0.3f); var p = _player.Position; var yaw = _player.Yaw;
        await Film(seconds, k => { _hud.Visible = false; if (_player.IsInsideTree()) { var a = yaw + Mathf.Lerp(0.9f, 0.45f, k); var look = p + Vector3.Up * 1.0f; _camera.Look(look + new Vector3(Mathf.Sin(a), -0.08f, Mathf.Cos(a)) * Mathf.Lerp(5.5f, 3, k), look, Lens(40)); } }, () => { Heal(); return new Intent(); }, heal: false);
    }
}
