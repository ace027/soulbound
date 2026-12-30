using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Shots of the worlds made from a seed. Their names begin with "world-", and "Test mode" stands on every one of them, because the normal game stays on the patch.</summary>
public partial class Main
{
    /// <summary>The world the shots are in, and the one after it. Fixed, so that every shot shows the same two.</summary>
    private const ulong FirstWorld = 7, NextWorld = 31, ThirdWorld = 2;

    private WideLand Wide => _world.Wide ?? throw new InvalidOperationException("This shot needs the world of a seed.");
    private Vector2 PlaceAt(WorldPlace p) => Wide.Here(p.X, p.Z);

    private bool _labeled;
    /// <summary>A life in the world of that seed, with the land around the camera there in every picture.</summary>
    private void In(ulong seed)
    {
        _worlds = true; var life = Holding(null); life.World = new LifeWorld(seed, WorldGround.Version); BeginLife(life); _world.Far!.Patient = true;
        if (_labeled) return; _labeled = true; var layer = Over(20); var words = Hud.Text(Hud.Strong, 22, Hud.Gold); words.Text = Ui.Word(_content, "film.test_mode"); words.HorizontalAlignment = HorizontalAlignment.Center;
        Ui.Pin(Ui.Fill(layer, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }), words, 0.5f, 0, new Vector2(-150, 14), new Vector2(300, 30));
    }

    /// <summary>Stand somewhere far off, once the ground and the town there are solid.</summary>
    private async Task Settle(Vector2 at, float yaw)
    {
        Stand(_world.On(at.X, at.Y), yaw); _camera.Snap(_player.Position, _world); for (var i = 0; i < 900 && (i < 8 || !_world.Far!.Solid(_player.Position) || !_towns.Stands(_player.Position)); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); }
        Stand(_world.On(at.X, at.Y), yaw); _camera.Snap(_player.Position, _world); await Prepare(0.4f);
    }

    private async Task<Chart> Drawn() { while (!_chart!.IsCompleted) await Frame(); return await _chart; }

    /// <summary>Dawnwick's valley from above, then farther and farther out.</summary>
    private async Task WorldOut(float seconds, ulong seed)
    {
        In(seed); Light(10); Quiet(); await Prepare(0.3f); var valley = _world.On(20, 200); var start = new Vector3(-60, 60, -160); var end = new Vector3(-500, 900, -1500);
        await Film(seconds, k => { var s = Mathf.SmoothStep(0, 1, k); _player.Visible = false; _world.Haze = Mathf.Lerp(1, 0.18f, s); _camera.Look(valley + start.Lerp(end, s * s), valley + new Vector3(0, 0, Mathf.Lerp(0, 500, s)), Lens(WideFov)); });
    }

    /// <summary>Over one land after another, a short flight for each: along a road, or past a mountain. The land is chosen by its place in the world's own list.</summary>
    private async Task WorldFlight(float seconds, string land)
    {
        In(FirstWorld); Light(land == "frostreach" ? 11 : 9.5); Quiet(); var places = Wide.Earth.Places.Where(p => p.Land == land && p.Kind is PlaceKind.Haven or PlaceKind.Boss or PlaceKind.Works or PlaceKind.Wilds && p.Land == land).ToList();
        var town = places.First(p => p.Kind == PlaceKind.Haven); var far = places.MaxBy(p => PlaceAt(p).DistanceTo(PlaceAt(town)))!; var way = (PlaceAt(far) - PlaceAt(town)).Normalized(); var from = PlaceAt(town) - way * 420; var to = from + way * 60 * seconds;
        // High enough for whatever stands under the way.
        var high = Enumerable.Range(0, 30).Max(i => { var p = from.Lerp(to + way * 200, i / 29f); return _world.Height(p.X, p.Y); }); var begin = _world.Height(from.X, from.Y); var up = Math.Min(high + 60, begin + 220);
        await Settle(from, 0); Quiet();
        await Film(seconds, k => { _player.Visible = false; var p = from.Lerp(to, k); var eye = new Vector3(p.X, Math.Max(up, _world.Height(p.X, p.Y) + 45), p.Y); _camera.Look(eye, eye + new Vector3(way.X, -0.32f, way.Y) * 100, Lens(58)); });
    }

    /// <summary>The maps of three worlds next to each other, with everything on them, as only this film shows them.</summary>
    private async Task ThreeMaps(float seconds)
    {
        In(FirstWorld); Quiet(); ulong[] seeds = [FirstWorld, NextWorld, ThirdWorld]; var all = Ui.Fill(Over(10), new ColorRect { Color = new Color("0b101c") }); var sheets = new List<Control>();
        for (var i = 0; i < 3; i++)
        {
            var land = new WideLand(_content, seeds[i]); var chart = await Chart.Draw(_content, land); var knows = Holding(null); foreach (var l in land.World.Lands) knows.VisitedRegions.Add(l.Id);
            foreach (var p in land.Earth.Places) knows.ContextsSeen[Formulas.Context("discover", p.Id, p.Land)] = 1; 
            var sheet = new MapScreen.Sheet(_content, land, chart, knows, new Vector2(-99, -99), 0) { Whole = true, Modulate = Colors.Transparent }; all.AddChild(sheet); sheet.AnchorLeft = i / 3f; sheet.AnchorRight = (i + 1) / 3f; sheet.AnchorBottom = 1; sheet.OffsetLeft = i == 0 ? 24 : 12; sheet.OffsetRight = i == 2 ? -24 : -12; sheet.OffsetTop = 60; sheet.OffsetBottom = -30; sheets.Add(sheet);
        }
        await Prepare(0.2f); await Film(seconds, k => { for (var i = 0; i < 3; i++) sheets[i].Modulate = Colors.White with { A = Mathf.Clamp((k * seconds - i * 1.6f) / 0.6f, 0, 1) }; });
    }
    private CanvasLayer Over(int layer) { var l = new CanvasLayer { Layer = layer }; AddChild(l); return l; }

    /// <summary>The map as the player opens it: the land of birth is drawn, the rest is blank. Then closer, to what people in town say about the next ones.</summary>
    private async Task WorldMap(float seconds, ulong seed)
    {
        In(seed); Light(10); Quiet(); Stand(_world.On(3, 6), 0.4f); await Drawn(); await Prepare(0.6f); OpenMap(); if (_map is null) throw new InvalidOperationException("The map didn't open."); if (GetWindow().Size.X < GetWindow().Size.Y) { Enlarge(720); _map.MakeUpright(); } await Prepare(0.2f);
        var paper = _map.Paper; paper.Zoom(0.01f, paper.Size / 2); var t = 0f; var turn = seconds * 0.5f;
        await Film(seconds, _ => { t += Step(); if (t > turn && t < turn + 3) paper.Zoom(MathF.Exp(Step() * 0.42f), paper.Me); });
    }

    // ---- on foot ------------------------------------------------------------------------

    /// <summary>The points of a way as a line on the ground, from the end that belongs to this place.</summary>
    private Vector2[] LineOf(WorldWay way, WorldPlace start) { var line = way.Line.Select(p => Wide.Here(p.X, p.Z)).ToArray(); if (line[0].DistanceTo(PlaceAt(start)) > line[^1].DistanceTo(PlaceAt(start))) Array.Reverse(line); return line; }

    /// <summary>Keeps to a line on the ground.</summary>
    private Func<Intent> Along(IReadOnlyList<Vector2> line, float pace = 1)
    {
        var next = 1; return () => { var here = new Vector2(_player.Position.X, _player.Position.Z); while (next < line.Count && here.DistanceTo(line[next]) < 2) next++; if (next >= line.Count) return new Intent(); var way = (line[next] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y) * pace }; };
    }

    /// <summary>A piece of the longest road, on foot. Nobody gets in the way.</summary>
    private async Task WorldRoad(float seconds, float share)
    {
        In(FirstWorld); Light(9); Quiet(); static double Long(WorldWay w) => w.Line.Zip(w.Line.Skip(1), (a, b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z))).Sum();
        var road = Wide.Earth.Ways.Where(w => w.Road).MaxBy(Long)!; var line = road.Line.Select(p => Wide.Here(p.X, p.Z)).ToArray(); var begin = (int)(line.Length * share); line = line[begin..];
        var way = line[Math.Min(3, line.Length - 1)] - line[0]; await Settle(line[0], Mathf.Atan2(way.X, way.Y)); Quiet(); _camera.Release(); _camera.Distance = 5.2f; _camera.Pitch = -0.12f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
        await Film(seconds, _ => { Follow(_player.Yaw + 0.25f, 0); _camera.Fov = Lens(58); }, Along(line), show: true);
    }

    /// <summary>At the wayshrine: the page of places, a choice, five seconds of standing still, and out at the other shrine.</summary>
    private async Task Leylines(float seconds)
    {
        In(FirstWorld); Light(17); Quiet(); await Drawn(); foreach (var town in Wide.Towns.Where(x => x.Place.Kind == PlaceKind.Haven).Take(3)) _fight.Visit(town.Place.Id); _fight.Life.Motes = 60; Stand(_world.On(0, 9), Mathf.Pi); await Prepare(0.4f); _camera.Release(); _camera.Distance = 5; _camera.Pitch = -0.15f; _camera.Yaw = Mathf.Pi + 0.35f; _camera.Snap(_player.Position, _world);
        var opened = -1f; var gone = -1f; var t = 0f; var walked = 0f; var arrived = false; _fight.LeyTaken += _ => { arrived = true; };
        await Film(seconds, _ => { t += Step(); if (_map is not null && gone < 0) { if (opened < 0) opened = t; if (t > opened + 3.6f) { gone = t; var to = _map.Ways.Keys.Last(); Follow(to); } } else if (_map is null) Follow(arrived ? _player.Yaw + 0.5f : Mathf.Pi + 0.35f, 0); }, () =>
        {
            if (arrived) { if (_arrived >= 0) return new Intent(); walked += Step(); return walked > 1.2f && walked < 6 ? new Intent { Move = _player.Facing * 0.6f } : new Intent(); }
            if (gone >= 0 || opened >= 0) return new Intent(); if (new Vector2(_player.Position.X, _player.Position.Z).Length() > 3.2f) return new Intent { Move = Vector3.Forward * 0.6f }; return new Intent { Use = t > 2.5f };
        }, show: true);
    }

    /// <summary>One group of the wild, from near. The player stands far behind the camera.</summary>
    private async Task Wildlife(float seconds, string creature)
    {
        // Not on a beach: solid ground all around, as far as one sees.
        int Inland(WorldGroup x) => Enumerable.Range(0, 24).Count(i => { var p = Wide.Here(x.X, x.Z) + Vector2.FromAngle(i % 8 * Mathf.Pi / 4) * (70 * (1 + i / 8)); return _world.Height(p.X, p.Y) > _world.Water(new Vector3(p.X, 0, p.Y)) + 0.5f; });
        In(FirstWorld); Light(10); Quiet(); if (Wide.Life.Groups.All(x => x.Creature != creature)) In(NextWorld); var group = Wide.Life.Groups.Where(x => x.Creature == creature).OrderByDescending(Inland).ThenBy(x => x.Number).First(); var middle = Wide.Here(group.X, group.Z);
        await Settle(middle + new Vector2(0, 38), Mathf.Pi); await Prepare(1.5f); var herd = OfHerd(group.Number).ToList(); if (herd.Count == 0) throw new InvalidOperationException($"No {creature} came.");
        var tall = herd[0].Kind.Bulk; var back = 3 + tall * 3.4f; var at = herd.Aggregate(Vector3.Zero, (a, c) => a + c.Position) / herd.Count + Vector3.Up * (0.6f + tall * 0.6f);
        await Film(seconds, k => { _player.Visible = false; var a = Mathf.Lerp(0.5f, 1.0f, k); var eye = at + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * back; eye.Y = Math.Max(at.Y + 0.5f, _world.Height(eye.X, eye.Z) + 1.1f); _camera.Look(eye, at, Lens(46)); });
    }

    /// <summary>Along the road and through the gate of a town where nobody lives yet, to its square.</summary>
    private async Task EmptyTown(float seconds)
    {
        In(FirstWorld); Light(16); Quiet(); var town = Wide.Towns.First(x => x.Place.Kind == PlaceKind.Haven); var middle = PlaceAt(town.Place); var way = Wide.Earth.Ways.First(w => w.Road && (w.From == town.Place.Id || w.To == town.Place.Id)); var line = LineOf(way, town.Place).TakeWhile(p => p.DistanceTo(middle) < 76).Reverse().Where(p => p.DistanceTo(middle) > 7).ToList(); line.Add(middle + (line[^1] - middle).Normalized() * 8);
        await Settle(line[0], YawOf(new Vector3(line[2].X - line[0].X, 0, line[2].Y - line[0].Y))); Quiet(); _camera.Release(); _camera.Distance = 5; _camera.Pitch = -0.08f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
        await Film(seconds, k => { Follow(_player.Yaw + Mathf.Lerp(0.1f, 0.45f, k), 0); _camera.Fov = Lens(60); }, Along(line, 0.85f), show: true);
    }

    // ---- from one world to the next -------------------------------------------------------

    private async Task WorldFall(float seconds) { In(FirstWorld); await LastBlow(seconds); }
    private async Task WorldReborn(float seconds) { In(FirstWorld); await RebornAs("elf", seconds); }

    /// <summary>The first steps of the next life, in its own world.</summary>
    private async Task WorldWakes(float seconds)
    {
        _race = "elf"; In(NextWorld); Light(7.5); Quiet(); await Prepare(0.4f); _camera.Release(); _camera.Distance = 4.4f; _camera.Pitch = -0.05f; var yaw = _player.Yaw; _camera.Yaw = yaw - 0.6f; _camera.Snap(_player.Position, _world);
        await Film(seconds, k => { Follow(yaw + Mathf.Lerp(-0.6f, 0.5f, k), 0); _camera.Fov = Lens(58); }, () => new Intent { Move = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * 0.6f }, show: true);
    }

    /// <summary>The next world in the evening, from high up, while the light goes.</summary>
    private async Task WorldEvening(float seconds)
    {
        In(NextWorld); Light(17.6); Quiet(); await Prepare(0.3f); var from = _world.On(Land.Middle.X, Land.Middle.Y) + new Vector3(200, 190, -500); var to = from + new Vector3(-260, 60, 300);
        await Film(seconds, k => { Light(17.6 + 1.1 * k); _player.Visible = false; var eye = from.Lerp(to, k); var a = Mathf.Lerp(0.5f, 1.1f, k); _camera.Look(eye, eye + new Vector3(Mathf.Sin(a), -0.16f, Mathf.Cos(a)) * 100, Lens(56)); });
    }
}
