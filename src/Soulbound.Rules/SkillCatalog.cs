namespace Soulbound.Rules;

// Generated Content tab, "The living catalog". The rules of the catalog that all players share. Nothing uses it yet. It has no clock and no dice: whoever calls it says what time it is.

public enum CatalogStatus { /// <summary>Found in a week that had no room left for its tier. It comes in by itself as soon as there is some.</summary>
    Queued, /// <summary>A person has to look at it before anybody gets it.</summary>
    Waiting, /// <summary>Only for the soul that found it.</summary>
    Probation, Shared, /// <summary>Whoever has it keeps it until that life ends.</summary>
    Retired, /// <summary>It was the same as another one, which has its name too.</summary>
    Merged }

/// <summary>A skill as it was from some time on.</summary>
public sealed record CatalogVersion(int Number, DateTimeOffset At, GeneratedSkill Skill, string Change, string Reason);

/// <summary>How a skill does, since its last change.</summary>
public sealed class CatalogNumbers
{
    /// <summary>Lives that could have earned it, those that did, and those that used it.</summary>
    public int Lives { get; set; }
    public int Owners { get; set; }
    public int Users { get; set; }
    /// <summary>By the way its owners fight: mage, warrior, spirit or hybrid.</summary>
    public Dictionary<string, int> Fights { get; set; } = [];
    public Dictionary<string, int> Wins { get; set; } = [];
}

/// <summary>What a life that is over did with a skill. Fights are those in which it was used, and wins those of them that were won.</summary>
public sealed record CatalogUse(bool Earned, int Uses = 0, string Archetype = "", int Fights = 0, int Wins = 0);

public sealed record CatalogCount(int Uses, int Fights);

public sealed class CatalogSkill
{
    public string Id { get; set; } = "";
    public CatalogStatus Status { get; set; }
    /// <summary>The soul that found it first. It is never another one, whatever becomes of the skill.</summary>
    public string FoundBy { get; set; } = "";
    public DateTimeOffset FoundAt { get; set; }
    /// <summary>When it came into the catalog, which is what a week has room for. Null while it is queued.</summary>
    public DateTimeOffset? EnteredAt { get; set; }
    /// <summary>When its probation began.</summary>
    public DateTimeOffset TriedSince { get; set; }
    /// <summary>How often it was used on probation.</summary>
    public int Uses { get; set; }
    /// <summary>In how many different fights it was used. One long training fight is one.</summary>
    public int Fights { get; set; }
    /// <summary>What of that came from lives that go on, by the life's id. Their end adds only the rest.</summary>
    public Dictionary<string, CatalogCount> Counted { get; set; } = [];
    /// <summary>All names it ever had, its own first.</summary>
    public List<string> Names { get; set; } = [];
    public string? MergedInto { get; set; }
    public DateTimeOffset? EndedAt { get; set; }
    /// <summary>From the oldest to the newest.</summary>
    public List<CatalogVersion> Versions { get; set; } = [];
    public CatalogNumbers Numbers { get; set; } = new();
    /// <summary>What a person has to decide. While there is anything here, it isn't shared and nothing changes it by itself.</summary>
    public List<string> Questions { get; set; } = [];
    public GeneratedSkill Now => Versions[^1].Skill;
    internal bool Ended => Status is CatalogStatus.Retired or CatalogStatus.Merged;
}

/// <summary>What the last lives of a soul were like, to tell farming from playing.</summary>
public sealed record SoulLife(string LifeId, string Context, double Share);

/// <summary>All that has to be saved.</summary>
public sealed class CatalogRecord
{
    public Dictionary<string, CatalogSkill> Skills { get; set; } = [];
    /// <summary>By the soul's id. Nothing here says who plays it.</summary>
    public Dictionary<string, List<SoulLife>> Souls { get; set; } = [];
}

/// <summary>New: it is in the catalog. Known: there is one like it, which the soul still has to earn by its own rule, whatever its tier. Full: enough of its tier came in this week, so it is queued and waits for its turn. Refused: it failed a check.</summary>
public enum Found { New, Known, Full, Refused }
public sealed record Discovery(Found What, string? Skill, Verdict Verdict);

/// <summary>The one catalog of all players: who may earn what, which version a life has, and what happens to a skill after it was found.</summary>
public sealed class SkillCatalog(ContentSet c, CatalogRecord record)
{
    private readonly CatalogRules _rules = c.Gauntlet.Catalog;
    public CatalogRecord Record => record;
    private IEnumerable<CatalogSkill> InOrder => record.Skills.Values.OrderBy(s => s.FoundAt).ThenBy(s => s.Id, StringComparer.Ordinal);
    private Gauntlet Checks(string? without = null) => new(c, [.. InOrder.Where(s => s.Status != CatalogStatus.Merged && s.Id != without).Select(s => s.Now)]);

    // ---- finding ------------------------------------------------------------------------------------------------------

    /// <summary>A proposal for a life. How many skills a life has already is counted here, whatever the dossier says.</summary>
    public Discovery Propose(SkillProposal proposal, Dossier life, DateTimeOffset now) => Ask(why => why is null ? proposal : null, life, now);

    /// <summary>The same, for somebody who gets the reason and may try again.</summary>
    public Discovery Ask(Func<string?, SkillProposal?> propose, Dossier life, DateTimeOffset now)
    {
        life.Generated = Math.Max(life.Generated, record.Skills.Values.Count(s => s.Versions[0].Skill.Provenance.LifeId == life.LifeId)); var verdict = Checks().Ask(propose, life);
        if (verdict.Existing is { } known) return record.Skills.TryGetValue(known, out var had) && had.Ended ? new(Found.Refused, null, verdict) : new(Found.Known, known, verdict);
        if (verdict.Skill is not { } skill) return new(Found.Refused, null, verdict);
        LetIn(now); var entry = new CatalogSkill { Id = skill.Id, Status = CatalogStatus.Queued, FoundBy = life.SoulId, FoundAt = now, Names = [skill.Name], Versions = [new(1, now, skill, "found", "")], Questions = ["name"] };
        if (Farmed(life)) entry.Questions.Add("farmed"); record.Skills[skill.Id] = entry; return new(Enter(entry, now) ? Found.New : Found.Full, skill.Id, verdict);
    }

    /// <summary>It comes in if this week still has room for its tier.</summary>
    private bool Enter(CatalogSkill s, DateTimeOffset now)
    {
        string Tier(CatalogSkill x) => x.Versions[0].Skill.Derived.Tier; if (record.Skills.Values.Count(x => Tier(x) == Tier(s) && x.EnteredAt > now.AddDays(-7)) >= _rules.NewPerWeek[Tier(s)]) return false;
        s.Status = s.Questions.Contains("farmed") ? CatalogStatus.Waiting : CatalogStatus.Probation; s.EnteredAt = s.TriedSince = now; return true;
    }

    /// <summary>Whatever is queued comes in while there is room, the oldest first. One that a person has to put right first lets the others pass.</summary>
    private List<string> LetIn(DateTimeOffset now) => [.. InOrder.Where(s => s.Status == CatalogStatus.Queued && s.Questions.All(q => q is "name" or "farmed")).ToList().Where(s => Enter(s, now)).Select(s => s.Id)];

    private static SoulLife Narrow(Dossier life) { var all = life.Contexts.Values.Sum(); var most = life.Contexts.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).FirstOrDefault(); return new(life.LifeId, most.Key ?? "", all > 0 ? (double)most.Value / all : 0); }

    /// <summary>The same narrow loop, life after life, this one included.</summary>
    public bool Farmed(Dossier life)
    {
        var now = Narrow(life); if (now.Share < _rules.FarmedShare) return false; var before = record.Souls.GetValueOrDefault(life.SoulId, []).Where(p => p.LifeId != life.LifeId).TakeLast(_rules.FarmedLives - 1).ToList();
        return before.Count == _rules.FarmedLives - 1 && before.All(p => p.Context == now.Context && p.Share >= _rules.FarmedShare);
    }

    /// <summary>A fight is over, and the life goes on. How often it used each skill in it counts for probation at once, so that nobody waits for the life to end. One fight is told once.</summary>
    public void FightOver(string soul, string life, IReadOnlyDictionary<string, int> uses)
    {
        foreach (var (id, times) in uses)
        {
            if (times <= 0 || !record.Skills.TryGetValue(id, out var s) || s.Status != CatalogStatus.Probation || s.FoundBy != soul) continue;
            var had = s.Counted.GetValueOrDefault(life, new(0, 0)); s.Counted[life] = new(had.Uses + times, had.Fights + 1); s.Uses += times; s.Fights++;
        }
    }

    /// <summary>A life is over. What it did with each skill that it could have earned counts, and the kind of life it was is kept.</summary>
    public void LifeOver(Dossier life, IReadOnlyDictionary<string, CatalogUse> skills)
    {
        var past = record.Souls.TryGetValue(life.SoulId, out var had) ? had : record.Souls[life.SoulId] = []; past.RemoveAll(p => p.LifeId == life.LifeId); past.Add(Narrow(life)); if (past.Count > _rules.FarmedLives) past.RemoveRange(0, past.Count - _rules.FarmedLives);
        foreach (var (id, use) in skills)
        {
            if (!record.Skills.TryGetValue(id, out var s) || s.Ended) continue; 
            if (s.Status == CatalogStatus.Probation) { s.Counted.Remove(life.LifeId, out var told); s.Uses += Math.Max(0, use.Uses - (told?.Uses ?? 0)); s.Fights += Math.Max(0, (use.Uses > 0 ? use.Fights : 0) - (told?.Fights ?? 0)); }
            if (s.Status != CatalogStatus.Shared) continue;   // what only its finder had says nothing about how easy it is to earn
            var n = s.Numbers; n.Lives++; if (!use.Earned) continue; n.Owners++; if (use.Uses > 0) n.Users++; if (use.Fights <= 0) continue;
            n.Fights[use.Archetype] = n.Fights.GetValueOrDefault(use.Archetype) + use.Fights; n.Wins[use.Archetype] = n.Wins.GetValueOrDefault(use.Archetype) + use.Wins;
        }
    }

    // ---- who may have what ----------------------------------------------------------------------------------------------

    /// <summary>The skills that a life can earn: all that are shared, and those its own soul found.</summary>
    public IReadOnlyList<string> Open(string soul) => [.. InOrder.Where(s => s.Status == CatalogStatus.Shared || s.Status == CatalogStatus.Probation && s.FoundBy == soul).Select(s => s.Id)];

    /// <summary>
    /// The version that counts in a life: the newest one when it was born, or the first if the skill was found later. So nothing changes before the next rebirth.
    /// Null once a retired or merged skill is gone, which is for every life born after that.
    /// </summary>
    public CatalogVersion? For(string id, DateTimeOffset bornAt)
    {
        if (!record.Skills.TryGetValue(id, out var s) || s.EndedAt is { } ended && bornAt >= ended) return null; return s.Versions.LastOrDefault(v => v.At <= bornAt) ?? s.Versions[0];
    }

    // ---- as time goes by -------------------------------------------------------------------------------------------------

    /// <summary>What the catalog does by itself. It may run as often as anybody likes.</summary>
    /// <returns>The skills that changed or that a person has to look at now.</returns>
    public IReadOnlyList<string> Review(DateTimeOffset now)
    {
        var touched = LetIn(now);
        foreach (var s in InOrder.ToList())
        {
            if (s.Questions.Count > 0) continue;
            if (s.Status == CatalogStatus.Probation && now >= s.TriedSince.AddDays(_rules.ProbationDays) && s.Uses >= _rules.ProbationUses && s.Fights >= _rules.ProbationFights) { s.Status = CatalogStatus.Shared; s.Numbers = new(); s.Counted.Clear(); touched.Add(s.Id); }
            else if (s.Status == CatalogStatus.Shared && Outlier(s) is { } why) { Rebalance(s, why.What, why.Way, now); touched.Add(s.Id); }
        }
        return touched;
    }

    /// <summary>The first number that is off, and which way the skill has to go. Two that pull in opposite ways are for a person.</summary>
    private (string What, int Way)? Outlier(CatalogSkill s)
    {
        var n = s.Numbers; if (n.Lives < _rules.LeastLives) return null; var earned = (double)n.Owners / n.Lives; if (earned > _rules.UnlockRate[1]) return ("unlock rate", 1); if (earned < _rules.UnlockRate[0]) return ("unlock rate", -1); if (n.Owners < _rules.LeastLives) return null;
        var ways = n.Fights.Where(f => f.Value >= _rules.LeastLives).OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => (double)n.Wins.GetValueOrDefault(f.Key) / f.Value).Select(w => w > _rules.WinRate[1] ? -1 : w < _rules.WinRate[0] ? 1 : 0).Where(w => w != 0).Distinct().ToList();
        if (ways.Count > 1) return ("win rate", 0); if (ways.Count == 1) return ("win rate", ways[0]); return (double)n.Users / n.Owners < _rules.LeastUseRate ? ("use rate", 1) : null;
    }

    private void Rebalance(CatalogSkill s, string what, int way, DateTimeOffset now)
    {
        var next = way == 0 ? null : what == "unlock rate" ? Threshold(s.Now, way) : Power(s, way); if (next is null) { s.Questions.Add(what); return; }
        string Of(GeneratedSkill x) => what == "unlock rate" ? string.Join(", ", x.Unlock.Where(u => u.Affinity is not null).Select(u => $"{u.Affinity} {u.CurrentGte ?? u.LifetimeGte:0}")) : x.Recipe.Passive is not null ? $"strength {x.Derived.Strength:0.##}" : $"power {x.Derived.Power:0.##}";
        Add(s, next, $"{Of(s.Now)} → {Of(next)}", what, now);
    }

    private static void Add(CatalogSkill s, GeneratedSkill next, string change, string reason, DateTimeOffset now) { var number = s.Versions[^1].Number + 1; s.Versions.Add(new(number, now, next with { Version = number }, change, reason)); s.Numbers = new(); }

    /// <summary>Its rule asks for a little more or less affinity. Deeds and contexts stay.</summary>
    private GeneratedSkill Threshold(GeneratedSkill s, int way)
    {
        double? Step(double? x) => x is { } had ? Math.Round(had * (1 + way * _rules.MostStep)) : null;
        List<Clause> unlock = [.. s.Unlock.Select(u => u.Affinity is null ? u : new Clause { Affinity = u.Affinity, CurrentGte = Step(u.CurrentGte), LifetimeGte = Step(u.LifetimeGte) })]; var recipe = Copy(s.Recipe); recipe.Unlock = unlock; return s with { Unlock = unlock, Recipe = recipe };
    }

    /// <summary>One small step of power inside its tier. Null if there is none: a technique has the power of its intents, and one mote can be more than a small step.</summary>
    private GeneratedSkill? Power(CatalogSkill s, int way)
    {
        var old = s.Now; var recipe = Copy(old.Recipe); double? strength = null;
        if (recipe.Weave is { } w)
        {
            // The coolest mote gets warmer, or the hottest cooler.
            if (1 > w.Power * _rules.MostStep) return null; var part = way > 0 ? w.Core.MinBy(p => p.Energy)! : w.Core.MaxBy(p => p.Energy)!; if (part.Energy + way < 1 || part.Energy + way > c.Gauntlet.Proposals.HottestEnergy) return null;
            part.Count--; w.Core.Add(new() { Aspect = part.Aspect, Count = 1, Energy = part.Energy + way }); w.Core.RemoveAll(p => p.Count == 0);
        }
        else if (recipe.Passive is not null) { strength = old.Derived.Strength * (1 + way * _rules.MostStep); if (strength > 1 + 1e-9) return null; }
        else return null;
        var again = Checks(s.Id).Again(old, recipe, strength); return again.Skill is { } next && next.Derived.Tier == old.Derived.Tier && next.Recipe.Weave?.Power == recipe.Weave?.Power ? next : null;
    }

    private static SkillProposal Copy(SkillProposal p) => System.Text.Json.JsonSerializer.Deserialize<SkillProposal>(System.Text.Json.JsonSerializer.Serialize(p))!;

    // ---- what a person decides ---------------------------------------------------------------------------------------------

    /// <summary>All that waits for a person, the oldest first.</summary>
    public IReadOnlyList<(string Skill, string Question)> Queue => [.. InOrder.Where(s => !s.Ended).SelectMany(s => s.Questions.Select(q => (s.Id, q)))];

    /// <summary>It is fine as it is. What its numbers said until now no longer counts.</summary>
    public void Keep(string id, string question, DateTimeOffset now)
    {
        var s = record.Skills[id]; if (s.Ended || !s.Questions.Remove(question)) return; if (question != "name") s.Numbers = new();
        if (s.Status == CatalogStatus.Waiting && !s.Questions.Contains("farmed")) { s.Status = CatalogStatus.Probation; s.TriedSince = now; }
    }

    /// <summary>A person found something wrong. Until they are done, it isn't shared any further than it is.</summary>
    public void Flag(string id, string question) { var s = record.Skills[id]; if (!s.Ended && !s.Questions.Contains(question)) s.Questions.Add(question); }

    /// <summary>Another name. The old one stays with it, and nobody has to read the new one again.</summary>
    public bool Rename(string id, string name, string flavor, DateTimeOffset now)
    {
        var s = record.Skills[id]; name = name.Trim(); if (s.Ended || name.Length == 0 || c.Strings.ContainsValue(name) || record.Skills.Values.Any(o => o != s && o.Names.Contains(name, StringComparer.OrdinalIgnoreCase))) return false;
        var numbers = s.Numbers; var recipe = Copy(s.Now.Recipe); (recipe.Name, recipe.Flavor) = (name, flavor); Add(s, s.Now with { Name = name, Flavor = flavor, Recipe = recipe }, $"{s.Now.Name} → {name}", "name", now); s.Numbers = numbers; s.Names.Remove(name); s.Names.Insert(0, name); s.Questions.Remove("name"); return true;
    }

    /// <summary>No life born from now on can have it.</summary>
    public void Retire(string id, DateTimeOffset now) { var s = record.Skills[id]; if (s.Ended) return; s.Status = CatalogStatus.Retired; s.EndedAt = now; s.Questions.Clear(); }

    /// <summary>Two are the same. The one that stays has the names of both, and each keeps its finder.</summary>
    public bool Merge(string from, string into, DateTimeOffset now)
    {
        var a = record.Skills[from]; var b = record.Skills[into]; if (a == b || a.Ended || b.Ended) return false;
        a.Status = CatalogStatus.Merged; a.EndedAt = now; a.MergedInto = into; a.Questions.Clear(); b.Names.AddRange(a.Names.Where(n => !b.Names.Contains(n))); return true;
    }

    /// <summary>The souls to name beside a skill: its own finder first, then those of the skills that became part of it.</summary>
    public IReadOnlyList<string> Credits(string id) => [.. new[] { record.Skills[id].FoundBy }.Concat(InOrder.Where(s => s.MergedInto == id).SelectMany(s => Credits(s.Id))).Distinct()];

    // ---- changing the laws --------------------------------------------------------------------------------------------------

    /// <summary>
    /// The laws have changed, and with them the version of the checks. Every skill goes through them once more. One that comes out different gets a new version, which counts from the next birth on. One that fails waits for a person and stays as it is.
    /// </summary>
    public IReadOnlyList<string> Recheck(DateTimeOffset now)
    {
        var touched = new List<string>();
        foreach (var s in InOrder.Where(s => !s.Ended && s.Now.Provenance.ValidatorVersion != c.Gauntlet.ValidatorVersion).ToList())
        {
            var again = Checks(s.Id).Again(s.Now); if (again.Skill is not { } next) { if (!s.Questions.Contains("laws")) { s.Questions.Add("laws"); touched.Add(s.Id); } continue; }
            if (Text(next) != Text(s.Now)) { Add(s, next, "worked out anew", $"checks version {c.Gauntlet.ValidatorVersion}", now); touched.Add(s.Id); }
            else s.Versions[^1] = s.Versions[^1] with { Skill = s.Now with { Provenance = next.Provenance } };
        }
        return touched;
    }
    /// <summary>All that a player would notice.</summary>
    private static string Text(GeneratedSkill s) => System.Text.Json.JsonSerializer.Serialize(new { s.Recipe, s.Derived, s.Unlock, s.Graph, s.Interactions });
}
