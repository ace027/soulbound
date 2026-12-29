using System;
using System.Collections.Generic;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>What the rules' <see cref="Keeper"/> can't know about: points in space, and which creature of the world is meant.</summary>
internal static class Keeping
{
    public static Vector3 It(this Keeper k, Vector3 v) => new(k.It(v.X), k.It(v.Y), k.It(v.Z));

    /// <summary>One of the creatures, or none. They stand in the same order after loading.</summary>
    public static Creature? One(this Keeper k, IReadOnlyList<Creature> all, Creature? c)
    {
        var at = -1; for (var i = 0; i < all.Count && at < 0; i++) if (all[i] == c) at = i;
        at = k.It(at); return at < 0 ? null : at < all.Count ? all[at] : throw new System.IO.InvalidDataException("a creature is missing");
    }
}
