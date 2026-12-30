namespace Soulbound.Rules;

// Numbers tab, "Lost family", and the Factions tab, "Hurting people". Who is close to whom is in people.json.

/// <summary>A named person who has died in this world.</summary>
public sealed class Death
{
    public required double Minute { get; init; }
    /// <summary>By the hand of this life.</summary>
    public required bool Mine { get; init; }
    /// <summary>Everybody who saw it. If nobody did, the killer is never known.</summary>
    public HashSet<string> Saw { get; } = [];
    public LastWords Words { get; internal set; }
    /// <summary>The minute somebody new takes the post, and which of the written people it is. It is settled right away, so it stays the same.</summary>
    public required double Followed { get; init; }
    public required int Follower { get; init; }
    /// <summary>What had passed between them and this life.</summary>
    public Acquaintance? Knew { get; internal set; }
    internal PersonDef? Next { get; set; }
}

/// <summary>Whether somebody's last words were heard, and brought to whom they were meant for.</summary>
public enum LastWords { Lost, Heard, Told }

public static class Losses
{
    /// <summary>Who remembers those who had nobody.</summary>
    public const string Gravekeeper = "edmund_loam";
    /// <summary>In the towns of the seed that is the priest, and after a priest the healer.</summary>
    private static string KeeperOf(LifeState l, string post) { var home = l.Content.People.ById[post].Home; return !l.Content.People.Towns.Towns.Exists(t => t.Id == home) ? Gravekeeper : post == Townsfolk.Id(home, "priest") ? Townsfolk.Id(home, "healer") : Townsfolk.Id(home, "priest"); }

    /// <summary>What the dead are kept under: the first to hold a post by its own id, and whoever came after them with a number.</summary>
    internal static string Key(string post, int holder) => holder == 0 ? post : $"{post}~{holder}";
    /// <summary>The post somebody held who is dead now.</summary>
    public static string Post(string dead) => dead.IndexOf('~') is >= 0 and var at ? dead[..at] : dead;
    /// <summary>How many have held a post and died, and the last of them.</summary>
    internal static (int Many, Death? Last) Gone(LifeState l, string post)
    {
        Death? last = null; var n = 0; if (l.Dead.Count > 0) while (l.Dead.TryGetValue(Key(post, n), out var d)) { last = d; n++; } return (n, last);
    }

    /// <summary>The last who died in this post, and what they are kept under.</summary>
    public static (string Key, Death Death)? LastOf(LifeState l, string post) => Gone(l, post) is { Last: { } d, Many: var n } ? (Key(post, n - 1), d) : null;

    /// <summary>Whether somebody holds this post now: whoever always did, or a newcomer.</summary>
    public static bool Lives(LifeState l, string person) => Gone(l, person).Last is not { } d || l.WorldMinutes >= d.Followed;
    /// <summary>Whether the one the town began with is still alive.</summary>
    public static bool First(LifeState l, string person) => !l.Dead.ContainsKey(person);

    /// <summary>The last of a post's dead, while nobody has heard their last words. Null if they were heard, or nobody died.</summary>
    public static string? Unheard(LifeState l, string post) => Gone(l, post) is { Many: > 0 and var n, Last.Words: LastWords.Lost } ? Key(post, n - 1) : null;

    /// <summary>They lost somebody close to them a short while ago, and have no work to give.</summary>
    public static bool Mourns(LifeState l, PersonDef p) => p.Close.Any(id => l.Dead.TryGetValue(id, out var d) && l.WorldMinutes - d.Minute < MourningMinutes(l));
    public static double MourningMinutes(LifeState l) => l.Content.People.Rules.MourningDays * l.Content.Config.Spec.Time.InGameDayRealMinutes;

    /// <summary>How many people close to them they know this life has killed.</summary>
    public static int Blamed(LifeState l, PersonDef p) => l.Dead.Count(d => p.Close.Contains(d.Key) && KnownTo(l, d.Key, d.Value, p));

    /// <summary>Whether word of who did it has reached this person. Whoever saw it knows at once; to others it travels like any news.</summary>
    internal static bool KnownTo(LifeState l, string dead, Death d, PersonDef p) => d.Mine && d.Saw.Count > 0 && (d.Saw.Contains(p.Id) || l.WorldMinutes - d.Minute >= People.NewsDays(l.Content, l.Content.People.ById[Post(dead)], p) * l.Content.Config.Spec.Time.InGameDayRealMinutes);

    /// <summary>Whoever the last words are for: those close to the dead, or the gravekeeper if nobody is left.</summary>
    public static bool Hears(LifeState l, PersonDef p, string dead)
    {
        var close = dead == Post(dead) ? l.Content.People.ById[dead].Close.Where(id => First(l, id)).ToList() : []; return Lives(l, p.Id) && (close.Count > 0 ? close.Contains(p.Id) : p.Id == KeeperOf(l, Post(dead)));
    }

    /// <summary>Whether everybody a quest still needs is alive. A newcomer has small jobs like anybody else, but what the dead had on their mind died with them.</summary>
    public static bool CanBeDone(LifeState l, QuestDef q, int from = 0)
    {
        bool There(string? id) => id is null || (q.Small ? Lives(l, id) : First(l, id)); if (!There(q.Giver)) return false;
        return q.Steps.Skip(from).All(s => s.Ways.Exists(w => There(w.With) && w.Who.All(There))) && (q.Endings.Count == 0 || q.Endings.Exists(e => There(e.With)));
    }
}

/// <summary>Losing people, in a played life.</summary>
public sealed partial class LiveCombat
{
    /// <summary>How long it is until the next morning, in minutes. The caller knows the hour.</summary>
    public Func<double>? UntilMorning { get; set; }
    /// <summary>The seed of the world, which says who comes after somebody.</summary>
    public Func<ulong>? WorldSeed { get; set; }

    /// <summary>A person dies. The caller knows who saw it. Their quests end without another cost, and promises to those who mourn wait.</summary>
    /// <param name="as">When it was and who comes next, where the world has settled that for everybody.</param>
    public void Dies(PersonDef p, bool mine, IEnumerable<string> saw, Death? @as = null)
    {
        if (!Losses.Lives(Life, p.Id)) return;
        var (many, _) = Losses.Gone(Life, p.Id); var day = Spec.Time.InGameDayRealMinutes; var wait = AttackValues.NextMorning.Contains(p.Role) ? UntilMorning?.Invoke() ?? day : AttackValues.NewcomerDays * day;
        var d = new Death { Minute = @as?.Minute ?? Life.WorldMinutes, Mine = mine, Followed = @as?.Followed ?? Life.WorldMinutes + wait, Follower = @as?.Follower ?? People.Follower(Life, p, WorldSeed?.Invoke() ?? 0, many) }; foreach (var id in saw) if (id != p.Id) d.Saw.Add(id);
        if (Life.People.Remove(p.Id, out var knew)) d.Knew = knew; Life.Dead[Losses.Key(p.Id, many)] = d;   // whoever comes next has never met the player
        foreach (var w in Life.Wrongs.Where(w => w.Person == p.Id).ToList()) { Life.Wrongs.Remove(w); if (Life.Quests.Held.Find(q => q.For == p.Id && q.Id == w.Job) is { } job) NoLongerPossible(job); }
        foreach (var q in Life.Quests.Held.ToList())
        {
            var def = Quests.Def(Life, q); if (!Losses.CanBeDone(Life, def, q.Step)) { if (MadeUpBy(q) is { } w) w.Job = null; NoLongerPossible(q); }
            else if (p.Close.Contains(def.Giver)) q.Since += Losses.MourningMinutes(Life);
        }
        Life.Quests.Board.RemoveAll(id => !Losses.CanBeDone(Life, Quests.Of(Life, id)));
    }

    /// <summary>The player bends down to somebody who is dying.</summary>
    public void HearLastWords(PersonDef p) { if (Losses.Gone(Life, p.Id).Last is { Words: LastWords.Lost } d) d.Words = LastWords.Heard; }

    /// <summary>The dead whose last words the player could tell this person.</summary>
    public string? CarriesWordsFor(PersonDef p) => Life.Dead.FirstOrDefault(d => d.Value.Words == LastWords.Heard && Losses.Hears(Life, p, d.Key)).Key;

    /// <summary>Tell somebody the last words of a person close to them. Nobody is thanked for the words of those they killed.</summary>
    public bool TellLastWords(PersonDef p, string dead)
    {
        if (!AtPeace || !Life.Dead.TryGetValue(dead, out var d) || d.Words != LastWords.Heard || !Losses.Hears(Life, p, dead)) return false;
        d.Words = LastWords.Told; if (!d.Mine) { People.Remember(Life, p, "last_words"); Life.Bump(Counters.LastWordsTold); }
        return true;
    }
}
