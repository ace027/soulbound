using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "Reputation values", and the Factions tab: Reputation and Faction legacy. Every number is in factions.json.

public sealed class FactionDef
{
    public string Id { get; set; } = "";
    /// <summary>They share half of every change.</summary>
    public string[] Allies { get; set; } = [];
    /// <summary>They take the opposite half.</summary>
    public string[] Feuds { get; set; } = [];
    /// <summary>Everyone else takes the opposite half of what this one gains, and it takes nothing of theirs.</summary>
    public bool AgainstAll { get; set; }
    /// <summary>No form makes them forget what they hold against a race.</summary>
    public bool NeverSoftens { get; set; }
    /// <summary>What a soul full of mercy adds to a start here, and what one full of cruelty takes away.</summary>
    public double Mercy { get; set; }
    public double Cruelty { get; set; }
}

public sealed class FactionRules
{
    /// <summary>Nobody is born Hunted or Honored: a start lies between this and its opposite.</summary>
    public double StartLimit { get; set; }
    /// <summary>Hunted and Hostile reach up to these, the others begin at theirs.</summary>
    public double Hunted { get; set; }
    public double Hostile { get; set; }
    public double Trusted { get; set; }
    public double Honored { get; set; }
    public double Sworn { get; set; }
    /// <summary>Forms that towns accept, by Common Tongue or Gentle Giant: what factions held against the race is gone.</summary>
    public string[] AcceptedForms { get; set; } = [];
    /// <summary>Where such a form stands at least with whoever runs the town, unless deeds of this life took it lower.</summary>
    public double AcceptedStartsAt { get; set; }
    public double SpillShare { get; set; }
    /// <summary>What spills over never carries anyone past this, up or down. Neither does fighting back.</summary>
    public double SpillLimit { get; set; }
    public double SmallPerDay { get; set; }
    public double SmallUpTo { get; set; }
    public Dictionary<string, double> Deeds { get; set; } = [];
    /// <summary>A dangerous creature that falls within this distance of a town's edge is one less at its gates.</summary>
    public double NearTownMeters { get; set; }
    /// <summary>How far off people see a wrong being done.</summary>
    public double WitnessMeters { get; set; }
    /// <summary>How much more merchants ask of those they don't trust.</summary>
    public double Wary { get; set; }
    public int[] Bounties { get; set; } = [];
    public double BountyStep { get; set; }
    /// <summary>Points on the chance of a request, by standing.</summary>
    public Dictionary<string, int> Requests { get; set; } = [];
    public double LegacyShare { get; set; }
    public double LegacyFade { get; set; }
    /// <summary>What a lesson costs, how many days it lasts, and how much more progress toward its skill counts meanwhile.</summary>
    public int LessonCoin { get; set; }
    public double LessonDays { get; set; }
    public double LessonCounts { get; set; }
    public AmendsRules Amends { get; set; } = new();
    public AttackRules Attacks { get; set; } = new();
    public PatrolRules Patrols { get; set; } = new();
    public TheftRules Theft { get; set; } = new();
}

public sealed class FactionSet
{
    public int SchemaVersion { get; set; }
    public FactionRules Rules { get; set; } = new();
    public List<FactionDef> Factions { get; set; } = [];
    /// <summary>How each faction regards a newborn, by race, or by category where the whole category is alike.</summary>
    public Dictionary<string, Dictionary<string, double>> Starts { get; set; } = [];

    private Dictionary<string, FactionDef>? _byId;
    [JsonIgnore] public IReadOnlyDictionary<string, FactionDef> ById => _byId ??= Factions.ToDictionary(f => f.Id);
}

public enum Tier { Hunted, Hostile, Wary, Trusted, Honored, Sworn }

/// <summary>What one faction thinks of a life.</summary>
public sealed class Standing
{
    public double Now { get; set; }
    /// <summary>What deeds changed, those spilled over from other factions included. A quarter of it becomes legacy.</summary>
    public double Changed { get; set; }
    /// <summary>This life did something for or against them itself, so their memory of the soul doesn't fade.</summary>
    public bool Known { get; set; }
    /// <summary>The day of the last small deed, and what small deeds earned on it.</summary>
    public int SmallDay { get; set; } = -1;
    public double SmallToday { get; set; }
    /// <summary>A deed of this life has cost it something here. If it is also Hostile or worse at some time, they hold it against this life until it is Trusted.</summary>
    public bool Hurt { get; set; }
    public bool Grudge { get; set; }
}

/// <summary>Where a life stands with the factions of its world.</summary>
public static class Reputation
{
    /// <summary>Who runs Dawnwick, the only town so far.</summary>
    public const string TownRuler = "the_crown";

    /// <summary>What a newborn starts with: race, karma and legacy.</summary>
    public static double Start(ContentSet c, RaceDef race, SoulRecord? soul, string faction)
    {
        var set = c.Factions; var by = set.Starts.GetValueOrDefault(race.Id) ?? set.Starts.GetValueOrDefault(race.Category); var start = by?.GetValueOrDefault(faction) ?? 0;
        if (soul is not null)
        {
            var f = set.ById[faction]; var k = c.Config.Spec.Karma;
            start += f.Mercy * Karma.Pull(k, soul.Mercy) - f.Cruelty * Karma.Pull(k, soul.Cruelty) + soul.Legacy.GetValueOrDefault(faction);
        }
        return Math.Clamp(start, -set.Rules.StartLimit, set.Rules.StartLimit);
    }

    /// <summary>A life begins, or one from before there was reputation goes on.</summary>
    public static void Begin(LifeState l, SoulRecord? soul)
    {
        l.Standings.Clear(); foreach (var f in l.Content.Factions.Factions) l.Standings[f.Id] = new Standing { Now = Start(l.Content, l.Race, soul, f.Id) };
        foreach (var form in l.FormsTaken) Took(l, form);
    }

    /// <summary>This life has just taken a form. Most change nothing here.</summary>
    internal static void Took(LifeState l, string form)
    {
        Welcomed(l, form);
        var set = l.Content.Factions; if (!set.Rules.AcceptedForms.Contains(form)) return;
        foreach (var f in set.Factions)
        {
            if (f.NeverSoftens || !l.Standings.TryGetValue(f.Id, out var s)) continue;
            if (Start(l.Content, l.Race, null, f.Id) is < 0 and var held) s.Now = Math.Min(set.Rules.StartLimit, s.Now - held);
            if (Rules(l, f.Id)) s.Now = Math.Max(s.Now, set.Rules.AcceptedStartsAt + Math.Min(0, s.Changed));
        }
    }

    /// <summary>With Echo of Ancestors, those who honor what it is hold nothing against its race, its soul or its past lives: they begin at neutral. What this life did counts as before, a broken oath too.</summary>
    private static void Welcomed(LifeState l, string form)
    {
        if (!l.Played || l.Powers.Race.Skills.FirstOrDefault(s => s.Form == form) is not { WelcomedBy.Length: > 0 } skill) return;
        foreach (var f in skill.WelcomedBy) if (l.Standings.TryGetValue(f, out var s) && s.Now < s.Changed) s.Now = s.Changed;
        Oaths.HoldDown(l);
    }

    public static double Of(LifeState l, string faction) => l.Standings.TryGetValue(faction, out var s) ? s.Now : 0;

    public static Tier TierOf(LifeState l, string faction) => TierAt(l.Content.Factions.Rules, Of(l, faction));
    public static Tier TierAt(FactionRules r, double v) => v <= r.Hunted ? Tier.Hunted : v <= r.Hostile ? Tier.Hostile : v < r.Trusted ? Tier.Wary : v < r.Honored ? Tier.Trusted : v < r.Sworn ? Tier.Honored : Tier.Sworn;

    /// <summary>Whether the town lets this life in. It keeps out whoever is Hostile or worse with those who run it, whatever their race, and for a day whoever wouldn't pay a fine.</summary>
    public static bool TownOpen(LifeState l) => TownTier(l, TownRuler) > Tier.Hostile && l.WorldMinutes >= l.OutsideUntil;
    /// <summary>How the towns of a faction deal with this life. With Pack Bond and Apex Predator one that is Hostile only for what it is lets it in and trades as with somebody it is wary of. That ends once its own deeds alone would make it Hostile, or a price is on its head.</summary>
    internal static Tier TownTier(LifeState l, string faction) => TierOf(l, faction) is var tier && tier == Tier.Hostile && l.Played && l.Powers.Race.RefusersTrade && l.Standings[faction].Changed > l.Content.Factions.Rules.Hostile ? Tier.Wary : tier;
    /// <summary>What a gain with one faction is worth to it: the title on show, and Silver Word with the faction it speaks for.</summary>
    private static double Gain(LifeState l, string faction) => Titles.StandingGain(l) * (l.Played ? l.Powers.Race.Standing(faction, 1) : 1);
    /// <summary>The same for any town. A farm or a camp has no gate, and is open to everybody.</summary>
    public static bool TownOpen(LifeState l, string town) => town == People.TownHome ? TownOpen(l) : l.Content.People.Towns.Towns.Find(t => t.Id == town) is not { } t || TownTier(l, t.Faction) > Tier.Hostile && l.WorldMinutes >= l.Towns.ShutUntil.GetValueOrDefault(town);
    /// <summary>Whether a faction runs a town in the world of this life.</summary>
    internal static bool Rules(LifeState l, string faction) => faction == TownRuler || l.World is { } w && l.Content.Lands.Facts(w.Seed) is var world && l.Content.People.Towns.Towns.Exists(t => t.Faction == faction && l.Content.Lands.Lands.Exists(land => land.Areas[0] == t.Id && world.Has(land.Id)));
    /// <summary>The faction that runs a town.</summary>
    public static string RulerOf(ContentSet c, string town) => c.People.Towns.Towns.Find(t => t.Id == town)?.Faction ?? TownRuler;
    /// <summary>The faction that runs the town this life is at.</summary>
    public static string RulerHere(LifeState l) => RulerOf(l.Content, l.Towns.Here);

    /// <summary>The gate of the town this life is at stays shut for it, until this minute.</summary>
    internal static void Shut(LifeState l, double until, bool atLeast)
    {
        var town = l.Towns.Here; if (town == People.TownHome) { l.OutsideUntil = atLeast ? Math.Max(l.OutsideUntil, until) : until; return; }
        l.Towns.ShutUntil[town] = atLeast ? Math.Max(l.Towns.ShutUntil.GetValueOrDefault(town), until) : until;
    }

    /// <summary>The town whose gate shut last for this life.</summary>
    internal static string LastShut(LifeState l) { var last = People.TownHome; var until = l.OutsideUntil; foreach (var (town, minute) in l.Towns.ShutUntil) if (minute > until) (last, until) = (town, minute); return last; }

    /// <summary>A deed for or against a faction. Its friends share half, and its foes take the opposite half, one step and no further.</summary>
    /// <param name="held">The deed can't carry this life past the limit by itself: it was only fighting back.</param>
    /// <returns>What changed, by faction, the one it was done to first.</returns>
    public static List<(string Faction, double By)> Deed(LifeState l, string faction, double by, bool held = false)
    {
        var set = l.Content.Factions; var r = set.Rules; var all = new List<(string, double)>(); if (!l.Standings.TryGetValue(faction, out var first) || by == 0) return all;
        first.Known = true; if (by < 0) first.Hurt = true; var gain = Gain(l, faction); var moved = Move(first, by > 0 ? by * gain : by, held ? r.SpillLimit : 100); if (moved == 0) return all;
        all.Add((faction, moved)); var from = set.ById[faction]; var plain = by > 0 ? moved / gain : moved;   // the title on show and Silver Word help with what is gained, and never adds to what is lost
        foreach (var other in set.Factions)
        {
            if (other.Id == faction) continue;
            var way = from.AgainstAll ? -1 : from.Allies.Contains(other.Id) ? 1 : from.Feuds.Contains(other.Id) ? -1 : 0;
            if (way != 0 && Move(l.Standings[other.Id], way * plain * r.SpillShare * (way * plain > 0 ? Gain(l, other.Id) : 1), r.SpillLimit) is not 0 and var spilled) all.Add((other.Id, spilled));
        }
        Weigh(l, all); return all;
    }

    /// <summary>A wrong is made right. A share of what was lost comes back, and what others gained by it is gone again. That takes nobody lower than they were before, or than anything that spills over would.</summary>
    internal static List<(string Faction, double By)> Undo(LifeState l, IEnumerable<WrongCost> cost, double share)
    {
        var r = l.Content.Factions.Rules; var all = new List<(string, double)>();
        foreach (var c in cost) if (l.Standings.TryGetValue(c.Faction, out var s) && (c.By < 0 ? Move(s, -c.By * share, 100) : Move(s, -c.By, Math.Max(r.SpillLimit, -c.From))) is not 0 and var moved) all.Add((c.Faction, moved));
        Weigh(l, all); return all;
    }

    /// <summary>A faction that was wronged holds a grudge once this life is Hostile to it, and forgives when it is Trusted again.</summary>
    private static void Weigh(LifeState l, List<(string Faction, double By)> changed)
    {
        if (l.Oathbreaker)
        {
            // What somebody gains with those who hate an oathbreaker comes to nothing, and nobody is told of it.
            var had = changed.Select(c => l.Standings[c.Faction].Now).ToList(); Oaths.HoldDown(l);
            for (var i = changed.Count - 1; i >= 0; i--) { var (f, by) = changed[i]; by -= had[i] - l.Standings[f].Now; if (Math.Abs(by) < 1e-9) changed.RemoveAt(i); else changed[i] = (f, by); }
        }
        foreach (var (id, _) in changed)
        {
            var s = l.Standings[id]; var tier = TierOf(l, id); if (s.Hurt && tier <= Tier.Hostile) s.Grudge = true;
            if (s.Grudge && tier >= Tier.Trusted) { s.Grudge = s.Hurt = false; l.Bump(Counters.FactionsForgave); }
        }
    }

    /// <summary>A small deed counts only a few times a day, and takes nobody far.</summary>
    public static List<(string Faction, double By)> SmallDeed(LifeState l, string faction)
    {
        var r = l.Content.Factions.Rules; if (!l.Standings.TryGetValue(faction, out var s)) return [];
        var today = People.DayOf(l); if (s.SmallDay != today) { s.SmallDay = today; s.SmallToday = 0; }
        var by = Math.Min(Math.Min(r.Deeds["small"], r.SmallPerDay - s.SmallToday), (r.SmallUpTo - s.Now) / Gain(l, faction)); if (by <= 0) return [];
        s.SmallToday += by; return Deed(l, faction, by);
    }

    /// <summary>Move toward a limit and never past it. Whoever is past it already stays where they are.</summary>
    private static double Move(Standing s, double by, double limit)
    {
        var before = s.Now; s.Now = by > 0 ? Math.Max(before, Math.Min(limit, before + by)) : Math.Min(before, Math.Max(-limit, before + by)); s.Changed += s.Now - before; return s.Now - before;
    }

    /// <summary>What a faction pays for this life, or 0. Only the Hunted have a price on their heads.</summary>
    public static int Bounty(LifeState l, string faction)
    {
        var r = l.Content.Factions.Rules; var now = Of(l, faction); return now > r.Hunted ? 0 : r.Bounties[Math.Min(r.Bounties.Length - 1, (int)((r.Hunted - now) / r.BountyStep + 1e-9))];
    }

    /// <summary>The bounty on this life was paid, so it isn't Hunted any more. No deed did that, so it doesn't count for what the next lives inherit.</summary>
    internal static List<(string Faction, double By)> PayBounty(LifeState l, string faction)
    {
        if (!l.Standings.TryGetValue(faction, out var s)) return [];
        var by = Move(s, Math.Max(0, l.Content.Factions.Rules.Patrols.Settled - s.Now), 100); s.Changed -= by; return by == 0 ? [] : [(faction, by)];
    }

    /// <summary>What the factions keep of a life that has ended. Their memory of the soul fades first where this life gave them no reason, and then a share of what changed is added.</summary>
    internal static void Remember(SoulRecord soul, LifeState l)
    {
        var r = l.Content.Factions.Rules; var most = l.Content.Config.Spec.Soul.FactionLegacyCap;
        foreach (var (id, s) in l.Standings)
        {
            var kept = soul.Legacy.GetValueOrDefault(id) * (s.Known ? 1 : 1 - r.LegacyFade) + s.Changed * r.LegacyShare;
            if (Math.Abs(kept) < 0.05) soul.Legacy.Remove(id); else soul.Legacy[id] = Math.Clamp(kept, -most, most);
        }
    }
}

/// <summary>
/// Mercy and cruelty, the two tallies that belong to the soul (Numbers tab, Karma values). They count deeds, not affinity: nearly every life earns mercy affinity just by playing, so that can't tell souls apart.
/// A life gathers its own, and they join the soul's when it ends.
/// </summary>
public static class Karma
{
    /// <summary>How strongly one tally pulls, from 0 (no history) toward 1. Mercy never cancels cruelty (Factions tab).</summary>
    public static double Pull(KarmaSpec k, double tally) => tally / (tally + k.Softening);

    /// <summary>An everyday mercy: a foe spared, a stranger healed, a life saved. It counts once in an in-game day. Returns whether it did.</summary>
    public static bool Kindness(LifeState l)
    {
        var today = People.DayOf(l); if (l.KindDay == today) return false;
        l.KindDay = today; l.Mercy += l.Content.Config.Spec.Karma.Kindness; return true;
    }

    /// <summary>Killing someone who had surrendered. Like the everyday mercies, it counts once in an in-game day, or every fighter's soul would end up looking the same.</summary>
    public static bool Heartless(LifeState l)
    {
        var today = People.DayOf(l); if (l.HeartlessDay == today) return false;
        l.HeartlessDay = today; Cruel(l, l.Content.Config.Spec.Karma.SurrenderedKill); return true;
    }

    /// <summary>A town saved from a raid led by a Champion, without killing anybody.</summary>
    public static void SavedATown(LifeState l) => l.Mercy += l.Content.Config.Spec.Karma.TownSavedWithoutKilling;

    /// <summary>Any other cruel deed. These have no daily limit.</summary>
    public static void Cruel(LifeState l, double points) => l.Cruelty += points;
}
