using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>"--senses": looks for the weak spot of a boar, sees its blow coming sooner, hears it from behind, reads it, and sees spells and the dark, all in the real world. It prints what worked. "--senses-shots=FOLDER" saves pictures of it.</summary>
public partial class Main
{
    private bool _trySenses;
    private string? _senseShots;

    private async void TrySenses() { try { Closing.Quit(GetTree(), await PlaySenses()); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task<int> PlaySenses()
    {
        var bad = 0; var shots = _senseShots; void Check(string what, bool good) { if (!good) bad++; GD.Print($"{(good ? "ok  " : "FAIL")} {what}"); }
        async Task Run(float seconds, Func<Intent>? want = null, Func<bool>? until = null) { for (var t = 0f; t < seconds - 1e-4f; t += Beat) { Tick(Beat, want?.Invoke() ?? new Intent()); if (until?.Invoke() == true) break; await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); } }
        async Task Save(string name)
        {
            if (shots is null || OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(',') is { } only && !only.Contains(name)) return;
            Directory.CreateDirectory(shots); RenderingServer.RenderLoopEnabled = true; for (var i = 0; i < 3; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(shots, name + ".png")); GD.Print($"Saved {name}"); RenderingServer.RenderLoopEnabled = false;
        }
        if (shots is not null) RenderingServer.RenderLoopEnabled = false;
        var life = _fight.Life; void Whole() => life.Hp = LifeEngine.Derive(life).MaxHp; bool Shows(SenseKind kind) => _sensed.Exists(s => s.Kind == kind); void Only(params string[] ids) { foreach (var id in life.Skills.Keys.ToList()) life.Skills.Remove(id); Teach(life, ids); }
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); _world.Hold = new SkyNow(12, Weather.Clear, Weather.Clear, 1); await Run(0.3f); var hid = SignChoice.Hidden; SignChoice.Hidden = false;
        var boar = _creatures.Find(c => c.Kind == Kind.Boar && c.Room < 0)!; var field = boar.Position; foreach (var c in _creatures) if (c != boar && c.Room < 0 && c.Position.DistanceTo(field) < 70) c.MoveTo(c.Position + new Vector3(160, 0, 0));
        void Fresh(Creature c, float gap) { foreach (var o in _creatures) o.Forget(); _fight.Advance(10); _fight.Advance(20); Whole(); life.Motes = _fight.MaxMotes; c.Reset(); c.MoveTo(field + new Vector3(0, 0, gap)); c.Foe.Hp = c.Foe.MaxHp; Stand(field, 0); }

        // Without a sense there is nothing to see.
        Only("parry"); Fresh(boar, 3); boar.Provoke(); await Run(0.5f, () => { Whole(); return new Intent(); }); Check("without a sense nothing shows", _sensed.Count == 0 && _weakSpots.Values.All(s => !s.Visible) && _hud.FoeReads == "" && _hud.AetherSays == "");

        // The weak spot.
        Only("weak_point"); Fresh(boar, 3); boar.Toughen(1000); boar.Provoke(); await Run(0.2f); Check("a bow of light shows the weak spot", _weakSpots[boar].Visible && Shows(SenseKind.Weak)); await Save("weak-spot");
        var (creature, clock) = _fight.TellsApart!(boar.Foe); var side = WeakSpots.At(_content.Config.Assumed.Senses, creature, clock, out _); var way = _weakSpots[boar].Rotation.Y - boar.Yaw; Check($"on the side that counts, {side:0} degrees around", Mathf.Abs(Mathf.AngleDifference(way, Mathf.DegToRad((float)side))) < 0.01f);
        int Hits(bool onIt) { var n = 0; for (var i = 0; i < 400; i++) { Whole(); _fight.Effort.Recover(); var (number, now) = _fight.TellsApart!(boar.Foe); var at = WeakSpots.At(_content.Config.Assumed.Senses, number, now, out var since); if (_fight.StartSwing() is not { } swing) { _fight.Advance(0.1); i--; continue; } if (since < 1) { _fight.Advance(1); i--; continue; } if (_fight.SwingLands(boar.Foe, at + (onIt ? 0 : 180)) > 0 && _fight.CriticalBlow) n++; _fight.Advance(swing.Seconds + 0.01); } return n; }
        var there = Hits(true); var beside = Hits(false); Check($"of 400 blows {there} are critical there and {beside} on the other side", there is > 70 and < 130 && beside < 40);

        // Blows show sooner.
        async Task<float> Warned() { Fresh(boar, 2.2f); await Run(0.3f); boar.Provoke(); await Run(8, () => { Whole(); return new Intent(); }, () => boar.Mind.Mood == Mood.WindUp); var t = 0f; await Run(4, () => { Whole(); t += Beat; return new Intent(); }, () => boar.Mind.Mood != Mood.WindUp); return t; }
        Only("parry"); var usual = await Warned(); Only("foresight"); var sooner = await Warned(); Check($"a boar's blow shows {usual:0.00} s ahead, and {sooner:0.00} s with Foresight", Mathf.Abs(sooner - usual - 0.5f) < 0.05f);

        // Reading it.
        Only("analyze"); Fresh(boar, 4); _looksAt = null; boar.Provoke(); await Run(0.6f, () => { Whole(); return new Intent(); }); var early = _hud.FoeReads; await Run(0.8f, () => { Whole(); return new Intent(); }); Check($"after a second it is read: {_hud.FoeReads.Replace('\n', ' ')}", early == "" && _hud.FoeReads.Contains("health") && _hud.FoeReads.Contains("Armor")); await Save("read");
        Fresh(boar, 9.5f); await Run(1.3f); Check($"a calm one too, if one looks at it: {_hud.FoeReads}", _hud.FoeReads != "" && !boar.Angry);

        // Hearing.
        Only("keen_hearing"); Fresh(boar, -7); Stand(field, 0); boar.Provoke(); await Run(0.3f, () => { Whole(); return new Intent(); }); Check("one that comes from behind is heard", Shows(SenseKind.Moves)); await Save("heard");
        SignChoice.Hidden = true; await Run(0.1f); Check("the signs can be hidden", !Shows(SenseKind.Moves)); SignChoice.Hidden = false; Fresh(boar, 7); boar.Provoke(); await Run(0.4f, () => { Whole(); return new Intent(); }); Check("one in plain sight needs no sign", !Shows(SenseKind.Moves));

        // Magic.
        double Seen() => life.Counters.TryGetValue(LiveCounters.SpellsWitnessed, out var n) ? n : 0;
        {
            var wisps = Spawn(Kind.Wisps, field + new Vector3(0, 0, 100));
            Only("mana_sense"); boar.MoveTo(field + new Vector3(160, 0, 0)); Fresh(wisps, 6); await Run(0.4f); Check($"magic shows, and the land's: {_hud.AetherSays}", Shows(SenseKind.Magic) && _hud.AetherSays.StartsWith("Aether")); await Save("magic");
            Only("minds_eye"); var had = Seen(); wisps.MoveTo(field + new Vector3(0, 0, 160)); var guardian = Spawn(Kind.Guardian with { KeepsRoom = false }, field + new Vector3(0, 0, 9), Mathf.Pi); Fresh(guardian, 9); guardian.Provoke(); await Run(9, () => { Whole(); return new Intent(); }, () => Shows(SenseKind.Spell)); Check($"a spell is read before it comes: {_sensed.Find(s => s.Kind == SenseKind.Spell).Words}", Shows(SenseKind.Spell)); await Save("spell");
            await Run(4, () => { Whole(); return new Intent(); }, () => Seen() > had); Check("and has been witnessed", Seen() == had + 1);
        }

        // The dark.
        _world.Hold = new SkyNow(0, Weather.Clear, Weather.Clear, 1); foreach (var c in _creatures) { if (c.Room < 0 && c.Position.DistanceTo(field) < 70) c.MoveTo(field + new Vector3(200, 0, 0)); c.Forget(); } _fight.Advance(10); _fight.Advance(20); Whole(); Only("parry"); await Run(0.4f); await Save("night"); Only("night_vision"); await Run(0.4f); await Save("night-seen"); Check("somebody sees in the dark", _fight.Powers.SeesInDark);

        OpenSkills(); Teach(life, ["keen_hearing"]); _skills!.Close(); OpenSkills(); _skills!.Open["keen_hearing"].GrabFocus(); Check($"the Skills page can hide them: {_skills.Hides.Text}. {_skills.Told}", _skills.Hides.Visible && _skills.Hides.Text == "Hide the signs"); _skills.Hides.EmitSignal(BaseButton.SignalName.Pressed); Check("and shows them again", SignChoice.Hidden && _skills.Hides.Text == "Show the signs"); await Save("page"); _skills.Close();
        SignChoice.Hidden = hid; GD.Print(bad == 0 ? "All of the senses work." : $"{bad} failed."); return bad == 0 ? 0 : 1;
    }
}
