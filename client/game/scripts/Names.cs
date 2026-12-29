using System.Collections.Generic;
using Godot;

namespace Soulbound.Game;

/// <summary>The engine's own form of a name, made once. A plain text makes a new one at every call, which adds up for what is set in every frame.</summary>
public static class Names
{
    private static readonly Dictionary<string, StringName> Known = [];
    public static StringName Of(string name) => Known.TryGetValue(name, out var known) ? known : Known[name] = new StringName(name);
}
