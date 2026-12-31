namespace Soulbound.Rules;

/// <summary>What a race's sense says of a creature that is near. Of several, the one that says most.</summary>
public enum RaceSign { None, Moves, Spirit, Dying }

/// <summary>A skill that this life could still earn, and how far each part of its rule is, in the order of the rule. A part that isn't counted is left out.</summary>
public sealed record Prospect(SkillDef Skill, IReadOnlyList<RulePart> Parts);
/// <param name="Affinity">The affinity it asks for. Null: a deed.</param>
public readonly record struct RulePart(double Have, double Need, string? Affinity);

/// <summary>
/// What the forms of the playable races sense, foresee and know in a played life (part 3 of the plan): <see cref="RacePowers"/> has the numbers, and this asks them of what is around the player. The client only draws it.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- creatures, ore and the sky ----------------------------------------------------------------------------

    /// <summary>There is stone under the player: below the ground, or in a land of the mountain range.</summary>
    private bool OnStone => Outside.Below || _c.Lands.Lands.Find(l => l.Id == Region.Id) is { } land && (land.Below || land.Terrain.Range > 0);

    /// <summary>What Tremorsense, Veil Sight and Scent of Blood tell of somebody so far away, through any wall.</summary>
    /// <param name="moves">It isn't standing still.</param>
    /// <param name="flies">It is in the air, so no stone carries its steps.</param>
    public RaceSign Feels(Foe foe, double meters, bool moves, bool flies)
    {
        if (Fallen || !foe.Alive || Body.Skills.Count == 0) return RaceSign.None;
        if (Body.Sees(foe.Hp / foe.MaxHp, meters) == "dying") return RaceSign.Dying;
        if (IsSpirit(foe) && Body.SeesSpirits(meters)) return RaceSign.Spirit;
        return moves && !flies && OnStone && Body.Senses("moving", meters, Here.Night) ? RaceSign.Moves : RaceSign.None;
    }

    /// <summary>Whether Vein Sight shows this material so far away, through the rock.</summary>
    public bool SeesVein(MaterialDef what, double meters) => !Fallen && what.Gather == "ore" && Body.Senses("ore", meters, Here.Night);

    public bool SeesVeins => Body.Skills.Any(s => s.Senses?.What == "ore");
    /// <summary>The body itself has a sense that shows signs, so the player can hide them on the page of skills.</summary>
    public bool SensesByBody => Body.Skills.Any(s => s.Senses is not null || s.Sees is not null || s.SeesSpirits > 0);

    /// <summary>How the weather changes until as far ahead as Star Map sees: how many days from today, at which hour, and to what. A stretch that brings nothing new is left out. Empty without the skill.</summary>
    public IReadOnlyList<(int Day, double Hour, Weather What)> StarMap(WorldClock clock, double worldSeconds)
    {
        var days = Body.Skills.Select(s => s.ForeseesDays).DefaultIfEmpty(0).Max(); if (days <= 0) return [];
        var world = _c.Config.Assumed.LiveWorld; var end = worldSeconds + days * world.DayMinutes * 60; var today = WorldClock.DayAt(world, worldSeconds); var last = clock.At(worldSeconds).Now; var all = new List<(int, double, Weather)>();
        for (var at = (Math.Floor(worldSeconds / world.WeatherSeconds) + 1) * world.WeatherSeconds; at <= end; at += world.WeatherSeconds) if (clock.At(at) is var sky && sky.Now != last) { last = sky.Now; all.Add((WorldClock.DayAt(world, at) - today, sky.Hour, last)); }
        return all;
    }

    // ---- what could still be earned ----------------------------------------------------------------------------

    /// <summary>Lucid Mind sees every part of a rule, those about affinity too, from the first deed on. Truth of the World does so as well.</summary>
    public bool SeesCounts => Body.ExactHints;
    /// <summary>Truth of the World sees what no deed has begun yet, and what two skills would become.</summary>
    public bool SeesHidden => Body.HiddenHints;

    /// <summary>From which share of the way on a skill is told of. What a past life has known comes to mind sooner with Echo of Ancestors.</summary>
    private double TellsFrom(SkillDef s) => 0.1 * (Life.Soul is { } soul && (soul.Codex.Contains(s.Id) || soul.Story.Known.Contains(s.Id)) ? Body.AncestorsHint : 1);

    /// <summary>What the page of skills shows to who <see cref="SeesCounts"/>: the skills that some deed has begun, the furthest along first, and with Truth of the World every other one that can still be earned in this world too. Empty for anyone else. No quest is ever among them.</summary>
    public IReadOnlyList<Prospect> Prospects()
    {
        if (!SeesCounts) return []; var open = new Dictionary<string, bool>();
        return [.. _c.Skills.Values.Where(s => !LifeEngine.Knows(Life, s.Id) && Life.CanLearn(s) && Comes(s, open)).Select(s => new Prospect(s, Parts(s))).Where(p => SeesHidden || p.Parts.Any(x => x.Have > 0))
            .OrderByDescending(p => p.Parts.Count == 0 ? -1 : p.Parts.Min(x => x.Have / x.Need)).ThenBy(p => p.Skill.Id, StringComparer.Ordinal)];
    }

    /// <summary>Every part of a skill's rule that can be counted. Of ways that stand for one another, the one that is furthest along.</summary>
    public IReadOnlyList<RulePart> Parts(SkillDef s)
    {
        var all = new List<RulePart>(); foreach (var clause in s.Unlock ?? []) if ((clause.AnyOf ?? [clause]).Select(c => Part(c, s)).Where(p => p.Need > 0).OrderByDescending(p => p.Have / p.Need).ToList() is { Count: > 0 } ways) all.Add(ways[0]); return all;
    }
    private RulePart Part(Clause c, SkillDef s) { var (have, need) = Toward(c, s); return new(have, need, need > 0 ? c.Affinity : null); }

    /// <summary>Whether this life can still come to a skill that it doesn't have, as the game stands: by a deed that is counted, an oath that can be sworn, or out of others it can come to.</summary>
    private bool Comes(SkillDef s, Dictionary<string, bool> known)
    {
        if (known.TryGetValue(s.Id, out var said)) return said; known[s.Id] = false;   // what grows only out of itself never comes
        bool Can(string id) => Life.Skills.ContainsKey(id) && !Life.Growth.UsedUp.ContainsKey(id) || !LifeEngine.Knows(Life, id) && _c.Skills.TryGetValue(id, out var from) && Life.CanLearn(from) && Comes(from, known);
        var general = _c.GeneralSkills.ById.GetValueOrDefault(s.Id); var growth = _c.Growth; if (!s.Offered || general?.Deed is not null) return false;
        var comes = s.Unlock is { Count: > 0 } rule ? rule.All(c => (c.Race is null || c.Race == Life.Race.Id) && (c.Owns is not { } first || LifeEngine.Knows(Life, first) || Can(first)))
            : general?.Oath is { } oath ? Oaths.Offered(_c, Shared is not null).Any(o => o.Id == oath)
            : growth.Evolutions.Any(e => e.To == s.Id && e.Deed is null && Can(e.From)) || growth.Fusions.Any(f => f.To == s.Id && f.Deed is null && f.From.All(g => g.Any(Can)));
        return known[s.Id] = comes;
    }

    // ---- among others ------------------------------------------------------------------------------------------

    /// <summary>The faction whose gains count for more with Silver Word, or null as long as none is chosen.</summary>
    public string? SpeaksFor => SpeaksForOne ? Life.SkillRecord.Word : null;
    public bool SpeaksForOne => Body.Skills.Any(s => s.StandingMore is not null);
    /// <summary>In how many days the choice can change. 0: now.</summary>
    public int SpeaksAnewIn => Body.ChoosesIn;
    /// <summary>The player chooses it, on the page of factions. That page names one that is Hostile in a warning first.</summary>
    public bool SpeakFor(string faction) => _c.Factions.ById.ContainsKey(faction) && Body.Chooses(faction);
}
