using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// A town of a seed as the server knows it: where it stands, where people work in it, and the ways through it. <see cref="TownPlan"/> and <see cref="TownDay"/> know the answers, for the game too. The Wellspring is one of these as well, with a shrine and nobody around it.
/// </summary>
public sealed class Township
{
    private readonly SeedLand _land;
    private readonly Lock _lock = new();
    private TownDay? _day;

    public TownPlan Plan { get; }
    public string Id => Plan.Place.Id;
    /// <summary>Whether people live in it.</summary>
    public bool Haven => Plan.Place.Kind == PlaceKind.Haven;
    public Vector2 Middle { get; }
    public Vector2 Shrine { get; }
    /// <summary>The forges, workbenches, brewing tables and fires.</summary>
    public IReadOnlyList<Workplace> Works { get; }

    private Township(SeedLand land, TownPlan plan)
    {
        _land = land; Plan = plan; Middle = land.Here(plan.Place.X, plan.Place.Z); Shrine = land.Here(plan.TheShrine.X, plan.TheShrine.Z); Works = [.. plan.Things.Where(t => TownKit.IsStation(t.What)).Select(t => new Workplace(t.What, land.Here(t.X, t.Z)))];
    }

    internal static Township[] Of(SeedLand land) => [.. TownPlan.In(land.Earth).Select(p => new Township(land, new TownPlan(land.Earth, p)))];

    /// <summary>Meters from its wall or its shrine, whichever is nearer.</summary>
    public float Gap(Vector2 at) => MathF.Min(Vector2.Distance(Middle, at) - (float)TownPlan.WallAt, Vector2.Distance(Shrine, at));
    /// <summary>Its lamps, as <see cref="Map.Lamps"/> has them.</summary>
    internal IEnumerable<Vector4> Lamps(TownKit kit) => Plan.Things.Where(t => t.What == TownPlan.Lamp).Select(t => new Vector4(kit.Foot(t, _land) + new Vector3(0, 2.95f, 0), 7.5f * 0.8f));
    /// <summary>Before the shrine, where everybody may stand.</summary>
    public (Vector2 At, float Yaw) Outside { get { var s = Plan.TheShrine; var way = new Vector2((float)s.FaceX, (float)s.FaceZ); return (Shrine + way * 3.3f, Flat.YawTo(way)); } }

    /// <summary>Where its people spend their day. It is worked out once.</summary>
    internal TownDay Day(ContentSet content) { lock (_lock) return _day ??= new TownDay(_land.Earth, Plan, content.People.Towns); }
    internal Vector2 Here(Stand s) => _land.Here(s.X, s.Z);
    /// <summary>Where the trader stands who sells to those the town keeps out.</summary>
    internal Vector2 Stall(ContentSet content) => Here(Day(content).Stall);
    /// <summary>The people of the town with their day, by their post.</summary>
    internal IEnumerable<(string Id, Rounds Day)> People(ContentSet content, double hour)
    {
        var all = Day(content).All; for (var i = 0; i < all.Count; i++) { var p = all[i]; yield return (Rules.Townsfolk.Id(Id, p.Post.Id), new Rounds(At(p.Day), At(p.Evening), At(p.Night), [.. p.Walks.Select(w => new Route(w.Select(q => _land.Here(q.X, q.Z))))], i, hour, p.Post.Night == "home")); }
        Post At(Stand s) => new(Here(s), MathF.Atan2((float)s.FaceX, (float)s.FaceZ) * 180 / MathF.PI);
    }
    /// <summary>A way on foot in it or around it.</summary>
    internal Route Way(ContentSet content, Vector2 a, Vector2 b)
    {
        var (ax, az) = _land.There(a.X, a.Y); var (bx, bz) = _land.There(b.X, b.Y); return new(Day(content).Path(ax, az, bx, bz) is { } way ? way.Select(p => _land.Here(p.X, p.Z)) : [a, b]);
    }
}
