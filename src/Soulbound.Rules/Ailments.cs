using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "Status effects". What each does is in spec.status; who can inflict one is with the skill, the weapon or the creature.

/// <summary>What one status effect does to the one who has it.</summary>
public sealed class EffectDef
{
    public double Seconds { get; set; }
    /// <summary>Part of a hit's power, dealt a little every second.</summary>
    public bool Harms { get; set; }
    /// <summary>Its harm is a blade's or a body's, not a spell's.</summary>
    public bool Physical { get; set; }
    public bool StopsHealing { get; set; }
    /// <summary>How fast its bearer still moves, and how fast it still attacks and casts.</summary>
    public double Moves { get; set; } = 1;
    public double Acts { get; set; } = 1;
    /// <summary>What becomes of the damage its bearer deals, and how many of its blows miss.</summary>
    public double Deals { get; set; } = 1;
    public double Misses { get; set; }
    /// <summary>Its bearer can't act at all.</summary>
    public bool Helpless { get; set; }
    /// <summary>It runs from whoever did this.</summary>
    public bool Flees { get; set; }
    /// <summary>Any damage ends it.</summary>
    public bool EndsWhenHurt { get; set; }
    /// <summary>It shares the control timer: each one after the last holds shorter.</summary>
    public bool Control { get; set; }
    /// <summary>Tiers of creatures it does nothing to.</summary>
    public string[] NotOn { get; set; } = [];
}

public sealed class StatusSpec
{
    public Dictionary<string, EffectDef> Effects { get; set; } = new();
    /// <summary>How much of its time control holds, the first time, the second and so on. After the last it does nothing, until this many seconds have passed since it ended.</summary>
    public double[] ControlShares { get; set; } = [1];
    public double ControlClearsSeconds { get; set; }
    /// <summary>How much of its time control holds big foes, by tier.</summary>
    public Dictionary<string, double> ControlOnTier { get; set; } = new();
    /// <summary>A shield takes this much for each power, before level and form.</summary>
    public double ShieldPerPower { get; set; }
    public double ShieldSeconds { get; set; }
}

/// <summary>Numbers tab, "Healing, potions and food".</summary>
public sealed class HealingSpec
{
    /// <summary>Health for each power of a healing skill, before level and form.</summary>
    public double PerPower { get; set; }
    /// <summary>Healing over time gives this many times as much in all, over so many seconds.</summary>
    public double OverTimeMore { get; set; } = 1;
    public double OverTimeSeconds { get; set; }
    /// <summary>One potion of any kind in this time.</summary>
    public double PotionWaitSeconds { get; set; }
    /// <summary>Resting begins this long after the last blow.</summary>
    public double RestAfterSeconds { get; set; }
    /// <summary>What healing by skills and by potions is worth in a fight between players, and for how long after the last blow between them.</summary>
    public double SkillsBetweenPlayers { get; set; } = 1;
    public double PotionsBetweenPlayers { get; set; } = 1;
    public double BetweenPlayersSeconds { get; set; }
    /// <summary>What potions and bandages do for a race, or a whole category of races, against 1 for everyone else.</summary>
    public Dictionary<string, double> WorksOn { get; set; } = new();
    /// <summary>What a new life has with it.</summary>
    public Dictionary<string, int> FirstThings { get; set; } = new();
}

/// <summary>What something from the belt does for the one who takes it.</summary>
public sealed class UseDef
{
    /// <summary>Shares of full health and of the whole Core.</summary>
    public double Health { get; set; }
    public double Motes { get; set; }
    /// <summary>How long it takes to take, and over how long it works after that. 0 is at once.</summary>
    public double Seconds { get; set; }
    public double Over { get; set; }
    /// <summary>It shares the wait between potions.</summary>
    public bool Potion { get; set; }
    /// <summary>It can't be used in a fight, and stops working when one begins.</summary>
    public bool OnlyInPeace { get; set; }
    public string[] Ends { get; set; } = [];
    /// <summary>What it counts as against the dangers of a land, if not as itself: a torch is a light.</summary>
    public string? Prepares { get; set; }
    /// <summary>Brings a fallen companion back with this share of its health.</summary>
    public double Revives { get; set; }
    /// <summary>Something it does for a while: "speed", "armor" or "unseen" for its taker, "smoke" or "sleep" to foes within <see cref="Meters"/>. One at a time: a second potion ends the first.</summary>
    public string? Boost { get; set; }
    public double Strength { get; set; }
    public double Lasts { get; set; }
    public double Meters { get; set; }
    /// <summary>In-game days in which it counts as prepared where <see cref="RegionHazards.PreparedBy"/> names it. Beside any boost, because it is no effect in a fight.</summary>
    public double Days { get; set; }
    /// <summary>A meal helps "health", "core" or "rest", by <see cref="Strength"/>, until the next one.</summary>
    public string? Meal { get; set; }
    /// <summary>It is laid on the ground and holds the first who steps on it. A blow of <see cref="Power"/> comes with it, if it has any.</summary>
    public bool Trap { get; set; }
    public double Power { get; set; }
    /// <summary>The only category of races it works on.</summary>
    public string? Only { get; set; }

    /// <summary>The same thing made better or worse: what it gives changes, or how long it lasts if it gives nothing that can be more or less.</summary>
    internal UseDef Times(double by)
    {
        var it = (UseDef)MemberwiseClone(); it.Also = Also?.Times(by); it.Health *= by; it.Motes *= by; it.Strength *= by; it.Power *= by; it.Days *= by; if (Strength <= 0) it.Lasts *= by;
        return it;
    }
    /// <summary>The same thing, and what it does for a while lasts this much longer. What it gives in all is the same.</summary>
    internal UseDef Longer(double by) { var it = (UseDef)MemberwiseClone(); it.Lasts *= by; it.Days *= by; it.Also = Also?.Longer(by); return it; }
    /// <summary>The same thing, but it heals more, and a dish helps more. Nothing else about it changes.</summary>
    internal UseDef Kinder(double by) { var it = (UseDef)MemberwiseClone(); it.Health *= by; if (Meal is not null) it.Strength *= by; it.Also = Also?.Kinder(by); return it; }
    /// <summary>What it does besides, if two potions were brewed as one. The first of them says how it is taken.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public UseDef? Also { get; private set; }
    /// <summary>This and another as one: one drink or one throw, and one wait.</summary>
    internal UseDef With(UseDef other) { var it = (UseDef)MemberwiseClone(); it.Also = other; return it; }
    /// <summary>Every effect it has, the first one first.</summary>
    [JsonIgnore] public IEnumerable<UseDef> Each { get { for (var u = this; u is not null; u = u.Also) yield return u; } }
}

/// <summary>A status effect a skill puts on whoever it hits.</summary>
public sealed class Inflicts
{
    public string Status { get; set; } = "";
    /// <summary>How much of the hit's power is dealt over time instead of at once.</summary>
    public double Share { get; set; }
    /// <summary>How many of them add up. Only a skill that says so stacks.</summary>
    public int Stacks { get; set; } = 1;
}

/// <summary>A creature whose blow is partly plain: this share of it has nothing of these tags of its nature.</summary>
public sealed class PlainBlows { public double Share { get; set; } public string[] Without { get; set; } = []; }

/// <summary>What a creature's blow does besides hurting, and the share of the blow it gives up for that. Of an effect that harms, this share is what it deals over time instead of at once, and it begins only on somebody who doesn't have it yet.</summary>
public sealed class CreatureInflicts
{
    public string Status { get; set; } = "";
    public double Costs { get; set; }
    /// <summary>Only its spells do it, not its blade or body.</summary>
    public bool OnlySpells { get; set; }
}

/// <summary>One status effect that is running.</summary>
public sealed class Ailment
{
    public double Until { get; set; }
    /// <summary>When it began, where several players fight one creature: a blow from before that isn't touched by it. Alone it doesn't matter, because everything happens at one time.</summary>
    public double Since { get; set; } = double.NegativeInfinity;
    /// <summary>For one that harms: when it hurts next, how many times it still will, and with what power each time.</summary>
    public double Next { get; set; }
    public int Left { get; set; }
    public double Power { get; set; }
    public int Stacks { get; set; } = 1;
    /// <summary>The creature that did it, when a player has it.</summary>
    public Foe? By { get; set; }
    /// <summary>Which player did it, when a creature has it: <see cref="LiveCombat.Did"/> knows its own. What it harms is that player's doing.</summary>
    internal object? Whose { get; set; }
}

/// <summary>Everything one body suffers from right now. The rules are the same for players and creatures.</summary>
public sealed class Ailing
{
    public Dictionary<string, Ailment> Running { get; } = [];
    /// <summary>How often control has held this body in a row, and when it last ended.</summary>
    public int Controls { get; set; }
    public double ControlEnds { get; set; } = double.NegativeInfinity;

    public bool Forgettable(StatusSpec s, double now) => Running.Count == 0 && now >= ControlEnds + s.ControlClearsSeconds;

    /// <summary>
    /// An effect begins, or begins again: its time starts over and the stronger one stays. <paramref name="power"/> is what one that harms deals in all. <paramref name="lasts"/> is how much of its time control holds this body.
    /// <paramref name="length"/> is for a skill or a reaction that names its own seconds.
    /// Returns for how many seconds, or 0 if it does nothing.
    /// </summary>
    public double Begin(StatusSpec s, string id, double now, double power = 0, int stacks = 1, double lasts = 1, Foe? by = null, double? length = null, object? whose = null)
    {
        var def = s.Effects[id]; var seconds = length ?? def.Seconds;
        if (def.Control)
        {
            var share = Controlled(s, now); if (share <= 0) return 0;
            seconds *= share * lasts;
        }
        var had = Running.GetValueOrDefault(id); var it = new Ailment { Until = Math.Max(now + seconds, had?.Until ?? 0), Since = had?.Since ?? double.NegativeInfinity, By = by, Whose = whose };
        if (def.Harms)
        {
            it.Left = Math.Max(1, (int)Math.Round(seconds)); it.Next = now + 1; it.Power = Math.Max(power / it.Left, had?.Power ?? 0); if (had is not null && had.Power > power / it.Left) it.Whose = had.Whose;
            if (had is not null) it.Stacks = Math.Max(had.Stacks, Math.Min(stacks, had.Stacks + 1));
        }
        if (def.Control) ControlEnds = Math.Max(ControlEnds, it.Until);
        Running[id] = it;
        return seconds;
    }

    /// <summary>Hold this body for a while. Returns for how long that works: less each time in a row, and after the last not at all.</summary>
    public double Control(StatusSpec s, double seconds, double now, double lasts = 1) => Stagger(s, now, seconds * lasts);

    /// <summary>Something that breaks off what this body does, at once, such as cutting its spell. It counts as control, so it stops working on the same body as often and as long as control does.</summary>
    public bool Interrupt(StatusSpec s, double now)
    {
        if (Controlled(s, now) <= 0) return false;
        ControlEnds = Math.Max(ControlEnds, now);
        return true;
    }

    /// <summary>
    /// A skill or a technique throws this body off balance. That is control like any other: whole the first time, then a half, then a quarter, then not at all until long enough after the last.
    /// A parry, a broken guard and a weapon's last blow are earned another way and don't ask here. Returns for how many of its <paramref name="seconds"/>, or 0 if it stands firm.
    /// </summary>
    public double Stagger(StatusSpec s, double now, double seconds)
    {
        var held = seconds * Controlled(s, now); if (held > 0) ControlEnds = Math.Max(ControlEnds, now + held);
        return held;
    }

    /// <summary>Control takes hold of this body once more. Returns how much of its time it holds, or 0 if it no longer works.</summary>
    private double Controlled(StatusSpec s, double now)
    {
        if (now >= ControlEnds + s.ControlClearsSeconds) Controls = 0;
        return Controls < s.ControlShares.Length ? s.ControlShares[Controls++] : 0;
    }

    public bool Has(string id) => Running.ContainsKey(id);
    /// <summary>Drop what has run its time. One that harms ends with its last hurt instead.</summary>
    public void Fade(StatusSpec s, double now) { foreach (var id in Running.Keys.ToList()) if (!s.Effects[id].Harms && now >= Running[id].Until) Running.Remove(id); }

    private IEnumerable<EffectDef> Defs(StatusSpec s) => Running.Keys.Select(id => s.Effects[id]);
    /// <summary>Of two effects that do the same, the worse one counts.</summary>
    public double Moves(StatusSpec s) => Defs(s).Select(d => d.Moves).Append(1).Min();
    public double Acts(StatusSpec s) => Defs(s).Select(d => d.Acts).Append(1).Min();
    public double Deals(StatusSpec s) => Defs(s).Select(d => d.Deals).Append(1).Min();
    public double Misses(StatusSpec s) => Defs(s).Select(d => d.Misses).Append(0).Max();
    public bool Flees(StatusSpec s) => Defs(s).Any(d => d.Flees);
    public bool StopsHealing(StatusSpec s) => Defs(s).Any(d => d.StopsHealing);
    /// <summary>For how long it still can't act.</summary>
    public double HelplessFor(StatusSpec s, double now) => Running.Where(r => s.Effects[r.Key].Helpless && now >= r.Value.Since).Select(r => r.Value.Until - now).Append(0).Max();
}
