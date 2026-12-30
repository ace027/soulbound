using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--taming": sneaks up to a boar, feeds it until it is a friend, tames others, fights beside them, looks after them, rides, saves and comes back, and prints what worked. "--taming-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryTaming;
    private string? _tamingShots;

    private async void TryTaming() { try { Closing.Quit(GetTree(), await PlayTaming()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayTaming()
    {
        var bad = 0; var shots = _tamingShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { await Run(Beat, () => want); await Run(0.1f); }
        async Task Save(string name)
        {
            if (shots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); GetViewport().Disable3D = false; RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 5; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true;
        }
        if (shots is not null) { RenderingServer.RenderLoopEnabled = false; GetViewport().Disable3D = true; }   // this way the parts between pictures run fast. It needs --fixed-fps.
        double Full() => LifeEngine.Derive(_fight.Life).MaxHp; int Has(string id) => _fight.Life.Belongings!.Goods.TryGetValue(id, out var n) ? n : 0; void Give(string id, int many) => _fight.Life.Belongings!.Goods[id] = many; void Learn(string id) => _fight.Life.Skills[id] = new SkillState { Id = id, LastUsedMinute = _fight.Life.ClockMinutes };
        void Press(string id) { if (_tending!.Choices[id].Disabled) throw new InvalidOperationException($"{id} can't be pressed: {_tending.Choices[id].Text}"); _tending.Choices[id].EmitSignal(BaseButton.SignalName.Pressed); }
        _chance = new SavedLuck(3); BeginLife(Holding(null)); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f);
        var field = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0).Position; var away = field + new Vector3(180, 0, 0); void Clear() { foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 80) c.MoveTo(c.Position + new Vector3(180, 0, 0)); }
        Clear(); var home = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0);   // the one that lives here, so it doesn't give up and walk home
        void Fresh(Vector3 where) { _fight.Sneak(false); _fight.Advance(20); _fight.Life.Hp = Full(); _fight.Dangers?.Clear(); _player.Place(_world.On(where.X, where.Z), 0); }
        async Task<Creature> Bring(float meters) { var c = home; c.Reset(); c.MoveTo(_world.On(_player.Position.X, _player.Position.Z + meters)); await Run(Beat); return c; }
        // Behind it, unseen, the way a player has to come to a wild boar.
        async Task<bool> Offer(Creature c)
        {
            for (var tries = 0; tries < 6 && !c.Angry && !(Gap(c) < 2.4f && c.Calmly); tries++)
            {
                Fresh(c.Position - c.Facing * 9); await Run(1); await Once(new Intent { Sneak = true });
                await Run(12, () => new Intent { Move = ((c.Position - _player.Position) with { Y = 0 }).Normalized() * 0.5f }, () => Gap(c) < 2.4f && c.Calmly || c.Wary || c.Angry);
            }
            if (c.Angry) return false; await Once(new Intent { Use = true }); return _fight.Courting == c.Foe;
        }

        Fresh(field); var boar = await Bring(8); boar.Yaw = Mathf.Pi; await Run(8, until: () => boar.Angry); Check("a wild boar goes for whoever walks up to it", boar.Angry); boar.Forget(); boar.MoveTo(away);
        Give("boar_meat", 0); _fight.Life.Belongings!.Goods.Remove("boar_meat"); Fresh(field); boar = await Bring(9); var got = await Offer(boar); Check($"without food there is nothing to offer: {_hud.Offered}", !got && !boar.Angry && _hud.Offered?.Contains("nothing it eats") == true);
        Give("boar_meat", 40); got = await Offer(boar); Check("sneaking up from behind, food can be offered, and one is gone", got && Has("boar_meat") == 39); await Run(3); await Save("feeding");
        await Run(1.5f, () => new Intent { Move = -(boar.Position - _player.Position).Normalized() }, () => _fight.Courting is null); Check("walking off ends the wait", _fight.Courting is null && _fight.Pack.Friends == 0); boar.Forget(); boar.MoveTo(away);
        Fresh(field); boar = await Bring(9); got = await Offer(boar); await Run(62, until: () => _fight.Courting is null); Check("a minute beside it makes a friend", got && _fight.IsFriend(boar.Foe) && !boar.Hostile && _fight.Pack.Friends == 1); await Save("friend");
        await Run(3, () => new Intent { Move = Vector3.Back.Rotated(Vector3.Up, 1) }); Fresh(boar.Position + boar.Facing * 3); await Run(5); Check("and it stays calm when the player stands before it", !boar.Angry);
        boar.MoveTo(away); Fresh(field); boar.Reset(); Check("the next one at that place is another beast", !_fight.IsFriend(boar.Foe));

        Learn("animal_taming"); var tries = 0; while (!_fight.Pack.Companions.Any() && tries++ < 8) { Fresh(field); boar = await Bring(9); await Offer(boar); await Run(62, until: () => _fight.Courting is null); if (boar.Solid) { boar.Forget(); boar.MoveTo(away); } }
        Check($"with Animal Taming one follows, after {tries} tries", _fight.Pack.Companions.Count == 1 && _beasts.Count == 1 && !boar.Solid); if (_beasts.Count == 0) return 1;
        var mine = _beasts[0]; Fresh(field); await Run(4, () => new Intent { Move = Vector3.Right, Sprint = true }); await Run(2.5f); Check($"it follows: {mine.Position.DistanceTo(_player.Position):0.0} m away", mine.Position.DistanceTo(_player.Position) < 5); _camera.Yaw = _player.Yaw; await Save("companion");

        var foe = await Bring(6); var full = foe.Foe.Hp; foe.Provoke(); var bites = 0; await Run(14, () => { _fight.Life.Hp = Full(); if (foe.Foe.Hp < full) { bites++; full = foe.Foe.Hp; } return new Intent { Guard = true }; }, () => !foe.Foe.Alive || !mine.Stands); Check($"it bites what fights the player, {bites} times", bites >= 2); await Save("fighting");
        Fresh(field); foe.Forget(); foe.MoveTo(away); await Run(25, until: () => !_fight.InFight);
        _fight.Pack.Revive((TamedBeast)mine.Beast, 1); mine.Beast.Health = 1; foe = await Bring(7); mine.Stand(foe.Position + new Vector3(0, 0, 1.5f), Mathf.Pi); foe.Provoke(); await Run(15, () => { _fight.Life.Hp = Full(); foe.Foe.Hp = foe.Foe.MaxHp; return new Intent { Move = ((_player.Position - foe.Position) with { Y = 0 }).Length() < 8 ? Vector3.Forward : Vector3.Zero }; }, () => mine.Beast.Health < 0.99); Check($"a foe goes for the one that is nearest: it has {mine.Beast.Health:P0} left", mine.Beast.Health < 0.99);
        _fight.Pack.Hurt(mine.Beast, 1e9); foe.Forget(); foe.MoveTo(away); await Run(25, until: () => !_fight.InFight); await Run(1); Check("it can fall", !mine.Stands && _fight.Pack.Companions.Count == 1);
        Fresh(mine.Position + Vector3.Back * 1.5f); await Run(0.3f); await Once(new Intent { Use = true }); Check($"beside it, the page opens: {string.Join(", ", _tending?.Choices.Keys ?? Enumerable.Empty<string>())}", _tending is not null); if (_tending is null) return 1; Check("without a potion nobody comes back", _tending.Choices["revive.0"].Disabled); await Save("fallen"); _tending.Close();
        Give("revival_potion", 1); await Run(0.1f); await Once(new Intent { Beasts = true }); Press("revive.0"); Check("a Revival Potion brings it back", mine.Stands && Has("revival_potion") == 0 && mine.Beast.Health is > 0.2 and < 0.3);
        Give("bandage", 1); _tending!.Close(); await Once(new Intent { Beasts = true }); var loyal = ((TamedBeast)mine.Beast).Loyalty; if (!((TamedBeast)mine.Beast).FedToday) Press("feed.0"); Check($"it eats once a day, and grows loyal: {((TamedBeast)mine.Beast).Loyalty:0}", ((TamedBeast)mine.Beast).FedToday && ((TamedBeast)mine.Beast).Loyalty >= loyal && _tending!.Choices["feed.0"].Disabled);
        Press("bandage.0"); await Save("page"); _tending!.Close(); var was = mine.Beast.Health; await Run(12); Check($"a bandage mends it: {was:P0} to {mine.Beast.Health:P0}", mine.Beast.Health > was + 0.1 && Has("bandage") == 0);

        // The mount.
        await Once(new Intent { Ride = true }); Check("without a mount nobody comes", !_fight.Riding && _fight.MountIn <= 0); await Once(new Intent { Beasts = true }); Press("saddle.0"); Check("a companion can become the mount", _fight.Pack.Mount == mine.Beast && !_fight.Pack.Companions.Any()); _tending!.Close(); await Run(0.2f); Check("and no longer walks along", _beasts.Count == 0);
        Fresh(field); await Once(new Intent { Ride = true }); Check($"called, it needs a moment: {_fight.MountIn:0.0} s", _fight.MountIn > 2 && _steed is not null); await Run(1.5f); await Save("coming"); await Run(2, until: () => _fight.Riding); await Run(0.3f); Check("then it carries the player", _fight.Riding);
        await Run(2, () => new Intent { Move = Vector3.Right }); Check($"riding goes {_player.Speed:0.0} m/s", Math.Abs(_player.Speed - 10.4f) < 0.4f); await Save("riding");
        await Once(new Intent { Attack = true }); Check("a blow gets off first", !_fight.Riding); await Run(3); Check("and the mount trots off", _steed is null);
        Fresh(field); await Once(new Intent { Ride = true }); await Run(4, until: () => _fight.Riding); foe = await Bring(6); foe.Provoke(); await Run(10, until: () => !_fight.Riding); Check("whoever is hit is thrown off", !_fight.Riding && _fight.Life.Hp < Full()); foe.Forget(); foe.MoveTo(away); await Run(25, until: () => !_fight.InFight); await Run(3);

        // Two at once, and coming back to a saved game.
        Learn("beast_master"); StartWith(2); await Run(1); Check("Beast Master leads two, and a mount", _beasts.Count == 2 && _fight.Pack.Mount is not null); await Save("two");
        Fresh(field); await Once(new Intent { Ride = true }); await Run(4, until: () => _fight.Riding); await Run(1, () => new Intent { Move = Vector3.Right }); var kept = Now(); var before = Told(); var age = _world.Age; var bytes = kept.Write(_content); _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Age = age; Check("a saved game comes back exactly, on its back and with both", _resuming is null && Told() == before && _fight.Riding && _beasts.Count == 2 && _fight.Pack.Friends > 0); await Run(0.5f); Check("and goes on", _steed is not null && _fight.Riding);
        // Into a dungeon with two: the player picks one, and the other waits at the door.
        await Once(new Intent { Ride = true }); await Run(4); await Once(new Intent { Beasts = true }); var second = _fight.Pack.Companions[1]; Press("along.1"); await Run(0.5f); await Save("choosing"); Check("the player picks who comes into a dungeon", _fight.Pack.ComesAlong(second) && !_fight.Pack.ComesAlong(_fight.Pack.Companions[0])); _tending!.Close(); await Run(0.2f);
        var faith = _fight.Pack.Companions[0].Loyalty; Descend(); await Run(0.5f); Check("that one comes along, the other stays at the door", _beasts.Count == 1 && _beasts[0].Beast == second && Dungeon.Under(_beasts[0].Position)); await Once(new Intent { Beasts = true }); Check("nothing can be done for it from inside", !_tending!.Choices.Keys.Any(k => k.EndsWith(".0"))); _tending.Close();
        kept = Now(); before = Told(); age = _world.Age; bytes = kept.Write(_content); _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Age = age; Check("closed and opened inside, it is the same", _resuming is null && Told() == before && _beasts.Count == 1);
        Surface(_dungeon.Door + new Vector3(0, 0, 3), 0); await Run(0.5f); Check("back at the door, both are there", _beasts.Count == 2 && _beasts.All(b => b.Position.DistanceTo(_player.Position) < 8) && _fight.Pack.Companions[0].Loyalty == faith); Fresh(field); await Run(1);
        await Once(new Intent { Beasts = true }); Press("release.0"); Press("release.0"); Check("one can be let go, after asking again", _fight.Pack.Companions.Count == 1); _tending?.Close(); await Run(0.2f); Check("and it leaves", _beasts.Count == 1);
        await Run(1); Descend(); await Run(1); Check("companions come along underground", _beasts[0].Position.DistanceTo(_player.Position) < 8 && Dungeon.Under(_beasts[0].Position)); await Once(new Intent { Ride = true }); Check("a mount doesn't", _fight.MountIn <= 0 && !_fight.Riding);
        Surface(_dungeon.Door + new Vector3(0, 0, 3), 0); foreach (var c in _creatures) c.Forget(); Fresh(field); Clear(); await Run(25, until: () => MayEvolve); await Once(new Intent { Beasts = true }); await Run(0.4f); await Save("alone"); Check("whoever keeps one of two is told that it is weaker in a dungeon", _fight.Pack.WeakerInside && _tending is not null); _tending?.Close(); await Run(0.2f);
        // The place of the play is damaged: the beasts belong to the life, and are still there.
        kept = Now(); kept.Parts["play"] = [SavedGame.PlayFormat, 9, 9]; var names = string.Join(", ", _fight.Pack.All.Select(b => $"{b.Who} {b.Loyalty:0}")); var friends = _fight.Pack.Friends; bytes = kept.Write(_content); _away = 0; PickUpFrom(SavedGame.Read(_content, bytes)); for (var i = 0; i < 8; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (var i = 0; i < 8 && _resuming is not null; i++) await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); await Run(0.5f); Check($"with the place lost, the beasts are still there: {names}", _moved && names == string.Join(", ", _fight.Pack.All.Select(b => $"{b.Who} {b.Loyalty:0}")) && _fight.Pack.Friends == friends && _beasts.Count == 1);
        var wild = _creatures.Where(c => c.Kind == Kind.Boar).ToList(); Check($"and none of the {wild.Count} new boars passes for an old friend: {string.Join(", ", wild.Select(c => c.Foe.Who))}", wild.Count > 0 && wild.TrueForAll(c => !_fight.IsFriend(c.Foe)) && wild.Select(c => c.Foe.Who).Distinct().Count() == wild.Count);
        GD.Print(bad == 0 ? "All of the taming works." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
