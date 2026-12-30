namespace Soulbound.Accounts;

/// <summary>What is kept of a soul, as bytes only the game's rules can read. All of it is null for a soul that has never been anywhere.</summary>
/// <param name="Life">The life being lived.</param>
/// <param name="Stay">Where its body is and how it is, which isn't part of the life itself.</param>
/// <param name="Draw">What was drawn for its next birth, kept before the player sees it, so that it can't be drawn again.</param>
public sealed record KeptSoul(byte[]? Soul = null, byte[]? Life = null, byte[]? Stay = null, byte[]? Draw = null);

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
public sealed record HeldWorld(string Name, long Hold, DateTime Born, byte[]? State, IReadOnlyList<TakenThing> Finds);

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
}
