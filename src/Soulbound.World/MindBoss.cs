using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What a <see cref="BossFight"/> does with the body and the memory of its boss.</summary>
public sealed partial class Mind
{
    /// <summary>How it fights, if it is a boss. As long as nobody makes it angry, it is a creature like any other.</summary>
    public BossFight? Boss { get; internal set; }

    internal void Is(Mood mood) => Mood = mood;
    internal void Looks(string what) => _body.Does(what);
    internal void Turns(Vector3 way, float rate, float dt) { if (Space.LengthSquared(way) > 1e-4f) TurnToward(way, rate, dt); }
    internal void Yaws(float yaw) => Yaw = yaw;
    internal void Goes(Vector3 by) => Walk(by);
    /// <summary>It is suddenly somewhere else.</summary>
    internal void Comes(Vector3 at) { At = at with { Y = _around.Height(at.X, at.Z) }; _shove = 0; _body.Fresh(false); }
    /// <summary>The end of a step.</summary>
    internal void Rests(float dt) { if (_shove > 0) Walk(_shoveWay * _shove * dt * 0.2f); Ghost(dt); _body.Settle(dt); }
    /// <summary>For how many seconds something keeps it from acting. The rules have made that short for one of its size already.</summary>
    internal double HeldFor => Held;
    internal float Slowed => Moves;
    internal IRival? HurtMost() => Worst();
    internal void GoesAfter(IRival r) => GoesFor(r);
    internal void Struck(Blow blow) => _body.Attacks(blow);
    /// <summary>It is back at its place, as good as new and at peace.</summary>
    internal void Whole() { Foe.Hp = Foe.MaxHp; At = _home with { Y = _around.Height(_home.X, _home.Z) }; Yaw = _homeYaw; Calm(); _around.Healed(this); }
}
