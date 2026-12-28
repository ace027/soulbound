using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>"--delve": the test bot goes through the whole dungeon and uses everything in it. It checks the way through, not the balance, so it is healed whenever it runs low.</summary>
public sealed class Delve
{
    private int _step;
    private float _left = 60;
    private double _last;
    private int _healed;
    public bool Done { get; private set; }
    public bool Stuck { get; private set; }

    private sealed record Task(string Name, Func<Vector3> At, Func<bool> Finished, bool Use = false);

    public Intent Think(Bot bot, Player me, IReadOnlyList<Creature> all, Dungeon den, LiveCombat fight)
    {
        bool Clear(int room) => den.All.Where(d => d.Room == room && !d.Hidden).All(d => !d.Foe.Alive);
        Task Empty(string name, int room) => new(name, () => den.Middle(room), () => Clear(room) && den.Room(me.Position) == room);
        Vector3 Before(Vector3 thing) => thing + new Vector3(-1.4f, 0, 0);
        Task[] tasks =
        [
            new("through the ruin's door", () => den.Door, () => Dungeon.Under(me.Position), true), Empty("raiders beaten", 0), Empty("bandits beaten", 1), Empty("boars beaten", 2),
            new("chest opened", () => Before(den.Chest), () => den.State.ChestOpen, true), new("mimic touched", () => Before(den.Mimic.Position), () => !den.Mimic.Hidden, true), Empty("mimic beaten", 3), Empty("wisps beaten", 4),
            new("core shattered", () => den.Middle(4) + new Vector3(0, 0, 2.9f), () => den.State.Dark, true), new("back out", () => den.Landing, () => !Dungeon.Under(me.Position), true),
        ];
        var dt = (float)(fight.Time - _last); _last = fight.Time; _left -= dt;
        var full = LifeEngine.Derive(fight.Life).MaxHp; if (fight.Life.Hp < full * 0.6) { fight.Life.Hp = full; _healed++; }
        bot.Den = Dungeon.Under(me.Position) ? den : null;
        var task = tasks[_step];
        if (task.Finished()) { GD.Print($"ok   {task.Name}, {60 - _left:0} s, {den.State.Crystals} crystals, healed {_healed} times"); _left = 60; if (++_step == tasks.Length) { Done = true; GD.Print("The whole dungeon works."); } return new Intent(); }
        if (_left < 0) { Stuck = true; GD.Print($"FAIL {task.Name}: stuck at {me.Position - den.GlobalPosition}, foes {string.Join("; ", all.Where(c => c.Angry).Select(c => $"{c.Kind.Id} {c.Position - den.GlobalPosition} {c.Foe.Hp:0}"))}"); return new Intent(); }
        if (all.Any(c => c.Solid && c.Angry && c.Position.DistanceTo(me.Position) < 25)) return bot.Think(me, all, fight);
        var foe = task.Use ? null : den.All.FirstOrDefault(d => d.Foe.Alive && !d.Hidden && d.Room == den.Room(me.Position) && d.Position.DistanceTo(me.Position) < 14);
        if (foe is not null) return bot.Think(me, all, fight);
        var want = bot.Go(me, task.At()); want.Use = task.Use && me.Position.DistanceTo(task.At()) < 1.2f;
        return want;
    }
}
