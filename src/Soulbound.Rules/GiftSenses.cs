namespace Soulbound.Rules;

/// <summary>What one ending of a quest comes to for the player: the coin, what the giver's faction makes of it, and who else likes or dislikes that.</summary>
public sealed record GiftVision(EndingDef Ending, int Coin, string Faction, double Standing, IReadOnlyList<string> Up, IReadOnlyList<string> Down);

/// <summary>What the last choice in a quest did to the one who made it, so that Crossroads can take it back. Whoever connects this saves it with the life.</summary>
public sealed class GiftChoice
{
    /// <summary>The quest as it was before the choice.</summary>
    public required HeldQuest Quest { get; init; }
    /// <summary>The in-game day of this life on which it was made, and how often the life had evolved.</summary>
    public int Day { get; init; }
    public int Evolutions { get; init; }
    public int Coin { get; set; }
    public Dictionary<string, int> Goods { get; } = [];
    public double Xp { get; set; }
    public Dictionary<string, double> Affinity { get; } = [];
    public Dictionary<string, double> Counters { get; } = [];
    public Dictionary<string, int> Contexts { get; } = [];
    public Dictionary<string, GiftStanding> Standings { get; } = [];
    public double Mercy { get; set; }
    public int KindDay { get; set; }
    /// <summary>The faction that paid, and the day of the world on which it had paid last before.</summary>
    public string Payer { get; set; } = "";
    public int PaidBefore { get; set; } = -1;
    public int PaidThen { get; set; } = -1;
    /// <summary>The minute from which the giver remembers it.</summary>
    public double Minute { get; set; }
}
/// <summary>What a choice changed with one faction, and what they held against the life before it.</summary>
public sealed class GiftStanding { public double Now { get; set; } public double Changed { get; set; } public bool Hurt { get; set; } public bool Grudge { get; set; } }

// Birthrights tab: "Senses", "Fate" and what else shows a way.
public sealed partial class GiftPowers
{
    // ---- Echo Hearing ------------------------------------------------------------------------------------------

    /// <summary>What it notices of someone or something hidden, as <see cref="GeneralPowers.Unveils"/>. Echo Hearing hears those who move, also through walls, and farther with Keen Hearing. Awakened, it hears through better hiding, and those who stand still.</summary>
    public Glimpse Unveils(string? tier, double meters, bool body = true, bool moves = false)
    {
        var seen = skills.Unveils(tier, meters, body, moves); if (!Is("echo_hearing") || !body || !moves && !gift.Record.Awakened || meters > HearingMeters) return seen;
        var heard = tier is null || Array.IndexOf(GeneralSkills.Tiers, tier) <= Array.IndexOf(GeneralSkills.Tiers, gift.Record.Awakened ? "advanced" : "basic") ? Glimpse.Seen : Glimpse.Shimmer; return heard > seen ? heard : seen;
    }
    /// <summary>Whether it finds somebody else's trap this far off.</summary>
    public bool FindsTrap(double meters) => skills.Unveils(null, meters, false) != Glimpse.Nothing || Warns(meters);
    /// <summary>Whether it finds hidden things at all, near or far.</summary>
    public bool FindsThings => FindsTrap(0);
    private double HearingMeters => V(LifeEngine.IsActive(life, "keen_hearing") ? "withHearing" : "meters");

    // ---- Long Memory -------------------------------------------------------------------------------------------

    /// <summary>How many of the skills that are nearly earned it is shown.</summary>
    /// <param name="anyone">How many anyone is shown.</param>
    public int HintsShown(int anyone) => Is("old_soul") ? Math.Max(anyone, (int)V("hints")) : anyone;
    /// <summary>Whether a skill is far enough along to be shown. With Long Memory the first deed is enough.</summary>
    /// <param name="anyoneFrom">The share from which anyone is shown it.</param>
    public bool Hints(double have, double need, double anyoneFrom) => need > 0 && (Is("old_soul") ? have > 0 : have / need >= anyoneFrom);
    /// <summary>Awakened, once in a life, the Chronicle tells all that one skill asks for. It is remembered, so it can be read again (<see cref="Told"/>).</summary>
    /// <param name="awake">The skills that are awake in this world (<see cref="Awakening.Draw"/>).</param>
    public bool AsksChronicle(string skill, IReadOnlySet<string> awake) { if (!Woke("old_soul") || gift.Record.Told is not null || !awake.Contains(skill) || life.Skills.ContainsKey(skill)) return false; gift.Record.Told = skill; return true; }
    /// <summary>The skill whose whole condition it was told, or null.</summary>
    public string? Told => Is("old_soul") ? gift.Record.Told : null;

    // ---- Warning Chill -----------------------------------------------------------------------------------------

    /// <summary>How long before its first blow a hidden creature gives itself away, as <see cref="Stealth.AmbushSignSeconds"/>. As long as with Danger Sense, and longer with both.</summary>
    public double AmbushSignSeconds => !Is("danger_sense") ? Stealth.AmbushSignSeconds(life) : Math.Max(Stealth.AmbushSignSeconds(life), V(LifeEngine.IsActive(life, "danger_sense") ? "withSense" : "seconds"));
    /// <summary>Awakened, whether it is warned of a trap, or of a hidden player who aims at it.</summary>
    public bool Warns(double meters) => Woke("danger_sense") && meters <= Strong("meters");

    // ---- Appraiser's Eye ---------------------------------------------------------------------------------------

    /// <summary>Whether it sees an item's quality, its hidden traits and its fair price, as <see cref="GeneralPowers.Appraises"/>.</summary>
    public bool Appraises => skills.Appraises || Is("appraisers_eye");
    /// <summary>Awakened, it also sees who made an item. No item remembers that yet.</summary>
    public bool SeesMaker => Woke("appraisers_eye");

    // ---- Treasure Nose -----------------------------------------------------------------------------------------

    /// <summary>Whether a material glints for it this far off: any above the Fine grade, but no crystal.</summary>
    public bool Glints(MaterialDef material, double meters) => Glints(meters) && (Crafting.IsMaterial(material) || material.Kind == "herb") && material.Grade is not ("common" or "fine");
    /// <summary>Whether a hidden place glints for it this far off.</summary>
    public bool Glints(double meters) => Is("treasure_nose") && meters <= V("meters");
    /// <summary>Awakened, the chest at a dungeon's core holds one more material for it, of the best grade that such a chest can hold. Once for each dungeon and life.</summary>
    /// <param name="dungeon">Names that one dungeon of this world.</param>
    /// <param name="grade">That of the dungeon, as for <see cref="Loot.Chest"/>.</param>
    /// <returns>The material, or null.</returns>
    public string? ChestAlso(string dungeon, string grade, Random rng)
    {
        if (!Woke("treasure_nose") || !gift.Record.Chests.Add(dungeon)) return null; var best = _c.Config.Spec.Items.DungeonLoot[grade].Grades[^1];
        var kinds = _c.Materials.Values.Where(m => m.Grade == best && Crafting.IsMaterial(m)).ToList(); return kinds[rng.Next(kinds.Count)].Id;
    }

    // ---- Second Chance -----------------------------------------------------------------------------------------

    /// <summary>
    /// Right after a tame or a request has failed, the same roll again, which takes the place of the first: what a failure costs is only due if this one fails too. Never a third roll for the same thing, and nothing that belongs to a fight. The caller sees to both.
    /// </summary>
    /// <param name="chance">The chance the first one had, from 0 to 1.</param>
    /// <returns>Whether it worked now, or null if there is no second try.</returns>
    public bool? TriesAgain(double chance, Random rng) => Is("second_chance") && chance > 0 && Uses() ? rng.NextDouble() < chance : null;
    /// <summary>The same for work that was ruined. The materials aren't needed again, and only if this is ruined too is there scrap.</summary>
    /// <returns>Whether there was a second try, and the quality that came of it, null if it is ruined again.</returns>
    public (bool Tried, string? Quality) WorksAgain(Recipe work, Random rng) => Is("second_chance") && Crafting.Risky(life, work) && Uses() ? (true, Crafting.Roll(life, work, rng)) : (false, null);

    // ---- Crossroads --------------------------------------------------------------------------------------------

    /// <summary>At the branch of a quest, what each ending comes to, for its player alone. It doesn't tell what becomes of anybody, or of a later quest.</summary>
    public IReadOnlyList<GiftVision> Branches(HeldQuest q)
    {
        if (!Is("crossroads") || !Quests.Choosing(life, q)) return []; var def = Quests.Def(life, q); var owed = q.For is not null; var ways = def.Steps.SelectMany(s => s.Ways).Where(w => q.Ways.Contains(w.Id)).Select(w => w.Style).ToList();
        var from = _c.Factions.ById[Quests.Giver(life, def).Faction]; var coin = !owed && Quests.Pays(life, def) ? Quests.CoinFor(life, def) : 0; string[] Others(Func<FactionDef, bool> which) => [.. _c.Factions.Factions.Where(f => f.Id != from.Id && which(f)).Select(f => f.Id)];
        return [.. def.Endings.Select(e => (e, by: owed ? 0 : Quests.StandingFor(life, def, q.Promised, ways.Append(e.Style)))).Select(x => new GiftVision(x.e, coin, from.Id, x.by,
            x.by <= 0 || from.AgainstAll ? [] : Others(f => from.Allies.Contains(f.Id)), x.by <= 0 ? [] : Others(f => from.AgainstAll || !from.Allies.Contains(f.Id) && from.Feuds.Contains(f.Id))))];
    }

    /// <summary>A choice in a quest is made. Awakened, what it does to this life is written down, so that it can be taken back once. The caller always chooses through this.</summary>
    /// <param name="choose">Makes the choice, such as <see cref="LiveCombat.Choose"/>, and puts what it pays into the bag.</param>
    public QuestResult? Decides(HeldQuest q, Func<QuestResult?> choose)
    {
        if (!Woke("crossroads") || gift.Record.TookBack || q.For is not null) return choose();   // what makes up for a wrong is between the two of them
        var own = life.Belongings; var payer = Quests.Giver(life, Quests.Def(life, q)).Faction; double coin = own?.Coin ?? 0, xp = Progress(), mercy = life.Mercy; var goods = own?.Goods.ToDictionary(); var affinity = life.Lifetime.ToDictionary(x => x.Key, x => x.Value); var counters = life.Counters.ToDictionary(x => x.Key, x => x.Value); var contexts = life.ContextsSeen.ToDictionary();
        var before = life.Standings.ToDictionary(s => s.Key, s => new GiftStanding { Now = s.Value.Now, Changed = s.Value.Changed, Hurt = s.Value.Hurt, Grudge = s.Value.Grudge });
        var made = new GiftChoice { Quest = q, Day = gift.Today, Evolutions = life.Evolutions, KindDay = life.KindDay, Payer = payer, PaidBefore = life.Quests.Paid.GetValueOrDefault(payer, -1), Minute = life.WorldMinutes };
        if (choose() is not { How: QuestEnding.Finished } end) return null;
        made.Coin = (int)((own?.Coin ?? 0) - coin); made.Xp = Progress() - xp; made.Mercy = life.Mercy - mercy; made.PaidThen = life.Quests.Paid.GetValueOrDefault(payer, -1);
        foreach (var (id, count) in own?.Goods ?? []) if (count - goods!.GetValueOrDefault(id) is > 0 and var more) made.Goods[id] = more;
        foreach (var (tag, now) in life.Lifetime) if (now - affinity.GetValueOrDefault(tag) is not 0 and var more) made.Affinity[tag] = more;
        foreach (var (name, now) in life.Counters) if (now - counters.GetValueOrDefault(name) is not 0 and var more) made.Counters[name] = more;
        foreach (var (key, now) in life.ContextsSeen) if (now - contexts.GetValueOrDefault(key) is > 0 and var more) made.Contexts[key] = more;
        foreach (var (id, s) in life.Standings) { var was = before[id]; (was.Now, was.Changed) = (s.Now - was.Now, s.Changed - was.Changed); if (was.Now != 0 || was.Changed != 0) made.Standings[id] = was; }
        gift.Record.Choice = made; return end;
    }

    /// <summary>All the experience in this form so far, as levels hold it.</summary>
    private double Progress() { var sum = life.FormXp; for (var level = 1; level < life.FormLevel; level++) sum += Formulas.XpToNextLevel(_c.Config.Spec.Levels, level); return sum; }

    /// <summary>Whether the last choice can be taken back now: once in a life, until the next in-game day of its own play, in the same form, and only while all that it paid is still there.</summary>
    public QuestUse MayTakeBack()
    {
        if (!Woke("crossroads") || gift.Record is { TookBack: true } or { Choice: null }) return QuestUse.NotHere; var c = gift.Record.Choice!; var own = life.Belongings;
        if (c.Day != gift.Today || c.Evolutions != life.Evolutions) return QuestUse.TooLate; if (Quests.Holds(life, c.Quest.Id) is not null) return QuestUse.Held; if (life.Quests.Held.Count >= _c.Quests.Rules.Held) return QuestUse.Full;
        if ((own?.Coin ?? 0) < c.Coin) return QuestUse.NoCoin; return c.Goods.All(g => own?.Goods.GetValueOrDefault(g.Key) >= g.Value) ? QuestUse.Done : QuestUse.NotEnough;
    }

    /// <summary>
    /// The choice was never made, as far as this life goes: coin, items, experience, affinity, standing and what the giver thinks of it are as they would be without it, and the quest stands at its branch again. What the world saw stays, and so does a skill that it earned meanwhile. Health above the new most is the caller's to cut.
    /// </summary>
    public QuestUse TakesBack()
    {
        if (MayTakeBack() is not QuestUse.Done and var why) return why; var c = gift.Record.Choice!; var q = c.Quest; var book = life.Quests; var own = life.Belongings;
        if (own is not null) { own.Coin -= c.Coin; foreach (var (id, count) in c.Goods) if ((own.Goods[id] -= count) <= 0) own.Goods.Remove(id); }
        life.FormXp -= c.Xp; life.XpEarned -= c.Xp; while (life.FormXp < 0 && life.FormLevel > 1) { life.FormLevel--; life.LifeLevel--; life.FormXp += Formulas.XpToNextLevel(_c.Config.Spec.Levels, life.FormLevel); } life.FormXp = Math.Max(0, life.FormXp);
        foreach (var (tag, by) in c.Affinity) foreach (var tally in new[] { life.Current, life.Lifetime, life.Form }) tally[tag] = Math.Max(0, tally.GetValueOrDefault(tag) - by);
        foreach (var (name, by) in c.Counters) life.Bump(name, -by); foreach (var (key, by) in c.Contexts) life.ContextsSeen[key] -= by;
        foreach (var (id, s) in c.Standings) { var now = life.Standings[id]; now.Now = Math.Clamp(now.Now - s.Now, -100, 100); now.Changed -= s.Changed; now.Hurt |= s.Hurt; now.Grudge |= s.Grudge; }
        life.Mercy -= c.Mercy; if (c.Mercy > 0) life.KindDay = c.KindDay;
        if (--book.Done[q.Id] <= 0) book.Done.Remove(q.Id); if (c.PaidThen != c.PaidBefore && book.Paid.GetValueOrDefault(c.Payer, -1) == c.PaidThen) { if (c.PaidBefore < 0) book.Paid.Remove(c.Payer); else book.Paid[c.Payer] = c.PaidBefore; }
        var giver = Quests.Giver(life, Quests.Def(life, q)); var kept = People.Known(life, giver).Memories; if (kept.FindLastIndex(m => m.Kind is "quest" or "task" && m.Minute == c.Minute) is >= 0 and var at) kept.RemoveAt(at);
        book.Held.Add(q); gift.Record.Choice = null; gift.Record.TookBack = true; return QuestUse.Done;
    }
}
