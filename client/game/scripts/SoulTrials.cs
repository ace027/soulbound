using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--soul-trial=FOLDER": lives, dies and is reborn with the soul light on, says whether the light followed, and saves a few pictures. "--only=play", "--only=death" or "--only=quests" does a part of it: the last one is about soul quests, the page of the soul and what its skills change in the Drift. and "--only=drift" takes one picture of the Drift. Needs "--fixed-fps 60", and "--headless" leaves out the pictures.</summary>
public partial class Main
{
    private string? _soulTrial;

    private async void TrySoulLight()
    {
        try { Closing.Quit(GetTree(), await PlaySoulLight()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); }
    }

    private async Task<int> PlaySoulLight()
    {
        if (DisplayServer.GetName() != "headless") Directory.CreateDirectory(_soulTrial!);
        var bad = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
        // Waiting where nothing needs fine steps: the light alone, or the pages between lives.
        void Glow(float seconds) { for (var t = 0f; t < seconds; t += Beat) _player.Aura.Step(Beat); }
        async Task Wait(float seconds, Func<bool>? until = null) { for (var t = 0f; t < seconds && until?.Invoke() != true; t += 0.05f) { Tick(0.05f, new Intent()); await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); } }
        async Task Save(string name)
        {
            if (DisplayServer.GetName() == "headless") return;   // the checks alone go much faster
            RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(_soulTrial!, name + ".jpg"), 0.94f); RenderingServer.RenderLoopEnabled = false;
        }
        static float Apart(Color a, Color b) => new Vector3(a.R - b.R, a.G - b.G, a.B - b.B).Length();
        SoulLight Now() => SoulLight.Of(_content, _soul, _fight.Life);
        void Press(Key key) { foreach (var down in new[] { true, false }) Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = down }); }
        RenderingServer.RenderLoopEnabled = false; _world.Hold = new SkyNow(10, Weather.Clear, Weather.Clear, 1); await Run(0.2f);

        var only = Array.Find(OS.GetCmdlineUserArgs(), a => a.StartsWith("--only="))?[7..];
        if (only is null or "play") await Play(); if (only is null or "death") await Die(); if (only is null or "quests") await Remember(); if (only == "drift") { Live("melee", 30); Live("magic", 50); Live("cruelty", 12); EnterDrift(); await Wait(16); await Save("drift"); }
        GD.Print(bad == 0 ? "The soul light did as it should." : $"{bad} checks failed."); return bad;

        void Live(string tag, int times) { for (var i = 0; i < times; i++) LifeEngine.AddEvent(_fight.Life, [tag], 5, 1, $"{tag}-{i}", 1, 1); }

        async Task Play()
        {
            var born = _player.Aura.Tint; Check($"a new soul is pale: #{born.ToHtml(false)}", Now().First is null && born.S < 0.1f);
            var boar = _creatures[1]; Stand(boar.Position + new Vector3(0, 0, -2.2f), 0); boar.Provoke(); boar.Foe.Hp = 1; var struck = false; _player.Struck += (_, _, _) => struck = true;
            await Run(6, () => new Intent { Attack = true }, () => struck); await Save("1-first-blow");
            await Run(8, () => { _fight.Life.Hp = LifeEngine.Derive(_fight.Life).MaxHp; return new Intent { Attack = !_fight.InFight || boar.Position.DistanceTo(_player.Position) < 3, Move = boar.Position.DistanceTo(_player.Position) > 2 ? (boar.Position - _player.Position) with { Y = 0 } : Vector3.Zero }; }, () => !boar.Foe.Alive); _fight.Advance(30); await Run(0.1f);
            Check($"one won fight colors it a little: {Now().First}, {Now().Fullness:0.00} of the soul", Now().First == "battle" && Now().Fullness is > 0 and < 0.5);

            foreach (var c in _creatures) c.Forget(); Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0.1f); _fight.Advance(30);
            await Run(0.4f); Live("melee", 40); var before = _player.Aura.Tint; Glow(0.6f); var soon = Apart(_player.Aura.Tint, before); Glow(12); var fighter = _player.Aura.Tint;
            Check($"it eases into its new color: #{before.ToHtml(false)} moved {soon:0.00} in half a second and {Apart(fighter, before):0.00} in twelve", soon < 0.4f * Apart(fighter, before)); await Save("2-fighter");
            Live("magic", 60); Glow(12); Check($"more magic than fighting turns it: {Now().First}, touched with {Now().Second}, #{_player.Aura.Tint.ToHtml(false)}", Now().First == "weaving" && Apart(_player.Aura.Tint, fighter) > 0.3f);
            _fight.Life.Mercy = _fight.Life.Cruelty = 20; Glow(8); Check($"mercy {Now().Mercy:0.00} and cruelty {Now().Cruelty:0.00} both stay", Now() is { Mercy: > 0.2, Cruelty: > 0.2 }); await Save("3-weaver-mercy-cruelty");
            OpenSkills(); if (_skills is not null) { await Run(0.5f); await Save("4-skills-page"); CloseSkills(); } Check("the skills page opened", _skills is null);

            _tryGifts = false;   // so that keys reach the game
            Press(Key.L); await Run(0.1f); Check("L puts the look away", !_player.Aura.Shown && !SquareLook.Wide); await Save("5-look-off"); Press(Key.L); await Run(0.1f); Check("L brings it back", _player.Aura.Shown && SquareLook.Wide);
            var own = _player.Aura.Tint; var tried = new HashSet<Color>(); for (var i = 0; i < 9; i++) { Press(Key.K); await Run(0.05f); tried.Add(_player.Aura.Tint); }
            Check($"K tries on {tried.Count} colors and comes back to its own", tried.Count == 6 && Apart(own, _player.Aura.Tint) < 0.03f); _tryGifts = true;
        }

        // What a soul remembers: nothing is told of hidden quests, a finished one is, and the soul's own skills change the Drift.
        async Task Remember()
        {
            void Hit(Button b) => b.EmitSignal(BaseButton.SignalName.Pressed); bool Fits(Node page) { var spills = Ui.Spilling(page); foreach (var s in spills) GD.Print($"     too small: {string.Join(" / ", s.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text))}"); return spills.Count == 0; }
            if (_drift is not null) throw new InvalidOperationException("still in the Drift"); foreach (var c in _creatures) c.Forget(); Stand(_world.Shrines[0] + new Vector3(1, 0, 8.6f), 0.1f); _fight.Advance(30); await Run(0.4f);
            _soul.Story.Tally.Clear(); _soul.Story.Known.Clear(); _soul.Story.Done.Clear(); _soul.Story.Skills.Clear(); OpenQuests(QuestScreen.Shows.Held); await Run(0.2f); Check("a new soul's quests lead nowhere else", _quests is { ToSoul: null }); CloseQuests();

            // Nine long lives are behind it, and this is the tenth.
            _soul.Lives = _soul.Story.CountedLives = 9; _soul.EssenceBank = 5000; SoulQuests.Note(_soul.Story, SoulTally.Lives, "humanoid", 9); _soul.Story.Skills.UnionWith(["wanderers_soul", "deathwalker", "sovereign_soul", "ouroboros", "eternal_flame"]); _soul.Story.Known.UnionWith(_content.Skills.Values.Where(s => s is { Tier: "basic" or "advanced" or "unique" }).Select(s => s.Id));
            var life = _fight.Life; life.PlayMinutes = 200; life.Skills["devourer"] = new SkillState { Id = "devourer" }; life.Bump(Counters.Kills); var boar = _creatures[3]; Stand(boar.Position + new Vector3(0, 0, -2), 0); boar.Provoke(); await Run(60, () => { _fight.Life.Hp = Math.Min(_fight.Life.Hp, 1); return new Intent(); }, () => _fallen is not null); await Wait(1); _fight.LetGo(); await Wait(6, () => _drift is not null); var drift = _drift!; await Wait(18);
            Check($"the tenth life finishes the long road: {string.Join(", ", drift.Soul.Finished.Select(q => q.Id))}", drift.Soul.Finished.Any(q => q.Id == "the_long_road")); Check($"the death leaves more: {drift.Soul.Death}, and {drift.Soul.DeathAgain}", drift.Soul.DeathAgain is not null); await Save("9-drift-finished");
            Hit(drift.ToPage!); await Wait(0.2f); var rows = drift.Page!.Rows; foreach (var row in rows) GD.Print($"     {row}"); var hidden = _content.Soul.Quests.Where(q => SoulQuests.State(_content, _soul.Story, q) == SoulQuestState.Hidden).ToList();
            Check($"its page has {rows.Count} panels and says nothing of {hidden.Count} hidden quests", hidden.Count > 5 && !rows.Any(r => hidden.Any(q => r.Contains(_content.Text("soul_quest", q.Id, "hint")) || r.Contains(_content.Text("soul_quest", q.Id, "deed"))))); Check("everything on it fits", Fits(drift.Page)); await Save("10-soul-page"); Hit(drift.Page.Shut); await Wait(0.1f); Check("it closes", drift.Page is null);
            var free = drift.Soul.EssenceLeft; Check($"Ouroboros offers {drift.Soul.Offers.Count(o => o.Imprint.Kind == ImprintKind.AnyEcho)} skills, folded away", drift.Fold is not null); Hit(drift.Fold!); await Wait(0.2f); Check("every imprint fits", Fits(drift)); await Save("11-reclaim");
            drift.Pick(new(ImprintKind.UniqueEcho, "devourer")); drift.Pick(new(ImprintKind.AnyEcho, "ember_touch")); Check("both echoes are free", drift.Soul.Chosen.Count == 2 && drift.Soul.EssenceLeft == free); drift.BeReborn(); await Wait(0.3f);
            Check($"three bodies stand to choose: {string.Join(", ", drift.Bodies.Keys)}", drift.Bodies.Count == 3 && drift.Reborn is null); Check("their words fit", Fits(drift)); await Save("12-bodies"); var body = drift.Bodies.Keys.Last(); Hit(drift.Bodies[body]); await Wait(1); Check($"it takes the {body}", drift.Reborn?.Race.Id == body); await Wait(1.5f); await Save("13-born");
            drift.PickBirthright(); drift.Wake(); await Wait(3, () => _drift is null); TakeAny(); await Wait(0.2f); life = _fight.Life; Check($"it wakes a {life.Race.Id} with {string.Join(", ", life.Skills.Values.Select(s => $"{s.Id} {s.Level}"))}", _drift is null && life.Race.Id == body && life.Skills["devourer"].Level == 1 && life.Skills["ember_touch"].Level == 3);
            _fight.Advance(30); await Run(0.4f); OpenQuests(QuestScreen.Shows.Held); await Run(0.2f); Check("the page of quests leads to the soul now", _quests?.ToSoul is not null); Hit(_quests!.ToSoul!); await Run(0.2f); var known = _quests.Page!.Rows; Check($"and an old soul remembers how skills are earned: {known.Count} panels", known.Count > 30); Check("they fit", Fits(_quests)); await Save("14-old-soul"); Hit(_quests.Page.Shut); CloseQuests(); Check("everything is closed", _quests is null);
        }

        async Task Die()
        {
            Live("melee", 30); Live("magic", 50); Live("mercy", 12);
            var last = SoulAura.ColorsOf(Now()).First; _fight.Life.Hp = 1; var boar = _creatures[2]; Stand(boar.Position + new Vector3(0, 0, -2), 0); boar.Provoke(); await Run(60, () => { _fight.Life.Hp = Math.Min(_fight.Life.Hp, 1); return new Intent(); }, () => _fallen is not null);
            Check("it falls", _fallen is not null); await Wait(3.5f); await Save("6-fallen"); _fight.LetGo(); await Wait(6, () => _drift is not null); Check("it reaches the Drift", _drift is not null); await Wait(14); await Save("7-drift");
            Check($"dying didn't change the color: #{last.ToHtml(false)}, #{SoulAura.ColorsOf(SoulLight.Of(_content, _soul, null)).First.ToHtml(false)}", Apart(last, SoulAura.ColorsOf(SoulLight.Of(_content, _soul, null)).First) < 0.03f);
            _drift!.BeReborn(); await Wait(6); _drift.PickBirthright(); _drift.Wake(); await Wait(3, () => _drift is null); TakeAny(); await Wait(0.2f); Check($"the next life, a {_fight.Life.Race.Id}, wears it: #{_player.Aura.Tint.ToHtml(false)}", _drift is null && _player.Aura.Shown && Apart(_player.Aura.Tint, last) < 0.03f); await Run(0.5f); await Save("8-next-life");
        }
    }
}
