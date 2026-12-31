namespace Soulbound.Rules;

/// <summary>What has happened in a wild dungeon this turning: which rooms refill, whether its chest was opened and whether its core still lives. What it holds is in <see cref="Loot"/>. No engine types; the caller says how old the world is.</summary>
public sealed class WildDungeon(double dayMinutes)
{
    private readonly Dictionary<int, long> _cleared = [];

    /// <summary>A shattered core keeps the dungeon dark for the rest of the turning.</summary>
    public bool Dark { get; private set; }
    public bool ChestOpen { get; private set; }
    /// <summary>Crystals found before there were bags to put them in. A save from then hands them over.</summary>
    public int Crystals { get; set; }

    public void Keep(Keeper k) { k.All(_cleared, k.It, k.It); Dark = k.It(Dark); ChestOpen = k.It(ChestOpen); Crystals = k.It(Crystals); }

    /// <summary>Where many share a dungeon, somebody else keeps count of its core and of each one's chest, and says so here.</summary>
    public void Show(bool dark, bool open) { Dark = dark; ChestOpen = open; }

    private long Day(double age) => (long)Math.Floor(age / (dayMinutes * 60));

    /// <summary>Remember the day a room was emptied.</summary>
    public void Cleared(int room, double age) => _cleared.TryAdd(room, Day(age));

    /// <summary>Whether an emptied room fills again: once a day while the core lives, and never around someone.</summary>
    public bool Refills(int room, double age, bool occupied)
    {
        if (Dark || occupied || !_cleared.TryGetValue(room, out var day) || Day(age) <= day) return false;
        _cleared.Remove(room);
        return true;
    }

    /// <summary>Open the chest. It holds something only once.</summary>
    public bool OpenChest()
    {
        if (ChestOpen) return false;
        return ChestOpen = true;
    }

    /// <summary>Whether the core can be reached: not twice, and never past a guardian still on its feet.</summary>
    public bool CanShatter(bool guarded) => !Dark && !guarded;

    /// <summary>Break the core.</summary>
    public bool Shatter(bool guarded = false)
    {
        if (!CanShatter(guarded)) return false;
        return Dark = true;
    }
}
