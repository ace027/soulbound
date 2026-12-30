namespace Soulbound.World;

/// <summary>
/// The creatures of the other lands. Each fights the way its behavior in the Bestiary says, so that a fight can be read by its shape: the blows belong to the behavior, and only size, speed and color to the kind.
/// They borrow the few bodies there are, in one plain color, until they have their own.
/// </summary>
public sealed partial record Kind
{
    private enum Frame { Figure, Beast, Drift }
    private enum Way { Swarm, Bruiser, Skirmisher, Shooter, Ambusher, Caster, Controller }

    private const string Will = "ff5c38", Fire = "ff8a2a", Frost = "7fd0ff", Storm = "ffe45a", Null = "b070ff", Ghostly = "9fe6d8", Light = "ffd45a", Venom = "9ad84a", Mindful = "ff8ad0";

    /// <summary>Champions reach farther and warn longer, because they are larger.</summary>
    private const float FarReach = 1.35f, LongWarning = 1.2f;

    private static Move Blow(Frame frame, int n, Shape shape, float length, float width, float wind) => frame switch
    {
        Frame.Figure => Swing(n, shape, length, width, wind),
        Frame.Beast => new("windup", "gore", shape, length, width, wind, 0.11f, 0.60f) { WindSpeed = 0.70f / wind },
        _ => new("gather", "burst", shape, length, width, wind, 0.12f, 0.60f) { WindSpeed = 1.50f / wind },
    };

    /// <summary>What a creature of this behavior does, for one of ordinary size. <paramref name="tint"/> is the color of its spells.</summary>
    private static Move[] Blows(Way way, Frame f, string tint)
    {
        Move Spell(Move m) => m with { Melee = false, Slash = null, Tint = tint };
        return way switch
        {
            Way.Swarm => [Blow(f, 1, Shape.Cone, 2.4f, 55, 0.60f) with { From = 2.1f }, Blow(f, 2, Shape.Lane, 4.4f, 1.1f, 0.72f) with { From = 4.1f, TooNear = 2.1f, Lunge = 11 }],
            Way.Bruiser => [Blow(f, 1, Shape.Cone, 3.0f, 80, 0.85f) with { From = 2.7f, Open = 0.3f }, Blow(f, 3, Shape.Lane, 5.0f, 1.6f, 1.05f) with { From = 4.5f, Lunge = 5, Open = 0.5f }],
            Way.Skirmisher => [Blow(f, 2, Shape.Lane, 7.0f, 1.3f, 0.80f) with { From = 6.4f, Lunge = 17 }],
            Way.Shooter => [Spell(Blow(f, 2, Shape.Lane, 15, 1.1f, 0.85f)) with { From = 14, Bolt = true }],
            Way.Ambusher => [Blow(f, 1, Shape.Cone, 2.4f, 60, 0.60f) with { From = 2.1f }, Blow(f, 3, Shape.Lane, 6.5f, 1.3f, 0.95f) with { From = 6.0f, TooNear = 2.1f, Lunge = 16 }],
            Way.Caster => [Blow(f, 1, Shape.Cone, 2.6f, 75, 0.70f) with { From = 2.4f }, Spell(Blow(f, 2, Shape.Lane, 15, 1.1f, 0.85f)) with { From = 14, TooNear = 2.6f, Bolt = true }, Spell(Blow(f, 3, Shape.Circle, 2.3f, 0, 1.15f)) with { From = 12, TooNear = 2.6f, Under = true }],
            _ => [Spell(Blow(f, 1, Shape.Cone, 5.0f, 45, 0.95f)) with { From = 4.5f }, Spell(Blow(f, 3, Shape.Circle, 2.6f, 0, 1.15f)) with { From = 12, TooNear = 3.0f, Under = true }],
        };
    }

    private static Move Larger(Move m) => m with
    {
        Length = m.Bolt ? m.Length : m.Length * FarReach, Width = m.Shape == Shape.Lane ? m.Width * FarReach : m.Width, From = m.Bolt || m.Under ? m.From : m.From * FarReach, TooNear = m.TooNear * FarReach,
        Lunge = m.Lunge * FarReach / LongWarning, WindUp = m.WindUp * LongWarning, WindSpeed = m.WindSpeed / LongWarning,
    };

    /// <summary>Their home is up to 8 m from the sea, and they stay within 25 m of it.</summary>
    private const float Tideline = 17;
    private static Kind Lesser(string id, Frame frame, string color, Way way, float scale, string tint = Will) => Build(id, frame, color, way, scale, tint, 8.5f, 24, 0, false);
    private static Kind Common(string id, Frame frame, string color, Way way, float scale, string tint = Will) => Build(id, frame, color, way, scale, tint, 9.5f, 24, 0, false);
    private static Kind Elite(string id, Frame frame, string color, Way way, float scale, string tint = Will) => Build(id, frame, color, way, scale, tint, 14, 26, 1.8f, false);
    private static Kind Champion(string id, Frame frame, string color, Way way, float scale, string tint = Will) => Build(id, frame, color, way, scale, tint, 18, 32, 2.6f, true);

    private static Kind Build(string id, Frame frame, string color, Way way, float scale, string tint, float notice, float giveUp, float warns, bool large)
    {
        var moves = Blows(way, frame, tint); if (large) moves = [.. moves.Select(Larger)];
        var run = way switch { Way.Swarm => 6.2f, Way.Bruiser => 4.8f, Way.Skirmisher => 7.2f, Way.Shooter => 5.0f, Way.Ambusher => 6.6f, Way.Caster => 3.8f, _ => 4.2f };
        var kind = new Kind(id, frame switch { Frame.Figure => "human", Frame.Beast => "dire_boar", _ => "wisp_swarm" }, moves)
        {
            StandIn = color, Scale = scale, Run = run, Turn = way == Way.Bruiser ? 4 : 6, Notice = notice, GiveUp = giveUp, Warns = way == Way.Ambusher ? 0 : warns, Roams = way == Way.Ambusher ? 0 : warns > 0 ? 4 : 6,
            Unhurried = way is Way.Caster or Way.Controller, DrawsBack = way is Way.Skirmisher or Way.Shooter or Way.Ambusher ? 1.5f : 0, LiesLow = way == Way.Ambusher ? 10 : 0,
        };
        return frame switch
        {
            Frame.Figure => kind with { Bulk = 0.45f * scale, Middle = 1.05f * scale, RunPace = 5 * scale, Daze = "hurt", DazeSeconds = 0.35f },
            Frame.Beast => kind with { Bulk = 0.85f * scale, Middle = 0.95f * scale, RunPace = 7 * scale, FourLegs = true, Rests = ["graze", "idle", "idle"], Stand = "idle", RunClip = "charge" },
            _ => kind with { Bulk = 0.5f * scale, Middle = 1.15f * scale, RunPace = run, Walk = 0.9f, Floats = true, Rests = ["drift"], Stand = "drift", RunClip = "drift", Daze = "hurt", DazeSeconds = 0.35f },
        };
    }

    /// <summary>Everyone who lives in the lands beyond the Sunfields around Dawnwick, bosses aside.</summary>
    public static readonly IReadOnlyList<Kind> Wild =
    [
        Lesser("forest_wolf", Frame.Beast, "6f6a62", Way.Swarm, 0.72f), Lesser("dune_jackal", Frame.Beast, "c9a468", Way.Swarm, 0.60f), Lesser("reef_crab", Frame.Beast, "c8583f", Way.Swarm, 0.50f) with { Leash = Tideline },
        Lesser("slime", Frame.Figure, "6fd8a0", Way.Swarm, 0.80f) with { Model = "slime" }, Lesser("ember_sprite", Frame.Drift, "ff7a2e", Way.Swarm, 0.70f, Fire), Lesser("void_mite", Frame.Beast, "4a2f6a", Way.Swarm, 0.45f, Null),
        Flies(Lesser("storm_hawk", Frame.Beast, "5f7fae", Way.Skirmisher, 0.50f), 4),

        Common("cave_bear", Frame.Beast, "5a4030", Way.Bruiser, 1.15f), Common("slagback", Frame.Beast, "7a3a28", Way.Bruiser, 1.20f) with { Run = 4.2f }, Common("stone_sentinel", Frame.Figure, "8c8c84", Way.Bruiser, 1.30f), Common("void_husk", Frame.Figure, "3a2a58", Way.Bruiser, 1.10f, Null),
        Common("ghoul", Frame.Figure, "8a9a78", Way.Ambusher, 0.95f), Common("glass_scorpion", Frame.Beast, "9fd8d0", Way.Ambusher, 0.70f), Common("spark_elemental", Frame.Drift, "f2e04a", Way.Caster, 0.90f, Storm), Common("cultist", Frame.Figure, "5a2a4a", Way.Caster, 1.00f, Null),
        Common("tide_elemental", Frame.Drift, "3f8fd0", Way.Controller, 1.10f, Frost), Common("poltergeist", Frame.Drift, "b8c8e0", Way.Controller, 0.90f, Ghostly), Common("clockwork_sentry", Frame.Figure, "b08a4a", Way.Shooter, 0.90f, Light),

        Elite("shadow_panther", Frame.Beast, "2a2638", Way.Ambusher, 0.85f), Elite("rift_stalker", Frame.Beast, "5a3a9a", Way.Ambusher, 0.95f, Null), Elite("thunderhorn_stag", Frame.Beast, "8a7a4a", Way.Bruiser, 1.20f) with { Run = 6.4f }, Elite("cave_drake", Frame.Beast, "6a7a4a", Way.Bruiser, 1.40f),
        Elite("fire_drake", Frame.Beast, "c0402a", Way.Bruiser, 1.40f), Elite("living_armor_knight", Frame.Figure, "9aa6b8", Way.Bruiser, 1.20f), Elite("wight", Frame.Figure, "5a7a8a", Way.Caster, 1.10f, Null), Elite("banshee", Frame.Drift, "d8e8f0", Way.Caster, 1.20f, Ghostly),
        Elite("storm_elemental", Frame.Drift, "8fa0ff", Way.Caster, 1.40f, Storm), Elite("prism_elemental", Frame.Drift, "ffe8c0", Way.Caster, 1.30f, Light), Elite("fae_trickster", Frame.Figure, "d070c0", Way.Controller, 0.80f, Mindful), Elite("lamia", Frame.Figure, "4aa890", Way.Controller, 1.15f, Mindful),

        Champion("sea_serpent", Frame.Beast, "2f6f8f", Way.Ambusher, 1.70f) with { Leash = Tideline }, Champion("sand_wyrm", Frame.Beast, "b8944a", Way.Ambusher, 1.80f), Champion("magma_titan", Frame.Figure, "d8501e", Way.Bruiser, 1.90f, Fire), Champion("ogre", Frame.Figure, "8a7a50", Way.Bruiser, 1.70f),
        Champion("iron_golem", Frame.Figure, "5f6468", Way.Bruiser, 1.80f), Champion("null_maw", Frame.Beast, "1e1430", Way.Bruiser, 1.70f, Null), Champion("winter_fae_knight", Frame.Figure, "a8d8f0", Way.Skirmisher, 1.20f, Frost), Flies(Champion("roc", Frame.Beast, "a88a5a", Way.Skirmisher, 1.60f), 6),
        Flies(Champion("wyvern", Frame.Beast, "5a8a4a", Way.Skirmisher, 1.50f, Venom), 5), Flies(Breathes(Champion("young_dragon", Frame.Beast, "b02a2a", Way.Skirmisher, 1.70f, Fire)), 5),
    ];

    /// <summary>A Calamity in its lair. How it fights is in TheBosses.cs, so the moves here are never made; it only shows itself first, and waits longer than others for whoever turns back.</summary>
    private static Kind Boss(string id, Frame frame, string color, float scale, float bulk) => Champion(id, frame, color, Way.Bruiser, scale) with { Bulk = bulk, Notice = 21, GiveUp = 200, Roams = 0 };

    /// <summary>The Calamities, each in its lair, and the old dragon in its nest.</summary>
    public static readonly IReadOnlyList<Kind> Bosses =
    [
        Boss("ashen_wyrm", Frame.Beast, "5f5750", 2.40f, 2.4f) with { Rises = 7 }, Boss("bone_regent", Frame.Figure, "bcc9da", 1.70f, 0.9f), Boss("drowned_leviathan", Frame.Beast, "1f5f78", 2.40f, 2.4f) with { Swims = true, Notice = 34 }, Boss("mother_of_thorns", Frame.Figure, "3f6a35", 2.20f, 1.6f),
        Boss("storm_king", Frame.Figure, "5a78c8", 1.90f, 1.2f), Boss("hollow_titan", Frame.Figure, "6a6a78", 2.80f, 2.2f), Boss("riftborn", Frame.Drift, "7a4ac8", 1.80f, 1.1f), Boss("wild_hunt", Frame.Beast, "3f5a4a", 1.50f, 1.3f),
        Boss("warlord_of_ten_banners", Frame.Figure, "a83a2a", 1.60f, 0.9f), Boss("cloudbreaker", Frame.Beast, "a8c4e0", 2.10f, 2.4f), Boss("lamplighter", Frame.Figure, "3a3a4c", 1.60f, 0.9f), Boss("glass_wyrm", Frame.Beast, "a8e4e0", 2.20f, 2.2f),
        // It sleeps in its nest and never begins a fight.
        Boss("old_dragon", Frame.Beast, "7a1a1a", 2.40f, 2.4f) with { Warns = 0, Rises = 7 },
    ];

    /// <summary>Something in a lair that can be broken. It borrows the numbers of a creature until it is given its own.</summary>
    public static Kind Thing(float bulk) => new("skeleton", "wisp_swarm", [new("gather", "burst", Shape.Circle, 1, 0, 1, 0.1f, 0.5f)]) { Bulk = bulk, Middle = bulk, Notice = 0, Roams = 0, Still = true, Floats = true, Rests = ["drift"], Stand = "drift", RunClip = "drift" };

    /// <summary>The color of an aspect, the same as everywhere in the game.</summary>
    public static string ColorOf(string aspect) => aspect switch { "fire" => "ff6a3a", "water" => "35c4c4", "earth" => "cf9a45", "wind" => "aee8b0", "light" => "ffe08a", "dark" => "8a5cd6", "life" => "6cc04a", _ => "a9b8cc" };

    /// <summary>Who guards the core of a Crystal or Heart dungeon: slow and heavy, and its hardest blow is made of the core's aspect. It never leaves its room.</summary>
    public static Kind Warden(string aspect)
    {
        var body = Elite("core_warden", Frame.Figure, "6f7a8c", Way.Bruiser, 1.45f, ColorOf(aspect)); var heavy = body.Moves[1] with { Melee = false, Slash = null, Tint = ColorOf(aspect), Width = 1.9f, WindUp = 1.20f, WindSpeed = 0.21f / 1.20f, Open = 0.7f };
        return body with { Moves = [body.Moves[0], heavy], Aspect = aspect, Run = 4.2f, Notice = 14, GiveUp = 40, Roams = 0, KeepsRoom = true };
    }

    /// <summary>One that flies stays low for a moment after its blow, so a blade can answer.</summary>
    private static Kind Flies(Kind k, float meters, float low = 1) => k with { Rises = meters, Moves = [.. k.Moves.Select(m => m with { Open = Math.Max(m.Open, low) })] };

    /// <summary>A cone of fire before it, besides its dive.</summary>
    private static Kind Breathes(Kind k) => k with { Moves = [.. k.Moves, Blow(Frame.Beast, 1, Shape.Cone, 6.0f, 35, 1.20f) with { From = 5.4f, Melee = false, Breath = true, Tint = Fire, Open = 0.5f }] };
}
