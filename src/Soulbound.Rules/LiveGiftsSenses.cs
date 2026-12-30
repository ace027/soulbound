namespace Soulbound.Rules;

/// <summary>
/// The birthrights of the senses in a played life (Birthrights tab): Echo Hearing, Long Memory, Warning Chill and Appraiser's Eye, and those of luck and ways: Treasure Nose, Second Chance and Crossroads. What each does stands in GiftSenses.cs; this asks it at the right moment and counts the deeds.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- Echo Hearing ------------------------------------------------------------------------------------------

    /// <summary>For so long somebody has to be heard before the eyes find them, how long that is remembered, for how long the eyes must not have seen them before, and how far to each side of the nose the eyes see, in degrees.</summary>
    private const double HeardFirst = 1, HeardLasts = 10, UnseenFor = 30, EyesTo = 60;
    private readonly Dictionary<Foe, (double Since, double Last)> _ears = [];
    private readonly Dictionary<Foe, double> _eyed = [];
    private readonly HashSet<Foe> _byEar = [];
    private double _hearsAt;

    /// <summary>Who is near, many times a second. The ears find those whom the eyes don't, and know who was heard before they were seen.</summary>
    /// <param name="around">How far off each one is, whether it moves, and whether the eyes find it: not hidden, no wall between, and in front of the player (<see cref="InView"/>).</param>
    public void Hears(IEnumerable<(Foe Foe, double Meters, bool Moves, bool Seen)> around)
    {
        if (Mirrors || !Holds("echo_hearing") || Fallen || Time < _hearsAt) return; _hearsAt = Time + 0.2;
        foreach (var (foe, meters, moves, seen) in around)
        {
            if (!foe.Fights) { _ears.Remove(foe); _eyed.Remove(foe); continue; }
            if (!seen)
            {
                if (Gifts.Unveils(null, meters, moves: moves) == Glimpse.Nothing) continue; GiftStirs(); var before = _ears.TryGetValue(foe, out var heard) && Time - heard.Last <= HeardLasts;
                if (before || !_eyed.TryGetValue(foe, out var eyed) || Time - eyed >= UnseenFor) _ears[foe] = (before ? heard.Since : Time, Time); continue;
            }
            _eyed[foe] = Time; if (!_ears.Remove(foe, out var was) || Time - was.Last > HeardLasts || was.Last - was.Since < HeardFirst || !_byEar.Add(foe)) continue; PracticeGift(); GiftDid("echo_hearing", foe: foe);
        }
        foreach (var (foe, at) in _eyed) if (Time - at > UnseenFor) _eyed.Remove(foe);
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

    /// <summary>Awakened: the skills of this world that nothing hints at yet, the nearest first, and none that nobody can earn so far. The Chronicle can be asked about one of them, once in a life. Empty when it can't be asked.</summary>
    public IReadOnlyList<SkillDef> MayAsk(int most)
    {
        if (!GiftAwake || !Holds("old_soul") || Gifts.Told is not null) return []; var shown = NearlyEarned(Gifts.HintsShown(0)).Select(n => n.Skill).ToHashSet();
        return [.. _c.Skills.Values.Where(s => s is { Unlock.Count: > 0, Offered: true } && !shown.Contains(s) && !LifeEngine.Knows(Life, s.Id) && Life.CanLearn(s) && s.Unlock.All(c => c.Race is null || c.Race == Life.Race.Id)).OrderByDescending(s => s.Unlock!.Min(c => Near(c, s))).ThenBy(s => s.Id, StringComparer.Ordinal).Take(most)];
    }
    /// <summary>How much of one part of a rule is done, from 0 to 1.</summary>
    private double Near(Clause c, SkillDef s)
    {
        if (LifeEngine.Holds(Life, c, s)) return 1; if (c.AnyOf is { } ways) return ways.Max(w => Near(w, s)); if (c is { Affinity: { } tag, CurrentGte: > 0 and var most }) return Math.Min(1, Life.Current.GetValueOrDefault(tag) / most);
        var (have, need) = Toward(c, s); return need > 0 ? have / need : 0;
    }
    /// <summary>The player asks the Chronicle what one of <see cref="MayAsk"/> requires.</summary>
    public bool Asks(string skill) { if (!_c.Skills.TryGetValue(skill, out var s) || !MayAsk(int.MaxValue).Contains(s) || !Gifts.AsksChronicle(skill, new HashSet<string> { skill })) return false; if (!Mirrors) PracticeGift(); return true; }

    // ---- Appraiser's Eye ---------------------------------------------------------------------------------------

    /// <summary>The player looked closely at a thing of this kind.</summary>
    private void GiftReads(string kind) { if (!Holds("appraisers_eye")) return; GiftStirs(); GiftDid("appraisers_eye", kind); }

    // ---- Treasure Nose -----------------------------------------------------------------------------------------

    /// <summary>Whether a material that grows or lies this far off glints for the player.</summary>
    public bool Glints(MaterialDef what, double meters) { if (!Gifts.Glints(what, meters)) return false; GiftStirs(); return true; }
    /// <summary>Something was gathered. What had glinted counts.</summary>
    private void GiftFinds(MaterialDef what) { if (!Gifts.Glints(what, 0)) return; PracticeGift(); GiftDid("treasure_nose"); }
    /// <summary>A dungeon's chest was opened. It counts too, and awakened it holds one thing more, the first time in each dungeon.</summary>
    private void GiftOpens(Find found, string? dungeon, string grade)
    {
        if (Mirrors || !Holds("treasure_nose")) return; if (dungeon is not null && Gifts.ChestAlso(dungeon, grade, _rng) is { } more) { found.Add(more, 1); GiftStirred?.Invoke("treasure_nose"); } PracticeGift(); GiftDid("treasure_nose");
    }

    // ---- Second Chance -----------------------------------------------------------------------------------------

    /// <summary>A beast wouldn't follow, or somebody said no. The same roll once more, if there is one left today.</summary>
    /// <param name="chance">What the first one had, from 0 to 1.</param>
    private bool GiftTries(double chance) { if (Mirrors || Gifts.TriesAgain(chance, _rng) is not { } works) return false; TriedTwice(works); return works; }
    /// <summary>Work was ruined. What came of the second try, or null.</summary>
    private string? GiftWorksAgain(Recipe work) { if (Mirrors || Gifts.WorksAgain(work, _rng) is not { Tried: true } again) return null; TriedTwice(again.Quality is not null); return again.Quality; }
    private void TriedTwice(bool works) { PracticeGift(); if (!works) return; GiftStirred?.Invoke("second_chance"); GiftDid("second_chance"); }

    // ---- Crossroads --------------------------------------------------------------------------------------------

    private QuestResult? GiftDecides(HeldQuest q, EndingDef ending)
    {
        var shown = Gifts.Branches(q).Count > 1; var end = Gifts.Decides(q, () => Over(q, ending)); if (shown && end is not null) { PracticeGift(); GiftDid("crossroads"); } return end;
    }
    /// <summary>Awakened, the last choice in a quest was never made, as far as this life goes. The quest stands at its branch again.</summary>
    public QuestUse TakeBack()
    {
        if (!AtPeace) return QuestUse.NotNow; var q = Life.GiftRecord.Choice?.Quest; if (Gifts.TakesBack() is not QuestUse.Done and var why) return why;
        PracticeGift(); WithinLimits(); GiftStirred?.Invoke("crossroads"); if (q is not null) QuestMoved?.Invoke(q); return QuestUse.Done;
    }

    private void ForgetSounds() { _ears.Clear(); _eyed.Clear(); _byEar.Clear(); }

    private void KeepSenseGifts(Keeper k)
    {
        _hearsAt = k.It(_hearsAt); _remembersAt = k.It(_remembersAt); k.All(_hinted); k.All(_byEar, k.Who); k.All(_ears, k.Who, v => (k.It(v.Since), k.It(v.Last))); k.All(_eyed, k.Who, k.It);
    }
}
