namespace Soulbound.Rules;

/// <summary>What a played life does to its name with the factions. <see cref="Reputation"/> knows what each deed is worth; this knows when one was done, and whether anyone saw it.</summary>
public sealed partial class LiveCombat
{
    private readonly HashSet<Foe> _cameForMe = [];
    /// <summary>Those of a faction the player has struck in this fight, and whether word of it is out.</summary>
    private readonly Dictionary<Foe, bool> _wronged = [];

    /// <summary>What a deed changed, by faction, the one it was done to first.</summary>
    public event Action<IReadOnlyList<(string Faction, double By)>>? StandingChanged;
    /// <summary>Whether somebody is watching who could tell of it. The caller knows who stands where.</summary>
    public Func<bool>? Watched { get; set; }
    /// <summary>Whether the player is so near a town that a creature defeated here is one less at its gates.</summary>
    public Func<bool>? NearTown { get; set; }

    private FactionRules Factions => _c.Factions.Rules;

    internal void Tell(List<(string Faction, double By)> changed) { if (changed.Count == 0) return; StandingChanged?.Invoke(changed); LooksAtName(); GiftNamed(changed); }

    /// <summary>The life has a new title: earned, or a mark of shame. The first one it earns is on show at once, and a mark always is.</summary>
    public event Action<string>? Titled;
    private bool _named;
    private void Name(EncounterSummary summary, List<string> titles) { summary.NewTitles.AddRange(titles); foreach (var id in titles) Titled?.Invoke(id); }
    /// <summary>What the factions think now may earn a title, or bring or end the mark of the hunted. A life that was saved before anybody looked is looked at once.</summary>
    private void LooksAtName()
    {
        if (Mirrors) return; _named = true; var had = Life.Titles.ToHashSet(); Titles.Marks(Life); var earned = Titles.InStanding(Life);
        foreach (var id in Life.Titles.Where(id => !had.Contains(id)).Concat(earned).Distinct().ToList()) Titled?.Invoke(id);
    }
    private void Deed(string faction, string deed, bool held = false) => Tell(Reputation.Deed(Life, faction, Factions.Deeds[deed], held));

    /// <summary>It turned on the player, not the player on it. Striking back still costs, but alone it makes nobody Hunted.</summary>
    private void ComesForMe(Foe foe) { if (!_foes.Contains(foe)) _cameForMe.Add(foe); }

    /// <summary>A blow landed on someone who serves a faction. If nobody saw it, only they can tell, and only if they live.</summary>
    private void Wrong(Foe foe, bool lingers)
    {
        if (foe.Person is not null) { StruckPerson(foe, lingers); return; }
        if (foe.Faction is not { } side) return;
        var seen = Watched?.Invoke() == true; var held = foe.Patrol || _cameForMe.Contains(foe); var known = _wronged.GetValueOrDefault(foe);
        if (seen && !known) Deed(side, "struck", held);
        _wronged[foe] = known || seen;
        if (seen && !foe.Alive) Deed(side, foe.Def.GuardsTown ? "guard_killed" : "member_killed", held);
    }

    /// <summary>The fight is over: whoever lived through it unseen tells of it now, and a town thanks whoever keeps its fields safe.</summary>
    private void Settle()
    {
        // Someone of the town who gave up still tells; a raider or a soldier who was let go doesn't.
        foreach (var (foe, known) in _wronged) if (!known) if (foe.Person is { } id) { if (foe.Hp > 0) Reported(People.Now(Life, id), _cameForMe.Contains(foe)); } else if (foe.Alive) Deed(foe.Faction!, "struck", foe.Patrol || _cameForMe.Contains(foe));
        if (!Fallen && NearTown?.Invoke() == true) foreach (var foe in _result.Killed.Concat(_result.Spared)) if (foe.Faction is null && foe.Def.AttacksFirst(Life)) Tell(Reputation.SmallDeed(Life, Reputation.RulerHere(Life)));
        _wronged.Clear(); _cameForMe.Clear();
    }
}
