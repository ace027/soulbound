using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--quests": goes every way of every quest in the real world, once with each ending, and stands at the gate for three raids. "--quest-shots=FOLDER" saves pictures as well; "--only=ID,ID" for some quests, "raids" for the raids, "work" and "hiding" for raids beside the crafting places and with potions, "beasts" for a raid and a road with a tamed companion, or "pages" for the board and the bag.</summary>
public partial class Main
{
    private bool _tryQuests;
    private string? _questShots;

    private async void TryQuests() { try { Closing.Quit(GetTree(), await PlayQuests()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayQuests()
    {
        const float beat = 1 / 60f; var bad = 0; var shots = _questShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Shot(string name)
        {
            if (shots is null) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        Person Who(string id) => _folk.All.First(p => p.Def.Id == id);
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        void By(Vector2 at, float off) { for (var i = 0; i < 16; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 16) * off; if (i < 15 && (!_world.Free(p, 0.5f) || _folk.All.Any(o => o.Visible && Flat(o.Position).DistanceTo(p) < 1))) continue; var land = _world.On(p.X, p.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); return; } }
        async Task Beside(string id) { var p = Who(id); if (p.Led is null && p.At(_world.Sky.Hour).Indoors) Hour(12); await Run(beat); By(p.Led is { } led ? Flat(led) : p.At(_world.Sky.Hour).At, 1.4f); await Run(0.15f); }
        void Press(string id) { var from = _talk?.Choices ?? _quests?.Choices; if (from?.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", from?.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        void Calm() { foreach (var c in _creatures) if (c.Foe.ForQuest is null && !c.Foe.Raids) { c.Forget(); if (c.Room < 0) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 420)); } }
        async Task Talk(string id) { await Beside(id); await Once(new Intent { Use = true }); if (_talk?.Who.Id != id) { Why(); Check($"{id} talks, not {_talk?.Who.Id ?? _hud.Offered ?? "nobody"}", false); } }
        async Task Fresh(double hour = 12, string race = "human")
        {
            CloseAll(); CloseFallen(); _race = race; BeginLife(Holding(null)); await Frame(); Hour(hour); await Run(0.1f); Calm(); var life = _fight.Life; life.Belongings!.Coin = 200; life.Belongings.Goods["iron"] = 3; life.Belongings.Goods["bandage"] = 3;
            foreach (var f in _content.Factions.Factions) life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 30 };
        }
        void CloseAll() { if (_talk is not null) CloseTalk(); if (_quests is not null) CloseQuests(); if (_bag is not null) CloseBag(); }
        void Offer(string id) { _fight.Life.Quests.Board.Remove(id); _fight.Life.Quests.Board.Insert(0, id); }
        // Struck down, or struck until it gives up. The blows come from a bleeding wound, so that no swing misses.
        async Task Deal(Creature c, bool spare)
        {
            if (!c.Foe.Alive) return; By(Flat(c.Position), 2.2f); if (!c.Angry && !c.Foe.GaveUp) c.Provoke(); await Run(0.05f);
            c.Foe.Hp = Math.Min(c.Foe.Hp, c.Foe.MaxHp * 0.205); for (var i = 0; i < 40 && c.Foe.Fights; i++) { if (i % 10 == 0) _fight.Inflict(c.Foe, "bleed", 1); _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; await Run(0.25f); }
            Say(c, "after the wound"); if (!c.Foe.Alive) return;
            if (!spare) { for (var i = 0; i < 80 && c.Foe.Alive; i++) { By(Flat(c.Position), 1.5f); _player.Yaw = Mathf.Atan2(c.Position.X - _player.Position.X, c.Position.Z - _player.Position.Z); await Once(new Intent { Attack = true }); await Run(0.4f); } return; }
            if (c.Yields) { By(Flat(c.Position), 1.8f); await Once(new Intent { Use = true }); } else { By(Flat(c.Position), 40); await Run(1); }
            Say(c, "at the end");
        }
        void Say(Creature c, string at) => GD.Print($"    {at}: {c.Foe.ForQuest} {c.Foe.Hp:0.0} of {c.Foe.MaxHp:0.0}, gave up {c.Foe.GaveUp}, spared {c.Foe.Spared}, solid {c.Solid}, angry {c.Angry}, yields {c.Yields}, heading {c.Heading}, {c.Position.DistanceTo(_player.Position):0.0} m off, fight {_fight.InFight}, offered {_hud.Offered}");
        void Why() => GD.Print($"    at peace {_fight.AtPeace}, down {_player.Down}, travel {_travel:0.0}, attacking {_player.Attacking}, lift {_player.Lift:0.00}, angry {string.Join(", ", _creatures.Where(c => c.Angry).Select(c => $"{c.Kind.Id} {c.Foe.ForQuest} {c.Position}"))}");
        async Task Settle() { for (var i = 0; i < 40 && _fight.InFight; i++) await Run(0.5f); }
        // On foot, along the points given, never sprinting. Returns the seconds it took.
        async Task<double> Walk(IEnumerable<Vector2> points, Func<bool>? until = null)
        {
            var from = _fight.Time; var side = 1f;
            foreach (var p in points)
            {
                var last = _player.Position; var next = 0.6; var aside = 0.0; var begun = _fight.Time;   // someone who runs into something goes around it
                Intent Go() { if (_fight.Time >= next + begun) { next = _fight.Time - begun + 0.6; if (_player.Position.DistanceTo(last) < 1) { aside = _fight.Time + 0.9; side = -side; } last = _player.Position; } var way = new Vector3(p.X - _player.Position.X, 0, p.Y - _player.Position.Z).Normalized(); return new Intent { Move = _fight.Time < aside ? way.Rotated(Vector3.Up, 1.3f * side) : way }; }
                await Run(Flat(_player.Position).DistanceTo(p) / 2 + 6, Go, () => Flat(_player.Position).DistanceTo(p) < 0.6f || until?.Invoke() == true); if (until?.Invoke() == true) break;
            }
            return _fight.Time - from;
        }
        IEnumerable<Vector2> Along(params Vector2[] stops) { for (var i = 1; i < stops.Length; i++) foreach (var p in Way.Between(_world, stops[i - 1], stops[i]).Points.Skip(1)) yield return p; }

        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); await Frame(); await Frame(); await Run(0.2f); QuestResult? over = null; void Listen() { over = null; _fight.QuestOver += r => over = r; }

        // Every place can be stood at, and lies where it was meant to.
        var off = QuestSpots.Select(s => (s.Key, By: Flat(SpotAt(s.Key)).DistanceTo(s.Value))).Where(s => s.By > 3.2f).ToList(); Check($"{QuestSpots.Count} places are free ground, {string.Join(", ", off.Select(o => $"{o.Key} moved {o.By:0.0} m"))}", off.Count == 0);
        var asked = _content.Quests.Quests.SelectMany(q => q.Foes.Select(f => f.At).Concat(q.Steps.SelectMany(s => s.Ways).SelectMany(w => w.At.Append(w.Via))).Concat(q.Endings.Select(e => e.At))).OfType<string>().Distinct().ToList(); Check($"and the {asked.Count} the quests name are among them: {string.Join(", ", asked.Except(QuestSpots.Keys))}", asked.All(QuestSpots.ContainsKey));
        var wet = QuestSpots.Keys.Where(k => _world.Land.NearRiver(Flat(SpotAt(k))).Gap < Land.RiverWidth).ToList(); Check($"none lies in the river: {string.Join(", ", wet)}", wet.Count == 0);

        foreach (var def in _content.Quests.Quests)
        {
            if (only is not null && !only.Contains(def.Id)) continue; var n = 0;
            foreach (var way in def.Steps[0].Ways)
            {
                if (way.Does == "raid") continue;
                await Fresh(); Listen(); var life = _fight.Life; Offer(def.Id);
                // Taken from its giver, in words; every second one with a promise.
                await Talk(def.Giver); Press($"take.{def.Id}"); if (n == 0) { await Run(0.3f); await Shot($"{def.Id}-ask"); } Check($"{def.Id}: {_talk!.Says}", Ui.Spilling(_talk).Count == 0); Press(n % 2 == 0 ? "accept" : "promise"); CloseAll();
                if (Quests.Holds(life, def.Id) is not { } q) { Check($"{def.Id} is held", false); continue; }
                await Run(0.3f); Check($"  on the screen: {string.Join(" / ", _hud.Tracked)}", _hud.Tracked.Count == 2 && !_hud.Tracked[1].Contains("quest."));
                var stood = Reputation.Of(life, _content.People.ById[def.Giver].Faction); await Go(def, q, way, n == 0);
                // The later steps, one way each.
                while (Quests.Holds(life, def.Id) is not null && !Quests.Choosing(life, q) && q.Ways.Count > 0) { var next = def.Steps[q.Step].Ways[0]; var before = q.Step; await Go(def, q, next, false); if (q.Step == before) break; }
                var ending = def.Endings.Count > 0 ? def.Endings[n % def.Endings.Count] : null;
                if (ending is not null)
                {
                    Check($"  {way.Id}: the choice is left, by {string.Join(" and ", q.Ways)}", Quests.Choosing(life, q)); if (!Quests.Choosing(life, q)) { n++; continue; }
                    Check($"  its foes: {FoesOf(def.Id).Count(c => c.Solid)} still there", FoesOf(def.Id).All(c => !c.Angry)); await Settle();
                    if (ending.At is { } at) { By(Flat(SpotAt(at)), 1.2f); await Run(0.15f); Check($"  offered: {_hud.Offered}", _hud.Offered is not null && _hud.Offered.Contains(_content.Text("quest", def.Id, "name"))); await Once(new Intent { Use = true }); }
                    else { await Talk(Quests.EndsWith(def, ending)); Press($"quest.{def.Id}"); }
                    if (_talk is null) { Check("  a choice opens", false); n++; continue; }
                    await Run(0.1f); if (n == 0) { await Run(0.3f); await Shot($"{def.Id}-choice"); } Check($"  {_talk.Says} [{string.Join(", ", _talk.Choices.Keys)}]", _talk.Choices.Keys.Count(k => k.StartsWith("end.")) == def.Endings.Count(e => (e.At, Quests.EndsWith(def, e)) == (ending.At, Quests.EndsWith(def, ending))) && Ui.Spilling(_talk).Count == 0); Press($"end.{ending.Id}"); Check($"  {ending.Id}: {_talk.Says} ({_talk.Note})", over?.Ending == ending.Id);
                }
                CloseAll(); Check($"  {way.Id} finishes it: {over?.How}, {over?.Coin} coin, {Reputation.Of(life, _content.People.ById[def.Giver].Faction) - stood:+0.#;-0.#} standing", over is { How: QuestEnding.Finished, Coin: > 0 } && Quests.Holds(life, def.Id) is null && Reputation.Of(life, _content.People.ById[def.Giver].Faction) > stood);
                await Run(0.2f); Check("  and its foes are gone", !FoesOf(def.Id).Any(c => c.Solid)); n++;
            }
        }

        async Task Go(QuestDef def, HeldQuest q, WayDef w, bool first)
        {
            var life = _fight.Life; if (w.Night) { Hour(2); await Run(0.1f); }
            if (w.Via is { } via && w.Does == "hand") { By(QuestSpots[via], 1.5f); await Run(0.1f); }
            switch (w.Does)
            {
                case "use":
                    foreach (var at in w.At)
                    {
                        By(Flat(SpotAt(at)), 1.2f); await Run(0.2f); Check($"  at {at}: {_hud.Offered}", _hud.Offered is not null && _hud.Offered.Contains(_content.Text("quest", def.Id, $"at.{at}"))); if (first && at == w.At[0]) await Shot($"{def.Id}-{at}"); await Once(new Intent { Use = true });
                        if (w.Rouses is { } woken) { Check($"  that wakes {woken}", at != w.At[0] || FoesOf(def.Id, woken).All(c => c.Angry)); life.Hp = LifeEngine.Derive(life).MaxHp; foreach (var c in FoesOf(def.Id, woken).ToList()) { c.Forget(); c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 420)); } for (var i = 0; i < 40 && _fight.InFight; i++) _fight.Advance(1); }
                    }
                    break;
                case "ask": foreach (var who in w.Who) { await Talk(who); Press($"quest.{def.Id}.{w.Id}"); Check($"  {who}: {_talk!.Says}", _talk.Says == _content.Text("quest", def.Id, $"says.{who}")); CloseAll(); } break;
                case "hand": if (w.Material is { } m) life.Belongings!.Goods[m] = w.Count; await Talk(w.With!); Press($"quest.{def.Id}"); Check($"  {w.With}: {_talk?.Says}", _talk is null || _talk.Says == _content.Text("quest", def.Id, $"says.{w.With}")); CloseAll(); break;
                case "talk":
                    var named = _content.People.ById.ContainsKey(w.With!);
                    for (var i = 0; i < 60 && !q.Ways.Contains(w.Id); i++)
                    {
                        q.Tried.Clear(); if (named) { await Talk(w.With!); Press($"quest.{def.Id}.{w.Id}"); } else { By(QuestSpots[def.Foes.First(f => f.Id == w.Foes).At], 4.5f); await Run(0.1f); if (i == 0) Check($"  offered: {_hud.Offered}", _hud.Offered is not null && _hud.Offered.Contains(_content.Text("quest", def.Id, $"talk.{w.Id}"))); await Once(new Intent { Use = true }); }
                        if (_talk is null) { Check("  a talk opens", false); break; } if (i == 0) { await Run(0.3f); Check("  whoever speaks can be seen", InPicture(named ? Who(w.With!).Head : FoesOf(def.Id, w.Foes).MinBy(c => c.Position.DistanceTo(_player.Position))!.Middle)); await Shot($"{def.Id}-{w.Id}"); Check($"  {string.Join(", ", _talk.Choices.Keys)}", Ui.Spilling(_talk).Count == 0); }
                        var manner = _talk.Choices.First(c => !c.Value.Disabled && c.Key is not ("back" or "threaten")).Key; Press(manner); if (i == 0 || q.Ways.Contains(w.Id)) Check($"  {manner}: {_talk.Says}", _talk.Says.Length > 10); CloseAll();
                    }
                    Check($"  {w.With} is talked round", q.Ways.Contains(w.Id)); break;
                case "beat" or "spare":
                    var foes = FoesOf(def.Id, w.Foes).ToList(); Check($"  {foes.Count} {foes[0].Kind.Id}, none of them angry", foes.TrueForAll(c => !c.Angry && c.Solid)); By(Flat(foes[0].Position), 5); await Run(1.5f); Check("  and they stay calm with somebody near", foes.TrueForAll(c => !c.Angry)); if (first) await Shot($"{def.Id}-foes");
                    var gone = 0; foreach (var c in foes) { await Deal(c, w.Does == "spare" && gone++ < w.Count); if (c == foes[0] && foes.Count > 1) Check("  the others mind it", foes.Skip(1).All(o => o.Angry || !o.Solid || o.Heading || o.Foe.GaveUp)); }
                    await Settle(); await Run(0.2f); break;
                case "bring": await Bring(def, q, w); break;
            }
            Check($"  {w.Id} is done", q.Ways.Contains(w.Id));
        }

        async Task Bring(QuestDef def, HeldQuest q, WayDef w)
        {
            await Talk(w.With!); Press($"quest.{def.Id}"); CloseAll(); var who = Who(w.With!); Check($"  {who.Called} comes along with {q.Health:0} health", q.Health > 0 && who.Led is not null); await Run(0.1f);
            var road = def.Id == "whole_road" ? (Vector2[])[new(19, 140), new(20, 148), new(20, 173), new(20, 196), new(20, 208), new(20, 236), new(12, 250), new(4, 260), new(-6, 262), new(-46, 262), new(-84, 256)] : [.. Way.Between(_world, Flat(_player.Position), new(20, 236)).Points, new(20, 208), new(20, 190)];
            Vector2[] rest = w.Via is { } via ? def.Id == "whole_road" ? [QuestSpots[via], new(-128, 236), new(-150, 262), QuestSpots["west_road_end"] + new Vector2(2, 1)] : [new(70, 188), QuestSpots[via], new(150, 214), new(176, 246), QuestSpots["east_farm_door"] + new Vector2(-1, -2)]
                : def.Id == "whole_road" ? [new(-108, 256), new(-140, 272), QuestSpots["west_road_end"] + new Vector2(2, 1)] : [new(60, 178), new(100, 214), new(112, 240), new(130, 258), new(172, 262), QuestSpots["east_farm_door"] + new Vector2(-1, -2)];
            foreach (var p in (Vector2[])[.. road, .. rest])
            {
                await Walk([p], () => _fight.InFight || q.Ways.Contains(w.Id)); if (Flat(_player.Position).DistanceTo(p) > 1) GD.Print($"    at {Flat(_player.Position)} on the way to {p}"); if (q.Ways.Contains(w.Id)) break;
                if (_fight.InFight || FoesOf(def.Id).Any(c => c.Angry)) { var foes = FoesOf(def.Id).Where(c => c.Foe.Alive).ToList(); GD.Print($"  {foes.Count} {foes.FirstOrDefault()?.Kind.Id} on the way, {foes.Count(c => c.Angry)} angry"); foreach (var c in foes) await Deal(c, false); await Settle(); await Walk([p], () => q.Ways.Contains(w.Id)); }
                if (_over() is not null) break;
            }
            await Run(12, null, () => q.Ways.Contains(w.Id)); Check($"  arrived with {who.Position.DistanceTo(_player.Position):0.0} m between them, {Flat(who.Position).DistanceTo(QuestSpots[w.At[0]]):0.0} m from the place", q.Ways.Contains(w.Id));
            QuestResult? _over() => over;
        }

        // Hot bread: from the oven to the bridge on foot, with nobody sprinting.
        if (only is null || only.Contains("hot"))
        {
            await Fresh(); Offer("hot"); await Talk("posy_millard"); Press("take.hot"); Press("accept"); CloseAll(); var osric = Who("osric_vane"); var took = await Walk(Along(Flat(_player.Position), new(20, 204), new(20, 192), osric.At(12).At), () => _player.Position.DistanceTo(osric.Position) < 1.8f);
            Check($"the bread is at the bridge after {took:0} s of 300, without a sprint, {_player.Position.DistanceTo(osric.Position):0.0} m from Osric", took < 300 && _player.Position.DistanceTo(osric.Position) < 2); await Once(new Intent { Use = true }); Press("quest.hot"); CloseAll(); Check("and still hot", Quests.Holds(_fight.Life, "hot")?.Ways.Contains("run") == true);
        }

        // Losing the one who came along, and giving up a promise.
        if (only is null || only.Contains("whole_road"))
        {
            await Fresh(); Listen(); Offer("whole_road"); await Talk("osric_vane"); Press("take.whole_road"); Press("promise"); Press("quest.whole_road"); CloseAll(); var q = Quests.Holds(_fight.Life, "whole_road")!; var led = Who("osric_vane"); var spot = QuestSpots["west_road"]; By(spot, 6); led.Led = _world.On(spot.X + 1.5f, spot.Y + 1.5f); _fight.Life.VowKeeper = true; foreach (var c in FoesOf("whole_road")) c.Provoke(); await Run(0.2f); foreach (var c in FoesOf("whole_road")) c.Forget();
            await Run(80, null, () => over is not null); Check($"raiders strike the one who came along until they turn back: {over?.How}, health {q.Health:0}", over?.How == QuestEnding.Broken); await Run(20); Check("and the raiders are gone", !FoesOf("whole_road").Any(c => c.Solid));
        }

        // What was begun is there again after a save, down to the last foe.
        if (only is null || only.Contains("saving"))
        {
            await Fresh(); Offer("third"); Offer("kettle"); Offer("whole_road"); foreach (var id in new[] { "third", "kettle", "whole_road" }) { _fight.Take(_content.Quests.ById[id], id == "third"); } QuestTouched(); await Talk("osric_vane"); Press("quest.whole_road"); CloseAll();
            By(QuestSpots["ruin_road"], 6); await Run(0.2f); var three = FoesOf("third").ToList(); await Deal(three[0], true); await Run(0.4f); var saved = SavedGame.Read(_content, Now().Write(_content)); var before = Told(); var parts = Now(); var gone = three.Count(c => c.Solid); var there = _creatures.Count;
            PickUpFrom(saved); for (var i = 0; i < 12 && _resuming is not null; i++) await Frame(); var after = Told(); var again = Now(); foreach (var (k, bytes) in parts.Parts) if (!bytes.SequenceEqual(again.Parts[k])) { var at = Enumerable.Range(0, Math.Min(bytes.Length, again.Parts[k].Length)).FirstOrDefault(i => bytes[i] != again.Parts[k][i], -1); GD.Print($"    {k} differs from byte {at} of {bytes.Length} and {again.Parts[k].Length}"); } Check($"three quests, {there} creatures and {gone} raiders come back as they were: {before}, then {after}", before == after && _creatures.Count == there && FoesOf("third").Count(c => c.Solid) == gone && Who("osric_vane").Led is not null); _still = 0.01f; await Run(0.1f);
        }

        if (only is null || only.Contains("pages")) await Pages();
        if (only is null || only.Contains("raids") || only.Contains("champion")) await RaidsAtTheGate();
        if (only is null || only.Contains("work")) await AtWork();
        if (only is null || only.Contains("hiding")) await Hiding();
        if (only is null || only.Contains("beasts")) await WithABeast();
        GD.Print($"Quests: {bad} failed."); return bad == 0 ? 0 : 1;

        async Task Pages()
        {
            await Fresh(); var life = _fight.Life; By(BoardAt, 0.6f); await Run(0.2f); Check($"at the board: {_hud.Offered}", _hud.Offered == _hud.Word("quest.board")); await Once(new Intent { Use = true }); Check($"the board shows {_quests?.Choices.Count(c => _content.Quests.ById.ContainsKey(c.Key))}: {string.Join(", ", _quests?.Choices.Keys.ToArray() ?? [])}", _quests is not null && _quests.Choices.Keys.Count(_content.Quests.ById.ContainsKey) == 8); if (_quests is null) { Why(); return; }
            Check("every word fits", Ui.Spilling(_quests).Count == 0); await Shot("board"); var id = life.Quests.Board[1]; Press(id); Press("promise"); Check($"{id} is held, with a promise", Quests.Holds(life, id)?.Promised == true); await Shot("board-held"); CloseQuests();
            OpenBag(); _bag!.Quests!.EmitSignal(BaseButton.SignalName.Pressed); Check($"the bag leads to it: {_quests?.Reads}", _bag is null && _quests is not null && _quests.Choices.ContainsKey(id)); await Shot("held"); Press("give_up"); Check($"asks first: {_quests!.Reads}", _quests.Choices.ContainsKey("keep") && _quests.Choices["keep"].HasFocus()); await Shot("give-up"); Press("really"); Check("a broken promise is over", life.Quests.Held.Count == 0); await Shot("none"); CloseQuests();
            foreach (var show in _content.Quests.Quests) { life.Quests.Board.Clear(); life.Quests.Board.Add(show.Id); OpenQuests(QuestScreen.Shows.Board); await Frame(); var spills = Ui.Spilling(_quests!); if (spills.Count > 0 || _quests!.Reads.Contains("quest.")) Check($"the page of {show.Id} holds its words", false); CloseQuests(); }
            foreach (var f in _content.Factions.Factions) life.Standings[f.Id].Now = 0; life.Quests.Board.Clear(); life.Quests.Board.AddRange(["kettle", "two_boars"]); OpenQuests(QuestScreen.Shows.Board); Press("kettle"); Check($"a stranger is told why: {_quests!.Reads}", !_quests.Choices.ContainsKey("take")); Press("two_boars"); Check("but may take a small job", _quests.Choices.ContainsKey("take")); CloseQuests();
            await Fresh(race: "goblin"); _fight.Life.Standings["the_crown"].Now = -40; _fight.Life.Standings["merchant_league"].Now = 0; Offer("two_boars"); await Talk("nan_sedge"); Press("tasks"); await Run(0.1f); Check($"the gate trader has small jobs for a Goblin: {string.Join(", ", _quests?.Choices.Keys.ToArray() ?? [])}", _quests?.Choices.ContainsKey("two_boars") == true); await Shot("gate"); CloseAll();
            FinishBoars();
            void FinishBoars() { var goblin = _fight.Life; goblin.Quests.Board.Clear(); goblin.Quests.Board.Add("two_boars"); _fight.Take(_content.Quests.ById["two_boars"], false); var job = Quests.Holds(goblin, "two_boars")!; _fight.Use(job, Quests.Open(goblin, job).First(w => w.Id == "clang"), "field_pan"); QuestTouched(); }
            await Talk("nan_sedge"); Check("a finished job is off the gate trader's list for the day", _talk?.Choices.ContainsKey("tasks") == false && Quests.MayTake(_fight.Life, _content.Quests.ById["two_boars"]) == QuestUse.NotOffered); CloseAll();
            // Lessons.
            await Fresh(); await Talk("corwin_ashby"); var teach = _talk?.Choices.Keys.FirstOrDefault(k => k.StartsWith("learn.")); Check($"Corwin teaches {teach}", teach is not null); if (teach is not null) { Press(teach); Check($"{_talk!.Says}", _fight.Life.Lesson is not null && _fight.Life.Belongings!.Coin == 200 - _content.Factions.Rules.LessonCoin); await Run(0.3f); await Shot("lesson"); } CloseAll();
        }

        async Task Bell(bool champion, bool vow = false)
        {
            var ball = new CapsuleShape3D { Radius = 0.2f, Height = 1 }; bool Inside(Person p) => GetWorld3D().DirectSpaceState.IntersectShape(new PhysicsShapeQueryParameters3D { Shape = ball, Transform = new Transform3D(Basis.Identity, p.Position + Vector3.Up * 1.05f), CollisionMask = Feet.Ground }, 1).Count > 0;
                await Fresh(); _fight.Life.VowKeeper = vow; _bellRungOn = _raidOver = -1; var r = RaidRules; var day = (champion ? r.ChampionDays : r.EveryDays) - 1; var minute = _world.Days.DayMinutes * 60 / WorldClock.Hours; double At(double h) => WorldClock.AgeAt(_world.Days, 0) + (day - (int)Math.Floor((WorldClock.AgeAt(_world.Days, 0) / (_world.Days.DayMinutes * 60) * WorldClock.Hours + _world.Days.StartHour) / WorldClock.Hours)) * _world.Days.DayMinutes * 60 + h * minute;
                By(Land.Town + new Vector2(8, -62), 1); _world.Age = At(Raids.BellHour(_content, _world.Seed, day)) + 1; await Run(0.5f); Check($"day {WorldDay}, {_world.Sky.Hour:0.0} h: the bell rings, {string.Join(" / ", _hud.Tracked)}", _bellRungOn == day && _hud.Tracked.Count >= 2); var inWall = 0; await Run(70, null, () => { for (var i = 0; i < 4; i++) if (Inside(Guard(i)) && inWall++ % 15 == 0) GD.Print($"    {Guard(i).Def.Id} at {Flat(Guard(i).Position) - Land.Town}, {Guard(i).Position.Y - _world.Height(Guard(i).Position.X, Guard(i).Position.Z):0.0} m up"); return Done(); }); Check($"the guards brush a stall or a wall for {inWall / 60.0:0.0} s of their way", inWall < 40); bool Done() => (Enumerable.Range(0, 4).All(i => !Guard(i).Marches && Flat(Guard(i).Position).DistanceTo(Posts[i]) < 1)); Check($"four guards at the gate, {string.Join(", ", Enumerable.Range(0, 4).Select(i => $"{Flat(Guard(i).Position).DistanceTo(Posts[i]):0.0} m off"))}", Enumerable.Range(0, 4).All(i => Flat(Guard(i).Position).DistanceTo(Posts[i]) < 1)); await Shot(champion ? "champion-bell" : "bell");
                _world.Age = At(Raids.Hour(_content, _world.Seed, day)) + 0.5; _bellFor = RaidRules.AfterArrival; await Run(0.3f); Check($"they come: {string.Join(", ", _fight.Life.Quests.Raid?.Foes ?? [])}", _fight.Life.Quests.Raid is not null && Raiders.Count() == _fight.Life.Quests.Raid.Foes.Count);
        }

        // Somebody at the forge, the workbench or the brewing table outside the gate goes on working while the guards hold the road.
        async Task AtWork()
        {
            foreach (var champion in new[] { false, true })
            {
                await Bell(champion); var life = _fight.Life; life.Belongings!.Goods["linen"] = 40; var outside = _stations.All.Where(s => Flat(s.At).Y < Land.Town.Y - 70 && Flat(s.At).Y > Land.Town.Y - 80).ToList(); Check($"{outside.Count} places to work outside the gate", outside.Count == 3);
                var turned = 0; var near = 99f; var stuck = 0; var made = 0; var goods = 0;
                for (var turn = 0; turn < 60 && _raidOver != WorldDay; turn++)
                {
                    var at = outside[turn % 3]; var front = at.At + at.Look.GlobalBasis.Z.Normalized() * 1.6f; Stand(front with { Y = _world.Floor(front + Vector3.Up * 0.5f) }, Mathf.Atan2(at.At.X - front.X, at.At.Z - front.Z)); await Run(0.1f);
                    if (at.Id == Crafting.Workbench) { _station = at; if (_fight.StartWork("bandage") == WorkUse.Ready) made++; }
                    await Run(20, null, () => { foreach (var c in Raiders.Where(c => c.Solid)) { if (c.Angry) turned++; near = Math.Min(near, c.Position.DistanceTo(_player.Position)); if (_stations.All.Any(s => Flat(s.At).DistanceTo(Flat(c.Position)) < 0.6f)) stuck++; } goods = Math.Max(goods, life.Belongings.Goods.GetValueOrDefault("bandage")); return _raidOver == WorldDay; });
                }
                Check($"at work through a {(champion ? "champion's " : "")}raid: no raider turns on them, the nearest came to {near:0.0} m, none stood in a table, work begun {made} times", turned == 0 && stuck == 0 && made > 0 && !_fight.InFight && life.Hp >= LifeEngine.Derive(life).MaxHp * 0.99); Check("and the raid ended as always", _raidOver == WorldDay && life.Counter(Counters.TownsDefended) == 0);
            }
        }

        // Whoever loses sight of the player minds the guards, or the one who came along. A sleeper harms nobody.
        async Task Hiding()
        {
            foreach (var potion in new[] { "smoke_bomb", "unseen", "sleep_pollen" })
            {
                await Bell(false); var life = _fight.Life; await Run(60, null, () => Raiders.Any(c => c.Solid && Guard(1).Position.DistanceTo(c.Position) < 4)); var foe = Raiders.Where(c => c.Solid).MinBy(c => Guard(1).Position.DistanceTo(c.Position))!; foe.Foe.Hp = 5000;
                By(Flat(foe.Position), 2.2f); foe.Provoke(); await Run(0.4f); Check($"{potion}: a raider has turned on the player", foe.Angry && !foe.Free); life.Belongings!.Goods.Clear(); life.Belongings.Goods[potion] = 1; life.Hp = LifeEngine.Derive(life).MaxHp;
                await Once(new Intent { Take = true }); await Run(2, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent(); }, () => !life.Belongings.Goods.ContainsKey(potion)); Check($"  it is used: {string.Join(", ", life.Belongings.Goods)}", life.Belongings.Goods.Count == 0);
                if (potion == "sleep_pollen")
                {
                    Check($"  it sleeps, or a guard woke it already: {_fight.HelplessFor(foe.Foe):0.0} s", _fight.InFight); await Run(4, null, () => foe.Free || _fight.HelplessFor(foe.Foe) <= 0); Check("  and a guard's blow wakes it", _fight.HelplessFor(foe.Foe) <= 0); continue;
                }
                Check("  it doesn't see the player any more", !_fight.Sees(foe.Foe)); var hp = life.Hp; var guards = _fight.Life.Quests.Raid!.Guards.Sum(); var by = _fight.Life.Quests.Raid.ByGuards; var free = 0; await Run(3, null, () => { if (foe.Free) free++; return false; });
                Check($"  it goes for the guards instead, {Enumerable.Range(0, 4).Min(i => Guard(i).Position.DistanceTo(foe.Position)):0.0} m from one, free for {free / 60.0:0.0} s; the guards went from {guards:0.00} to {_fight.Life.Quests.Raid.Guards.Sum():0.00} and dealt {_fight.Life.Quests.Raid.ByGuards - by:0}", free > 160 && Enumerable.Range(0, 4).Min(i => Guard(i).Position.DistanceTo(foe.Position)) < GuardReach && _fight.Life.Quests.Raid.ByGuards > by && _fight.Life.Quests.Raid.Guards.Sum() < guards);
                Check($"  its fight with the player isn't over, and they lost {hp - life.Hp:0} health{(potion == "unseen" ? "" : ", to raiders who stood outside the smoke")}", _fight.InFight && (potion != "unseen" || life.Hp >= hp - 0.01));
                await Run(potion == "unseen" ? 14 : 6, null, () => _fight.Sees(foe.Foe)); Check("  then it sees the player again", _fight.Sees(foe.Foe));
            }
            // A quest's raiders on the road, with Osric along.
            await Fresh(); Listen(); Offer("whole_road"); await Talk("osric_vane"); Press("take.whole_road"); Press("accept"); Press("quest.whole_road"); CloseAll(); var q = Quests.Holds(_fight.Life, "whole_road")!; var led = Who("osric_vane"); var spot = QuestSpots["west_road"]; By(spot, 4); led.Led = _world.On(spot.X + 1.5f, spot.Y + 1.5f); foreach (var c in FoesOf("whole_road")) c.Provoke(); await Run(0.3f);
            var us = _fight.Life; us.Belongings!.Goods.Clear(); us.Belongings.Goods["unseen"] = 1; us.Hp = LifeEngine.Derive(us).MaxHp; await Once(new Intent { Take = true }); await Run(2, () => { us.Hp = LifeEngine.Derive(us).MaxHp; return new Intent(); }, () => _fight.Unseen); var whole = q.Health; var mine = us.Hp; Check("Unseen on the road", _fight.Unseen); await Run(5, null, () => q.Health < whole);
            Check($"the raiders go on against Osric: {whole:0} to {q.Health:0} health, and leave the player alone", q.Health < whole && us.Hp >= mine - 0.01);
        }

        // A tamed companion counts as one of those who walk with the player: foes go for whoever is nearest, and what it does is the player's part.
        async Task WithABeast()
        {
            _withBeasts = 1; double Full() => LifeEngine.Derive(_fight.Life).MaxHp; Intent Well() { _fight.Life.Hp = Full(); foreach (var b in _beasts) b.Beast.Health = Math.Max(b.Beast.Health, 0.5); return new Intent(); }
            await Bell(false); var life = _fight.Life; await Run(60, null, () => Raiders.Any(c => c.Solid && Guard(1).Position.DistanceTo(c.Position) < 4)); var foe = Raiders.Where(c => c.Solid).MinBy(c => Guard(1).Position.DistanceTo(c.Position))!; foe.Foe.Hp = 5000;
            By(Flat(foe.Position), 2.2f); await Run(0.2f); var mine = _beasts[0]; Check("a companion is at the gate", mine.Stands); foe.Provoke(); var hurt = 0; var bites = 0; void Mauled(Creature _, Companion who, double harm) { if (who == mine && harm > 0) hurt++; }
            foreach (var c in Raiders) c.Mauled += Mauled; mine.Bit += (_, _, _) => bites++;
            await Run(20, Well, () => hurt > 0 && bites > 1); Check($"it bites a raider {bites} times and is struck {hurt} times", hurt > 0 && bites > 1);
            life.Belongings!.Goods.Clear(); life.Belongings.Goods["unseen"] = 1; mine.Beast.Health = 1; await Once(new Intent { Take = true }); await Run(2, Well, () => _fight.Unseen); hurt = 0; var hp = life.Hp = Full(); var guards = life.Quests.Raid!.Guards.Sum(); await Run(8, null, () => hurt > 0 || life.Quests.Raid.Guards.Sum() < guards);
            Check($"with the player Unseen the raiders go for the companion or the guards: {hurt} blows on it, guards {guards:0.00} to {life.Quests.Raid.Guards.Sum():0.00}, and the player keeps {life.Hp:0} of {hp:0}", (hurt > 0 || life.Quests.Raid.Guards.Sum() < guards) && life.Hp >= hp - 0.01);
            foreach (var c in Raiders) if (c.Foe.Hp > c.Foe.MaxHp) c.Foe.Hp = c.Foe.MaxHp * 0.3; await Run(400, Well, () => _raidOver == WorldDay); Check($"the raid ends, and the town counts it as the player's defense: {life.Counter(Counters.TownsDefended)}", _raidOver == WorldDay && life.Counter(Counters.TownsDefended) == 1);

            // On the road with Osric. The raiders have two to choose from besides the player.
            await Fresh(); Listen(); Offer("whole_road"); await Talk("osric_vane"); Press("take.whole_road"); Press("accept"); Press("quest.whole_road"); CloseAll(); var q = Quests.Holds(_fight.Life, "whole_road")!; var led = Who("osric_vane"); var spot = QuestSpots["west_road"]; By(spot, 4); led.Led = _world.On(spot.X + 1.5f, spot.Y + 1.5f); await Run(0.2f); mine = _beasts[0]; hurt = 0;
            foreach (var c in FoesOf("whole_road")) { c.Mauled += Mauled; c.Foe.Hp = 5000; c.Provoke(); } var us = _fight.Life; us.Belongings!.Goods.Clear(); us.Belongings.Goods["unseen"] = 1; us.Hp = Full(); await Once(new Intent { Take = true }); await Run(2, Well, () => _fight.Unseen); hurt = 0; var whole = q.Health; us.Hp = Full(); await Run(8);
            Check($"with the player Unseen the raiders go for Osric ({whole:0} to {q.Health:0} health) or the companion ({hurt} blows), and leave the player alone", _fight.Life.Hp >= Full() - 0.01 && (hurt > 0 || q.Health < whole)); await Run(6, Well);
            // Asleep, with the companion and Osric beside it.
            us.Belongings.Goods["sleep_pollen"] = 1; await Run(30, Well); var one = FoesOf("whole_road").Where(c => c.Solid).MinBy(c => c.Position.DistanceTo(_player.Position))!; if (!one.Angry) one.Provoke(); By(Flat(one.Position), 2.2f); foreach (var c in FoesOf("whole_road").Where(c => c != one).ToList()) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 420));
            await Once(new Intent { Take = true }); await Run(2, Well, () => _fight.Sleeps(one.Foe)); hurt = 0; var whom = q.Health; var health = one.Foe.Hp; var slept = 0f; await Run(5, () => { if (_fight.Sleeps(one.Foe)) slept += beat; return Well(); });
            Check($"a sleeper harms neither of them for {slept:0.0} s, and the companion lets it sleep", slept > 4.5f && hurt == 0 && q.Health == whom && one.Foe.Hp == health); _withBeasts = 0;
        }

        async Task RaidsAtTheGate()
        {
            var from = 0.0;
            if (only?.Contains("champion") != true)
            {
            await Bell(false); By(Land.Town + new Vector2(12, -66), 0.5f); from = _fight.Time; await Run(14); await Shot("raid"); await Run(400, null, () => _raidOver == WorldDay); Check($"the guards win alone in {_fight.Time - from:0} s, with {string.Join(", ", _fight.Life.Quests.Raid is null ? ["all of them well again"] : ["trouble"])}", _raidOver == WorldDay && _fight.Life.Counter(Counters.TownsDefended) == 0); await Run(0.5f); Check("the raiders are gone", !Raiders.Any(c => c.Solid));
            await Run(200, null, () => Enumerable.Range(0, 4).All(i => Guard(i).Led is null)); Check($"and the guards go back to their day: {string.Join(", ", Enumerable.Range(0, 4).Select(i => Guard(i).Led is null))}", Enumerable.Range(0, 4).All(i => Guard(i).Led is null));

            _content.Config.Spec.Sparing.FightsOnChance = 0;   // the next three are let go, so all of them have to kneel
            await Bell(false); Offer("bell"); _fight.Life.Quests.Held.Clear(); _fight.Take(_content.Quests.ById["bell"], false); Listen(); By(Land.Town + new Vector2(-9, -84), 0.5f); foreach (var c in Raiders.Take(3).ToList()) await Deal(c, true); await Shot("raid-helped"); By(Land.Town + new Vector2(0, -76), 0.8f); await Run(400, () => { _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; return new Intent(); }, () => _raidOver == WorldDay); Check($"whoever does their part has defended the town: {_fight.Life.Counter(Counters.TownsDefended)}, and the quest is at its choice", _fight.Life.Counter(Counters.TownsDefended) == 1 && Quests.Holds(_fight.Life, "bell") is { } q && Quests.Choosing(_fight.Life, q));

            await Bell(false, vow: true); By(new Vector2(20, 176), 0.5f); await Run(400, null, () => _raidOver == WorldDay); Check("nobody goes for a vow-keeper who stands on the road", !_fight.InFight && _fight.Life.Hp > LifeEngine.Derive(_fight.Life).MaxHp * 0.99 && _raidOver == WorldDay);
            }

            await Bell(true); By(Land.Town + new Vector2(12, -64), 0.5f); from = _fight.Time; await Run(14); await Shot("raid-champion"); for (var i = 0; i < 10 && _raidOver != WorldDay; i++) { GD.Print($"    after {_fight.Time - from:0} s: guards {string.Join(" ", _fight.Life.Quests.Raid!.Guards.Select(g => $"{g:0.00}"))}, foes {string.Join("; ", Raiders.Where(c => c.Foe.Alive).Select(c => $"{c.Kind.Id} {c.Foe.Hp:0} at {Flat(c.Position) - Land.Town} angry {c.Angry} to {Enumerable.Range(0, 4).Min(g => Guard(g).Position.DistanceTo(c.Position)):0.0} m"))}"); await Run(90, null, () => _raidOver == WorldDay); } Check($"a Death Knight and {Raiders.Count()} are beaten back in {_fight.Time - from:0} s", _raidOver == WorldDay);

            await Bell(false); By(new Vector2(0, 10), 0.5f); await Run(AwaySeconds + 3, null, () => _raidOver == WorldDay); Check("far away it is over soon, and the town stands", _raidOver == WorldDay && _fight.Life.Quests.Raid is null);
        }
    }
}
