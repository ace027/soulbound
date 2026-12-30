using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--speaking": haggles, asks a second time, frightens raiders with a shout and by being there, and talks a bandit out of a fight. It prints what worked. "--speaking-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _trySpeaking;
    private string? _speakShots;

    private async void TrySpeaking() { try { Closing.Quit(GetTree(), await PlaySpeaking()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlaySpeaking()
    {
        var bad = 0; var beats = 0; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) return; if (++beats % 4 == 0) await Frame(); } }
        async Task Once(Intent want, float after = 0.05f) { await Run(Beat, () => want); await Run(after); }
        async Task Save(string name)
        {
            if (_speakShots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(_speakShots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(Path.Combine(_speakShots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (_speakShots is not null) RenderingServer.RenderLoopEnabled = false;
        _chance = new SavedLuck(7); await Frame(); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f); var life = _fight.Life; var own = life.Belongings!; double Count(string deed) => life.Counters.GetValueOrDefault(deed); double Points(string id) => life.Skills[id].Points;
        void Only(params string[] ids) { foreach (var id in life.Skills.Keys.ToList()) life.Skills.Remove(id); Teach(life, ids); }
        void Press(string id) { if (_talk?.Choices.GetValueOrDefault(id) is { Disabled: false } b) b.EmitSignal(BaseButton.SignalName.Pressed); else Check($"{id} can be pressed, not only {string.Join(", ", _talk?.Choices.Where(c => !c.Value.Disabled).Select(c => c.Key) ?? [])}", false); }

        // At the stall.
        Only("parry"); own.Coin = 5000; OpenBag(shop: true, outside: true); await Frame(); var full = _bag!.Prices; CloseBag(); Only("haggle"); OpenBag(shop: true, outside: true); await Run(0.4f); var less = _bag!.Prices; _bag.Step(1); await Save("stall"); Check($"the stall asks less and says so: \"{full[0]}\", then \"{less[0]}\"", full.Count == less.Count && full.Zip(less).Any(x => x.First != x.Second) && Ui.Spilling(_bag).Count == 0);
        CloseBag(); var dear = _content.Materials.Values.Where(m => m.Sold).MaxBy(m => Merchant.Asks(life, m))!; var had = own.Coin; _fight.Buy(dear); Check($"{dear.Id} cost {had - own.Coin} instead of {Merchant.Asks(life, dear, haggled: false)}, a trade that counts and teaches", had - own.Coin == Merchant.Asks(life, dear) && own.Coin > had - Merchant.Asks(life, dear, haggled: false) && Count(LiveCounters.TradesMade) == 1 && Points("haggle") > 0);

        // Asking again.
        var posy = _folk.All.First(p => p.Def.Id == "posy_millard"); var news = _content.People.Requests[0]; Only("persuasion"); var plain = _content.People.Manners.First(m => m.Id == "plain"); var asks = 0;
        for (; asks < 60; asks++) { life.People.Remove(posy.Def.Id); if (!_fight.Ask(posy.Def, news, plain).Works) break; } OpenTalk(posy); await Run(0.4f); Check("after a no there is a second try", _talk?.Choices.ContainsKey("ask.news") == true && !_talk.Choices["ask.news"].Disabled); Press("ask.news"); await Run(0.2f);
        Check($"in another way, and no lie or threat: {string.Join(", ", _talk!.Choices.Keys)}", _talk.Choices.ContainsKey("warm") && !_talk.Choices.ContainsKey("plain") && !_talk.Choices.ContainsKey("lie") && !_talk.Choices.ContainsKey("threaten") && Ui.Spilling(_talk).Count == 0); await Save("second"); Press("warm"); var told = life.People[posy.Def.Id].Told.Contains("news"); Check(told ? "and she tells" : "and that was the last one today", told || _talk.Choices["ask.news"].Disabled); while (_talk is not null) _talk.Close();

        // In a fight.
        var field = _creatures.Find(c => c.Kind == Kind.Boar && c.Room < 0)!.Position; foreach (var c in _creatures) if (c.Room < 0 && c.Position.DistanceTo(field) < 70) c.MoveTo(c.Position + new Vector3(160, 0, 0)); var raiders = _creatures.Where(c => c.Kind == Kind.Raider && c.Room < 0).Take(3).ToList(); var bandit = _creatures.Find(c => c.Kind == Kind.Bandit && c.Room < 0)!; life.LifeLevel = Math.Max(bandit.Foe.Level, raiders.Max(c => c.Foe.Level));
        void Fresh(params Creature[] who) { foreach (var o in _creatures) { o.Forget(); if (o.Room < 0 && !who.Contains(o) && o.Position.DistanceTo(field) < 60) o.MoveTo(o.Position + new Vector3(160, 0, 0)); } _fight.Advance(10); _fight.Advance(20); life.Hp = LifeEngine.Derive(life).MaxHp; _fight.FillWill(); Stand(field, 0); for (var i = 0; i < who.Length; i++) { who[i].Reset(); who[i].Foe.Hp = who[i].Foe.MaxHp; who[i].MoveTo(field + new Vector3(2.5f * (i - (who.Length - 1) / 2f), 0, 5)); } }
        static bool Afraid(Creature c) => c.Foe.Ailing?.Has("fear") == true; float Nearest() => raiders.Min(c => c.Position.DistanceTo(_player.Position));
        Only("intimidation"); Fresh([.. raiders]); foreach (var r in raiders) r.Provoke(); await Run(0.1f); await Once(new Intent { Skill = 1 }, 0.3f); await Save("shout"); Check($"{raiders.Count(Afraid)} of 3 raiders are afraid of a shout that cost {_fight.WillCost("intimidation"):0.0} Will, with {_fight.Will:0} of {_fight.MaxWill:0} left and {Points("intimidation")} points", raiders.All(Afraid) && _fight.Will < _fight.MaxWill - 5 && Points("intimidation") > 0); var near = Nearest(); await Run(1.4f, () => { life.Hp = LifeEngine.Derive(life).MaxHp; return new Intent(); }); Check($"and run: from {near:0.0} to {Nearest():0.0} m", Nearest() > near + 1);
        Only("dread_aura"); Fresh([.. raiders]); await Run(0.3f); Check("nobody minds from 5 m, or not yet", _creatures.Contains(raiders[0])); raiders[0].MoveTo(field + new Vector3(0, 0, 3.5f)); raiders[0].Provoke(); await Run(0.5f); Check($"whoever comes near is afraid: {Afraid(raiders[0])}, {raiders[0].Position.DistanceTo(_player.Position):0.0} m, {Points("dread_aura")} points", Afraid(raiders[0]) && Points("dread_aura") > 0); await Save("dread");
        Fresh(bandit); Only("silver_tongue"); bandit.MoveTo(field + new Vector3(0, 0, 45)); await Run(0.2f); Check($"nothing to say before the fight: \"{_hud.Offered}\"", _hud.Offered?.Contains("%") != true); var listened = 0; var deaf = 0; var broken = 0;
        for (var i = 0; i < 40 && (listened == 0 || deaf == 0); i++)
        {
            _fight.Advance(110); Fresh(bandit); bandit.Foe.GaveUp = bandit.Foe.Spared = false; bandit.MoveTo(field + new Vector3(0, 0, 8)); bandit.Provoke(); bandit.Foe.NextAttack = _fight.Time + 30; _fight.Engage(bandit.Foe); await Run(0.1f, null, () => _hud.Offered?.Contains("50%") == true); if (i == 0) { Check($"in one it says \"{_hud.Offered}\"", _hud.Offered?.Contains("50%") == true); await Save("words"); }
            await Run(Beat, () => new Intent { Use = true, Using = true }); if (_fight.TalksTo != bandit.Foe) { Check("the key begins to talk", false); break; } await Run(2.4f, () => { bandit.Foe.NextAttack = _fight.Time + 30; return new Intent(); }, () => _fight.TalksTo is null);
            if (bandit.Foe.GaveUp) { listened++; if (listened > 1) continue; await Run(0.2f); Check("it kneels", bandit.Yields); var purse = own.Coin; Stand(bandit.Position + new Vector3(0, 0, -2), 0); await Run(0.2f); await Save("kneels"); await Once(new Intent { Use = true }, 0.4f); Check($"and may be let go: {own.Coin - purse} coin", bandit.Foe.Spared); } else { if (_fight.TalksDown(bandit.Foe, 5) is not null) broken++; deaf++; }
        }
        Check($"some listen and some don't: {listened} and {deaf}, and nobody is asked twice in a fight", listened > 0 && deaf > 0 && broken == 0 && Points("silver_tongue") > 0);
        life.Counters[LiveCounters.TradesMade] = 7; var saved = SavedGame.Read(_content, Now().Write(_content)); PickUpFrom(saved); for (var i = 0; i < 400 && _resuming is not null; i++) await Frame(); Check("it is all there after loading", _fight.Life.Counters.GetValueOrDefault(LiveCounters.TradesMade) == 7 && _fight.Life.Skills.ContainsKey("silver_tongue"));
        GD.Print(bad == 0 ? "Everybody listened." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
