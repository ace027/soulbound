using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--dungeons": one goes through the doors of a world's dungeons and caves, walks through every room, fights, opens the chest, breaks the core and comes out again. "--dungeon-shots=FOLDER" takes pictures of them.</summary>
public partial class Main
{
    private bool _tryDens;
    private string? _denShots;
    private async void TryDens() { try { await PlayDens(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayDens()
    {
        if (_denShots is not null) RenderingServer.RenderLoopEnabled = false;   // nothing is drawn between two pictures, so start it with --fixed-fps 60
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task<bool> Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return true; if (++beats % 4 == 0) await Frame(); } return until is null; }
        void Quiet() { foreach (var c in _creatures) c.Forget(); _fight.Advance(10); _fight.Advance(40); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; }
        async Task Out(Doors.Door door) { var at = door.Front + new Vector3(0, 0, 0.8f).Rotated(Vector3.Up, door.Yaw); Stand(at, door.Yaw + Mathf.Pi); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position) || _denShots is not null && i < 900 && !_world.Far.Shown(_player.Position); i++) await Frame(); Stand(at, door.Yaw + Mathf.Pi); await Run(0.4f); }
        async Task Through() { await Run(Beat, () => new Intent { Use = true }); await Run(0.6f); for (var i = 0; i < 4; i++) await Frame(); await Run(0.8f); }
        async Task Back(SavedGame game) { PickUpFrom(game); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); for (var i = 0; i < 4; i++) await Frame(); }
        SavedGame Copy() => SavedGame.Read(_content, Now().Write(_content));
        async Task Shoot(string name) { if (_denShots is null) return; RenderingServer.RenderLoopEnabled = true; System.IO.Directory.CreateDirectory(_denShots); _camera.Snap(_player.Position, _world); for (var i = 0; i < 5; i++) { _camera.Follow(1, _world, _player.Position, null, 0); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_denShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }
        async Task<bool> Walk(Vector3 to, float close = 1f)
        {
            var goal = to; float Gap() => ((_player.Position - goal) with { Y = 0 }).Length(); var stuck = 0f; var last = _player.Position; var since = 0f;
            return await Run(60, () => { if ((since += Beat) > 0.5f) { stuck = _player.Position.DistanceTo(last) < 0.5f ? stuck + since : 0; last = _player.Position; since = 0; } return new Intent { Move = ((_den!.Way(_player.Position, goal) - _player.Position) with { Y = 0 }).Normalized() }; }, () => Gap() < close || stuck > 3) && Gap() < close;
        }
        void Kill(IEnumerable<Creature> who) { foreach (var c in who.ToList()) { c.Follow(); } }

        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.6f); var land = _world.Wide!; var life = _fight.Life; var dungeons = _doors.All.Where(d => d.Place.Kind == PlaceKind.Dungeon).ToList(); var caves = _doors.All.Where(d => d.Place.Kind == PlaceKind.Caves).ToList();
        Check($"{dungeons.Count} dungeons and {caves.Count} caves have a door", dungeons.Count == land.Earth.Places.Count(p => p.Kind == PlaceKind.Dungeon) && caves.Count >= 5); var slowest = 0.0;
        bool Wild(Doors.Door d) => _content.Lands[d.Place.Land].Dens.Contains(d.Place.Id); var most = _content.Lands.Rules.DungeonsAtStart; Check($"{most} in each land, all with a name of their own: {string.Join(", ", dungeons.Where(Wild).Select(d => $"{Areas.PlaceName(_content, d.Place.Id)} ({_doors.Plan(d.Place).Core})"))}", land.Earth.World.Lands.All(l => dungeons.Count(d => d.Place.Land == l.Id) == most) && dungeons.Select(d => Areas.PlaceName(_content, d.Place.Id)).Distinct().Count() == dungeons.Count);

        // The smallest of each kind, on foot through every room.
        var tried = dungeons.GroupBy(d => _doors.Plan(d.Place).Core).Select(g => g.First()).Concat(dungeons.Where(d => Wild(d) && _doors.Plan(d.Place).Core == "shard").Take(1)).Concat(caves.Take(2)).ToList();
        foreach (var door in tried)
        {
            var id = door.Place.Id; var plan = _doors.Plan(door.Place); await Out(door); Quiet(); await Run(0.1f); var word = _hud.Offered; Check($"{id}: \"{word}\"", (plan.Core is null || word?.Contains(Areas.PlaceName(_content, id)) == true) && word?.Contains("level") == true && word.Contains("too strong") == (plan.Core is not (null or "shard") || plan.Levels.Most >= life.LifeLevel + _content.Config.Assumed.LiveCreatures.TooStrongLevels)); await Shoot(id + "-door"); await Through();
            if (_den is not { } den) { Check($"{id}: went in", false); continue; } await Run(0.2f); Check($"{id}: inside, {_hud.PlaceName}, {_fight.Region.Id}, {_player.Position.Y - den.Landing.Y:0.00} above its floor", _player.Grounded && Math.Abs(_player.Position.Y - den.Landing.Y) < 0.3f && _fight.Region.Id == door.Place.Land && _creatures.Count(c => c.Deep) == plan.Groups.Sum(g => g.Spots.Count)); await Shoot(id + "-inside");
            if (plan.Aspect is { } aspect) Check($"{id}: {aspect} is {_fight.Region.Aether[aspect]:0.00} inside", _fight.Region.Aether[aspect] >= 1.5);
            // Everybody comes into the hall after the player, except those who keep their room.
            var slow = new List<string>(); foreach (var group in plan.Groups.DistinctBy(g => g.Creature))
            {
                var who = den.All.First(c => c.Room == group.Room && c.Kind.Id == group.Creature); if (who.Hidden) continue; Quiet(); var h = plan.Between(plan.Rooms[group.Room].Before, group.Room); var back = Math.Min(1, 6 / h.Length); var from = den.GlobalPosition + new Vector3((float)(h.BX + (h.AX - h.BX) * back), (float)-(h.DownB + (h.DownA - h.DownB) * back) + 0.1f, (float)(h.BZ + (h.AZ - h.BZ) * back)); Stand(from, 0); await Run(0.2f); var blows = 0; void Struck(Creature _, Blow b) => blows++; who.Attacked += Struck; var strayed = false;
                who.Provoke(); await Run(16, () => { life.Hp = LifeEngine.Derive(life).MaxHp; strayed |= who.Mind.At is var at && !den.Holds(who.Position); return new Intent(); }, () => blows > 0); if (who.Kind.KeepsRoom && blows == 0) { Stand(who.Position + new Vector3(0, 0, -2.4f), 0); who.Provoke(); await Run(8, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent(); }, () => blows > 0); }
                who.Attacked -= Struck; if (blows == 0 || strayed) slow.Add($"{group.Creature} from room {group.Room}, {who.Mind.Mood}, {who.Position.DistanceTo(_player.Position):0.0} m off{(strayed ? ", through a wall" : "")}"); who.Forget(); await Run(0.2f);
            }
            Check($"{id}: {plan.Groups.DistinctBy(g => g.Creature).Count()} kinds find the player: {string.Join("; ", slow)}", slow.Count == 0); Quiet(); Stand(den.Landing, 0); await Run(0.2f);
            foreach (var room in plan.Rooms.Skip(1))
            {
                foreach (var c in den.All) c.Forget(); var there = await Walk(den.Middle(room.Number) + (room.Kind == DenRoomKind.Core ? new Vector3(0, 0, -2.8f) : Vector3.Zero), room.Kind == DenRoomKind.Core ? 0.4f : 1.2f); life.Hp = LifeEngine.Derive(life).MaxHp; if (!there || !den.Holds(_player.Position) || Math.Abs(_player.Position.Y - den.Middle(room.Number).Y) > 0.4f) { Check($"{id}: into room {room.Number}, {room.Kind}, stopped at {_player.Position - den.Middle(room.Number)}", false); break; }
                if (_denShots is not null && room.Number < 8) await Shoot($"{id}-{room.Number}-{room.Kind}"); Kill(den.All.Where(c => c.Room == room.Number)); await Run(0.5f); Quiet(); await Run(0.2f);
                if (room.Kind == DenRoomKind.Core) Check($"{id}: at the core, \"{_hud.Offered}\", nobody guards it", _hud.Offered?.Contains("Shatter") == true && !den.Guarded);
            }
            if (_beasts.Count > 0) Check($"{id}: {_beasts.Count} companion, {_beasts[0].Position.DistanceTo(_player.Position):0.0} m behind", _beasts.Count == 1 && _beasts[0].Position.DistanceTo(_player.Position) < 12);
            Check($"{id}: through all {plan.Rooms.Count} rooms, {plan.Rooms.Max(r => r.Floor) + 1} floors, {_growing.All.Count(s => s.Key.Contains('/'))} things to gather", den.Room(_player.Position) == plan.Rooms.Count - 1 || plan.Rooms[den.Room(_player.Position)].Kind is DenRoomKind.Core or DenRoomKind.Treasury);
            if (den.Cave) { Check($"{id}: {life.Counters.GetValueOrDefault(Counters.CavesExplored)} caves explored, found {_fight.Found(new Findable(id, door.Place.Land))}", life.Counters.GetValueOrDefault(Counters.CavesExplored) >= plan.Rooms.Count && _fight.Found(new Findable(id, door.Place.Land)) && den.Dim(_player.Position)); }
            else
            {
                // The chest, a save in the middle, and the core.
                Stand(den.Chest!.Value + new Vector3(0, 0, -1.3f), 0); await Run(0.3f); Quiet(); var coin = life.Belongings!.Coin; await Run(0.1f); var open = _hud.Offered; await Run(Beat, () => new Intent { Use = true }); await Run(0.4f); var loot = _content.Config.Spec.Items.DungeonLoot[plan.Core!]; Check($"{id}: \"{open}\", {life.Belongings.Coin - coin} coin", life.Belongings.Coin - coin == loot.Coin && den.State.ChestOpen(_world.Age));
                await Run(0.2f); Check($"{id}: nothing more in it today: {_hud.Offered}", _hud.Offered?.Contains("chest") != true);
                var before = Now(); var (here, age) = (_player.Position, _world.Age); _away = 0; await Back(Copy()); _world.Age = age; var after = Now(); var other = string.Join(" ", before.Parts.Where(p => p.Key != "looks" && !after.Parts[p.Key].SequenceEqual(p.Value)).Select(p => $"{p.Key} from {p.Value.Zip(after.Parts[p.Key]).TakeWhile(b => b.First == b.Second).Count()} of {p.Value.Length}/{after.Parts[p.Key].Length}")); life = _fight.Life; den = _den!; Check($"{id}: the same after a save, moved {_moved}, {_player.Position.DistanceTo(here):0.00} m off, {(den is null ? "above" : den.All.Count(c => !c.Foe.Alive))} of {den?.All.Count()} missing, {other}", !_moved && den is not null && _player.Position.DistanceTo(here) < 0.1f && den.State.ChestOpen(_world.Age) && den.All.Count(c => !c.Foe.Alive) == den.All.Count() ); if (den is null) return;
                Stand(den.Middle(plan.CoreRoom!.Number) + new Vector3(0, 0, -3), 0); await Run(0.3f); var crystals = life.Belongings!.Goods.GetValueOrDefault(loot.CoreCrystal); await Run(Beat, () => new Intent { Use = true }); await Run(2.5f); Check($"{id}: the core breaks, {life.Belongings.Goods.GetValueOrDefault(loot.CoreCrystal) - crystals} {loot.CoreCrystal}, {_fight.Region.Aether[plan.Aspect!]:0.00} {plan.Aspect}", den.State.Dark && den.Power < 0.01f && life.Belongings.Goods.GetValueOrDefault(loot.CoreCrystal) - crystals == loot.CoreCrystals && Math.Abs(_fight.Region.Aether[plan.Aspect!] - Math.Max(land.Earth.World[door.Place.Land].Aether[plan.Aspect!], Math.Min(1.8, land.Earth.World[door.Place.Land].Aether[plan.Aspect!] * (1 + 0.05 * tried.TakeWhile(t => t != door).Append(door).Count(t => t.Place.Land == door.Place.Land && _doors.Plan(t.Place).Aspect == plan.Aspect))))) < 1e-9);
                if (den.Shrine is { } rest) { Stand(rest + new Vector3(2.6f, 0, 0), 0); await Run(0.2f); Check($"{id}: a shrine on the way, \"{_hud.Offered}\"", _hud.Offered?.Contains("leylines") == true && !_fight.Visited(id)); }
            }
            Stand(den.Landing, Mathf.Pi); await Run(0.2f); Check($"{id}: \"{_hud.Offered}\"", _hud.Offered?.Contains("Climb") == true); await Through(); Check($"{id}: outside again, {_player.Position.DistanceTo(door.Front):0.0} m from the door", _den is null && _world.Below is null && _player.Position.DistanceTo(door.Front) < 3 && !_creatures.Exists(c => c.Deep) && _player.Grounded);
        }

        // The same day they are still missing, the next day they are back. A dark one stays empty.
        var one = dungeons.First(d => !tried.Contains(d)); await Out(one); Quiet(); await Through(); var first = _den!.Plan.Groups.First(g => _den.Plan.Rooms[g.Room].Kind is not DenRoomKind.Treasury); int Alive(int room) => _den!.All.Count(c => c.Room == room && c.Foe.Alive && c.Mind.Mood != Mood.Gone); var full = Alive(first.Room); Stand(_den.Middle(first.Room), 0); Kill(_den.All.Where(c => c.Room == first.Room).Take(1)); await Run(0.3f); Quiet();
        Check($"{one.Place.Id}: {full - Alive(first.Room)} of {full} beaten in room {first.Room}", Alive(first.Room) == full - 1); Stand(_den.Landing, 0); await Run(0.2f); Quiet(); await Through(); await Out(one); Quiet(); await Through(); Check($"back the same day: {Alive(first.Room)} of {full}", Alive(first.Room) == full - 1);
        _world.Age += _world.Days.DayMinutes * 60; Stand(_den!.Middle(first.Room), 0); await Run(0.3f); var stays = Alive(first.Room); Quiet(); Stand(_den.Middle(_den.Plan.CoreRoom!.Number) + new Vector3(0, 0, -4), 0); await Run(0.3f); Quiet(); Check($"the next day nobody comes back around the player ({stays}), but as soon as they are away: {Alive(first.Room)}", stays == full - 1 && Alive(first.Room) == full);
        Stand(_den.Landing, 0); await Run(0.2f); Quiet(); await Through(); await Out(tried[0]); Quiet(); await Through(); Check($"where the core is broken nobody comes back: {_den!.All.Count(c => c.Foe.Alive && c.Mind.Mood != Mood.Gone)}, the chest is empty", _den.State.Dark && _den.All.All(c => c.Mind.Mood == Mood.Gone) && _den.State.ChestOpen(_world.Age)); Stand(_den.Landing, 0); await Run(0.2f); await Through();

        // The land above has more of the aether that was let go, also after coming back to the game.
        var (px, pz) = (tried[0].Place.X, tried[0].Place.Z); var let = _doors.Plan(tried[0].Place).Aspect!; double Above() => Lifted(_where!.At(px, pz)).Aether[let]; var lifted = Above(); var plain = _where!.At(px, pz).Aether[let]; await Out(tried[0]); Quiet(); await Run(0.6f); Check($"{let} above {tried[0].Place.Id}: {plain:0.000}, now {_fight.Region.Aether[let]:0.000}", lifted > plain && _fight.Region.Aether[let] == lifted);
        _away = 0; await Back(Copy()); await Run(0.6f); Check($"after coming back {_fight.Region.Aether[let]:0.000}", _fight.Region.Aether[let] == lifted);

        // A week later there is one more in each land. It has grown while nobody looked, whoever is in the land hears of it, and one can go in, save there and come out.
        var before4 = _doors.All.Count; var lands = land.Earth.World.Lands.Count; ulong since; var week = _world.Days.DayMinutes * 60 * _content.Lands.Rules.DungeonGrowsEveryDays; since = Time.GetTicksUsec(); _doors.GrowAll(_cores!, week); var ruin = (Time.GetTicksUsec() - since) / 1000.0 / Math.Max(1, _doors.All.Count - before4); Check($"a ruin takes {ruin:0.0} ms", _doors.All.Count == before4 + lands && ruin < 8); _doors.GrowAll(_cores!, 0); _world.Age = week - 2; await Run(1.5f); Check($"on the seventh day still {_doors.All.Count - before4} more", _doors.All.Count == before4);
        _world.Age = week + 1; await Run(3, null, () => _hud.Noticed.Contains("new dungeon core")); Check($"\"{_hud.Noticed}\"", _hud.Noticed.Contains(Areas.NameOf(_content, _fight.Region.Id))); await Run(lands * 0.6f); var grown = _doors.All.Where(d => d.Place.Kind == PlaceKind.Knot).ToList(); Check($"{grown.Count} new ruins: {string.Join(", ", grown.Select(d => Areas.PlaceName(_content, d.Place.Id)))}", grown.Count == lands && grown.Select(d => d.Place.Land).Distinct().Count() == lands);
        var fresh = grown[0]; var lone = new Findable(fresh.Place.Id, fresh.Place.Land); Check("nobody knows it yet", !_fight.Found(lone)); await Out(fresh); Quiet(); await Run(1); Check($"found {_fight.Found(lone)}, \"{_hud.Offered}\"", _fight.Found(lone) && _hud.Offered?.Contains(Areas.PlaceName(_content, fresh.Place.Id)) == true);
        await Through(); Check($"inside, {_creatures.Count(c => c.Deep)} creatures", _den?.Plan.Id == fresh.Place.Id && _creatures.Count(c => c.Deep) == _den!.Plan.Groups.Sum(g => g.Spots.Count)); var held = _world.Age; _away = 0; var inside = Copy(); LeaveDen(); await Back(inside); Check($"back in it, {_hud.PlaceName}", _den?.Plan.Id == fresh.Place.Id && _doors.All.Count == before4 + lands && Math.Abs(_world.Age - held) < 5);
        Stand(_den!.Landing, 0); await Run(0.2f); Quiet(); await Through(); Check("and out again", _den is null && _player.Position.DistanceTo(fresh.Front) < 3); _world.Age = week * 9; await Run(lands * 1.2f + 2); Check($"never more than {_content.Lands.Rules.DungeonsAtMost} in a land", _doors.All.Where(d => d.Place.Kind is PlaceKind.Dungeon or PlaceKind.Knot).GroupBy(d => d.Place.Land).All(g => g.Count() == _content.Lands.Rules.DungeonsAtMost));

        // Out by the shrine, down with a companion's way of walking, and a new life begins above.
        var deep = dungeons.First(d => !tried.Contains(d) && _doors.Plan(d.Place).Core != "shard"); await Out(deep); Quiet(); since = Time.GetTicksUsec(); Dig(deep); slowest = (Time.GetTicksUsec() - since) / 1000.0; LeaveDen(); Check($"{deep.Place.Id} was built in {slowest:0} ms, while the picture is dark", slowest < 400); await Through();
        Stand(_den!.Shrine!.Value + new Vector3(2.6f, 0, 0), 0); life.Motes = 40; await Run(0.2f); Quiet(); life.Motes = 40; _fight.Visit(LiveCombat.Wayshrine); Follow(LiveCombat.Wayshrine); await Run(8, null, () => _den is null); for (var i = 0; i < 400 && _arrived >= 0; i++) { Tick(Beat, new Intent()); await Frame(); } await Run(0.6f); Check($"a leyline leads out of {deep.Place.Id} to {ShrineHere()}", _den is null && _world.Below is null && ShrineHere() == LiveCombat.Wayshrine && _player.Grounded);
        await Out(deep); Quiet(); await Through(); BeginLife(Holding(null)); await Frame(); await Run(0.5f); Check($"a new life begins above, every den is whole, {_doors.All.Count(d => d.Place.Kind == PlaceKind.Knot)} have grown", !_doors.All.Any(d => d.Place.Kind == PlaceKind.Knot) && _den is null && _dens.Count == 0 && _world.Below is null && !_creatures.Exists(c => c.Deep));

        foreach (var c in _creatures) c.Forget(); GD.Print(bad == 0 ? "Every door leads somewhere, and out again." : $"{bad} went wrong."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
