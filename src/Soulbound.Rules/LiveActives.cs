namespace Soulbound.Rules;

/// <summary>
/// The techniques of the catalog that a player uses by hand. general-skills.json says what each does, and most are made of the forms of Battle Will, so <see cref="FormOf"/> knows them and the rest works as for a built one.
/// What is their own is here: arrows that leave one after another, what a skill has to have in the hands, an end out of hiding, and War Cry.
/// </summary>
public sealed partial class LiveCombat
{
    private const string WarCry = "war_cry", Taunt = "taunt", PerfectParry = "perfect_parry";

    /// <summary>An arrow of a skill. It leaves the bow, and then it lands.</summary>
    private sealed class SkillArrow { public string Id = ""; public Foe Foe = null!; public double At; public bool First, Flies; public string? Thing; public Bound With = Bound.Alone; }
    private readonly List<SkillArrow> _arrows = [];
    private double _warUntil = double.NegativeInfinity;
    private readonly Dictionary<Foe, double> _warShaken = [];

    /// <summary>An arrow of a skill leaves the bow toward a foe. The caller shows it: when it lands, the rules know.</summary>
    public event Action<string, Foe>? ArrowLeft;

    /// <summary>A technique of the catalog. Null for every other skill, and for one that works by itself.</summary>
    private FormUse? Catalog(string id)
    {
        if (!General.ById.TryGetValue(id, out var s) || s.Kind != "active" || s.Returns) return null;
        if (s.Technique is { } made) return new(id, GeneralSkills.Technique(_c, s, FamilyFor(made), Powers.FavorsAll(WillFamily))!, s.Around);
        if (s.Holding is null && !s.Throws) return null;
        var plan = RaceSkills.Plan(_c, s); var shoots = s.Holding == "ranged"; var hits = Math.Max(1, s.Hits);
        return new(id, new TechniquePlan(Plain, plan.Cost, 0, plan.Each, plan.Each / hits, hits, 0) { Meters = shoots ? Math.Max(s.Meters, Range) : s.Meters }) { Statuses = plan.Statuses, Shoots = shoots || s.Throws, Throws = s.Throws };
    }
    /// <summary>A strike without an intent.</summary>
    private static readonly WillTechnique Plain = new() { Form = "strike" };

    /// <summary>What is missing in the hands for a skill, or null.</summary>
    public SkillUse? Lacks(string id) => id == Throwing && Handy is null ? SkillUse.NothingToThrow : !General.ById.TryGetValue(id, out var s) || GeneralPowers.Holds(s, Outfit.Unarmed(Life) || Life.Belongings is null ? "" : Weapon.Family, Outfit.Shield(Life) is not null) ? null : s.Holding == "shield" ? SkillUse.NoShield : SkillUse.NoBow;

    /// <summary>A blow met the shield. One of somebody far below this life teaches nothing.</summary>
    private void OnShield(Foe foe) { if (!Mirrors && Outfit.Shield(Life) is not null && InEarnest(foe)) Life.Bump(LiveCounters.BlocksWithShield); }

    // ---- arrows ------------------------------------------------------------------------------------------

    private void Draws(FormUse form, Foe foe, double seconds) { for (var i = 0; i < form.Plan.Hits; i++) _arrows.Add(new() { Id = form.Id, Foe = foe, First = i == 0, At = Time + seconds * Live.WaveLeavesAt + i * Live.ArrowsApartSeconds }); }

    private void ArrowsFly()
    {
        for (var i = 0; i < _arrows.Count; i++)
        {
            var a = _arrows[i]; if (Time < a.At) continue;
            if (!a.Flies)
            {
                // What breaks off the draw keeps the first arrow on the string, and all that would follow. No arrow goes through a wall.
                var far = MetersTo(a.Foe); var plain = a.Id == ""; var meters = plain ? Live.TossMeters : FormOf(a.Id)?.Plan.Meters; if (!plain && a.First && CurrentTechnique?.Id != a.Id) { _arrows.Clear(); return; }
                if (!plain && a.First) CurrentTechnique!.Landed = true;
                if (meters is null || Helpless || !a.Foe.Alive || !Mirrors && Ground is { } g && !Near(g.Me, meters.Value + Live.LaterHitSlack).Contains(a.Foe)) { _arrows.RemoveAt(i--); if (a.First) { _arrows.Clear(); return; } continue; }
                var thrown = plain || FormOf(a.Id)!.Throws; if (thrown && !LeavesHand(a)) { _arrows.RemoveAt(i--); continue; }
                if (!plain && a.First && !Mirrors) { var with = Binds(a.Id, FormOf(a.Id)!.Plan.Power); if (Fallen) { _arrows.Clear(); return; } foreach (var one in _arrows.Where(o => o.Id == a.Id && !o.Flies)) one.With = with; }   // the spell is let go with the first, and rides on all of them
                a.Flies = true; a.At = Time + far / (thrown ? Live.ThrownMetersPerSecond : Live.ArrowMetersPerSecond); if (!thrown) ArrowLeft?.Invoke(a.Id, a.Foe); if (Mirrors) _arrows.RemoveAt(i--); continue;
            }
            _arrows.RemoveAt(i--); if (a.Thing is not null) { ThingLands(a, a.Id == "" ? null : FormOf(a.Id)); continue; }
            if (Mirrors || !a.Foe.Fights || FormOf(a.Id) is not { } form) continue;
            var damage = a.First ? Hit(form, a.Foe, true, 0, out var threw, a.With) : More(form, a.Foe, a.With, out threw); _result.Ranged = true; if (a.First) { LandedOnce(form, a.Foe, !a.Foe.Alive); WearWeapon(StrikeSeconds(a.Id)); }
            if (damage > 0) AlsoHit?.Invoke(a.Foe, a.Id, damage, threw);
        }
    }
    /// <summary>An arrow after the first. It builds no Will and sets nothing off.</summary>
    private double More(FormUse form, Foe foe, Bound with, out double threw) { threw = 0; Join(foe); return GoesWide(_own) ? 0 : Deal(foe, form.Plan.PerHit * with.Scale, 0, blow: false, shot: true, skilled: Skilled) + SpellLands(foe, with, form.Plan.PerHit / form.Plan.Power, false); }

    // ---- what else a technique does to whom it hits ------------------------------------------------------

    /// <summary>Whether the blow now landing is the end of this one. Whoever sleeps suspects nothing.</summary>
    private bool Ends(string id, Foe foe) => General.ById.TryGetValue(id, out var s) && GeneralPowers.Ends(s, foe, Life.LifeLevel, _caught == foe || Ails(foe).Contains("sleep"));
    private void AlsoDoes(FormUse form, Foe foe) { foreach (var x in form.Statuses) if (foe.Fights) Inflict(foe, x.Status, x.Power, x.Stacks, seconds: x.Seconds); }

    // ---- cries -------------------------------------------------------------------------------------------

    /// <summary>Whether a skill is a cry: it hurts nobody, and is heard all around.</summary>
    public bool IsCry(string id) => id is BattleCry or WarCry or Taunt;
    private GeneralSkillDef War => General.ById[WarCry];
    private double CryLasts(string id) => id == WarCry ? War.Rallies!.Seconds : Live.BattleCryLastsSeconds;

    // ---- drawing foes ------------------------------------------------------------------------------------

    private RaceTaunt Taunting => General.ById[Taunt].Taunts!;
    private readonly Dictionary<Foe, double> _taunted = [];
    /// <summary>Whether a foe has to go for this player now.</summary>
    public bool Taunts(Foe foe) => !Fallen && _taunted.TryGetValue(foe, out var until) && until > Time;
    /// <summary>Whether a taunt would do anything to it. The same one can't be taunted again for a while, by anybody.</summary>
    private bool Tauntable(Foe foe) => foe.TauntedUntil <= FoesTime && GeneralSkills.Hears(foe, Taunting.Tiers, true);
    private void Draws(IReadOnlyList<Foe> foes) { foreach (var f in foes) { _taunted[f] = Time + Taunting.Seconds; f.TauntedUntil = FoesTime + Live.TauntAgainSeconds; } }

    private readonly Dictionary<Foe, double> _onAlly = [], _struckAt = [];
    private readonly Dictionary<Foe, int> _drawnOff = [], _hitRunning = [];
    /// <summary>
    /// A creature near the player begins a blow, at them or at somebody else: another player, a beast, a guard, somebody who is brought along. One that was at an ally, was struck by the player and now comes for them was drawn off.
    /// </summary>
    public void AimsAt(Foe foe, bool me)
    {
        if (Mirrors || Fallen) return;
        if (!me) { if (_onAlly.Count > 40) foreach (var old in _onAlly.Where(o => o.Value < Time - 60).Select(o => o.Key).ToList()) _onAlly.Remove(old); _onAlly[foe] = Time; return; }
        if (!_onAlly.Remove(foe, out var since) || !_struckAt.TryGetValue(foe, out var struck) || struck <= since || Time - struck > Live.DrawnOffSeconds || _drawnOff.GetValueOrDefault(foe) >= 2) return;
        _drawnOff[foe] = _drawnOff.GetValueOrDefault(foe) + 1; Life.Bump(LiveCounters.AttacksDrawn);
    }
    /// <summary>A blow or a spell of the player's own met a foe. Three on one that runs count.</summary>
    private void Met(Foe foe)
    {
        _struckAt[foe] = Time; if (Mirrors || !foe.Running || _hitRunning.GetValueOrDefault(foe) >= 3) return;
        _hitRunning[foe] = _hitRunning.GetValueOrDefault(foe) + 1; Life.Bump(LiveCounters.HitsOnFleeing);
    }

    // ---- Perfect Parry and Fortress ----------------------------------------------------------------------

    /// <summary>What a parry in time sends back of a blade, for the Will it costs. It sets nothing off and builds no Will.</summary>
    private void GoesBack(Foe foe, bool big)
    {
        var whole = Formulas.Damage(Spec.Combat, PowerOf(foe), foe.Lf, 0) * (1 + foe.HitsMore); var before = foe.Hp;
        if (Vows.Any && Vows.Against(OathAct.Technique).Count > 0) return;   // it costs Will, and an oath against that keeps it down
        if (Powers.Parries(whole, !big, WillFamily, Will, LifeEngine.Derive(Life).AttackScalar) is not { } back || JustGaveUp(foe) || OthersDecide(foe) || foe.OutOfReach) return;
        Will -= back.Will; foe.Hp -= back.Damage; Remembers(foe); Wake(foe); _result.PlayerDamage += back.Damage; _result.TotalDamage += back.Damage; if (!foe.Alive) { _result.Killed.Add(foe); OathKills(foe, false); CountUndead(foe); }
        NearlyBeaten(foe, before); Wrong(foe, false); CountUse(PerfectParry, !foe.Alive); LifeEngine.Touch(Life, PerfectParry); AlsoHit?.Invoke(foe, PerfectParry, back.Damage, 0);
    }

    /// <summary>The stance that nothing moves, not even who stands in it.</summary>
    public bool Planted => _stance is { } id && General.ById.TryGetValue(id, out var s) && s.Immovable;
    /// <summary>Nothing pushes the body back.</summary>
    public bool StandsFast => Evolution.StandsFast(Life) || Planted;
    /// <summary>A dodge or a jump ends a stance that holds the feet.</summary>
    public void Unplant() { if (Planted) LeaveStance(); }

    private void DrawsAfterFight() { _taunted.Clear(); _onAlly.Clear(); _struckAt.Clear(); _drawnOff.Clear(); _hitRunning.Clear(); _thrownAt.Clear(); }

    /// <summary>Everyone who fights the player hears it. It never wakes anyone, and again renews it: no two cries add up.</summary>
    private void Cries(string id, IReadOnlyList<Foe> foes)
    {
        if (id == Taunt) { Draws(foes); return; }
        Lifts(id); var war = id == WarCry; var until = Time + CryLasts(id);
        foreach (var f in foes)
        {
            _shaken[f] = Math.Max(_shaken.GetValueOrDefault(f), until); f.ShakenUntil = Math.Max(f.ShakenUntil, FoesTime + CryLasts(id)); if (war) { _warShaken[f] = until; f.WarShakenUntil = Math.Max(f.WarShakenUntil, FoesTime + CryLasts(id)); }
            if (war && !Mirrors && GeneralSkills.Cows(War, f, Life.LifeLevel, true)) Inflict(f, War.Frightens!.Status, seconds: War.Frightens.Seconds);
        }
    }
    private void Lifts(string id, double given = 0) { var until = Time + Gifts.Keeps(CryLasts(id), given); if (id == WarCry) _warUntil = Math.Max(_warUntil, until); else _cryUntil = Math.Max(_cryUntil, until); }
    /// <summary>Whether a cry also reaches those who aren't fighting yet, and would.</summary>
    public static bool Provokes(string id) => id == Taunt;
    /// <summary>What the strongest cry that the player hears adds.</summary>
    private double CryDealt => Math.Max(_cryUntil > Time ? Live.BattleCryOwnDamage : 1, _warUntil > Time ? 1 + War.Rallies!.Deals : 1);

    private void KeepActives(Keeper k)
    {
        _warUntil = k.It(_warUntil);  k.All(_warShaken, k.Who, k.It); if (k.Loading) foreach (var (foe, until) in _warShaken) foe.WarShakenUntil = until;
        k.All(k.Loading ? _arrows : [.. _arrows.Where(a => a.Foe.CalledBy is null)], a => { a ??= new(); a.Id = k.Text(a.Id); a.Foe = k.Who(a.Foe); a.At = k.It(a.At); a.First = k.It(a.First); a.Flies = k.It(a.Flies); a.Thing = k.It(a.Thing); a.With = Keep(k, a.With); return a; });
        _toThrow = k.It(_toThrow); _throwAgainAt = k.It(_throwAgainAt); k.All(_taunted, k.Who, k.It); if (k.Loading) foreach (var (foe, until) in _taunted) foe.TauntedUntil = until + Live.TauntAgainSeconds - Taunting.Seconds;
        k.All(_onAlly, k.Who, k.It); k.All(_struckAt, k.Who, k.It); k.All(_drawnOff, k.Who, k.It); k.All(_hitRunning, k.Who, k.It); k.All(_thrownAt, k.Who, k.It);
    }
}

public static partial class TechniqueCards
{
    /// <summary>The same for a technique that is used by hand.</summary>
    private static Dictionary<string, double> ByHand(ContentSet c, GeneralSkillDef s) => new Dictionary<string, double>
    {
        ["meters"] = s.Rallies?.Meters ?? s.Taunts?.Meters ?? s.Dash?.Meters ?? s.Steps?.Meters ?? s.Meters, ["glides"] = s.Dash?.GlideSeconds ?? 0, ["forward"] = s.Dash?.Glides.Forward ?? 0, ["down"] = s.Dash?.Glides.Down ?? 0, ["hits"] = s.Technique is { } t ? c.Will.Forms[t.Form].Hits : s.Hits, ["held"] = s.Taunts?.Seconds ?? s.Effects.Select(e => e.Seconds ?? 0).DefaultIfEmpty(0).Max(), ["price"] = GeneralSkills.Technique(c, s, "") is { } p ? Math.Max(p.Will, p.WillPerSecond) : s.Costs, ["wards"] = GeneralSkills.Technique(c, s, "")?.Wards ?? 0, ["afraid"] = s.Frightens?.Seconds ?? 0, ["lasts"] = s.Rallies?.Seconds ?? 0,
        ["more"] = s.Rallies?.Deals ?? 0, ["softer"] = s.FoesDealLess, ["pierces"] = s.Technique?.Intents.Max(i => c.Will.Intents[i].IgnoresArmor) ?? 0,
    }.Where(n => n.Value > 0).ToDictionary();
}
