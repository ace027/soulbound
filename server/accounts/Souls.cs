namespace Soulbound.Accounts;

/// <summary>What is kept of a soul, as bytes only the game's rules can read. All of it is null for a soul that has never been anywhere.</summary>
/// <param name="Life">The life being lived.</param>
/// <param name="Stay">Where its body is and how it is, which isn't part of the life itself.</param>
/// <param name="Draw">What was drawn for its next birth, kept before the player sees it, so that it can't be drawn again.</param>
/// <param name="World">The name of the world it lives in, or has just lived in. Null where there is only one.</param>
/// <param name="Adrift">Its life there is over, and the next one hasn't begun.</param>
public sealed record KeptSoul(byte[]? Soul = null, byte[]? Life = null, byte[]? Stay = null, byte[]? Draw = null, string? World = null, bool Adrift = false);

/// <summary>A soul that a region has taken into its hands.</summary>
/// <param name="Hold">Changes each time somebody takes it. Only the newest may write it down.</param>
public sealed record HeldSoul(Guid Account, long Hold, KeptSoul Kept);

/// <summary>Something that is there once in a world, and has been taken.</summary>
/// <param name="Place">Which one, by the name of its place.</param>
/// <param name="Back">When it is there again, in real time.</param>
public sealed record TakenThing(string Place, DateTime Back);

/// <summary>A world that a region has taken into its hands.</summary>
/// <param name="Hold">Changes each time somebody takes it, like that of a soul.</param>
/// <param name="Born">When it began. It has gone on ever since, whether anybody was there or not.</param>
/// <param name="State">What is kept of it, as bytes only the region can read. Null for a new one.</param>
/// <param name="Finds">What isn't there now. This isn't in the bytes, because it has to be written together with the soul that has it.</param>
/// <param name="Number">Worlds that begin and end are counted from the first one on. 0 for one that just goes on.</param>
/// <param name="Seed">What its land grows from. 0 for one that just goes on.</param>
public sealed record HeldWorld(string Name, long Hold, DateTime Born, byte[]? State, IReadOnlyList<TakenThing> Finds, int Number = 0, ulong Seed = 0);

/// <summary>What the region that runs a world says about it, for the others and for the gate.</summary>
/// <param name="At">Where that region listens, as address and port.</param>
/// <param name="Open">Whether souls may be born there now.</param>
/// <param name="Ends">When it ends.</param>
/// <param name="Lands">The lands it has.</param>
public sealed record WorldNote(string At, bool Open, DateTime Ends, IReadOnlyList<string> Lands);

/// <summary>A world that hasn't ended.</summary>
/// <param name="Note">Null for one of which no region has said anything yet.</param>
/// <param name="Living">How many souls live there, whether they are there right now or not.</param>
/// <param name="Awake">A region runs it right now.</param>
public sealed record KnownWorld(int Number, string Name, WorldNote? Note, int Living, bool Awake);

/// <summary>The souls and worlds, as a region needs them.</summary>
public interface ISouls
{
    /// <summary>Whose entry this is, or null if it isn't good (any more).</summary>
    Task<Entered?> Look(ulong entry);
    /// <summary>Take a soul into this region's hands, as it was last kept. From now on nobody who took it before can write it any more. Null if the entry isn't the newest, or the account is gone.</summary>
    Task<HeldSoul?> Take(Entered who);
    /// <summary>Keep a soul as it is now, all of it or nothing. False if somebody else has taken it since, or the account is gone.</summary>
    /// <param name="from">The world this soul has taken something from. If somebody else holds it by now, nothing is kept.</param>
    /// <param name="taken">What it took there. It is gone from the world in the same moment as the soul has it.</param>
    Task<bool> Keep(HeldSoul held, KeptSoul now, HeldWorld? from = null, IReadOnlyList<TakenThing>? taken = null);
    /// <summary>Take a world into this region's hands, as it was last kept. One nobody has heard of begins now.</summary>
    Task<HeldWorld> TakeWorld(string name);
    /// <summary>Keep a world as it is now. False if somebody else has taken it since.</summary>
    Task<bool> KeepWorld(HeldWorld held, byte[] state);

    // ---- worlds that begin and end ----

    /// <summary>Take the world that goes on at this place into this region's hands. If there is none, the next one begins there.</summary>
    /// <param name="place">Several worlds go on beside each other, each at a place of its own, counted from 1.</param>
    /// <param name="seed">For a new one.</param>
    /// <param name="old">How old the very first one at this place is when it begins.</param>
    Task<HeldWorld> TakePlace(int place, ulong seed, TimeSpan old);
    /// <summary>Say how it stands. It counts as awake for <see cref="KnownWorlds.AwakeFor"/> from now on. False if somebody else has taken it since.</summary>
    Task<bool> Note(HeldWorld held, WorldNote note);
    /// <summary>It is over, for good. Its place is free for the next one.</summary>
    Task<bool> EndWorld(HeldWorld held);
    /// <summary>All worlds that go on, by their number.</summary>
    Task<IReadOnlyList<KnownWorld>> Known();
}

public static class KnownWorlds
{
    public static readonly TimeSpan AwakeFor = TimeSpan.FromSeconds(10);
    public static string Name(int number) => $"world {number}";

    /// <summary>Where a soul enters that lives in this world, or in none that still goes on: then any that takes souls, the one with most time left. Null if no region runs any.</summary>
    public static string? Where(IReadOnlyList<KnownWorld> all, string? home)
    {
        if (all.FirstOrDefault(w => w.Name == home) is { } own) return own.Note?.At;
        return all.Where(w => w is { Awake: true, Note: not null }).OrderByDescending(w => w.Note!.Open).ThenByDescending(w => w.Note!.Ends).FirstOrDefault()?.Note!.At;
    }
}
