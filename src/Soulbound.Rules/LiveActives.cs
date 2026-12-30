namespace Soulbound.Rules;

/// <summary>
/// The techniques of the catalog that a player uses by hand. general-skills.json says what each does, and most are made of the forms of Battle Will, so <see cref="FormOf"/> knows them and the rest works as for a built one.
/// What is their own is here: arrows that leave one after another, what a skill has to have in the hands, an end out of hiding, and War Cry.
/// </summary>
public sealed partial class LiveCombat
{
    private const string WarCry = "war_cry";

    /// <summary>An arrow of a skill. It leaves the bow, and then it lands.</summary>
    private sealed class SkillArrow { public string Id = ""; public Foe Foe = null!; public double At; public bool First, Flies; }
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
        if (s.Holding is null || s.Throws) return null;
        var plan = RaceSkills.Plan(_c, s); var shoots = s.Holding == "ranged"; var hits = Math.Max(1, s.Hits);
        return new(id, new TechniquePlan(Plain, plan.Cost, 0, plan.Each, plan.Each / hits, hits, 0) { Meters = shoots ? Math.Max(s.Meters, Range) : 0 }) { Statuses = plan.Statuses, Shoots = shoots };
    }
    /// <summary>A strike without an intent.</summary>
    private static readonly WillTechnique Plain = new() { Form = "strike" };

    /// <summary>What is missing in the hands for a skill, or null.</summary>
    public SkillUse? Lacks(string id) => !General.ById.TryGetValue(id, out var s) || GeneralPowers.Holds(s, Outfit.Unarmed(Life) || Life.Belongings is null ? "" : Weapon.Family, Outfit.Shield(Life) is not null) ? null : s.Holding == "shield" ? SkillUse.NoShield : SkillUse.NoBow;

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
                var far = MetersTo(a.Foe); var plan = FormOf(a.Id)?.Plan; if (a.First && CurrentTechnique?.Id != a.Id) { _arrows.Clear(); return; }
                if (a.First) CurrentTechnique!.Landed = true;
                if (plan is null || Helpless || !a.Foe.Alive || !Mirrors && Ground is { } g && !Near(g.Me, plan.Meters + Live.LaterHitSlack).Contains(a.Foe)) { _arrows.RemoveAt(i--); if (a.First) { _arrows.Clear(); return; } continue; }
                a.Flies = true; a.At = Time + far / Live.ArrowMetersPerSecond; ArrowLeft?.Invoke(a.Id, a.Foe); if (Mirrors) _arrows.RemoveAt(i--); continue;
            }
            _arrows.RemoveAt(i--); if (Mirrors || !a.Foe.Fights || FormOf(a.Id) is not { } form) continue;
            var damage = a.First ? Hit(form, a.Foe, true, 0, out var threw) : More(form, a.Foe, out threw); _result.Ranged = true; if (a.First) { LandedOnce(form, !a.Foe.Alive); WearWeapon(StrikeSeconds(a.Id)); }
            if (damage > 0) AlsoHit?.Invoke(a.Foe, a.Id, damage, threw);
        }
    }
    /// <summary>An arrow after the first. It builds no Will and sets nothing off.</summary>
    private double More(FormUse form, Foe foe, out double threw) { threw = 0; Join(foe); return GoesWide(_own) ? 0 : Deal(foe, form.Plan.PerHit, 0, blow: false, shot: true, skilled: Skilled); }

    // ---- what else a technique does to whom it hits ------------------------------------------------------

    /// <summary>Whether the blow now landing is the end of this one. Whoever sleeps suspects nothing.</summary>
    private bool Ends(string id, Foe foe) => General.ById.TryGetValue(id, out var s) && GeneralPowers.Ends(s, foe, Life.LifeLevel, _caught == foe || Ails(foe).Contains("sleep"));
    private void AlsoDoes(FormUse form, Foe foe) { foreach (var x in form.Statuses) if (foe.Fights) Inflict(foe, x.Status, x.Power, x.Stacks, seconds: x.Seconds); }

    // ---- cries -------------------------------------------------------------------------------------------

    /// <summary>Whether a skill is a cry: it hurts nobody, and is heard all around.</summary>
    public bool IsCry(string id) => id is BattleCry or WarCry;
    private GeneralSkillDef War => General.ById[WarCry];
    private double CryLasts(string id) => id == WarCry ? War.Rallies!.Seconds : Live.BattleCryLastsSeconds;

    /// <summary>Everyone who fights the player hears it. It never wakes anyone, and again renews it: no two cries add up.</summary>
    private void Cries(string id, IReadOnlyList<Foe> foes)
    {
        Lifts(id); var war = id == WarCry; var until = Time + CryLasts(id);
        foreach (var f in foes)
        {
            _shaken[f] = Math.Max(_shaken.GetValueOrDefault(f), until); f.ShakenUntil = Math.Max(f.ShakenUntil, FoesTime + CryLasts(id)); if (war) { _warShaken[f] = until; f.WarShakenUntil = Math.Max(f.WarShakenUntil, FoesTime + CryLasts(id)); }
            if (war && !Mirrors && GeneralSkills.Cows(War, f, Life.LifeLevel, true)) Inflict(f, War.Frightens!.Status, seconds: War.Frightens.Seconds);
        }
    }
    private void Lifts(string id) { if (id == WarCry) _warUntil = Math.Max(_warUntil, Time + CryLasts(id)); else _cryUntil = Math.Max(_cryUntil, Time + CryLasts(id)); }
    /// <summary>What the strongest cry that the player hears adds.</summary>
    private double CryDealt => Math.Max(_cryUntil > Time ? Live.BattleCryOwnDamage : 1, _warUntil > Time ? 1 + War.Rallies!.Deals : 1);

    private void KeepActives(Keeper k)
    {
        _warUntil = k.It(_warUntil);  k.All(_warShaken, k.Who, k.It); if (k.Loading) foreach (var (foe, until) in _warShaken) foe.WarShakenUntil = until;
        k.All(k.Loading ? _arrows : [.. _arrows.Where(a => a.Foe.CalledBy is null)], a => { a ??= new(); a.Id = k.Text(a.Id); a.Foe = k.Who(a.Foe); a.At = k.It(a.At); a.First = k.It(a.First); a.Flies = k.It(a.Flies); return a; });
    }
}

public static partial class TechniqueCards
{
    /// <summary>The same for a technique that is used by hand.</summary>
    private static Dictionary<string, double> ByHand(ContentSet c, GeneralSkillDef s) => new Dictionary<string, double>
    {
        ["meters"] = s.Rallies?.Meters ?? s.Meters, ["hits"] = s.Technique is { } t ? c.Will.Forms[t.Form].Hits : s.Hits, ["held"] = s.Effects.Select(e => e.Seconds ?? 0).DefaultIfEmpty(0).Max(), ["afraid"] = s.Frightens?.Seconds ?? 0, ["lasts"] = s.Rallies?.Seconds ?? 0,
        ["more"] = s.Rallies?.Deals ?? 0, ["softer"] = s.FoesDealLess, ["pierces"] = s.Technique?.Intents.Max(i => c.Will.Intents[i].IgnoresArmor) ?? 0,
    }.Where(n => n.Value > 0).ToDictionary();
}
