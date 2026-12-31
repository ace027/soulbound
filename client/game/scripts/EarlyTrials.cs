using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--early=30": the first minutes of a new life, measured. The test player starts at level 1 at the wayshrine, walks from one random spot to the next ("--within=400" meters of the shrine, "--from=0" at least) and fights whatever it sees within 45 m, unless that is too strong for it: then it runs. It passes by any place where it has already fought. The life ends with the first fall. "--ruin=5" sends it into the old ruin after so many minutes, and it stays there until it falls or stands before the core. "--race=goblin", "--seed=3" (another world and other luck) and "--good" as elsewhere. It prints one EARLY line. It measures; nothing here is right or wrong.</summary>
public partial class Main
{
    private double _early;
    private const float EarlySight = 45;
    private async void TryEarly() { try { await PlayEarly(); } catch (Exception e) { GD.PrintErr(e); Closing.Quit(GetTree(), 1); } }

    private async Task PlayEarly()
    {
        float Number(string option, float usual) => Asked(option) is { } said ? float.Parse(said, System.Globalization.CultureInfo.InvariantCulture) : usual;
        var within = Number("--within", 400); var from = Number("--from", 0); var ruin = Number("--ruin", -1) * 60; var seed = (ulong)Number("--seed", 1);
        _chance = new SavedLuck(seed); BeginLife(Holding(null)); for (var i = 0; i < 4; i++) await Frame();
        var life = _fight.Life; var bot = new Bot(seed, good: OS.GetCmdlineUserArgs().Contains("--good")); var luck = new RandomNumberGenerator { Seed = seed * 7919 }; var home = _world.Shrines[0];
        double Full() => LifeEngine.Derive(life).MaxHp; bool Strong(Creature c) => Combat.TooStrong(life, c.Foe); float Off(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
        var fought = new List<Vector3>(); var gaps = new List<double>(); var rests = new List<double>(); var said = new List<string>(); var met = new HashSet<string>(); var fled = 0;
        var held = ruin < 0 ? _early * 60 : Math.Min(_early * 60, ruin + 480); double t = 0, searched = 0, rested = 0, inFights = 0, walked = 0, sinceFight = 0, sinceRest = 0, seen = 0, looks = 0, runs = 0; var fighting = false; var began = 0.0; var health = 0.0; var beats = 0; var room = 0; var below = false; var won = 0; var kinds = "";
        Vector3? goal = null; var stuck = 0f; var since = 0f; var aside = 0f; var side = 1; var last = _player.Position; var before = _player.Position; var firstFight = -1.0;

        Vector3 Somewhere()
        {
            for (var i = 0; i < 200; i++)
            {
                var far = Mathf.Sqrt(luck.RandfRange(from * from, within * within)); var turn = luck.RandfRange(0, Mathf.Tau); var at = _world.On(home.X + far * Mathf.Cos(turn), home.Z + far * Mathf.Sin(turn));
                if (_world.Water(at) < at.Y - 0.5f && _world.Clear(at, 1).DistanceTo(at) < 0.1f) return at;
            }
            return home;
        }
        Intent Walk(Vector3 to)
        {
            var way = Dungeon.Under(_player.Position) ? bot.Go(_player, to).Move : ((to - _player.Position) with { Y = 0 }).Normalized();
            if ((since += Beat) > 0.5f) { stuck = Off(_player.Position, last) < 0.8f ? stuck + since : Math.Max(0, stuck - 0.25f); last = _player.Position; since = 0; if (stuck > 0.9f && aside <= 0) { aside = 1.4f; side = -side; } }
            if ((aside -= Beat) > 0) way = way.Rotated(Vector3.Up, 1.7f * side); return new Intent { Move = way };
        }
        // "--caster=3": a life that weaves. It takes up so many spells one after another, of those its rank allows, and is healed when it is nearly beaten. It stops at magic rank 2 (CASTER line).
        var spells = (int)Number("--caster", 0); var helped = 0; var casts = 0; var points = new List<string>(); if (spells > 0) { _bolts.Hit += (_, _, _, _) => casts++; }
        while (t < held && !_fight.Fallen)
        {
            if (spells > 0)
            {
                if (life.Hp < 0.3 * Full()) { life.Hp = Full(); helped++; }
                if (_fight.AtPeace && _fight.Learning is null && beats % 60 == 0 && _fight.Weavable.Count(s => life.Skills.ContainsKey(s.Id)) < spells && _fight.Weavable.FirstOrDefault(s => !LifeEngine.Knows(life, s.Id) && _fight.MayWeave(s.Id)) is { } next) _fight.Weave(next.Id);
                var now = LifeEngine.RankPoints(life, "magic"); while (points.Count < now) points.Add($"{t / 60:0.0}"); if (LifeEngine.Rank(life, "magic") >= 2) break;
            }
            var me = _player.Position; below = Dungeon.Under(me); bot.Den = below ? _dungeon : null; var want = new Intent(); var seeks = false;
            var near = _creatures.Where(c => c.Solid && c.Visible && !c.Hidden && Mathf.Abs(c.Position.Y - me.Y) < 25).ToList();
            var scary = near.Where(c => !below && Strong(c) && (c.Angry || c.Hostile) && Off(c.Position, me) < (c.Angry ? 40 : 24)).MinBy(c => Off(c.Position, me));
            var kneels = near.Find(c => c.Yields && Off(c.Position, me) < 25);
            var prey = near.Where(c => !c.Yields && !c.Foe.GaveUp && !c.Kind.Townsfolk && (below || !Strong(c)) && (c.Angry || Off(c.Position, me) < EarlySight && !fought.Exists(f => Off(f, c.Position) < 30))).ToList();
            if (!below && beats % 60 == 0) { looks++; seen += near.Any(c => c.Foe.Alive && !c.Kind.Townsfolk && Off(c.Position, me) < EarlySight) ? 1 : 0; }
            if (_fight.InFight != fighting)
            {
                fighting = !fighting;
                if (fighting) { began = t; if (firstFight < 0) firstFight = t; gaps.Add(t - sinceFight); rests.Add(sinceRest); health = life.Hp / Full(); fought.Add(me); kinds = string.Join("+", near.Where(c => c.Angry).Select(c => c.Kind.Id).GroupBy(k => k).Select(g => $"{g.Key}x{g.Count()}")); foreach (var c in near.Where(c => c.Angry)) met.Add(c.Kind.Id); }
                else { sinceFight = t; sinceRest = 0; said.Add($"{began:0}-{t:0}s {kinds}{(below ? $" room {room}" : "")} hp {health:0.00}>{Math.Max(0, life.Hp) / Full():0.00}"); won++; }
            }
            if (scary is not null) { want = Walk(me + (me - scary.Position) with { Y = 0 } * 3); want.Sprint = true; goal = null; runs += Beat; if (fled == 0 || runs < Beat * 2) fled++; }
            else if (kneels is not null) { want = Walk(kneels.Position); want.Use = Off(kneels.Position, me) < 3 && beats % 20 == 0; }
            else if (prey.Exists(c => c.Angry)) want = bot.Think(_player, prey, _fight);
            else if (life.Hp < 0.8 * Full() && !fighting) { sinceRest += Beat; rested += Beat; }   // it stands still and waits
            else if (ruin >= 0 && t >= ruin)
            {
                if (!below) { want = Walk(_dungeon.Door); want.Use = Off(_dungeon.Door, me) < 1.2f && beats % 20 == 0; }
                else
                {
                    if (room < 4 && _dungeon.All.Where(d => d.Room == room && !d.Hidden).All(d => !d.Foe.Alive || d.Foe.GaveUp)) room = room == 2 ? 4 : room + 1;
                    if (room == 4 && !_dungeon.Guardian.Foe.Alive) break;
                    var foe = _dungeon.All.Where(d => d.Foe.Alive && !d.Foe.GaveUp && !d.Hidden && d.Room == room).MinBy(d => Off(d.Position, me)); want = Walk(foe?.Position ?? _dungeon.Middle(room)); if (foe is not null && Off(foe.Position, me) < 8 && _dungeon.Room(me) == room) { foe.Provoke(); }
                }
            }
            else if (prey.Count > 0) { var next = prey.MinBy(c => Off(c.Position, me))!; seeks = true; want = Walk(next.Position); if (Off(next.Position, me) < 1.6f + _fight.Reach + next.Bulk) want.Attack = true; if (stuck > 6) { fought.Add(next.Position); stuck = 0; } }
            else { seeks = true; if (goal is null || Off(goal.Value, me) < 4 || stuck > 6) { goal = Somewhere(); stuck = 0; } want = Walk(goal.Value); }
            if (spells > 0 && want.Skill > 0 && _fight.SkillBar is var bar && want.Skill <= bar.Count && _fight.IsBolt(bar[want.Skill - 1]) && bar.Select((id, i) => (id, i)).Where(p => _fight.IsBolt(p.id) && _fight.CanPay(p.id)).OrderBy(p => p.id == _fight.Learning ? -1 : life.Skills.GetValueOrDefault(p.id)?.Points ?? 0).FirstOrDefault() is { id: not null } pick) want.Skill = pick.i + 1;   // the new one first, then the one practiced least
            Tick(Beat, want); t += Beat; if (seeks) searched += Beat; if (fighting) inFights += Beat; walked += below ? 0 : Math.Min(1, Off(_player.Position, before)); before = _player.Position; if (++beats % 6 == 0) await Frame();
        }
        if (fighting) said.Add($"{began:0}-{t:0}s {kinds}{(below ? $" room {room}" : "")} hp {health:0.00}>{Math.Max(0, life.Hp) / Full():0.00} {(_fight.Fallen ? "FELL" : "")}");
        var left = _creatures.Count(c => c.Room < 0 && c.Mind.Herd < 0 && !c.Kind.Townsfolk && c.Solid && c.Foe.Alive && !Strong(c)); var were = _creatures.Count(c => c.Room < 0 && c.Mind.Herd < 0 && !c.Kind.Townsfolk && !Strong(c));
        string List(IEnumerable<double> of) => string.Join(",", of.Select(g => $"{g:0.0}"));
        GD.Print($"EARLY {{\"race\":\"{life.Race.Id}\",\"seed\":{seed},\"world\":{_world.Wide?.Seed ?? 0},\"seconds\":{t:0},\"fell\":{(_fight.Fallen ? "true" : "false")},\"by\":\"{_fight.KilledBy ?? _fight.EndedBy}\",\"below\":{(below ? "true" : "false")},\"room\":{room},\"level\":{life.LifeLevel},\"fights\":{gaps.Count},\"over\":{won},\"gaps\":[{List(gaps)}],\"rests\":[{List(rests)}],\"searched\":{searched:0},\"rested\":{rested:0},\"infights\":{inFights:0},\"ran\":{runs:0},\"walked\":{walked:0},\"someoneInSight\":{seen / Math.Max(1, looks):0.000},\"stillThere\":{left},\"were\":{were},\"won\":{(room == 4 && !_dungeon.Guardian.Foe.Alive ? "true" : "false")},\"met\":\"{string.Join(" ", met.Order())}\",\"skills\":\"{string.Join(" ", life.Skills.Keys.Order())}\",\"deeds\":\"{string.Join(" ", life.Counters.Where(c => c.Value > 0).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value:0.#}"))}\",\"log\":\"{string.Join("; ", said)}\"}}");
        if (spells > 0) GD.Print($"CASTER {{\"seed\":{seed},\"spells\":{spells},\"minutes\":{t / 60:0.0},\"rank\":{LifeEngine.Rank(life, "magic")},\"casts\":{casts},\"fights\":{won},\"helped\":{helped},\"level\":{life.LifeLevel},\"kinds\":{met.Count},\"points\":[{string.Join(",", points)}],\"mastery\":\"{string.Join(" ", life.Skills.Values.Where(x => _content.Skills[x.Id].System == "magic").Select(x => $"{x.Id}:{x.Level}:{x.Points:0}"))}\"}}");
        Closing.Quit(GetTree(), 0);

        async Task Frame() { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame); }
    }
}
