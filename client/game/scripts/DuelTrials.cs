using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--duels" or "--duels=storm_hawk,ogre": the test player in its first form against one creature of each kind at its own level, with a sword (or "--weapon=warhammer") and nothing else: it strikes, guards and dodges, and uses no skills. "--skilled" lets it use those it knows, from "--trained" or "--knows=power_strike" ("first:ID" puts it first on the bar). "--cuts" (with "--knows=will-rank:4,tech:strike:sever,will:imbue") lets it keep the severing Strike for spells, 0.25 seconds after they begin, and counts how many it cuts. With "--bold" it never guards or dodges. With "--gear=fine" or "--gear=rare" it comes prepared: evolved as often as its level allows, with a weapon and plate of that grade. "--longest=400" gives it that many seconds instead of 180, and "--good" makes it play better. It measures; nothing here is right or wrong.</summary>
public partial class Main
{
    private string? _duels;
    private static readonly Dictionary<string, int> DuelLevels = new() { ["lesser"] = 5, ["common"] = 9, ["elite"] = 14, ["champion"] = 18, ["calamity"] = 25 };
    private async void TryDuels() { try { await PlayDuels(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    /// <summary>A life that has lived up to this level instead of being lifted there: evolved on the way, and wearing what somebody of that level has.</summary>
    private void Prepare(LifeState life, int level, string grade)
    {
        life.Counters["towns_defended"] = life.Counters["people_protected"] = 10;
        while (life.LifeLevel < level) { LifeEngine.GainXp(life, 25); if (life.LifeLevel < level) LifeEngine.Evolve(life, of => of.Find(f => f.Id is "hero" or "vanguard") ?? of[0]); }
        Wear(life, grade);
    }

    private static void Wear(LifeState life, string grade)
    {
        var metal = grade == "rare" ? "skysteel" : "steel"; var made = grade == "rare" ? "masterwork" : "fine"; Gear Of(string kind) => new() { Kind = kind, Material = metal, Quality = made, Condition = 1 };
        life.Belongings!.Main = Of(Asked("--weapon") ?? "sword"); life.Belongings.Suit = Of("plate");
    }

    /// <summary>"--form=corrosion_slime" for a test player: it evolves until it is that form, on the shortest way there, whatever the forms ask for. "--form-skills=dissolve,acid_body": of the race skills only these work, "--form-skills=" none, to tell what they add. "--forest": the land counts as a forest. With "--hour=23" it stays that hour.</summary>
    private static void Become(LifeState life, string id)
    {
        if (Asked("--form-skills") is { } only) life.Content.RaceSkills.Connected = only.Split(',', StringSplitOptions.RemoveEmptyEntries); if (OS.GetCmdlineUserArgs().Contains("--forest")) life.Content.Lands.Lands.Find(l => l.Id == "sunfields")!.Forest = true;
        var way = new List<FormDef>(); for (var f = life.Race.Forms.Find(f => f.Id == id) ?? throw new ArgumentException($"{life.Race.Id} has no form {id}"); f is not null; f = life.Race.Forms.Find(p => f.From.Contains(p.Id))) way.Insert(0, f);
        foreach (var form in way) { form.Rule = []; for (var n = 0; life.FormId != form.Id; n++) { if (n > 100000) throw new InvalidOperationException($"{form.Id} can't be reached"); LifeEngine.GainXp(life, 25); if (LifeEngine.EvolutionCandidates(life).Contains(form)) LifeEngine.Evolve(life, _ => form); } }
        life.Hp = LifeEngine.Derive(life).MaxHp;
    }

    /// <summary>The same for the dungeon, whose foes are then as many levels higher as the life is.</summary>
    private static void BecomeForDungeon(LifeState life, string id)
    {
        Become(life, id); var n = life.Content.Config.Assumed.LiveCreatures; var more = life.LifeLevel - TrainedLevel; n.RoomLevels = [.. n.RoomLevels.Select(l => l + more)]; n.GuardianLevel += more;
    }

    private async Task PlayDuels()
    {
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        var tries = int.Parse(Asked("--tries") ?? "20"); var field = new Vector3(60, 0, -40); var beats = 0; var skilled = OS.GetCmdlineUserArgs().Contains("--skilled"); var cutting = OS.GetCmdlineUserArgs().Contains("--cuts"); var gear = Asked("--gear"); if (Asked("--hour") is { } hour) _world.Hold = new SkyNow(double.Parse(hour, System.Globalization.CultureInfo.InvariantCulture), Weather.Clear, Weather.Clear, 1); var longest = float.Parse(Asked("--longest") ?? "180"); var good = OS.GetCmdlineUserArgs().Contains("--good"); var bold = OS.GetCmdlineUserArgs().Contains("--bold");
        var kinds = Kind.Wild.Concat(Kind.All).Append(Kind.Deathknight).DistinctBy(k => k.Id).Where(k => !k.KeepsRoom && !k.Townsfolk && DuelLevels.ContainsKey(_content.Creatures[k.Id].Tier) && (_duels == "" ? _content.Creatures[k.Id].Tier != "calamity" : _duels!.Split(',').Contains(k.Id))).ToList();
        foreach (var kind in kinds)
        {
            var def = _content.Creatures[kind.Id]; if (cutting && def.Power != "magic") continue; var level = DuelLevels[def.Tier]; int won = 0; List<double> took = [], left = [], blows = []; _blows.Clear(); int held = 0, spells = 0, tried = 0, cuts = 0;
            for (var n = 0; n < tries; n++)
            {
                _chance = new SavedLuck((ulong)(n + 1)); BeginLife(Awake(Holding(Asked("--gift")))); var life = _fight.Life; if (Asked("--form") is { } form) { Become(life, form); while (life.LifeLevel < level) LifeEngine.GainXp(life, 25); level = life.LifeLevel; if (gear is not null) Wear(life, gear); } else if (gear is null) LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(_content.Config.Spec.Levels, level) - life.FormXp); else Prepare(life, level, gear); life.Hp = LifeEngine.Derive(life).MaxHp;
                foreach (var c in _creatures.ToList()) c.QueueFree(); _creatures.Clear(); await Frame(); Stand(_world.On(field.X, field.Z), 0); var foe = Spawn(kind, _world.On(field.X, field.Z + 9), Mathf.Pi, of: new WorldGroup(n, kind.Id, level, 1, "", "", 0, 0)); foe.Provoke();
                var bot = new Bot((ulong)(n + 1), good: good, plain: !skilled, cuts: cutting); _bot = null; void Counts(Foe _) => cuts++; _fight.SpellCut += Counts; var casting = false; var swung = false; var t = 0f; var struck = 0; var used = _skillsUsed; var lost = 0.0; var spent = 0.0; var bound = 0f; var health = life.Hp; var before = foe.Foe.Hp;
                while (t < longest && !_fight.Fallen && foe.Foe.Hp > 0 && !foe.Foe.GaveUp) { var does = bot.Think(_player, _creatures, _fight); if (bold) does.Guard = does.Dodge = false; var motes = _fight.Life.Motes; Tick(Beat, does); spent += Math.Max(0, motes - _fight.Life.Motes); t += Beat; if (_fight.Helpless) bound += Beat; if (foe.Foe.Casting && !casting) spells++; var now = _fight.CurrentTechnique is { } technique && _fight.FormOf(technique.Id)?.Plan.CutsSpells == true; if (now && !swung && (foe.Foe.Casting || casting)) { if (foe.Foe.Ailing is { } sick && sick.Controls >= _content.Config.Spec.Status.ControlShares.Length && _fight.Time < sick.ControlEnds + _content.Config.Spec.Status.ControlClearsSeconds) held++; else tried++; } swung = now; casting = foe.Foe.Casting; lost += Math.Max(0, health - _fight.Life.Hp); health = _fight.Life.Hp; if (foe.Foe.Hp < before - 0.01) { struck++; before = foe.Foe.Hp; } if (++beats % 8 == 0) await Frame(); }
                var beaten = foe.Foe.Hp <= 0 || foe.Foe.GaveUp; if (beaten) { won++; took.Add(t); left.Add(_fight.Life.Hp / LifeEngine.Derive(_fight.Life).MaxHp); } blows.Add(struck); if (skilled) GD.Print($"TRY {kind.Id} {n + 1}: {(beaten ? "won" : _fight.Fallen ? "fell" : "ran out")}, {t:0.0} s, health left {Math.Max(0, _fight.Life.Hp) / LifeEngine.Derive(_fight.Life).MaxHp:0.000}, lost {lost / LifeEngine.Derive(_fight.Life).MaxHp:0.000}, its left {Math.Max(0, foe.Foe.Hp) / foe.Foe.MaxHp:0.000}, skills used {_skillsUsed - used}, held {bound:0.0} s, motes {spent:0} of {_fight.MaxMotes:0}");
            }
            if (cutting) GD.Print($"CUTS {kind.Id}: {spells} spells, tried {tried} times, and {held} more while the control timer allowed no cut, cut {cuts}; wind-ups {string.Join(", ", kind.Moves.Where(m => !m.Melee).Select(m => $"{m.WindUp:0.00}"))} s");
            double Mid(List<double> of) => of.Count == 0 ? double.NaN : of.Order().ElementAt(of.Count / 2); var all = Math.Max(1, _blows.Values.Sum());
            GD.Print($"DUEL {kind.Id,-20} {def.Tier,-8} {def.Behavior,-11} level {level,2}: won {won,2} of {tries}, {Mid(took),5:0} s, {Mid(left) * 100,3:0}% health left, struck it {Mid(blows),3:0} times; its blows: {string.Join(", ", _blows.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {100.0 * b.Value / all:0}%"))}");
        }
        Closing.Quit(GetTree(), 0);
    }
}
