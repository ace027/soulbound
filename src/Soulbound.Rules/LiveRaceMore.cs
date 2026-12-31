namespace Soulbound.Rules;

/// <summary>
/// The rest of what a body does by its race and forms: being hard to find, gear of its own make, pools, sickness that spreads, and spells that go back. As in <see cref="Body"/>, only connected skills answer.
/// What only changes a number stands where that number is worked out: <see cref="Stealth"/>, <see cref="Water"/>, <see cref="Hazards"/>, <see cref="Outfit"/> and <see cref="Crafting"/>.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- being found ---------------------------------------------------------------------------------

    /// <summary>Beasts of the forest leave a Wood Elf alone there, until the elf strikes one. Not those that fight already, that came with a raid or that a quest is about.</summary>
    private bool KinTo(Foe foe) => foe.Def.Tags.Contains("beast") && !foe.Raids && foe.ForQuest is null && foe.CalledBy is null && Body.Skills.Any(s => s.Calms is not null) && Body.AtPeaceWith(foe.Def, 0, _foes.Contains(foe), Here, foe.Level);

    /// <summary>How long hunters who have lost the player go on looking, against anyone else.</summary>
    public double HuntedFor => Body.LeavesTrail(Here) ? 1 : _c.RaceSkills.NoTrailPatrols;
    /// <summary>After how many seconds a creature that has lost sight of the player goes home. Null: it stays. Only beasts, which follow a trail; whoever thinks goes on searching.</summary>
    public double? LosesTrackAfter(Foe foe) => Body.LosesSooner is < 1 and var share && foe.Def.Tags.Contains("beast") && !foe.Patrol && !foe.Raids && foe.CalledBy is null ? Sneaky.SearchSeconds * share : null;

    /// <summary>By how many degrees more an arrow finds its way to somebody beside the line of sight.</summary>
    public double ShotCurves => Body.Curves;

    private double _vanishedUntil, _vanishedAt = double.NegativeInfinity;
    private bool _faded, _slipped;
    /// <summary>A skill of the body hides the player from every foe, until this time or their next blow.</summary>
    public bool Vanished => Time < _vanishedUntil;
    public double VanishedFor => Math.Max(0, _vanishedUntil - Time);
    private void Vanishes(double seconds, Func<RaceSkillDef, bool> by) { _vanishedUntil = Math.Max(_vanishedUntil, Time + seconds); if (Body.Skills.FirstOrDefault(by) is { } s) SkillStirred?.Invoke(s.Id); }
    /// <summary>Little health is left. Once a fight.</summary>
    private void Fades() { if (_faded || Mirrors || !InFight || Body.VanishesNow(HpShare) is not { } seconds) return; _faded = true; Vanishes(seconds, s => s.VanishesBelow is not null); }
    /// <summary>A foe has fallen.</summary>
    private void VanishesFrom() { if (Mirrors || Body.VanishesAfterKill(Time - _vanishedAt) is not { } seconds) return; _vanishedAt = Time; Vanishes(seconds, s => s.VanishesAfterKill is not null); }

    /// <summary>The fight ended because everyone in it had lost sight of the player and nobody struck afterwards. No one died by the player's hand.</summary>
    private void CountSlippedAway(IReadOnlyCollection<Foe> pack) { if (!Mirrors && _slipped && _result.Fled && _result.Killed.Count == 0 && pack.Any(f => f.Fights)) Life.Bump(FormDeeds.EscapesUnseen); }

    // ---- what it makes ----------------------------------------------------------------------------------

    /// <summary>A weapon that a Runelord forged comes with a rune, if its quality has a place for one: for blows, or for spells on a focus.</summary>
    private void ComesWithARune(Gear g, Recipe r)
    {
        var def = _c.Gear[g.Kind]; if (!Body.ForgesRunes || def.Slot != "weapon" || r.Craft != Crafting.Smithing && !def.Focus || Items.Slots(g) <= (g.In?.Runes.Count ?? 0)) return;
        if (_c.Imbuing.Runes.Kinds.Where(k => k.Value.Stat == (def.Focus ? Imbuing.Spells : Imbuing.Blows)).Select(k => k.Key).FirstOrDefault() is { } rune) { Imbued.Carve(_c, g, rune); CountRune(g, null); }
    }

    /// <summary>The wrecks this life has taken apart.</summary>
    public const string Wrecks = "wrecks";
    /// <summary>Whether the player can take this wreck apart: a Goblin, in peace, and each one once in a life.</summary>
    public bool MayBreakUp(string wreck) => AtPeace && !Stuck && Life.Belongings is not null && Body.Skills.Any(s => s.SalvagesMore > 0) && !Life.HasMet(Wrecks, wreck);
    /// <summary>Take a wreck apart. Null: not this one, or not now.</summary>
    public (Find Found, Find TooHeavy)? BreaksUp(string wreck)
    {
        if (Mirrors || !MayBreakUp(wreck)) return null; Life.AddDistinct(Wrecks, wreck); var found = new Find();
        foreach (var (id, count) in _c.RaceSkills.Wreck) { found.Add(id, count); CountSalvage(id, count); } return (found, Take(found));
    }

    // ---- pools ------------------------------------------------------------------------------------------------

    private readonly Dictionary<Foe, double> _pooled = [];
    /// <summary>Whether this is a pool that the player's body left.</summary>
    public bool IsPool(Patch p) => _c.RaceSkills.ById.GetValueOrDefault(p.Reaction) is { Leaves: not null };

    /// <summary>In a fight the body leaves acid where it goes. Whoever fights it and stands there is poisoned for as long as they do, however many pools lie there. It wakes nobody.</summary>
    private void LeavesPools()
    {
        if (Body.Leaves is not { } l) return; if (!InFight) { _patches.RemoveAll(IsPool); _pooled.Clear(); return; }
        var wide = l.Meters / 2; var me = Ground!.Me; static double Far((double X, double Y, double Z) a, Patch b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
        if (_patches.FindLast(IsPool) is not { } last || Far(me, last) >= wide) _patches.Add(new Patch(Body.Skills.First(s => s.Leaves == l).Id, me.X, me.Y, me.Z, Time + l.Seconds, l.Power));
        foreach (var foe in _patches.Where(IsPool).SelectMany(p => Near((p.X, p.Y, p.Z), wide)).Where(_foes.Contains).Distinct().ToList())
        {
            // One second's worth at a time, so it stops soon after they have left. Whoever suffers from something longer already gets nothing more.
            if (foe.Ailing?.Has(l.Status) == true) continue;
            if (_pooled.GetValueOrDefault(foe, double.NegativeInfinity) > Time - 1.5) (_ailing[foe] = foe.Ailing ??= new()).Begin(Status, l.Status, FoesTime, l.Power, length: 1, whose: _me); else Inflict(foe, l.Status, l.Power, seconds: 1);
            _pooled[foe] = Time;
        }
    }

    // ---- sickness ---------------------------------------------------------------------------------------------

    /// <summary>What a foe had when it fell passes to those near it, for the time it had left.</summary>
    private void Infects(Foe foe)
    {
        if (Mirrors || Ground is not { } ground || foe.Ailing is not { } had || Body.Skills.Select(s => s.Spreads).LastOrDefault(s => s is not null) is not { } spreads) return;
        var passes = had.Running.Where(r => r.Value.Left > 0 && spreads.Statuses.Contains(r.Key) && Did(r.Value)).Select(r => (r.Key, r.Value.Left, r.Value.Power, r.Value.Stacks)).ToList(); if (passes.Count == 0) return;
        foreach (var who in Near(ground.At(foe), spreads.Meters).Where(w => w != foe).ToList())
            foreach (var (id, left, power, stacks) in passes) if (who.Ailing?.Running.GetValueOrDefault(id) is not { } its || its.Left < left) Inflict(who, id, power * left, stacks, seconds: left);
    }

    private readonly HashSet<Foe> _infected = [];
    /// <summary>A foe has poison or rot from the player. Each counts once.</summary>
    private void CountInfected(Foe foe) { if (!Mirrors && Counts(foe) && foe.CalledBy is null && _infected.Add(foe)) Life.Bump(FormDeeds.FoesInfected); }

    // ---- spells that go back -------------------------------------------------------------------------------------

    private int _spellsHit;
    private readonly Dictionary<Foe, int> _sentBack = [];
    /// <summary>What comes is a spell, and no arrow, blade or breath.</summary>
    private static bool IsSpell(Foe foe, bool melee, bool breath) => !melee && !breath && foe.Def.Power != "will";

    /// <summary>A spell is about to hit. Every so many go back to whoever cast them, and with Refraction to others near them as well, and do nothing here.</summary>
    private bool SendsBack(Foe foe, double power, bool big)
    {
        if (Mirrors || Body.Mirrors(++_spellsHit, power, big) is not var (each, foes, meters)) return false;
        List<Foe> to = [foe]; if (foes > 1 && Ground is { } ground) to.AddRange(Near(ground.At(foe), meters).Where(f => f != foe).Take(foes - 1));
        var by = Body.Skills.First(s => s.MirrorsSpells is not null).Id; CountSentBack(foe); foreach (var who in to) { Join(who); Bursts(who, by, each); } return true;
    }

    /// <summary>A spell went back, or was parried in time. Three from one foe count, and only from one near the player's level.</summary>
    private void CountSentBack(Foe foe)
    {
        if (Mirrors || !Counts(foe) || foe.CalledBy is not null || !InEarnest(foe) || _sentBack.GetValueOrDefault(foe) is var had && had >= 3) return;
        _sentBack[foe] = had + 1; Life.Bump(FormDeeds.SpellsReflected); if (foe.Def.Tier is "champion" or "calamity") Life.Bump(FormDeeds.GreatSpellsReflected);
    }

    // ---- kept -------------------------------------------------------------------------------------------------------

    private void MoreRaceAfterFight() { _faded = _slipped = false; _patches.RemoveAll(IsPool); _pooled.Clear(); _infected.Clear(); _sentBack.Clear(); _spellsHit = 0; }

    private void KeepMoreRace(Keeper k)
    {
        _vanishedUntil = k.It(_vanishedUntil); _vanishedAt = k.It(_vanishedAt); _faded = k.It(_faded); _slipped = k.It(_slipped); _spellsHit = k.It(_spellsHit);
        k.All(_pooled, k.Who, k.It); k.All(_infected, k.Who); k.All(_sentBack, k.Who, k.It);
    }
}
