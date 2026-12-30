namespace Soulbound.Rules;

/// <summary>
/// The birthrights of the senses in a played life (Birthrights tab): Echo Hearing, Long Memory and Warning Chill. What each does stands in GiftSenses.cs; this asks it at the right moment and counts the deeds.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- Echo Hearing ------------------------------------------------------------------------------------------

    /// <summary>For so long somebody has to be heard before the eyes find them, how long that is remembered, and how far to each side of the nose the eyes see, in degrees.</summary>
    private const double HeardFirst = 1, HeardLasts = 10, EyesTo = 60;
    private readonly Dictionary<Foe, (double Since, double Last)> _ears = [];
    private readonly HashSet<Foe> _byEar = [];
    private double _hearsAt;

    /// <summary>Who is near, many times a second. The ears find those whom the eyes don't, and know who was heard before they were seen.</summary>
    /// <param name="around">How far off each one is, whether it moves, and whether the eyes find it: not hidden, no wall between, and in front of the player (<see cref="InView"/>).</param>
    public void Hears(IEnumerable<(Foe Foe, double Meters, bool Moves, bool Seen)> around)
    {
        if (Mirrors || !Holds("echo_hearing") || Fallen || Time < _hearsAt) return; _hearsAt = Time + 0.2;
        foreach (var (foe, meters, moves, seen) in around)
        {
            if (!foe.Fights) { _ears.Remove(foe); continue; }
            if (!seen) { if (Gifts.Unveils(null, meters, moves: moves) != Glimpse.Nothing) { _ears[foe] = (_ears.TryGetValue(foe, out var heard) && Time - heard.Last <= HeardLasts ? heard.Since : Time, Time); GiftStirs(); } continue; }
            if (!_ears.Remove(foe, out var was) || Time - was.Last > HeardLasts || was.Last - was.Since < HeardFirst || _foes.Contains(foe) || !_byEar.Add(foe)) continue; PracticeGift(); GiftDid("echo_hearing", foe: foe);
        }
    }
    /// <summary>Whether something this many degrees off the way the player looks is in front of their eyes.</summary>
    public static bool InView(double off) => Math.Abs(off) <= EyesTo;

    // ---- Warning Chill -----------------------------------------------------------------------------------------

    /// <summary>Somebody who lay in wait has let their first blow go.</summary>
    private void GiftAmbush(Foe foe, BlowOutcome came) { if (!Holds("danger_sense")) return; PracticeGift(); if (came != BlowOutcome.Hit) GiftDid("danger_sense", foe: foe); }

    // ---- Long Memory -------------------------------------------------------------------------------------------

    private readonly HashSet<string> _hinted = [];
    private double _remembersAt;

    /// <summary>What it has shown is looked at again and again, so that a skill counts however it was earned.</summary>
    private void AdvanceMemory()
    {
        if (Mirrors || !Holds("old_soul") || Time < _remembersAt) return; _remembersAt = Time + 1;
        foreach (var id in _hinted.Where(Life.Skills.ContainsKey).ToList()) { _hinted.Remove(id); PracticeGift(); GiftDid("old_soul", id); }
        var shows = NearlyEarned(Gifts.HintsShown(0)); if (shows.Count > 0) GiftStirs(); foreach (var (skill, _, _) in shows) _hinted.Add(skill.Id);
    }

    /// <summary>Awakened: the skills of this world that nothing hints at yet, the nearest first. The Chronicle can be asked about one of them, once in a life. Empty when it can't be asked.</summary>
    public IReadOnlyList<SkillDef> MayAsk(int most)
    {
        if (!GiftAwake || !Holds("old_soul") || Gifts.Told is not null) return []; var shown = NearlyEarned(Gifts.HintsShown(0)).Select(n => n.Skill).ToHashSet();
        return [.. _c.Skills.Values.Where(s => s.Unlock is { Count: > 0 } && !shown.Contains(s) && !LifeEngine.Knows(Life, s.Id) && Life.CanLearn(s) && s.Unlock.All(c => c.Race is null || c.Race == Life.Race.Id)).OrderByDescending(s => s.Unlock!.Min(c => Near(c, s))).ThenBy(s => s.Id, StringComparer.Ordinal).Take(most)];
    }
    /// <summary>How much of one part of a rule is done, from 0 to 1.</summary>
    private double Near(Clause c, SkillDef s)
    {
        if (LifeEngine.Holds(Life, c, s)) return 1; if (c.AnyOf is { } ways) return ways.Max(w => Near(w, s)); if (c is { Affinity: { } tag, CurrentGte: > 0 and var most }) return Math.Min(1, Life.Current.GetValueOrDefault(tag) / most);
        var (have, need) = Toward(c, s); return need > 0 ? have / need : 0;
    }
    /// <summary>The player asks the Chronicle what one of <see cref="MayAsk"/> requires.</summary>
    public bool Asks(string skill) { if (!_c.Skills.TryGetValue(skill, out var s) || !MayAsk(int.MaxValue).Contains(s) || !Gifts.AsksChronicle(skill, new HashSet<string> { skill })) return false; if (!Mirrors) PracticeGift(); return true; }

    private void ForgetSounds() { _ears.Clear(); _byEar.Clear(); }

    private void KeepSenseGifts(Keeper k)
    {
        _hearsAt = k.It(_hearsAt); _remembersAt = k.It(_remembersAt); k.All(_hinted); k.All(_byEar, k.Who); k.All(_ears, k.Who, v => (k.It(v.Since), k.It(v.Last)));
    }
}
