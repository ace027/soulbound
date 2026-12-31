using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--delve": the test bot goes through the whole dungeon and uses everything in it. It checks the way through, not the balance, so it is healed whenever it runs low.
/// "--unaided": nobody heals it, and at the end it prints one line for comparing runs: how far it came, and the health it lost in each part, where 1 is a full bar.</summary>
public sealed class Delve(bool unaided = false, bool tended = false)
{
    private readonly List<string> _parts = [];
    private double _hp, _lost, _all, _low = 1;
    private int _step;
    private double _charge; private int _charges, _surges, _imbued, _cuts; private LiveCombat? _counts; private float _stood; private bool _surging, _willIn;
    private float _left = unaided ? 150 : 120;
    private double _last;
    private int _healed, _fromHiding, _beastsFell;
    private bool _hid;
    /// <summary>A server decides, and only it can heal.</summary>
    public bool Told { get; init; }
    public bool Done { get; private set; }
    public bool Stuck { get; private set; }

    private sealed record Task(string Name, Func<Vector3> At, Func<bool> Finished, bool Use = false);

    // "--tended": companions are whole again after every fight, as if the player had all the bandages and potions in the world. That is the most they can do.
    /// <summary>How the companions came through, for comparing runs with them.</summary>
    private string Beasts(LiveCombat fight) => fight.Pack.Companions.Concat<Follower>(fight.Pack.Golems.Record.All.Where(g => !g.Mount)).ToList() is { Count: > 0 } all ? $", companions fallen {all.Count(b => b.Down)} of {all.Count}{(tended ? $", and {_beastsFell} times before" : "")}" : "";

    private Vector3 _from;
    private float _still, _aside;
    private int _turns;
    /// <summary>How far the deeds of the senses came on the way.</summary>
    private static string Used(LiveCombat fight) => string.Join(" ", fight.Life.Skills.Values.Select(k => (k.Id, Times: k.UsesGroup + k.UsesSingle + k.UsesFleeing)).Where(k => k.Times > 0).Select(k => $"{k.Id}:{k.Times}"));
    private static void Deeds(LiveCombat fight) => GD.Print($"DEEDS critical hits {fight.Life.Counter(LiveCounters.CriticalHits)}, hidden foes {fight.Life.Counter(LiveCounters.HiddenFoesFound)}, spells witnessed {fight.Life.Counter(LiveCounters.SpellsWitnessed)}, in {fight.Time:0} s");

    /// <summary>The bot walks straight at the next door, also when the chest or a pillar stands before its nose. Then it steps aside, once to the left and once to the right.</summary>
    private void Unstick(Player me, float dt, ref Intent want)
    {
        if (want.Move == Vector3.Zero || me.Position.DistanceTo(_from) > 0.4f) { _from = me.Position; _still = 0; }
        else if ((_still += dt) > 1 && _aside <= 0) { _aside = 0.7f; _still = 0; _turns++; }
        if ((_aside -= dt) > 0) want.Move = want.Move.Rotated(Vector3.Up, _turns % 2 == 0 ? -1.9f : 1.9f);
    }

    public Intent Think(Bot bot, Player me, IReadOnlyList<Creature> all, Dungeon den, LiveCombat fight)
    {
        bool Clear(int room) => den.All.Where(d => d.Room == room && !d.Hidden).All(d => !d.Foe.Alive || Told && d.Foe.GaveUp && !d.Yields);   // a beast that runs gets away once nobody is near
        Task Empty(string name, int room) => new(name, () => den.Middle(room), () => Clear(room) && den.Room(me.Position) == room);
        Vector3 Before(Vector3 thing) => thing + new Vector3(-1.4f, 0, 0);
        Task[] tasks =
        [
            new("through the ruin's door", () => den.Door, () => Dungeon.Under(me.Position), true), Empty("raiders beaten", 0), Empty("bandits beaten", 1), Empty("boars beaten", 2),
            new("chest opened", () => Before(den.Chest), () => den.State.ChestOpen, true), new("mimic touched", () => Before(den.Mimic.Position), () => !den.Mimic.Hidden, true), Empty("mimic beaten", 3), Empty("core room cleared", 4),
            new("core shattered", () => den.Middle(4) + new Vector3(0, 0, 2.9f), () => den.State.Dark, true), new("back out", () => den.Landing, () => !Dungeon.Under(me.Position), true),
        ];
        var dt = (float)(fight.Time - _last); _last = fight.Time; _left -= dt;
        var full = LifeEngine.Derive(fight.Life).MaxHp; if (fight.Life.Hp < _hp) { _lost += (_hp - fight.Life.Hp) / full; _low = Math.Min(_low, fight.Life.Hp / full); } _hp = fight.Life.Hp;
        if (unaided && fight.Fallen) { Done = true; Deeds(fight); GD.Print($"RESULT fell, {fight.Time:0} s, lost {_all + _lost:0.00}, before: {tasks[_step].Name}, to {fight.KilledBy}{Beasts(fight)}, surges {_surges}, imbued {_imbued}, spells cut {_cuts}, in a stance {_stood:0} s, Will {fight.Will:0} of {fight.MaxWill:0}, used {Used(fight)}"); return new Intent(); }
        if (!unaided && !Told && fight.Life.Hp < full * 0.6) { fight.Life.Hp = _hp = full; _healed++; }
        if (_counts != fight) { _counts = fight; fight.SpellCut += _ => _cuts++; }
        if (fight.Surging && !_surging) _surges++; _surging = fight.Surging; if (fight.WeaponImbued && !_willIn) _imbued++; _willIn = fight.WeaponImbued; if (fight.Stance is not null) _stood += dt;
        if (fight.Life.Belongings?.Main is { In.Weave: { } set } held) { if (set.Charges < _charge - 0.5) _charges++; if (fight.AtPeace) fight.RefillCharge(held); _charge = set.Charges; }   // filled between fights, as anybody would
        if (tended && fight.AtPeace) foreach (var b in fight.Pack.Companions) { if (b.FellAt is not null) { fight.Pack.Revive(b, 1); _beastsFell++; } b.Health = 1; }
        if (tended && fight.AtPeace) foreach (var g in fight.Pack.Golems.Record.All) { if (g.Down) _beastsFell++; g.Restore(); }
        if (_hid && fight.InFight && fight.CriticalBlow) _fromHiding++; _hid = fight.Sneaking && !fight.InFight;
        bot.Den = Dungeon.Under(me.Position) ? den : null;
        var task = tasks[_step];
        if (task.Finished()) { GD.Print($"ok   {task.Name}, {(unaided ? 150 : 120) - _left:0} s, carrying {string.Join(" ", fight.Life.Belongings!.Goods.Select(g => $"{g.Key}:{g.Value}"))} and {fight.Life.Belongings.Coin} coin, healed {_healed} times"); _parts.Add($"{task.Name} {_lost:0.00}"); _all += _lost; _lost = 0; _left = unaided ? 150 : 120; if (++_step == tasks.Length) { Done = true; if (unaided) Deeds(fight); GD.Print(unaided ? $"RESULT cleared, {fight.Time:0} s, lost {_all:0.00}, lowest {_low:0.00}, {_fromHiding} opened from hiding, level {fight.Life.LifeLevel}, {string.Join(", ", _parts)}, charges used {_charges}, surges {_surges}, imbued {_imbued}, spells cut {_cuts}, in a stance {_stood:0} s, heavy attacks landed {fight.Life.Counter(LiveCounters.HeavyHits):0}, used {Used(fight)}{Beasts(fight)}" : "The whole dungeon works."); } return new Intent(); }
        if (_left < 0) { Stuck = true; GD.Print($"FAIL {task.Name}: stuck at {me.Position - den.GlobalPosition}, HP {fight.Life.Hp:0} of {full:0}, left {string.Join("; ", den.All.Where(d => d.Foe.Alive).Select(d => $"{d.Kind.Id} {d.Position - den.GlobalPosition}"))}, angry {string.Join("; ", all.Where(c => c.Angry).Select(c => $"{c.Kind.Id} {c.Position - den.GlobalPosition} {c.Foe.Hp:0}"))}"); return new Intent(); }
        if (all.Any(c => c.Solid && c.Angry && c.Position.DistanceTo(me.Position) < 25)) return bot.Think(me, all, fight);
        if (all.FirstOrDefault(c => c.Yields && c.Position.DistanceTo(me.Position) < 25) is { } kneels) { var there = bot.Go(me, kneels.Position); there.Use = me.Position.DistanceTo(kneels.Position) < 3; return there; }
        var foe = task.Use ? null : den.All.FirstOrDefault(d => (Told ? d.Foe.Fights : d.Foe.Alive) && !d.Hidden && d.Room == den.Room(me.Position) && d.Position.DistanceTo(me.Position) < 14);
        if (foe is not null) return bot.Think(me, all, fight);
        var want = bot.Go(me, task.At()); Unstick(me, dt, ref want); want.Use = task.Use && me.Position.DistanceTo(task.At()) < 1.2f;
        return bot.Quietly(fight, want);
    }
}
