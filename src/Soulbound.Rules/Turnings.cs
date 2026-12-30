namespace Soulbound.Rules;

/// <summary>How long the worlds that players share last, and how many souls live in one.</summary>
public sealed class TurningsAssumed
{
    /// <summary>Real days.</summary>
    public double DawnDays { get; set; } = 1;
    public double AgeDays { get; set; } = 1;
    public double DuskDays { get; set; } = 1;
    /// <summary>How many souls may live in one world, whether they are there right now or not.</summary>
    public int Souls { get; set; } = 1;
    /// <summary>The first worlds begin as if they had begun this many real days after each other.</summary>
    public double ApartDays { get; set; }
    /// <summary>How long before the end everybody is told, in real seconds, the longest first.</summary>
    public double[] ToldSeconds { get; set; } = [];
    /// <summary>From how much on the lands of a world suit a race well, and below what little, see <see cref="Turnings.SuitOf"/>.</summary>
    public double SuitsWell { get; set; }
    public double SuitsLittle { get; set; }

    public double Days => DawnDays + AgeDays + DuskDays;
}

/// <summary>What a world that players share goes through. No new soul comes in the Dusk.</summary>
public enum Phase : byte { Dawn = 1, Age, Dusk, Over }

public enum Suit : byte { Little = 1, Fairly, Well }

/// <summary>A world as a soul in the Drift sees it.</summary>
/// <param name="Number">Worlds are counted from the first one on.</param>
/// <param name="Days">Real days it still lasts.</param>
/// <param name="Living">How many souls live there, and how many may.</param>
public sealed record WorldOffer(int Number, Phase Phase, double Days, int Living, int Souls, Suit Suit, IReadOnlyList<string> Lands)
{
    public bool HasRoom => Living < Souls;
}

/// <summary>The rules of the worlds that begin, grow old and end. When and how is up to a server, a life played alone knows nothing of it.</summary>
public static class Turnings
{
    /// <param name="days">Real days since the world began.</param>
    public static Phase PhaseOf(ContentSet c, double days) { var t = c.Config.Assumed.Turnings; return days < t.DawnDays ? Phase.Dawn : days < t.DawnDays + t.AgeDays ? Phase.Age : days < t.Days ? Phase.Dusk : Phase.Over; }

    /// <summary>How well the lands of a world suit a race. A land that is rich in something the race is good at counts for it, and one that is poor in it against it.</summary>
    public static Suit SuitOf(ContentSet c, RaceDef race, IReadOnlyCollection<string> lands)
    {
        var t = c.Config.Assumed.Turnings; double all = 0; foreach (var id in lands) if (c.Lands.Lands.FirstOrDefault(l => l.Id == id) is { } land) all += (land.Rich.Any(race.AffinityBonusTags.Contains) ? 1 : 0) - (land.Poor.Any(race.AffinityBonusTags.Contains) ? 1 : 0);
        var each = lands.Count == 0 ? 0 : all / lands.Count; return each >= t.SuitsWell ? Suit.Well : each < t.SuitsLittle ? Suit.Little : Suit.Fairly;
    }

    /// <summary>Where the Drift itself would send a soul: where the lands suit it best, then where most time is left. If no world has room, the one with the fewest souls takes it in all the same. Null if there is none at all.</summary>
    public static WorldOffer? Best(IEnumerable<WorldOffer> worlds)
    {
        var all = worlds.ToList(); return all.Where(w => w.HasRoom).OrderByDescending(w => w.Suit).ThenByDescending(w => w.Days).ThenBy(w => w.Number).FirstOrDefault() ?? all.OrderBy(w => w.Living).ThenBy(w => w.Number).FirstOrDefault();
    }

    /// <summary>Whether a soul may choose this one of the worlds it is shown.</summary>
    public static bool MayChoose(IReadOnlyCollection<WorldOffer> worlds, int number) => worlds.FirstOrDefault(w => w.Number == number) is { } one && (one.HasRoom || one == Best(worlds));
}
