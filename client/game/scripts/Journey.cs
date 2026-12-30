using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--journey=180": runs along the roads of the world for so many seconds, with everything that lives there, and says how long the frames took. Run it with nothing else going on, and without "--fixed-fps".</summary>
public partial class Main
{
    private double _journey;

    private async void TryJourney()
    {
        var land = Wide; var earth = land.Earth; var frames = new List<double>(); var work = new List<double>(); var slow = new List<string>(); var jumps = 0; double time = 0, run = 0; var clock = new Stopwatch(); var watch = new Stopwatch();
        var place = earth.Places.First(p => p.Id == People.TownHome); var gone = new HashSet<WorldWay>(); await Frame();
        while (time < _journey)
        {
            // The longest road from here that wasn't taken yet, or the longest one anywhere.
            var way = earth.Ways.Where(w => w.Road && !gone.Contains(w)).OrderByDescending(w => w.From == place.Id || w.To == place.Id).ThenByDescending(w => w.Line.Count).First(); gone.Add(way); if (way.From != place.Id && way.To != place.Id) place = earth.Places.First(p => p.Id == way.From);
            var line = LineOf(way, place); Stand(_world.On(line[0].X, line[0].Y), 0); jumps++; for (var i = 0; i < 90; i++) { Tick(1 / 60f, new Intent()); await Frame(); }
            float still = 0; var last = line[0]; clock.Restart();
            for (var i = 1; i < line.Length && time < _journey && still < 5;)
            {
                await Frame(); var dt = clock.Elapsed.TotalSeconds; clock.Restart(); time += dt; var here = new Vector2(_player.Position.X, _player.Position.Z); if (here.DistanceTo(line[i]) < 2) { i++; continue; }
                var to = (line[i] - here).Normalized(); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; run += here.DistanceTo(last); still = here.DistanceTo(last) < 0.5f * dt ? still + (float)dt : 0; last = here;
                watch.Restart(); Tick((float)Math.Min(dt, 0.05), new Intent { Move = new Vector3(to.X, 0, to.Y), Sprint = true }, dt); work.Add(watch.Elapsed.TotalMilliseconds); frames.Add(dt * 1000); if (dt > 0.025) slow.Add($"{dt * 1000:0} ms at {time:0.0} s, {work[^1]:0} of it the game's own");
            }
            place = earth.Places.First(p => p.Id == (way.From == place.Id ? way.To : way.From));
        }
        double At(List<double> of, double share) => of[(int)Math.Min(of.Count - 1, of.Count * share)]; frames.Sort(); work.Sort();
        GD.Print($"Journey: {run:0} m on {gone.Count} roads in {time:0} s, {_creatures.Count} creatures near at the end, {GC.GetTotalMemory(false) >> 20} MB held by the game's own objects, {OS.GetStaticMemoryUsage() >> 20} MB by the engine");
        GD.Print($"Frames: median {At(frames, 0.5):0.0} ms, slowest 1% {At(frames, 0.99):0.0} ms, worst {At(frames, 1):0.0} ms. The game's own part: median {At(work, 0.5):0.0} ms, slowest 1% {At(work, 0.99):0.0} ms, worst {At(work, 1):0.0} ms"); GD.Print($"Over 25 ms: {(slow.Count == 0 ? "none" : string.Join("; ", slow.Take(30)))}");
        Closing.Quit(GetTree(), 0);

        async System.Threading.Tasks.Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
}
