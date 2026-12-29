namespace Soulbound.Rules;

// Numbers tab, "World values", Rifts. Every number is in calendar.json. When and in which land one opens is decided here; the map turns its spot into a place, away from towns and never in a haven area.

public sealed class RiftRules
{
    public double EveryDays { get; set; } = 1;
    /// <summary>Lands and anomalies that make them more common. The most common of them counts.</summary>
    public Dictionary<string, double> WithLand { get; set; } = [];
    public Dictionary<string, double> WithAnomaly { get; set; } = [];
    /// <summary>The shortest and longest gap, as shares of that time.</summary>
    public double[] GapShare { get; set; } = [1, 1];
    public double AnnouncedDays { get; set; }
    public double OpenDays { get; set; }
    /// <summary>The guardian only comes then, so that others have time to arrive.</summary>
    public double GuardianAfterDays { get; set; }
    /// <summary>The land with a rift that never closes.</summary>
    public string OldRift { get; set; } = "";
    public RiftbornRules Riftborn { get; set; } = new();
    /// <summary>The great event that opens elemental rifts in the lands it comes to.</summary>
    public string ElementalWith { get; set; } = "";
}

/// <summary>What the first defeat of the Riftborn does: no new rifts for a while, and then so many times longer gaps.</summary>
public sealed class RiftbornRules { public double QuietDays { get; set; } public double Rarer { get; set; } = 1; }

public enum RiftStage { Announced, Open, Guarded, Over }
public enum RiftEnd { Faded, Closed, Riftborn }
public enum RiftClose { Closed, NotOpen, NoGuardianYet }

/// <summary>One rift, in seconds of the world's age. Spot is a share from 0 to 1 for the map. Over is when it ended or will end if nobody closes it.</summary>
public sealed record Rift(int Number, string Land, double Spot, double Announced, double Opens, double Guardian, double Over, RiftEnd End, IReadOnlyList<string> By)
{
    public RiftStage Stage(double worldSeconds) => worldSeconds < Opens ? RiftStage.Announced : worldSeconds >= Over ? RiftStage.Over : worldSeconds < Guardian ? RiftStage.Open : RiftStage.Guarded;
}

/// <summary>What players did about the rifts of a world. The rest follows from the seed. What it means for the Fraying is decided when the story is built.</summary>
public sealed class RiftLog
{
    public sealed record Closing(int Number, double At, string[] By);
    public sealed record Defeat(double At, string[] By);
    public List<Closing> Closings { get; set; } = [];
    /// <summary>Each defeat of the Riftborn, oldest first. Only the first changes the rifts.</summary>
    public List<Defeat> Defeats { get; set; } = [];
}

public sealed class RiftSchedule(CalendarSet rules, WorldCalendar calendar, RiftLog log)
{
    private readonly RiftRules _rules = rules.Rifts;
    private WorldFacts World => calendar.World;

    /// <summary>In-game days from one to the next, on average, before the Riftborn is beaten.</summary>
    public double EveryDays => _rules.WithLand.Where(l => World.Lands.Contains(l.Key)).Concat(_rules.WithAnomaly.Where(a => a.Key == World.Anomaly)).Select(x => x.Value).Append(_rules.EveryDays).Min();

    /// <summary>The land with the old rift, which never closes, not even with the Riftborn. Null in a world without it.</summary>
    public string? OldRift => World.Lands.Contains(_rules.OldRift) ? _rules.OldRift : null;

    /// <summary>Every rift there was or will be as things stand, in order, without end.</summary>
    private IEnumerable<Rift> All()
    {
        var beaten = log.Defeats.Count > 0 ? calendar.Days(log.Defeats[0].At) : double.PositiveInfinity; var after = false; var opens = calendar.Days(0); var recent = new List<(string Land, double Until)>();
        for (var n = 0; ; n++)
        {
            var gap = EveryDays * (_rules.GapShare[0] + (_rules.GapShare[1] - _rules.GapShare[0]) * SeedDraw.Share(World.Seed, "rift", n));
            opens += after ? gap * _rules.Riftborn.Rarer : gap;
            if (!after && opens >= beaten) { after = true; opens = beaten + _rules.Riftborn.QuietDays + gap * _rules.Riftborn.Rarer; }
            recent.RemoveAll(r => r.Until <= opens); var free = World.Lands.Where(l => !recent.Exists(r => r.Land == l)).ToList();   // two never share a land. Whether somebody closed one early changes nothing, or a warning could turn out wrong.
            var land = free[(int)(SeedDraw.Share(World.Seed, "rift/where", n) * free.Count)]; var until = opens + _rules.OpenDays; recent.Add((land, until));
            var over = calendar.Age(until); var end = RiftEnd.Faded; IReadOnlyList<string> by = [];
            if (log.Closings.Find(c => c.Number == n) is { } closed) (over, end, by) = (closed.At, RiftEnd.Closed, closed.By);
            else if (opens < beaten && until > beaten) (over, end, by) = (log.Defeats[0].At, RiftEnd.Riftborn, log.Defeats[0].By);
            yield return new Rift(n, land, SeedDraw.Share(World.Seed, "rift/spot", n), calendar.Age(opens - _rules.AnnouncedDays), calendar.Age(opens), calendar.Age(opens + _rules.GuardianAfterDays), over, end, by);
        }
    }

    /// <summary>The rifts that are announced or open. The old rift is not among them.</summary>
    public List<Rift> At(double worldSeconds) => [.. All().TakeWhile(r => r.Announced <= worldSeconds).Where(r => r.Stage(worldSeconds) != RiftStage.Over)];

    /// <summary>Every rift that has opened so far, with who closed it. This is the world's record.</summary>
    public List<Rift> Opened(double worldSeconds) => [.. All().TakeWhile(r => r.Opens <= worldSeconds)];

    /// <summary>Its guardian is beaten.</summary>
    public RiftClose Close(int number, double worldSeconds, params string[] by)
    {
        var rift = At(worldSeconds).Find(r => r.Number == number); if (rift is null || rift.Stage(worldSeconds) == RiftStage.Announced) return RiftClose.NotOpen;
        if (rift.Stage(worldSeconds) == RiftStage.Open) return RiftClose.NoGuardianYet;
        log.Closings.Add(new(number, worldSeconds, by)); return RiftClose.Closed;
    }

    /// <summary>The Riftborn is beaten. The first time closes every open rift and makes new ones rarer until the world ends; a later one is only written down. False if it didn't change anything.</summary>
    public bool DefeatRiftborn(double worldSeconds, params string[] by)
    {
        if (OldRift is null) throw new InvalidOperationException("the Riftborn only lives in a world with the Riftlands");
        log.Defeats.Add(new(worldSeconds, by)); return log.Defeats.Count == 1;
    }

    /// <summary>The elemental rifts of a tide: one in each land it comes to, for as long as it lasts. They don't count for the Fraying and aren't in the record.</summary>
    public List<(string Land, double Spot, WorldEvent Tide)> Elemental(double worldSeconds) =>
        [.. calendar.Now(worldSeconds).Where(e => e.Kind == _rules.ElementalWith).SelectMany(e => e.Places.Select((land, i) => (land, SeedDraw.Share(World.Seed, "elemental/spot", (long)e.Number * e.Places.Count + i), e)))];
}
