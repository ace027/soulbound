namespace Soulbound.Rules;

public enum ImprintKind { SkillEcho, AffinityMemory, RaceInfluence, SoulDepth, BirthrightEcho, TitleInheritance }

/// <summary>Something a soul can carry into its next life. Id is the skill, the tag, the race category, the birthright or the title; empty for Soul depth.</summary>
public readonly record struct Imprint(ImprintKind Kind, string Id);

/// <summary>Why an imprint can't be chosen right now.</summary>
public enum Refusal { None, TooCostly, TierTaken, OneInfluence, DepthFull, NotTwice, OneTitle }

public sealed record Offer(Imprint Imprint, double Cost, bool Chosen, bool Free, Refusal Refusal);

/// <summary>
/// A soul between two lives. A player picks imprints here by hand; the simulator's bots use <see cref="SoulEngine.Distill"/>, with the same Essence, costs and death imprint.
/// Choices can be changed freely until <see cref="BeReborn"/>, which spends the Essence and draws the next race.
/// </summary>
public sealed class SoulInTheDrift
{
    private readonly ContentSet _c;
    private readonly List<Imprint> _offers = [];
    private readonly List<Imprint> _chosen = [];
    private bool _reborn;
    private LifeState? _next;

    /// <param name="killedBy">The creature that ended the life, or null.</param>
    /// <param name="endedBy">What ended it when no creature did: a <see cref="DeathCause"/> or a hazard's id. Null as well for a peaceful passing.</param>
    public SoulInTheDrift(ContentSet content, SoulRecord soul, LifeState life, string? killedBy, string? endedBy = null)
    {
        _c = content; Soul = soul; Life = life; KilledBy = killedBy; EndedBy = endedBy;
        FirstDeath = soul.Lives == 0;
        NewInCodex = life.Skills.Keys.Count(id => !soul.Codex.Contains(id));
        (Earned, _, Death) = SoulEngine.EndLife(content, soul, life, killedBy); SoulQuests.Count(soul, soul.Story, life, new(killedBy, endedBy, life.Growth));
        Pool = content.Config.Assumed.Slice.Races.Where(content.Races.ContainsKey).Select(id => content.Races[id]).ToList();

        // Echoes of echoes are not offered, as in the simulator. The death imprint is already free, so it isn't sold again.
        foreach (var s in life.Skills.Values.Where(s => !s.Echo && s.Id != Death?.Skill).OrderByDescending(s => s.Level).ThenByDescending(s => s.Points)) _offers.Add(new(ImprintKind.SkillEcho, s.Id));
        foreach (var (tag, _) in life.Lifetime.Where(kv => kv.Value > 0).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(content.Config.Assumed.Slice.AffinityMemoryChoices)) _offers.Add(new(ImprintKind.AffinityMemory, tag));
        foreach (var category in Pool.OrderBy(r => r.Number).Select(r => r.Category).Distinct()) _offers.Add(new(ImprintKind.RaceInfluence, category));
        foreach (var title in life.Titles.Where(t => !content.Titles[t].Negative)) _offers.Add(new(ImprintKind.TitleInheritance, title));
        if (life.Birthright is { } born) _offers.Add(new(ImprintKind.BirthrightEcho, born.Id));
        _offers.Add(new(ImprintKind.SoulDepth, ""));
    }

    public SoulRecord Soul { get; }
    public LifeState Life { get; }
    public string? KilledBy { get; }
    public string? EndedBy { get; }
    /// <summary>A soul's first death teaches that dying makes it stronger: one imprint is free. Not Soul depth, nor a Birthright echo, which costs as much.</summary>
    public bool FirstDeath { get; }
    public double Earned { get; }
    public int NewInCodex { get; }
    public DeathImprint? Death { get; }
    /// <summary>The races the next life can be drawn from.</summary>
    public IReadOnlyList<RaceDef> Pool { get; }
    /// <summary>The birthrights to pick from, once the race is drawn. Null before that, and when a Birthright echo already decided it: see also <see cref="LetGo"/>.</summary>
    public BirthrightDeal? Deal { get; private set; }
    /// <summary>The birthright a Birthright echo kept that does nothing for the body drawn. It is let go, its Essence is back in the bank, and three others are dealt. Null when nothing was lost.</summary>
    public string? LetGo { get; private set; }
    public double EssenceLeft => Soul.EssenceBank - Price(_chosen);
    public string? Influence => _chosen.Where(i => i.Kind == ImprintKind.RaceInfluence).Select(i => i.Id).FirstOrDefault();
    public List<(RaceDef Race, double Chance)> Odds => SoulEngine.RaceOdds(_c, Soul, Pool, Influence, karma: true);
    public IReadOnlyList<Offer> Offers => _offers.Select(i => new Offer(i, Cost(i), _chosen.Contains(i), i == Gift(_chosen), _chosen.Contains(i) ? Refusal.None : Check(i))).ToList();

    /// <summary>What is chosen, in the order it was. Choosing it again in this order always works.</summary>
    public IReadOnlyList<Imprint> Chosen => _chosen;

    /// <summary>Choose an imprint, or put a chosen one back. Returns whether anything changed.</summary>
    public bool Toggle(Imprint imprint)
    {
        if (_reborn || !_offers.Contains(imprint)) return false;
        if (_chosen.Remove(imprint)) return true;
        if (Check(imprint) != Refusal.None) return false;
        _chosen.Add(imprint);
        return true;
    }

    /// <summary>Spend the Essence, draw a race and begin the next life. Only once. Unless an echo keeps the last birthright and it does something for the new body, three are dealt to fit the new body: see <see cref="Deal"/>.</summary>
    public LifeState BeReborn(Random rng, double clockMinutes)
    {
        if (_reborn) throw new InvalidOperationException("this soul has already been reborn");
        _reborn = true;
        Soul.EssenceBank = EssenceLeft;
        foreach (var (kind, id) in _chosen)
            switch (kind)
            {
                case ImprintKind.SkillEcho: Soul.PendingEchoes.Add(id); break;
                case ImprintKind.AffinityMemory: Soul.AffinityMemory[id] = Soul.AffinityMemory.GetValueOrDefault(id) + _c.Config.Assumed.Essence.AffinityMemoryAmount; break;
                case ImprintKind.RaceInfluence: Soul.RaceInfluenceCategory = id; break;
                case ImprintKind.SoulDepth: Soul.Depth++; break;
                case ImprintKind.BirthrightEcho: Soul.PendingBirthright = id; break;
                case ImprintKind.TitleInheritance: Soul.PendingTitle = id; break;
            }
        var race = SoulEngine.DrawRace(_c, Soul, rng, karma: true, Pool);
        // The echo was bought before anybody knew the body, so nobody pays for a birthright that does nothing for it. The first death never pays for an echo, so the whole cost was the soul's own.
        if (Soul.PendingBirthright is { } kept && !_c.Birthrights[kept].Suits(race)) { LetGo = kept; Soul.PendingBirthright = null; Soul.EssenceBank += Cost(new(ImprintKind.BirthrightEcho, kept)); }
        _next = LifeEngine.Create(_c, race, clockMinutes, Soul);
        if (_next.Birthright is null) Deal = Birthrights.Deal(_c, Soul, _next.Race, new PastLife(Life, KilledBy, [], EndedBy), rng);
        return _next;
    }

    /// <summary>Take one of the birthrights in <see cref="Deal"/>.</summary>
    public void Hold(string birthright) => Birthrights.Hold(Soul, _next ?? throw new InvalidOperationException("not reborn yet"), Deal!, birthright);

    private Refusal Check(Imprint i)
    {
        if (i.Kind == ImprintKind.SoulDepth && Soul.Depth >= _c.Config.Spec.Soul.DepthMax) return Refusal.DepthFull;
        if (i.Kind == ImprintKind.RaceInfluence && Influence is not null) return Refusal.OneInfluence;
        if (i.Kind == ImprintKind.BirthrightEcho && Life.Birthright!.Echo) return Refusal.NotTwice;
        if (i.Kind == ImprintKind.TitleInheritance && _chosen.Any(o => o.Kind == ImprintKind.TitleInheritance)) return Refusal.OneTitle;
        if (i.Kind == ImprintKind.SkillEcho && _chosen.Any(o => o.Kind == ImprintKind.SkillEcho && _c.Skills[o.Id].Tier == _c.Skills[i.Id].Tier)) return Refusal.TierTaken;   // echoes cap at one per tier per life
        return Price([.. _chosen, i]) > Soul.EssenceBank ? Refusal.TooCostly : Refusal.None;
    }

    private double Cost(Imprint i)
    {
        var costs = _c.Config.Spec.Soul.ImprintCosts;
        return i.Kind switch
        {
            ImprintKind.SkillEcho => costs.SkillEcho, ImprintKind.AffinityMemory => costs.AffinityMemory, ImprintKind.RaceInfluence => costs.RaceInfluence,
            ImprintKind.TitleInheritance => costs.TitleInheritance, ImprintKind.BirthrightEcho => _c.Config.Assumed.Birthrights.EchoCost,
            _ => Formulas.SoulDepthCost(_c.Config.Spec.Soul, Soul.Depth),
        };
    }

    private double Price(List<Imprint> chosen) => chosen.Sum(Cost) - (Gift(chosen) is { } free ? Cost(free) : 0);

    /// <summary>The chosen imprint the first death pays for: always the dearest, so the gift is never wasted.</summary>
    private Imprint? Gift(List<Imprint> chosen)
    {
        if (!FirstDeath) return null;
        var able = chosen.Where(i => i.Kind is not (ImprintKind.SoulDepth or ImprintKind.BirthrightEcho)).ToList();
        return able.Count == 0 ? null : able.MaxBy(Cost);
    }
}

/// <summary>
/// The Chronicle's telling of a life that has just ended. The lines are written in strings.en.json, and only facts from that life fill them in; the AI game master will write them later.
/// </summary>
public static class Eulogy
{
    public static List<string> Tell(ContentSet c, LifeState life, string? killedBy, string? endedBy = null)
    {
        string Say(string key, params object[] with) => string.Format(c.Strings[$"eulogy.{key}"], with);
        var lines = new List<string> { Say("born", c.Name("race", life.Race.Id), Areas.NameOf(c, life.CurrentRegion)), Say(life.LifeLevel > 1 ? "lived" : "lived_level_one", TimeLived(c, life.PlayMinutes), life.LifeLevel) };
        if (life.Birthright is { } born) lines.Insert(1, Say("birthright", c.Name("birthright", born.Id)));
        if (life.FormId != life.Race.Id) lines.Add(Say("evolved", Evolution.Name(life)));

        var kills = (int)life.Counter(Counters.Kills); var species = life.DistinctItems("species");
        if (kills == 0) lines.Add(Say("no_kills"));
        else if (species is { Count: 1 }) lines.Add(kills == 1 ? Say("one_kill", c.Name("creature", species.First())) : Say("one_species", c.Name("creature", species.First()), kills));
        else lines.Add(Say("kills", kills, species?.Count ?? 0));

        if (life.Counter(Counters.BlocksMade) is >= 2 and var blocks) lines.Add(Say("blocks", (int)blocks));
        if (life.EarnedThisLife.Distinct().Select(id => c.Name("skill", id)).ToList() is { Count: > 0 } skills)
            lines.Add(skills.Count == 1 ? Say("one_skill", skills[0]) : Say("skills", string.Join(", ", skills.SkipLast(1)), skills[^1]));
        if (life.TitlesEarned.Select(id => c.Name("title", id)).ToList() is { Count: > 0 } titles)
            lines.Add(titles.Count == 1 ? Say("one_title", titles[0]) : Say("titles", string.Join(", ", titles.SkipLast(1)), titles[^1]));
        lines.Add(endedBy is DeathCause.Fall or DeathCause.Drowning or DeathCause.Weave ? Say(endedBy) : endedBy is not null ? Say("hazard", c.Name("hazard", endedBy)) : killedBy is null ? Say("passed") : c.Creatures.ContainsKey(killedBy) ? Say("killed", c.Name("creature", killedBy)) : Say("died"));
        return lines;
    }

    public static string TimeLived(ContentSet c, double minutes)
    {
        var whole = (int)minutes;
        var key = whole < 1 ? "moments" : whole == 1 ? "minute" : whole < 60 ? "minutes" : whole < 120 ? "hour" : "hours";
        return string.Format(c.Strings[$"eulogy.time.{key}"], whole < 60 ? whole : whole / 60);
    }
}
