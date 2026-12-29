using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--amends": threatens and lies to people before a guard's eyes and makes it right again, in coin and by a job, and loses somebody. "--amend-shots=FOLDER" saves pictures of it too; "--only=NAME,NAME" for some of them.</summary>
public partial class Main
{
    private bool _tryAmends;
    private string? _amendShots;

    private async void TryAmends() { try { Closing.Quit(GetTree(), await PlayAmends()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayAmends()
    {
        const float beat = 1 / 60f; var bad = 0; var shots = _amendShots; var only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',');
        async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f && until?.Invoke() != true; t += beat) { Tick(beat, want?.Invoke() ?? new Intent()); await Frame(); } }
        async Task Once(Intent want) { var first = true; await Run(beat * 3, () => { var now = first ? want : new Intent(); first = false; return now; }); }
        void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        void Hour(double h) => _world.Age = WorldClock.AgeAt(_world.Days, h);
        Person Who(string id) => _folk.All.First(p => p.Def.Id == id);
        async Task Beside(Person p) { var (at, _, _, _) = p.At(_world.Sky.Hour); var to = Vector2.FromAngle(0); for (var i = 0; i < 16; i++) { to = Vector2.FromAngle(i * Mathf.Tau / 16); if (_world.Free(at + to * 1.4f, 0.5f) && _folk.All.All(o => o == p || !o.Visible || o.At(_world.Sky.Hour).At.DistanceTo(at + to * 1.4f) > 1.5f)) break; } var spot = _world.On(at.X + to.X * 1.4f, at.Y + to.Y * 1.4f); Stand(spot with { Y = _world.Floor(spot + Vector3.Up * 0.5f) }, Mathf.Atan2(-to.X, -to.Y)); await Run(0.3f); }
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        void Calm() { foreach (var c in _creatures) { c.Forget(); if (c.Kind == Kind.Battlemage) c.MoveTo(_world.On(Land.Town.X, Land.Town.Y + 400)); } }
        async Task Save(string name)
        {
            if (shots is null || only is not null && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        async Task Talk(Person p) { await Beside(p); await Once(new Intent { Use = true }); if (_talk?.Who != p.Def) Check($"{p.Called} can be talked to, not {_talk?.Who.Id ?? "nobody"}", false); }
        string Can() => string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? []);
        double Crown() => Reputation.Of(_fight.Life, Reputation.TownRuler); int Coin() => _fight.Life.Belongings!.Coin;
        async Task Begin(string race = "human") { _race = race; BeginLife(Holding(null)); await Frame(); Hour(12); await Run(0.2f); Calm(); _fight.Life.Belongings!.Coin = 500; }
        void NextDay() { _fight.Life.ClockMinutes += _content.Config.Spec.Time.InGameDayRealMinutes; }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        await Frame(); await Frame(); await Begin();

        // A guard who sees a threat asks for a fine as soon as the talk is over.
        var jory = Who("jory_latch"); var maud = Who("maud_kersey"); var posy = Who("posy_millard"); var crown = Crown(); maud.Led = maud.Position; await Talk(jory); maud.Led = _player.Position + new Vector3(2.5f, 0, 2.5f); await Run(0.1f); Press("ask.self"); Press("threaten"); Check($"a threat a guard saw costs {crown - Crown():0.#}, and the fine is {_fight.Fine}", Crown() == crown - 3 && _fight.Fine == 30);
        Check("nobody asks while the talk goes on", _talk?.Who == jory.Def); _talk!.Close(); await Run(0.3f); Check($"then a guard does: {_talk?.Says}", _talk is not null && Can() == "pay, outside"); await Run(0.3f); await Save("fine"); Check("every button holds its words", _talk is not null && Ui.Spilling(_talk).Count == 0);
        _talk?.Close(); await Run(0.2f); Check("nobody walks away from it", _talk is not null); var coin = Coin(); Press("pay"); await Run(0.3f); Check($"paid {coin - Coin()} coin, and half is back: {Crown() - crown:0.#}", _talk is null && Coin() == coin - 30 && Crown() == crown - 1.5 && _fight.Fine == 0);
        await Talk(jory); Check($"he hasn't forgotten: {_talk?.Says}  {string.Join(", ", _talk?.Choices.Keys.ToArray() ?? [])}", _talk is not null && _talk.Choices["amends"].Disabled); _talk?.Close(); await Run(0.2f);
        NextDay(); await Talk(jory); Press("amends"); await Run(0.4f); await Save("amends"); Check($"a day later he says: {_talk?.Says} ({Can()})", Can() == "pay, work, back" && Ui.Spilling(_talk!).Count == 0); coin = Coin();
        _talk?.Close(); Check("one step back is the talk", _talk is not null && _talk.Choices.ContainsKey("chat")); Press("amends"); Press("pay"); await Run(0.1f); Check($"{coin - Coin()} coin: {_talk?.Says} ({_talk?.Note})", Coin() == coin - 60 && People.Feels(_fight.Life, jory.Def) == Feeling.Stranger && Crown() == crown - 1.5 && !_talk!.Choices.ContainsKey("amends")); await Save("forgiven"); _talk?.Close(); await Run(0.2f);

        // Whoever won't pay goes outside, and comes back a day later.
        await Begin(); await Talk(jory); maud.Led = _player.Position + new Vector3(2.5f, 0, 2.5f); await Run(0.1f); Press("ask.self"); Press("threaten"); _talk!.Close(); await Run(0.3f); Press("outside"); await Run(0.5f);
        var at = new Vector2(_player.Position.X, _player.Position.Z); Check($"outside, {at.DistanceTo(Land.Town):0} m from the square: {Reputation.TownOpen(_fight.Life)}", _talk is null && at.DistanceTo(Land.Town) > Land.TownRadius && !World.InTown(_player.Position) && !Reputation.TownOpen(_fight.Life)); await Save("outside"); maud.Led = null;
        OpenBag(); _bag!.Standing!.EmitSignal(BaseButton.SignalName.Pressed); await Run(0.3f); Check($"the page says so: {_bag.Rows[0]}", _bag.Rows[0].Contains("shut")); await Save("standing-shut"); CloseBag();
        await Run(12); Check($"nobody attacks there, health {_fight.Life.Hp:0}", !_fight.InFight && !_fight.Fallen); await Talk(Who("nan_sedge")); Check($"the trader at the gate still deals: {Can()}", _talk!.Choices.ContainsKey("trade")); _talk.Close(); await Run(0.2f);
        await Talk(posy); Check($"in the town they say: {_talk?.Says} ({Can()})", Can() == "leave, attack"); _talk?.Close(); await Run(0.2f); await Talk(jory); Check($"and {jory.Called} would only hear one thing: {string.Join(", ", _talk!.Choices.Keys)}", string.Join(", ", _talk.Choices.Keys) == "amends, leave, attack"); _talk.Close(); await Run(0.2f);
        NextDay(); await Talk(posy); Check($"a day later: {_talk?.Says}", _talk!.Choices.ContainsKey("chat")); _talk.Close(); await Run(0.2f);

        // A lie, and an honest job to make up for it.
        await Begin(); var agna = Who("agna_grist"); crown = Crown();
        for (var i = 0; i < 30 && _fight.Life.Wrongs.Count == 0; i++) { _fight.Ask(agna.Def, new RequestDef { Id = $"try{i}", Size = "great" }, _content.People.Manners.First(m => m.Kind == "lie")); } Check($"a lie that was caught: {Crown() - crown:0.#}", Crown() == crown - 5); await Run(1); Check("no guard comes for a lie", _talk is null);
        NextDay(); await Talk(agna); Press("amends"); Press("work"); await Run(0.4f); var held = _fight.Life.Quests.Held.SingleOrDefault(); Check($"she wants {held?.Id}: {_talk?.Says} ({_talk?.Note})", held?.For == agna.Def.Id && _talk!.Choices["amends"].Disabled && Ui.Spilling(_talk).Count == 0 && (_talk.Says == _content.Strings[$"quest.{held.Id}.ask"]) == (People.Now(_fight.Life, _content.Quests.ById[held.Id].Giver).Id == agna.Def.Id)); await Save("job"); _talk?.Close(); await Run(0.2f); if (held is null) return 1;
        OpenQuests(QuestScreen.Shows.Held); await Run(0.2f); Check($"the page of quests says: {_quests!.Reads}", _quests.Reads.Contains("Makes up for") && !_quests.Reads.Contains("Pays ")); await Save("job-page"); CloseQuests();
        var def = Quests.Def(_fight.Life, held); var way = def.Steps[0].Ways[0]; if (way.Material is { } m) _fight.Life.Belongings!.Goods[m] = way.Count; coin = Coin(); if (way.Night) Hour(23);
        foreach (var spot in way.At) { Stand(SpotAt(spot), 0); await Run(0.2f); await Once(new Intent { Use = true }); await Run(0.2f); }
        foreach (var who in way.With is { } one ? [one] : way.Who) { await Talk(Who(who)); Press(way.Does == "ask" ? $"quest.{held.Id}.{way.Id}" : $"quest.{held.Id}"); _talk?.Close(); await Run(0.2f); }
        Check($"done: {Crown() - crown:0.#}, {Coin() - coin} coin, regard {People.Regard(_fight.Life, agna.Def)}", Crown() == crown - 2.5 && Coin() == coin && People.Regard(_fight.Life, agna.Def) == 0 && _fight.Life.Wrongs.Count == 0 && _fight.Life.Counter(Counters.PeopleMadeRight) == 1); await Save("job-done");

        // Somebody dies.
        await Begin(); var hollis = Who("hollis_furrow"); var greta = Who("greta_furrow"); await Beside(hollis); Check("he is there", hollis.Visible); _fight.Dies(hollis.Def, false, []); _fight.HearLastWords(hollis.Def); await Run(0.2f); Check("and then he isn't, and nobody can talk to him", !hollis.Visible && _folk.Near(hollis.Position) != hollis);
        await Talk(greta); await Run(0.4f); Check($"she says: {_talk?.Says} ({Can()})", _talk!.Says.Contains(hollis.Called) && _talk.Choices.ContainsKey("words") && Ui.Spilling(_talk).Count == 0 && !_talk.Choices.Keys.Any(k => k.StartsWith("take."))); await Save("mourning"); Press("words"); await Run(0.1f); Check($"his last words: {_talk.Says} ({_talk.Note}), regard {People.Regard(_fight.Life, greta.Def)}", People.Regard(_fight.Life, greta.Def) == 5 && !_talk.Choices.ContainsKey("words")); _talk.Close(); await Run(0.2f);
        await Begin(); Check("a new life finds everybody alive", !_fight.Life.Dead.Any()); _fight.Dies(posy.Def, true, ["jory_latch"]); NextDay(); await Talk(Who("tibb_millard")); Check($"one whose killer is known: {_talk?.Says}", _talk!.Says.Contains(posy.Called) && People.Feels(_fight.Life, Who("tibb_millard").Def) == Feeling.Enemy); await Run(0.4f); await Save("blamed"); _talk.Close();
        GD.Print(bad == 0 ? "All amends work." : $"{bad} things went wrong."); return bad == 0 ? 0 : 1;
    }
}
