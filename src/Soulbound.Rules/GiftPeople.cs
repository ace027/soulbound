namespace Soulbound.Rules;

/// <summary>Living Workshop: a piece that its bearer made and carries. Whoever connects this saves it with the life, with the piece it belongs to. Nobody else ever gets anything from its level.</summary>
public sealed class GiftPiece
{
    public required Gear Piece { get; init; }
    /// <summary>The minute of play from which it has been carried without a break.</summary>
    public double Since { get; init; }
    /// <summary>0 before the first days are over.</summary>
    public int Level { get; set; }
    /// <summary>What its bearer calls it.</summary>
    public string? Name { get; set; }
}

// Birthrights tab: "Bonds and people", "Hearth and craft", and Threshold.
public sealed partial class GiftPowers
{
    // ---- Threshold ---------------------------------------------------------------------------------------------

    private double _doorsAt = double.NegativeInfinity;
    private bool Hunted => life.Patrol is not null || Patrols.Hunter(life) is not null;
    /// <summary>Not while there is a bounty on it.</summary>
    public bool MayOpenDoors => Is("threshold") && !Hunted;
    private double DoorSeconds => gift.Record.Awakened ? Strong("seconds") : V("seconds");
    private bool DoorsReady(double now) => Is("threshold") && !Hunted && now >= _doorsAt + V("waitSeconds");

    /// <summary>It opens two doors, both where it can see them. Anybody can walk through, foes too. Not while there is a bounty on it.</summary>
    /// <param name="apart">Meters from one door to the other.</param>
    /// <returns>For how many seconds they stand open, or 0 if it can't.</returns>
    public double OpensDoors(double apart, bool bothInSight, double now) { if (!DoorsReady(now) || !bothInSight || apart > V("meters")) return 0; _doorsAt = now; return DoorSeconds; }
    /// <summary>Awakened, once a day and never in a fight, the second door stands at a place in the same land that this life has found.</summary>
    /// <param name="land">The land it is in.</param>
    public double OpensFar(Findable place, string land, bool inFight, double now) { if (!Woke("threshold") || inFight || !DoorsReady(now) || place.Land != land || !life.HasFound(place) || !Uses()) return 0; _doorsAt = now; return DoorSeconds; }

    // ---- Honeyed Words -----------------------------------------------------------------------------------------

    /// <summary>The chance in percent to talk this foe out of the fight, as <see cref="GeneralPowers.TalksDown"/>. Awakened, once a day also without the skill Silver Tongue, or while that has to wait.</summary>
    public int? TalksDown(Foe foe, double meters, double since = double.PositiveInfinity)
    {
        if (skills.TalksDown(foe, meters, since) is { } by) return by; var t = _c.GeneralSkills.ById["silver_tongue"].TalksDown!;
        if (!Woke("silver_tongue") || UsesLeft <= 0 || meters > t.Meters || foe is not { Alive: true, GaveUp: false, Person: null } || foe.Def.IsBoss || !foe.Def.Surrenders || !t.Tiers.Contains(foe.Def.Tier) || foe.Hp < foe.MaxHp) return null;
        var r = _c.People.Rules.Request; return Math.Clamp(r.Start - r.Size[t.Size] + skills.Persuades(null), r.Lowest, r.Highest);
    }
    /// <summary>It begins to talk to this foe. The one of the day is only spent where the skill can't do it.</summary>
    /// <returns>Whether it can.</returns>
    public bool TriesToTalk(Foe foe, double meters, double since = double.PositiveInfinity) => TalksDown(foe, meters, since) is not null && (skills.TalksDown(foe, meters, since) is not null || Uses());

    // ---- Kindred Spirit ----------------------------------------------------------------------------------------

    /// <summary>How fast the Will and motes of an ally come back who is this far from it. Two Kindred Spirits near the same ally don't add up, and it doesn't help itself.</summary>
    public double AlliesRegain(double meters) => Is("kindred_spirit") && meters <= V("meters") ? 1 + V("faster") : 1;

    // ---- Familiar Face -----------------------------------------------------------------------------------------

    /// <summary>Factions that remember good deeds of this soul meet it one step higher, at most Trusted: right after its standing at birth was worked out (<see cref="Reputation.Begin"/>), and once more at the moment it awakens. It is no deed of this life, so nothing of it becomes legacy.</summary>
    /// <returns>Those with whom it stands higher now.</returns>
    public IReadOnlyList<string> Welcomes(SoulRecord soul)
    {
        if (!Is("familiar_face")) return []; var r = _c.Factions.Rules; var higher = new List<string>();
        for (; gift.Record.Welcomed < (gift.Record.Awakened ? 2 : 1); gift.Record.Welcomed++)
            foreach (var (id, s) in life.Standings) if (soul.Legacy.GetValueOrDefault(id) > 0 && Reputation.TierAt(r, s.Now) is < Tier.Trusted and var tier) { s.Now = tier switch { Tier.Hunted => r.Hunted + 1, Tier.Hostile => r.Hostile + 1, _ => r.Trusted }; higher.Add(id); }
        return [.. higher.Distinct()];
    }

    // ---- Spirit Speaker ----------------------------------------------------------------------------------------

    /// <summary>It can talk with the fallen who wait for help, and they with it.</summary>
    public bool HearsFallen => Is("spirit_speaker");
    /// <summary>Awakened, once a day it gives a fallen player more time to be brought back.</summary>
    /// <param name="longer">Somebody has given this fall more time already. That works once for each.</param>
    /// <returns>The minutes.</returns>
    public double GivesTime(bool longer) => Woke("spirit_speaker") && !longer && Uses() ? Strong("minutes") : 0;

    // ---- Commander's Voice -------------------------------------------------------------------------------------

    /// <summary>Strike this one, stand by me, get back. The words of <see cref="GeneralOrders.Kinds"/>.</summary>
    public static readonly IReadOnlyList<string> Orders = ["attack", "stay", "return"];
    private string? _order, _target; private double _orderedAt = double.NegativeInfinity; private readonly HashSet<string> _followed = [];

    /// <summary>How far an order is heard: as far as a battle cry.</summary>
    public double OrderMeters => _c.Config.Assumed.LiveCombat.BattleCryMeters;
    /// <summary>It calls an order. The last one is over with it.</summary>
    /// <param name="target">Names the foe, for an attack.</param>
    public bool Calls(string order, double now, string? target = null) { if (!Is("commanders_voice") || !Orders.Contains(order) || order == "attack" == target is null || now < _orderedAt + V("waitSeconds")) return false; (_order, _target, _orderedAt) = (order, target, now); _followed.Clear(); return true; }
    /// <summary>
    /// What one action is worth of somebody who heard the order: a blow at that foe hurts more, and the way to its caller or out of the fight is faster. Once for each ally and order. It counts as a battle cry, so of the two only the stronger works.
    /// </summary>
    /// <param name="who">Names the ally, never the caller.</param>
    /// <param name="player">Another player. Companions, golems and people of the town only listen to the awakened voice.</param>
    /// <param name="cry">What a battle cry does for the same action.</param>
    public double Follows(string who, bool player, string does, double now, string? target = null, double cry = 1)
    {
        if (_order is null || does != _order || target != _target || now >= _orderedAt + V("seconds") || !player && !gift.Record.Awakened || !Is("commanders_voice") || !_followed.Add(who)) return cry; return Math.Max(cry, 1 + V("more"));
    }

    // ---- crafts ------------------------------------------------------------------------------------------------

    private static int Step(ContentSet c, string quality) => c.Config.Spec.Items.Quality.Keys.ToList().IndexOf(quality);
    /// <summary>
    /// Every way this work can turn out, as <see cref="Crafting.Chances"/>. A Steady Forge, awakened, ruins nothing: it comes out as badly as such work ever does, two steps lower. A Masterwork Spark makes some of it one step better, at most Masterwork, also where its bearer's skill wouldn't reach so far.
    /// </summary>
    /// <param name="oneLower">In a workshop, as <see cref="Crafting.Chances"/>.</param>
    public IReadOnlyList<(string? Quality, double Chance)> Chances(Recipe work, double? oneLower = null)
    {
        var usual = Crafting.Chances(life, work, oneLower); if (!work.Luck) return usual; var ends = new List<(string? Quality, double Chance)>(); void Add(string? q, double chance) { var i = ends.FindIndex(e => e.Quality == q); if (i < 0) ends.Add((q, chance)); else ends[i] = (q, ends[i].Chance + chance); }
        var worst = Woke("steady_forge") ? usual.Where(w => w.Quality is not null).MinBy(w => Step(_c, w.Quality!)).Quality : null; var spark = !Is("masterwork_spark") ? 0 : gift.Record.Awakened ? Strong("chance") : V("chance"); var steps = _c.Config.Spec.Items.Quality.Keys.ToList();
        foreach (var (quality, chance) in usual) { var better = quality is not null && spark > 0 && Step(_c, quality) < Step(_c, Masterwork) ? spark : 0; Add(quality ?? worst, chance * (1 - better)); if (better > 0) Add(steps[Step(_c, quality!) + 1], chance * better); }
        return [.. ends.OrderByDescending(e => e.Quality is null ? -1 : Step(_c, e.Quality))];
    }
    public const string Masterwork = "masterwork";
    /// <summary>Throw the dice for one piece of work.</summary>
    /// <returns>Its quality, or null if it is ruined.</returns>
    public string? Rolls(Recipe work, Random rng, double? oneLower = null) { if (!Is("steady_forge") && !Is("masterwork_spark")) return Crafting.Roll(life, work, rng, oneLower); var ways = Chances(work, oneLower); if (ways.Count == 1) return ways[0].Quality; var at = rng.NextDouble(); foreach (var (quality, chance) in ways) if ((at -= chance) < 0) return quality; return ways[^1].Quality; }
    /// <summary>What ruined work leaves. With a Steady Forge all that went into it, crystals too.</summary>
    public IEnumerable<(string Id, int Count)> Scrap(Recipe work) => Is("steady_forge") ? work.Takes.Select(t => (t.Id, t.Count)) : Crafting.Scrap(_c, work);

    /// <summary>Brewer's Instinct: whether it sees, before it begins, how this brew can turn out.</summary>
    public bool SeesOutcome(Recipe work) => Is("brewers_instinct") && work.Craft == Crafting.Alchemy;
    /// <summary>What a potion does for it when it uses one. With Brewer's Instinct all that lasts for a while lasts longer. What only heals or fills the Core stays as it is.</summary>
    public UseDef Drinks(UseDef potion) => Is("brewers_instinct") && potion.Potion ? potion.Longer(1 + V("longer")) : potion;
    /// <summary>Two potions brewed as one, as <see cref="GeneralPowers.Mixes"/>. Awakened, it can do what a Grand Alchemist does. Being both changes nothing.</summary>
    public (UseDef One, UseDef Other, double Price)? Mixes(string one, string other) => skills.Mixes(one, other) ?? (Woke("brewers_instinct") ? Mixed(one, other, Strong("share")) : null);
    /// <summary>Whether this life can brew the two as one, by a skill or by its birthright.</summary>
    internal static bool MayMix(LifeState l, string one, string other) => l.Powers.Mixes(one, other) is not null || l.GiftRecord.Awakened && !l.AmongOthers && l.Birthright?.Id == "brewers_instinct" && Crafting.Mix(l.Content, one, other) is not null;
    private (UseDef, UseDef, double)? Mixed(string one, string other, double share)
    {
        if (_c.Materials.GetValueOrDefault(one) is not { Use: { Potion: true } a } first || _c.Materials.GetValueOrDefault(other) is not { Use: { Potion: true } b } second) return null;
        if ((first.Plain ?? one) == (second.Plain ?? other) || a.Meters > 0 != b.Meters > 0 || a.Health > 0 && b.Health > 0 || a.Motes > 0 && b.Motes > 0) return null; UseDef Part(UseDef u) => u.Days > 0 || u.Ends.Length > 0 ? u : u.Times(share);
        return (Part(a), Part(b), share * (Outfit.Price(_c, first) + Outfit.Price(_c, second)));
    }

    // ---- Green Thumb -------------------------------------------------------------------------------------------

    /// <summary>How many times as fast its beds ripen, and how many more each of them gives.</summary>
    public (double Faster, int More) Grows => Is("green_thumb") ? (V("faster"), (int)V("more")) : (1, 0);
    /// <summary>Awakened, what it picks at home carries Vita. How many times as much a drink heals, or a dish helps, that is made with one of those.</summary>
    public double Vita => _c.Birthrights["green_thumb"].AwakenedValues["kinder"] + 1;
    public bool GrowsVita => Woke("green_thumb");

    // ---- Hearthkeeper ------------------------------------------------------------------------------------------

    /// <summary>How many times as fast as others it rests at its own fire or in its own house.</summary>
    public double RestsAtHome => Is("hearthkeeper") ? V("faster") : 1;
    /// <summary>So long it has to rest there for a day to count, and to be hidden again after a fight.</summary>
    public double HearthSeconds => _c.Birthrights["hearthkeeper"].Values["seconds"];
    /// <summary>Awakened, nobody who hasn't noticed it yet finds it there.</summary>
    public bool HidesAtHome => Woke("hearthkeeper");

    // ---- Mender ------------------------------------------------------------------------------------------------

    /// <summary>How long mending takes it, anywhere in peace. Moving on or a fight breaks it off, and nothing is spent.</summary>
    public double MendSeconds => Is("mender") ? V("seconds") : 0;
    /// <summary>Whether it can mend this piece now, its own or an ally's, with the kit that anyone needs for it.</summary>
    public ItemUse MayMend(Gear g, bool atPeace) => !Is("mender") || life.Belongings is not { } own ? ItemUse.NotHere : !atPeace ? ItemUse.NotNow : g.Condition >= 1 ? ItemUse.NoNeed : Crafting.Kit(_c, g) is { } kit && own.Goods.ContainsKey(kit.Id) ? ItemUse.Done : ItemUse.NotForSale;
    /// <summary>The piece is mended. That takes one kit from the bag.</summary>
    public ItemUse Mends(Gear g, bool atPeace) { if (MayMend(g, atPeace) is not ItemUse.Done and var why) return why; Spend(Crafting.Kit(_c, g)!.Id); g.Condition = 1; return ItemUse.Done; }
    /// <summary>It mends a construct with one of the kits that work on such a body, more than the kit alone would.</summary>
    /// <param name="health">The share of its health that the other one has.</param>
    /// <returns>The share of health it gives, or 0 if it can't.</returns>
    public double MendsConstruct(string category, double health, string kit, bool atPeace)
    {
        if (!Is("mender") || !atPeace || health is <= 0 or >= 1 || category != "construct" || _c.Materials.GetValueOrDefault(kit) is not { Kind: "kit", Use.Only: "construct" } || life.Belongings?.Goods.ContainsKey(kit) != true) return 0;
        Spend(kit); return Math.Min(V("health"), 1 - health);
    }
    private void Spend(string id) { var goods = life.Belongings!.Goods; if (--goods[id] <= 0) goods.Remove(id); }
    /// <summary>The share of health with which somebody comes back whom it brings back. A skill that gives more counts.</summary>
    public double RevivesWith(double usual) => Woke("mender") ? Math.Max(usual, Strong("health")) : usual;

    // ---- Living Workshop ---------------------------------------------------------------------------------------

    /// <summary>It has made this piece itself. It counts from here on.</summary>
    public void Made(Gear g) { if (Is("living_workshop") && Piece(g) is null) gift.Record.Pieces.Add(new GiftPiece { Piece = g, Since = life.PlayMinutes }); }
    private GiftPiece? Piece(Gear g) => gift.Record.Pieces.Find(p => ReferenceEquals(p.Piece, g));
    /// <summary>Call it now and then, and whenever something leaves the bag. What is no longer worn or in the bag is forgotten, with its name and level.</summary>
    /// <returns>The pieces that have just gained a level: one for each three in-game days of being carried, up to the third.</returns>
    public IReadOnlyList<Gear> Ages()
    {
        if (!Is("living_workshop")) return []; var own = (life.Belongings?.All ?? []).ToHashSet<Gear>(ReferenceEqualityComparer.Instance); gift.Record.Pieces.RemoveAll(p => !own.Contains(p.Piece)); var grown = new List<Gear>();
        foreach (var p in gift.Record.Pieces) if ((int)Math.Min(V("levels"), Math.Floor((life.PlayMinutes - p.Since) / (V("days") * SoulQuests.DayMinutes(_c)) + 1e-9)) is var level && level > p.Level) { p.Level = level; grown.Add(p.Piece); }
        return grown;
    }
    /// <summary>A name without anything that isn't a letter, a digit or one of the few signs that names have.</summary>
    public static string Clean(string name) => string.Join(' ', new string([.. name.Where(ch => char.IsLetterOrDigit(ch) || ch is ' ' or '\'' or '-' or ',' or '.' or '!')]).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    /// <summary>Its bearer names a piece that has a level. The caller has checked the words, as those of the chat.</summary>
    public bool Names(Gear g, string name) { name = name.Trim(); if (!Is("living_workshop") || Piece(g) is not { Level: > 0 } p || name.Length == 0 || name.Length > V("letters")) return false; p.Name = name; return true; }
    public (int Level, string? Name) Known(Gear g) => Is("living_workshop") && Piece(g) is { } p ? (p.Level, p.Name) : (0, null);
    /// <summary>How much better the piece does what it does, for its maker: a weapon's damage, armor's protection.</summary>
    public double Better(Gear g) => Is("living_workshop") && !g.Broken ? 1 + V("perLevel") * Known(g).Level : 1;
}
