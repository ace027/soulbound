using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters;

/// <summary>Which mesh a character uses. Matches the numbers in crowd.hlsli.</summary>
internal enum Body : uint { Player, Soldier, StandIn }

/// <summary>
/// Decides who gets a full body, by the same rule as the Godot test. A soldier gains one inside
/// <see cref="RenderSettings.FullBodyIn"/> and keeps it until <see cref="RenderSettings.FullBodyOut"/>, so nobody flickers at the edge.
/// This is the only thing the part remembers between frames.
/// </summary>
internal sealed class BodyChooser
{
    private readonly CharacterKind[] _kinds;
    private readonly bool[] _full;
    private readonly float[] _order;
    private readonly int[] _who;

    public BodyChooser(IEnumerable<CharacterKind> kinds)
    {
        _kinds = [.. kinds];
        _full = new bool[_kinds.Length];
        _order = new float[_kinds.Length];
        _who = new int[_kinds.Length];
    }

    /// <summary>Fills in everyone's body and returns how many are full.</summary>
    public int Choose(ReadOnlySpan<CharacterState> people, Vector3 camera, in RenderSettings settings, bool restarted, Span<Body> bodies)
    {
        if (restarted) Array.Clear(_full);
        int wanting = 0, full = 0;
        for (int i = 0; i < _kinds.Length; i++)
        {
            if (_kinds[i] == CharacterKind.Player) { bodies[i] = Body.Player; full++; continue; }
            if (settings.EveryoneAnimated) { bodies[i] = Body.Soldier; full++; continue; }
            bodies[i] = Body.StandIn;
            float distance = Vector3.Distance(people[i].Position, camera);
            bool had = _full[i];
            _full[i] = false;
            if (distance >= settings.FullBodyIn && !(had && distance <= settings.FullBodyOut)) continue;
            // Those who already have a body keep it before anyone new gets one. Then the nearest go first.
            _order[wanting] = had ? distance : distance + 1e6f;
            _who[wanting++] = i;
        }
        // Everyone goes back to the normal choice when the setting is turned off again.
        if (settings.EveryoneAnimated) { Array.Clear(_full); return full; }

        int given = Math.Min(wanting, Math.Max(0, settings.FullBodyLimit));
        if (given < wanting) Array.Sort(_order, _who, 0, wanting);
        for (int k = 0; k < given; k++)
        {
            _full[_who[k]] = true;
            bodies[_who[k]] = Body.Soldier;
        }
        return full + given;
    }
}
