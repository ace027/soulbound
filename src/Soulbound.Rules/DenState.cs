namespace Soulbound.Rules;

/// <summary>
/// What has happened in a dungeon or a cave of the seed: who is missing from which room, whether its chest was opened today and whether its core still lives. <see cref="DungeonPlan"/> says who and what was there. The caller says how old the world is.
/// The ruin under Dawnwick's fields has a <see cref="WildDungeon"/> instead: its chest holds something once a turning.
/// </summary>
public sealed class DenState(double dayMinutes)
{
    private readonly SortedDictionary<int, (int Lost, long Day)> _rooms = [];
    private long _opened = -1;

    /// <summary>A shattered core keeps the dungeon dark for the rest of the turning. Nobody comes back, and the chest stays empty.</summary>
    public bool Dark { get; private set; }

    private long Day(double age) => (long)Math.Floor(age / (dayMinutes * 60));

    /// <summary>How many are missing from a room.</summary>
    public int Lost(int room) => _rooms.TryGetValue(room, out var r) ? r.Lost : 0;

    /// <summary>Say how many are missing from a room by now. The day it lost the first one counts.</summary>
    public void Loses(int room, int many, double age) { if (many > Lost(room)) _rooms[room] = (many, _rooms.TryGetValue(room, out var r) ? r.Day : Day(age)); }

    /// <summary>Whether the room is whole again: once a day while the core lives. Only ask while nobody is in it or one door away.</summary>
    public bool Returns(int room, double age) => !Dark && _rooms.TryGetValue(room, out var r) && Day(age) > r.Day && _rooms.Remove(room);

    /// <summary>The chest holds something once a day while the core lives, and only once if it doesn't.</summary>
    public bool ChestOpen(double age) => _opened >= 0 && (Dark || Day(age) <= _opened);
    public bool OpenChest(double age) { if (ChestOpen(age)) return false; _opened = Day(age); return true; }

    /// <summary>The chest of a puzzle, which holds something as often as the other. Nobody lives in that room, so what it lost is what somebody took.</summary>
    public bool Taken(int room, double age) => _rooms.TryGetValue(room, out var r) && (Dark || Day(age) <= r.Day);
    public bool Take(int room, double age) { if (Taken(room, age)) return false; _rooms[room] = (1, Day(age)); return true; }

    /// <summary>Break the core: not twice, and never past somebody who still guards it.</summary>
    public bool Shatter(bool guarded) => !Dark && !guarded && (Dark = true);

    public void Keep(Keeper k)
    {
        var n = k.It(_rooms.Count); var all = _rooms.ToList(); if (k.Loading) _rooms.Clear();
        for (var i = 0; i < n; i++) { var (room, (lost, day)) = k.Loading ? default : all[i]; room = k.It(room); lost = k.It(lost); day = k.It(day); if (k.Loading) _rooms[room] = (lost, day); }
        _opened = k.It(_opened); Dark = k.It(Dark);
    }
}
