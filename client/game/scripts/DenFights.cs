using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// "--den-fights" or "--den-fights=3-8": the test player, a Human of level 9 with fine gear, clears a Shard dungeon of another world on each try, and prints one DEN line for each: how far it came, how long it took and the health it lost, where 1 is a full bar.
/// "--weapon=bow" gives it a bow, "--spells" five bolts besides the sword. "--plain-dens" builds the same dungeons without gauntlets, rooms of the core's aspect and creatures of it, to compare. It walks straight through the gauntlets, so that says the most they can cost.
/// </summary>
public partial class Main
{
    private string? _denFights;
    private async void TryDenFights() { try { await PlayDenFights(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    /// <summary>Dungeons as they were before their rooms had anything to do with the core.</summary>
    private void PlainDens() { var d = _content.Areas.Rules.Dungeon; d.Gauntlet.Lines = 0; d.Theme.Rooms = d.Theme.Groups = 0; }

    private async Task PlayDenFights()
    {
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Intent want = default) { for (var t = 0f; t < seconds; t += Beat) Tick(Beat, want); await Frame(); }
        if (OS.GetCmdlineUserArgs().Contains("--plain-dens")) PlainDens(); var bolts = OS.GetCmdlineUserArgs().Contains("--spells"); var said = _denFights!.Split('-'); var from = said[0] == "" ? 1 : int.Parse(said[0]); var to = said[0] == "" ? 20 : int.Parse(said[^1]);
        for (var n = from; n <= to; n++)
        {
            _chance = new SavedLuck((ulong)n); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var life = _fight.Life; Prepare(life, 9, "fine"); if (Given() is { } held) { held.Quality = "fine"; life.Belongings!.Main = held; } if (bolts) Teach(life, ["ember_bolt", "tide_bolt", "radiant_bolt", "stone_bolt", "gale_bolt"]);
            var door = _doors.All.Where(d => d.Place.Kind == PlaceKind.Dungeon && _doors.Plan(d.Place) is { Core: "shard" } p && p.Levels.Most <= 11).OrderBy(d => d.Place.Id, StringComparer.Ordinal).ElementAtOrDefault(n % 3) ?? _doors.All.Where(d => d.Place.Kind == PlaceKind.Dungeon).MinBy(d => _doors.Plan(d.Place).Levels.Most)!;
            var at = door.Front + new Vector3(0, 0, 0.8f).Rotated(Vector3.Up, door.Yaw); Stand(at, door.Yaw + Mathf.Pi); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(at, door.Yaw + Mathf.Pi); await Run(0.4f); foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); await Run(Beat, new Intent { Use = true }); await Run(0.6f); for (var i = 0; i < 4; i++) await Frame(); await Run(0.8f);
            var den = _den ?? throw new InvalidOperationException($"no way into {door.Place.Id}"); var plan = den.Plan; life.Hp = LifeEngine.Derive(life).MaxHp; var way = new List<int>(); for (var r = plan.CoreRoom!.Number; r > 0; r = plan.Rooms[r].Before) way.Insert(0, r);
            var bot = new Bot((ulong)n) { Deep = den }; var begun = _fight.Time; var lost = 0.0; var least = 1.0; var hp = life.Hp; var step = 0; var beats = 0; var lines = 0.0; var ground = 0.0; Action<double> burnt = d => { if (den.Plan.GauntletIn(den.Room(_player.Position)) is not null) lines += d; else ground += d; }; _fight.LandHurt += burnt; var most = LifeEngine.Derive(life).MaxHp; var still = 0f; var last = _player.Position; var aside = 0f; var vain = 0f; var left = 0.0; var turns = 0;
            while (step < way.Count && !_fight.Fallen && _fight.Time - begun < 900)
            {
                var goal = den.Middle(way[step]) + (step == way.Count - 1 ? new Vector3(0, 0, -3) : Vector3.Zero); bool Left(int room) => den.All.Any(c => c.Room == room && c.Foe.Alive && !c.Foe.GaveUp && !c.Hidden); Intent want;
                if (_creatures.Any(c => c.Solid && c.Angry && c.Position.DistanceTo(_player.Position) < 25)) want = bot.Think(_player, _creatures, _fight);
                else if (den.All.Any(c => c.Foe.Alive && !c.Hidden && !c.Foe.GaveUp && c.Room == den.Room(_player.Position) && c.Position.DistanceTo(_player.Position) < 14) || life.Hp < 0.8 * most && !_fight.InFight && !den.Lines.Any(l => l.Room == den.Room(_player.Position))) want = life.Hp < 0.8 * most && !_fight.InFight && den.InSpot(_player.Position) ? bot.Go(_player, goal) : bot.Think(_player, _creatures, _fight);
                else { want = bot.Go(_player, goal); if (((_player.Position - goal) with { Y = 0 }).Length() < 1.5f && !Left(way[step])) step++; }
                if (want.Move == Vector3.Zero || _player.Position.DistanceTo(last) > 0.4f) { last = _player.Position; still = 0; } else if ((still += Beat) > 1 && aside <= 0) { aside = 0.7f; still = 0; turns++; } if ((aside -= Beat) > 0) want.Move = want.Move.Rotated(Vector3.Up, turns % 2 == 0 ? -1.9f : 1.9f);
                if (den.Room(_player.Position) is var room && plan.GauntletIn(room) is { } g && ((_player.Position - den.Middle(room)) is var o) && g.LineAt(g.Room.X + o.X, g.Room.Z + o.Z, 0.4) is >= 0 and var line && g.At(_content.Areas.Rules.Dungeon.Gauntlet, line, den.Time).Phase != BurstPhase.Rests && _fight.InFight) want = new Intent { Move = new Vector3((float)g.VX, 0, (float)g.VZ) };   // nobody stays on a line that burns to fight
                // Arrows and bolts may all go into the core's stand. After a while without a hit it goes closer.
                var foes = den.All.Sum(c => c.Foe.Hp); if (foes != left || !want.Attack && want.Skill == 0) { left = foes; vain = 0; } else if ((vain += Beat) > 5) { if (vain > 6.5f) vain = 0; var near = den.All.Where(c => c.Foe.Alive && !c.Hidden).MinBy(c => c.Position.DistanceTo(_player.Position)); if (near is not null) want = bot.Go(_player, near.Position); }
                Tick(Beat, want); if (life.Hp < hp) lost += (hp - life.Hp) / most; hp = life.Hp; least = Math.Min(least, hp / most); if (++beats % 8 == 0) await Frame();
            }
            _fight.LandHurt -= burnt; var done = step == way.Count; GD.Print($"DEN {n} {door.Place.Id} {plan.Aspect} levels {plan.Levels.Least}-{plan.Levels.Most}, {plan.Groups.Sum(g => g.Spots.Count)} creatures, {plan.Gauntlets.Count} gauntlets, {plan.Themes.Count} themed: {(done ? "cleared" : _fight.Fallen ? "fell" : "ran out")} | rooms {step} of {way.Count} | {_fight.Time - begun:0} s | lost {lost:0.00} | least {Math.Max(0, least):0.00} | lines {lines / most:0.00} | ground {ground / most:0.00}{(_fight.Fallen ? $" | to {_fight.KilledBy} in room {den.Room(_player.Position)}" : done ? "" : $" | at {_player.Position - den.GlobalPosition}, left {string.Join("; ", den.All.Where(c => c.Room == den.Room(_player.Position) && c.Foe.Alive).Select(c => $"{c.Kind.Id} {c.Position - den.GlobalPosition} {c.Mind.Mood} hostile {c.Hostile} seen {_player.Sees(c)} gave up {c.Foe.GaveUp}"))}, angry {string.Join("; ", _creatures.Where(c => c.Angry).Select(c => $"{c.Kind.Id} in room {c.Room} {c.Position - den.GlobalPosition} solid {c.Solid}"))}, health {life.Hp / most:0.00}, in a fight {_fight.InFight}")}");
        }
        Closing.Quit(GetTree(), 0);
    }
}
