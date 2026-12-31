namespace Soulbound.Rules;

// Magic tab, "The astral plane", and Numbers tab, "Spirits". Every number that the spec leaves open is under "spirit" in race-skills.json. Nothing in the played game or the simulator uses this yet.

public sealed class SpiritSpec
{
    /// <summary>Resonance that comes back by itself each second: at or below this Manifestation, in peace.</summary>
    public double QuietPerSecond { get; set; }
    public double QuietAtMost { get; set; }
    /// <summary>What one echo gives, as a share of full Resonance, and how long that takes. A blow breaks it off.</summary>
    public double EchoShare { get; set; }
    public double EchoSeconds { get; set; }
    public int EchoesAtAPlace { get; set; }
    /// <summary>In-game days until a place has its echoes again, and the real minutes that the fear of a fight with a death in it stays: one echo, however many died.</summary>
    public double EchoDays { get; set; }
    public double FightEchoMinutes { get; set; }
    /// <summary>What it has left when it is back at its Anchor.</summary>
    public double ReformsWith { get; set; }
    public double AnchorHealth { get; set; }
    public double AnchorMinutes { get; set; }
    /// <summary>What each dispersal costs the Anchor, as a share of its health, at a shrine too, and the in-game days without one after which it is whole again. When the last of it goes, the life ends.</summary>
    public double AnchorLosesEachTime { get; set; }
    public double AnchorMendsDays { get; set; }
    /// <summary>The most that a cast of its own gives back to it, as a share of what that cast took from it.</summary>
    public double CastGivesBack { get; set; }
    /// <summary>The kinds of echo, and the tags that eating one feeds.</summary>
    public Dictionary<string, string[]> Echoes { get; set; } = [];
    /// <summary>From this Manifestation on it can take over things and creatures.</summary>
    public double PossessesFrom { get; set; }
    /// <summary>Wind scatters a body that it scatters down to this, and holds it there for so long.</summary>
    public double ScattersTo { get; set; }
    public double ScatterSeconds { get; set; }
    /// <summary>How far from a wood a Dryad starts to weaken, how much each minute, how far down, and how fast it comes back.</summary>
    public double WoodMeters { get; set; }
    public double FarPerMinute { get; set; }
    public double FarLeaves { get; set; }
    public double NearSeconds { get; set; }
    /// <summary>What each element does to whoever is near it.</summary>
    public Dictionary<string, string> ElementStatus { get; set; } = [];
}

/// <summary>What a life has to remember about being a spirit. Whoever connects it saves it with the life.</summary>
public sealed class SpiritRecord
{
    public double Resonance { get; set; }
    public double Manifestation { get; set; }
    /// <summary>The Manifestation it moves toward.</summary>
    public double Target { get; set; }
    /// <summary>Seconds for which wind still holds it scattered.</summary>
    public double Scattered { get; set; }
    /// <summary>The share of its strength that being far from any wood has taken.</summary>
    public double Faded { get; set; }
    /// <summary>Minutes for which it doesn't fade, wherever it goes.</summary>
    public double RootedFor { get; set; }
    /// <summary>The share of its health that the Anchor has left, and the minute at which it last lost some, without those that passed for the body alone (<see cref="RaceRecord.Skipped"/>).</summary>
    public double Anchor { get; set; } = 1;
    public double AnchorHurtAt { get; set; } = double.NegativeInfinity;
}

/// <summary>Where a spirit is, as far as its body asks. The caller knows the world.</summary>
/// <param name="InWind">A storm blows here, and nothing covers it.</param>
/// <param name="Rooted">It stands rooted in soil.</param>
/// <param name="FromWood">Meters to the nearest wood.</param>
public readonly record struct SpiritMoment(bool InFight = false, bool InSun = false, bool InWind = false, bool Rooted = false, double FromWood = 0);

/// <summary>
/// A body of Resonance, for every life whose category is Spirit by now. Resonance is its health and pays for what it casts, Manifestation says how much of it the world can touch.
/// </summary>
public sealed class SpiritBody(LifeState life, RacePowers powers, SpiritRecord record)
{
    private readonly ContentSet _c = life.Content;
    private SpiritConfig Known => _c.Config.Spec.Spirit;
    private SpiritSpec Rules => _c.RaceSkills.Spirit;

    public SpiritRecord Record => record;
    public double Most => LifeEngine.Derive(life).MaxHp * powers.Health;
    public SpiritBand Band => Formulas.SpiritBandFor(Known, record.Manifestation);
    /// <summary>At 0 it isn't dead: see <see cref="Reform"/>.</summary>
    public bool Dispersed => record.Resonance <= 0;
    /// <summary>It can touch, carry and cast in the world.</summary>
    public bool Touches => record.Manifestation >= Known.DrainStartsAbovePercent;
    /// <summary>The dangers of the land pass a spirit by while it is in the astral plane.</summary>
    public bool InReachOfHazards => Touches;
    public bool CanPossess => record.Manifestation >= Rules.PossessesFrom;
    /// <summary>What it still does and heals, far from any wood.</summary>
    public double Strength => 1 - record.Faded;
    /// <summary>Whether somebody without Sight can see it.</summary>
    /// <param name="loves">They are a close friend of this life.</param>
    public bool SeenBy(bool loves) => Touches || loves && powers.Skills.Any(s => s.SeenByFriends);

    public void Tick(double seconds, SpiritMoment at)
    {
        if (Dispersed) return; var body = powers.Body;
        if (at.InWind) Wind(); record.Scattered = Math.Max(0, record.Scattered - seconds);
        var goal = record.Scattered > 0 ? Math.Min(record.Target, Rules.ScattersTo) : record.Target; var step = Known.ApproachRatePerSecond * 100 * seconds;
        record.Manifestation += Math.Clamp(goal - record.Manifestation, -step, step);
        if (at.InSun && body.SunFades is { } fades) record.Manifestation = Math.Max(0, record.Manifestation - fades * 100 * seconds);
        var free = at.InSun && powers.Skills.Any(s => s.SunHolds) || powers.Skills.Any(s => record.Resonance < s.HoldsBelow * Most);
        var gains = -(free ? 0 : Formulas.SpiritDrain(Known, record.Manifestation));
        if (!at.InFight && record.Manifestation <= Rules.QuietAtMost) gains += Rules.QuietPerSecond;
        if (at.Rooted && powers.Skills.Select(s => s.Roots).OfType<RaceRoots>().LastOrDefault() is { } roots) gains += Most * (at.InFight ? roots.InFight : roots.PerSecond);
        Give(gains * seconds); Fade(seconds, at);
    }

    private void Fade(double seconds, SpiritMoment at)
    {
        if (powers.Body.Forest != true) { record.Faded = 0; return; }
        var minutes = seconds / 60; record.RootedFor = Math.Max(0, record.RootedFor - minutes);
        if (at.FromWood <= Rules.WoodMeters || record.RootedFor > 0) record.Faded = Math.Max(0, record.Faded - (1 - Rules.FarLeaves) * seconds / Rules.NearSeconds);
        else record.Faded = Math.Min(1 - Rules.FarLeaves, record.Faded + Rules.FarPerMinute * minutes * (powers.Body.FarTimes ?? 1));
    }
    /// <summary>It has stood rooted for as long as <see cref="RaceFarFree.RootedMinutes"/> asks.</summary>
    public void HasRooted(double minutes) { if (powers.Skills.Select(s => s.FarFree).OfType<RaceFarFree>().LastOrDefault() is { } f && minutes >= f.RootedMinutes) record.RootedFor = f.Days * _c.Config.Spec.Time.InGameDayRealMinutes; }

    /// <summary>Strong wind or a wind spell reaches it.</summary>
    public void Wind()
    {
        if (powers.Body.WindScatters != true) return; if (record.Manifestation >= Known.DrainStartsAbovePercent && powers.Skills.Any(s => s.Unscattered)) return;
        record.Manifestation = Math.Min(record.Manifestation, Rules.ScattersTo); record.Scattered = Rules.ScatterSeconds;
    }

    /// <summary>What eating an echo of this kind feeds, as any other deed would.</summary>
    public string[] EchoFeeds(string kind) => Rules.Echoes[kind];
    /// <summary>One echo, taken in whole. A Lamplight's own light, for one, makes more of it.</summary>
    /// <param name="near">What the echo lies near: "light", or nothing.</param>
    /// <returns>The Resonance it gave.</returns>
    public double Echo(string? near = null)
    {
        var more = powers.Skills.Select(s => s.Echoes).OfType<RaceEchoes>().Where(e => e.Near is not null && e.Near == near).Select(e => e.Times).DefaultIfEmpty(1).Max(); var before = record.Resonance; Give(Most * Rules.EchoShare * more); return record.Resonance - before;
    }
    /// <summary>What else it can feed on: "fire" or "corpse". The real minutes until the same one feeds it again, or null if it can't.</summary>
    public double? FeedsOn(string what) => powers.Skills.Select(s => s.Echoes).OfType<RaceEchoes>().LastOrDefault(e => e.From == what)?.AgainMinutes;
    /// <summary>It has broken one of the dead down: an echo, and for some of them a more solid body.</summary>
    public double BreaksDown() { if (FeedsOn("corpse") is null) return 0; record.Manifestation = Math.Min(100, record.Manifestation + 100 * powers.Skills.Sum(s => s.MealsManifest)); return Echo(); }

    /// <summary>A blow or a spell has reached it. The share that passes through a half-present body counts for blows only, and never for an imbued or blessed weapon, or iron against a Fae.</summary>
    public double Struck(double damage, IReadOnlyCollection<string> tags, bool spell, bool physical, bool pierces = false, bool iron = false, RaceMoment at = default)
    {
        var taken = powers.Struck(damage, tags, spell, physical, at).Damage; var burns = iron && powers.Body.IronTaken is > 1;
        if (burns) taken *= powers.Body.IronTaken!.Value; if (physical && !pierces && !burns) taken *= Band.PhysicalTaken; Give(-taken); return taken;
    }

    /// <summary>
    /// It pays for a spell or an art: as much Resonance as anyone pays motes. The last of it can't be spent, and then this is null.
    /// Whatever that cast heals of its own caster has to go through what this returns, never through <see cref="Give"/>. What it heals of others stays whole.
    /// </summary>
    public SpiritCast? Casts(double cost) { if (record.Resonance <= cost || !Touches) return null; record.Resonance -= cost; return new(this, cost * Rules.CastGivesBack); }
    /// <summary>Resonance that comes from anything but a cast of its own: an echo, the soil, somebody else's healing.</summary>
    public void Give(double resonance) => record.Resonance = Math.Clamp(record.Resonance + resonance, 0, Most);

    private double Now => life.WorldMinutes - powers.Record.Skipped;
    /// <summary>What is left of the Anchor, mended if nothing took any of it for long enough.</summary>
    public double Anchor => Now - record.AnchorHurtAt >= Rules.AnchorMendsDays * _c.Config.Spec.Time.InGameDayRealMinutes && record.Anchor > 0 ? 1 : record.Anchor;
    /// <summary>A foe strikes at the Anchor. False if that was the last of it: a spirit that is dispersed then is dead, and any other has to find a new one.</summary>
    public bool AnchorStruck(double damage) { record.Anchor = Math.Max(0, Anchor - damage / Rules.AnchorHealth); record.AnchorHurtAt = Now; return record.Anchor > 0; }
    /// <summary>
    /// It has dispersed. True if it comes back at its Anchor, false if that took the last of the Anchor and the life is over.
    /// The in-game day that it was gone has passed when this returns, for the body alone (<see cref="RacePowers.PassAlone"/>): age and lessons, but no deadline, and never the world's clock.
    /// </summary>
    public bool Reform()
    {
        record.Anchor = Math.Max(0, Anchor - Rules.AnchorLosesEachTime); record.AnchorHurtAt = Now; if (record.Anchor <= 1e-9) return false;
        powers.PassAlone(1);
        record.Resonance = Most * Rules.ReformsWith; record.Manifestation = record.Target = 0; record.Scattered = 0; return true;
    }

    /// <summary>The chance to take over a creature, or null if it can't be taken: it is too strong, too healthy and awake, somebody's body, a boss, or has given up.</summary>
    public double? Contest(Foe foe, bool asleep, double itsResolve)
    {
        if (powers.Skills.Select(s => s.Possesses).OfType<RacePossesses>().FirstOrDefault() is not { } p || !CanPossess || !MayTake(foe, p.Tiers, p.Below, asleep)) return null;
        var mine = LifeEngine.Derive(life).Resolve; return mine / (mine + itsResolve);
    }
    /// <summary>Whose will can be taken at all. Never a player's or a townsperson's, a boss's, or that of somebody who has given up.</summary>
    internal static bool MayTake(Foe foe, string[] tiers, double below, bool asleep) => foe is { Alive: true, GaveUp: false, Person: null } && !foe.Def.IsBoss && tiers.Contains(foe.Def.Tier) && (asleep || foe.Hp < below * foe.MaxHp);
    /// <summary>The spirit steps out of a body it had taken.</summary>
    public void StepsOut() { if (powers.Skills.Select(s => s.Possesses).OfType<RacePossesses>().FirstOrDefault() is { } p) record.Resonance *= 1 - p.Costs; }
}

/// <summary>
/// One cast that a spirit has paid for, with what it may still give back. A spirit pays with its own health, so without this a healing art would feed itself.
/// Keep it for as long as the cast works: a patch of ground, a drain from many foes and a second pulse all share one limit.
/// </summary>
public sealed class SpiritCast(SpiritBody body, double most)
{
    /// <summary>What it may still give back.</summary>
    public double Left { get; private set; } = most;
    /// <summary>The cast heals its own caster by so much.</summary>
    /// <returns>What of it arrived.</returns>
    public double Heals(double amount)
    {
        if (body.Dispersed) return 0; var before = body.Record.Resonance; body.Give(Math.Clamp(amount, 0, Left)); var got = body.Record.Resonance - before; Left -= got; return got;
    }
}

/// <summary>Resonance each second while it stands rooted in soil, in peace and in a fight. Moving ends it.</summary>
public sealed class RaceRoots { public double PerSecond { get; set; } public double InFight { get; set; } }
/// <summary>After standing rooted for so long it doesn't fade for so many in-game days.</summary>
public sealed class RaceFarFree { public double RootedMinutes { get; set; } public double Days { get; set; } }
/// <summary>Near: echoes there give more. From: something else feeds it like an echo, the same one not again for so many real minutes.</summary>
public sealed class RaceEchoes { public string? Near { get; set; } public double Times { get; set; } = 1; public string? From { get; set; } public double AgainMinutes { get; set; } }
/// <summary>Things that fight for it. Power is what one blow of all of them together is worth, at the pace of a sword.</summary>
public sealed class RaceObjects { public int Count { get; set; } public double Power { get; set; } public double Weight { get; set; } public double Seconds { get; set; } }
/// <summary>A creature's body, for a while: below this share of its health, or asleep. Leaving it costs a share of its Resonance.</summary>
public sealed class RacePossesses { public string[] Tiers { get; set; } = []; public double Below { get; set; } public double Seconds { get; set; } public double Costs { get; set; } }
/// <summary>What shows for a while: "paths", "hidden" foes. No distance: the whole region.</summary>
public sealed class RaceReveals { public string What { get; set; } = ""; public double Meters { get; set; } public double Seconds { get; set; } }
/// <summary>It moves there at once, through what is in between, but never into or out of a dungeon, past a sealed door or into a boss's arena. Swaps: with somebody or something it sees there.</summary>
public sealed class RaceBlinks { public double Meters { get; set; } public bool Swaps { get; set; } }
/// <summary>Allies this near mend by this share of their health each second.</summary>
public sealed class RaceAlliesMend { public double PerSecond { get; set; } public double Meters { get; set; } /// <summary>The same in a fight, if it is less there.</summary>
    public double? InFight { get; set; } }
/// <summary>Once per in-game day, an ally this near who would die keeps this share of health instead. It is that ally's one death save of the fight.</summary>
public sealed class RaceSaves { public double Meters { get; set; } public double Health { get; set; } }
/// <summary>Its power heals over this time whoever stands on this ground.</summary>
public sealed class RacePatch { public double Meters { get; set; } public double Seconds { get; set; } }
/// <summary>A wall for a while. Whoever pushes through suffers this.</summary>
public sealed class RaceWall { public double Meters { get; set; } public double Seconds { get; set; } public string Status { get; set; } = ""; /// <summary>It breaks once it has taken this power.</summary>
    public double BreaksAt { get; set; } }
/// <summary>A weapon of an aspect in its hands: its blows deal this much more, as that aspect.</summary>
public sealed class RaceBlade { public string Aspect { get; set; } = ""; public double Seconds { get; set; } public double Share { get; set; } }
/// <summary>Images of itself. A foe strikes one of all at random, and a blow ends it.</summary>
public sealed class RaceCopies { public int Count { get; set; } public double Seconds { get; set; } }
/// <summary>A face that isn't its own. Guards from this level on see through it from near, and bounty patrols always do. An attack or a theft that somebody sees breaks it at once, and then costs standing as usual.</summary>
public sealed class RaceGlamour { public double Minutes { get; set; } public int GuardsFromLevel { get; set; } public double GuardsMeters { get; set; } }
/// <summary>Allies near it move so many times as fast, for a while.</summary>
public sealed class RaceLifts { public double Meters { get; set; } public double Seconds { get; set; } public double Moves { get; set; } = 1; }
/// <summary>Foes that its spores have reached do as it wants, for a while. Only below this share of health, or asleep, and never whom a spirit can't possess. It counts as control, so it gets shorter each time.</summary>
public sealed class RacePuppets { public double Below { get; set; } public int Count { get; set; } public double Seconds { get; set; } public string[] Tiers { get; set; } = []; }
