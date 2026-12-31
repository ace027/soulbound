using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--sleep": sleeps in a tent, in a house and at an inn, is woken by the bell, breaks the Wanderer's Oath by sleeping, names a foe for the Vengeance Oath, and waits for a morning in a body that never sleeps. It prints what worked. "--sleep-shots=FOLDER" saves pictures of it, "--only=NAME,NAME" some of them.</summary>
public partial class Main
{
    private bool _trySleep;
    private string? _sleepShots;

    private async void TrySleep() { try { Closing.Quit(GetTree(), await PlaySleep()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlaySleep()
    {
        var bad = 0; var beats = 0; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } await Frame(); }
        async Task Once(Intent want, float then = 0.1f) { await Run(Beat, () => want); await Run(then); }
        async Task Save(string name)
        {
            if (_sleepShots is null || only?.Contains(name) == false) return; Directory.CreateDirectory(_sleepShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_sleepShots, name + ".png")); RenderingServer.RenderLoopEnabled = false;
        }
        void Hit(Button b) { if (b.Disabled) throw new InvalidOperationException($"\"{b.Text}\" can't be pressed"); b.EmitSignal(BaseButton.SignalName.Pressed); }
        bool Fits(Node page) { var spills = Ui.Spilling(page); foreach (var s in spills) GD.Print($"     too small: {s.Text}"); return spills.Count == 0; }
        string Word(string key, params object[] with) => Ui.Word(_content, key, with);
        if (_sleepShots is not null) RenderingServer.RenderLoopEnabled = false;
        LifeState life = null!; Belongings own = null!; void Mine() { life = _fight.Life; own = life.Belongings!; }
        void Quiet() { foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(_player.Position) < 90) c.MoveTo(c.Position + new Vector3(140, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(40); }
        async Task There(Vector2 spot, float yaw = 0) { Stand(_world.On(spot.X, spot.Y), yaw); Quiet(); for (var i = 0; i < 60 && _world.Far?.Solid(_player.Position) == false; i++) await Frame(); await Run(0.3f); Quiet(); }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z); double Day() => _world.Days.DayMinutes * 60; double Hour() => _world.Sky.Hour;
        void Until(double hour) => _world.Age += (hour - Hour() + WorldClock.Hours) % WorldClock.Hours / WorldClock.Hours * Day();
        void Rested() => life.PlayMinutes += _content.Config.Spec.Sleep.AgainAfterMinutes; void Tired() { life.Hp = LifeEngine.Derive(life).MaxHp * 0.3; life.Motes = 1; }
        async Task Sleeps(string until) { Hit(_bedPage!.Choices[until]); await Run((float)_content.Config.Spec.Sleep.DarkSeconds / 2); await Save("dark"); await Run((float)_content.Config.Spec.Sleep.DarkSeconds / 2 + 0.3f); }
        bool At(double hour) => Math.Abs(Hour() - hour) < 0.1; async Task Back() { _away = 0; PickUpFrom(SavedGame.Read(_content, Now().Write(_content))); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Hold(false); await Frame(); Mine(); await Run(0.1f); }

        // ---- in a tent ----
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.4f); Mine(); if (_world.Wide is null) { GD.Print("This needs the world of a seed."); return 1; }
        Vector2 Level(Vector2 near) { for (var i = 0; i < 400; i++) { var p = near + Vector2.FromAngle(i * 2.4f) * Mathf.Sqrt(i) * 1.5f; if (WhyNot(TheCamp, (p + new Vector2(-Aside, 3)).Plain()) is null) return p; } return near; }
        own.Goods["oak"] = 3; await There(Level(new(3, 40))); BuildFrom("oak"); await Run(0.1f); await Once(new Intent { Use = true }, 5.3f); if (_fight.Camp is not { } camp) { Check("the camp stands", false); return 1; }
        var tent = new Vector3(camp.At.X, 0, camp.At.Y) + new Basis(Vector3.Up, Mathf.DegToRad((float)camp.Turn)) * Shapes.TentIn; await There(Flat(_campFire!.At) + (Flat(_campFire.At) - Flat(tent)).Normalized() * 0.9f); Check($"at the fire one cooks: \"{_hud.Offered}\"", _hud.Offered == null || _hud.Offered != Word("sleep.key"));
        await There(Flat(tent) + (Flat(tent) - Flat(_campFire.At)).Normalized() * 0.6f); Check($"at the tent: \"{_hud.Offered}\"", _hud.Offered == Word("sleep.key")); Until(22); await Run(0.1f); await Save("tent");
        await Once(new Intent { Use = true }); Check("the page of the bed opens", _bedPage is not null); if (_bedPage is null) return 1; foreach (var r in _bedPage.Rows) GD.Print($"     {r}"); Check("it fits", Fits(_bedPage)); await Save("page"); Check("both hours can be chosen", _bedPage.Choices.Values.All(b => !b.Disabled)); Hit(_bedPage.Shut); await Frame(); Check("getting up again costs nothing", _bedPage is null && life.SleptMinutes == 0);
        Tired(); var (age, minutes, coin, xp) = (_world.Age, life.WorldMinutes, own.Coin, life.XpEarned); await Once(new Intent { Use = true }); await Sleeps("morning"); var stats = LifeEngine.Derive(life);
        Check($"it is {SleepScreen.Clock(Hour())}, eight hours later: \"{_hud.Noticed}\"", At(6) && _night is null && _hud.Noticed == Word("sleep.woke", SleepScreen.Clock(Hour())) && Math.Abs(_world.Slept / Day() - 8 / 24.0) < 0.01); Check($"health {life.Hp:0} of {stats.MaxHp:0}, Core {life.Motes:0} of {stats.MaxMotes:0}", life.Hp >= stats.MaxHp - 1 && life.Motes >= stats.MaxMotes - 1);
        Check($"nothing else has moved on: {(_world.Age - age):0} s of the world, {life.WorldMinutes - minutes:0.0} minutes of the life", _world.Age - age < 30 && life.WorldMinutes - minutes < 0.6 && own.Coin == coin && life.XpEarned == xp);
        await Run(0.2f); await Once(new Intent { Use = true }); Check($"not again at once: \"{_bedPage?.Told}\"", _bedPage is { } again && again.Told == Word("sleep.no.toosoon", "20") && again.Choices.Values.All(b => b.Disabled)); if (_bedPage is not null) await Save("too-soon"); CloseBed();
        _raidOver = 999; var hour = Hour(); await Back(); Check($"a save keeps the hour: {SleepScreen.Clock(Hour())}, {_world.Slept / 60:0.0} minutes slept", Math.Abs(Hour() - hour) < 0.1 && Math.Abs(_world.Slept - life.SleptMinutes * 60) < 0.01 && life.SleptMinutes > 0);

        // ---- with an enemy near ----
        Rested(); Quiet(); var wolf = _creatures.Where(c => c.Room < 0 && c.Foe.Alive && c.Hostile).MinBy(c => c.Position.DistanceTo(_player.Position)); Check($"the nearest enemy is {_fight.AroundBed!().Enemy:0} m away: {_fight.MaySleep(SleepPlace.Camp)}", _fight.MaySleep(SleepPlace.Camp) == SleepUse.Done);
        if (wolf is not null) { var was = wolf.Position; var by = _player.Position + new Vector3(30, 0, 0); wolf.MoveTo(_world.On(by.X, by.Z)); Check($"a {wolf.Kind.Id} at {_fight.AroundBed!().Enemy:0} m: {_fight.MaySleep(SleepPlace.Camp)}", _fight.MaySleep(SleepPlace.Camp) == SleepUse.EnemyNear); wolf.Provoke(); Check($"and one that has noticed the player: {_fight.MaySleep(SleepPlace.Camp)}", _fight.MaySleep(SleepPlace.Camp) is SleepUse.Noticed or SleepUse.EnemyNear or SleepUse.Fighting); wolf.MoveTo(was); Quiet(); } else Check("an enemy to try it with", false);

        // ---- in one's own house ----
        var room = new List<Vector2>(); for (var x = -600; x <= 600; x += 40) for (var z = -600; z <= 900; z += 40) if (Ground.Claim(new(x, z)) == NoGround.None && WhyNot(TheClaim, new(x, z)) is null) room.Add(new(x, z)); own.Goods["claim_stone"] = 1; var spot = room.MinBy(p => p.DistanceTo(Land.Town)); BuildFrom("claim_stone"); await There(spot - new Vector2(-Aside, 3)); await Once(new Intent { Attack = true });
        if (_fight.Home is not { } home) { Check($"the ground is claimed: \"{_hud.Offered}\"", false); return 1; }
        home.Buildings.Add(new Building { Id = "house", At = home.Stone + new System.Numerics.Vector2(8, 0), Turn = 0, Owner = home.Founder }); ShowHomes(); await Run(0.2f); var house = _fight.House; Check("a house stands", house is not null); if (house is null) return 1;
        var bed = BedAt(house); await There(Flat(bed) + new Vector2(-1.1f, 0.3f)); await Run(0.3f); Check($"at its bed: \"{_hud.Offered}\"", _hud.Offered == Word("sleep.key")); await Save("house"); await Once(new Intent { Use = true }); Check($"the page: {string.Join(" / ", _bedPage?.Rows ?? [])}", _bedPage?.Rows[0] == Word("sleep.title.house")); await Sleeps("dusk"); Check($"it is {SleepScreen.Clock(Hour())}", At(18.5));
        CloseBed(); await There(Flat(ChestAt(house)) + new Vector2(0.4f, 0.4f)); await Run(0.2f); Check($"the chest is still the chest: \"{_hud.Offered}\"", _hud.Offered == Word("home.chest"));

        // ---- at the inn, and the bell ----
        var keeper = _folk.All.First(p => p.Def.Role == "innkeeper" && p.Def.Home == People.TownHome); async Task Inn() { var by = keeper.At(Hour()).At; await There(by + (Land.Town - by).Normalized() * 1.4f); OpenTalk(keeper); await Run(0.3f); }
        Rested(); Until(23); await Inn(); Check($"{keeper.Called} has a bed: \"{_talk?.Choices.GetValueOrDefault("bed")?.Text}\"", _talk?.Choices.ContainsKey("bed") == true); if (_talk is null) return 1; Check("the talk fits", Fits(_talk)); await Save("inn"); own.Coin = 4; Hit(_talk.Choices["bed"]); await Frame(); Check($"four coin are too few: \"{_bedPage?.Told}\"", _talk is null && _bedPage?.Told == Word("sleep.no.toopoor")); CloseBed();
        own.Coin = 12; await Inn(); Hit(_talk!.Choices["bed"]); await Frame(); foreach (var r in _bedPage!.Rows) GD.Print($"     {r}"); await Save("inn-page"); await Sleeps("morning"); Check($"it cost {12 - own.Coin} coin, and it is {SleepScreen.Clock(Hour())}", own.Coin == 7 && At(6)); Check("the people are where the morning has them", _folk.Own.Where(p => p.Led is null && !p.Away && p.Visible).All(p => Flat(p.Position).DistanceTo(p.At(Hour()).At) < 1.5f));
        for (var i = 0; i < 24 * 12 && !(Raids.On(_content, _world.Seed, People.TownHome, RaidDay) && Raids.BellHour(_content, _world.Seed, RaidDay) - Hour() is > 2 and < 3.1); i++) _world.Age += Day() / 24; var rings = Raids.BellHour(_content, _world.Seed, RaidDay); var on = RaidDay; _raidOver = on - 1; life.Quests.Held.Clear(); _bellRungOn = -1;
        Rested(); await Inn(); GD.Print($"     day {RaidDay}, {SleepScreen.Clock(Hour())}, the bell rings at {SleepScreen.Clock(rings)}"); Hit(_talk!.Choices["bed"]); await Frame(); await Sleeps("morning"); Check($"the bell wakes the player at {SleepScreen.Clock(Hour())}: \"{_hud.Noticed}\"", At(rings) && RaidDay == on && _bellRungOn == on); await Save("bell"); Rested(); Check($"and nobody lies down again: {_fight.MaySleep(SleepPlace.Inn, People.TownHome)}", _fight.MaySleep(SleepPlace.Inn, People.TownHome) == SleepUse.Bell);
        // The same day, far from the town: it goes by.
        await There(Flat(tent)); _bellRungOn = -1; _raidOver = on - 1; _world.Age -= 2 / 24.0 * Day(); own.Goods["oak"] = 2; await There(Level(new(260, 260))); BuildFrom("oak"); await Run(0.1f); await Once(new Intent { Use = true }, 5.3f); if (_fight.Camp is null) { Check($"a camp far off: \"{_hud.Offered}\"", false); return 1; }
        var hears = Hears(); Rested(); Quiet(); Check($"out there nobody hears it ({hears ?? "no town"})", hears is null); var use = LieDown(SleepPlace.Camp, WakeAt.Morning, null); await Run(5.4f); Check($"{use}: it is {SleepScreen.Clock(Hour())} on day {RaidDay}, and the raid of day {on} is {(_raidOver >= on ? "over" : "still to come")}", use == SleepUse.Done && At(6) && (_raidOver >= on) == (RaidDay > on));

        // ---- the Wanderer's Oath ----
        Rested(); Quiet(); await There(Flat(_world.Shrines[0]) + new Vector2(0, 3.2f), Mathf.Pi); OpenOaths(); await Frame(); if (_vowing is null) { Check("the page of oaths opens", false); return 1; } Check($"without a foe: {_vowing.Rows.Find(r => r.StartsWith(OathWords.Name(_content, "vengeance_oath")))}", !_vowing.Choices.Keys.Any(k => k.StartsWith("vengeance_oath")) && _vowing.Rows.Any(r => r.Contains(Word("oath.refused.no_foe", 5)))); Check("it fits", Fits(_vowing)); CloseOaths();
        var foes = _content.Creatures.Values.Where(c => c.Tier is "champion").Select(c => c.Id).ToList(); foreach (var id in foes) life.AddDistinct(Counters.BossesMet, id); foes = [.. life.Vows.Foes("vengeance_oath")]; GD.Print($"     it could name {string.Join(", ", foes)}"); OpenOaths(); await Frame(); var page = _vowing!; Check("each of them has a button", foes.Count > 0 && foes.All(f => page.Choices.ContainsKey($"vengeance_oath:{f}"))); await Save("foes");
        Hit(page.Choices["wanderers_oath"]); await Frame(); Hit(page.Choices["wanderers_oath"]); await Frame(); Hit(page.Choices[$"vengeance_oath:{foes[0]}"]); await Frame(); await Save("sure"); Hit(page.Choices["vengeance_oath"]); await Frame(); Check($"both are sworn: {string.Join(", ", life.Vows.Named)}", life.Vows.Named.SequenceEqual(["wanderers_oath", $"vengeance_oath:{foes[0]}"])); foreach (var r in page.Rows.Take(2)) GD.Print($"     {r}"); Check("it fits", Fits(page)); await Save("sworn"); CloseOaths();
        Until(22); var there = _fight.Camp!; await There(new Vector2(there.At.X, there.At.Y) + new Vector2(0.4f, 0)); OpenBed(SleepPlace.Camp, null); await Frame(); Check($"the page warns: {string.Join(" / ", _bedPage!.Rows)}", _bedPage.Rows.Count(r => r.Contains(OathWords.Name(_content, "wanderers_oath")) || r.Contains(OathWords.Name(_content, "vengeance_oath"))) == 2); await Save("oaths-warn");
        Hit(_bedPage.Choices["morning"]); await Frame(); Check($"the first press is held back: \"{_bedPage?.Told}\"", _bedPage is not null && _night is null && life.Vows.Kept.Count() == 2); Check("it fits", Fits(_bedPage!)); await Save("held-back"); await Sleeps("morning"); Check($"the second breaks both, and it is {SleepScreen.Clock(Hour())}", !life.Vows.Any && life.Oathbreaker && At(6));

        // ---- a body that never sleeps ----
        var was_ = _race; _race = "skeleton"; BeginLife(Holding(null)); _race = was_; await Frame(); await Run(0.3f); Mine(); own.Goods["oak"] = 2; await There(Level(new(3, 40))); BuildFrom("oak"); await Run(0.1f); await Once(new Intent { Use = true }, 5.3f); OpenBed(SleepPlace.Camp, null); await Frame(); Check($"it waits: {string.Join(" / ", _bedPage?.Rows ?? [])}", _bedPage?.Choices["morning"].Text.StartsWith(Word("sleep.morning.wait")) == true); await Save("waits"); await Sleeps("morning"); Check($"\"{_hud.Noticed}\"", At(6) && _hud.Noticed == Word("sleep.waited", SleepScreen.Clock(Hour())));
        Check("and the oaths about sleep aren't for it", life.Vows.CanSwear("wanderers_oath", false) == OathRefusal.CostsNothing);
        GD.Print(bad == 0 ? "All of the sleep works." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
