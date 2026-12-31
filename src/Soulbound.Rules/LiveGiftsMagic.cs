namespace Soulbound.Rules;

/// <summary>
/// The birthrights of weaving and aether in a played fight (Birthrights tab): Thrifty Weave, Backlash Ward, Leyline Child, Mote Sight, Spell Thief and Hollow Core. What each does stands in GiftMagic.cs; this asks it at the right moment and counts the deeds.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- Thrifty Weave and Backlash Ward -----------------------------------------------------------------------

    private bool _smallWeave, _otherMeans; private int _cameToNothing;

    /// <summary>The motes that a spell is woven from, as this life pays for them.</summary>
    private double Woven(string id) => _c.WeaveOf(id) is { } w ? Gifts.Motes(w, at: Here) : General.ById.GetValueOrDefault(id) is { Costs: > 0 and var set } ? set : Formulas.MoteCost(Spec, _c.Config.Assumed, _c.Skills[id].Power ?? 0);
    /// <summary>A spell was paid for.</summary>
    private void GiftPaid(string id) { if (_c.WeaveOf(id) is not { } w) return; if (!Gifts.Small(w)) { _otherMeans = true; return; } _smallWeave = true; if (!Mirrors) GiftStirs(); }
    /// <summary>A blow, a trap or an item did harm. A fight that such a thing helped to win isn't won with small weaves only.</summary>
    private void GiftOtherwise() => _otherMeans = true;

    /// <summary>What becomes of a cast. Awakened, a fizzle gives back some of what was paid.</summary>
    /// <param name="paid">The motes it cost. Nothing for one out of an item.</param>
    private CastEnd GiftEnds(CastEnd end, double paid)
    {
        var now = Gifts.Ends(end); if (!Holds("backlash_ward") || now != CastEnd.Fizzle) return now;
        _cameToNothing++; Life.Motes = Math.Min(MaxMotes, Life.Motes + Gifts.GivesBack(now, paid)); PracticeGift(); GiftStirred?.Invoke("backlash_ward"); return now;
    }

    // ---- Leyline Child -----------------------------------------------------------------------------------------

    private double ToLeyline => OnLeyline ? 0 : double.PositiveInfinity;
    /// <summary>How fast motes come back beside what the land and the gear do.</summary>
    private double GiftFlow => Gifts.Flow(ToLeyline) * Kindred;
    /// <summary>Awakened, whoever comes to a leyline in peace with an empty Core has it filled, once a day. It waits until at least half of the Core is empty, so that the one time isn't lost on a few motes.</summary>
    private void DrinksFromLeyline()
    {
        if (!Holds("leyline_child") || !OnLeyline) return; if (!Mirrors && Life.Motes < MaxMotes) GiftStirs();
        if (Mirrors || Life.Motes > MaxMotes / 2 || !Gifts.Refills(ToLeyline, !AtPeace)) return; Life.Motes = MaxMotes; PracticeGift(); GiftStirred?.Invoke("leyline_child");
    }

    // ---- Mote Sight --------------------------------------------------------------------------------------------

    /// <summary>A creature's spell took shape this far off, in sight. Each kind of caster counts once.</summary>
    private void GiftSeesSpell(object who, double meters) { if (!Holds("mote_sight") || !Gifts.SeesMagic(meters)) return; GiftStirs(); if (who is Foe foe) GiftDid("mote_sight", foe.Def.Id); }

    // ---- Spell Thief -------------------------------------------------------------------------------------------

    /// <summary>The spell in the game that is a plain bolt of one aspect.</summary>
    private SkillDef? PlainBolt(string aspect) => _c.Skills.Values.FirstOrDefault(s => s is { Category: "active", System: "magic", Weave: { Shape: "bolt" } w } && w.Aspects.Count() == 1 && w.Aspects.First() == aspect);
    /// <summary>The bolt it can give back now: the aspect it wove last, if it can be that one, else the first that it knows. Null if there is nothing to give back.</summary>
    /// <param name="kept">Whether it is the one it has kept since the ten seconds were over.</param>
    private SkillDef? GivesBolt(out string aspect, out bool kept)
    {
        aspect = ""; kept = false; if (!Holds("spell_thief")) return null;
        foreach (var late in new[] { false, true }) foreach (var a in Gifts.Aspects.OrderBy(a => a != _lastAspect).ThenBy(a => a, StringComparer.Ordinal))
            if (Gifts.Stolen(a, Time, late) is not null && PlainBolt(a) is { } bolt) { aspect = a; kept = late; return bolt; }
        return null;
    }
    /// <summary>The spell that the button would give back, or null.</summary>
    public SkillDef? StolenSpell => GivesBolt(out _, out _);
    /// <summary>For how many seconds the spell that has just hit can still be given back.</summary>
    public double StolenSecondsLeft => Holds("spell_thief") ? Gifts.StolenLeft(Time) : 0;

    /// <summary>A creature's blow landed. If it was a spell, it can be given back.</summary>
    private void GiftStruck(Foe by) { if (!Holds("spell_thief") || !Casts(by) || !Gifts.StruckBy(GiftPowers.CreaturesBolt, Time) || StolenSpell is null) return; GiftStirs(); GiftStirred?.Invoke("spell_thief"); }
    /// <summary>It weaves the stolen spell, as fast as one it knows.</summary>
    private bool GivesBack() { if (GivesBolt(out var aspect, out var kept) is not { } bolt || !CanPay(bolt.Id) || StartWeave(bolt.Id, null, stolen: true) != SkillUse.Started) return false; _givesBack = (aspect, kept); return true; }
    private (string Aspect, bool Kept) _givesBack = ("", false);
    /// <summary>The stolen spell leaves the hand. Whether it was still there.</summary>
    private bool GivenBack() => Gifts.Recasts(_givesBack.Aspect, Time, _givesBack.Kept) is not null;
    /// <summary>A foe took a stolen bolt. A caster that falls to it was beaten with its own weave.</summary>
    private void GiftBoltLands(Bolt bolt, Foe foe) { if (bolt.Stolen && (!foe.Alive || foe.GaveUp) && Casts(foe)) GiftDid("spell_thief", foe: foe); }

    // ---- Hollow Core -------------------------------------------------------------------------------------------

    private double _aroundWas; private readonly HashSet<Foe> _onThinned = [];
    /// <summary>With a Hollow Core the meter shows what there is to draw at this place. What was spent since the last moment came out of it.</summary>
    private void Breathes()
    {
        if (Mirrors) return;   // the server says what there is
        var (x, _, z) = Ground?.Me ?? default; if (_aroundWas - Life.Motes > 1e-9) GiftStirs(); if (_aroundWas - Life.Motes > 1e-9) Gifts.Drew(_aroundWas - Life.Motes, x, z, Time);
        _aroundWas = Life.Motes = Math.Min(MaxMotes, Gifts.Around(x, z, MaxMotes, _lastAspect is { } a ? Region.Aether.GetValueOrDefault(a, 1) : 1, Time));
    }

    private bool ThinnedAt(Foe foe) => Ground?.At(foe) is { } at && Gifts.IsThinned(at.X, at.Z, Time);
    /// <summary>What is left of the spell of a creature that stands where the aether was thinned.</summary>
    private double GiftWeakens(Foe foe) => Casts(foe) && Ground?.At(foe) is { } at ? Gifts.FoesCastAt(at.X, at.Z, Time) : 1;

    // ---- as time passes ----------------------------------------------------------------------------------------

    private void AdvanceMagicGifts()
    {
        DrinksFromLeyline();
        // What wasn't given back in time is kept for the day, once awakened.
        if (Holds("spell_thief") && GiftAwake && Gifts.StolenLeft(Time) is > 0 and < 0.5 && Gifts.KeepsStolen(Time)) GiftStirs();
    }
    /// <summary>The fight is won against these foes.</summary>
    private void GiftWonByMagic(IReadOnlyList<Foe> foes)
    {
        var hardest = foes.MaxBy(f => f.Level); if (_smallWeave && !_otherMeans) GiftDid("thrifty_weave", foe: hardest); if (_cameToNothing > 0) GiftDid("backlash_ward", foe: hardest, much: _cameToNothing);
        foreach (var foe in foes.Where(_onThinned.Contains)) GiftDid("hollow_core", foe: foe);
    }
    private void ForgetMagic() { _smallWeave = _otherMeans = false; _cameToNothing = 0; _onThinned.Clear(); }

    private void KeepMagicGifts(Keeper k) { _smallWeave = k.It(_smallWeave); _otherMeans = k.It(_otherMeans); _cameToNothing = k.It(_cameToNothing); _givesBack = (k.Text(_givesBack.Aspect), k.It(_givesBack.Kept)); _aroundWas = k.It(_aroundWas); k.All(_onThinned, k.Who); Gifts.KeepMagic(k); }
}
