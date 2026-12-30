namespace Soulbound.Rules;

/// <summary>What the senses are like in a played fight. The simulator reads none of this.</summary>
public sealed class SensesAssumed
{
    /// <summary>How long a weak spot stays on one side of a creature, for how much of that it doesn't count yet, and how far off that side a blow may come from.</summary>
    public double WeakSpotSeconds { get; set; } = 10;
    public double WeakSpotSettles { get; set; } = 1;
    public double WeakSpotDegrees { get; set; } = 45;
    /// <summary>How near somebody else's spell has to be let go to have been witnessed, and how many of them count in an in-game day.</summary>
    public double WitnessMeters { get; set; } = 30;
    public int WitnessedPerDay { get; set; } = 10;
    /// <summary>How many signs a sense shows at once, the nearest.</summary>
    public int Signs { get; set; } = 8;
}

/// <summary>
/// The weak spot that Weak Point shows: one of the four sides of a creature, and another one every few seconds. It follows from the creature's number and the clock alone, so everybody in a shared world sees the same one, and nothing has to be sent or saved.
/// </summary>
public static class WeakSpots
{
    /// <summary>Where it is: how many degrees around from the way the creature looks, 0, 90, 180 or 270, as <see cref="LiveCombat.SwingLands"/> counts them.</summary>
    /// <param name="since">For how long it has been there.</param>
    public static double At(SensesAssumed rules, long creature, double clock, out double since)
    {
        var time = clock + SeedDraw.Share((ulong)creature, "weak.begins", 0) * rules.WeakSpotSeconds; var turn = (long)Math.Floor(time / rules.WeakSpotSeconds); since = time - turn * rules.WeakSpotSeconds;
        var round = (long)Math.Floor(turn / 4.0); return 90 * Round(creature, round)[(int)(turn - round * 4)];
    }

    /// <summary>In four turns it is on each side once, and never twice in a row on the same.</summary>
    private static int[] Round(long creature, long round)
    {
        var sides = Drawn(creature, round); if (sides[0] == Drawn(creature, round - 1)[3]) (sides[0], sides[1]) = (sides[1], sides[0]);
        return sides;
    }
    private static int[] Drawn(long creature, long round) { int[] sides = [0, 1, 2, 3]; for (var i = 3; i > 0; i--) { var j = (int)(SeedDraw.Bits((ulong)creature, "weak.side", round * 4 + i) % (ulong)(i + 1)); (sides[i], sides[j]) = (sides[j], sides[i]); } return sides; }

    /// <summary>Whether a blow that comes from there hits it.</summary>
    /// <param name="offFace">Degrees around from the way the creature looks.</param>
    public static bool Hit(SensesAssumed rules, long creature, double clock, double offFace)
    {
        var at = At(rules, creature, clock, out var since); var off = Math.Abs(offFace - at) % 360;
        return since >= rules.WeakSpotSettles && Math.Min(off, 360 - off) <= rules.WeakSpotDegrees;
    }
}

/// <summary>What there is to know about a creature in a fight.</summary>
/// <param name="ArmorTakes">The share that its armor takes of a blow of its own level.</param>
/// <param name="Nature">The aspect that marks its body, or null.</param>
/// <param name="WeakTo">The aspects whose spells hurt its kind more.</param>
/// <param name="HalfThere">A spirit: how much a blow does depends on how much of it is there.</param>
/// <param name="Leaves">The effect that its blows leave behind, or null. Of a boss that stays open until it has shown it.</param>
public sealed record FoeReading(double Hp, double MaxHp, double ArmorTakes, string? Nature, string[] WeakTo, bool HalfThere, string? Leaves);

/// <summary>
/// The senses in a played fight: Weak Point, Foresight, Analyze, Mana Sense, Mind's Eye, Keen Hearing, Night Vision, and Ranger, with the deeds that earn them. The game asks <see cref="Powers"/> what a player perceives and draws it.
/// </summary>
public sealed partial class LiveCombat
{
    private SensesAssumed SenseRules => _c.Config.Assumed.Senses;

    /// <summary>The number and the clock that a creature's weak spot goes by, the same for everybody. Without it no blow finds one.</summary>
    public Func<Foe, (long Creature, double Clock)>? TellsApart { get; set; }

    /// <summary>Out under the open sky, away from towns and dungeons.</summary>
    public bool InTheWild => !Sheltered && !Outside.Safe && !Outside.Below;
    private RaceMoment Here => new(InTheWild: InTheWild);

    // ---- what they do --------------------------------------------------------------------------------

    /// <summary>Whether a blow of the player's hits the weak spot of a creature. Only somebody who sees it can aim for it.</summary>
    private bool FindsWeakSpot(Foe foe, double offFace) => Powers.SeesWeakSpots && TellsApart?.Invoke(foe) is { } it && WeakSpots.Hit(SenseRules, it.Creature, it.Clock, offFace);

    /// <summary>What Analyze reads of a creature.</summary>
    public FoeReading Read(Foe foe) => new(Math.Ceiling(foe.Hp), foe.MaxHp, Formulas.Mitigation(Spec.Combat, foe.Armor, foe.Lf), AspectOf(foe),
        [.. _c.Skills.Values.Where(s => s.Aspect is not null && SkillPlans.Of(_c, s) is { } plan && plan.Against(foe.Def.Tags) > 1).Select(s => s.Aspect!).Distinct().Order()], IsSpirit(foe),
        foe.Def.IsBoss ? null : _c.Config.Assumed.LiveCreatures.Inflicts.GetValueOrDefault(foe.Def.Id)?.Status);

    // ---- the deeds that earn them --------------------------------------------------------------------

    private readonly HashSet<Foe> _witnessed = [];
    /// <summary>Other players whose spells were seen in this fight. They belong to a region, so no save holds them.</summary>
    private readonly HashSet<object> _witnessedPlayers = [];
    private readonly HashSet<Foe> _foundOut = [];
    private int _witnessDay = -1, _witnessedToday;
    private bool _nightDark;

    /// <summary>Somebody else let a spell go, this far off and in sight: a creature, or another player.</summary>
    /// <param name="who">A caster counts once in a fight.</param>
    public void SpellGoesOff(object who, double meters)
    {
        if (!Mirrors && !Fallen) GiftSeesSpell(who, meters); if (Mirrors || Fallen || meters > SenseRules.WitnessMeters) return; Practised(s => s.SeesMagic >= meters || s.ReadsSpells && s.Unveils is { } u && meters <= u.Meters);
        if (_witnessDay != Today) { _witnessDay = Today; _witnessedToday = 0; if (!InFight) { _witnessed.Clear(); _witnessedPlayers.Clear(); } }
        if (_witnessedToday >= SenseRules.WitnessedPerDay || !(who is Foe foe ? _witnessed.Add(foe) : _witnessedPlayers.Add(who))) return; _witnessedToday++; Life.Bump(LiveCounters.SpellsWitnessed); Earns();
    }

    /// <summary>What this creature lets go from afar is a spell, not an arrow.</summary>
    public static bool Casts(Foe foe) => foe.Def.Power is "magic" or "astral";

    /// <summary>A creature that lies in wait gave itself away: its first blow was dodged or stopped, or it was struck before it came to that.</summary>
    private void FindsOut(Foe foe, bool found, BlowOutcome? came = null) { if (Mirrors || foe.Def.Behavior != "ambusher" || !_foundOut.Add(foe)) return; if (came is { } how) GiftAmbush(foe, how); if (!found) return; Life.Bump(LiveCounters.HiddenFoesFound); }

    /// <summary>A critical hit on somebody of about the player's own level.</summary>
    private void CountCritical(Foe foe, bool physical, double offFace)
    {
        if (Mirrors || !physical) return; if (!InEarnest(foe)) return; if (CriticalBlow) Life.Bump(LiveCounters.CriticalHits);
        if (FindsWeakSpot(foe, offFace)) Practised(s => s.WeakSpots > 0);
    }

    private void SensesAfterFight() { _witnessed.Clear(); _witnessedPlayers.Clear(); _foundOut.Clear(); PeopleAfterFight(); }
    private void KeepSenses(Keeper k) { _witnessDay = k.It(_witnessDay); _witnessedToday = k.It(_witnessedToday); _nightDark = k.It(_nightDark); k.All(_foundOut, k.Who); k.All(_witnessed, k.Who); }
}
