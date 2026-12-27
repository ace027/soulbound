using System.Runtime.InteropServices;
using Soulbound.Regions;

namespace Soulbound.Bots;

/// <summary>Plays bots straight into a region with no network or clock, so the same seed always ends with the same world. For tests.</summary>
public static class OfflineRun
{
    /// <param name="after">Called after every update.</param>
    public static void Play(Region region, int seed, int updates, Action? after = null)
    {
        var minds = region.Players.Select(p => new BotMind(region.Scenario, p.Id, seed)).ToArray();
        var walking = new (sbyte X, sbyte Z)[minds.Length]; var inputs = new List<Input>();
        for (var u = 0; u < updates; u++)
        {
            inputs.Clear();
            foreach (var p in region.Players)
            {
                var action = minds[p.Id].Step(p.X, p.Z, p.Id, out var x, out var z);
                if (walking[p.Id] != (x, z)) { walking[p.Id] = (x, z); inputs.Add(Input.Walk(p.Id, x / 100f, z / 100f)); }
                if (action is { } a) inputs.Add(a);
            }
            region.Update(CollectionsMarshal.AsSpan(inputs));
            after?.Invoke();
        }
    }
}
