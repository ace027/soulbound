using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--wild": the wild groups of a life's world. They stand where the seed says, only near the player, and beaten ones stay away for their time, also over a save.</summary>
public partial class Main
{
    private bool _tryWild;
    private async void TryWild() { try { await PlayWild(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayWild()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        // Beneath the map there are walls, so it stands on another side of the group if one is in the way.
        async Task To(WorldGroup g, float off) { var land = _world.Wide!; var here = land.Here(g.X, g.Z) + new Vector2[] { new(off, 0), new(-off, 0), new(0, off), new(0, -off), new(off / 2, 0), new(-off / 2, 0) }.First(o => land.Here(g.X, g.Z) + o is var p && !(land.Roof(p.X, p.Y) - land.Ground(p) < 5)); Stand(_world.On(here.X, here.Y), 1); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) await Frame(); Stand(_world.On(here.X, here.Y), 1); await Run(0.6f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content)); void Whole() { _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var groups = _world.Wide!.Life.Groups; GD.Print($"     {groups.Count} groups live in this world, {groups.Sum(g => g.Count)} creatures; {_herds!.Awake.Count} are awake around the wayshrine");

        // One group of every kind, wherever it lives.
        foreach (var g in groups.GroupBy(g => g.Creature).OrderBy(g => g.Key, StringComparer.Ordinal).Select(k => k.First()))
        {
            await To(g, 45); var all = OfHerd(g.Number).ToList(); var low = all.Select(c => Math.Abs(c.Position.Y - _world.Height(c.Position.X, c.Position.Z))).DefaultIfEmpty(0).Max(); var off = all.Select(c => new Vector2(c.Position.X, c.Position.Z).DistanceTo(_world.Wide.Here(g.X, g.Z))).DefaultIfEmpty(0).Max();
            Check($"{g.Count} {g.Creature}, level {g.Level}, {g.Area}: {all.Count} there, {off:0.0} m from their place, {low:0.00} m off the ground{string.Concat(all.Where(c => !c.Visible || c.Foe.Level != g.Level).Select(c => $", one {(c.Visible ? "seen" : "unseen")} at level {c.Foe.Level}, {c.Position.DistanceTo(_player.Position):0} m off, {c.Mind.Mood}"))}", all.Count == g.Count && all.All(c => c.Foe.Level == g.Level && c.Visible) && (low < 0.6f || all[0].Kind.Swims) && off < 16);
        }
        var slow = _wakes.OrderByDescending(w => w.Took).ToList(); Check($"waking a group held up the game for {slow[slow.Count / 2].Took:0.0} ms in the middle and {slow[0].Took:0.0} ms at most: {string.Join(", ", slow.Take(8).Select(w => $"{w.Many} {w.Who} {w.Took:0.0}"))}", slow[0].Took < 25); GD.Print("     the first groups: " + string.Join(", ", _wakes.Take(12).Select(w => $"{w.Many} {w.Who} {w.Took:0.0}")));

        var pack = groups.First(g => g.Count == 3 && _content.Creatures[g.Creature] is { Tier: "lesser", Provoked: false }); await To(pack, 30); var three = OfHerd(pack.Number).ToList(); Check($"three of {pack.Creature} stand there", three.Count == 3);
        three[0].Foe.Hp = 0; three[0].Hurt(_player.Position, 1); await Run(0.5f); var saved = Copy(); await Back(saved); three = OfHerd(pack.Number).ToList(); Check($"saved while one lies there: {three.Count(c => c.Solid)} stand, {three.Count(c => !c.Solid)} lies", three.Count == 3 && three.Count(c => c.Solid) == 2);
        Whole(); await Run(6, null, () => OfHerd(pack.Number).Count() == 2); Check($"then it is gone, {_herds!.Left(pack.Number)} are left", OfHerd(pack.Number).Count() == 2 && _herds.Left(pack.Number) == 2);
        saved = Copy(); await Back(saved); Check("which a save keeps", OfHerd(pack.Number).Count() == 2 && _herds!.Left(pack.Number) == 2 && !_moved);
        foreach (var c in OfHerd(pack.Number).ToList()) { c.Foe.Hp = 0; c.Hurt(_player.Position, 1); } await Run(8, null, () => !OfHerd(pack.Number).Any()); Check("all are beaten, and nobody gets up again", !OfHerd(pack.Number).Any()); await Run(10); Check("not after a while either", !OfHerd(pack.Number).Any());
        await To(pack, 260); Check("far off it sleeps", !_herds!.Awake.Contains(pack.Number)); await To(pack, 30); Check("coming back too soon finds nobody", _herds.Awake.Contains(pack.Number) && !OfHerd(pack.Number).Any());
        _world.Age += WorldLife.ReturnsAfterMinutes(_content, pack.Creature) * 60 + 1; await Run(1.2f); Check("nobody appears in sight", !OfHerd(pack.Number).Any()); await To(pack, 80); Check($"but from 80 m they are back, {OfHerd(pack.Number).Count()} of them", OfHerd(pack.Number).Count() == 3);
        var first = OfHerd(pack.Number).First(); Stand(first.Position + new Vector3(4, 0, 0), 0); Whole(); var hit = _fight.Life.Hp; first.Provoke(); await Run(12, () => { Whole(); return new Intent(); }, () => _blows.Values.Sum() > 0); Check("and they fight", _blows.Values.Sum() > 0);
        foreach (var c in _creatures) c.Forget(); var guest = _folk.All.First(p => !p.Away && p.Def.Id != "thessaly"); TurnInto(guest, Attacks.Foe(_content, guest.Def)); saved = Copy(); await Back(saved); Check("somebody of the town in a fight and the wild groups come back together", !_moved && Turned.Any() && _creatures.Exists(c => c.Mind.Herd >= 0));
        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "The world is alive." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
