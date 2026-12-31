using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>Tells a player's fight where creatures stood at the moment it has come to, so that a reaction or a spell can reach whoever is near.</summary>
internal sealed class Nearby(PlayedRegion region, Fighter who) : IWhereabouts
{
    public (double X, double Y, double Z) Me => (who.Feet.X, who.Feet.Y, who.Feet.Z);

    public (double X, double Y, double Z) At(Foe foe) { var at = region.Beasts.Find(b => b.Foe == foe)?.Stood(who.Known) ?? who.Feet; return (at.X, at.Y, at.Z); }

    public IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters)
    {
        var at = new Vector3((float)place.X, (float)place.Y, (float)place.Z); var found = new List<(Beast Beast, float Gap)>();
        foreach (var b in region.Beasts)
        {
            var gap = Vector3.Distance(b.Stood(who.Known), at);
            if (gap <= meters && b.Solid && !b.Mind.Hidden && who.Fight.Concerns(b.Foe) && (who.Fight.Foes.Contains(b.Foe) || b.Mind.HostileTo(who)) && b.Mind.CanAnswer(who)) found.Add((b, gap));
        }
        who.Reached.UnionWith(found.Select(f => f.Beast)); return found.OrderBy(f => f.Gap).ThenBy(f => f.Beast.Number).Select(f => f.Beast.Foe).ToList();
    }
}
