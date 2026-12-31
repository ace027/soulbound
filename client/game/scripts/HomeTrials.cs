using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--homes": picks up stones, puts up a camp, plants a claim stone, raises a house, lives in it and lets it lapse. It prints what worked. "--home-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryHomes;
    private string? _homeShots;

    private async void TryHomes() { try { Closing.Quit(GetTree(), await PlayHomes()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayHomes()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } await Frame(); }
        async Task Once(Intent want, float then = 0.1f) { await Run(Beat, () => want); await Run(then); }
        async Task Save(string name)
        {
            if (_homeShots is null) return; Directory.CreateDirectory(_homeShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_homeShots, name + ".png")); RenderingServer.RenderLoopEnabled = false;
        }
        async Task Back() { _away = 0; PickUpFrom(SavedGame.Read(_content, Now().Write(_content))); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); await Frame(); }
        void Hit(Button b) { if (b.Disabled) throw new InvalidOperationException($"\"{b.Text}\" can't be pressed"); b.EmitSignal(BaseButton.SignalName.Pressed); }
        bool Fits(Node page) { var spills = Ui.Spilling(page); foreach (var s in spills) GD.Print($"     too small: {s.Text}"); return spills.Count == 0; }
        if (_homeShots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.4f); var life = _fight.Life; var own = life.Belongings!; string Word(string key, params object[] with) => Ui.Word(_content, key, with);
        void Quiet() { foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(_player.Position) < 60) c.MoveTo(c.Position + new Vector3(120, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; }
        void At(Vector2 spot, float yaw) { Stand(_world.On(spot.X, spot.Y), yaw); Quiet(); }
        async Task There(Vector2 spot) { At(spot, 0); for (var i = 0; i < 60 && _world.Far?.Solid(_player.Position) == false; i++) await Frame(); await Run(0.3f); }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z); int Goods(string id) => own.Goods.GetValueOrDefault(id);

        // ---- stones ----
        var (rock, wide) = _world.Rocks.Where(r => _growing.All.All(s => new Vector2(s.At.X, s.At.Z).DistanceTo(r.At) > 6)).MinBy(r => r.At.DistanceTo(Vector2.Zero)); await There(rock + new Vector2(0, wide + 0.7f)); await Run(0.1f);
        Check($"a rock at {rock}: \"{_hud.Offered}\"", _hud.Offered == Word("gather.rock", _content.Strings["material.fieldstone.spot"])); var xp = life.XpEarned; var skills = life.Skills.Count; await Save("rock"); await Once(new Intent { Use = true }, 3.3f);
        Check($"three seconds bring {Goods("fieldstone")} stones, and teach nothing", Goods("fieldstone") is >= 2 and <= 4 && life.XpEarned == xp && life.Skills.Count == skills); await Run(0.2f); Check($"nothing is left there: \"{_hud.Offered}\"", _growing.Rock(_player.Position) is null);
        await Back(); life = _fight.Life; own = life.Belongings!; Check("nor after loading", _growing.Rock(_player.Position) is null); _world.Age += 2 * _world.Days.DayMinutes * 60 + 1; Check("two days later there are new ones", _growing.Rock(_player.Position) is not null);
        if (_world.Wide is not { } land) { GD.Print("Homes need the world of a seed."); return 1; }
        var stones = new List<Vector2>(_world.Rocks.Select(r => r.At)); { var patch = land.Earth.Patch; for (var i = -8; i < 8; i++) for (var j = -8; j < 8; j++) stones.AddRange(WorldScenery.In(land.Earth, i, j).Where(t => t.Kind == ThingKind.Rock).Select(t => land.Here(t.X, t.Z)).Where(p => p.DistanceTo(Land.Middle) < 600)); }
        var far = stones.Where(p => p.DistanceTo(Land.Middle) > Land.PlayRadius + 10 && !_world.Safe(_world.On(p.X, p.Y))).MinBy(p => p.DistanceTo(Land.Middle)); await There(far + new Vector2(0, 1.9f)); for (var i = 0; i < 12 && _growing.Rock(_player.Position) is null; i++) await There(far + Vector2.FromAngle(i * 0.6f) * (1.2f + i * 0.1f));
        Check($"a rock of the wide world at {far} has some too", _growing.Rock(_player.Position) is not null);
        // How long a full home takes to gather, from rock to rock at a run, without a look at anything else.
        { var left = stones.ToList(); var here = Vector2.Zero; var way = 0f; var taken = 0.0; var many = 0; var least = _content.Config.Spec.Gathering.Seconds; const float runs = 5.2f; while (taken < 62 && left.Count > 0) { var next = left.MinBy(p => p.DistanceTo(here)); way += next.DistanceTo(here); here = next; left.Remove(next); taken += 3; many++; } GD.Print($"     {stones.Count} rocks within 600 m. 62 stones for a claim and a full home are {many} rocks and {way:0} m: {(way / runs + many * least) / 60:0.0} minutes at a run, and {52 / _content.Settlements.Raising.UnitsPerMinute + 20 / _content.Settlements.Raising.UnitsPerMinute:0} minutes of building"); }

        // ---- a camp ----
        Vector2 Level(Vector2 near) { for (var i = 0; i < 400; i++) { var p = near + Vector2.FromAngle(i * 2.4f) * Mathf.Sqrt(i) * 1.5f; if (WhyNot(TheCamp, (p + new Vector2(-Aside, 3)).Plain()) is null) return p; } return near; }
        var field = Level(new(3, 40)); own.Goods["oak"] = 8; await There(field); OpenBag(); await Frame(); Hit(_bag!.Open.First(o => o.Name.StartsWith(_content.Name("material", "oak"))).On); await Frame(); Check($"the page of things offers it: {string.Join(", ", _bag.Actions.Values.Select(b => b.Text))}", _bag.Actions.ContainsKey("camp")); Hit(_bag.Actions["camp"]); await Frame(); await Run(0.1f);
        Check($"a place is being chosen: \"{_hud.Offered}\"", _placing is { Wrong: null } && _hud.Offered == Word("home.set_camp")); await Save("camp-where"); var turn = _placing!.Turn; await Once(new Intent { Arrange = true }); Check("it turns by a twenty-fourth", Math.Abs(_placing.Turn - turn - 15) < 0.01 && _skills is null);
        await There(Flat(_world.Shrines[0]) + new Vector2(0, 4)); GD.Print($"     at the shrine: {_placing?.Wrong ?? "fine"}"); At(Land.Town + new Vector2(0, 5), 0); await Run(0.2f); Check($"not in the town: \"{_hud.Offered}\"", _placing is { Wrong: "town" } && _hud.Offered == Word("home.no.town")); await Once(new Intent { Attack = true }); Check("and a press does nothing there", _placing is not null && !_fight.Pitching && !_player.Attacking);
        await There(field); await Once(new Intent { Attack = true }, 2); Check($"it is being put up, {_fight.PitchingShare:P0}", _fight.Pitching && _placing is null && Goods("oak") == 8); await Once(new Intent { Move = _camera.Forward }, 5); Check("walking off breaks it off", !_fight.Pitching && _fight.Camp is null && Goods("oak") == 8);
        BuildFrom("oak"); await Run(0.1f); await Once(new Intent { Use = true }, 5.2f); var camp = _fight.Camp; Check($"after five seconds it stands, for one oak: {camp?.At}", camp is not null && Goods("oak") == 7 && _campFire is not null); await Save("camp"); if (camp is null) return 1;
        await Run(3, () => new Intent { Move = (_campFire!.At - _player.Position).Normalized() }, () => _player.Position.DistanceTo(_campFire!.At) < 1.6f); await Run(0.1f); Check($"its fire cooks: \"{_hud.Offered}\", and rest is {_fight.RestTimes} times as fast", _hud.Offered?.Contains(_content.Text("station", Crafting.CookingFire, "key")) == true && _fight.RestTimes == 1.5);
        double Rests() { life.Hp = LifeEngine.Derive(life).MaxHp * 0.3; var was = life.Hp; for (var i = 0; i < 60; i++) _fight.Advance(Beat); return life.Hp - was; } var beside = Rests(); _fight.HereAt = new(300, 300); var away = Rests(); Check($"a second by the fire heals {beside:0.00}, and elsewhere {away:0.00}", Math.Abs(beside / away - 1.5) < 0.02); Quiet();
        BuildFrom("oak"); await Run(0.1f); await There(Level(new(-15, 60))); await Once(new Intent { Attack = true }, 5.4f); Check($"a second one takes its place: {_fight.Camp?.At}", _fight.Camp is { } moved && moved.At != camp.At && _stations.All.Count(s => s.Id == Crafting.CookingFire && s.At.DistanceTo(_world.On(camp.At.X, camp.At.Y)) < 3) == 0);

        // ---- a claim ----
        own.Goods["claim_stone"] = 1; var room = new List<Vector2>(); for (var x = -1000; x <= 1000; x += 40) for (var z = -800; z <= 1200; z += 40) if (Ground.Claim(new(x, z)) == NoGround.None) room.Add(new(x, z)); Check($"{room.Count} of 2,601 places within a kilometer would do", room.Count > 50);
        var spot = room.Where(p => Enumerable.Range(0, 8).Count(i => Fits8(p, i)) >= 4 && WhyNot(TheClaim, p.Plain()) is null).MinBy(p => p.DistanceTo(Land.Town)); bool Fits8(Vector2 p, int i) { var q = p + Vector2.FromAngle(i * Mathf.Tau / 8) * 10; return Ground.Level(q.Plain(), 4.6f, HouseRises); }
        GD.Print($"     the nearest is {spot.DistanceTo(Land.Town):0} m from Dawnwick"); BuildFrom("claim_stone"); foreach (var (at, why) in new[] { (new Vector2(3, 40), "node"), (Land.Town, "town") }) { At(at, 0); await Run(0.2f); Check($"not at {at}: \"{_hud.Offered}\"", _placing?.Wrong is { } w && (w == why || w is "place" or "core") && _hud.Offered == Word($"home.no.{w}")); }
        await There(spot - new Vector2(-Aside, 3)); await Run(0.2f); Check($"but there: \"{_hud.Offered}\"", _placing is { Wrong: null }); await Save("claim-where"); await Once(new Intent { Attack = true }); var home = _fight.Home; Check($"the ground is claimed: \"{_hud.Noticed}\"", home is not null && Goods("claim_stone") == 0 && _hud.Noticed == Word("home.claimed")); if (home is null) return 1;
        await Run(1.2f, () => new Intent { Move = Vector3.Back }, () => _hud.Offered == Word("home.stone")); Check($"the stone: \"{_hud.Offered}\"", _hud.Offered == Word("home.stone")); await Save("claimed");

        // ---- its page ----
        await Once(new Intent { Use = true }); Check("its page opens", _homePage is not null); foreach (var r in _homePage!.Rows) GD.Print($"     {r}"); Check("it fits", Fits(_homePage)); await Save("page"); own.Coin = 100; own.Goods["fieldstone"] = 40; own.Goods["iron"] = 2; own.Goods["oak"] = 10; Hit(_homePage.Choices["pay"]); await Frame();
        Check($"a day costs {100 - own.Coin} coin and {50 - Goods("fieldstone") - Goods("oak")} of the goods: \"{_homePage.Told}\", {_fight.PaidDays:0.00} days", own.Coin == 95 && Goods("fieldstone") + Goods("oak") == 49 && _fight.PaidDays > 1.9); own.Goods["fieldstone"] = 12; own.Goods["oak"] = 10;
        Hit(_homePage.Choices["build.house"]); await Frame(); await Run(0.1f); Check($"a house is being placed: {_placing?.What}, \"{_hud.Offered}\"", _homePage is null && _placing?.What == "house"); Check("not over the stone, and not outside", WhyNot("house", home.Stone) == "blocked" && WhyNot("house", home.Stone + new System.Numerics.Vector2(18, 0)) == "outside");
        for (var i = 0; i < 48 && _placing!.Wrong is not null; i++) { var from = spot + Vector2.FromAngle(i * Mathf.Tau / 16) * (2 + i / 16 * 1.5f); At(from, Mathf.Pi / 2 - i * Mathf.Tau / 16); await Run(0.05f); } Check($"here it can stand: \"{_hud.Offered}\"", _placing is { Wrong: null }); await Save("house-where"); await Once(new Intent { Attack = true }); var site = home.Sites.FirstOrDefault(); Check("the ground is marked out", site is not null && _rising.Count == 1); if (site is null) return 1;

        // ---- raising ----
        Vector2 SiteAt() => new(site!.At.X, site.At.Y); var out_ = (SiteAt() - Flat(_world.On(home.Stone.X, home.Stone.Y))).Normalized(); At(SiteAt() + out_ * 6, Mathf.Atan2(-out_.X, -out_.Y)); await Run(0.2f); Check($"\"{_hud.Offered}\"", _hud.Offered == Word("home.raise", _content.Name("building", "house"), "0")); await Run(Beat, () => new Intent { Use = true, Using = true }); await Run(60, () => new Intent { Using = true });
        Check($"a minute of work is {site.Done:0.0} of {_content.Settlements.BuildingById["house"].Units} units", Math.Abs(site.Done - 5) < 0.2 && _fight.Raising == site); await Save("raising"); await Run(3); Check("hands off, and it stands still", _fight.Raising is null && Math.Abs(site.Done - 5) < 0.2); await Back(); life = _fight.Life; own = life.Belongings!; home = _fight.Home!; site = home.Sites[0]; Check($"a save keeps what is done: {site.Done:0.0}", Math.Abs(site.Done - 5) < 0.2 && _rising.Count == 1); await Run(0.2f);
        await Run(Beat, () => new Intent { Use = true, Using = true }); await Run(200, () => new Intent { Using = true }, () => _fight.Raising is null); Check($"it stops when the stones run out, at {site.Done:0.0}: \"{_hud.Noticed}\"", _fight.Raising is null && site.Done is > 18 and < 20 && _hud.Noticed?.Contains("8") == true);
        own.Goods["fieldstone"] = 20; await Run(0.2f); await Run(Beat, () => new Intent { Use = true, Using = true }); await Run(200, () => new Intent { Using = true }, () => _fight.House is not null); var house = _fight.House; Check($"the house stands: \"{_hud.Noticed}\", {Goods("fieldstone")} stones left", house is not null && Goods("fieldstone") == 12 && _roof is not null); if (house is null) return 1;

        // ---- living in it ----
        await Run(0.3f); bool In() => HouseIs.Holds(house!, new(_player.Position.X, _player.Position.Z)); Check("nobody is stuck in its walls", !In()); var door = Front(house, (float)HouseIs.DeepMeters / 2 + 3.2f); var mid = Front(house, 0); At(Flat(door), Mathf.DegToRad(house.Turn) + Mathf.Pi); await Run(0.3f); await Save("house"); Vector3 To(Vector3 p) => ((p - _player.Position) with { Y = 0 }).Normalized();
        await Run(4, () => new Intent { Move = To(mid) }, () => _player.Position.DistanceTo(mid with { Y = _player.Position.Y }) < 0.4f); Check($"one walks in by the door, up {_player.Position.Y - _world.On(door.X, door.Z).Y:0.0} m", In() && !_roof!.Visible); await Save("inside"); Check($"rest is {_fight.RestTimes} times as fast there", _fight.RestTimes == 2);
        var side = Front(house, 0, 6); var kept = _player.Position; await Run(3, () => new Intent { Move = To(side) }); Check("the walls hold", In()); Stand(kept, 0); var boar = _creatures.First(c => c.Kind == Kind.Boar && c.Room < 0 && c.Foe.Alive); boar.MoveTo(_world.On(door.X, door.Z)); boar.Provoke(); var hp = life.Hp; var close = 99f; await Run(12, until: () => { close = Math.Min(close, boar.Position.DistanceTo(_player.Position)); return false; }); Check($"a boar at the door comes no closer than {close:0.0} m, and hurts nobody", life.Hp >= hp && !HouseIs.Holds(house, new(boar.Position.X, boar.Position.Z)) && !boar.Angry); Quiet();
        var chest = ChestAt(house); await Run(3, () => new Intent { Move = To(chest) }, () => _hud.Offered == Word("home.chest")); Check($"the chest: \"{_hud.Offered}\"", _hud.Offered == Word("home.chest")); await Once(new Intent { Use = true }); own.Bag.Add(new Gear { Kind = "sword", Material = "iron", Quality = "standard" }); var load = Outfit.Load(life); if (_homePage is null) return 1; CloseHome(); OpenHome(true); await Frame();
        Hit(_homePage!.Choices["in_all.oak"]); await Frame(); Hit(_homePage.Choices["in.gear0"]); await Frame(); Check($"oak and a sword lie in it, and {load:0.0} of weight became {Outfit.Load(life):0.0}", house.Chest.Goods.ContainsKey("oak") && house.Chest.Gear.Count == 1 && Outfit.Load(life) < load); Check("it fits", Fits(_homePage)); await Save("chest"); Hit(_homePage.Choices["out.oak"]); await Frame(); Check("one oak comes back out", Goods("oak") == 1); _homePage.Close(); await Frame();
        var told = Told(); var age = _world.Age; await Back(); _world.Age = age; life = _fight.Life; own = life.Belongings!; home = _fight.Home!; house = _fight.House!; Check("a save brings the house, the chest and the paid days back", house.Chest.Goods.Count > 0 && house.Chest.Gear.Count == 1 && _fight.PaidDays > 1 && _roof is not null && In()); GD.Print($"     {told} and {Told()}");
        { var near = 0; for (var i = 0; i < 40; i++) { At(spot + Vector2.FromAngle(i) * (30 + i), i); if (WhereFrom() is { } from && Flat(from).DistanceTo(spot) < 20) near++; } Check("no patrol begins in the yard", near == 0); }

        // ---- the upkeep ----
        var warned = new List<HomeWarning>(); _fight.PayUpkeep(1); _fight.HomeWarned += warned.Add; var day = _content.Config.Spec.Time.InGameDayRealMinutes; await There(new Vector2(3, 40)); async Task Days(double n) { for (var i = 0; i < n * 4; i++) { life.PlayMinutes += day / 4; await Run(0.05f); } }
        while (_fight.PaidDays > 1) await Days(0.25); await Run(0.1f); Check($"a day is left: \"{_hud.Noticed}\"", warned.SequenceEqual([HomeWarning.DayLeft]) && _hud.Noticed == Word("home.day_left")); await Days(1.25); Check($"it isn't paid: \"{_hud.Noticed}\"", warned.Count == 2 && warned[^1] == HomeWarning.Unpaid && !_fight.HouseWorks);
        At(Flat(ChestAt(house)) + new Vector2(0.3f, 0.3f), 0); OpenHome(true); await Frame(); Check($"the chest gives, and takes nothing: {_homePage!.Rows[1]}", _homePage.Choices["out.oak"].Disabled == false && _homePage.Choices.Where(c => c.Key.StartsWith("in")).All(c => c.Value.Disabled)); CloseHome(); await There(new Vector2(3, 40));
        await Days(4); Check("four days later it still stands", _fight.Home is not null); Check($"the Drift would name it: {Eulogy.Tell(_content, life, null).Contains(_content.Strings["eulogy.home"])}", Eulogy.Tell(_content, life, null).Contains(_content.Strings["eulogy.home"])); await Days(4); Check($"then the ground is lost: \"{_hud.Noticed}\"", _fight.Home is null && warned[^1] == HomeWarning.Lapsed && _fight.Built is { Ruin: true } && _fight.House is not null);
        Check("the house still opens its chest", _fight.Fetch("oak", 1) == HomeUse.Done); GD.Print(bad == 0 ? "Everything about homes works." : $"{bad} things don't."); return bad == 0 ? 0 : 1;
    }

}
