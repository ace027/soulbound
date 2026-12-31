namespace Soulbound.Rules;

/// <summary>Which dangers a region has and how they come. How often, and what they cost, is in <see cref="EnvironmentalDangersConfig"/>.</summary>
public sealed class HazardsSpec
{
    public double SuddenShare { get; set; }
    public double SuddenWarningSeconds { get; set; }
    public double WeatherSenseWarningSeconds { get; set; }
    public double CreepingSeconds { get; set; }
    public double ResistanceMultiplier { get; set; }
    public double LavaPerSecond { get; set; }
    public double FreezingWaterPerSecond { get; set; }
    public double FreezingWaterAfterSeconds { get; set; }
    public Dictionary<string, HazardKind> Kinds { get; set; } = new();
    public Dictionary<string, RegionHazards> Regions { get; set; } = new();
    /// <summary>The region that draws from the lists of all the others.</summary>
    public string AnyRegion { get; set; } = "";
    /// <summary>Regions whose own hazards are under the ground, so they come in dungeons too.</summary>
    public string[] Underground { get; set; } = [];
}

public sealed class HazardKind
{
    /// <summary>Skills that take something off its damage. One is enough, and two do no more.</summary>
    public string[] ResistedBy { get; set; } = [];
    /// <summary>Heat, cold or storm, which Weatherborn ignores.</summary>
    public bool Weather { get; set; }
}

public sealed class RegionHazards
{
    public string Sudden { get; set; } = "";
    public string Creeping { get; set; } = "";
    /// <summary>A potion, or "light".</summary>
    public string PreparedBy { get; set; } = "";
}

/// <summary>Where a body is while time passes.</summary>
/// <param name="Region">One of <see cref="HazardsSpec.Regions"/>, or <see cref="HazardsSpec.AnyRegion"/>.</param>
/// <param name="DangerTier">1 to 5, of this area.</param>
/// <param name="Safe">A town, a Sanctuary, or indoors: no hazard comes here.</param>
/// <param name="Campfire">Beside a lit campfire: it stops a creeping hazard, but keeps none away.</param>
/// <param name="Prepared">What this region asks for is in effect.</param>
/// <param name="Aside">Out of the marked spot of a sudden hazard.</param>
/// <param name="Below">In a dungeon, where no sky is.</param>
public readonly record struct Surroundings(string Region, int DangerTier, bool Safe = false, bool InFight = false, bool Campfire = false, bool Prepared = false, bool Aside = false, bool Below = false);

/// <summary>A hazard that has announced itself.</summary>
public sealed record ComingHazard(string Id, bool Sudden, int DangerTier, double Warning);

/// <summary>What becomes of a danger of the land: it announces itself, hits, passes by, or comes to nothing for this life. The last two are said of one from before: it hurt again, or a shelter ended it.</summary>
public enum Omen : byte { Comes, Strikes, Misses, Nothing, Hurts, Ends }

/// <summary>
/// The dangers of the land for one life. The hourly chance adds up until a hazard is due. It waits for a fight to end, announces itself, and then comes.
/// It needs dice of its own, so that a fight never changes when the next one is due.
/// </summary>
public sealed class Hazards
{
    private readonly LifeState _life;
    private readonly Random _rng;
    private double _risk, _dueAt, _inCold;

    public Hazards(LifeState life, Random rng) { _life = life; _rng = rng; _dueAt = NextDue(); }

    private HazardsSpec Spec => _life.Content.Config.Spec.Hazards;
    /// <summary>What is on its way, if anything.</summary>
    public ComingHazard? Coming { get; private set; }
    /// <summary>It waits for the fight to end. That has to show, or it seems to come back out of nowhere.</summary>
    public bool Waiting { get; private set; }
    public double SecondsLeft { get; private set; }

    /// <summary>A sign, a sound and a caption belong here.</summary>
    public event Action<ComingHazard>? Announced;
    /// <summary>It hit. The damage is already taken.</summary>
    public event Action<ComingHazard>? Struck;
    /// <summary>Sidestepped, or stopped in time.</summary>
    public event Action<ComingHazard>? Avoided;
    /// <summary>It came, and this life takes no harm from its kind.</summary>
    public event Action<ComingHazard>? Ignored;

    /// <summary>Show what a region says is coming, or what became of it. For a mirror of a fight, which rolls no dice itself.</summary>
    /// <param name="seconds">How long until it comes.</param>
    internal void Show(Omen what, string id, bool sudden, int tier, double seconds)
    {
        var it = what == Omen.Comes || Coming?.Id != id ? new ComingHazard(id, sudden, tier, what == Omen.Comes ? Math.Max(0.1, seconds) : 0) : Coming; Clear();
        if (what == Omen.Comes) { Coming = it; SecondsLeft = Math.Max(0, seconds); }
        (what switch { Omen.Comes => Announced, Omen.Strikes => Struck, Omen.Misses => Avoided, _ => Ignored })?.Invoke(it);
    }

    /// <summary>Time passes for a mirror. The region says when it comes, so here it only comes nearer.</summary>
    internal void Show(double seconds, bool inFight)
    {
        if (Coming is null) return; Waiting = !Coming.Sudden && inFight; if (!Waiting) SecondsLeft = Math.Max(0, SecondsLeft - seconds);
    }

    /// <summary>Whoever listened to the one before listens to this one.</summary>
    internal void Replace(Hazards before) { Announced = before.Announced; Struck = before.Struck; Avoided = before.Avoided; Ignored = before.Ignored; }

    private double NextDue() => -Math.Log(1 - _rng.NextDouble());

    /// <summary>Time passes outdoors. How finely it is cut makes no difference to when a hazard comes.</summary>
    public void Advance(double seconds, in Surroundings here)
    {
        if (Coming is { } coming) { Approach(coming, seconds, here); return; }
        if (here.Safe) return;
        var d = _life.Content.Config.Spec.EnvironmentalDangers; var tier = Math.Clamp(here.DangerTier, 1, d.ChancePerHourOutdoors.Length);
        if (_risk < _dueAt) _risk -= Math.Log(1 - d.ChancePerHourOutdoors[tier - 1] * (here.Prepared ? d.PreparationChanceMultiplier : 1)) * seconds / 3600;
        if (_risk < _dueAt || here.InFight) return;

        _risk = 0; _dueAt = NextDue();
        var sudden = _rng.NextDouble() < Spec.SuddenShare; var region = here.Region == Spec.AnyRegion ? Spec.Regions.Values.ElementAt(_rng.Next(Spec.Regions.Count)) : Spec.Regions[here.Region];
        var id = sudden ? region.Sudden : region.Creeping; if (Ignores(_life, id)) { Ignored?.Invoke(new ComingHazard(id, sudden, tier, 0)); return; }
        SecondsLeft = !sudden ? Spec.CreepingSeconds : LifeEngine.IsActive(_life, "weather_sense") ? Spec.WeatherSenseWarningSeconds : Spec.SuddenWarningSeconds;
        Coming = new ComingHazard(id, sudden, tier, SecondsLeft); Announced?.Invoke(Coming);
    }

    private void Approach(ComingHazard coming, double seconds, in Surroundings here)
    {
        if (!coming.Sudden && (here.Safe || here.Campfire)) { Coming = null; Waiting = false; Avoided?.Invoke(coming); return; }
        // A fight that starts while the cold creeps in holds it where it is. A tree that is already falling waits for nobody.
        if (Waiting = !coming.Sudden && here.InFight) return;
        SecondsLeft -= seconds; if (SecondsLeft > 1e-9) return;
        Coming = null; if (coming.Sudden && (here.Aside || here.Safe)) { Avoided?.Invoke(coming); return; }
        LifeEngine.HazardHits(_life, Share(_life, coming.Id, coming.DangerTier), here.Prepared || _life.Powers.PreparedFor(coming.Id)); Struck?.Invoke(coming);
    }

    /// <summary>Weatherborn ignores heat, cold and storm, and some skills a hazard of their own.</summary>
    public static bool Ignores(LifeState l, string hazard) => l.Powers.Shrugs(hazard) || l.Played && l.Powers.Race.FreeOf(hazard) || l.Birthright?.Id == "weatherborn" && l.Content.Config.Spec.Hazards.Kinds[hazard].Weather;

    /// <summary>The share of maximum HP it costs this life.</summary>
    public static double Share(LifeState l, string hazard, int dangerTier)
    {
        var s = l.Content.Config.Spec; var resists = s.Hazards.Kinds[hazard].ResistedBy.Any(id => LifeEngine.IsActive(l, id));
        return s.EnvironmentalDangers.DamageFractionOfMaxHp[dangerTier - 1] * (resists ? s.Hazards.ResistanceMultiplier : 1);
    }

    // ---- dangers of the ground: always visible, and only for those who go in ----------

    /// <summary>The share of maximum HP that freezing water takes in this time. A body warms up as slowly as it cools, so a hop out of the water doesn't start the seconds over.</summary>
    public double Freeze(double seconds, bool inIt, bool prepared)
    {
        if (!inIt || prepared || _life.FormsTaken.Contains("tundra_bear")) { _inCold = Math.Max(0, _inCold - seconds); return 0; }
        var numb = Math.Max(0, _inCold + seconds - Spec.FreezingWaterAfterSeconds); _inCold = Math.Min(Spec.FreezingWaterAfterSeconds, _inCold + seconds);
        return Math.Min(seconds, numb) * Spec.FreezingWaterPerSecond * Resisted("cold_resistance");
    }

    /// <summary>The share of maximum HP that lava takes in this time. The burn comes on top.</summary>
    public double Scorch(double seconds) => _life.Played && _life.Powers.Race.FreeOf("lava") ? 0 : seconds * Spec.LavaPerSecond * Resisted("fire_resistance");

    private double Resisted(string skill) => LifeEngine.IsActive(_life, skill) ? Spec.ResistanceMultiplier : 1;

    /// <summary>After a revival nothing is on its way any more.</summary>
    public void Clear() { Coming = null; Waiting = false; SecondsLeft = 0; _inCold = 0; }

    public void Keep(Keeper k)
    {
        _risk = k.It(_risk); _dueAt = k.It(_dueAt); _inCold = k.It(_inCold); SecondsLeft = k.It(SecondsLeft); Waiting = k.It(Waiting);
        Coming = k.Maybe(Coming, c => new ComingHazard(k.Text(c?.Id ?? ""), k.It(c?.Sudden ?? false), k.It(c?.DangerTier ?? 0), k.It(c?.Warning ?? 0)));
    }
}
