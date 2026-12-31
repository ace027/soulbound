using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--oaths": swears oaths at the wayshrine, is warned, breaks one, stands in the sun with another, and swears two more before the next life. It prints what worked. "--oath-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _tryOaths;
    private string? _oathShots;

    private async void TryOaths() { try { Closing.Quit(GetTree(), await PlayOaths()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlayOaths()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } await Frame(); }
        async Task Wait(float seconds, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 0.05f) { Tick(0.05f, new Intent()); await Frame(); } }
        async Task Save(string name)
        {
            if (_oathShots is null) return; Directory.CreateDirectory(_oathShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_oathShots, name + ".png")); RenderingServer.RenderLoopEnabled = false;
        }
        void Hit(Button b) { if (b.Disabled) throw new InvalidOperationException($"\"{b.Text}\" can't be pressed"); b.EmitSignal(BaseButton.SignalName.Pressed); }
        bool Fits(Node page) { var spills = Ui.Spilling(page); foreach (var s in spills) GD.Print($"     too small: {string.Join(" / ", s.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text))}"); return spills.Count == 0; }
        if (_oathShots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); BeginLife(Holding(null)); await Frame(); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.4f); var life = _fight.Life;
        void Quiet() { foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(_player.Position) < 60) c.MoveTo(c.Position + new Vector3(120, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(40); life.Hp = LifeEngine.Derive(life).MaxHp; life.Motes = LifeEngine.Derive(life).MaxMotes; }

        // At the shrine.
        Teach(life, ["ember_bolt", "gust_step"]); Stand(_world.Shrines[0] + new Vector3(0, 0, 3.2f), Mathf.Pi); Quiet(); await Run(0.2f); await Run(Beat, () => new Intent { Use = true });
        if (_world.Wide is not null) { for (var i = 0; i < 1200 && _map is null; i++) { await Frame(); if (i % 20 == 0) await Run(Beat, () => new Intent { Use = true }); } Check($"the map offers it: \"{_map?.ToOaths?.Text}\"", _map?.ToOaths is not null); await Save("shrine"); Hit(_map!.ToOaths!); }
        Check("the page is open, and the map is gone", _vowing is not null && _map is null); if (_vowing is null) return 1; var page = _vowing; await Frame(); foreach (var row in page.Rows) GD.Print($"     {row}");
        Check($"it shows {page.Rows.Count} oaths, and what waits can't be pressed: {string.Join(", ", page.Choices.Keys)}", page.Rows.Count == _content.Oaths.Oaths.Count && !_content.Oaths.Oaths.Any(o => (o.Waits is not null || o.NeedsOthers) && page.Choices.Keys.Any(k => k.StartsWith(o.Id)))); Check("everything fits", Fits(page)); await Save("page");
        Hit(page.Choices["one_flame:fire"]); await Frame(); Check("the first press only asks", !life.Vows.Any && page.Choices["one_flame"].Text == Ui.Word(_content, "oath.sure")); await Save("sure"); Hit(page.Choices["one_flame"]); await Frame(); Check($"the second swears: {string.Join(", ", life.Vows.Named)}", life.Vows.Named.SequenceEqual(["one_flame:fire"]));
        Check("the Null Oath can't stand beside it", !page.Choices.ContainsKey("null_oath")); Hit(page.Choices["night_oath"]); await Frame(); Hit(page.Choices["night_oath"]); await Frame(); Check("two at most", life.Vows.Kept.Count() == 2 && page.Choices.Count == 0); await Save("sworn"); Hit(page.Shut); await Frame(); Check("it closes, and the world goes on", _vowing is null && !GetTree().Paused);

        // Under the sun, and under something.
        life.Motes = LifeEngine.Derive(life).MaxMotes; Stand(_world.On(3, 40), 0); Quiet(); await Run(3); var danger = _fight.OathsInDanger.FirstOrDefault(); Check($"a clock runs in the sun: {danger.Oath}, {danger.SecondsLeft:0} s", danger.Oath == "night_oath" && danger.SecondsLeft < 58); await Save("sun");
        Vector3? shade = null; for (var x = -100; x <= 100 && shade is null; x += 2) for (var z = -100; z <= 100 && shade is null; z += 2) { var at = _world.On(x, z); if (Rays.Hit(_player, at + Vector3.Up * 2.2f, at + Vector3.Up * 40, out var roof, out _) && roof.Y - at.Y > 2.5f) shade = at; }
        if (shade is { } under) { Stand(under, 0); await Run(0.2f); Check($"under something at {under}: roofed {_fight.Roofed}", _fight.Roofed); await Run(7); Check($"after a while there the clock is gone: {_fight.OathsInDanger.Count}", _fight.OathsInDanger.Count == 0); } else GD.Print("     nothing to stand under");
        _world.Hold = new SkyNow(0, Weather.Clear, Weather.Clear, 1); Stand(_world.On(3, 40), 0); await Run(70); Check("the night harms nobody", life.Vows.Kept.Count() == 2);

        // A warning, and a second time.
        Quiet(); int Bar(string id) => _fight.SkillBar.ToList().IndexOf(id) + 1; var said = ""; _fight.OathWarned += id => said += $"warned {id}. "; _fight.OathBroken += id => said += $"broken {id}. ";
        await Run(0.3f, () => new Intent { Skill = Bar("ember_bolt") }); await Run(2); Check($"fire is its own: \"{said}\", {life.Vows.Kept.First().Count} cast", said == "" && life.Vows.Kept.First().Count == 1); Quiet();
        await Run(Beat, () => new Intent { Skill = Bar("gust_step") }); await Run(0.3f); Check($"wind is held back: \"{said}\", the screen says \"{_hud.Noticed}\"", said == "warned one_flame. " && _hud.Noticed == Ui.Word(_content, "oath.warned", OathWords.Name(_content, "one_flame"))); await Save("warned");
        await Run(1.6f); await Run(Beat, () => new Intent { Skill = Bar("gust_step") }); await Run(0.5f); Check($"the second time it breaks: \"{said}\"", said == "warned one_flame. broken one_flame. " && life.Oathbreaker); await Save("broken");
        Quiet(); OpenSkills(); await Frame(); Check($"the page of skills: {string.Join(" / ", _skills!.Oaths)}", _skills.Oaths.Count == 2); Check("it fits", Fits(_skills)); await Wait(0.4f); await Save("skills"); CloseSkills(); await Frame();
        var kept = SavedGame.Read(_content, Now().Write(_content)); PickUpFrom(kept); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); life = _fight.Life; Check($"all of it is there after loading: {string.Join(", ", life.Vows.Named)}", life.Vows.Named.SequenceEqual(["night_oath"]) && life.Oathbreaker);

        // Before the next life.
        async Task<Creature> Meets(Func<Creature, bool> until) { var boar = _creatures.Where(c => c.Kind == Kind.Boar && c.Room < 0 && c.Foe.Alive).MinBy(c => c.Position.DistanceTo(_player.Position))!; boar.Reset(); await Frame(); Stand(boar.Position + new Vector3(0, 0, -2), 0); await Run(60, () => { if (!boar.Angry) { boar.Provoke(); if (boar.Position.DistanceTo(_player.Position) > 8) Stand(boar.Position + new Vector3(0, 0, -2), 0); } return new Intent(); }, () => until(boar)); return boar; }
        async Task Fall() { life = _fight.Life; life.PlayMinutes = Math.Max(life.PlayMinutes, 200); await Meets(_ => { life.Hp = Math.Min(life.Hp, 1); return _fallen is not null; }); Check("it falls", _fallen is not null); await Wait(1); _fight.LetGo(); await Wait(6, () => _drift is not null); await Wait(1); }
        await Fall(); Check($"the Drift names what was kept to the end: {string.Join(", ", _drift!.Soul.OathsKept)}", _drift.Soul.OathsKept.SequenceEqual(["night_oath"])); await Wait(14); await Save("drift"); _drift.BeReborn(); await Wait(6); _drift.PickBirthright(); await Wait(1); await Save("birth");
        Check($"under the birthrights: \"{_drift.ToOaths?.Text}\"", _drift.ToOaths is not null); Hit(_drift.ToOaths!); await Wait(0.2f); page = _drift.Vows!; Check($"a new body can swear: {string.Join(", ", page.Choices.Keys)}", page.Choices.ContainsKey("gentle_path")); await Save("birth-page");
        Hit(page.Choices["gentle_path"]); await Frame(); Check($"the pair is called hard: {page.Rows.Find(r => r.StartsWith(OathWords.Name(_content, "unbowed_oath")))}", page.Rows.Any(r => r.Contains(Ui.Word(_content, "oath.hard_together", OathWords.Name(_content, "gentle_path"))))); Hit(page.Choices["unbowed_oath"]); await Frame(); await Save("birth-pair"); Hit(page.Choices["gentle_path"]); await Frame();
        Check($"one is taken back: {string.Join(", ", _drift.Reborn!.Vows.Named)}", _drift.Reborn.Vows.Named.SequenceEqual(["unbowed_oath"])); Hit(page.Shut); await Wait(0.2f); await Save("birth-sworn"); _drift.Wake(); await Wait(3, () => _drift is null); TakeAny(); await Wait(0.4f); life = _fight.Life;
        Check($"it wakes with it: {string.Join(", ", life.Vows.Named)}", _drift is null && life.Vows.Kept.Single() is { Id: "unbowed_oath", AtBirth: true } && !life.Oathbreaker);

        // A lie, while they talk.
        said = ""; _fight.OathWarned += id => said += $"warned {id}. "; _fight.OathBroken += id => said += $"broken {id}. "; Check("the True Word can be sworn at a shrine", _fight.Swear("true_word") == OathRefusal.None);
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) Hit(b); else Check($"{id} can be pressed, not only {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }
        var posy = _folk.All.First(p => p.Def.Id == "posy_millard"); OpenTalk(posy); await Run(0.4f); Press("ask.news"); await Run(0.2f); Press("lie"); await Run(0.2f); Check($"a lie is held back, and nothing was asked: \"{said}\", \"{_talk!.Note}\"", said == "warned true_word. " && _talk.Note == Ui.Word(_content, "oath.warned", OathWords.Name(_content, "true_word")) && !_fight.Asked(posy.Def, _content.People.Requests[0]) && Ui.Spilling(_talk).Count == 0); await Save("lie");
        Press("ask.news"); await Run(0.2f); Press("lie"); await Run(0.2f); Check($"the next one breaks it: \"{said}\"", said == "warned true_word. broken true_word. " && life.Oathbreaker && _fight.Asked(posy.Def, _content.People.Requests[0])); CloseTalk();

        // A fight that is left.
        async Task Leave() { _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Meets(boar => _fight.InFight && boar.Foe.Fights && life.Hp < LifeEngine.Derive(life).MaxHp); life.Hp = LifeEngine.Derive(life).MaxHp; await Run(0.3f); var away = _player.Position + new Vector3(90, 0, 0); Stand(_world.On(away.X, away.Z), 0); await Run(60, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent(); }, () => !_fight.InFight); await Run(0.2f); }
        said = ""; life.Hp = LifeEngine.Derive(life).MaxHp; await Leave(); Check($"leaving a fight: \"{said}\", \"{_hud.Noticed}\"", said == "warned unbowed_oath. "); await Leave(); Check($"leaving another: \"{said}\"", said.EndsWith("broken unbowed_oath. ") && life.Oathbreaker);
        // Coin that is given away, and food that is one's own.
        BeginLife(Holding(null)); await Run(0.3f); life = _fight.Life; said = ""; _fight.OathWarned += id => said += $"warned {id}. "; _fight.OathBroken += id => said += $"broken {id}. "; Stand(_world.Shrines[0] + new Vector3(0, 0, 3.2f), Mathf.Pi); Quiet(); foreach (var id in new[] { "beggars_oath", "hunters_oath" }) Check($"{id} can be sworn at a shrine", _fight.Swear(id) == OathRefusal.None); life.Belongings!.Coin = 90; await Run(0.2f);
        void Evening() { life.PlayMinutes += SoulQuests.DayMinutes(_content); } Stand(_world.On(3, 40), 0); Quiet(); var kind = _folk.All.First(p => _fight.GiveCoin(p.Def, 1) == TalkUse.TooLittle); OpenTalk(kind); await Run(0.4f); Press("gift"); await Run(0.2f); Check($"coin can be given: {string.Join(", ", _talk!.Choices.Where(c => c.Key.StartsWith("give.coin")).Select(c => c.Value.Text))}", _talk.Choices.ContainsKey("give.coin.90")); Press("give.coin.50"); await Run(0.2f); Check($"{life.Belongings.Coin} coin are left: \"{_talk.Note}\"", life.Belongings.Coin == 40); CloseTalk();
        Evening(); await Run(0.2f); Check($"40 are few enough: \"{said}\"", said == ""); life.Belongings.Coin = 51; Evening(); await Run(0.2f); Check($"51 are not: \"{said}\", \"{_hud.Noticed}\"", said == "warned beggars_oath. " && _hud.Noticed == Ui.Word(_content, "oath.warned_owned", OathWords.Name(_content, "beggars_oath"))); Evening(); await Run(0.2f); Check($"nor on the next evening: \"{said}\"", said.EndsWith("broken beggars_oath. "));
        said = ""; Quiet(); life.Belongings.Goods["boar_meat"] = 1; life.Belongings.Goods["apple"] = 1; var pie = _content.Recipes[Crafting.DishId("boar_meat", "apple")]; life.Belongings.Goods[pie.Makes] = 2; OpenBag(); await Frame(); _bag!.Open.Find(o => o.Name.StartsWith(_content.Name("material", pie.Makes))).On.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); Check($"the page of things says whose it is: \"{_bag.What}\"", _bag.What.Contains(Ui.Word(_content, "bag.hunted", 0)) && Fits(_bag)); CloseBag();
        var fire = _stations.All.First(x => x.Id == Crafting.CookingFire); Stand(fire.At + fire.Look.GlobalBasis.Z.Normalized() * 1.6f, 0); await Run(0.2f); OpenCraft(fire); await Frame(); _craft!.Open.Find(o => o.What.Id == pie.Id).On.EmitSignal(BaseButton.SignalName.Pressed); await Frame(); Check($"and the fire warns: \"{_craft.Ways}\"", _craft.Ways.Contains(Ui.Word(_content, "craft.oath", OathWords.Name(_content, "hunters_oath"))) && Fits(_craft)); CloseCraft();
        Quiet(); Check("the first bite is held back", _fight.Use(pie.Makes) == ItemUse.Oath && said == "warned hunters_oath. "); await Run(2); _fight.Use(pie.Makes); Check($"the second breaks it: \"{said}\"", said == "warned hunters_oath. broken hunters_oath. ");
        GD.Print(bad == 0 ? "All of the oaths work." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
