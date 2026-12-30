namespace Soulbound.Rules;

// Numbers tab, "Attacks on townspeople", and the Factions tab, "Hurting people". The numbers are the "attacks" rules of factions.json, and who can follow somebody in a post is in people.json.

public sealed class AttackRules
{
    /// <summary>What a person fights like, by the level it takes: the last one they reach.</summary>
    public Dictionary<string, int> Fighters { get; set; } = [];
    /// <summary>From this level on people fight back. Below it only the brave do, and the others run for a guard.</summary>
    public int FightsFromLevel { get; set; }
    /// <summary>Guards this near come when it goes on, and give up once the player is this far off.</summary>
    public double GuardsMeters { get; set; }
    public double LoseMeters { get; set; }
    /// <summary>Nobody is attacked this near a shrine.</summary>
    public double ShrineMeters { get; set; }
    /// <summary>How long somebody who falls can still say a last word.</summary>
    public double DyingSeconds { get; set; }
    /// <summary>When somebody new takes the place of the dead, and whose post is filled the next morning.</summary>
    public double NewcomerDays { get; set; }
    public string[] NextMorning { get; set; } = [];
    /// <summary>How long the gate stays shut for whoever fought its guards.</summary>
    public double OutsideDays { get; set; }
}

/// <summary>Whether a person can be attacked now, and what keeps the player from it.</summary>
public enum AttackUse { Done, NotNow, Never, Sacred, Vow, Raid }

public static class Attacks
{
    public static bool IsGuard(PersonDef p) => p.Role is "guard" or "guard_captain";
    /// <summary>The brave stand their ground, and so does whoever knows how to fight.</summary>
    public static bool FightsBack(ContentSet c, PersonDef p) => p.Traits.Contains("brave") || p.Level >= c.Factions.Rules.Attacks.FightsFromLevel;
    public static CreatureDef Fighter(ContentSet c, PersonDef p) => c.Creatures[c.Factions.Rules.Attacks.Fighters.Where(f => p.Level >= f.Value).MaxBy(f => f.Value).Key];

    /// <summary>A person as somebody to fight. Nothing can be gained from them.</summary>
    public static Foe Foe(ContentSet c, PersonDef p) { var foe = Combat.MakeFoe(c, Fighter(c, p), p.Level); foe.Person = p.Id; foe.Side = p.Faction; foe.Empty = true; return foe; }
}

/// <summary>Attacking people who mean no harm, in a played life.</summary>
public sealed partial class LiveCombat
{
    /// <summary>The town's guards have turned on the player, until they are far off or fall.</summary>
    public bool Alarmed { get; private set; }
    /// <summary>The guards come.</summary>
    public event Action? AlarmRaised;
    /// <summary>A person was killed by the player.</summary>
    public event Action<PersonDef, Foe>? PersonFell;
    /// <summary>Who can see this person now. The caller knows who stands where.</summary>
    public Func<PersonDef, IEnumerable<string>>? Witnesses { get; set; }

    private AttackRules AttackValues => Factions.Attacks;

    /// <param name="sacred">They stand in a temple or beside a shrine.</param>
    public AttackUse MayAttack(PersonDef p, bool sacred) =>
        p.Child ? AttackUse.Never : sacred ? AttackUse.Sacred : Life.VowKeeper ? AttackUse.Vow : Life.Quests.Raid is not null ? AttackUse.Raid : AtPeace && !Alarmed ? AttackUse.Done : AttackUse.NotNow;

    /// <summary>Begin a fight with a person. Nothing is lost before the first blow lands. The caller puts them there and keeps whom <see cref="Attacks.FightsBack"/> doesn't name from striking.</summary>
    public Foe? Attack(PersonDef p, bool sacred)
    {
        if (MayAttack(p, sacred) != AttackUse.Done) return null;
        var foe = Attacks.Foe(_c, p); Join(foe); return foe;
    }

    /// <summary>The same, where a region has already put them there.</summary>
    public bool Attack(PersonDef p, bool sacred, Foe foe) { if (MayAttack(p, sacred) != AttackUse.Done) return false; Join(foe); return true; }

    /// <summary>A guard joins in because of what the player did. Whatever happens to them, it was no attack on somebody peaceful.</summary>
    public Foe GuardTurns(PersonDef p) => Attacks.Foe(_c, p);

    /// <summary>A blow landed on a person. The first is a wrong like any other. When it goes on and somebody sees it, the guards come.</summary>
    private void StruckPerson(Foe foe, bool lingers)
    {
        var p = People.Now(Life, foe.Person!); var seen = Watched?.Invoke() == true; var first = !_wronged.TryGetValue(foe, out var known); var came = _cameForMe.Contains(foe);
        if (first) Wronged(p, "struck", seen, held: came); else if (seen && !known) Reported(p, came);
        _wronged[foe] = known || seen;
        if (!foe.Alive)
        {
            if (seen) Deed(p.Faction, Attacks.IsGuard(p) ? "guard_killed" : "member_killed", came);
            if (!came) Karma.Cruel(Life, Spec.Karma.PeacefulKill);
            Dies(p, true, Witnesses?.Invoke(p) ?? []); PersonFell?.Invoke(p, foe);
        }
        if (seen && (!foe.Alive || !first && !lingers)) RaiseAlarm();
    }

    /// <summary>Whether this player has struck them in the fight that goes on, and whether that person had come for the player.</summary>
    public (bool Struck, bool Came) Did(Foe foe) => (_wronged.ContainsKey(foe), _cameForMe.Contains(foe));

    /// <summary>A person has died in a world with other players. Whoever had struck them as well has killed them just as much, and the others have lost somebody.</summary>
    /// <param name="struck">This player had, see <see cref="Did"/>.</param>
    public void DiedAmongOthers(PersonDef p, Death d, bool struck, bool came)
    {
        if (!Losses.Lives(Life, p.Id)) return; var seen = struck && d.Saw.Count > 0;
        if (seen) Deed(p.Faction, Attacks.IsGuard(p) ? "guard_killed" : "member_killed", came); if (struck && !came) Karma.Cruel(Life, Spec.Karma.PeacefulKill); if (struck) OathShares(Attacks.Fighter(_c, p));
        Dies(p, struck, d.Saw, d); if (seen) RaiseAlarm();
    }

    /// <summary>Word of a blow comes out that nobody had seen.</summary>
    private void Reported(PersonDef p, bool held) { if (Life.Wrongs.FindLast(w => w.Person == p.Id && w.Kind == "struck") is { Cost.Count: 0 } w) Tell(Cost(w, p.Faction, Factions.Deeds["struck"], held)); }

    /// <summary>The guards come. Whatever happens now, the gate is shut for a day afterwards.</summary>
    public void RaiseAlarm()
    {
        if (Fallen) return;
        foreach (var w in Amends.Caught(Life)) w.Caught = false; ShutOut(); if (Alarmed) return;   // nobody asks for a fine any more
        Alarmed = true; AlarmRaised?.Invoke();
    }

    /// <summary>The guards have lost the player, or have won.</summary>
    public void CalmDown() { if (!Alarmed) return; Alarmed = false; ShutOut(); }

    private void ShutOut() => Reputation.Shut(Life, Life.WorldMinutes + AttackValues.OutsideDays * Spec.Time.InGameDayRealMinutes, atLeast: true);

    /// <summary>Somebody who ran has reached a guard, who has now heard of it. False if there was nothing to tell. It counts just as well when the fight ended on the way there.</summary>
    public bool TellsAGuard(Foe foe)
    {
        if (foe is not { Person: { } id, Alive: true }) return false;
        var p = People.Now(Life, id); if (_foes.Contains(foe) && !_wronged.ContainsKey(foe)) { Leaves(foe); return false; }   // no blow has landed
        if (_wronged.TryGetValue(foe, out var known)) { if (!known) Reported(p, _cameForMe.Contains(foe)); _wronged[foe] = true; }
        var w = Life.Wrongs.FindLast(w => w.Person == id && w.Kind == "struck" && !w.Returned && Life.WorldMinutes - w.Minute < ToldWithinMinutes); if (w is not null && !Alarmed) w.Caught = Amends.Fine(_c, w) > 0;
        Leaves(foe); return w is not null;
    }
    private const double ToldWithinMinutes = 5;

    /// <summary>This person has no more part in the fight: they got away, or were called off.</summary>
    public void Leaves(Foe foe)
    {
        if (foe is not { Person: not null, Alive: true, Spared: false } || !_foes.Contains(foe)) return;
        if (Shared is { } shared) shared.After.Remove(foe); else LetsGo(foe);   // others may still have a fight with them
    }

    /// <summary>The fight with these people is over, whoever stands where: the fine is paid, the player is led out, or they got away.</summary>
    public void StandDown() { foreach (var foe in _foes) Leaves(foe); }
}
