using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

using System.Threading.Tasks;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>The wild groups of the whole world, outside of the patch around Dawnwick. <see cref="Herds"/> knows where they live and which have lost someone; here the few near the player get bodies.</summary>
public partial class Main
{
    /// <summary>How often to look who is near, in seconds. A running player gets 4 m farther in that time.</summary>
    private const float LookEvery = 0.5f;
    private Herds? _herds;
    private float _lookIn;
    /// <summary>How long waking each group held up the game, in milliseconds, for the test.</summary>
    private readonly List<(string Who, int Many, double Took)> _wakes = [];
    private readonly (double X, double Z)[] _whoIsNear = new (double, double)[1];

    private IEnumerable<Creature> OfHerd(int number) => _creatures.Where(c => c.Mind.Herd == number);

    private static bool _learned;
    /// <summary>The first boss of a session would hold the picture up while its code is compiled, by 10 ms here and up to 40 on a player's PC. So that is done beside the game, long before anybody gets there.</summary>
    private static void LearnBosses()
    {
        if (_learned) return; _learned = true; Type[] all = [typeof(Lair), typeof(LairShapes), typeof(Creature), typeof(Mind), typeof(BossFight), .. typeof(BossFight).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(BossFight)))];
        _ = Task.Run(() =>
        {
            foreach (var type in all.SelectMany(t => t.GetNestedTypes(Every).Prepend(t)).Where(t => !t.ContainsGenericParameters))
                foreach (var m in type.GetMethods(Every).Cast<System.Reflection.MethodBase>().Concat(type.GetConstructors(Every)))
                    if (m is { IsAbstract: false, ContainsGenericParameters: false } && m.GetMethodBody() is not null) System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
        });
    }
    private const System.Reflection.BindingFlags Every = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;

    private void BeginWild() { LearnBosses(); _paidAt.Clear(); _herds = _world.Wide is { } land && !_tryWide ? new Herds(_content, land.Life) : null; _lookIn = 0; if (_herds is { } herds) BeginCamps(_world.Wide!, herds); if (_herds is not null) foreach (var model in Kind.Wild.Select(k => k.Model).Distinct()) Actor.Scene(model); }

    private void StepWild(float dt)
    {
        if (_herds is null) return;
        for (var i = _creatures.Count - 1; i >= 0; i--)
        {
            var c = _creatures[i]; if (c.Mind.Herd < 0) continue; if (!c.Mind.Buried && !c.Mind.Away) continue;
            _fight.Fell(c.Foe); _herds.Loses(c.Mind.Herd, _world.Age, c.Mind.Away ? _content.Config.Spec.Sparing.StaysAwayDays * _world.Days.DayMinutes * 60 : null); _creatures.RemoveAt(i); c.QueueFree();
        }
        if ((_lookIn -= dt) > 0 || _world.Below is not null) return; _lookIn = LookEvery;
        var at = _world.Wide!.There(_player.Position.X, _player.Position.Z); _whoIsNear[0] = at; var woke = false;
        _herds.Look(_world.Age, _whoIsNear, Busy, (g, left) => { var since = Time.GetTicksUsec(); PutHerd(g, left); var took = (Time.GetTicksUsec() - since) / 1000.0; if (_tryWild) _wakes.Add((g.Creature, left, took)); woke = true; }, g => { foreach (var c in OfHerd(g.Number).ToList()) { _creatures.Remove(c); c.QueueFree(); } LiftSnares(g); DropLairs(); });
        if (woke) InOrder();
    }

    /// <summary>Anything but at peace: in a fight or chasing, held or asleep, on the way home, lying there, or waiting for the player's word.</summary>
    private bool Busy(int number) { foreach (var c in _creatures) if (c.Mind.Herd == number && (c.Mind.Mood is not (Mood.Rest or Mood.Roam) || c.Mind.Boss is { Fighting: true })) return true; return false; }

    /// <summary>Danger Sense tells which side an ambush comes from, as seen by the camera.</summary>
    private void OnSprung(Creature by)
    {
        var to = by.Position - _player.Position; var off = Mathf.Wrap(Mathf.Atan2(to.X, to.Z) - _camera.Yaw, -Mathf.Pi, Mathf.Pi); var side = Math.Abs(off) < Mathf.Pi / 4 ? "ahead" : Math.Abs(off) > Mathf.Pi * 3 / 4 ? "behind" : off > 0 ? "left" : "right";
        _hud.Notice("sense.ambush", Ui.Word(_content, $"sense.{side}"));
    }

    /// <summary>They stand a few steps apart around the middle of their ground.</summary>
    private void PutHerd(WorldGroup g, int many)
    {
        LaySnares(g);
        var middle = _world.Wide!.Here(g.X, g.Z); var kind = Kind.InTheWild(g.Creature); if (g.Shore) kind = kind.ByTheSea(_content.Areas.Rules.Fill.Shore);
        float Turned(double by) => (float)(g.Number * by % Math.Tau);   // the numbers of some groups are so high that a small turn would be lost beside them
        for (var i = 0; i < many; i++) { var at = middle + (g.Count > 1 ? Vector2.FromAngle(Turned(0.7) + i * Mathf.Tau / g.Count) * (1.6f + kind.Bulk * 1.6f) : Vector2.Zero); PutLair(Spawn(kind, kind.Swims ? _world.On(at.X, at.Y) : _world.Clear(_world.On(at.X, at.Y), kind.Bulk), Turned(1.3) + i * 2, of: g, nth: i)); }
    }

    /// <summary>Which groups are awake, how many of each are there, and who has losses. A part of the save of its own, read before the rest of the play.</summary>
    private void KeepWild(Keeper k)
    {
        _herds!.Keep(k); foreach (var n in _herds.Awake) { var many = k.It(OfHerd(n).Count()); if (k.Loading) PutHerd(_herds[n], many); }
        if (k.Loading) InOrder();
    }
}
