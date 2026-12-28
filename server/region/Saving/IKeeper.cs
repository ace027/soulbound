using Soulbound.Regions.Ground;

namespace Soulbound.Regions.Saving;

/// <summary>Things a player keeps for good. They are shown only once they are saved, like changes to the world.</summary>
public enum GainKind : byte { Level = 1, Skill, Evolution, Death }

/// <param name="Update">The update it came in, from 0.</param>
/// <param name="Value">The new life level, the new stage, or the player's deaths so far. Not used for a skill.</param>
/// <param name="What">The skill or form, or null.</param>
public readonly record struct Gain(int Update, int Player, GainKind Kind, int Value, string? What);

/// <summary>
/// PLUG-IN for saving, crash recovery and border crossings. It runs on the server's update thread, after the region's update, so it must not wait for the disk:
/// hand the work to another thread and move <see cref="SavedThrough"/> on when it is done. The server holds the message of each gain and world change back until then,
/// and the wait counts in the response time.
/// </summary>
/// <remarks>
/// Leaving is decided inside the region (<see cref="Region.Departures"/>) and an arrival is given to <see cref="Region.Update"/>, which logs it, so a replay matches.
/// A crossing is one database change: the row's owner becomes the other region in the same step that saves the player. So a player always belongs to exactly one region, even if a server stops halfway.
/// </remarks>
public interface IKeeper : IDisposable
{
    /// <summary>Before the first update. The players an earlier server of this region saved, or null if there was none.</summary>
    IReadOnlyList<Arrival>? Recover() => null;
    /// <summary>The same players as rows, for a test to look at.</summary>
    IReadOnlyList<SavedPlayer> Recovered => [];
    /// <summary>After <see cref="Recover"/>: the places that had changed.</summary>
    IReadOnlyList<SavedPlace> RecoveredPlaces => [];
    /// <summary>After <see cref="Recover"/> gave null: saves the players of the new region, and waits until it is done.</summary>
    void Begin(Region region) { }
    /// <summary>Players who came over a border since the last call. The region must take them in its next update.</summary>
    IReadOnlyList<Arrival> Arrivals() => [];
    /// <summary>When a player's record was made, as a <see cref="System.Diagnostics.Stopwatch"/> time. For someone in <see cref="Arrivals"/>, that is when they left.</summary>
    long LeftAt(int player) => 0;
    /// <summary>After every update, with the gains it made, in order. It also saves what changed in the world (<see cref="IGround.Changed"/>). The region may only be read during the call.</summary>
    void Keep(Region region, IReadOnlyList<Gain> gains);
    /// <summary>
    /// Every gain and world change of the first so many updates is safe. It only has to reach updates that had any (<see cref="HasNews"/>), and never goes back.
    /// </summary>
    long SavedThrough { get; }
    /// <summary>Whether the region's last update made something that must be saved before it is shown.</summary>
    static bool HasNews(Region region) => region.Gains.Count > 0 || region.Ground.Changed.Count > 0;
    /// <summary>How long the oldest records that aren't saved yet have been waiting. The server stops the world when this gets too long, because a crash would undo too much.</summary>
    TimeSpan Behind => TimeSpan.Zero;
    /// <summary>Waits until more is saved, but no longer than this.</summary>
    void WaitForMore(TimeSpan most) => Thread.Sleep(most);
    /// <summary>After the last update: saves everyone, and waits until it is done.</summary>
    void Finish(Region region) { }
    /// <summary>How much memory the notes for <see cref="Report"/> take, which the game's server would not have.</summary>
    long NotesBytes => 0;
    /// <summary>Counts for the timing report, or null if there is nothing to say.</summary>
    object? Report() => null;
}

public static class Keepers
{
    /// <param name="database">How to reach the database: an Npgsql connection string.</param>
    /// <param name="region">This region's number, the same after every restart.</param>
    /// <param name="saves">About how many saves the run will make at most, to set room aside for its notes.</param>
    public static IKeeper Make(string name, string? database = null, int region = 0, int saves = 0) => name switch
    {
        "none" => new NoSaving(),
        "postgres" => new PostgresKeeper(database ?? throw new ArgumentException("saving with postgres needs a database"), region, saves),
        _ => throw new ArgumentException($"no saving called {name}: use none or postgres"),
    };
}

/// <summary>The stand-in: nothing is saved, and everything is shown at once.</summary>
public sealed class NoSaving : IKeeper
{
    public long SavedThrough { get; private set; }
    public void Keep(Region region, IReadOnlyList<Gain> gains) => SavedThrough = region.Updates;
    public void Dispose() { }
}
