using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>Shots of the towns of the seed and the people in them, of the ferries, and of the skills that come from living badly. See <see cref="Film"/>.</summary>
public partial class Main
{
    private TownPlan FirstTown => Wide.Towns.First(x => x.Place.Kind == PlaceKind.Haven);

    /// <summary>Wait until everybody who belongs here is about.</summary>
    private async Task Peopled() { for (var i = 0; i < 200 && !_folk.Stands(_player.Position); i++) await Prepare(0.1f); if (!_folk.Stands(_player.Position)) throw new InvalidOperationException("Nobody came."); }

    /// <summary>The road into the first town, from so many meters before its middle to a few before it.</summary>
    private (List<Vector2> Line, Vector2 Middle) RoadIn(float from)
    {
        var town = FirstTown; var middle = PlaceAt(town.Place); var way = Wide.Earth.Ways.First(w => w.Road && (w.From == town.Place.Id || w.To == town.Place.Id)); var line = LineOf(way, town.Place).TakeWhile(p => p.DistanceTo(middle) < from).Reverse().Where(p => p.DistanceTo(middle) > 7).ToList(); line.Add(middle + (line[^1] - middle).Normalized() * 8);
        // The points of a road lie far apart, so there are some in between.
        var before = LineOf(way, town.Place).First(p => p.DistanceTo(middle) >= from); line.Insert(0, before); var close = new List<Vector2>(); for (var i = 1; i < line.Count; i++) { var n = Math.Max(1, (int)line[i - 1].DistanceTo(line[i])); for (var j = 0; j < n; j++) close.Add(line[i - 1].Lerp(line[i], j / (float)n)); }
        close.Add(line[^1]); return (close.SkipWhile(p => p.DistanceTo(middle) > from).ToList(), middle);
    }

    /// <summary>Along the road and through the gate of a town, past its people at work, to its square.</summary>
    /// <summary>On from a spot in a town, from one of its people to the next, around whatever stands there.</summary>
    private List<Vector2> AmongThem(Vector2 from)
    {
        var line = new List<Vector2> { from }; var left = _folk.All.Where(p => !p.Def.Outside && !_folk.Own.Contains(p)).Select(p => p.At(_world.Sky.Hour)).Where(s => !s.Indoors).Select(s => s.At + new Vector2(Mathf.Sin(s.Yaw), Mathf.Cos(s.Yaw)) * 2.2f).Where(p => p.DistanceTo(from) < 34).ToList();
        for (var i = 0; i < 4 && left.Count > 0; i++) { var next = i == 0 ? left.MaxBy(p => left.Count(o => o.DistanceTo(p) < 9)) : left.MinBy(p => p.DistanceTo(line[^1])); left.RemoveAll(p => p.DistanceTo(next) < 3); if (_towns.Way(line[^1], next) is { } way) line.AddRange(way.Skip(1)); }
        GD.Print($"Among them: {string.Join(" ", line.Select(p => (p - from).Round()))}, {left.Count} not visited"); return line;
    }

    /// <param name="cut">After so much of the shot it goes on this near to the middle, for a short one.</param>
    private async Task TownAtWork(float seconds, ulong seed, float from, float cut = 2, float near = 26)
    {
        In(seed); Light(11); Quiet(); var (line, middle) = RoadIn(from); await Settle(line[0], YawOf(new Vector3(line[2].X - line[0].X, 0, line[2].Y - line[0].Y))); Quiet(); await Peopled(); _camera.Release(); _camera.Distance = 5; _camera.Pitch = -0.08f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world);
        line.RemoveAll(p => p.DistanceTo(middle) < 14); line.AddRange(AmongThem(line[^1])); var walk = Along(line, 0.85f); var jumped = false; await Film(seconds, k =>
        {
            if (k >= cut && !jumped) { jumped = true; var rest = line.SkipWhile(p => p.DistanceTo(middle) > near).ToList(); walk = Along(rest, 0.75f); Stand(_world.On(rest[0].X, rest[0].Y), YawOf(new Vector3(rest[2].X - rest[0].X, 0, rest[2].Y - rest[0].Y))); _camera.Yaw = _player.Yaw + 0.3f; _camera.Snap(_player.Position, _world); }
            Follow(_player.Yaw + Mathf.Lerp(0.1f, 0.45f, k), 0); _camera.Fov = Lens(60);
        }, () => walk(), show: true); GD.Print($"Ends at {(new Vector2(_player.Position.X, _player.Position.Z) - line[^1]).Round()} from the last one, {_player.Speed:0.0} m/s");
    }

    /// <summary>Three people of one town from near, one after another, each with their name, their work and what they are like.</summary>
    private async Task Faces(float seconds)
    {
        In(FirstWorld); Light(11); Quiet(); var town = FirstTown; var middle = PlaceAt(town.Place); await Settle(middle + new Vector2(3, 0), 0); await Peopled(); string[] posts = ["smith", "priest", "trader"]; var three = posts.Select(p => Who(Soulbound.Rules.Townsfolk.Id(town.Place.Id, p))).ToList();
        var tall = GetWindow().Size.X < GetWindow().Size.Y; var layer = Over(10); var all = Ui.Fill(layer, new Control { MouseFilter = Control.MouseFilterEnum.Ignore }); var dark = new ColorRect { Color = new Color("0b0f1a") with { A = 0.55f } }; Ui.Pin(all, dark, 0.5f, 0.76f, new Vector2(-460, -8), new Vector2(920, tall ? 150 : 96)); var name = Ui.Centered(Hud.Title, tall ? 62 : 34, Hud.Gold); var what = Ui.Centered(Hud.Strong, tall ? 34 : 20, Hud.Ink); Ui.Pin(all, name, 0.5f, 0.76f, new Vector2(-450, 0), new Vector2(900, tall ? 80 : 46)); Ui.Pin(all, what, 0.5f, 0.76f, new Vector2(-450, tall ? 86 : 48), new Vector2(900, tall ? 46 : 30)); var shown = -1; var stands = Vector2.Zero;
        await Film(seconds, k =>
        {
            var i = Math.Min(2, (int)(k * 3)); var part = k * 3 - i; var p = three[i]; var yaw = p.Yaw; var to = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            if (i != shown) { shown = i; name.Text = p.Called; what.Text = string.Join("  ·  ", p.Def.Traits.Take(2).Select(t => _content.Name("trait", t)).Prepend(_content.Name("role", p.Def.Role))); var off = p.Position - to * 7; Stand(off with { Y = _world.Height(off.X, off.Z) }, 0); }
            _player.Visible = false; var turn = to.Rotated(Vector3.Up, Mathf.Lerp(0.45f, 0.15f, part)); _camera.Look(p.Head + turn * Mathf.Lerp(2.1f, 1.7f, part) + Vector3.Up * 0.05f, p.Head + Vector3.Down * 0.12f, Lens(36));
        });
    }

    /// <summary>The guests of the inn in the evening, and the same town's square late at night.</summary>
    private async Task EveningAndNight(float seconds)
    {
        In(FirstWorld); Light(20.2); Quiet(); var town = FirstTown; var middle = PlaceAt(town.Place); await Settle(middle + new Vector2(3, 0), 0); await Peopled(); await Prepare(0.4f);
        var inn = town.Things.First(x => x.What == "inn"); var door = Wide.Here(inn.X, inn.Z); var out_ = new Vector2((float)inn.FaceX, (float)inn.FaceZ).Normalized(); var guests = _folk.All.Where(p => p.Def.Home == town.Place.Id && p.Visible && new Vector2(p.Position.X, p.Position.Z).DistanceTo(door) < 26).ToList(); GD.Print($"{guests.Count} at the inn"); if (guests.Count == 0) throw new InvalidOperationException("Nobody is at the inn.");
        var them = guests.Aggregate(Vector3.Zero, (a, p) => a + p.Position) / guests.Count + Vector3.Up * 1.2f; var side = new Vector2(out_.Y, -out_.X); var night = false;
        await Film(seconds, k =>
        {
            _player.Visible = false; if (k < 0.5f) { var s = Mathf.SmoothStep(0, 1, k * 2); var from = new Vector2(them.X, them.Z) + out_ * Mathf.Lerp(11, 8, s) + side * Mathf.Lerp(-3.5f, 2, s); _camera.Look(new Vector3(from.X, _world.Height(from.X, from.Y) + 2.4f, from.Y), them, Lens(50)); return; }
            if (!night) { night = true; Light(23.6); } foreach (var p in _folk.All) if (p.Position.DistanceTo(_camera.GlobalPosition) < 5) p.Visible = false; var q = k * 2 - 1; var a = Mathf.Pi + Mathf.Atan2(out_.X, out_.Y) + Mathf.Lerp(0.2f, 0.7f, q); var eye = middle + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 15; _camera.Look(new Vector3(eye.X, _world.Height(eye.X, eye.Y) + 4.6f, eye.Y), _world.On(middle.X, middle.Y) + Vector3.Up * 1.6f, Lens(56));
        });
    }

    /// <summary>Up to a town whose rulers have had enough of this player. The words on the screen say so at the gate.</summary>
    private async Task NotWelcome(float seconds)
    {
        In(FirstWorld); Light(17); Quiet(); var (line, middle) = RoadIn(76); await Settle(line[0], YawOf(new Vector3(line[2].X - line[0].X, 0, line[2].Y - line[0].Y))); await Peopled(); _fight.Life.Standings[Reputation.RulerOf(_content, FirstTown.Place.Id)] = new Soulbound.Rules.Standing { Now = -40 };
        var at = line.FindIndex(p => p.DistanceTo(middle) < TownPlan.WallAt + 6); Stand(_world.On(line[at].X, line[at].Y), _player.Yaw); line = line[at..]; _camera.Release(); _camera.Distance = 4.4f; _camera.Pitch = -0.08f; _camera.Yaw = _player.Yaw; _camera.Snap(_player.Position, _world); var walk = Along(line, 0.45f); var t = 0f; var told = -1f; var away = _player.Yaw + Mathf.Pi;
        await Film(seconds, _ => { t += Step(); Follow(away + Mathf.Pi + 0.25f, 0); _camera.Fov = Lens(60); }, () =>
        {
            if (new Vector2(_player.Position.X, _player.Position.Z).DistanceTo(middle) > TownPlan.WallAt + 0.8 && told < 0) return walk(); if (told < 0) told = t; return t < told + 1.6f ? new Intent() : new Intent { Move = new Vector3(Mathf.Sin(away), 0, Mathf.Cos(away)) * 0.4f };
        }, show: true, heal: false);
    }

    /// <summary>Out on a jetty, five coin into the box, off the shore, and in the dark of a long way over to the other one.</summary>
    private async Task Ferry(float seconds)
    {
        In(FirstWorld); if (Wide.Earth.Boats.All(b => b.Lair)) In(NextWorld); Light(9); Quiet(); var way = Wide.Earth.Boats.Where(b => !b.Lair).MaxBy(b => b.Meters)!; var from = way.A; Vector2 Flat(double along) { var p = _boats.On(from, along); return new(p.X, p.Z); } _fight.Life.Belongings!.Coin = 23;
        await Settle(Flat(from.Length - 11), Boats.Out(from)); for (var i = 0; i < 400 && !_boats.Stands(_player.Position); i++) { _boats.Step(_player.Position); await Frame(); } var on = _boats.On(from, from.Length - 11); Stand(on + Vector3.Up * 0.1f, Boats.Out(from)); await Prepare(0.6f); GD.Print($"{way.Id}, {way.Meters:0} m");
        _camera.Release(); _camera.Distance = 5.4f; _camera.Pitch = -0.14f; _camera.Yaw = Boats.Out(from) + 0.35f; _camera.Snap(_player.Position, _world); var end = _boats.On(from, from.Length - 2); var t = 0f; var aboard = -1f; var over = -1f; var dark = seconds - 7.2f;
        await Film(seconds, _ =>
        {
            t += Step(); if (_aboard is { } r)
            {
                if (aboard < 0) aboard = t; Follow(_player.Yaw + 0.5f, 0, 1.2f);
                if (over < 0) { var gone = Mathf.Clamp((t - dark) / 0.9f, 0, 1); _hud.Fade(gone); if (gone >= 1 && !r.Far) { r.Age = (float)_content.Config.Spec.Boats.Seconds / 2; for (var i = 0; i < 700 && !r.Far; i++) Tick(1 / 60f, new Intent()); /* the other shore comes while it is dark, and none of that is filmed */ } if (r.Far) { over = t; r.Age = (float)_content.Config.Spec.Boats.Seconds - 5; _camera.Yaw = _player.Yaw + 0.4f; } }
                if (over >= 0) _hud.Fade(1 - Mathf.Clamp((t - over - 0.3f) / 0.9f, 0, 1));
            }
            else Follow(over < 0 ? Boats.Out(from) + 0.35f : _player.Yaw + 0.3f, 0); _camera.Fov = Lens(60);
        }, () => _aboard is not null ? new Intent() : over >= 0 ? new Intent { Move = _player.Facing * 0.5f } : ((end - _player.Position) with { Y = 0 }).Length() > 1.2f ? new Intent { Move = Toward(end) * 0.7f } : new Intent { Use = aboard < 0 && t > 3.4f }, show: true); GD.Print($"Aboard at {aboard:0.0}, over at {over:0.0}");
    }

    // ---- what one gets for a hard life ---------------------------------------------------------------

    /// <summary>Somebody on the road to Dawnwick, with a bag or without a care.</summary>
    private Func<Intent> OnTheRoad(bool sprint)
    {
        var road = Land.Roads[0]; var step = 0; while (step < road.Length - 1 && road[step].Y < 100) step++; Stand(_world.On(road[step].X, road[step].Y), 0); step++;
        return () => { var here = new Vector2(_player.Position.X, _player.Position.Z); while (step < road.Length - 1 && here.DistanceTo(road[step]) < 2) step++; var way = (road[step] - here).Normalized(); return new Intent { Move = new Vector3(way.X, 0, way.Y), Sprint = sprint }; };
    }

    /// <summary>The bag, which says that it is too heavy, and what running is like with it.</summary>
    private async Task HeavyBag(float seconds)
    {
        Live("human", false); Light(10); NobodyAbout(); var life = _fight.Life; life.Belongings!.Goods.Clear(); Goods(("iron", 60), ("oak", 45), ("leather", 20), ("linen", 12)); var walk = OnTheRoad(sprint: true); await Prepare(0.4f); _camera.Distance = 4.2f; _camera.Pitch = -0.1f; _camera.Yaw = 0.5f; _camera.Snap(_player.Position, _world); OpenBag(); Fit(); await Prepare(0.2f); var t = 0f; var open = seconds * 0.42f; var cues = new Cues((open, CloseBag));
        GD.Print($"{Outfit.Load(life):0} of {Outfit.Limit(life):0}"); await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); if (_bag is null) Follow(_player.Yaw, 0.5f); }, () => _bag is null ? walk() : new Intent(), show: true, heal: false); GD.Print($"at {_player.Speed:0.0} m/s");
    }

    /// <summary>At a run along the road.</summary>
    private async Task RunsFar(float seconds)
    {
        Live("human", false); Light(9.5); NobodyAbout(); Teach(_fight.Life, "sprint"); var run = OnTheRoad(sprint: true); _camera.Distance = 4.4f; _camera.Pitch = -0.08f; _camera.Yaw = 0.75f; await Prepare(1.2f, run);
        await Film(seconds, k => { _camera.Yaw = Mathf.Lerp(0.75f, -0.35f, Mathf.SmoothStep(0, 1, k)); _camera.Fov = Lens(WideFov); }, run, show: true); GD.Print($"at {_player.Speed:0.0} m/s");
    }

    /// <summary>The page with the three skills that nobody presses.</summary>
    private async Task HabitsPage(float seconds)
    {
        Live("human", false); _fight.Life.Skills.Clear(); Teach(_fight.Life, "shock_resistance", "heavy_lifting", "sprint"); Light(10); await Prepare(0.3f); OpenSkills(); await Prepare(0.2f); Fit(); var t = 0f; var cues = new Cues((0.2f, () => _skills!.Open["shock_resistance"].GrabFocus()), (seconds * 0.36f, () => _skills!.Open["heavy_lifting"].GrabFocus()), (seconds * 0.68f, () => _skills!.Open["sprint"].GrabFocus()));
        await Film(seconds, _ => { t += Step(); cues.Step(t); Fit(); }, show: true, heal: false);
    }

    /// <summary>The hero in the open, under a sky one should not be out in.</summary>
    private async Task DarkSky(float seconds)
    {
        Live("human", false); Light(18.4, Weather.Storm); NobodyAbout(); var walk = OnTheRoad(sprint: false); await Prepare(0.4f); _camera.Distance = 4.6f; _camera.Yaw = 0.3f; _camera.Snap(_player.Position, _world);
        await Film(seconds, k => { Follow(_player.Yaw, Mathf.Lerp(0.3f, 0.9f, k)); _camera.Pitch = Mathf.Lerp(-0.12f, 0.1f, Mathf.SmoothStep(0, 1, k)); }, () => { var i = walk(); return i with { Move = i.Move * 0.45f }; }, show: true, heal: false);
    }
}
