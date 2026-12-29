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
}

/// <summary>Whether somebody's last words were heard, and brought to whom they were meant for.</summary>
public enum LastWords { Lost, Heard, Told }

public static class Losses
{
    /// <summary>Who remembers those who had nobody.</summary>
    public const string Gravekeeper = "edmund_loam";

    public static bool Lives(LifeState l, string person) => !l.Dead.ContainsKey(person);
    public static bool Close(ContentSet c, string a, string b) => c.People.ById.TryGetValue(a, out var p) && p.Close.Contains(b);

    /// <summary>They lost somebody close to them a short while ago, and have no work to give.</summary>
    public static bool Mourns(LifeState l, PersonDef p) => p.Close.Any(id => l.Dead.TryGetValue(id, out var d) && l.ClockMinutes - d.Minute < MourningMinutes(l));
    public static double MourningMinutes(LifeState l) => l.Content.People.Rules.MourningDays * l.Content.Config.Spec.Time.InGameDayRealMinutes;

    /// <summary>How many people close to them they know this life has killed.</summary>
    public static int Blamed(LifeState l, PersonDef p) => l.Dead.Count(d => Close(l.Content, p.Id, d.Key) && KnownTo(l, d.Key, d.Value, p));

    /// <summary>Whether word of who did it has reached this person. Whoever saw it knows at once; to others it travels like any news.</summary>
    internal static bool KnownTo(LifeState l, string dead, Death d, PersonDef p) => d.Mine && d.Saw.Count > 0 && (d.Saw.Contains(p.Id) || l.ClockMinutes - d.Minute >= People.NewsDays(l.Content, l.Content.People.ById[dead], p) * l.Content.Config.Spec.Time.InGameDayRealMinutes);

    /// <summary>Whoever the last words are for: those close to the dead, or the gravekeeper if nobody is left.</summary>
    public static bool Hears(LifeState l, PersonDef p, string dead)
    {
        var close = l.Content.People.ById[dead].Close.Where(id => Lives(l, id)).ToList(); return Lives(l, p.Id) && (close.Count > 0 ? close.Contains(p.Id) : p.Id == Gravekeeper);
    }

    /// <summary>Whether everybody a quest still needs is alive.</summary>
    public static bool CanBeDone(LifeState l, QuestDef q, int from = 0)
    {
        bool There(string? id) => id is null || Lives(l, id); if (!There(q.Giver)) return false;
        return q.Steps.Skip(from).All(s => s.Ways.Exists(w => There(w.With) && w.Who.All(There))) && (q.Endings.Count == 0 || q.Endings.Exists(e => There(e.With)));
    }
}

/// <summary>Losing people, in a played life.</summary>
public sealed partial class LiveCombat
{
    /// <summary>A person dies. The caller knows who saw it. Their quests end without another cost, and promises to those who mourn wait.</summary>
    public void Dies(PersonDef p, bool mine, IEnumerable<string> saw)
    {
        if (!Losses.Lives(Life, p.Id)) return;
        var d = new Death { Minute = Life.ClockMinutes, Mine = mine }; foreach (var id in saw) if (id != p.Id) d.Saw.Add(id); Life.Dead[p.Id] = d;
        foreach (var w in Life.Wrongs.Where(w => w.Person == p.Id).ToList()) { Life.Wrongs.Remove(w); if (Life.Quests.Held.Find(q => q.For == p.Id && q.Id == w.Job) is { } job) NoLongerPossible(job); }
        foreach (var q in Life.Quests.Held.ToList())
        {
            var def = Quests.Def(Life, q); if (!Losses.CanBeDone(Life, def, q.Step)) { if (MadeUpBy(q) is { } w) w.Job = null; NoLongerPossible(q); }
            else if (p.Close.Contains(def.Giver)) q.Since += Losses.MourningMinutes(Life);
        }
        Life.Quests.Board.RemoveAll(id => !Losses.CanBeDone(Life, _c.Quests.ById[id]));
    }

    /// <summary>The player bends down to somebody who is dying.</summary>
    public void HearLastWords(PersonDef p) { if (Life.Dead.TryGetValue(p.Id, out var d) && d.Words == LastWords.Lost) d.Words = LastWords.Heard; }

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
