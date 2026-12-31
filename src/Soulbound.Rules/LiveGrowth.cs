namespace Soulbound.Rules;

/// <summary>
/// How a player's skills grow (main tab, "Skill growth"). They grow by themselves when a fight ends. A player chooses what sleeps, and says yes before a skill they press becomes one that works by itself. <see cref="SkillGrowth"/> has the rules.
/// </summary>
public sealed partial class LiveCombat
{
    public SkillGrowth Growth => new(Life, Life.Growth);

    /// <summary>A skill the player put to sleep. It isn't on the bar, does nothing by itself, and is in no other skill's way.</summary>
    public bool Asleep(string id) => Life.Growth.Asleep.Contains(id);

    /// <summary>Put a skill to sleep, or wake it. Only in peace.</summary>
    public bool Sleep(string id, bool sleeps) => sleeps ? Growth.Sleep(id, AtPeace) : Asleep(id) && Growth.Wake(id, AtPeace);

    /// <summary>What a skill grows into and what it still waits for, or null where it goes no further here.</summary>
    public NextStep? GrowsInto(string id) => Growth.Next(id) is { Waits: not Waits.NotBuilt } next ? next : null;

    /// <summary>Skills that can become one now. It never happens by itself, and what is used up can't be earned again in this life, so the player has to be told first.</summary>
    /// <param name="found">The skills that any life of this soul has had. Only the fusions among them are known.</param>
    public List<FusionOffer> CanFuse(IReadOnlySet<string> found) => Growth.Fusions(found).Where(o => o.Waits == Waits.Nothing).ToList();
    /// <summary>Two skills became one.</summary>
    public event Action<FusionOffer>? Fused;
    public bool Fuse(FusionOffer offer) { if (!Growth.Fuse(offer, AtPeace)) return false; Fused?.Invoke(offer); return true; }
    /// <summary>The player says yes to what a skill would become. Only in peace. Returns what it is now, or null if it wasn't ready.</summary>
    public string? Grow(string id) => Growth.Agree(id, AtPeace);

    /// <summary>How strong a spell is, against 1: opposed ones that are awake together weaken each other.</summary>
    public double StrengthOf(string id) => IsSpell(id) ? Growth.Strength(id) : 1;

    /// <summary>Whether a spell would be weakened by an opposed one that is awake, or is already. The Weaving page says so before one is taken up.</summary>
    public bool Clashing(string id)
    {
        if (Growth.Clashes().Exists(x => x.One.Contains(id) || x.Other.Contains(id))) return true;
        bool Of(string spell, string aspect) => _c.Skills[spell] is var s && (s.Aspect == aspect || s.Weave?.Aspects.Contains(aspect) == true);
        return !Life.Skills.ContainsKey(id) && _c.Magic.Conflicts.Exists(x => _c.Skills[id].System == x.System && !Growth.Works(x.LiftedBy) && Of(id, x.Between[0]) != Of(id, x.Between[1])
            && Life.Skills.Keys.Any(k => _c.Skills[k].System == x.System && Growth.Works(k) && Of(k, x.Between[0]) != Of(k, x.Between[1]) && Of(k, x.Between[0]) != Of(id, x.Between[0])));
    }

    // ---- the spells that others grow into -------------------------------------------------------

    /// <summary>What a cast of a grown spell does. Its numbers stand in general-skills.json. Null for every other skill.</summary>
    public SpellPlan? Grown(string id) => _c.GrownSpell(SkillOf(id));

    /// <summary>It bursts from its caster over everyone near: Light Flare, and what it grows into.</summary>
    public bool IsFlare(string id) => SkillOf(id) == LightFlare || Grown(id) is { Gives: 0, Skill: { Trail: null, Meters: 0, AreaMeters: > 0 } };
    /// <summary>It lies where its caster runs.</summary>
    public bool LeavesTrail(string id) => Grown(id)?.Skill.Trail is not null;

    /// <summary>What a hit of a spell does. On everyone in an area it has the share of its power that an area gets, and so has the reaction that it sets off.</summary>
    private HitPlan PlanOf(SkillDef spell) => Grown(spell.Id) is { } g ? g.Hit with { AtOnce = g.Each, Statuses = g.Statuses, Total = g.Hit.Total * (g.Skill.Everyone ? _c.RaceSkills.AreaShare : 1) } : SkillPlans.Of(_c, spell)!;

    /// <summary>What the caster's focus and the conflict of opposed spells make of a spell's power.</summary>
    private double PowerOfSpell(SkillDef spell, bool fromItem = false, bool heals = false) => fromItem ? 1 : (Outfit.FocusPower(Life, spell.Aspect) + (heals ? 0 : Imbuing.Adds(Life, Imbuing.Spells))) * StrengthOf(spell.Id) * Purer(spell);

    /// <summary>A picture of a spell that somebody else let go. It does nothing.</summary>
    public Bolt Seen(string id) => Loose(id, 0);

    /// <summary>How far a spell flies once it has left the hand.</summary>
    public double FliesFar(string id) => Loose(id, 1).Meters;
    private Bolt Loose(string id, double times) => new(_c.Skills[id]) { Times = times, Through = Grown(id)?.Skill.Through == true, AreaMeters = Grown(id)?.Skill.AreaMeters ?? 0, Meters = BoltReach(id) };
    /// <summary>How far such a bolt flies.</summary>
    public double BoltReach(string id) => Grown(id)?.Skill.Meters ?? Live.BoltMeters;

    /// <summary>A bolt with an area met no foe, but a wall or the end of its way. It bursts there. Returns whether it did.</summary>
    public bool BoltEnds(Bolt bolt, (double X, double Y, double Z) place)
    {
        if (Fallen || bolt.Landed || bolt.AreaMeters <= 0 || Ground is null) return false;
        bolt.Landed = true; if (GoesWide(_own)) return true;
        if (Spreads(bolt, place, PlanOf(bolt.Spell), PowerOfSpell(bolt.Spell, bolt.FromItem) * bolt.Times) > 0) { MagicDone(bolt.FromItem); Used(bolt.Spell.Id, bolt.FromItem); SpellWorked(bolt.Spell.Id, bolt.FromItem); }
        return true;
    }

    private int Spreads(Bolt bolt, (double X, double Y, double Z) place, HitPlan plan, double times)
    {
        var all = Near(place, bolt.AreaMeters).Where(f => !bolt.Met.Contains(f)).ToList();
        foreach (var foe in all) { bolt.Met.Add(foe); Join(foe); var damage = Deal(foe, plan.AtOnce * times * plan.Against(foe.Def.Tags), 0, physical: false); Burst?.Invoke(foe, bolt.Spell.Id, damage); SpellTouches(foe, plan, times, damage); }
        return all.Count;
    }

    // ---- a trail ----------------------------------------------------------------------------------

    private string? _trail;
    private double _trailUntil, _trailTimes;
    private (double X, double Y, double Z)? _trailAt;
    private HashSet<Foe> _trailMet = [];

    /// <summary>How long the player still leaves a trail behind.</summary>
    public double TrailSecondsLeft => _trail is null ? 0 : Math.Max(0, _trailUntil - Time);
    /// <summary>Whether this is a piece of a spell's trail, and not what a reaction left.</summary>
    public bool IsTrail(Patch p) => !_c.Magic.Reactions.Kinds.ContainsKey(p.Reaction) && !IsPool(p);

    /// <summary>For some seconds fire lies wherever the player goes. A second cast begins a new trail, and the old one goes out.</summary>
    private SkillUse LayTrail(string id, string? charge)
    {
        if (Stuck || Dodging || Time < _busyUntil) return SkillUse.Busy;
        if (charge is null && !CanPay(id)) return SkillUse.NotEnoughMotes; if (OathStopsWeave(id)) return SkillUse.Oath;
        LowerGuard(); if (charge is null) Pay(id); CurrentSwing = null; var times = Ends(id, charge); if (times <= 0 || Fallen) return SkillUse.CameApart; OathWeaves(id, charge is null);
        _busyUntil = Time + Live.CastSeconds; _trailFromItem = charge is not null; Used(id, _trailFromItem); _patches.RemoveAll(IsTrail);
        _trail = id; _trailUntil = Time + Grown(id)!.Skill.Trail!.Seconds; _trailTimes = times * PowerOfSpell(_c.Skills[id], _trailFromItem); _trailAt = null; _trailMet = [];
        return SkillUse.Started;
    }

    /// <summary>The next piece, once the player has gone far enough from the last one.</summary>
    private void DropTrail()
    {
        if (Fallen || TrailSecondsLeft <= 0) { _trail = null; return; }
        var at = Ground!.Me; if (_trailAt is { } last && Math.Sqrt((at.X - last.X) * (at.X - last.X) + (at.Y - last.Y) * (at.Y - last.Y) + (at.Z - last.Z) * (at.Z - last.Z)) < Live.TrailMeters) return;
        _trailAt = at; _patches.Add(new Patch(_trail!, at.X, at.Y, at.Z, Time + Grown(_trail!)!.Skill.Trail!.Seconds, _trailTimes, _trailMet));
    }

    /// <summary>Whoever steps into a trail suffers it once, however many pieces they cross.</summary>
    private void StepsIn(Patch p)
    {
        foreach (var foe in Near((p.X, p.Y, p.Z), Live.TrailMeters).Where(f => !p.Met.Contains(f)).ToList())
        {
            p.Met.Add(foe); Join(foe); DoesHarm(); MagicDone(_trailFromItem); if (p.Met.Count == 1) SpellWorked(p.Reaction, _trailFromItem); var plan = PlanOf(_c.Skills[p.Reaction]); var damage = 0.0;
            if (plan.AtOnce > 1e-9) { damage = Deal(foe, plan.AtOnce * p.Power * plan.Against(foe.Def.Tags), 0, physical: false); Burst?.Invoke(foe, p.Reaction, damage); }
            SpellTouches(foe, plan, p.Power, damage);
        }
    }
}
