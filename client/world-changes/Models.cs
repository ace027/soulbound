using System.Numerics;
using System.Runtime.InteropServices;

namespace Soulbound.WorldChanges;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct ModelVertex(Vector3 Position, Vector3 Normal, Vector2 Uv, Vector3 Color);

/// <summary>One mesh in metres. Front faces are clockwise. Colors are sRGB, and Uv repeats every 2 m for a detail pattern.</summary>
public sealed record Model(ModelVertex[] Vertices, int[] Indices)
{
    public int Triangles => Indices.Length / 3;
}

/// <summary>Placeholder models at three detail levels, shared so that both programs draw the same shapes.</summary>
public static class PieceModels
{
    public const int Levels = 3;

    /// <summary>A piece closer than this, in metres, uses at least level 0, then level 1. Further away level 2 is enough.</summary>
    public const float NearEnd = 20, MiddleEnd = 55;

    // These come before the models, which are built from them in this order.
    private static readonly Vector3 Stone = new(0.62f, 0.6f, 0.56f), Wood = new(0.5f, 0.36f, 0.22f), Beam = new(0.33f, 0.23f, 0.15f),
        Plaster = new(0.85f, 0.79f, 0.66f), Tile = new(0.6f, 0.28f, 0.2f), Iron = new(0.3f, 0.31f, 0.34f), Rock = new(0.55f, 0.47f, 0.36f),
        Thorn = new(0.27f, 0.36f, 0.16f), Glass = new(0.2f, 0.28f, 0.36f);

    private static readonly Model[][] Whole = [.. Enum.GetValues<PieceKind>().Select(k => ByLevel(level => Build(k, level)))];
    private static readonly Model[][] Broken = [.. Enum.GetValues<PieceKind>().Select(k => ByLevel(level => Rubble(k, level)))];

    /// <summary>The coarsest level allowed at this distance. A finer one is always allowed, for example for a whole group of pieces.</summary>
    public static int LevelAt(float distance) => distance < NearEnd ? 0 : distance < MiddleEnd ? 1 : 2;

    /// <param name="level">0 is the finest.</param>
    public static Model Of(PieceKind kind, PieceState state, int level) => state switch
    {
        PieceState.Whole => Whole[(int)kind][level],
        PieceState.Rubble => Broken[(int)kind][level],
        _ => throw new ArgumentException("An empty place has no model.", nameof(state)),
    };

    private static Model[] ByLevel(Func<int, Model> build) => [.. Enumerable.Range(0, Levels).Select(build)];

    // Walls stand in the X-Y plane with their outside towards +Z, and every model stands on height 0 in the middle of its cell or edge.
    private static Model Build(PieceKind kind, int level)
    {
        var m = new ModelBuilder();
        switch (kind)
        {
            case PieceKind.Foundation:
                m.Stones(level, new(-1, 0, -1), new(1, 0.3f, 1), 1, 3, Stone * 0.9f);
                break;
            case PieceKind.Floor:
                Planks(m, level, new(-1, 0, -1), new(1, 0.2f, 1), 6, Wood);
                break;
            case PieceKind.Wall:
                Timber(m, level, -1, 1, 0, 2.5f);
                break;
            case PieceKind.WindowWall:
                Timber(m, level, -1, 1, 0, 0.9f);
                Timber(m, level, -1, -0.45f, 0.9f, 1.8f);
                Timber(m, level, 0.45f, 1, 0.9f, 1.8f);
                Timber(m, level, -1, 1, 1.8f, 2.5f);
                m.Box(new(-0.45f, 0.9f, -0.02f), new(0.45f, 1.8f, 0.02f), Glass);
                if (level < 2)
                {
                    m.Box(new(-0.03f, 0.9f, -0.06f), new(0.03f, 1.8f, 0.06f), Beam);
                    m.Box(new(-0.55f, 0.82f, -0.14f), new(0.55f, 0.9f, 0.16f), Beam);
                }
                break;
            case PieceKind.Doorway:
                Timber(m, level, -1, -0.55f, 0, 2.5f);
                Timber(m, level, 0.55f, 1, 0, 2.5f);
                Timber(m, level, -0.55f, 0.55f, 2.1f, 2.5f);
                break;
            case PieceKind.Door:
                Planks(m, level, new(-0.55f, 0, -0.05f), new(0.55f, 2.1f, 0.05f), 5, Wood * 0.8f);
                if (level == 0)
                    foreach (float y in (float[])[0.4f, 1.6f]) m.Box(new(-0.5f, y, -0.08f), new(0.5f, y + 0.1f, 0.08f), Iron, 0.01f);
                break;
            case PieceKind.Roof:
                RoofSlope(m, level, 0);
                break;
            case PieceKind.RoofUpper:
                RoofSlope(m, level, 1);
                break;
            case PieceKind.TownWall:
                m.Stones(level, new(-1, 0, -0.5f), new(1, 2.5f, 0.5f), 5, 4, Stone);
                break;
            case PieceKind.TownWallTop:
                m.Stones(level, new(-1, 0, -0.5f), new(1, 1.4f, 0.5f), 3, 4, Stone);
                m.Stones(level, new(-1, 1.4f, 0.1f), new(-0.2f, 2.5f, 0.5f), 2, 2, Stone);
                m.Stones(level, new(0.2f, 1.4f, 0.1f), new(1, 2.5f, 0.5f), 2, 2, Stone);
                break;
            case PieceKind.GateArch:
                m.Stones(level, new(-1, 0, -0.5f), new(-0.75f, 2.5f, 0.5f), 5, 1, Stone);
                m.Stones(level, new(0.75f, 0, -0.5f), new(1, 2.5f, 0.5f), 5, 1, Stone);
                m.Stones(level, new(-0.75f, 2.2f, -0.5f), new(0.75f, 2.5f, 0.5f), 1, 3, Stone);
                break;
            case PieceKind.Gate:
                Planks(m, level, new(-0.75f, 0, -0.12f), new(0.75f, 2.2f, 0.12f), 6, Beam);
                if (level < 2)
                    foreach (float y in (float[])[0.3f, 1.1f, 1.9f]) m.Box(new(-0.75f, y, -0.16f), new(0.75f, y + 0.14f, 0.16f), Iron, level == 0 ? 0.02f : 0);
                break;
            case PieceKind.Rampart:
                // Rough stone pushed out of the ground, a little higher in the middle. It starts below the ground to hide dips.
                int slabs = level == 0 ? 7 : level == 1 ? 4 : 2;
                for (int i = 0; i < slabs; i++)
                {
                    float x0 = -1 + 2f * i / slabs, x1 = x0 + 2f / slabs, high = 2.7f + 0.45f * ModelBuilder.Vary(i * 3 + 1);
                    float thick = 0.45f + 0.12f * ModelBuilder.Vary(i * 3 + 2);
                    m.Box(new(x0, -0.5f, -thick), new(x1, high, thick), Rock * (1 + 0.15f * ModelBuilder.Vary(i * 3)), level == 0 ? 0.09f : 0);
                }
                break;
            case PieceKind.Thicket:
                int stems = level == 0 ? 34 : level == 1 ? 16 : 7;
                for (int i = 0; i < stems; i++)
                {
                    // Fewer stems are thicker, so the wall looks about as dense from afar.
                    float x = -0.95f + 1.9f * (i + 0.5f) / stems, lean = 0.55f * ModelBuilder.Vary(i * 4), high = 2.1f + 0.6f * ModelBuilder.Vary(i * 4 + 1);
                    float radius = level == 0 ? 0.11f : level == 1 ? 0.16f : 0.26f;
                    m.Spike(new(x, -0.5f, 0.35f * ModelBuilder.Vary(i * 4 + 2)), new(x + lean, high, 0.45f * ModelBuilder.Vary(i * 4 + 3)), radius, level == 0 ? 6 : level == 1 ? 4 : 3,
                        Thorn * (1 + 0.25f * ModelBuilder.Vary(i)));
                }
                break;
        }
        return m.Done();
    }

    private static void Planks(ModelBuilder m, int level, Vector3 min, Vector3 max, int count, Vector3 color)
    {
        if (level > 0) count = 1;
        float wide = (max.X - min.X) / count;
        for (int i = 0; i < count; i++)
            m.Box(min with { X = min.X + i * wide }, max with { X = min.X + (i + 1) * wide }, count == 1 ? color : color * (1 + 0.12f * ModelBuilder.Vary(i)), level == 0 ? 0.015f : 0);
    }

    /// <summary>A plastered wall panel in a timber frame.</summary>
    private static void Timber(ModelBuilder m, int level, float x0, float x1, float y0, float y1)
    {
        if (level == 2)
        {
            m.Box(new(x0, y0, -0.1f), new(x1, y1, 0.1f), Plaster);
            return;
        }
        // The panel ends inside its frame, so no two faces share a plane and flicker.
        bool top = x1 - x0 >= 1.5f;
        m.Box(new(x0 + 0.02f, y0, -0.08f), new(x1 - 0.02f, top ? y1 - 0.02f : y1, 0.08f), Plaster);
        float bevel = level == 0 ? 0.015f : 0, beam = MathF.Min(0.14f, (x1 - x0) / 4);
        m.Box(new(x0, y0, -0.12f), new(x0 + beam, y1, 0.12f), Beam, bevel);
        m.Box(new(x1 - beam, y0, -0.12f), new(x1, y1, 0.12f), Beam, bevel);
        if (!top) return;
        m.Box(new(x0 + beam, y1 - 0.14f, -0.12f), new(x1 - beam, y1, 0.12f), Beam, bevel);
        if (level == 0 && y1 - y0 > 2) m.Box(new(x0 + beam, y0 + 1.1f, -0.11f), new(x1 - beam, y0 + 1.22f, 0.11f), Beam, bevel);
    }

    /// <summary>Two metres of roof that rises 1 m towards +Z, closed below so gables have no holes.</summary>
    private static void RoofSlope(ModelBuilder m, int level, float low)
    {
        m.Prism([new(-1, 0), new(1, 0), new(1, low + 1), .. low > 0 ? [new Vector2(-1, low)] : Array.Empty<Vector2>()], -1, 1, level == 2 ? Tile : Plaster * 0.9f);
        if (level == 2) return;
        int rows = level == 0 ? 5 : 2, across = level == 0 ? 5 : 1;
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < across; i++)
            {
                float z0 = -1 + 2f * r / rows, z1 = z0 + 2f / rows, y0 = low + (z0 + 1) / 2, y1 = low + (z1 + 1) / 2;
                float x0 = -1 + 2f * i / across, x1 = x0 + 2f / across, thick = 0.1f;
                m.Prism([new(z0, y0), new(z1, y1), new(z1, y1 + 0.02f), new(z0, y0 + thick)], x0, x1, Tile * (1 + 0.15f * ModelBuilder.Vary(r * across + i)));
            }
    }

    private static Model Rubble(PieceKind kind, int level)
    {
        var m = new ModelBuilder();
        var (color, long_) = kind switch
        {
            PieceKind.Foundation or PieceKind.TownWall or PieceKind.TownWallTop or PieceKind.GateArch => (Stone, false),
            PieceKind.Rampart => (Rock, false),
            PieceKind.Roof or PieceKind.RoofUpper => (Tile, false),
            PieceKind.Thicket => (Thorn, true),
            PieceKind.Wall or PieceKind.WindowWall or PieceKind.Doorway => (Plaster * 0.85f, false),
            _ => (Wood, true),
        };
        int lumps = level == 0 ? 11 : level == 1 ? 6 : 4;
        for (int i = 0; i < lumps; i++)
        {
            float V(int n) => ModelBuilder.Vary(i * 11 + n + (int)kind * 131);
            float size = (level == 2 ? 0.34f : 0.26f) * (1 + 0.4f * V(0));
            var half = long_ ? new Vector3(0.6f * (1 + 0.2f * V(0)), size * 0.35f, size * 0.4f) : new Vector3(size, size * 0.7f, size * 0.85f);
            // Spread evenly around the middle, so a heap covers the same ground at every level.
            float away = 0.75f * MathF.Sqrt((i + 0.5f) / lumps);
            // Every third lump is a beam or a darker stone, so heaps don't look like one block.
            var tint = i % 3 == 2 ? (color == Plaster * 0.85f ? Beam : color * 0.7f) : color * (1 + 0.15f * V(1));
            var turn = Matrix4x4.CreateFromYawPitchRoll(V(2) * 3.1f, V(3) * 0.5f, V(4) * 0.5f);
            turn.Translation = new Vector3(MathF.Sin(i * 2.4f) * away, half.Y * 0.8f + 0.1f * (1 + V(6)), MathF.Cos(i * 2.4f) * away);
            m.Box(-half, half, tint, level == 0 ? size * 0.12f : 0, turn);
        }
        return m.Done();
    }
}

/// <summary>A new body part, stuck to one bone. In model space with the skeleton at rest, like the bodies of the first speed test.</summary>
/// <param name="Bone">The bone's name in the first speed test. Players, soldiers and stand-ins all have it.</param>
public sealed record AttachedModel(string Bone, Model Model);

/// <summary>
/// The parts that evolving adds or swaps. Their color comes from <see cref="CharacterStats.Color"/>; the vertex colors only shade
/// it. They move rigidly with their bone, cast shadows, and grow with <see cref="CharacterStats.Scale"/>.
/// </summary>
public static class PartModels
{
    public const int Levels = 3;

    private static readonly Dictionary<Enum, AttachedModel[][]> All = new Enum[]
    {
        HeadPart.Horns, HeadPart.Crown, ShoulderPart.Plates, ShoulderPart.Spikes, BackPart.FeatherWings, BackPart.LeatherWings,
    }.ToDictionary(p => p, p => Enumerable.Range(0, Levels).Select(level => Build(p, level)).ToArray());

    /// <summary>Everything this character wears since evolving. At most five meshes.</summary>
    /// <param name="level">0 for a body in full detail, 1 for a coarser one, 2 for a stand-in.</param>
    public static IEnumerable<AttachedModel> Of(CharacterStats stats, int level)
    {
        IEnumerable<AttachedModel> found = [];
        if (stats.Head != HeadPart.None) found = found.Concat(All[stats.Head][level]);
        if (stats.Shoulders != ShoulderPart.None) found = found.Concat(All[stats.Shoulders][level]);
        if (stats.Back != BackPart.None) found = found.Concat(All[stats.Back][level]);
        return found;
    }

    /// <summary>One part on its own, for programs that load every model once. None gives an empty list.</summary>
    public static IReadOnlyList<AttachedModel> Of(Enum part, int level) => All.TryGetValue(part, out var levels) ? levels[level] : [];

    private static AttachedModel[] Build(Enum part, int level)
    {
        int sides = level == 0 ? 10 : level == 1 ? 6 : 3, joints = level == 0 ? 6 : level == 1 ? 3 : 1;
        AttachedModel On(string bone, Action<ModelBuilder> build)
        {
            var m = new ModelBuilder();
            build(m);
            return new AttachedModel(bone, m.Done());
        }
        AttachedModel[] Both(string bone, Action<ModelBuilder, float> build) => [On(bone + "_l", m => build(m, 1)), On(bone + "_r", m => build(m, -1))];
        var white = Vector3.One;
        switch (part)
        {
            case HeadPart.Horns:
                // Out to the sides, then up and forward.
                return [On("head", m =>
                {
                    foreach (float s in (float[])[1, -1])
                        m.Curve(t => new Vector3(s * (0.09f + 0.2f * MathF.Sin(t * 1.9f)), 1.76f + 0.34f * t * t, 0.02f + 0.1f * t), 0.04f, joints + 1, sides, white * 0.95f);
                })];
            case HeadPart.Crown:
                return [On("head", m =>
                {
                    int spikes = level == 2 ? 4 : 7;
                    for (int i = 0; i < spikes; i++)
                    {
                        float a = i * MathF.Tau / spikes;
                        var outward = new Vector3(MathF.Sin(a), 0, MathF.Cos(a));
                        m.Spike(new Vector3(0, 1.78f, 0.01f) + outward * 0.1f, new Vector3(0, 2.02f, 0.01f) + outward * 0.19f, level == 2 ? 0.05f : 0.035f, Math.Min(sides, 6 - level), white * 0.95f);
                    }
                })];
            case ShoulderPart.Plates:
                return Both("shoulder", (m, s) =>
                {
                    int plates = level == 0 ? 3 : level == 1 ? 2 : 1;
                    for (int i = 0; i < plates; i++)
                    {
                        float drop = 0.07f * i, wide = 0.12f + 0.012f * i;
                        var tilt = Matrix4x4.CreateRotationZ(-s * (0.35f + 0.25f * i));
                        tilt.Translation = new Vector3(s * (0.21f + 0.035f * i), 1.54f - drop, 0);
                        m.Box(new(-wide, -0.03f, -0.13f), new(wide, 0.03f, 0.13f), white * (1 - 0.12f * i), level == 0 ? 0.02f : 0, tilt);
                    }
                });
            case ShoulderPart.Spikes:
                return Both("shoulder", (m, s) =>
                {
                    var tilt = Matrix4x4.CreateRotationZ(-s * 0.4f);
                    tilt.Translation = new Vector3(s * 0.21f, 1.53f, 0);
                    m.Box(new(-0.12f, -0.035f, -0.13f), new(0.12f, 0.035f, 0.13f), white * 0.8f, level == 0 ? 0.02f : 0, tilt);
                    for (int i = -1; i <= 1; i++)
                        if (level < 2 || i == 0)
                            m.Spike(new(s * 0.22f, 1.54f, i * 0.08f), new(s * (0.36f - 0.04f * Math.Abs(i)), 1.8f - 0.06f * Math.Abs(i), i * 0.14f), 0.035f, Math.Min(sides, 6), white);
                });
            default:
                bool feathers = part is BackPart.FeatherWings;
                return [On("chest", m => { Wing(m, level, 1, feathers); Wing(m, level, -1, feathers); })];
        }
    }

    /// <summary>A half-open wing behind the back: an arm with either long feathers or skin between bony fingers.</summary>
    private static void Wing(ModelBuilder m, int level, float s, bool feathers)
    {
        Vector3 root = new(s * 0.07f, 1.42f, -0.13f), elbow = new(s * 0.55f, 1.85f, -0.35f), tip = new(s * 1.15f, 1.7f, -0.5f);
        int sides = level == 0 ? 8 : 4;
        if (level < 2)
        {
            m.Spike(elbow, root, 0.045f, sides, Vector3.One * 0.8f);
            m.Spike(elbow, tip, 0.045f, sides, Vector3.One * 0.8f);
        }
        int count = feathers ? (level == 0 ? 14 : level == 1 ? 7 : 3) : (level == 0 ? 6 : level == 1 ? 4 : 2);
        Vector3 Along(float t) => t < 0.5f ? Vector3.Lerp(root, elbow, t * 2) : Vector3.Lerp(elbow, tip, t * 2 - 1);
        Vector3 End(float t) => Along(t) + new Vector3(s * (0.05f + 0.35f * t), -0.55f - 0.45f * MathF.Sin(t * 2.6f), -0.05f - 0.1f * t);
        for (int i = 0; i < count; i++)
        {
            float t0 = i / (float)count, t1 = (i + 1f) / count, mid = (t0 + t1) / 2;
            if (feathers)
                // Feathers overlap a little and are rounded off by a point.
                m.Sheet([Along(t0), Along(t1), Vector3.Lerp(Along(t1), End(t1), 0.8f), End(mid), Vector3.Lerp(Along(t0), End(t0), 0.8f)], 0.012f + 0.006f * (i % 2), Vector3.One * (i % 2 == 0 ? 1 : 0.86f));
            else
            {
                m.Sheet([Along(t0), Along(t1), End(t1), Vector3.Lerp(End(mid), Along(mid), 0.25f), End(t0)], 0.01f, Vector3.One * 0.75f);
                if (level == 0) m.Spike(Along(t1), End(t1), 0.02f, 5, Vector3.One);
            }
        }
    }
}
