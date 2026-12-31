using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>
/// The shapes of what towns are built of, so that a server can put up the towns of a seed without the models. The game writes them down from what its physics engine holds: each stands on its own, <see cref="Apart"/> meters from the one before.
/// Whoever gives a model another shape has to write the file again.
/// </summary>
public sealed class TownKit
{
    public const float Apart = 60;
    /// <summary>What is in the file, in its order. A shrine isn't, because the hand-made ground has one.</summary>
    public static IReadOnlyList<string> Kinds { get; } = [TownPlan.Wall, TownPlan.Tower, TownPlan.Arch, TownPlan.Lamp, TownPlan.Fountain, "house_a", "house_b", "house_c", "shop", "inn", Crafting.Forge, Crafting.Workbench, Crafting.BrewingTable, Crafting.CookingFire, Ruin, Chest];
    /// <summary>The stones around the door of a dungeon, and the chest inside. They aren't of any town.</summary>
    public const string Ruin = "ruin", Chest = "chest";
    public static bool IsStation(string what) => what is Crafting.Forge or Crafting.Workbench or Crafting.BrewingTable or Crafting.CookingFire;

    private sealed record Model(List<(Hull Hull, Matrix4x4 Stands)> Parts, List<Solids.Trunk> Posts, float Reach);
    private readonly Dictionary<string, Model> _models = [];

    public TownKit(Solids file)
    {
        static int Of(float x) => (int)MathF.Round(x / Apart);
        for (var i = 0; i < Kinds.Count; i++)
        {
            var parts = file.Houses.Where(h => Of(h.Stands.M41) == i).Select(h => { var m = h.Stands; m.M41 -= i * Apart; return (Hull: file.Hulls[h.Hull], Stands: m); }).ToList(); var posts = file.Trunks.Where(t => Of(t.Foot.X) == i).Select(t => t with { Foot = t.Foot with { X = t.Foot.X - i * Apart } }).ToList();
            if (parts.Count + posts.Count == 0) throw new InvalidDataException($"The file has no {Kinds[i]}."); _models[Kinds[i]] = new(parts, posts, parts.Select(p => p.Hull.High - p.Hull.Low).Select(s => MathF.Max(s.X, s.Z) / 2).DefaultIfEmpty(0).Max());
        }
    }

    /// <summary>How far a model reaches from its middle: half the width of its widest part.</summary>
    public float Reach(string what) => _models[what].Reach;

    /// <summary>One of them, turned and put somewhere.</summary>
    public IEnumerable<(Hull Hull, Matrix4x4 Stands)> Parts(string what, Vector3 at, float yaw) { var there = Matrix4x4.CreateRotationY(yaw) * Matrix4x4.CreateTranslation(at); return _models[what].Parts.Select(p => (p.Hull, p.Stands * there)); }
    public IEnumerable<Solids.Trunk> Posts(string what, Vector3 at) => _models[what].Posts.Select(t => t with { Foot = t.Foot + at });

    /// <summary>The lowest ground under the corners of something this wide, so that nothing floats on a slope.</summary>
    public static float Lowest(Func<float, float, float> height, Vector2 at, float reach)
    {
        var low = height(at.X, at.Y); if (reach < 1.2f) return low;
        for (var i = 0; i < 8; i++) { var (z, x) = MathF.SinCos(i * MathF.Tau / 8); low = Math.Min(low, height(at.X + x * reach, at.Y + z * reach)); }
        return low;
    }

    /// <summary>Where one thing of a town stands.</summary>
    public Vector3 Foot(TownThing t, SeedLand land) { var at = land.Here(t.X, t.Z); return new(at.X, IsStation(t.What) ? land.Height(at.X, at.Y) : Lowest(land.Height, at, Math.Min(Reach(t.What), 4)), at.Y); }

    /// <summary>Everything in a town that stops somebody, but for its shrine.</summary>
    public (List<(Hull Hull, Matrix4x4 Stands)> Parts, List<Solids.Trunk> Posts) Raise(TownPlan plan, SeedLand land)
    {
        var parts = new List<(Hull, Matrix4x4)>(); var posts = new List<Solids.Trunk>();
        foreach (var t in plan.Things)
        {
            if (t.What == TownPlan.Shrine) continue; var foot = Foot(t, land); parts.AddRange(Parts(t.What, foot, MathF.Atan2((float)t.FaceX, (float)t.FaceZ))); posts.AddRange(Posts(t.What, foot));
        }
        return (parts, posts);
    }
}
