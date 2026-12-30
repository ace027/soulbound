namespace Soulbound.Accounts;

/// <summary>What is kept of a soul, as bytes only the game's rules can read. All of it is null for a soul that has never been anywhere.</summary>
/// <param name="Life">The life being lived.</param>
/// <param name="Stay">Where its body is and how it is, which isn't part of the life itself.</param>
/// <param name="Draw">What was drawn for its next birth, kept before the player sees it, so that it can't be drawn again.</param>
public sealed record KeptSoul(byte[]? Soul = null, byte[]? Life = null, byte[]? Stay = null, byte[]? Draw = null);

/// <summary>A soul that a region has taken into its hands.</summary>
/// <param name="Hold">Changes each time somebody takes it. Only the newest may write it down.</param>
public sealed record HeldSoul(Guid Account, long Hold, KeptSoul Kept);

/// <summary>The souls, as a region needs them.</summary>
public interface ISouls
{
    /// <summary>Whose entry this is, or null if it isn't good (any more).</summary>
    Task<Entered?> Look(ulong entry);
    /// <summary>Take a soul into this region's hands, as it was last kept. From now on nobody who took it before can write it any more. Null if the entry isn't the newest, or the account is gone.</summary>
    Task<HeldSoul?> Take(Entered who);
    /// <summary>Keep a soul as it is now, all of it or nothing. False if somebody else has taken it since, or the account is gone.</summary>
    Task<bool> Keep(HeldSoul held, KeptSoul now);
}
