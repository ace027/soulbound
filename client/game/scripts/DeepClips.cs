using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Staged shots of the dungeons, the caves and the land under a world of a seed. All of them say "Test mode". See <see cref="Film"/>.</summary>
public partial class Main
{
    private List<Doors.Door> DoorsTo(PlaceKind kind) => [.. _doors.All.Where(d => d.Place.Kind == kind && !IsFoot(d))];
    private static Vector3 Ahead(float yaw) => new(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
    private void TakeTorch() { Goods(("torch", 2)); _fight.Life.Belongings!.Goods.Remove("healing_draught"); }

    /// <summary>In front of a door, so many meters away, and looking at it.</summary>
    private async Task Before(Doors.Door door, float away, bool alone = true)
    {
        var at = door.Front + Ahead(door.Yaw) * away; await Settle(new Vector2(at.X, at.Z), door.Yaw + Mathf.Pi); if (alone) Nobody(60); _camera.Release(); _camera.Distance = 5.4f; _camera.Pitch = -0.08f; _camera.Yaw = door.Yaw + Mathf.Pi; _camera.Snap(_player.Position, _world);
    }
    private void Nobody(float near) { foreach (var c in _creatures.Where(c => !c.Deep && c.Room < 0 && c.Position.DistanceTo(_player.Position) < near).ToList()) { _creatures.Remove(c); c.QueueFree(); } }

    /// <summary>Behind a door, with the picture already light.</summary>
    private async Task Inside(Doors.Door door, bool torch = false)
    {
        EnterDen(door); for (var i = 0; i < 6; i++) await Frame(); Stand(_player.Position, _player.Yaw); _hud.Fade(0); if (torch) { TakeTorch(); var first = true; await Prepare(1.5f, () => { var i = new Intent { Take = first }; first = false; return i; }); if (_fight.LitFor <= 0) GD.Print("The torch isn't lit."); } else await Prepare(0.4f);
        _camera.Release(); _camera.Distance = 4.2f; _camera.Pitch = -0.12f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
    }

    /// <summary>On foot through a den, room after room.</summary>
    private Func<Intent> Through(IReadOnlyList<Vector3> goals, float pace = 1)
    {
        var n = 0; return () => { while (n < goals.Count && ((_player.Position - goals[n]) with { Y = 0 }).Length() < 1.4f) n++; return n >= goals.Count ? new Intent() : new Intent { Move = ((_den!.Way(_player.Position, goals[n]) - _player.Position) with { Y = 0 }).Normalized() * pace }; };
    }
    private void LeadOn(float side = 0.12f) { Follow(_player.Yaw + side, 0, 1.6f); _camera.Fov = Lens(62); }

    /// <summary>From high up over the land, down to a dark door in a hillside.</summary>
    private async Task DoorInHill(float seconds)
    {
        In(FirstWorld); Light(10); Quiet(); var door = DoorsTo(PlaceKind.CaveMouth)[0]; await Before(door, 9); var way = Ahead(door.Yaw); var side = new Vector3(way.Z, 0, -way.X); var goal = door.Front + Vector3.Up * 1.4f; var from = door.Front + way * 150 + side * 60 + Vector3.Up * 95; var to = door.Front + way * 11 + side * 2.5f; to.Y = Math.Max(to.Y, _world.Height(to.X, to.Z)) + 2.2f;
        await Film(seconds, k => { _player.Visible = false; var s = 1 - Mathf.Pow(1 - k, 2.4f); var eye = from.Lerp(to, s); eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 1.8f); _camera.Look(eye, goal, Lens(55)); });
    }

    /// <summary>Up to the door of a dungeon, until its words say whose it is and how strong they are inside.</summary>
    private async Task AtDungeon(float seconds, int which)
    {
        In(FirstWorld); Light(which == 1 ? 9 : which == 2 ? 12 : 16.5); Quiet(); var doors = DoorsTo(PlaceKind.Dungeon).GroupBy(d => d.Place.Land).Select(g => g.First()).OrderBy(d => _doors.Plan(d.Place).Levels.Most).ToList(); var door = doors[which switch { 1 => 0, 2 => doors.Count / 2, _ => doors.Count - 1 }]; await Before(door, 9.5f); GD.Print($"{door.Place.Id} in {door.Place.Land}");
        await Film(seconds, _ => { Follow(door.Yaw + Mathf.Pi + 0.25f, 0); _camera.Fov = Lens(58); }, () => WalkTo(door.Front, 0.75f, 0.8f), show: true); GD.Print($"\"{_hud.Offered}\"");
    }

    /// <summary>Into the smallest dungeon: the first rooms, and whoever lives in them.</summary>
    private async Task SmallDungeon(float seconds)
    {
        In(FirstWorld); Quiet(); TrainSpells(_fight.Life); var door = DoorsTo(PlaceKind.Dungeon).MinBy(d => _doors.Plan(d.Place).Rooms.Count * 100 + _doors.Plan(d.Place).Levels.Most)!; await Before(door, 2); await Inside(door); var den = _den!; var bot = new Bot(7) { Deep = den }; GD.Print($"{door.Place.Id}, {den.Plan.Rooms.Count} rooms");
        await Film(seconds, _ => LeadOn(0.3f), () => bot.Think(_player, _creatures, _fight), show: true);
    }

    /// <summary>A large one: down the stairs from one floor to the next.</summary>
    private async Task DownTheStairs(float seconds)
    {
        In(FirstWorld); Quiet(); var door = DoorsTo(PlaceKind.Dungeon).MaxBy(d => _doors.Plan(d.Place).Rooms.Count)!; await Before(door, 2); await Inside(door); var den = _den!; var stairs = den.Plan.Halls.Where(h => h.DownB - h.DownA > 1).MinBy(h => h.From)!; foreach (var c in den.All.ToList()) c.MoveTo(c.Position + new Vector3(0, 0, 400)); GD.Print($"{door.Place.Id}, {den.Plan.Rooms.Count} rooms, {den.Plan.Rooms.Max(r => r.Floor) + 1} floors");
        Vector3 On(double x, double z, double down) => den.GlobalPosition + new Vector3((float)x, 0.1f - (float)down, (float)z); var top = On(stairs.AX, stairs.AZ, stairs.DownA); var foot = On(stairs.BX, stairs.BZ, stairs.DownB); var way = ((foot - top) with { Y = 0 }).Normalized(); var from = top - way * 3; Stand(from, Mathf.Atan2(way.X, way.Z)); await Prepare(0.4f); _camera.Distance = 4.6f; _camera.Pitch = -0.3f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
        await Film(seconds, _ => LeadOn(0.05f), Through([foot, den.Middle(stairs.To)], 1), show: true);
    }

    /// <summary>The Core Warden by its core. Its heavy blow is made of what the core is made of.</summary>
    private async Task Warden(float seconds)
    {
        In(FirstWorld); Quiet(); var door = DoorsTo(PlaceKind.Dungeon).First(d => _doors.Plan(d.Place).Groups.Any(g => g.Creature == "core_warden")); await Before(door, 2); await Inside(door); var den = _den!; var foe = den.All.First(c => c.Kind.Id == "core_warden"); foreach (var c in den.All.Where(c => c != foe).ToList()) c.MoveTo(c.Position + new Vector3(0, 0, 400)); GD.Print($"{door.Place.Id}: {den.Plan.Core} of {den.Plan.Aspect}");
        foe.Toughen(6); Stand(foe.Position + new Vector3(-5, 0, 0), Mathf.Pi / 2); await Prepare(0.4f); foe.Provoke(); _camera.Distance = 5.6f; _camera.Pitch = -0.16f; _camera.Yaw = _player.Yaw + 0.35f; _camera.Snap(_player.Position, _world); var t = 0f; var move = "";
        // Back from the blow, but not up against the wall, where the camera has no room.
        var middle = den.Middle(foe.Room); Vector3 Away() { var back = -Toward(foe.Position); if (Mathf.Abs(_player.Position.X - middle.X) < 5.5f) return back; var aside = new Vector3(back.Z, 0, -back.X); return aside.Dot(middle - _player.Position) > 0 ? aside : -aside; }
        await Film(seconds, _ => { Follow(YawOf(Toward(foe.Position)), 0.35f); _camera.Fov = Lens(60); }, () =>
        {
            t += Step(); if (foe.Mind.Mood is Soulbound.World.Mood.WindUp && move != "x") { move = "x"; GD.Print($"Winds up at {t:0.0}, reach {foe.Reach:0.0}"); } else if (foe.Mind.Mood is not Soulbound.World.Mood.WindUp) move = "";
            var gap = foe.Position.DistanceTo(_player.Position); if (foe.BlowIn is < 0.22f && gap < foe.Reach + 1) return new Intent { Dodge = true, Move = Away() }; if (foe.BlowIn is not null) return new Intent { Move = gap < foe.Reach + 0.5f ? Away() * 0.7f : Vector3.Zero, Aim = Toward(foe.Position) };
            return gap > 2.2f + foe.Bulk ? new Intent { Move = Toward(foe.Position) * 0.8f } : new Intent { Attack = true, Aim = Toward(foe.Position) };
        }, show: true);
    }

    /// <summary>With a torch through a cave, from one chamber to the next.</summary>
    private async Task InCave(float seconds)
    {
        In(FirstWorld); Quiet(); var door = DoorsTo(PlaceKind.Caves).MaxBy(d => _doors.Plan(d.Place).Rooms.Count)!; await Before(door, 2); await Inside(door, torch: true); var den = _den!; foreach (var c in den.All.ToList()) c.MoveTo(c.Position + new Vector3(0, 0, 400));
        await Film(seconds, _ => LeadOn(), Through([.. den.Plan.Rooms.Skip(1).Select(r => den.Middle(r.Number))], 0.85f), show: true);
    }

    /// <summary>Along the grass to a cave mouth that leads much farther down.</summary>
    private async Task CaveMouth(float seconds)
    {
        In(FirstWorld); Light(15); Quiet(); var door = DoorsTo(PlaceKind.CaveMouth)[0]; await Before(door, 14); await Film(seconds, _ => { Follow(door.Yaw + Mathf.Pi - 0.3f, 0); _camera.Fov = Lens(58); }, () => WalkTo(door.Front, 0.8f, 0.8f), show: true); GD.Print($"\"{_hud.Offered}\"");
    }

    /// <summary>Down the long tunnel by the light of a torch.</summary>
    private async Task DownTunnel(float seconds)
    {
        In(FirstWorld); Quiet(); var door = DoorsTo(PlaceKind.CaveMouth)[0]; await Before(door, 2); await Inside(door, torch: true); var den = _den!; var goals = den.Plan.Rooms.Skip(1).Select(r => den.Middle(r.Number)).Append(den.FarEnd!.Value).ToList();
        await Film(seconds, _ => LeadOn(), Through(goals, 0.9f), show: true);
    }

    /// <summary>Out of the tunnel and along the trail, while the camera rises until one sees how large it is down here.</summary>
    private async Task ComesOut(float seconds)
    {
        In(FirstWorld); Light(12); Quiet(); var foot = _doors.OtherEnd(DoorsTo(PlaceKind.CaveMouth)[0]); var at = foot.Front + Ahead(foot.Yaw) * 6; await Settle(new Vector2(at.X, at.Z), foot.Yaw); Nobody(120); TakeTorch(); var first = true; await Prepare(1.5f, () => { var i = new Intent { Take = first }; first = false; return i; }); var trail = LineOf(Wide.Earth.Ways.First(w => w.To == foot.Place.Id || w.From == foot.Place.Id), foot.Place); var walk = Along(trail, 0.8f); var t = 0f; var eye = Vector3.Zero;
        await Film(seconds, k => { var s = Mathf.SmoothStep(0.05f, 1, k); var back = -_player.Facing; var want = _player.Position + back * Mathf.Lerp(3.4f, 11, s) + Vector3.Up * Mathf.Lerp(1.9f, 7.5f, s); eye = eye == Vector3.Zero ? want : eye.Lerp(want, 1 - Mathf.Exp(-1.8f * Step())); eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 1); _camera.Look(eye, _player.Position + _player.Facing * Mathf.Lerp(3, 14, s) + Vector3.Up * Mathf.Lerp(1.5f, 4, s), Lens(66)); }, () => { t += Step(); return t < 0.8f ? new Intent() : walk(); });
    }

    /// <summary>A slow flight through the land below: along its river, between the pillars, with the crystals over it.</summary>
    private async Task ThroughTheDeep(float seconds)
    {
        In(FirstWorld); Light(12); Quiet(); var town = Wide.Towns.First(x => x.Place.Id == "deephold"); var river = Wide.Earth.Rivers.Where(r => Wide.Earth.IsDeep(r[r.Count / 2].Z)).MaxBy(r => r.Count)!; var line = river.Select(p => Wide.Here(p.X, p.Z)).ToArray(); var begin = line.Length / 3; Vector2 On(float along) { var i = begin; while (i < line.Length - 2 && along > line[i].DistanceTo(line[i + 1])) { along -= line[i].DistanceTo(line[i + 1]); i++; } return line[i].MoveToward(line[i + 1], along); }
        await Settle(On(0) + new Vector2(12, 0), 0); Nobody(200); var eye = Vector3.Zero; var look = Vector3.Zero;
        await Film(seconds, k => { _player.Visible = false; var far = k * seconds * 9; /* farther on the sky shows through the edge of the roof */ var a = On(far); var b = On(far + 60); var wantEye = new Vector3(a.X, _world.Height(a.X, a.Y) + Mathf.Lerp(7, 15, k), a.Y); var wantLook = new Vector3(b.X, _world.Height(b.X, b.Y) + Mathf.Lerp(6, 22, k), b.Y); eye = eye == Vector3.Zero ? wantEye : eye.Lerp(wantEye, 1 - Mathf.Exp(-1.2f * Step())); look = look == Vector3.Zero ? wantLook : look.Lerp(wantLook, 1 - Mathf.Exp(-1.0f * Step())); _camera.Look(eye, look, Lens(64)); });
    }

    /// <summary>Deephold: the lit windows from above the square and the people in it, or the hero there while somebody walks past.</summary>
    private async Task Deephold(float seconds, bool alone)
    {
        In(FirstWorld); Light(12); Quiet(); var town = Wide.Towns.First(x => x.Place.Id == "deephold"); var middle = PlaceAt(town.Place); var road = LineOf(Wide.Earth.Ways.First(w => w.From == "deephold" || w.To == "deephold"), town.Place).Where(p => p.DistanceTo(middle) is > 9 and < 60).ToArray(); var from = road.MinBy(p => Math.Abs(p.DistanceTo(middle) - (alone ? 24 : 40))); var way = (middle - from).Normalized(); await Settle(from, Mathf.Atan2(way.X, way.Y)); Nobody(200); await Peopled(); var ground = _world.On(middle.X, middle.Y);
        if (alone)
        {
            // Somebody who lives there crosses the way in front of the player.
            var stop = middle - way * 10; var across = new Vector2(way.Y, -way.X); var ahead = middle - way * 12; var passer = _folk.All.Where(p => p.Def.Home == "deephold" && p.Visible && !p.Def.Child).MinBy(p => new Vector2(p.Position.X, p.Position.Z).DistanceTo(ahead + across * 7))!; var side0 = new Vector2(passer.Position.X, passer.Position.Z) - ahead; var hand = side0.Dot(across) < 0 ? -1 : 1; passer.Led = _world.On(ahead.X + across.X * hand * 7, ahead.Y + across.Y * hand * 7); await Prepare(0.1f); var goal = ahead - across * hand * 8 - way * 2; passer.March(goal, 1.35f);
            await Film(seconds, k => { var s = Mathf.SmoothStep(0, 1, k); var side = new Vector3(way.Y, 0, -way.X); var eye = _player.Position - new Vector3(way.X, 0, way.Y) * Mathf.Lerp(3.6f, 9, s) + side * Mathf.Lerp(1.2f, 3, s) + Vector3.Up * Mathf.Lerp(1.7f, 5, s); eye.Y = Math.Max(eye.Y, _world.Height(eye.X, eye.Z) + 0.8f); _camera.Look(eye, _player.Position + new Vector3(way.X, 0, way.Y) * 5 + Vector3.Up * 1.8f, Lens(58)); }, () => WalkTo(_world.On(stop.X, stop.Y), 0.42f, 0.6f)); return;
        }
        await Film(seconds, k => { _player.Visible = false; var a = Mathf.Atan2(-way.X, -way.Y) + Mathf.Lerp(0.05f, 0.8f, k); var eye = ground + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * Mathf.Lerp(34, 24, k) + Vector3.Up * Mathf.Lerp(13, 7, k); _camera.Look(eye, ground + Vector3.Up * 2.5f, Lens(56)); });
    }

    /// <summary>The map, turned over to the sheet of the land below.</summary>
    private async Task MapBelow(float seconds)
    {
        In(FirstWorld); Light(12); Quiet(); var middle = PlaceAt(Wide.Towns.First(x => x.Place.Id == "deephold").Place); await Settle(middle + new Vector2(9, 0), 0); await Drawn(); await Prepare(0.8f); OpenMap(); if (_map is null) throw new InvalidOperationException("The map didn't open."); if (GetWindow().Size.X < GetWindow().Size.Y) { Enlarge(720); _map.MakeUpright(); } await Prepare(0.2f); _map.TurnOver?.Invoke(); await Prepare(0.3f); var t = 0f; var cues = new Cues((seconds * 0.4f, () => _map.TurnOver?.Invoke()));
        await Film(seconds, _ => { t += Step(); cues.Step(t); }, show: true, heal: false);
    }

    /// <summary>The last steps up the tunnel, and out into the light of day.</summary>
    private async Task IntoDaylight(float seconds)
    {
        In(FirstWorld); Light(9.5); Quiet(); var door = DoorsTo(PlaceKind.CaveMouth)[0]; await Before(door, 2); await Inside(door, torch: true); var den = _den!; var up = den.Landing + new Vector3(0, 0, 9); Stand(up, Mathf.Pi); await Prepare(0.4f); _camera.Yaw = Mathf.Pi; _camera.Snap(_player.Position, _world); var used = false; var t = 0f; var outside = -1f;
        await Film(seconds, _ => { if (_den is not null) LeadOn(); else { if (outside < 0) { outside = t; Nobody(60); _camera.Yaw = door.Yaw; _camera.Snap(_player.Position, _world); } Follow(door.Yaw + 0.3f, 0, 0.8f); _camera.Fov = Lens(62); } }, () =>
        {
            t += Step(); if (_den is { } here) { var gap = ((_player.Position - here.Landing) with { Y = 0 }).Length(); if (gap > 1.2f && !used) return new Intent { Move = ((here.Landing - _player.Position) with { Y = 0 }).Normalized() * 0.8f }; if (used) return new Intent(); used = true; return new Intent { Use = true }; }
            return t > outside + 0.7f ? new Intent { Move = Ahead(door.Yaw) * 0.6f } : new Intent();
        }, show: true); GD.Print($"Outside at {outside:0.0}");
    }
}
