using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "Boss fights". Every number is in bosses.json. What a boss does with them is in Soulbound.World/BossFight.cs.

public sealed class BossSet
{
    public int SchemaVersion { get; set; }
    public BossRules Rules { get; set; } = new();
    public List<BossDef> Bosses { get; set; } = [];

    [JsonIgnore] public IReadOnlyDictionary<string, BossDef> ById => field ??= Bosses.ToDictionary(b => b.Id);

    internal static void Check(ContentSet c, List<string> errs)
    {
        var set = c.Bosses; var r = set.Rules;
        foreach (var twice in set.Bosses.GroupBy(b => b.Id).Where(g => g.Count() > 1)) errs.Add($"bosses: '{twice.Key}' is there twice"); if (errs.Count > 0 && set.Bosses.DistinctBy(b => b.Id).Count() != set.Bosses.Count) return;
        foreach (var d in c.Creatures.Values.Where(d => d.IsBoss && !set.ById.ContainsKey(d.Id))) errs.Add($"bosses: nothing says how '{d.Id}' fights");
        if (r.Lines is not [var first, var last] || !(first < 1 && last < first && last > 0)) errs.Add("bosses: the two lines between the parts have to fall");
        foreach (var b in set.Bosses)
        {
            void Bad(string what) => errs.Add($"bosses: {b.Id}: {what}");
            if (c.Creatures.GetValueOrDefault(b.Id)?.Tier != "calamity") Bad("is no Calamity among the creatures");
            if (b.Lair <= 0 || b.Run <= 0) Bad("needs a lair and a pace"); if (b.Moves.Count == 0) Bad("has no moves"); if (b.Opening.Length == 0) Bad("nothing opens it");
            if (b.Moves.Select(m => m.Id).Distinct().Count() != b.Moves.Count) Bad("two moves share a name");
            foreach (var m in b.Moves)
            {
                if (m.Warns < (m.Big ? r.BigWarns : r.OrdinaryWarns)) Bad($"'{m.Id}' comes too suddenly");
                if (m.Power > (m.Big ? r.BigPower : 1)) Bad($"'{m.Id}' is too strong");
                if (m.Part is < 1 or > 3) Bad($"'{m.Id}' belongs to no part"); if (m.Length <= 0 && m.Shape != "lair") Bad($"'{m.Id}' has no size");
                if (m.Shape is not ("lane" or "cone" or "circle" or "lair")) Bad($"'{m.Id}' has an unknown shape"); if (m.Place is not ("front" or "behind" or "around" or "under" or "each" or "own")) Bad($"'{m.Id}' has an unknown place");
                if (m.Inflicts is { } s && !c.Config.Spec.Status.Effects.ContainsKey(s)) Bad($"'{m.Id}' brings the unknown state '{s}'");
            }
            foreach (var h in b.Helpers) { if (c.Creatures.GetValueOrDefault(h.Kind) is not { IsBoss: false }) Bad($"unknown helper '{h.Kind}'"); if (h.Most > r.Helpers && !h.MoreThanUsual) Bad($"calls too many of '{h.Kind}'"); }
            foreach (var pull in b.Moves.Where(m => m.Pulls > r.PullMost).Select(m => m.Id)) Bad($"'{pull}' pulls faster than anybody walks");
        }
    }
}

/// <summary>What holds for every boss.</summary>
public sealed class BossRules
{
    /// <summary>The most that one blow takes from somebody of the boss's own level who doesn't guard, as a share of full health. A stronger boss may take more by as much as it is stronger.</summary>
    public double OrdinaryMost { get; set; }
    public double BigMost { get; set; }
    /// <summary>What a boss and its helpers do within so many seconds counts as one big blow, so it never kills somebody who was well.</summary>
    public double AsOneSeconds { get; set; }
    /// <summary>How long a blow is shown before it lands, at least.</summary>
    public double OrdinaryWarns { get; set; }
    public double BigWarns { get; set; }
    /// <summary>How much stronger than an ordinary blow of a Calamity a big one may be.</summary>
    public double BigPower { get; set; }
    /// <summary>Below these shares of its health the second and the third part begin.</summary>
    public double[] Lines { get; set; } = [];
    /// <summary>For so long it says that a new part begins, and hurts nobody.</summary>
    public double SignSeconds { get; set; }
    public double OpenSeconds { get; set; }
    /// <summary>How much more damage it takes while it lies open: 0.5 is half as much again.</summary>
    public double OpenTakesMore { get; set; }
    public double OpenAgainSeconds { get; set; }
    /// <summary>With nobody left standing in its lair for so long it goes back to its place, and so long after that it is whole again.</summary>
    public double EmptySeconds { get; set; }
    public double WholeSeconds { get; set; }
    /// <summary>So many helpers at a time, unless a boss says otherwise.</summary>
    public int Helpers { get; set; }
    /// <summary>Meters a second. Always slower than a walk.</summary>
    public double PullMost { get; set; }
    /// <summary>Meters a second that everybody can count on without a skill, and how long it takes to see where to go. Whoever has to reach a safe place gets the time this needs.</summary>
    public double WalkSpeed { get; set; }
    public double SeesAfter { get; set; }
}

public sealed class BossDef
{
    public string Id { get; set; } = "";
    /// <summary>Meters from the middle of its lair to the rim.</summary>
    public double Lair { get; set; }
    public double Run { get; set; }
    public double Turn { get; set; } = 3;
    public double Bulk { get; set; } = 1.5;
    /// <summary>Seconds between the end of one move and the next.</summary>
    public double Rests { get; set; } = 1;
    /// <summary>How many meters it likes to be away from whom it goes for. 0: as near as it can.</summary>
    public double Keeps { get; set; }
    /// <summary>What players can do to open it, in one word, for the tests and the codex.</summary>
    public string Opening { get; set; } = "";
    /// <summary>Its own numbers, each named after what it means. <see cref="BossDef.Of"/> reads them.</summary>
    public Dictionary<string, double> Numbers { get; set; } = [];
    public List<BossMove> Moves { get; set; } = [];
    public List<BossThing> Things { get; set; } = [];
    public List<BossHelper> Helpers { get; set; } = [];

    public double Of(string name) => Numbers.TryGetValue(name, out var x) ? x : throw new KeyNotFoundException($"{Id} has no number '{name}'");
    public BossMove Move(string id) => Moves.Find(m => m.Id == id) ?? throw new KeyNotFoundException($"{Id} has no move '{id}'");
}

/// <summary>One thing a boss does. It is marked on the ground first, and lands where the mark lies.</summary>
public sealed class BossMove
{
    public string Id { get; set; } = "";
    /// <summary>From which part of the fight on it does this.</summary>
    public int Part { get; set; } = 1;
    /// <summary>lane, cone, circle, or lair: everywhere but at the places that are safe.</summary>
    public string Shape { get; set; } = "circle";
    public double Length { get; set; }
    /// <summary>Meters across for a lane, degrees to each side for a cone.</summary>
    public double Width { get; set; }
    /// <summary>front, behind, around it, under whom it goes for, under each in turn, or own: the boss itself says where.</summary>
    public string Place { get; set; } = "front";
    public double Warns { get; set; }
    public bool Big { get; set; }
    /// <summary>Against an ordinary blow of a Calamity.</summary>
    public double Power { get; set; }
    /// <summary>It only begins this when somebody is no farther away than this, and no nearer than that.</summary>
    public double From { get; set; } = 99;
    public double TooNear { get; set; }
    /// <summary>Seconds until it can do it again. Moves without any come whenever nothing better is ready.</summary>
    public double Every { get; set; }
    /// <summary>A blade or a body, which a guard at the right moment throws back.</summary>
    public bool Melee { get; set; }
    public int Count { get; set; } = 1;
    /// <summary>Seconds between one mark and the next.</summary>
    public double Gap { get; set; }
    /// <summary>Degrees between them.</summary>
    public double Spread { get; set; }
    /// <summary>Meters a second it goes forward as it strikes.</summary>
    public double Lunge { get; set; }
    /// <summary>What it brings to whoever it hits, and for how long.</summary>
    public string? Inflicts { get; set; }
    public double InflictsSeconds { get; set; }
    /// <summary>Meters it throws people back.</summary>
    public double Pushes { get; set; }
    /// <summary>Meters a second it draws people to its middle while the mark lies there.</summary>
    public double Pulls { get; set; }
    /// <summary>The ground stays bad for so many seconds, and takes this power from whoever stands in it each second.</summary>
    public double Leaves { get; set; }
    public double LeavesPower { get; set; }
}

/// <summary>Something that stands in the lair and matters for the fight.</summary>
public sealed class BossThing
{
    public string Kind { get; set; } = "";
    public int Count { get; set; }
    /// <summary>How far from the middle, as a share of the lair.</summary>
    public double Ring { get; set; }
    public double Radius { get; set; }
}

public sealed class BossHelper
{
    public string Kind { get; set; } = "";
    public int Part { get; set; } = 1;
    public int Most { get; set; }
    /// <summary>Allowed to be more than the rule for all bosses says, as approved.</summary>
    public bool MoreThanUsual { get; set; }
    /// <summary>Seconds until fallen ones are called anew.</summary>
    public double Every { get; set; }
    /// <summary>The share of its kind's health it has.</summary>
    public double Health { get; set; } = 1;
}

/// <summary>How a boss strikes one player: which move, and how hard.</summary>
public readonly record struct BossBlow(double Power, bool Big, bool Melee, string? Inflicts = null, double Seconds = 0);
