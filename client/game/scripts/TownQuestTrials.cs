using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--town-quests": every template of the seed's towns is taken from its giver, done in each of its ways and paid, each time in another town. "--only=IDS" plays some of them. "--town-quest-shots=FOLDER" takes pictures.</summary>
public partial class Main
{
    private bool _tryTownQuests;
    private string? _townQuestShots;
    private async void TryTownQuests() { try { await PlayTownQuests(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayTownQuests()
    {
        const float beat = 1 / 60f; var bad = 0; var only = Asked("--only")?.Split(',');
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        async Task Shoot(string name) { if (_townQuestShots is null) return; System.IO.Directory.CreateDirectory(_townQuestShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 5; i++) { if (_talk is null) _camera.Snap(_player.Position, _world); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); } GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(_townQuestShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false; }
        var today = 0; void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h) + today * _world.Days.DayMinutes * 60;
        void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        void Quiet() { foreach (var c in _creatures) if (c.Foe.Person is null && c.Foe.ForQuest is null) c.Forget(); Heal(); }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } var land = _world.On(at.X, at.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, yaw); await Run(0.1f); }
        // Near a place, where nothing stands in the way, and looking at it.
        async Task By(Vector2 at, float off) { for (var i = 0; i < 16; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 16) * off; if (i < 15 && Flat(_world.Clear(_world.On(p.X, p.Y), 0.5f)).DistanceTo(p) > 0.05f) continue; await To(p, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); return; } }
        void Press(string id) { var from = _talk?.Choices ?? _quests?.Choices; if (from?.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", from?.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        void CloseAll() { if (_talk is not null) CloseTalk(); if (_quests is not null) CloseQuests(); if (_bag is not null) CloseBag(); }
        async Task Settle() { for (var i = 0; i < 40 && _fight.InFight; i++) { Quiet(); await Run(0.5f); } }

        if (_townQuestShots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.2f); var land = _world.Wide!; var plans = land.Towns.Where(t => t.Place.Kind == PlaceKind.Haven).ToDictionary(t => t.Place.Id); QuestResult? over = null;
        async Task Fresh(int day)
        {
            CloseAll(); CloseFallen(); var born = Holding(null); born.World = _fight.Life.World! with { }; BeginLife(born); await Frame(); today = day; Hour(12); var life = _fight.Life; life.Belongings!.Coin = 400; over = null; _fight.QuestOver += r => over = r;
            foreach (var f in _content.Factions.Factions) life.Standings[f.Id] = new Soulbound.Rules.Standing { Now = 30 };
        }
        async Task Talk(string id)
        {
            CloseAll(); var town = _content.People.ById[id].Home; var plan = plans[town]; var gap = 1.1f; if (!_folk.All.Any(p => p.Def.Id == id)) { await To(land.Here(plan.Place.X, plan.Place.Z) + Vector2.Right * 4); await Run(2, null, () => _folk.Stands(_player.Position)); }
            var p = _folk.All.First(p => p.Def.Id == id); var stands = p.At(_world.Sky.Hour); if (p.Led is null && stands.Indoors) { Hour(12); stands = p.At(12); } var spot = p.Led is { } led ? Flat(led) : stands.At;
            for (var i = 0; i < 12; i++) { var turn = stands.Yaw + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * Mathf.Tau / 12; var at = spot + new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * gap; var (x, z) = land.There(at.X, at.Y); if (plan.Blocks(x, z, 0.45) || _folk.All.Any(q => q != p && q.Visible && Flat(q.Position).DistanceTo(at) < 1.2f)) continue; await To(at, turn + Mathf.Pi); Quiet(); break; }
            await Once(new Intent { Use = true }); if (_talk?.Who.Id != id) Check($"{id} talks when spoken to: \"{_hud.Offered}\", near {_folk.Near(_player.Position)?.Def.Id}, peace {_fight.AtPeace}, talk {_talk?.Who.Id}", false);
        }
        // Struck down, or struck until it gives up. The blows come from a bleeding wound, so that no swing misses.
        async Task Deal(Creature c, bool spare)
        {
            if (!c.Foe.Alive) return; await By(Flat(c.Position), 2.2f + c.Bulk); if (!c.Angry && !c.Foe.GaveUp) c.Provoke(); await Run(0.05f);
            c.Foe.Hp = Math.Min(c.Foe.Hp, c.Foe.MaxHp * 0.205); for (var i = 0; i < 40 && c.Foe.Fights; i++) { if (i % 10 == 0) _fight.Inflict(c.Foe, "bleed", 1); Heal(); await Run(0.25f); }
            if (!c.Foe.Alive) return;
            if (!spare) { c.Foe.Hp = Math.Min(c.Foe.Hp, 1); for (var i = 0; i < 80 && c.Foe.Alive; i++) { Heal(); if (i % 8 == 0) await By(Flat(c.Position), 1.3f + c.Bulk); _player.Yaw = Mathf.Atan2(c.Position.X - _player.Position.X, c.Position.Z - _player.Position.Z); await Once(new Intent { Attack = true }); await Run(0.4f); } return; }
            if (c.Yields) { await By(Flat(c.Position), 1.6f + c.Bulk * 0.5f); await Once(new Intent { Use = true }); } else { await By(Flat(c.Position), 40); await Run(1); }
        }

        // The list of a day belongs to the town, and the clerk shows it.
        var towns = plans.Keys.Order(StringComparer.Ordinal).ToList(); var searches = System.Diagnostics.Stopwatch.StartNew(); var missing = new List<string>(); foreach (var town in towns) { land.Errands.Of(town); foreach (var e in Quests.Everywhere(_fight.Life).Where(q => q.Town == town && !land.Errands.Has(q.From!))) missing.Add(e.Id); } Check($"{towns.Count} towns have a place for everything their people ask for, found in {searches.Elapsed.TotalSeconds:0.0} s: {string.Join(", ", missing)}", missing.Count == 0);
        if (only is null || only.Contains("clerk"))
        {
            await Fresh(0); var town = towns[0]; await Talk(Soulbound.Rules.Townsfolk.Id(town, "clerk")); Press("needs"); await Run(beat); Check($"{town}'s clerk shows {_quests?.Choices.Count} things to do: {_quests?.Reads}", _quests is not null && Ui.Spilling(_quests).Count == 0 && _quests.Choices.Count(c => c.Key.StartsWith(town)) == Quests.In(_fight.Life, town).Count && Quests.In(_fight.Life, town).Count == 8); await Shoot("clerk"); CloseAll();
            await Talk(Soulbound.Rules.Townsfolk.Id(town, "gate_trader")); if (Quests.In(_fight.Life, town).Any(id => Quests.Of(_fight.Life, id) is { Small: true } q && Quests.Outside(_content, q))) { Press("tasks"); await Run(beat); Check($"and the trader at the gate those outside the walls: {string.Join(", ", _quests?.Choices.Keys.ToArray() ?? [])}", _quests is not null); } CloseAll();
        }

        var turnOf = 0; var played = new HashSet<string>();
        foreach (var template in _content.Quests.Towns.Errands)
        {
            if (only is not null && !only.Contains(template.Id)) { turnOf++; continue; }
            for (var n = 0; n < template.Steps[0].Ways.Count; n++)
            {
                // The next town that knows it, on a day on which it is on the list.
                var id = ""; for (var i = 0; i < towns.Count && id == ""; i++) { var t = Errands.Id(towns[(turnOf + i) % towns.Count], template.Id); if (Quests.Everywhere(_fight.Life).Any(q => q.Id == t)) id = t; } turnOf++;
                await Fresh(0); var day = Enumerable.Range(0, 200).First(d => Errands.On(_fight.Life, id[..id.IndexOf('.')], d).Contains(id)); await Fresh(day); var life = _fight.Life; var def = Quests.Of(life, id); var way = def.Steps[0].Ways[n]; played.Add(def.Town);
                await Talk(def.Giver); Press($"take.{id}"); if (n == 0) { await Run(0.3f); await Shoot($"{id}-ask"); } Check($"{id}, day {day}: {_talk!.Says}", Ui.Spilling(_talk).Count == 0 && !_talk.Says.Contains('{')); Press(n % 2 == 0 ? "accept" : "promise"); CloseAll();
                if (Quests.Holds(life, id) is not { } q) { Check($"{id} is held", false); continue; }
                await Run(0.3f); Check($"  on the screen: {string.Join(" / ", _hud.Tracked)}", _hud.Tracked.Contains(Quests.Words(life, id, "name")) && !_hud.Tracked.Any(t => t.Contains("way."))); var faction = _content.People.ById[def.Giver].Faction; var stood = Reputation.Of(life, faction);
                await Go(def, q, way, n == 0); while (Quests.Holds(life, id) is not null && !Quests.Choosing(life, q) && q.Ways.Count > 0) { var before = q.Step; await Go(def, q, def.Steps[q.Step].Ways[n % def.Steps[q.Step].Ways.Count], false); if (q.Step == before) break; }
                if (def.Endings.Count > 0)
                {
                    var ending = def.Endings[n % def.Endings.Count]; Check($"  {way.Id}: the choice is left, by {string.Join(" and ", q.Ways)}", Quests.Choosing(life, q)); if (!Quests.Choosing(life, q)) continue; await Settle();
                    if (ending.At is { } at) { await By(MiddleOf(q, at)!.Value, 1.1f); await Run(0.15f); Quiet(); await Run(0.1f); Check($"  offered: {_hud.Offered}", _hud.Offered?.Contains(Quests.Words(life, id, "name")) == true); await Once(new Intent { Use = true }); }
                    else { await Talk(Quests.EndsWith(def, ending)); Press($"quest.{id}"); }
                    if (_talk is null) { Check("  a choice opens", false); continue; }
                    await Run(0.1f); Check($"  {_talk.Says} [{string.Join(", ", _talk.Choices.Keys)}]", Ui.Spilling(_talk).Count == 0 && !_talk.Says.Contains('{')); Press($"end.{ending.Id}"); Check($"  {ending.Id}: {_talk.Says} ({_talk.Note})", over?.Ending == ending.Id);
                }
                CloseAll(); Check($"  {way.Id} finishes it: {over?.How}, {over?.Coin} coin, {Reputation.Of(life, faction) - stood:+0.#;-0.#} standing", over is { How: QuestEnding.Finished, Coin: > 0 } && Quests.Holds(life, id) is null && Reputation.Of(life, faction) > stood);
                await Run(0.2f); Check("  its foes are gone, and it is off the list", !FoesOf(id).Any(c => c.Solid && !c.Angry) && !Quests.In(life, def.Town).Contains(id));
            }
        }

        async Task Go(QuestDef def, HeldQuest q, WayDef w, bool first)
        {
            var life = _fight.Life; Hour(w.Night ? 2 : 12); await Run(0.1f); if (w.Via is { } via && w.Does == "hand") { await By(MiddleOf(q, via)!.Value, 1.5f); await Run(0.1f); }
            switch (w.Does)
            {
                case "use":
                    foreach (var at in w.At)
                    {
                        await By(MiddleOf(q, at)!.Value, 1.1f); await Run(0.6f); Quiet(); await Run(0.1f); Check($"  at {at}: {_hud.Offered}", _hud.Offered?.Contains(Quests.Words(life, def.Id, $"at.{at}")) == true); if (first && at == w.At[0]) await Shoot($"{def.Id}-{at}"); await Once(new Intent { Use = true });
                        if (w.Rouses is { } woken) { Check($"  that wakes {woken}", at != w.At[0] || FoesOf(def.Id, woken).All(c => c.Angry)); Heal(); foreach (var c in FoesOf(def.Id, woken).ToList()) { c.Forget(); c.MoveTo(c.Position + new Vector3(60, 0, 0)); } for (var i = 0; i < 40 && _fight.InFight; i++) _fight.Advance(1); }
                    }
                    break;
                case "ask": foreach (var who in w.Who) { await Talk(who); Press($"quest.{def.Id}.{w.Id}"); Check($"  {who}: {_talk!.Says}", _talk.Says == Quests.Words(life, def.Id, $"says.{who}")); CloseAll(); } break;
                case "hand": if (w.Material is { } m) life.Belongings!.Goods[m] = w.Count; await Talk(w.With!); Press($"quest.{def.Id}"); Check($"  {w.With}: {_talk?.Says}", _talk is null || _talk.Says == Quests.Words(life, def.Id, $"says.{w.With}")); CloseAll(); break;
                case "talk":
                    var named = _content.People.ById.ContainsKey(w.With!);
                    for (var i = 0; i < 60 && !q.Ways.Contains(w.Id); i++)
                    {
                        q.Tried.Clear(); if (named) { await Talk(w.With!); Press($"quest.{def.Id}.{w.Id}"); } else { if (i == 0) { await By(MiddleOf(q, def.Foes.First(f => f.Id == w.Foes).At)!.Value, 4.5f); await Run(0.7f); } Quiet(); await Run(0.05f); if (i == 0) { Check($"  offered: {_hud.Offered}", _hud.Offered?.Contains(Quests.Words(life, def.Id, $"talk.{w.Id}")) == true); await Shoot($"{def.Id}-{w.Id}"); } await Once(new Intent { Use = true }); }
                        if (_talk is null) { Check("  a talk opens", false); break; } if (i == 0) Check($"  {string.Join(", ", _talk.Choices.Keys)}", Ui.Spilling(_talk).Count == 0); var manner = _talk.Choices.First(c => !c.Value.Disabled && c.Key is not ("back" or "threaten")).Key; Press(manner); if (i == 0 || q.Ways.Contains(w.Id)) Check($"  {manner}: {_talk.Says}", _talk.Says.Length > 10 && !_talk.Says.Contains('{')); CloseAll();
                    }
                    Check($"  {w.With} is talked round", q.Ways.Contains(w.Id)); break;
                case "beat" or "spare":
                    var group = def.Foes.First(f => f.Id == w.Foes); await By(MiddleOf(q, group.At)!.Value, 7); await Run(1.6f); Quiet(); var foes = FoesOf(def.Id, w.Foes).ToList(); Check($"  {foes.Count} {group.Creature} of level {foes.FirstOrDefault()?.Foe.Level}, and they stay calm with somebody near", foes.Count == group.Count && foes.TrueForAll(c => !c.Angry && c.Solid && c.Foe.Level == group.Level)); if (first) await Shoot($"{def.Id}-foes");
                    var gone = 0; foreach (var c in foes) await Deal(c, w.Does == "spare" && gone++ < w.Count); await Settle(); await Run(0.2f); break;
                case "bring":
                    await Talk(w.With!); Press($"quest.{def.Id}"); CloseAll(); var with = _folk.All.First(p => p.Def.Id == w.With); Check($"  {with.Called} comes along with {q.Health:0} health", q.Health > 0 && with.Led is not null); await Run(0.1f);
                    var goal = MiddleOf(q, w.At[0])!.Value; var stops = new List<Vector2>(); foreach (var f in def.Foes) if (w.Via is null) stops.Add(MiddleOf(q, f.At)!.Value); if (w.Via is { } by) stops.Add(MiddleOf(q, by)!.Value);
                    foreach (var stop in stops) { await By(stop, 6); with.Led = _player.Position; await Run(1); Heal(); foreach (var c in FoesOf(def.Id).Where(c => c.Foe.Alive && c.Position.DistanceTo(_player.Position) < 40).ToList()) await Deal(c, false); await Settle(); if (q.Health <= 0) { Check("  they live", false); return; } }
                    // The last stretch is walked, and whoever comes along keeps up.
                    await By(goal, 24); with.Led = _player.Position; for (var t = 0; t < 40 && !q.Ways.Contains(w.Id); t++) { Quiet(); await Run(0.5f, () => Flat(_player.Position).DistanceTo(goal) > 1 ? new Intent { Move = new Vector3(goal.X - _player.Position.X, 0, goal.Y - _player.Position.Z).Normalized() } : new Intent(), () => q.Ways.Contains(w.Id)); }
                    Check($"  arrived with {with.Position.DistanceTo(_player.Position):0.0} m between them", q.Ways.Contains(w.Id)); break;
            }
            Check($"  {w.Id} is done", q.Ways.Contains(w.Id));
        }

        // What was begun is there again after a save, and whoever came along too. Far off, nobody stands there.
        if (only is null || only.Contains("saving"))
        {
            var id = Errands.Id(towns[0], "road_tickets"); await Fresh(0); await Fresh(Enumerable.Range(0, 200).First(d => Errands.On(_fight.Life, towns[0], d).Contains(id))); var def = Quests.Of(_fight.Life, id); await Talk(def.Giver); Press($"take.{id}"); Press("accept"); CloseAll(); var q = Quests.Holds(_fight.Life, id)!; Check($"nobody of it is there from {MiddleOf(q, def.Foes[0].At)!.Value.DistanceTo(Flat(_player.Position)):0} m off, or they are if it is close", FoesOf(id).Any() == MiddleOf(q, def.Foes[0].At)!.Value.DistanceTo(Flat(_player.Position)) < ErrandComes);
            await By(MiddleOf(q, def.Foes[0].At)!.Value, 20); await Run(1); Quiet(); await Run(0.2f); var foes = FoesOf(id).ToList(); foes[0].Foe.Hp *= 0.5; var before = foes.Select(c => $"{c.Foe.Hp:0.00} {c.Foe.Level}").ToList(); var where = _player.Position; var parts = SavedGame.Read(_content, Now().Write(_content)); BeginLife(parts.Life!, again: true); await Frame(); PutBack(parts); await Run(0.05f);
            var after = FoesOf(id).Select(c => $"{c.Foe.Hp:0.00} {c.Foe.Level}").ToList(); Check($"back beside them, {string.Join(", ", after)}", !_moved && before.SequenceEqual(after) && _player.Position.DistanceTo(where) < 1); await To(Flat(_player.Position) + Vector2.Right * 400); await Run(1); Check("and far off they are gone", !FoesOf(id).Any());
            var lead = Quests.Everywhere(_fight.Life).First(x => x.Town == towns[0] && x.Steps[0].Ways.Any(w => w.Does == "bring")); await Fresh(0); await Fresh(Enumerable.Range(0, 200).First(d => Errands.On(_fight.Life, towns[0], d).Contains(lead.Id))); await Talk(lead.Giver); Press($"take.{lead.Id}"); Press("accept"); CloseAll(); var bring = lead.Steps[0].Ways.First(w => w.Does == "bring"); await Talk(bring.With!); Press($"quest.{lead.Id}"); CloseAll(); q = Quests.Holds(_fight.Life, lead.Id)!; await By(MiddleOf(q, bring.At[0])!.Value, 60); _folk.All.First(p => p.Def.Id == bring.With).Led = _player.Position + Vector3.Right; await Run(1); parts = SavedGame.Read(_content, Now().Write(_content)); BeginLife(parts.Life!, again: true); await Frame(); PutBack(parts); await Run(0.05f);
            Check($"whoever came along is still beside the player: {_folk.All.FirstOrDefault(p => p.Def.Id == bring.With)?.Position.DistanceTo(_player.Position):0.0} m", !_moved && _folk.All.FirstOrDefault(p => p.Def.Id == bring.With) is { Led: not null } still && still.Position.DistanceTo(_player.Position) < 4);
        }
        GD.Print($"{played.Count} towns were played in."); GD.Print(bad == 0 ? "The towns have work, and it can be done." : $"{bad} checks failed."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
