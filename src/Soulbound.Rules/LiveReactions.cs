namespace Soulbound.Rules;

/// <summary>Where creatures stand. The rules never measure a distance themselves: the game, or a server's region, answers here.</summary>
public interface IWhereabouts
{
    /// <summary>Where the player stands.</summary>
    (double X, double Y, double Z) Me { get; }
    (double X, double Y, double Z) At(Foe foe);
    /// <summary>The creatures within so many meters of a place that the player's magic may reach, the nearest first: whoever fights the player already or would attack them on sight. Never calm animals, townspeople, companions, or someone who gave up.</summary>
    IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters);
}

/// <summary>What a reaction or a spell leaves in place: ground that burns whoever steps in once and slows them for as long as they stand there, or a cloud that hides the player from them.</summary>
public sealed class Patch(string reaction, double x, double y, double z, double until, double power, HashSet<Foe>? met = null)
{
    /// <summary>The reaction it comes from, or the spell whose trail it is a piece of.</summary>
    public string Reaction => reaction;
    public double X => x;
    public double Y => y;
    public double Z => z;
    public double Until => until;
    /// <summary>That of the hit that set it off.</summary>
    public double Power => power;
    /// <summary>Who was in it already. All pieces of one trail share this.</summary>
    internal HashSet<Foe> Met { get; } = met ?? [];
}

/// <summary>
/// Aspect marks and reactions in a played fight (Skill Interactions tab). The mark belongs to the creature, so spells of two players work together. <see cref="Marks"/> knows when a reaction comes about, magic.json what each does.
/// </summary>
public sealed partial class LiveCombat
{
    private readonly List<Patch> _patches = [];
    private readonly Marks _myMarks = new();

    /// <summary>Where creatures stand. Without it a reaction reaches only the creature that was hit.</summary>
    public IWhereabouts? Ground { get; set; }
    /// <summary>A reaction came about on a foe, or on the player when the foe is null.</summary>
    public event Action<Foe?, string>? Reacted;
    /// <summary>A reaction hurt a foe at once.</summary>
    public event Action<Foe, string, double>? Burst;
    /// <summary>A cloud hides the player from a foe for so many seconds. Among several players it hides them all, and the region sees to that.</summary>
    public event Action<Foe, double>? Clouded;
    /// <summary>The ground that reactions still hold.</summary>
    public IReadOnlyList<Patch> Patches => _patches;

    /// <summary>The aspect that marks a creature now, or null. What else can be done with it: <see cref="ReactionRules.Between"/>.</summary>
    public string? MarkOn(Foe foe) => foe.Marks?.Now(FoesTime);
    /// <summary>How much of that mark's time is left, from 1 down to 0.</summary>
    public double MarkLeft(Foe foe) => Math.Clamp((foe.Marks?.Left(FoesTime) ?? 0) / _c.Magic.Reactions.MarkSeconds, 0, 1);
    public string? MarkOnMe => _myMarks.Now(Time);

    /// <summary>A spell's hit has landed: do what its data says besides the damage, then let its aspect meet the mark that is there.</summary>
    /// <param name="times">What the caster's things and an overload make of its power.</param>
    private void SpellTouches(Foe foe, HitPlan plan, double times, double damage)
    {
        if (foe.Fights) foreach (var s in plan.Statuses) Inflict(foe, s.Status, s.Power * times, s.Stacks, seconds: s.Seconds);
        if (plan.Drains > 0) Heal(damage * plan.Drains);
        if (plan.Jumps > 0 && Ground is { } ground)
        {
            var struck = new HashSet<Foe> { foe }; var from = foe;
            for (var i = 0; i < plan.Jumps && Near(ground.At(from), plan.JumpMeters).FirstOrDefault(f => !struck.Contains(f)) is { } next; i++)
            { struck.Add(next); Join(next); Bursts(next, "chain", plan.AtOnce * plan.JumpShare * times); from = next; }
        }
        if (foe.Spared || foe.GaveUp) return;
        if ((foe.Marks ??= new()).Hit(_c, foe.Ailing ??= new(), plan.Mark, plan.Total * times, FoesTime) is { } reaction) React(foe, reaction, plan.Total * times);
        _ailing.TryAdd(foe, foe.Ailing);
    }

    /// <summary>What a reaction does, to the one that was hit and to whoever stands near.</summary>
    private void React(Foe foe, Reaction what, double power)
    {
        Reacted?.Invoke(foe, what.Id); var def = what.Def;
        List<Foe> Reached(double meters) => meters > 0 && Ground is { } g ? [foe, .. Near(g.At(foe), meters).Where(f => f != foe)] : [foe];
        foe.Marks!.Ends(foe.Ailing!, what);
        foreach (var who in Reached(def.GroundSeconds > 0 ? 0 : def.Meters))
        {
            if (!who.Fights) continue; Join(who);
            if (what.Damage > 0) Bursts(who, what.Id, what.Damage);
            foreach (var s in what.Statuses) Lay(who, s);
        }
        var stays = def.GroundSeconds + def.CloudSeconds * Math.Min(1, power / _c.Magic.Reactions.WholeCloudPower);
        if (stays <= 0) return;
        if (def.CloudSeconds > 0) foreach (var who in Reached(def.CloudMeters)) if (who.Fights) { Join(who); LosesSight(who, stays); }
        if (Ground?.At(foe) is not { } at) return;
        var patch = new Patch(what.Id, at.X, at.Y, at.Z, Time + stays, power); patch.Met.Add(foe); if (def.CloudSeconds > 0) patch.Met.UnionWith(Reached(def.CloudMeters)); _patches.Add(patch);
    }

    /// <summary>Whom the player's magic may reach around a place. Someone who keeps the Peaceful Vow only ever touches those who fight them already.</summary>
    private IEnumerable<Foe> Near((double X, double Y, double Z) place, double meters) => Ground!.Near(place, meters).Where(f => f.Fights && (!Life.VowKeeper || _foes.Contains(f)));

    /// <summary>Damage that a trigger does: never critical, no Will, no lesson. The kill is the player's all the same.</summary>
    private void Bursts(Foe who, string what, double power) { var damage = Deal(who, power, 0, physical: false, blow: false, lingers: true); Burst?.Invoke(who, what, damage); }

    /// <summary>Put a reaction's effect on a creature. A burn that a reaction lit never counts as a mark.</summary>
    private void Lay(Foe who, PlannedStatus s)
    {
        var before = who.Ailing?.Running.GetValueOrDefault(s.Status);
        if (Inflict(who, s.Status, s.Power, s.Stacks, seconds: s.Seconds) && s.Status == "burn") (who.Marks ??= new()).Lit(who.Ailing!, before);
    }

    /// <summary>A cloud hides the player from a creature. It counts as control, so it holds shorter each time, and big foes shorter still.</summary>
    private void LosesSight(Foe who, double seconds)
    {
        var held = (who.Ailing ??= new()).Control(Status, seconds, FoesTime, Status.ControlOnTier.GetValueOrDefault(who.Def.Tier, 1)); _ailing[who] = who.Ailing; if (held <= 0) return;
        _lost[who] = Math.Max(_lost.GetValueOrDefault(who), Time + held); who.NextAttack = Math.Max(who.NextAttack, Time + held); Clouded?.Invoke(who, held);
    }

    private void AdvanceReactions()
    {
        if (Mirrors) return;   // the region says what lies there
        _patches.RemoveAll(p => Time >= p.Until || Fallen);
        if (Ground is null) return;
        DropTrail(); LeavesPools();
        foreach (var p in _patches.ToList())
        {
            if (IsPool(p)) continue; if (IsTrail(p)) { StepsIn(p); continue; }
            var what = Marks.Plan(_c, p.Reaction, p.Power);
            var cloud = what.Def.CloudSeconds > 0;
            foreach (var who in Near((p.X, p.Y, p.Z), cloud ? what.Def.CloudMeters : what.Def.Meters).ToList())
            {
                var first = p.Met.Add(who); if (first) Join(who); if (cloud) { if (first) LosesSight(who, p.Until - Time); continue; }
                foreach (var s in what.Statuses) if (Status.Effects[s.Status].Harms ? first : who.Ailing?.Running.GetValueOrDefault(s.Status) is not { } it || it.Until - FoesTime < 0.5) Lay(who, s);
            }
        }
    }

    // ---- the player's own body ----------------------------------------------------------------

    /// <summary>The aspect that a creature's spells and breath leave, or null.</summary>
    public string? AspectOf(Foe foe) => foe.Def.Tags.Select(t => _c.Magic.Reactions.CreatureMarks.GetValueOrDefault(t)).FirstOrDefault(a => a is not null);

    /// <summary>A creature's spell has come through to the player, by the same rules.</summary>
    private void Touches(Foe foe)
    {
        if (Fallen || AspectOf(foe) is not { } aspect) return;
        if (_myMarks.Hit(_c, _own, aspect, PowerOf(foe), Time) is not { } what) return;
        Reacted?.Invoke(null, what.Id); _myMarks.Ends(_own, what);
        if (what.Def.Erases) { _boostUntil = Math.Min(_boostUntil, Time); _alsoUntil = Math.Min(_alsoUntil, Time); _mendUntil = Math.Min(_mendUntil, Time); _wardUntil = Math.Min(_wardUntil, Time); }
        foreach (var s in what.Statuses) { var before = _own.Running.GetValueOrDefault(s.Status); if (Suffer(s.Status, s.Power, s.Stacks, foe, s.Seconds) && s.Status == "burn") _myMarks.Lit(_own, before); }
        if (what.Damage > 0) Linger(what.Id, what.Damage, foe);
    }
}
