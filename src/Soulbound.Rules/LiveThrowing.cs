namespace Soulbound.Rules;

/// <summary>
/// Things thrown at foes: any material from the bag that was put on the belt to be thrown, by hand or with the skill Throwing. What is thrown lies where it lands and can be taken up again. Food and potions break.
/// </summary>
public sealed partial class LiveCombat
{
    public const string Throwing = "throwing";
    private string? _toThrow;
    private double _throwAgainAt = double.NegativeInfinity;

    /// <summary>Something that was thrown leaves the hand toward a foe. The caller shows it.</summary>
    public event Action<string, Foe>? ThingLeft;
    /// <summary>And there it came down, whole, by this foe. The caller lays it on the ground for whoever threw it.</summary>
    public event Action<string, Foe>? ThingLies;

    /// <summary>What lies on the belt to be thrown, or null.</summary>
    public string? ToThrow => _toThrow is { } id && Life.Belongings?.Goods.GetValueOrDefault(id) > 0 ? id : null;
    /// <summary>Whether something can be put there: anything that has no other use on the belt, and that no promise is about.</summary>
    public bool CanBeThrown(string id) => _c.Materials.TryGetValue(id, out var m) && m.Use is null or { Meal: not null } && Life.Belongings?.Goods.GetValueOrDefault(id) > 0 && !Promised(id);
    private bool Promised(string id) => Life.Quests.Held.Exists(q => Quests.Open(Life, q).Any(w => w.Material == id));
    /// <summary>Put something on the belt to be thrown, or nothing any more.</summary>
    public bool PutToThrow(string? id) { if (id is not null && !CanBeThrown(id)) return false; _toThrow = id; if (id is not null) _atHand = id; return true; }

    /// <summary>What the skill throws: what the belt has for it, or else the cheapest thing in the bag. Nobody throws away something rare by pressing a key.</summary>
    private string? Handy => ToThrow ?? Life.Belongings?.Goods.Keys.Where(id => CanBeThrown(id) && _c.Materials[id].Grade == "common").OrderBy(id => Outfit.Price(_c, _c.Materials[id])).ThenBy(id => id, StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Throw what is on the belt at a foe, without any skill.</summary>
    public ItemUse Toss(Foe? foe)
    {
        if (ToThrow is null) return ItemUse.NotHere; if (Stuck || Time < _busyUntil || Dodging || Deep) return ItemUse.NotNow; if (Time < _throwAgainAt) return ItemUse.NotYet;
        if (foe is not { Alive: true }) return ItemUse.NoNeed;
        DoesHarm(); StopGathering(); LowerGuard(); CurrentSwing = null; BeginBlow(); _busyUntil = Time + Live.TossSeconds; _throwAgainAt = Time + Live.TossAgainSeconds;
        _arrows.Add(new() { Id = "", Foe = foe, First = true, At = Time + Live.TossSeconds * Live.WaveLeavesAt }); return ItemUse.Done;
    }

    /// <summary>It leaves the hand now, if there still is something to throw.</summary>
    private bool LeavesHand(SkillArrow a)
    {
        if ((a.Id == "" ? ToThrow : Handy) is not { } thing) return false; Spend(Life.Belongings!, thing, 1); a.Thing = thing; ThingLeft?.Invoke(thing, a.Foe); return true;
    }

    private void ThingLands(SkillArrow a, FormUse? form)
    {
        var foe = a.Foe; var whole = _c.Materials[a.Thing!] is { Use: null } m && m.Grade != "food"; var damage = 0.0; var threw = 0.0;
        if (foe.Fights) { damage = form is null ? Tossed(foe) : Hit(form, foe, true, 0, out threw, a.With); if (form is not null) LandedOnce(form, foe, !foe.Alive); _result.Ranged = true; if (damage > 0) { CountThrow(foe); AlsoHit?.Invoke(foe, a.Id == "" ? Throwing : a.Id, damage, threw); } }
        if (whole) ThingLies?.Invoke(a.Thing!, foe);
    }
    private double Tossed(Foe foe) { Join(foe); return GoesWide(_own) ? 0 : Deal(foe, Live.TossPower, 1, blow: false, shot: true, plain: true); }

    /// <summary>At most three with the same foe count.</summary>
    private void CountThrow(Foe foe) { if (_thrownAt.GetValueOrDefault(foe) >= 3) return; _thrownAt[foe] = _thrownAt.GetValueOrDefault(foe) + 1; Life.Bump(LiveCounters.ThingsThrown); }
    private readonly Dictionary<Foe, int> _thrownAt = [];
}
