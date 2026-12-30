using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--duels" or "--duels=storm_hawk,ogre": the test player in its first form against one creature of each kind at its own level, with a sword (or "--weapon=warhammer") and nothing else: it strikes, guards and dodges, and uses no skills. It measures; nothing here is right or wrong.</summary>
public partial class Main
{
    private string? _duels;
    private static readonly Dictionary<string, int> DuelLevels = new() { ["lesser"] = 5, ["common"] = 9, ["elite"] = 14, ["champion"] = 18 };
    private async void TryDuels() { try { await PlayDuels(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayDuels()
    {
        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
        var tries = int.Parse(Asked("--tries") ?? "20"); var field = new Vector3(60, 0, -40); var beats = 0;
        var kinds = Kind.Wild.Concat(Kind.All).Append(Kind.Deathknight).DistinctBy(k => k.Id).Where(k => !k.KeepsRoom && !k.Townsfolk && DuelLevels.ContainsKey(_content.Creatures[k.Id].Tier) && (_duels == "" || _duels!.Split(',').Contains(k.Id))).ToList();
        foreach (var kind in kinds)
        {
            var def = _content.Creatures[kind.Id]; var level = DuelLevels[def.Tier]; int won = 0; List<double> took = [], left = [], blows = []; _blows.Clear();
            for (var n = 0; n < tries; n++)
            {
                _chance = new SavedLuck((ulong)(n + 1)); BeginLife(Holding(null)); var life = _fight.Life; LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(_content.Config.Spec.Levels, level) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp;
                foreach (var c in _creatures.ToList()) c.QueueFree(); _creatures.Clear(); await Frame(); Stand(_world.On(field.X, field.Z), 0); var foe = Spawn(kind, _world.On(field.X, field.Z + 9), Mathf.Pi, of: new WorldGroup(n, kind.Id, level, 1, "", "", 0, 0)); foe.Provoke();
                var bot = new Bot((ulong)(n + 1), plain: true); _bot = null; var t = 0f; var struck = 0; var before = foe.Foe.Hp;
                while (t < 180 && !_fight.Fallen && foe.Foe.Hp > 0 && !foe.Foe.GaveUp) { Tick(Beat, bot.Think(_player, _creatures, _fight)); t += Beat; if (foe.Foe.Hp < before - 0.01) { struck++; before = foe.Foe.Hp; } if (++beats % 8 == 0) await Frame(); }
                var beaten = foe.Foe.Hp <= 0 || foe.Foe.GaveUp; if (beaten) { won++; took.Add(t); left.Add(_fight.Life.Hp / LifeEngine.Derive(_fight.Life).MaxHp); } blows.Add(struck);
            }
            double Mid(List<double> of) => of.Count == 0 ? double.NaN : of.Order().ElementAt(of.Count / 2); var all = Math.Max(1, _blows.Values.Sum());
            GD.Print($"DUEL {kind.Id,-20} {def.Tier,-8} {def.Behavior,-11} level {level,2}: won {won,2} of {tries}, {Mid(took),5:0} s, {Mid(left) * 100,3:0}% health left, struck it {Mid(blows),3:0} times; its blows: {string.Join(", ", _blows.OrderByDescending(b => b.Value).Select(b => $"{b.Key} {100.0 * b.Value / all:0}%"))}");
        }
        Closing.Quit(GetTree(), 0);
    }
}
