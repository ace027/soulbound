using System.Numerics;

namespace Soulbound.World;

/// <summary>
/// The ground of a land with everything solid on it, and its water: where a foot stands, what is in the way, how deep it is. For whoever has no physics engine, such as a server. The game asks its engine instead, and "--map" checks that both say the same.
/// </summary>
/// <param name="ruin">The rooms under the old ruin, if they lie beside the land and not below it.</param>
/// <param name="built">What people built in the world beyond the hand-made ground.</param>
/// <param name="posts">What they built there that is round.</param>
/// <param name="rocks">Boulders that no dice have thrown.</param>
/// <param name="dens">What lies behind the doors of that world, beside the land as well.</param>
public sealed class Terrain(Patch patch, SeedLand? wide, Solids solid, Ruin? ruin = null, IEnumerable<(Hull Hull, Matrix4x4 Stands)>? built = null, IEnumerable<Solids.Trunk>? posts = null, IEnumerable<Solids.Rock>? rocks = null, Dens? dens = null)
{
    /// <summary>A slope steeper than this can't be stood on. It is how far up its face looks.</summary>
    public const float Steepest = 0.62f;
    /// <summary>What a foot climbs without a jump.</summary>
    public const float StepUp = 0.42f;
    private const float Stride = 0.5f;
    /// <summary>In meters. Nobody sees, strikes or walks this far at once. To look along such a way in a whole world would take minutes, and a player's game may ask for one.</summary>
    public const float Farthest = 1000;

    public Patch Patch => patch;
    public SeedLand? Wide => wide;
    public Solids Solid => solid;
    /// <summary>What stands in the world beyond the hand-made ground.</summary>
    public WideSolids? Beyond { get; private set; } = wide is null ? null : new(wide, (x, z) => Patch.Holds(x, z) ? patch.Height(x, z) : wide.Height(x, z), built ?? [], posts, rocks);
    public Dens? Dens => dens;
    /// <summary>The same land for a world of its own, where something can come to stand that doesn't elsewhere.</summary>
    public Terrain Own() { var own = (Terrain)MemberwiseClone(); own.Beyond = Beyond?.Own(); return own; }

    /// <summary>The height of the bare ground.</summary>
    public float Height(float x, float z) => ruin?.Spans(x, z) == true ? ruin.Floor : dens?.At(x, z) is >= 0 and var den ? dens[den].Floor(x, z) : wide is not null && !Patch.Holds(x, z) ? wide.Height(x, z) : patch.Height(x, z);
    public Vector3 On(Vector2 at) => new(at.X, Height(at.X, at.Y), at.Y);
    public Vector3 Normal(float x, float z) => Space.Unit(new(Height(x - 0.5f, z) - Height(x + 0.5f, z), 1, Height(x, z - 0.5f) - Height(x, z + 0.5f)));

    /// <summary>How high the water stands here, whether or not the ground is above it. Far below everything where there is none.</summary>
    public float Water(float x, float z)
    {
        if (ruin?.Spans(x, z) == true || dens?.At(x, z) >= 0) return -999; if (wide?.Water(x, z) is { } level) return level; var (gap, own) = patch.NearRiver(new(x, z)); return gap < Patch.RiverWidth + 6 ? own : -999;
    }

    /// <summary>The first solid thing in the way, near Dawnwick or anywhere in the world. The ground isn't one.</summary>
    private bool Meets(Vector3 from, Vector3 to, out float share, out Vector3 normal)
    {
        if (Beyond is not null && !(Vector3.DistanceSquared(from, to) < Farthest * Farthest)) { share = 0; normal = Vector3.UnitY; return true; }
        if (dens?.At(from.X, from.Z) is >= 0 and var den) return dens.Solid(den).Hit(from, to, out share, out normal);
        var any = solid.Hit(from, to, out share, out normal); if (Beyond is null || !Beyond.Hit(from, to, out var farther, out var other) || farther >= share) return any;
        share = farther; normal = other; return true;
    }

    /// <summary>The height of the first thing to stand on at or below a point: a floor, a bridge, a rock, or the ground.</summary>
    /// <param name="normal">Which way its face looks.</param>
    public float Floor(Vector3 from, out Vector3 normal)
    {
        var ground = Height(from.X, from.Z); var least = Math.Min(ground, from.Y - 0.01f);
        if (Meets(from, new(from.X, least, from.Z), out var share, out normal)) return from.Y + (least - from.Y) * share;
        normal = Normal(from.X, from.Z); return ground;
    }

    /// <summary>What a foot at this height stands on. It looks from knee height, as the game does.</summary>
    public float Under(Vector3 foot) => Floor(foot with { Y = Math.Max(foot.Y, Height(foot.X, foot.Z)) + 0.55f }, out _);

    /// <summary>The first thing in the way from one point to another, the ground among them.</summary>
    public bool Hit(Vector3 from, Vector3 to, out Vector3 at)
    {
        var any = Meets(from, to, out var share, out _); at = from + (to - from) * share;
        // The ground: step by step, and then ever closer.
        var way = at - from; var steps = (int)(Space.Length(Space.Flat(way)) / Stride) + 1; float free = 0;
        for (var i = 1; i <= steps; i++)
        {
            var far = i / (float)steps; if (!Below(from + way * far)) { free = far; continue; }
            for (var k = 0; k < 12; k++) { var half = (free + far) / 2; if (Below(from + way * half)) far = half; else free = half; }
            at = from + way * free; return true;
        }
        return any;
    }

    /// <summary>
    /// Whether a body can have gone from one place to another without passing through a wall. Only its middle is looked at, at the knee and at the chest: a real one keeps a third of a meter away from walls, so it never comes close.
    /// Between two messages it may have gone around a corner, so ways with one bend count too.
    /// </summary>
    /// <param name="tall">How tall it is, against a Human.</param>
    public bool Passes(Vector3 from, Vector3 to, float tall)
    {
        const float knee = StepUp + 0.13f; var chest = 1.3f * tall;
        bool Free(Vector3 a, Vector3 b) => !Meets(a with { Y = a.Y + knee }, b with { Y = b.Y + knee }, out _, out _) && !Meets(a with { Y = a.Y + chest }, b with { Y = b.Y + chest }, out _, out _);
        if (Free(from, to)) return true;
        var way = Space.Flat(to - from); var far = Space.Length(way); if (far < 0.05f) return false; var side = new Vector3(way.Z, 0, -way.X) / far; var middle = (from + to) / 2;
        foreach (var off in (ReadOnlySpan<float>)[0.4f, -0.4f, 0.9f, -0.9f]) if (Free(from, middle + side * off) && Free(middle + side * off, to)) return true;
        return false;
    }

    /// <summary>Whether somebody who stands here can see that. A creature stands a little elsewhere on every screen, so its middle and its upper end both count.</summary>
    public bool Sees(Vector3 foot, float tall, Vector3 there, float middle)
    {
        var eye = foot with { Y = foot.Y + 1.4f * tall }; return Clear(eye, there with { Y = there.Y + middle }) || Clear(eye, there with { Y = there.Y + middle * 1.6f });
    }

    private bool Below(Vector3 p) => p.Y < Height(p.X, p.Z);
    public bool Clear(Vector3 from, Vector3 to) => !Hit(from, to, out _);
}
