using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--bosses" or "--bosses=ID,ID": every Calamity of a life's world stands in its lair and fights there through all three parts, over a save, home again when nobody is left, and beaten. "--boss-shots=FOLDER" takes pictures. Which ones a world has is up to its seed, so "--world=N" shows others.</summary>
public partial class Main
{
    private string? _tryBosses, _bossShots;
    private async void TryBosses() { try { await PlayBosses(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayBosses()
    {
        const float beat = 1 / 60f; var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        async Task To(Vector3 at) { Stand(_world.On(at.X, at.Z), 0); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(_world.On(at.X, at.Z), 0); await Run(0.7f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); }
        async Task Shoot(string name) { if (_bossShots is null) return; System.IO.Directory.CreateDirectory(_bossShots); RenderingServer.RenderLoopEnabled = true; GetViewport().Disable3D = false; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_bossShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content)); void Heal() { _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        float Apart(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
        if (_bossShots is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }
        _chance = new SavedLuck(7); if (Asked("--world") is { } other) { var number = ulong.Parse(other, System.Globalization.CultureInfo.InvariantCulture); _landAhead = Task.Run(() => new Land(new WideLand(_content, number))); }
        BeginLife(Holding(null)); await Frame(); await Run(0.6f); _world.Age = WorldClock.AgeAt(_world.Days, 11); var land = _world.Wide!; var all = land.Life.Groups.Where(g => _content.Bosses.ById.ContainsKey(g.Creature)).ToList();
        GD.Print($"     World {_fight.Life.World!.Seed} has {all.Count}: {string.Join(", ", all.Select(g => $"{g.Creature} {g.Level}"))}"); if (_tryBosses is { Length: > 0 } some) all.RemoveAll(g => !some.Split(',').Contains(g.Creature)); var slowest = (What: "", Took: 0.0);

        foreach (var g in all)
        {
            var id = g.Creature; var here = land.Here(g.X, g.Z); var middle = _world.On(here.X, here.Y); var def = _content.Bosses.ById[id]; var rim = (float)def.Lair;
            Lair? Mine() => _lairs.Find(l => l.Boss.Mind.Herd == g.Number); var out_ = new Vector2[] { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) }.MinBy(o => { var p = here + o * (rim + 14); var h = _world.Height(p.X, p.Y); return Math.Abs(h - middle.Y) + (_world.Water(new Vector3(p.X, h, p.Y)) > h + 1 ? 50 : 0) + (land.Roof(p.X, p.Y) is { } roof && roof - h < 5 ? 500 : 0); });
            _fight.Life.LifeLevel = g.Level; Heal(); await To(middle + new Vector3(out_.X, 0, out_.Y) * (rim + 14)); if (Mine() is not { } lair) { Check($"{id} has a lair", false); continue; }
            var boss = lair.Boss; var fight = lair.Fight; var lift = Enumerable.Range(0, 12).Select(i => middle + new Vector3(1, 0, 0).Rotated(Vector3.Up, i * Mathf.Tau / 12) * rim).Select(p => _world.Height(p.X, p.Z) - middle.Y).ToList();
            Check($"{id}, level {boss.Foe.Level}, waits {Apart(boss.Position, middle):0.0} m from the middle; {fight.Things.Count} things stand there; the ground at the rim lies {lift.Min():0.0} to {lift.Max():0.0} m against the middle", boss.Foe.Level == g.Level && boss.Visible && !fight.Fighting && (id is "drowned_leviathan" or "old_dragon" || lift.Max() - lift.Min() < 6)); await Shoot($"{id}-waits");

            // Whoever lives near the lair and got drawn into the fight would push the player back into it.
            void NoStrangers() { foreach (var c in _creatures.Where(c => c.Angry && c.Mind.Herd != g.Number && c.Foe.CalledBy is null).ToList()) { GD.Print($"     {c.Foe.Def.Id} from nearby is sent away"); _fight.Vanishes(c.Foe); _creatures.Remove(c); c.QueueFree(); } }

            // The player: walks out of what it sees, does what opens the boss, and strikes.
            var seen = new HashSet<string>(); var words = new HashSet<string>(); var just = ""; var during = ""; lair.Told += (what, _) => { seen.Add(what); just += what + " "; }; var wrong = new HashSet<string>(); var most = 0; double worst = 0; var tick = System.Diagnostics.Stopwatch.StartNew(); var hits = 0; var opened = 0; var counted = 0;
            Intent Plays()
            {
                Heal(); _fight.Life.Motes = LifeEngine.Derive(_fight.Life).MaxMotes; if (_hud.Told is { Length: > 0 } word) words.Add(word); most = Math.Max(most, fight.Helpers.Count); if (_player.Down) wrong.Add("the player fell");
                var me = _player.Position; var plain = me.Plain(); if (fight.Fighting && boss.Solid && Space.Length(Space.Flat(boss.Position.Plain() - fight.Middle)) > fight.Radius + 0.5f) wrong.Add($"it stood {Space.Length(Space.Flat(boss.Position.Plain() - fight.Middle)):0.0} m from the middle"); if (float.IsNaN(me.X) || float.IsNaN(boss.Position.X)) wrong.Add("nowhere");
                Vector3 Way(System.Numerics.Vector3 to) { var way = (to.Seen() - me) with { Y = 0 }; return way.Length() < 0.25f ? Vector3.Zero : way.Normalized(); }
                if (Space.Length(Space.Flat(plain - fight.Middle)) > fight.Radius - 1) return new Intent { Move = Way(fight.Middle) };
                if ((fight.Part < 3 || opened == 0) && Opens() is { } now) return now;   // rather than walk out of a warning: that comes in the last part
                var cuts = fight.Advice(lair.PlayerSeen) is { Item2: not null };
                foreach (var k in fight.Marks) if (k is { Shown: true, False: false } && k.Reaches(plain)) return new Intent { Move = Way(k.WayOut(plain)) };
                if (fight.Grounds.Find(b => b.Power > 0 && !(cuts && b.What == "blight") && b.Reaches(plain)) is { } hot) return new Intent { Move = Way(plain + (plain - hot.At is var off && Space.Length(Space.Flat(off)) > 0.1f ? off : new(1, 0, 0))) };
                if (Opens() is { } later) return later;
                if (id == "storm_king" && fight.MayOpen && fight.Things.Where(t => t is { Kind: "stone", Gone: false }).MinBy(t => Space.Length(Space.Flat(t.At - plain))) is { } stone && Space.Length(Space.Flat(stone.At - plain)) > 2.5f) return new Intent { Move = Way(stone.At) };
                return boss.Visible ? Near(boss.Position.Plain(), boss.Bulk) : new Intent();
                Intent? Opens() { if (fight.Advice(lair.PlayerSeen) is not { } tip) return null; if (tip.Strike is { } thing) return Near(thing.At, thing.Radius); return Space.Length(Space.Flat(tip.To - plain)) > 0.4f ? new Intent { Move = Way(tip.To) } : Space.Length(Space.Flat(boss.Position.Plain() - plain)) - boss.Bulk < 1.8f ? Near(boss.Position.Plain(), boss.Bulk) : new Intent(); }
                Intent Near(System.Numerics.Vector3 at, float bulk) => Space.Length(Space.Flat(at - plain)) - bulk < 1.8f ? new Intent { Attack = hits++ % 20 == 0, Move = Vector3.Zero } : new Intent { Move = Way(at) };
            }
            // The test player strikes far harder than its level, and what stands in the lair hardly holds: whatever opens a boss is worth a few blows.
            async Task Part(int part, float seconds) { for (var t = 0f; t < seconds; t += beat) { if (fight.OpenFor <= 0) boss.Foe.TakesMore = 25; foreach (var one in fight.Things) if (one.Foe is { } f) f.Hp = Math.Min(f.Hp, 2); var want = Plays(); just = ""; var marks = fight.Marks.Count; tick.Restart(); Tick(beat, want); if (tick.Elapsed.TotalMilliseconds is var took && took > worst) (worst, during) = (took, $"{just}{marks} to {fight.Marks.Count} marks, {string.Join(" ", fight.Marks.Select(k => k.Move.Id).Distinct())}"); if (fight.Part != part && part > fight.Part) boss.Foe.Hp = Math.Min(boss.Foe.Hp, (part == 2 ? 0.62 : 0.30) * boss.Foe.MaxHp); else boss.Foe.Hp = Math.Max(boss.Foe.Hp, (part == 1 ? 0.9 : part == 2 ? 0.5 : 0.2) * boss.Foe.MaxHp); lair.Counted(); if (++beats % 4 == 0) await Frame(); if (_bossShots is not null && fight.Marks.Exists(k => k.Shown && k.Move.Big && k.LandsIn < k.Warns * 0.4f) && _shotOf.Add($"{id}-{fight.Marks.Find(k => k.Shown && k.Move.Big && k.LandsIn < k.Warns * 0.4f)!.Move.Id}")) await Shoot(_shotOf.Last()); } boss.Foe.TakesMore = 0; opened += fight.Openings - counted; counted = fight.Openings; }

            if (def.Things.Exists(t => t.Kind == "wreck")) { var wreck = fight.Things.First(t => t.Kind == "wreck").At; Stand(_world.On(wreck.X, wreck.Z), 0); }   // past the rocks
            await Run(8, () => { Heal(); return new Intent { Move = ((middle - _player.Position) with { Y = 0 }).Normalized() }; }, () => fight.Fighting || _player.Position.DistanceTo(middle) < 9); if (!fight.Fighting) { var hostile = boss.Hostile; var first = await Run(5, () => { Heal(); return new Intent(); }, () => fight.Fighting); if (!first) { boss.Provoke(); await Run(0.2f); } Check($"{id} {(first ? "begins the fight" : "begins once it is provoked")}", fight.Fighting && first == hostile); }
            await Part(1, 30); var before = seen.Count; await Part(2, 14); Check($"{id}: the second part began, {_hud.Told}", fight.Part == 2); await Part(2, 40); for (var more = 0; more < 4 && opened == 0; more++) await Part(2, 20); await Shoot($"{id}-part2");

            // Saved in the middle, and picked up again.
            var hp = boss.Foe.Hp; var saved = Copy(); await Back(saved); if (Mine() is not { } again) { Check($"{id} is still there after a save", false); continue; }
            (lair, boss, fight) = (again, again.Boss, again.Fight); counted = 0; lair.Told += (what, _) => { seen.Add(what); just += what + " "; }; Check($"{id} after a save: part {fight.Part}, {boss.Foe.Hp / boss.Foe.MaxHp:P0} health was {hp / boss.Foe.MaxHp:P0}, {_fight.Foes.Count} in the fight, {_creatures.Count(c => c.Foe.CalledBy is not null)} helpers and things", !_moved && fight.Fighting && fight.Part == 2 && Math.Abs(boss.Foe.Hp - hp) < 1 && _fight.InFight && _fight.Foes.All(f => _creatures.Exists(c => c.Foe == f)));
            await Part(3, 14); Check($"{id}: the third part began", fight.Part == 3); await Part(3, 50); for (var more = 0; more < 4 && opened == 0; more++) await Part(3, 20); await Shoot($"{id}-part3");
            var never = def.Moves.Where(m => !seen.Contains(m.Id) && m.Place != "behind").Select(m => m.Id).ToList(); Check($"{id} did {string.Join(", ", seen.Order())}; opened {opened} times; {most} helpers at most; {worst:0.0} ms in the longest step ({during}){(never.Count > 0 ? $"; never {string.Join(", ", never)}" : "")}", never.Count <= 1 && opened > 0 && wrong.Count == 0); if (wrong.Count > 0) GD.Print($"     {id}: {string.Join(", ", wrong.Take(4))}"); if (worst > slowest.Took) slowest = (id, worst);

            // Nobody is left: it goes home, and is whole again.
            boss.Foe.Hp = 0.25 * boss.Foe.MaxHp; Stand(_world.On(here.X + out_.X * (rim + 12), here.Y + out_.Y * (rim + 12)), 0); await Run(56, () => { Heal(); NoStrangers(); return new Intent(); }, () => !fight.Fighting); Check($"{id} is home and whole when nobody is left: {Apart(boss.Position, middle):0.0} m from its place, {boss.Foe.Hp / boss.Foe.MaxHp:P0}, {_creatures.Count(c => c.Foe.CalledBy is not null)} helpers", !fight.Fighting && boss.Foe.Hp == boss.Foe.MaxHp && Apart(boss.Position, middle) < 3 && !_creatures.Exists(c => c.Foe.CalledBy is not null));

            // Beaten, with whatever it called.
            Stand(_world.On(here.X + out_.X * 6, here.Y + out_.Y * 6), 0); boss.Provoke(); await Run(12, Plays); var coin = _fight.Life.Belongings?.Coin ?? 0; var xp = _fight.Life.FormXp + _fight.Life.LifeLevel * 1e6; await Run(30, () => { boss.Foe.Hp = Math.Min(boss.Foe.Hp, 1); foreach (var one in fight.Things) if (one.Foe is { } f) f.Hp = Math.Min(f.Hp, 2); return Plays(); }, () => !boss.Foe.Alive); if (boss.Foe.Alive) Check($"{id} can be struck down: {boss.Foe.Hp}", false);
            await Run(7, () => { Heal(); NoStrangers(); return new Intent(); }, () => Mine() is null); await Run(1); Check($"{id} is beaten: nobody it called is left, the fight is over, and the lair is empty", Mine() is null && !_creatures.Exists(c => c.Foe.CalledBy is not null) && _herds!.Left(g.Number) == 0 && !_fight.InFight); Check($"{id} pays {(_fight.Life.Belongings?.Coin ?? 0) - coin} coin", _fight.Life.Belongings!.Coin > coin);
            var away = WorldLife.ReturnsAfterMinutes(_content, id); _world.Age += (away - 1) * 60; await To(middle + new Vector3(260, 0, 0)); await To(middle + new Vector3(out_.X, 0, out_.Y) * (rim + 60)); var early = Mine() is not null; await To(middle + new Vector3(260, 0, 0)); _world.Age += 120; await To(middle + new Vector3(out_.X, 0, out_.Y) * (rim + 60)); Check($"{id} comes back after {away / _world.Days.DayMinutes:0} days, not before{(Mine()?.Boss.Foe.Spent == true ? ", and leaves nothing this time" : "")}", !early && Mine() is { Fight.Fighting: false } now && now.Boss.Foe.Spent == (id == "old_dragon")); foreach (var c in _creatures) c.Forget(); await Run(0.2f);
        }
        GD.Print($"The longest step of a fight took {slowest.Took:0.0} ms, with {slowest.What}."); GD.Print(bad == 0 ? "The bosses fight." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
    private readonly HashSet<string> _shotOf = [];
}
