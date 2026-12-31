using System.Numerics;

namespace Soulbound.World;

/// <summary>What can be gathered around Dawnwick, in spots chosen by hand. Each looks for the nearest ground of its kind, so where trees and roads are different the spots move with them.</summary>
public static class HandPicked
{
    /// <summary>Where to look for the ground a thing needs, near the place that was asked for.</summary>
    public enum On { Open, Tree, Rock, Bank, Water, Road, Edge, Below }

    /// <param name="Id">The material, and a number where there is more than one.</param>
    public sealed record Place(string Id, On On, float X, float Z)
    {
        public string Material => Id.Split('.')[0];
    }

    // The better herbs and the one flower stand where strong creatures live: the Knight in the east and the Slayer in the south. The Veilcap grows in the dungeon's den.
    public static IReadOnlyList<Place> Places { get; } =
    [
        new("sunwort", On.Open, 34, 44), new("bluecap", On.Bank, -96, 150), new("frostmint", On.Bank, 118, 190), new("bitterroot", On.Tree, 78, -64), new("puffball", On.Tree, -158, 186), new("emberleaf", On.Open, -156, 300), new("swiftgrass", On.Road, -78, 100),
        new("stonecress", On.Rock, 168, 236), new("dreambell", On.Tree, -72, 402), new("wheelflower", On.Open, -100, 430), new("veilcap", On.Below, -29.5f, 22.6f),
        new("iron.1", On.Rock, -70, -62), new("iron.2", On.Rock, 178, 46), new("oak.1", On.Tree, -104, 28), new("oak.2", On.Tree, 140, -40), new("linen.1", On.Open, -26, 186), new("linen.2", On.Open, 92, 28),
        new("river_trout", On.Water, 66, 158), new("silver_perch", On.Water, -170, 172), new("crayfish", On.Water, 236, 206),
        new("wheat", On.Edge, 104, 112), new("carrot", On.Edge, 164, 226), new("wild_onion", On.Edge, -84, 126), new("apple", On.Tree, 212, 330),
    ];

    /// <summary>The nearest ground of the right kind. Found the same way every time, because the land is always the same.</summary>
    public static Vector3 Ground(Place p, Patch land, Groves groves)
    {
        var wish = new Vector2(p.X, p.Z);
        Vector2 Around(Vector2 from, float least, Func<Vector2, bool> good) { for (var i = 0; i < 4000; i++) { var at = from + new Vector2(MathF.Cos(i * 2.4f), MathF.Sin(i * 2.4f)) * (least + 0.25f * MathF.Sqrt(i)); if (good(at)) return at; } throw new InvalidOperationException($"No ground for {p.Id}."); }
        Vector2 Beside(bool rock) { var by = groves.All.Where(g => g.Radius > 0 && g.Rock == rock && g.Model != "poplar" && g.Spot.DistanceTo(Patch.Middle) < Patch.PlayRadius - 8).MinBy(g => g.Spot.DistanceTo(wish)); return Around(by.Spot, by.Radius + 0.75f, q => groves.Free(q, 0.3f)); }
        Vector2 River(float gap) => Around(wish, 0, q => MathF.Abs(land.NearRiver(q).Gap - gap) < 0.5f && groves.Free(q, 0.4f));
        var found = p.On switch
        {
            On.Tree => Beside(rock: false), On.Rock => Beside(rock: true), On.Bank => River(Patch.RiverWidth + 2.6f), On.Water => River(Patch.RiverWidth - 1.4f),
            On.Road => Around(wish, 0, q => land.RoadGap(q) is > 2.6f and < 3.6f && groves.Free(q, 0.4f)), On.Edge => Around(wish, 0, q => Patch.InField(q) is > -1.6f and < -0.5f && land.RoadGap(q) > 2 && groves.Free(q, 0.4f)),
            _ => Around(wish, 0, q => groves.Open(q, 1)),
        };
        return new(found.X, p.On == On.Water ? land.NearRiver(found).Level + 0.02f : land.Height(found.X, found.Y), found.Y);
    }
}
