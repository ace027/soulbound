using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>How a kind of creature looks, moves and attacks. What it can take and how hard it hits are rules, and live in the data.</summary>
public sealed partial record Kind(string Id, string Model, Move[] Moves)
{
    public float Scale { get; init; } = 1;
    public float Bulk { get; init; } = 0.45f;
    /// <summary>Where on its body blows land and numbers appear.</summary>
    public float Middle { get; init; } = 1.0f;
    public float Walk { get; init; } = 1.3f;
    public float Run { get; init; } = 5.5f;
    public float Turn { get; init; } = 6;
    public float Notice { get; init; } = 7.5f;
    public float GiveUp { get; init; } = 24;
    /// <summary>Seconds it shows itself before it comes, for creatures a new soul can't beat.</summary>
    public float Warns { get; init; }
    /// <summary>Seconds until another takes its place out in the open.</summary>
    public float Returns { get; init; } = 40;
    public float Roams { get; init; } = 6;
    /// <summary>How far from its home it goes after a player.</summary>
    public float Leash { get => _leash ?? GiveUp * 1.6f; init => _leash = value; }
    private readonly float? _leash;
    /// <summary>It minds nobody who is farther from its home than it goes.</summary>
    public bool Bound => _leash is not null;
    /// <summary>The same kind where it lives by the sea. A few steps are left for where it stands in its group.</summary>
    public Kind ByTheSea(Soulbound.Rules.ShoreRules r) => this with { Leash = (float)(r.Farthest - r.Home) - 3 };
    public string[] Rests { get; init; } = ["idle"];
    public string Stand { get; init; } = "ready";
    public string RunClip { get; init; } = "run";
    public float RunPace { get; init; } = 5.0f;
    public string Daze { get; init; } = "stagger";
    public float DazeSeconds { get; init; } = 1.2f;
    public bool FourLegs { get; init; }
    public bool Floats { get; init; }
    /// <summary>Looks like a treasure chest until someone touches it.</summary>
    public bool Hides { get; init; }
    /// <summary>Lives among the town's walls, so it walks like the player does. It never follows anyone out of the town.</summary>
    public bool Townsfolk { get; init; }
    /// <summary>One of the named people. They walk like townsfolk, but go wherever the player goes, around whatever stands in the way.</summary>
    public bool Anywhere { get; init; }
    /// <summary>Guards the room it stands in. It never leaves, and goes back to its place and heals once the player is out of it.</summary>
    public bool KeepsRoom { get; init; }
    /// <summary>The aspect of the core it guards, which its heavy blow is made of. Null for everybody but a Core Warden.</summary>
    public string? Aspect { get; init; }
    /// <summary>It casts, so it is in no hurry to come close.</summary>
    public bool Unhurried { get; init; }
    /// <summary>Seconds it runs off after each blow before it comes again.</summary>
    public float DrawsBack { get; init; }
    /// <summary>It lies low while it waits: from farther away than this it is hard to see. 0 for all others.</summary>
    public float LiesLow { get; init; }
    /// <summary>How many meters it rises while it draws back. It comes down for each blow, so a blade reaches it whenever it is near.</summary>
    public float Rises { get; init; }
    /// <summary>It is at home in water as deep as it likes. Everybody else walks around it.</summary>
    public bool Swims { get; init; }
    /// <summary>It is a thing that can be broken, and does nothing.</summary>
    public bool Still { get; init; }

    /// <summary>One flat color for a plain figure, until the kind has a model of its own.</summary>
    public string? StandIn { get; init; }

    // The plain figure borrows the first Human's body and three swings. A swing is held at the top while the mark fills.
    private static Move Swing(int n, Shape shape, float length, float width, float wind) => n switch
    {
        1 => new("swing1", null, shape, length, width, wind, 0.09f, 0.36f) { WindSpeed = 0.10f / wind, Slash = 0 },
        2 => new("swing2", null, shape, length, width, wind, 0.09f, 0.36f) { WindSpeed = 0.09f / wind, Slash = 1 },
        _ => new("swing3", null, shape, length, width, wind, 0.13f, 0.50f) { WindSpeed = 0.21f / wind, Slash = 2 },
    };

    private static Kind Figure(string id, string color, params Move[] moves) => new(id, "human", moves) { StandIn = color, Daze = "hurt", DazeSeconds = 0.35f };

    private const string Arcane = "9a7bff", Radiant = "ffd45a", Stone = "e0a050";

    public static readonly Kind Boar = new("dire_boar", "dire_boar", [new("windup", "gore", Shape.Lane, 3.6f, 1.7f, 0.70f, 0.11f, 0.6f) { Lunge = 5.5f }])
    {
        Bulk = 0.85f, Middle = 0.95f, Run = 7, Turn = 5.5f, Rests = ["graze", "graze", "idle"], Stand = "idle", RunClip = "charge", RunPace = 7, Returns = 7, Roams = 7, FourLegs = true,
    };

    public static readonly Kind Raider = Figure("goblin_raider", "7fa04a", Swing(3, Shape.Lane, 2.7f, 1.2f, 0.60f) with { From = 2.4f, Lunge = 6 }, Swing(1, Shape.Cone, 1.9f, 55, 0.50f) with { From = 1.7f })
        with { Scale = 0.66f, Bulk = 0.35f, Middle = 0.7f, Run = 6.2f, RunPace = 3.6f, Notice = 8.5f };

    public static readonly Kind Bandit = Figure("bandit", "a8574a", Swing(1, Shape.Cone, 2.4f, 60, 0.60f) with { From = 2.1f }, Swing(2, Shape.Lane, 4.4f, 1.0f, 0.72f) with { From = 4.2f, TooNear = 2.1f, Lunge = 12 })
        with { Run = 5.6f, Notice = 9 };

    public static readonly Kind Knight = Figure("knight", "8d9cc4", Swing(1, Shape.Cone, 3.0f, 80, 0.85f) with { From = 2.7f, Open = 0.3f }, Swing(3, Shape.Lane, 5.0f, 1.5f, 1.05f) with { From = 4.4f, Lunge = 5, Open = 0.5f }, Swing(2, Shape.Lane, 2.2f, 1.3f, 0.50f) with { From = 1.9f, Lunge = 4 })
        with { Scale = 1.14f, Bulk = 0.55f, Middle = 1.2f, Run = 4.6f, Turn = 4, Notice = 15, GiveUp = 22, Warns = 1.8f, Returns = 300, Roams = 3 };

    public static readonly Kind Battlemage = Figure("battlemage", "4f9aa8",
        Swing(1, Shape.Cone, 2.6f, 75, 0.70f) with { From = 2.4f },
        Swing(2, Shape.Lane, 15, 1.1f, 0.85f) with { From = 14, TooNear = 2.6f, Bolt = true, Melee = false, Slash = null, Tint = Arcane },
        Swing(3, Shape.Circle, 2.3f, 0, 1.15f) with { From = 12, TooNear = 2.6f, Under = true, Melee = false, Slash = null, Tint = Arcane })
        with { Run = 3.8f, Notice = 14, Warns = 3, GiveUp = 19, Returns = 300, Roams = 0, Townsfolk = true, Unhurried = true };

    public static readonly Kind Slayer = Figure("slayer", "3f5f55", Swing(3, Shape.Lane, 7.0f, 1.3f, 0.95f) with { From = 6.4f, TooNear = 2.6f, Lunge = 17, Open = 0.5f }, Swing(1, Shape.Cone, 3.2f, 70, 0.70f) with { From = 2.8f }, Swing(2, Shape.Circle, 3.0f, 0, 0.90f) with { From = 2.6f, Open = 0.4f })
        with { Scale = 1.06f, Bulk = 0.5f, Middle = 1.1f, Run = 5.6f, Notice = 20, GiveUp = 28, Warns = 2.6f, Returns = 300, Roams = 4 };

    public static readonly Kind Mimic = new("mimic", "mimic", [new("windup", "bite", Shape.Lane, 3.4f, 1.5f, 0.65f, 0.14f, 0.7f) { From = 3.0f, Lunge = 9 }, new("windup_lash", "lash", Shape.Lane, 5.6f, 0.9f, 0.80f, 0.16f, 0.75f) { From = 5.4f, TooNear = 2.6f, Open = 0.3f }])
    { Bulk = 0.62f, Middle = 0.7f, Run = 5, Turn = 7, Notice = 0, GiveUp = 14, Roams = 0, Hides = true, Rests = ["shut"], RunClip = "hop", RunPace = 5 };

    public static readonly Kind Wisps = new("wisp_swarm", "wisp_swarm", [new("gather", "burst", Shape.Circle, 2.5f, 0, 1.5f, 0.12f, 0.6f) { From = 1.9f, Melee = false, Star = true, Open = 1.0f, Tint = Radiant }])
    { Bulk = 0.5f, Middle = 1.15f, Walk = 0.8f, Run = 3.4f, Notice = 8, Floats = true, Daze = "hurt", DazeSeconds = 0.35f, Rests = ["drift"], Stand = "drift", RunClip = "drift", RunPace = 3.4f, Roams = 3 };

    // Slow and heavy. Up close it sweeps and slams; from afar a rune wakes under the player's feet, so there is no safe distance.
    public static readonly Kind Guardian = Figure("rune_guardian", "8a8478",
        Swing(1, Shape.Cone, 3.2f, 90, 0.85f) with { From = 2.9f, Open = 0.3f },
        Swing(3, Shape.Lane, 4.6f, 1.9f, 1.05f) with { From = 4.0f, Lunge = 4, Open = 0.6f },
        Swing(2, Shape.Circle, 2.4f, 0, 1.20f) with { From = 22, TooNear = 3.0f, Under = true, Melee = false, Slash = null, Tint = Stone })
        with { Scale = 1.3f, Bulk = 0.65f, Middle = 1.35f, Run = 3.8f, Turn = 3.6f, Notice = 15, GiveUp = 40, Warns = 1.8f, Roams = 0, KeepsRoom = true };

    // These only come with a raid.
    public static readonly Kind Bones = Figure("skeleton", "c3cdd2", Swing(1, Shape.Cone, 2.2f, 55, 0.62f) with { From = 1.9f }, Swing(3, Shape.Lane, 2.9f, 1.1f, 0.70f) with { From = 2.6f, Lunge = 4 })
        with { Scale = 0.96f, Bulk = 0.4f, Middle = 1, Run = 4.6f, Notice = 8 };

    public static readonly Kind Captain = Figure("hobgoblin_captain", "a0583a", Swing(1, Shape.Cone, 2.7f, 75, 0.75f) with { From = 2.4f, Open = 0.3f }, Swing(3, Shape.Lane, 4.4f, 1.4f, 0.95f) with { From = 4.0f, Lunge = 5, Open = 0.4f })
        with { Scale = 1.08f, Bulk = 0.5f, Middle = 1.1f, Run = 5, Notice = 9 };

    public static readonly Kind Deathknight = Figure("death_knight", "4a4468", Swing(1, Shape.Cone, 3.1f, 80, 0.90f) with { From = 2.8f, Open = 0.4f }, Swing(3, Shape.Lane, 5.0f, 1.6f, 1.10f) with { From = 4.4f, Lunge = 5, Open = 0.6f })
        with { Scale = 1.24f, Bulk = 0.6f, Middle = 1.3f, Run = 4.2f, Turn = 4, Notice = 9 };

    // Named people who are attacked, or who come for the player: see Attacking.cs. They look like themselves.
    private static Kind Townsperson(string id, params Move[] moves) => Figure(id, "c8b8a4", moves) with { Run = 5, Notice = 0, GiveUp = 60, Roams = 0, Townsfolk = true, Anywhere = true };
    private static readonly Kind[] People =
    [
        Townsperson("townsperson", Swing(1, Shape.Cone, 1.9f, 55, 0.65f) with { From = 1.7f }, Swing(3, Shape.Lane, 2.5f, 1.1f, 0.80f) with { From = 2.2f, Lunge = 4 }),
        Townsperson("townsperson_able", Swing(1, Shape.Cone, 2.4f, 65, 0.65f) with { From = 2.1f }, Swing(2, Shape.Lane, 4.0f, 1.1f, 0.80f) with { From = 3.7f, TooNear = 2.0f, Lunge = 10 }) with { Run = 5.6f },
        Townsperson("townsperson_master", Swing(1, Shape.Cone, 2.8f, 75, 0.70f) with { From = 2.5f, Open = 0.3f }, Swing(3, Shape.Lane, 5.0f, 1.4f, 0.95f) with { From = 4.5f, TooNear = 2.4f, Lunge = 9, Open = 0.4f }) with { Run = 5.6f },
    ];

    // These only come for a bounty.
    public static readonly Kind Hunter = Figure("bounty_soldier", "7c7f94", Swing(1, Shape.Cone, 2.4f, 65, 0.65f) with { From = 2.1f }, Swing(2, Shape.Lane, 4.2f, 1.1f, 0.78f) with { From = 3.9f, TooNear = 2.1f, Lunge = 11 })
        with { Run = 5.6f, Notice = 18, GiveUp = 45, Roams = 0 };

    public static readonly Kind Leader = Figure("bounty_leader", "5a5f86", Swing(1, Shape.Cone, 2.9f, 80, 0.80f) with { From = 2.6f, Open = 0.3f }, Swing(3, Shape.Lane, 4.8f, 1.5f, 1.00f) with { From = 4.3f, Lunge = 5, Open = 0.5f })
        with { Scale = 1.1f, Bulk = 0.5f, Middle = 1.15f, Run = 5.2f, Turn = 5, Notice = 18, GiveUp = 45, Roams = 0 };

    /// <summary>Everyone who always lives in the Sunfields around Dawnwick.</summary>
    public static readonly IReadOnlyList<Kind> All = [Boar, Raider, Bandit, Knight, Battlemage, Slayer, Mimic, Wisps, Guardian];
    /// <summary>Filled on first use, because the kinds come from two files and either could be read first.</summary>
    private static class Book { public static readonly Dictionary<string, Kind> ById = All.Concat([Bones, Captain, Deathknight, Hunter, Leader]).Concat(People).Concat(Wild).Concat(Bosses).ToDictionary(k => k.Id); public static readonly Kind[] Rovers = [Battlemage with { Townsfolk = false, Roams = 4 }, Guardian with { KeepsRoom = false }]; }
    public static Kind Of(string id) => Book.ById[id];
    /// <summary>The same creature out in the open lands. A battlemage guards Dawnwick and never leaves it, and a rune guardian keeps its room; elsewhere there is no town or room to keep.</summary>
    public static Kind InTheWild(string id) => Book.Rovers.FirstOrDefault(k => k.Id == id) ?? Of(id);
    /// <summary>How a tamed one looks and moves.</summary>
    public static Kind Tamed(string id) => Knows(id) ? Of(id) : Boar;
    /// <summary>The same for a golem: a figure in the color of what it is made of, and one to ride on has the shape of a boar.</summary>
    /// <param name="of">What kind of material it is made of.</param>
    public static Kind Golem(ContentSet c, string of, bool mount)
    {
        var color = of switch { "wood" => "9a7448", "stone" => "8b8d92", _ => "6f7c8c" }; if (mount) return Boar with { StandIn = color };
        return Of("iron_golem") with { StandIn = color, Scale = 1.3f, Bulk = 0.58f, Middle = 1.3f, RunPace = 6.5f, Run = Boar.Run * (float)c.Golems.Bodies[of].Speed };
    }
    public static Kind Beside(ContentSet c, Follower one) => one is Golem golem ? Golem(c, c.Materials[golem.Material].Kind, golem.Mount) : Tamed(((TamedBeast)one).Kind);
    public static bool Knows(string id) => Book.ById.ContainsKey(id);
}
