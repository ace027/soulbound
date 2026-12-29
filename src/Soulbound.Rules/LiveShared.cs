namespace Soulbound.Rules;

/// <summary>What a fight has to know when others fight the same creatures. A region gives one to each of its players; a game played alone has none, and nothing changes for it.</summary>
public sealed class SharedFight
{
    /// <summary>It only shows what a region decides elsewhere: it says what the player may start right now, but no creature falls, no fight ends and nothing is earned here.</summary>
    public bool Mirror { get; init; }
    /// <summary>By how many seconds this fight's own time is ahead of the time by which its creatures suffer. The region sets it, because every fight began at another moment.</summary>
    public double Ahead { get; set; }
    /// <summary>Creatures this player has just woken. The region knows when each may strike again, so it takes them from here.</summary>
    public HashSet<Foe> Woken { get; } = [];
    /// <summary>The most players who hurt one of the creatures beaten in this fight.</summary>
    internal int Players { get; set; } = 1;
    /// <summary>This player's part of what each beaten creature left.</summary>
    internal Dictionary<Foe, Find> Parts { get; } = [];
    /// <summary>The beaten creatures of this fight that the region has settled.</summary>
    internal HashSet<Foe> Settled { get; } = [];
    /// <summary>Whether the fight can't end yet: it is only a mirror, or the region hasn't said who is paid for someone who just fell, such as one that bled to death.</summary>
    internal bool Waits(IEnumerable<Foe> foes) => Mirror || foes.Any(f => !f.Alive && !Settled.Contains(f));
    internal void Clear() { Players = 1; Parts.Clear(); Settled.Clear(); }
}

/// <summary>
/// Creatures fought by several players at once. Every player has a <see cref="LiveCombat"/> of their own, around the same <see cref="Foe"/>s. The region counts who hurt what, decides who is paid, and tells each fight here.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>Null for a game played alone.</summary>
    public SharedFight? Shared { get; init; }

    /// <summary>A creature is beaten, whoever struck the last blow. The kill, its experience and <paramref name="part"/> of what it left come with the end of this fight, or are paid at once if this player is no longer in one with it.</summary>
    /// <param name="part">Null if this player isn't paid for it.</param>
    /// <param name="own">The damage this player did to it.</param>
    /// <param name="others">What everyone else did.</param>
    /// <param name="players">How many players hurt it.</param>
    public EncounterSummary? Beaten(Foe foe, double own, double others, int players, Find? part)
    {
        if (!_foes.Contains(foe)) return part is null ? null : Owed(foe, own, others, players, part);
        _result.Killed.Remove(foe); _result.TotalDamage += others; Shared!.Players = Math.Max(Shared.Players, players); Shared.Settled.Add(foe);
        if (part is not null) { _result.Killed.Add(foe); Shared.Parts[foe] = part; }
        return null;
    }

    /// <summary>Pay for a creature that others finished, after this player fell or got away. It is a kill, but no fight won and no "defeat", and it brings nobody back to their feet.</summary>
    private EncounterSummary Owed(Foe foe, double own, double others, int players, Find part)
    {
        var fallen = Fallen; var level = Life.LifeLevel;
        var result = new FightResult { PlayerDamage = own, TotalDamage = own + others, FinalHp = LifeEngine.Derive(Life).MaxHp }; result.Killed.Add(foe);
        var summary = Encounters.Apply(_c, Life, result, [foe], new FightOptions { Region = Region, Daytime = AtNight?.Invoke() != true, PartySize = players }, 1, _rng);
        summary.NewTitles.AddRange(Titles.AfterFight(Life, result.Killed, level)); summary.Loot.Add(part); summary.TooHeavy = Take(part);
        if (fallen) Life.Hp = 0;
        return summary;
    }

    /// <summary>A blow meets the player's guard on their own screen right now. The region works out what comes of it a moment later, but a blow struck back can't wait for that: with Counterblow it is another swing.</summary>
    public void MeetsGuard()
    {
        if (Shared is not { Mirror: true }) throw new InvalidOperationException("only a mirror guesses");
        if (Guarding) Stopped();
    }

    /// <summary>Show what the region says: whom this player is fighting, and their health and Will.</summary>
    public void Show(IEnumerable<Foe> fighting, double hp, double will)
    {
        if (Shared is not { Mirror: true }) throw new InvalidOperationException("only a mirror shows another fight");
        _foes.Clear(); _foes.AddRange(fighting); Life.Hp = hp; Will = will; if (hp <= 0) Guarding = false;
    }
}
