using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--attacks": attacks people of the town, is fined and chased for it, hears last words, meets who comes after, and is hunted for a bounty, in the open and at the gate. "--attack-shots=FOLDER" saves pictures of it too; "--only=NAME,NAME" for some parts: talk, runs, fine, alarm, death, saving, raid, gate, patrol, beast, away.</summary>
public partial class Main
{
    private bool _tryAttacks;
    private string? _attackShots;

    private async void TryAttacks() { try { Closing.Quit(GetTree(), await PlayAttacks()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayAttacks()
    {
        const float beat = 1 / 60f; var bad = 0; var shots = _attackShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        Person Who(string id) => _folk.All.First(p => p.Def.Id == id);
        Creature? As(string id) => Turned.FirstOrDefault(c => c.Foe.Person == id);
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        void By(Vector2 at, float off) { for (var i = 0; i < 16; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 16) * off; if (i < 15 && (!_world.Free(p, 0.5f) || _folk.All.Any(o => o.Visible && Flat(o.Position).DistanceTo(p) < 1))) continue; var land = _world.On(p.X, p.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); return; } }
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {Can()}", false); }
        string Can() => string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? []);
        void Calm() { foreach (var c in _creatures) if (c.Foe.Person is null && !c.Foe.Patrol && !c.Foe.Raids) { c.Forget(); if (c.Room < 0) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 420)); } }
        async Task Shot(string name)
        {
            if (shots is null) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        async Task Talk(string id) { var p = Who(id); await Run(beat); By(p.Led is { } led ? Flat(led) : p.At(_world.Sky.Hour).At, 1.4f); await Run(0.2f); await Once(new Intent { Use = true }); if (_talk?.Who.Id != id) GD.Print($"    peace {_fight.AtPeace}, may {MayEvolve}, travel {_travel}, attacking {_player.Attacking}, lift {_player.Lift}, talk {_talk?.Who.Id}, angry {string.Join(", ", _creatures.Where(c => c.Angry).Select(c => c.Kind.Id + c.Position))}"); if (_talk?.Who.Id != id) Check($"{p.Called} can be talked to, not {_talk?.Who.Id ?? _hud.Offered ?? "nobody"}", false); }
        async Task Attack(string id) { await Talk(id); Press("attack"); Press("yes"); await Run(beat * 2); }
        double With(string faction = Reputation.TownRuler) => Reputation.Of(_fight.Life, faction);
        void Stands(double at) { foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = at }; }
        void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        async Task Fresh(double hour = 12, double standing = 0) { if (_talk is not null) CloseTalk(); if (_bag is not null) CloseBag(); CloseFallen(); _race = "human"; BeginLife(Holding(null)); await Frame(); Hour(hour); await Run(0.2f); Calm(); _fight.Life.Belongings!.Coin = 500; Stands(standing); }
        void Days(double n) => _fight.Life.ClockMinutes += n * _content.Config.Spec.Time.InGameDayRealMinutes;
        // Swing until so many blows have landed, always from close by and with the player's health kept up.
        async Task Hit(Creature c, int blows)
        {
            for (var tries = 0; blows > 0 && c.Foe.Alive && tries < 200 && _talk is null; tries++)
            {
                var had = c.Foe.Hp; if (Flat(c.Position).DistanceTo(Flat(_player.Position)) > 2) { var at = c.Position - c.Facing * 1.3f; _player.Place(at with { Y = _world.Floor(_world.On(at.X, at.Z) + Vector3.Up * 0.5f) }, 0); } _player.Yaw = Mathf.Atan2(c.Position.X - _player.Position.X, c.Position.Z - _player.Position.Z); Heal();
                await Once(new Intent { Attack = true }); await Run(0.7f, until: () => c.Foe.Hp < had - 0.5 || _talk is not null); if (c.Foe.Hp < had - 0.5) blows--;
            }
        }
        async Task Kill(Creature c) { while (c.Foe.Alive && _talk is null) { c.Foe.Hp = Math.Min(c.Foe.Hp, c.Foe.MaxHp * 0.3); await Hit(c, 1); } }
        bool Part(string name) => only is null || only.Contains(name);
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); _away = 0; await Frame(); await Frame();

        if (Part("talk"))
        {
            await Fresh(); await Talk("cob_penny"); await Run(0.3f); Check($"the last choice is to attack: {string.Join(", ", _talk!.Choices.Keys)}", _talk.Choices.Keys.Last() == "attack" && !_talk.Choices["attack"].HasFocus()); await Shot("talk");
            Press("attack"); await Run(0.4f); Check($"it asks once more: {_talk.Says}", string.Join(", ", _talk.Choices.Keys) == "no, yes" && _talk.Choices["no"].HasFocus()); Check($"every word fits: {string.Join(" | ", Ui.Spilling(_talk))}", Ui.Spilling(_talk).Count == 0); await Shot("sure");
            _talk.Close(); Check("one step back is the talk", _talk is not null && _talk.Choices.ContainsKey("chat")); Press("attack"); Press("no"); Check("and so is No", _talk!.Choices.ContainsKey("chat") && _fight.AtPeace && With() == 0); _talk.Close(); await Run(0.2f);
            foreach (var id in (string[])["tibb_millard", "edmund_loam", "aldous_finch"]) { await Talk(id); Check($"nobody attacks {id}", _talk is not null && !_talk.Choices.ContainsKey("attack")); if (_talk is not null) CloseTalk(); await Run(0.1f); }
            _fight.Life.VowKeeper = true; await Talk("cob_penny"); Check("nor does anybody who keeps the vow", !_talk!.Choices.ContainsKey("attack")); CloseTalk(); _fight.Life.VowKeeper = false; Hour(12.2); await Talk("tamsin_rook"); Check("nor beside the shrine", !_talk!.Choices.ContainsKey("attack")); CloseTalk();
        }

        if (Part("runs"))
        {
            await Fresh(); await Attack("posy_millard"); var posy = As("posy_millard"); Check($"she runs: {posy?.Runs}", posy is { Runs: true } && !Who("posy_millard").Visible && With() == 0); if (posy is null) return 1; await Shot("runs");
            var from = posy.Position; await Run(1.5f); Check($"{from.DistanceTo(posy.Position):0.0} m in a second and a half", from.DistanceTo(posy.Position) > 5); await Hit(posy, 1); await Run(0.1f); Check($"the first blow costs {With():0.#} if anybody saw it, or nothing yet", With() is -5 or 0 && !_fight.Alarmed);
            var far = _player.Position; await Run(40, until: () => As("posy_millard") is null || _talk is not null); Check($"she got to a guard, or the player lost her: standing {With():0.#}, fine {_fight.Fine}", With() == -5 && _fight.Life.Wrongs.Count == 1); if (_talk is not null) { Press("pay"); await Run(0.2f); } var who = Who("posy_millard");
            Check($"and is herself again, {who.Position.DistanceTo(far):0} m away", !who.Away && who.Led is not null); await Run(0.3f); if (_talk is not null) { Press("pay"); await Run(0.2f); } await Run(90, until: () => who.Led is null); Check("and walks back to her day", who.Led is null && who.Position.DistanceTo(_world.On(who.At(_world.Sky.Hour).At.X, who.At(_world.Sky.Hour).At.Y)) < 2);
            await Run(3); await Talk("posy_millard"); Check($"she remembers: {_talk?.Says}", _talk!.Says == _hud.Word("talk.hello.struck") && People.Feels(_fight.Life, who.Def) == Feeling.Stranger || _talk.Says.Length > 0 && People.Regard(_fight.Life, who.Def) == -10); CloseTalk();
            // A farmer far from any guard is out of sight before anybody hears him, and tells it all the same.
            await Fresh(); await Attack("percival_stook"); var stook = As("percival_stook")!; await Hit(stook, 1); Check($"nobody saw it: {With():0.#}", With() == 0 && !_fight.Alarmed); await Run(40, until: () => As("percival_stook") is null); Check($"he tells it: standing {With():0.#}, fine {_fight.Fine}", With() == -5 && _fight.Fine == 50 && !_fight.InFight);
        }

        if (Part("fine"))
        {
            await Fresh(); var maud = Who("maud_kersey"); await Talk("florian_dell"); CloseTalk(); maud.Led = _player.Position + new Vector3(4, 0, 3); await Run(0.1f); await Attack("florian_dell"); var florian = As("florian_dell")!; await Hit(florian, 1); await Run(0.6f, until: () => _talk is not null); await Run(0.3f);
            Check($"a guard asks in the middle of it: {_talk?.Says} ({Can()}), fine {_fight.Fine}", Can() == "pay, outside, on" && _fight.Fine == 50 && Ui.Spilling(_talk!).Count == 0); Check("and can be seen asking", InPicture(maud.Head)); await Shot("fine"); if (_talk is null) return 1; var coin = _fight.Life.Belongings!.Coin; Press("pay"); await Run(0.2f);
            Check($"paid {coin - _fight.Life.Belongings.Coin}, and it is over: standing {With():0.#}", coin - _fight.Life.Belongings.Coin == 50 && As("florian_dell") is null && With() == -2.5); await Run(1); Check($"no fight goes on: {_fight.InFight}", !_fight.InFight && !_fight.Alarmed && Who("florian_dell").Visible);
            await Fresh(); await Talk("florian_dell"); CloseTalk(); maud.Led = _player.Position + new Vector3(4, 0, 3); await Run(0.1f); await Attack("florian_dell"); await Hit(As("florian_dell")!, 1); await Run(0.6f, until: () => _talk is not null); Press("outside"); await Run(0.5f); Check("or out of the gate", !World.InTown(_player.Position) && !Reputation.TownOpen(_fight.Life) && As("florian_dell") is null); maud.Led = null;
        }

        if (Part("alarm"))
        {
            await Fresh(); Stand(_world.On(Land.Town.X + 52, Land.Town.Y), 0); await Run(0.2f); await Attack("florian_dell"); var florian = As("florian_dell")!; await Hit(florian, 1); await Run(0.6f, until: () => _talk is not null); if (_talk is not null) Press("on"); else await Hit(florian, 1); await Run(0.1f);
            Check($"the second blow brings the guards: {_fight.Alarmed}", _fight.Alarmed && !Reputation.TownOpen(_fight.Life)); await Run(12, () => { Heal(); return new Intent(); }, () => As("maud_kersey") is not null); var maud = As("maud_kersey"); Check($"she runs up and fights: {maud?.Position.DistanceTo(_player.Position):0.0} m", maud is not null); await Shot("alarm");
            var struck = false; await Run(8, () => { struck |= _fight.Life.Hp < LifeEngine.Derive(_fight.Life).MaxHp * 0.98; Heal(); return new Intent(); }, () => struck); Check("she strikes", struck); var had = _fight.Life.Hp; await Run(12, Heal2); Check("it goes on as long as the player stays", _fight.Alarmed);
            Stand(_world.On(Land.Town.X + 140, Land.Town.Y - 20), 0); await Run(1); Check("sixty meters away it is over", !_fight.Alarmed && !Turned.Any() && !Reputation.TownOpen(_fight.Life)); Days(1.01); Check("a day later the gate is open", Reputation.TownOpen(_fight.Life));
            Intent Heal2() { Heal(); return new Intent(); }
        }

        if (Part("death"))
        {
            await Fresh(); await Attack("hollis_furrow"); var hollis = As("hollis_furrow")!; await Kill(hollis); await Run(0.5f); Check($"he falls: cruelty {_fight.Life.Cruelty}, standing {With():0.#}", !hollis.Foe.Alive && _fight.Life.Cruelty == 5 && !Losses.Lives(_fight.Life, "hollis_furrow"));
            await Run(6, until: () => !_fight.InFight); By(Flat(hollis.Position), 1.4f); await Run(0.2f); Check($"he has something to say: {_hud.Offered}", _hud.Offered == Ui.Word(_content, "dying.key", Who("hollis_furrow").Called)); await Shot("dying"); await Once(new Intent { Use = true }); await Run(0.2f); await Shot("words"); Check("it is heard once", _hud.Offered != Ui.Word(_content, "dying.key", Who("hollis_furrow").Called) && _fight.CarriesWordsFor(Who("greta_furrow").Def) == "hollis_furrow");
            await Run(66); Check("then he is gone", !Turned.Any() && !Who("hollis_furrow").Visible); Calm(); await Talk("greta_furrow"); Check($"his wife can be told: {_talk?.Says} ({Can()})", _talk!.Choices.ContainsKey("words")); Press("words"); Check($"but it is no good deed: {_talk.Says}", _fight.Life.Counter(Counters.LastWordsTold) == 0); CloseTalk();
            Days(3.01); await Run(0.2f); var next = Who("hollis_furrow"); Check($"three days later there is a new farmer: {next.Called}", next.Def.Came == 1 && Losses.Lives(_fight.Life, "hollis_furrow")); await Shot("newcomer"); await Talk("hollis_furrow"); Check($"who says: {_talk?.Says} ({Can()})", _talk!.Says == People.Words(_content, next.Def, "hello") && _talk.Choices.ContainsKey("chat")); await Run(0.4f); await Shot("newcomer-talk"); CloseTalk();
            // The stall outside the gate goes on without its trader.
            _fight.Dies(Who("nan_sedge").Def, true, []); await Run(0.2f); By(GateStall, 1.5f); await Run(0.2f); Check($"somebody minds her stall: {_hud.Offered}", _hud.Offered == _hud.Word("trade")); await Once(new Intent { Use = true }); Check("and sells", _bag is not null && _bag.Refused is null); CloseBag(); Hour(6.5); Days(0.8); await Run(0.2f); Check($"the next morning there is a new trader: {Who("nan_sedge").Called}", Who("nan_sedge").Def.Came == 1);
            await Fresh(); Check("a new life finds everybody as they were", _folk.All.All(p => p.Def.Came == 0));
        }

        if (Part("saving"))
        {
            await Fresh(); Stand(_world.On(Land.Town.X + 52, Land.Town.Y), 0); await Run(0.2f); await Attack("florian_dell"); await Hit(As("florian_dell")!, 1); await Run(0.6f, until: () => _talk is not null); if (_talk is not null) Press("on"); else await Hit(As("florian_dell")!, 1); await Run(12, () => { Heal(); return new Intent(); }, () => As("maud_kersey") is not null); await Run(1);
            await Same("a fight with a guard"); Check("the guards still know", _fight.Alarmed && As("maud_kersey") is { Angry: true }); Stand(_world.On(Land.Town.X + 140, Land.Town.Y - 20), 0); await Run(1); Check($"and it can end: {string.Join(", ", Turned.Select(c => $"{c.Named} angry {c.Angry} {c.Position.DistanceTo(_player.Position):0} m"))}", !Turned.Any());
            await Fresh(); await Attack("hollis_furrow"); await Kill(As("hollis_furrow")!); await Run(8); await Same("a man who is dying"); By(Flat(As("hollis_furrow")!.Position), 1.4f); await Run(0.2f); Check($"he can still be heard: {_hud.Offered}", _hud.Offered == Ui.Word(_content, "dying.key", Who("hollis_furrow").Called));
            Days(3.01); await Run(0.2f); await Same("a newcomer"); Check($"{Who("hollis_furrow").Called} is still here", Who("hollis_furrow").Def.Came == 1);
            await Hunted(-72, new(-60, 60)); await Run(6); await Same("a patrol");
            async Task Same(string what)
            {
                var saved = SavedGame.Read(_content, Now().Write(_content)); var before = Told(); var parts = Now(); var there = _creatures.Count; var age = _world.Age; PickUpFrom(saved); for (var i = 0; i < 12 && _resuming is not null; i++) await Frame(); _world.Age = age; var after = Told();   // the sky goes on by a frame
                var again = Now();
                foreach (var (k, bytes) in parts.Parts) if (k == "play" && !bytes.SequenceEqual(again.Parts[k])) GD.Print($"    {k} differs from byte {Enumerable.Range(0, Math.Min(bytes.Length, again.Parts[k].Length)).FirstOrDefault(i => bytes[i] != again.Parts[k][i], -1)} of {bytes.Length} and {again.Parts[k].Length}"); Check($"{what} comes back as it was: {before}, then {after}", before == after && _creatures.Count == there); await Run(0.2f, () => new Intent { Move = _player.Facing });   // the world waits for the first step
            }
        }

        if (Part("raid"))
        {
            // Two guards are dead, then all four. The raid ends all the same.
            foreach (var many in (int[])[2, 4])
            {
                await Fresh(9); foreach (var id in RaidRules.Guards.Take(many)) _fight.Dies(Who(id).Def, false, []); var day = Enumerable.Range(0, 20).First(d => Raids.On(_content, d) && !Raids.ByAChampion(_content, d)); _world.Age = WorldClock.AgeAt(_world.Days, Raids.Hour(_content, _world.Seed, day) - 0.4) + day * _world.Days.DayMinutes * 60; _bellRungOn = _raidOver = -1; Days(day);
                foreach (var id in RaidRules.Guards.Take(many)) if (Losses.Lives(_fight.Life, id)) _fight.Dies(Who(id).Def, false, []); By(Posts[1] + new Vector2(0, 16), 1); await Run(60, until: () => _fight.Life.Quests.Raid is not null); var raid = _fight.Life.Quests.Raid; Check($"a raid comes with {4 - many} guards there: {raid is not null}", raid is not null && raid.Guards.Count(g => g < 0) == many); if (raid is null) continue;
                var t = _fight.Time; await Run(420, () => { Heal(); return new Intent(); }, () => _fight.Life.Quests.Raid is null); Check($"and ends after {_fight.Time - t:0} s", _fight.Life.Quests.Raid is null);
            }
        }

        if (Part("gate"))
        {
            // The Hunted can walk up to the trader from the south road, take one task, and leave again.
            await Fresh(12, -65); var nan = Who("nan_sedge"); var road = _world.On(GateStall.X, GateStall.Y - 45); Stand(road, 0); await Run(0.2f); var full = _fight.Life.Hp; var guards = 0;
            async Task Go(Vector2 to, float near) => await Run(30, () => { guards = Math.Max(guards, Turned.Count()); var way = new Vector3(to.X - _player.Position.X, 0, to.Y - _player.Position.Z); return new Intent { Move = way.Normalized() }; }, () => Flat(_player.Position).DistanceTo(to) < near);
            var spot = nan.At(_world.Sky.Hour).At; await Go(spot, 1.6f); await Run(1); Check($"at the stall, {Flat(_player.Position).DistanceTo(spot):0.0} m from her: nobody attacked, {guards} guards came", guards == 0 && !_fight.InFight && Flat(_player.Position).DistanceTo(spot) < 2); await Once(new Intent { Use = true }); await Run(0.3f); Check($"she says: {_talk?.Says} ({Can()})", _talk?.Who == nan.Def && _talk.Says == _hud.Word("talk.refused.hunted") && !_talk.Choices.ContainsKey("trade") && _talk.Choices.ContainsKey("tasks")); await Shot("hunted-trader");
            if (_talk is not null) Press("tasks"); await Run(0.2f); var may = _fight.Life.Quests.Board.Select(id => _content.Quests.ById[id]).Where(q => Quests.MayTake(_fight.Life, q) == QuestUse.Done).ToList(); Check($"one of {may.Count} tasks: {string.Join(", ", may.Select(q => q.Id))}", _quests is not null && may.Count > 0); if (may.Count > 0) { Check("taken", _fight.Take(may[0], false) == QuestUse.Done); Check("and then no other that day", _fight.Life.Quests.Board.All(id => Quests.MayTake(_fight.Life, _content.Quests.ById[id]) != QuestUse.Done)); } CloseQuests();
            await Run(20); Check("nobody comes while they stand there", !Turned.Any()); await Go(Flat(road), 1.5f); Check($"and away again, with {_fight.Life.Hp:0} of {full:0} health", guards == 0 && !_fight.InFight && !_fight.Fallen);
            var jory = Who("jory_latch"); Stand(_world.On(Land.Town.X - 3, Land.Town.Y - 71), 0); await Run(0.3f); Check($"but {Flat(_player.Position).DistanceTo(Flat(jory.Position)):0} m from a guard they come", Turned.Any(c => c.Angry)); await Run(2.5f, () => { Heal(); return new Intent(); }); await Shot("hunted-gate"); Stand(road, 0); await Run(1); Stand(_world.On(road.X, road.Z - 40), 0); await Run(6, () => { Heal(); return new Intent(); }); Check("and lose them on the road", !Turned.Any(c => c.Angry));
        }

        if (Part("patrol"))
        {
            foreach (var (at, soldiers, led) in new[] { (-65.0, 2, false), (-72, 3, false), (-85, 4, false), (-95, 3, true) }) { await Hunted(at, new(-60, 60)); Check($"at {at}: {string.Join(", ", Hunters.Select(c => c.Kind.Id))}, {Hunters.Min(c => c.Position.DistanceTo(_player.Position)):0} m off", Hunters.Count() == soldiers + (led ? 1 : 0) && Hunters.Any(c => c.Kind == Kind.Leader) == led && Hunters.All(c => c.Position.DistanceTo(_player.Position) > 50)); }
            GD.Print($"    {PatrolNote()}"); await Shot("patrol-comes"); await Run(20, () => { Heal(); return new Intent(); }, () => Hunters.Any(c => c.Angry)); Check($"they find the player: {PatrolNote()}", Hunters.Any(c => c.Angry)); await Run(4, () => { Heal(); return new Intent(); }); await Shot("patrol");
            // Far away they look for a minute and a half, and then give up.
            Stand(_world.On(-150, 0), 0); await Run(12); Check($"they lose the player: {PatrolNote()}", _fight.Life.Patrol is not null && !Hunters.Any(c => c.Angry)); await Shot("patrol-looks"); await Run(100, until: () => _fight.Life.Patrol is null); Check("and give up", _fight.Life.Patrol is null && !Hunters.Any()); await Run(30); Check("no more of them come that day", _fight.Life.Patrol is null);
            // Struck down one after another.
            await Hunted(-65, new(-60, 60)); var xp = _fight.Life.XpEarned; var two = Hunters.ToList(); await Run(20, () => { Heal(); return new Intent(); }, () => two.Exists(c => c.Angry)); foreach (var c in two) { while (c.Foe.Fights) { c.Foe.Hp = Math.Min(c.Foe.Hp, c.Foe.MaxHp * 0.3); await Hit(c, 1); } if (c.Yields) { By(Flat(c.Position), 1.6f); await Once(new Intent { Use = true }); } } await Run(12, until: () => _fight.Life.Patrol is null); Check($"beaten: {_fight.Life.XpEarned - xp:0} experience, standing {With():0.#}", _fight.Life.Patrol is null && _fight.Life.XpEarned > xp && With() == -65);
            // The town and its stall end it, and so does falling, which pays the bounty.
            await Hunted(-65, new(-60, 60)); Stand(_world.On(Land.Town.X, Land.Town.Y - 60), 0); await Run(0.2f); Check("nobody follows into the town", _fight.Life.Patrol is null); await Hunted(-85, new(-60, 60)); await Run(60, () => { _fight.Life.Hp = Math.Min(_fight.Life.Hp, 3); return new Intent(); }, () => _fight.Fallen); await Run(0.3f); Check($"fallen, and paid: {With():0.#}", _fight.Fallen && With() == -59 && _fight.Life.Patrol is null); await Shot("paid"); await Fresh();
            await Fresh(12, -65); Stand(_world.On(-60, 60), 0); await Run(2); Check("a young life is left alone", _fight.Life.Patrol is null);
        }
        if (Part("beast"))
        {
            // A companion leaves the one the player attacks alone, bites the guards who come for it, and is some help against a patrol.
            await Fresh(); StartWith(1); var boar = _beasts.Single(); Stand(_world.On(Land.Town.X + 52, Land.Town.Y), 0); await Run(1); await Attack("florian_dell"); var florian = As("florian_dell")!; await Hit(florian, 1); await Run(0.6f, until: () => _talk is not null); var defied = _talk is not null; if (defied) { Press("on"); await Run(0.2f); }
            var had = florian.Foe.Hp; await Run(5, () => { Heal(); return new Intent(); }); Check($"the boar leaves the tailor alone: {had:0} and {florian.Foe.Hp:0} health", florian.Foe.Hp >= had - 0.5 && _fight.Alarmed == defied);
            await Hit(florian, 1); await Run(15, () => { Heal(); return new Intent(); }, () => As("maud_kersey") is { Angry: true } m && m.Foe.Hp < m.Foe.MaxHp - 0.5); var maud = As("maud_kersey"); Check($"but not the guard: {maud?.Foe.Hp:0} of {maud?.Foe.MaxHp:0} health", _fight.Alarmed && maud is not null && maud.Foe.Hp < maud.Foe.MaxHp - 0.5);
            await Hunted(-65, new(-60, 60)); StartWith(1); var two = Hunters.ToList(); var bitten = false; await Run(40, () => { Heal(); bitten |= two.Exists(c => c.Foe.Hp < c.Foe.MaxHp - 0.5); return new Intent(); }, () => bitten); Check("and it bites those who come for a bounty", bitten);
            Stand(_world.On(Land.Town.X, Land.Town.Y - 60), 0); await Run(1); Check($"in the town they are gone, and it is still there: {_beasts.Count}", _fight.Life.Patrol is null && _beasts.Count == 1);
        }
        // Whoever turns and runs when the message comes: a new Human without a skill for it, from places all over the open land. "--tries=N" for more of them, "--from=N" to begin with another place, and "--late" for somebody who only runs once they come for them.
        if (Part("away"))
        {
            int Of(string name, int usual) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(name)) is { } a ? int.Parse(a[name.Length..]) : usual; var tries = Of("--tries=", 6); var from = Of("--from=", 0); var late = OS.GetCmdlineUserArgs().Contains("--late");
            foreach (var (standing, many) in new[] { (-72.0, "three"), (-85, "four"), (-95, "a leader and three") })
            {
                int away = 0, seen = 0, fell = 0; var most = 0.0;
                for (var n = from; n < from + tries; n++)
                {
                    var luck = new Random(n * 7919 + 13); Vector2 at; do at = Land.Town + Vector2.FromAngle((float)luck.NextDouble() * Mathf.Tau) * (170 + 110 * (float)luck.NextDouble()); while (!_world.Free(at, 2) || _world.Water(_world.On(at.X, at.Y)) > -900 || World.Within(_world.On(at.X, at.Y)) != _world.On(at.X, at.Y));
                    await Hunted(standing, at, quiet: true); if (_fight.Life.Patrol is null) { GD.Print($"    {n}: nobody came"); continue; } if (late) await Run(60, until: () => Hunters.Any(c => c.Angry));
                    var sprints = true; var waysOff = 0f; var spotted = false; var took = 0f; var stuck = 0f; var last = _player.Position; var start = _world.Age;
                    await Run(400, () =>
                    {
                        // Away from the middle of them, round what stands in the way; the breath decides when to sprint.
                        var stamina = _fight.Effort.Stamina; if (stamina < 5) sprints = false; else if (stamina > 60) sprints = true; took += beat; var foes = Hunters.Where(c => c.Foe.Fights).ToList(); spotted |= foes.Exists(c => c.Angry); if (foes.Count == 0) return new Intent();
                        stuck = _player.Position.DistanceTo(last) < beat * 2 ? stuck + beat : 0; last = _player.Position; if (stuck > 0.3f) { waysOff += 0.9f; stuck = 0; } else waysOff = Mathf.MoveToward(waysOff, 0, beat * 0.4f);
                        var middle = foes.Aggregate(Vector3.Zero, (sum, c) => sum + c.Position) / foes.Count; var away = ((_player.Position - middle) with { Y = 0 }).Normalized(); var ahead = _player.Position + away * 8; if (World.Within(ahead) != ahead || _world.Water(_world.On(ahead.X, ahead.Z)) > -900) waysOff = Math.Max(waysOff, 1.2f);
                        return new Intent { Move = away.Rotated(Vector3.Up, waysOff), Sprint = sprints };
                    }, () => _fight.Life.Patrol is null || _fight.Fallen);
                    if (_fight.Fallen) fell++; else if (_fight.Life.Patrol is null) away++; if (spotted) seen++; most = Math.Max(most, took); GD.Print($"    {n}: {(_fight.Fallen ? "fell" : _fight.Life.Patrol is null ? "got away" : "still hunted")} after {took:0} s, {(spotted ? "seen" : "never seen")}, {_fight.Life.Hp / LifeEngine.Derive(_fight.Life).MaxHp:P0} health left");
                }
                Check($"{many}: {away} of {tries} got away, {fell} fell, {seen} were seen, the longest took {most:0} s", away >= tries * 0.8);
            }
        }
        GD.Print(bad == 0 ? "All attacks work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;

        // A life old enough, on a day and at an hour when they come, somewhere in the open.
        async Task Hunted(double standing, Vector2 at, bool quiet = false) { await Fresh(20.5, standing); Days(6); Stand(_world.On(at.X, at.Y), 0); await Run(3, until: () => _fight.Life.Patrol is not null); Calm(); if (!quiet) Check($"a patrol comes at {standing}", _fight.Life.Patrol is not null); }
    }
}
