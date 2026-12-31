namespace Soulbound.Rules;

// Birthrights tab, "Weaving and aether". A spirit has no Core, so Leyline Child and Hollow Core do nothing for it (BirthrightDef.NothingFor). What takes motes from a price takes as much from the Resonance it pays with.
public sealed partial class GiftPowers
{
    // ---- Mote Sight ------------------------------------------------------------------------------------------

    /// <summary>Whether it sees the magic that someone or something carries this far off, as <see cref="GeneralPowers.SeesMagic"/>. Mote Sight sees farther beside a skill that sees magic too.</summary>
    public bool SeesMagic(double meters) => skills.SeesMagic(meters) || Is("mote_sight") && meters <= Sight;
    private double Sight => V(skills.SeesMagic(0) ? "withSense" : "meters");
    /// <summary>Whether it sees how dense the aether is.</summary>
    public bool SeesDensity => skills.SeesDensity || Is("mote_sight");
    /// <summary>Whether it sees the aspect of a weave that is still forming this far off.</summary>
    public bool ReadsSpells(double meters) => skills.ReadsSpells || Woke("mote_sight") && meters <= Sight;

    // ---- Thrifty Weave and Fault Line --------------------------------------------------------------------------

    /// <summary>Whether a weave is one of the small ones that Thrifty Weave helps. Its deed asks for fights won with nothing else.</summary>
    public bool Small(Weave w) => Is("thrifty_weave") && w.Cost <= V("upTo");
    /// <summary>What a spell costs it, as <see cref="GeneralPowers.Motes"/>. The limits of prices hold for Thrifty Weave too.</summary>
    public double Motes(Weave w, string? last = null, double since = 0, RaceMoment at = default)
    {
        var usual = skills.Motes(w.Cost, w.Aspects, last, since, at); return Small(w) ? Math.Min(usual, _c.GeneralSkills.Caps.Price(w.Cost, (usual - V("less")) / w.Cost)) : usual;
    }
    /// <summary>How well a weave holds in its hands. Thrifty Weave, awakened, steadies small ones. With Fault Line the opposed pair of a fracture costs no stability, if it is its own pair. The magic rank for fractures is still needed.</summary>
    /// <param name="more">What armor and skills add or take.</param>
    public double StabilityOf(Weave w, double more = 0) => _c.Magic.StabilityOf(w, more + Steadied(w));
    /// <summary>What the birthright adds to the stability of a weave, before anything else is counted.</summary>
    public double Steadied(Weave w)
    {
        var more = 0.0; if (gift.Record.Awakened && Small(w)) more += Strong("stability");
        if (Is("fault_line") && _c.Magic.Mix(w).Mixing == Mixing.Fracture && w.Aspects.Any(gift.Record.Faults.Contains)) more += w.OpposedPairs * _c.Magic.Stability.PerOpposedPair;
        return more;
    }

    /// <summary>One aspect of each pair that Fault Line can have. Never light and dark.</summary>
    public static readonly IReadOnlyList<string> FaultLines = ["fire", "earth", "life"];
    /// <summary>The soul rolls the pair, once at birth. Returns one aspect of it, or null.</summary>
    public string? RollsFault(Random rng) { if (!Is("fault_line") || gift.Record.Faults.Count > 0) return null; gift.Record.Faults.Add(FaultLines[rng.Next(FaultLines.Count)]); return gift.Record.Faults[0]; }
    /// <summary>Awakened, the player chooses a second pair by one of its aspects, for good.</summary>
    public bool ChoosesFault(string aspect)
    {
        var f = gift.Record.Faults; var pair = FaultLines.FirstOrDefault(a => a == aspect || Weave.OppositeOf(a) == aspect); if (!Woke("fault_line") || pair is null || f.Count != 1 || f.Contains(pair)) return false; f.Add(pair); return true;
    }

    // ---- Leyline Child -------------------------------------------------------------------------------------------

    /// <summary>How far it is to the nearest leyline, in meters. Those of the Underdeep run below, and only there. Infinite where there is none.</summary>
    public static double LeylineMeters(WorldGround ground, double x, double z)
    {
        var deep = ground.IsDeep(z); z = ground.Flat(z); var below = ground.World.Lands.Where(l => l.Below).Select(l => l.Id).ToHashSet(); var least = double.PositiveInfinity;
        foreach (var line in ground.World.Leylines.Where(l => below.Contains(l.Land) == deep))
        {
            var (ax, az) = ground.Middle(line.From); var (bx, bz) = ground.Middle(line.To); double dx = bx - ax, dz = bz - az, all = dx * dx + dz * dz; var t = all <= 0 ? 0 : Math.Clamp(((x - ax) * dx + (z - az) * dz) / all, 0, 1);
            double gx = ax + t * dx - x, gz = az + t * dz - z; least = Math.Min(least, Math.Sqrt(gx * gx + gz * gz));
        }
        return least;
    }
    /// <summary>Whether it stands on a leyline as far as Leyline Child cares.</summary>
    public bool OnLeyline(double meters) => Is("leyline_child") && meters <= V("withinMeters");
    /// <summary>How fast its motes come back, as <see cref="GeneralPowers.Flow"/>. With a Hollow Core they never do.</summary>
    public double Flow(double leylineMeters = double.PositiveInfinity) => Hollow ? 0 : skills.Flow * (OnLeyline(leylineMeters) ? V("flow") : 1);
    /// <summary>Whether its map shows this leyline: all of the land it is in.</summary>
    public bool Shows(Leyline line, string land) => Is("leyline_child") && line.Land == land;
    /// <summary>The leylines that its map shows while it stands here, each from one end to the other. Those of the Underdeep lie where the Underdeep does.</summary>
    public IReadOnlyList<((double X, double Z) From, (double X, double Z) To)> Leylines(WorldGround ground, double x, double z)
    {
        if (!Is("leyline_child")) return []; var land = ground.LandAt(x, z); var down = z - ground.Flat(z); (double, double) End(MapSpot at) { var (ax, az) = ground.Middle(at); return (ax, az + down); }
        return [.. ground.World.Leylines.Where(l => Shows(l, land)).Select(l => (End(l.From), End(l.To)))];
    }
    /// <summary>Awakened, once a day and never in a fight, the leyline fills its whole Core.</summary>
    public bool Refills(double leylineMeters, bool inFight) => Woke("leyline_child") && !inFight && OnLeyline(leylineMeters) && Uses();

    // ---- Backlash Ward -------------------------------------------------------------------------------------------

    /// <summary>What becomes of its cast. With Backlash Ward every one that goes wrong only fizzles, and the stronger spell of an overload is lost with it.</summary>
    public CastEnd Ends(CastEnd end) => Is("backlash_ward") && end != CastEnd.Clean ? CastEnd.Fizzle : end;
    /// <summary>The motes that come back of a cast that ended so, of those it was paid with.</summary>
    public double GivesBack(CastEnd end, double paid) => Woke("backlash_ward") && end == CastEnd.Fizzle ? paid * Strong("back") : 0;

    // ---- Spell Thief ---------------------------------------------------------------------------------------------

    /// <summary>What the magic of a creature is taken for, which has no weave of its own: a plain bolt.</summary>
    public const string CreaturesBolt = "bolt";
    private string? _struckBy; private double _struckUntil;

    /// <summary>The weave of a spell that can be taken: general magic below the Mythic tier. Never a birthright, a race skill or a Soul skill.</summary>
    private (Weave Weave, string Tier)? Takes(string spell)
    {
        if (spell == CreaturesBolt) return (new Weave { Core = [new() { Aspect = "fire", Count = (int)V("boltMotes"), Energy = (int)V("boltEnergy") }], Shape = "bolt" }, "basic");
        var (weave, tier) = _c.GeneralSkills.ById.TryGetValue(spell, out var g) ? (g.Weave, g.Tier) : _c.Skills.TryGetValue(spell, out var s) && s.System == "magic" && s.Unlock?.Any(u => u.Race is not null) != true ? (s.Weave, s.Tier) : (null, "");
        return weave is not null && tier is "basic" or "advanced" or "unique" ? (weave!, tier) : null;
    }
    /// <summary>A spell has hit it. Whether Spell Thief can give that back now.</summary>
    /// <param name="spell">The id of a skill, or <see cref="CreaturesBolt"/>.</param>
    public bool StruckBy(string spell, double now) { if (!Is("spell_thief") || Takes(spell) is null) return false; (_struckBy, _struckUntil) = (spell, now + V("seconds")); return true; }
    /// <summary>Awakened, it keeps the spell that has just hit it until the in-game day is over. One at a time: another one takes its place.</summary>
    public bool KeepsStolen(double now) { if (!Woke("spell_thief") || _struckBy is null || now >= _struckUntil) return false; (gift.Record.Stolen, gift.Record.StolenOn) = (_struckBy, gift.Today); _struckBy = null; return true; }

    /// <summary>For how long the spell that has just hit it can still be given back.</summary>
    public double StolenLeft(double now) => _struckBy is null ? 0 : Math.Max(0, _struckUntil - now);
    /// <summary>What a saved fight keeps of these.</summary>
    internal void KeepMagic(Keeper k) { _struckBy = k.It(_struckBy); _struckUntil = k.It(_struckUntil); k.All(_drawn, d => (k.It(d.X), k.It(d.Z), k.It(d.Motes), k.It(d.At))); }

    /// <summary>The aspects that it can weave: those of the spells it knows or is learning.</summary>
    public IReadOnlySet<string> Aspects => life.Skills.Keys.Append(life.Learning ?? "").Select(id => _c.Skills.GetValueOrDefault(id)?.Weave).Concat(skills.Skills.Select(s => s.Weave)).OfType<Weave>().SelectMany(w => w.Aspects).ToHashSet();
    /// <summary>
    /// The stolen spell in one of its own aspects, or null if it can't: the same shape and the same motes, without what the stolen aspect did beside. Its caster pays for it and gives it their own strength. It takes the magic rank that such a spell always takes.
    /// </summary>
    /// <param name="kept">The one it has kept, not the one that has just hit it.</param>
    public Weave? Stolen(string aspect, double now, bool kept = false)
    {
        var spell = !Is("spell_thief") ? null : kept ? gift.Record.StolenOn == gift.Today ? gift.Record.Stolen : null : now < _struckUntil ? _struckBy : null;
        if (spell is null || Takes(spell) is not var (from, tier) || !Aspects.Contains(aspect)) return null;
        var weave = new Weave { Core = [.. from.Core.Select(p => new WeavePart { Aspect = aspect, Count = p.Count, Energy = p.Energy })], Shape = from.Shape, Modifiers = from.Modifiers, Burn = aspect == "fire" ? from.Burn : 0 };
        return LifeEngine.Rank(life, "magic") >= Math.Max(_c.Magic.RankToWeave(weave), _c.Magic.RankForTier(tier)) ? weave : null;
    }
    /// <summary>It casts the stolen spell. That works once, also if the cast goes wrong.</summary>
    public Weave? Recasts(string aspect, double now, bool kept = false) { var weave = Stolen(aspect, now, kept); if (weave is null) return null; if (kept) gift.Record.Stolen = null; else _struckBy = null; return weave; }

    // ---- Hollow Core ---------------------------------------------------------------------------------------------

    private readonly List<(double X, double Z, double Motes, double At)> _drawn = [];

    /// <summary>Its Core holds no motes. None flow into it, and neither items that hold motes nor a mana draught do anything for it. It pays with those <see cref="Around"/> it.</summary>
    public bool Hollow => Is("hollow_core");
    /// <summary>The motes it can draw where it stands: a part of the Core it would have, as dense as the aether is there, less what it has drawn nearby within the last minute.</summary>
    /// <param name="core">The motes that its Core would hold.</param>
    /// <param name="density">That of the aspect it wants to cast.</param>
    public double Around(double x, double z, double core, double density, double now) => Hollow ? Math.Max(0, V("share") * core * density - Thinned(x, z, now).Sum(d => d.Motes)) : 0;
    private IEnumerable<(double X, double Z, double Motes, double At)> Thinned(double x, double z, double now) => _drawn.Where(d => now < d.At + V("backSeconds") && (d.X - x) * (d.X - x) + (d.Z - z) * (d.Z - z) <= V("meters") * V("meters"));
    /// <summary>So many motes were drawn out of this place.</summary>
    internal void Drew(double motes, double x, double z, double now) { _drawn.RemoveAll(d => now >= d.At + V("backSeconds")); _drawn.Add((x, z, motes, now)); }
    /// <summary>It draws the motes for a cast out of the place. Whether there were enough.</summary>
    public bool Draws(double motes, double x, double z, double core, double density, double now)
    {
        if (!Hollow || Around(x, z, core, density, now) < motes - 1e-9) return false; _drawn.RemoveAll(d => now >= d.At + V("backSeconds")); _drawn.Add((x, z, motes, now)); return true;
    }
    /// <summary>Whether it has drawn motes near this place within the last minute.</summary>
    public bool IsThinned(double x, double z, double now) => Hollow && Thinned(x, z, now).Any();
    /// <summary>What a foe's spell is worth that is cast here. Awakened, a place that it has thinned makes it weaker.</summary>
    public double FoesCastAt(double x, double z, double now) => Woke("hollow_core") && Thinned(x, z, now).Any() ? 1 - Strong("weaker") : 1;
}
