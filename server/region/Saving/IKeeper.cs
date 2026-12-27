namespace Soulbound.Regions.Saving;

/// <summary>Things a player keeps for good. They are shown only once they are saved.</summary>
public enum GainKind : byte { Level = 1, Skill, Evolution, Death }

/// <param name="Number">Counts up by one with every gain in the region.</param>
/// <param name="Value">The new life level, the new stage, or the player's deaths so far. Not used for a skill.</param>
/// <param name="What">The skill or form, or null.</param>
public readonly record struct Gain(long Number, int Update, int Player, GainKind Kind, int Value, string? What);

/// <summary>
/// PLUG-IN for saving, crash recovery and border crossings. It runs on the server's update thread, after the region's update, so it must not wait for the disk:
/// hand the work to another thread and move <see cref="SavedThrough"/> on when it is done. The server holds each gain's message back until then,
/// and the wait counts in the response time.
/// </summary>
/// <remarks>
/// Players who arrive or leave change the region, so a crossing must enter it as an <see cref="Input"/> in the action log, or a replay won't match.
/// Today the region stops everyone at its edge (<see cref="Region.KeepInside"/>); that is the place to start a crossing.
/// </remarks>
public interface IKeeper : IDisposable
{
    /// <summary>After every update, with the gains it made, in order. The region may only be read during the call.</summary>
    void Keep(Region region, IReadOnlyList<Gain> gains);
    /// <summary>Every gain up to and including this number is safe.</summary>
    long SavedThrough { get; }
}

public static class Keepers
{
    public static IKeeper Make(string name) => name switch
    {
        "none" => new NoSaving(),
        _ => throw new ArgumentException($"no saving called {name}: use none"),
    };
}

/// <summary>The stand-in: nothing is saved, and every gain is shown at once.</summary>
public sealed class NoSaving : IKeeper
{
    public long SavedThrough { get; private set; }
    public void Keep(Region region, IReadOnlyList<Gain> gains) { if (gains.Count > 0) SavedThrough = gains[^1].Number; }
    public void Dispose() { }
}
