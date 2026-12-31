using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--bounties": in every town of the seed the clerk is asked for the board, one target is taken on, found where the map says it is, beaten and paid for. "--only=TOWN,TOWN" for some of them, "faster,saving,boss" for the rest.</summary>
public partial class Main
{
    private bool _tryBounties;
    private async void TryBounties() { try { await PlayBounties(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayBounties()
    {
        const float beat = 1 / 60f; var bad = 0; var only = Asked("--only")?.Split(','); bool Part(string name) => only is null || only.Contains(name);
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        var today = 0; void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h) + today * _world.Days.DayMinutes * 60;
        void Heal() => _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp;
        void Quiet() { foreach (var c in _creatures) if (c.Foe.Person is null && c.Foe.ForQuest is null) c.Forget(); Heal(); }
        Vector2 Flat(Vector3 v) => new(v.X, v.Z);
        async Task To(Vector2 at, float yaw = 0) { Stand(_world.On(at.X, at.Y), yaw); for (var i = 0; i < 8 || !_world.Far!.Solid(_player.Position); i++) { _towns.Step(0.02f, _player.Position, 0, false); await Frame(); } var land = _world.On(at.X, at.Y); Stand(land with { Y = _world.Floor(land + Vector3.Up * 0.5f) }, yaw); await Run(0.1f); }
        // Near a place, where nothing stands in the way, and looking at it.
        async Task By(Vector2 at, float off) { for (var i = 0; i < 16; i++) { var p = at + Vector2.FromAngle(i * Mathf.Tau / 16) * off; if (i < 15 && Flat(_world.Clear(_world.On(p.X, p.Y), 0.5f)).DistanceTo(p) > 0.05f) continue; await To(p, Mathf.Atan2(at.X - p.X, at.Y - p.Y)); return; } }
        void Press(string id) { var from = _talk?.Choices ?? _quests?.Choices; if (from?.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", from?.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        void CloseAll() { if (_talk is not null) CloseTalk(); if (_quests is not null) CloseQuests(); if (_bag is not null) CloseBag(); }

        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); await Run(0.2f); var land = _world.Wide!; var plans = land.Towns.Where(t => t.Place.Kind == PlaceKind.Haven).ToDictionary(t => t.Place.Id);
        async Task Fresh(int day)
        {
            CloseAll(); CloseFallen(); var born = Holding(null); born.World = _fight.Life.World! with { }; BeginLife(born); await Frame(); today = day; Hour(12); LookAtBoard(); _fight.Life.Belongings!.Coin = 0; foreach (var f in _content.Factions.Factions) _fight.Life.Standings[f.Id] = new Soulbound.Rules.Standing();
        }
        async Task Talk(string id)
        {
            CloseAll(); var town = _content.People.ById[id].Home; var plan = plans.GetValueOrDefault(town); var gap = 1.1f; if (plan is not null && !_folk.All.Any(p => p.Def.Id == id)) { await To(land.Here(plan.Place.X, plan.Place.Z) + Vector2.Right * 4); await Run(2, null, () => _folk.Stands(_player.Position)); }
            var p = _folk.All.First(p => p.Def.Id == id); var stands = p.At(_world.Sky.Hour); if (p.Led is null && stands.Indoors) { Hour(12); stands = p.At(12); } var spot = p.Led is { } led ? Flat(led) : stands.At;
            for (var i = 0; i < 12; i++) { var turn = stands.Yaw + (i + 1) / 2 * (i % 2 == 0 ? 1 : -1) * Mathf.Tau / 12; var at = spot + new Vector2(Mathf.Sin(turn), Mathf.Cos(turn)) * gap; var (x, z) = land.There(at.X, at.Y); if ((plan?.Blocks(x, z, 0.45) ?? !_world.Free(at, 0.45f)) || _folk.All.Any(q => q != p && q.Visible && Flat(q.Position).DistanceTo(at) < 1.2f)) continue; await To(at, turn + Mathf.Pi); Quiet(); break; }
            await Once(new Intent { Use = true }); if (_talk?.Who.Id != id) Check($"{id} talks when spoken to: \"{_hud.Offered}\", near {_folk.Near(_player.Position)?.Def.Id}, peace {_fight.AtPeace}, talk {_talk?.Who.Id}", false);
        }
        async Task Deal(Creature c, bool spare)
        {
            if (!c.Foe.Alive) return; await By(Flat(c.Position), 2.2f + c.Bulk); if (!c.Angry && !c.Foe.GaveUp) c.Provoke(); await Run(0.05f);
            c.Foe.Hp = Math.Min(c.Foe.Hp, c.Foe.MaxHp * 0.205); for (var i = 0; i < 40 && c.Foe.Fights; i++) { if (i % 10 == 0) _fight.Inflict(c.Foe, "bleed", 1); Heal(); await Run(0.25f); }
            if (!c.Foe.Alive) return;
            if (!spare) { c.Foe.Hp = Math.Min(c.Foe.Hp, 1); for (var i = 0; i < 80 && c.Foe.Alive; i++) { Heal(); if (i % 8 == 0) await By(Flat(c.Position), 1.3f + c.Bulk); _player.Yaw = Mathf.Atan2(c.Position.X - _player.Position.X, c.Position.Z - _player.Position.Z); await Once(new Intent { Attack = true }); await Run(0.4f); } return; }
            if (c.Yields) { await By(Flat(c.Position), 1.6f + c.Bulk * 0.5f); await Once(new Intent { Use = true }); } else { await By(Flat(c.Position), 40); await Run(1); }
        }
        async Task Calm() { for (var i = 0; i < 40 && _fight.InFight; i++) { Quiet(); await Run(0.5f); } }
        // The board of the town, wherever that hangs. Those that aren't quests are what is wanted here.
        async Task<List<int>> Board(string town)
        {
            CloseAll(); if (town == People.TownHome) { await To(BoardAt + new Vector2(0, 1.2f), Mathf.Pi); OpenQuests(QuestScreen.Shows.Board); } else { await Talk(Soulbound.Rules.Townsfolk.Id(town, "clerk")); Press("needs"); } await Run(beat);
            return [.. _quests!.Choices.Keys.Where(k => k.StartsWith("bounty:")).Select(k => int.Parse(k[7..]))];
        }
        WorldGroup G(int number) => _herds![number]; string Tier(int n) => _content.Creatures[G(n).Creature].Tier; string Name(int n) => _content.Name("creature", G(n).Creature);
        async Task Take(string town, int n) { Press($"bounty:{n}"); await Run(beat); var reads = _quests!.Reads; Check($"{town}: {reads}", reads.Contains(Name(n)) && reads.Contains(G(n).Level.ToString()) && !reads.Contains("bounty.") && Ui.Spilling(_quests).Count == 0 && reads.Contains(_content.Name("area", G(n).Area)) != (Tier(n) == "calamity")); Press("take"); await Run(beat); Check("  it is taken on", _fight.Life.Towns.Bounties.ContainsKey(n) && _quests.Choices.ContainsKey($"bounty:{n}") && _quests.Choices.ContainsKey("give_up")); CloseAll(); }
        // To where it lives, from the side on which one can stand.
        async Task<Creature> Meet(int n) { var at = land.Here(G(n).X, G(n).Z); await By(at, 24); await Run(1, () => { Quiet(); return new Intent(); }); var c = OfHerd(n).FirstOrDefault(); Check($"  {Name(n)} is where it lives, {c?.Position.DistanceTo(_player.Position):0} m off: {string.Join(" / ", _hud.Tracked)}", c is { Solid: true }); return c!; }
        async Task Paid(string town, int n, int coin) { var had = _fight.Life.Belongings!.Coin; await Talk(Bounties.Clerk(_fight.Life, town).Id); Press($"bounty.{n}"); Check($"  the clerk pays {_fight.Life.Belongings.Coin - had} coin: {_talk?.Says}", _fight.Life.Belongings.Coin - had == coin && _talk!.Says.Contains(coin.ToString()) && !_talk.Choices.ContainsKey($"bounty.{n}")); CloseAll(); }

        foreach (var town in plans.Keys.Append(People.TownHome).Distinct().Order(StringComparer.Ordinal)) if (only is null || only.Contains(town))
        {
            await Fresh(0); var board = await Board(town); var strong = _fight.Life.Towns.Wanted!.Strong(town).Count; Check($"{town}: {string.Join(", ", board.Select(n => $"{Name(n)} {Tier(n)} {G(n).Level}"))}", board.Count == Math.Min(3, strong) + 1); if (board.Count < 2) continue;
            var pick = board[0]; await Take(town, pick); while (!_chart!.IsCompleted) await Frame(); OpenMap(); await Run(beat); await Frame(); await Frame(); Check($"  the map shows it: {string.Join(", ", _map!.Paper.Hunts.Select(h => h.Name))}", _map.Paper.Hunts.Count == 1 && _map.Paper.Hunts[0].Name == Name(pick)); CloseMap(); Check($"  and the corner of the screen says {string.Join(" / ", _hud.Tracked)}", HuntNote() is { } note && note.What.Contains(" m to the "));
            var c = await Meet(pick); if (c is null) continue; Check("  a light stands over it", _marks.ContainsKey($"foe:bounty:{pick}") || c.Angry); await Deal(c, false); await Run(20, () => { Quiet(); return new Intent(); }, () => !_fight.InFight && _fight.Life.Towns.Bounties[pick].Done); Check($"  it is done: {_hud.Told}", _fight.Life.Towns.Bounties[pick].Done && HuntNote() is null);
            await Calm(); await Paid(town, pick, _content.Quests.Bounties.Coin[Tier(pick)]); var left = await Board(town); Check($"  and the board has {left.Count} left", left.Count == board.Count - 1 && !left.Contains(pick)); CloseAll();
        }

        var one = plans.Keys.Where(t => t != People.TownHome).Order(StringComparer.Ordinal).First();
        if (Part("faster"))
        {
            // Who falls without the player is worth nothing to them, before it was taken on and after.
            await Fresh(1); var board = await Board(one); await Take(one, board[0]); var c = await Meet(board[0]); c.Vanish(); await Run(60, () => { Quiet(); return new Intent(); }, () => !_fight.Life.Towns.Bounties.ContainsKey(board[0])); Check($"somebody else was faster: {_hud.Told}", !_fight.Life.Towns.Bounties.ContainsKey(board[0]));
            var then = await Board(one); Check($"  and the board has another: {string.Join(", ", then)}, not {board[0]}", then.Count == board.Count && !then.Contains(board[0]));
        }
        if (Part("saving"))
        {
            await Fresh(2); var board = await Board(one); await Take(one, board[0]); var c = await Meet(board[0]); var back = SavedGame.Read(_content, Now().Write(_content)); BeginLife(back.Life!, again: true); await Frame(); PutBack(back); await Run(beat); c = OfHerd(board[0]).First(); Check($"a saved life still hunts it: {string.Join(" / ", _hud.Tracked)}", _fight.Life.Towns.Bounties.ContainsKey(board[0]) && HuntNote() is not null && c.Foe.Herd == board[0]);
            await Deal(c, false); back = SavedGame.Read(_content, Now().Write(_content)); BeginLife(back.Life!, again: true); await Frame(); PutBack(back); await Run(30, () => { Quiet(); return new Intent(); }, () => _fight.Life.Towns.Bounties[board[0]].Done); Check($"  and is paid for it after another save: {_hud.Told}", _fight.Life.Towns.Bounties[board[0]].Done); await Calm(); await Paid(one, board[0], _content.Quests.Bounties.Coin[Tier(board[0])]);
        }
        if (Part("boss"))
        {
            await Fresh(3); var board = await Board(one); var boss = board[^1]; await Take(one, boss); Check($"nobody says where {Name(boss)} is", HuntNote() is null && HuntSigns().Count == 0); var foe = Combat.MakeFoe(_content, _content.Creatures[G(boss).Creature], 1); foe.Herd = boss; foe.Hp = 1;
            for (var i = 0; i < 200 && foe.Alive; i++) { Heal(); if (_fight.StartSwing() is not null) _fight.SwingLands(foe); await Run(0.2f); } await Run(40, () => { Quiet(); return new Intent(); }, () => _fight.Life.Towns.Bounties[boss].Done); _fight.Life.Standings["slayers_lodge"].Now = 40; await Paid(one, boss, 375);
        }
        GD.Print(bad == 0 ? "The boards pay." : $"{bad} checks failed."); Closing.Quit(GetTree(), bad == 0 ? 0 : 1);
    }
}
