namespace Soulbound.Rules;

/// <summary>What the senses for the way are like in the played game. The simulator reads none of this.</summary>
public sealed class WaysAssumed
{
    /// <summary>How many traps of the same foes count in an in-game day as hidden things found.</summary>
    public int TrapsPerDay { get; set; } = 2;
    /// <summary>How far somebody has to have walked under the open sky since the last change of the weather for the next one to count.</summary>
    public double ShiftMeters { get; set; } = 200;
    /// <summary>How many different things have to be read in an in-game day for Appraisal to learn from it.</summary>
    public int ReadsToLearn { get; set; } = 10;
    /// <summary>Tracks: for how long they last, how near one has to be to see them, how far apart they are, how much of a trail has to be followed, and how near one has to walk to them.</summary>
    public double TrackSeconds { get; set; } = 100;
    public double TrackMeters { get; set; } = 15;
    public double TrackStep { get; set; } = 2;
    public double FollowMeters { get; set; } = 30;
    /// <summary>The same for a trail that leads home after a chase, which is never far.</summary>
    public double FollowHomeMeters { get; set; } = 15;
    public double FollowWithin { get; set; } = 3;
}

/// <summary>
/// The senses for the way: Keen Eye, True Sight, Scent Tracking, Appraisal, Weather Sense, Pathfinding and Foraging, with the deeds that earn them. Where things lie, what the sky does and who walked where, the caller knows.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>What Foraging finds. It stills hunger and does nothing else.</summary>
    public const string WildFood = "wild_food";
    private WaysAssumed WayRules => _c.Config.Assumed.Ways;

    /// <summary>Whether something that grows or lies in the open counts as hidden: what is rare in a land and has one spot there.</summary>
    public static bool Hides(MaterialDef what) => what.Grade is "rare" or "epic" or "legendary" or "crystal";

    // ---- hidden things -------------------------------------------------------------------------------

    private readonly Dictionary<string, int> _trapsFound = [];
    private int _trapsDay = -1;

    /// <summary>The player found a hidden thing: the one spot of something rare in an area, or a secret of a land. Each counts once in a life.</summary>
    public void FindsHidden(string what) { if (Mirrors || Life.HasMet(HiddenThings, what)) return; Life.AddDistinct(HiddenThings, what); Life.Bump(LiveCounters.HiddenItemsFound); Earns(); }
    private const string HiddenThings = "hidden_things";

    /// <summary>The player took up a trap that somebody laid for them.</summary>
    /// <param name="whose">The camp or the band. A few of theirs count in an in-game day.</param>
    public void FindsTrap(string whose)
    {
        if (Mirrors) return; if (_trapsDay != Today) { _trapsDay = Today; _trapsFound.Clear(); } if (_trapsFound.GetValueOrDefault(whose) >= WayRules.TrapsPerDay) return;
        _trapsFound[whose] = _trapsFound.GetValueOrDefault(whose) + 1; Life.Bump(LiveCounters.HiddenItemsFound); Earns();
    }

    /// <summary>A sense showed the player something hidden, a thing and not a creature.</summary>
    public void Uncovered() => Practised(s => s.Unveils is { Only: "things" or null });

    // ---- tracks --------------------------------------------------------------------------------------

    /// <summary>The player followed the tracks of this creature to where they end. As with other deeds, one far below their own level doesn't count.</summary>
    public void FollowedTrail(Foe left) { if (Mirrors || Fallen || !InEarnest(left)) return; Life.Bump(Counters.TrailsFollowed); Practised(s => s.Tracks is not null); Earns(); }

    // ---- things of worth -----------------------------------------------------------------------------

    private readonly HashSet<string> _read = [];
    private int _readDay = -1;

    /// <summary>The player looked closely at a thing: in the bag, on a stall or on the ground. The same kind in the same quality counts once in an in-game day.</summary>
    /// <param name="like">A material, or a piece of gear as <see cref="Chore.Like"/> writes it.</param>
    /// <returns>Whether there is such a thing.</returns>
    public bool Inspects(string like)
    {
        string kind; if (_c.Materials.ContainsKey(like)) kind = like; else { var parts = like.Split('/'); if (parts.Length != 4 || !_c.Gear.ContainsKey(parts[0]) || !_c.Materials.ContainsKey(parts[1]) || !Spec.Items.Quality.ContainsKey(parts[2])) return false; kind = $"{parts[0]}/{parts[2]}"; }
        if (Mirrors) return true; if (_readDay != Today) { _readDay = Today; _read.Clear(); } GiftReads(kind); if (!_read.Add(kind)) return true;
        Life.Bump(LiveCounters.ItemsInspected); if (_read.Count == WayRules.ReadsToLearn) Practised(s => s.Appraises); Earns(); return true;
    }

    // ---- the sky -------------------------------------------------------------------------------------

    private Weather? _sky;
    private double _underSky;

    /// <summary>The weather where the player is, or null where there is no sky. The caller says it again and again.</summary>
    public void UnderSky(Weather? now)
    {
        if (_sky == now) return; if (now is null) { _sky = null; return; } var met = _sky is not null && InTheWild && !Fallen && _underSky >= WayRules.ShiftMeters; _sky = now; _underSky = 0; if (Mirrors || !met) return;
        Life.Bump(LiveCounters.WeatherShiftsMet); Practised(s => s.WeatherAhead > 0); Earns();
    }

    /// <summary>How the weather will change, as Weather Sense knows it: in how many seconds, and to what. It may stay as it is.</summary>
    public IEnumerable<(double In, Weather What)> SkyAhead(WorldClock clock, double worldSeconds)
    {
        var every = _c.Config.Assumed.LiveWorld.WeatherSeconds; var next = (Math.Floor(worldSeconds / every) + 1) * every; for (var i = 0; i < Powers.WeatherAhead; i++, next += every) yield return (next - worldSeconds, clock.At(next).Now);
    }

    // ---- places --------------------------------------------------------------------------------------

    /// <summary>The player found a place that Pathfinding had shown without a name.</summary>
    public void FoundTheWay() => Practised(s => s.MapMeters > 0);

    // ---- food from the land --------------------------------------------------------------------------

    private double? _foragedAt;
    /// <summary>The player looks for something to eat.</summary>
    public bool Foraging => _foragedAt is not null;
    public double ForagingShare => _foragedAt is { } at && Powers.Forages(true) is { } seconds ? Math.Clamp(1 - (at - Time) / seconds, 0, 1) : 0;
    /// <summary>How long it would take here, or null: no such skill, not here, not now, or found already today.</summary>
    public double? MayForage => AtPeace && !Stuck && !Deep && !Riding && Life.Belongings is not null && Food.GetsHungry(Life) ? Powers.Forages(InTheWild) : null;
    /// <summary>What was found, and what of it was too heavy and lies on the ground now.</summary>
    public event Action<Find, Find>? Foraged;

    public ItemUse Forage()
    {
        if (MayForage is not { } seconds) return ItemUse.NotHere; if (Time < _busyUntil || Dodging || _foragedAt is not null) return ItemUse.NotNow; if (!Outfit.Fits(Life, Outfit.Weight(_c, _c.Materials[WildFood]))) return ItemUse.TooHeavy;
        LowerGuard(); CurrentSwing = null; StopWork(); _foragedAt = _busyUntil = Time + seconds; return ItemUse.Done;
    }
    /// <summary>The player moved away, or something came for them. Nothing is lost, not even the day's find.</summary>
    public void StopForaging() { if (_foragedAt is null) return; _foragedAt = null; _busyUntil = Time; }

    private void AdvanceForaging()
    {
        if (_foragedAt is not { } at) return; if (MayForage is null) { StopForaging(); return; } if (Time < at) return;
        _foragedAt = null; if (Mirrors) return; Powers.Foraged(); Practised(s => s.Forages is not null); var find = new Find(); find.Add(WildFood, 1); var left = Take(find); Foraged?.Invoke(find, left);
    }

    /// <summary>A dish the player cooked is known by how many of its kind they made and haven't eaten. It stays with the life, so what is eaten tomorrow still counts.</summary>
    private static string Cooked(string dish) => $"cooked_{dish}";
    private void Cooks(string dish, int count) => Life.Bump(Cooked(dish), count);

    /// <summary>The player ate. A day on which they ate, and only what they found or cooked themselves, was lived off the land.</summary>
    private void Eats(string dish)
    {
        if (Mirrors) return; var own = dish == WildFood || Life.Counter(Cooked(dish)) > 0; if (own && dish != WildFood) Life.Bump(Cooked(dish), -1);
        LivedOffTheLand(); Life.Counters[EatenOn] = Today; if (!own) Life.Counters[AteOthers] = 1;
    }
    private const string EatenOn = "ate_on_day", AteOthers = "ate_from_others";
    /// <summary>Once a day is over it can be judged.</summary>
    private void LivedOffTheLand()
    {
        if (Mirrors || !Life.Counters.TryGetValue(EatenOn, out var day) || day >= Today) return; var own = Life.Counter(AteOthers) == 0; Life.Counters.Remove(EatenOn); Life.Counters.Remove(AteOthers); if (!own) return;
        Life.Bump(LiveCounters.DaysOffTheLand); Earns();
    }

    private void AdvanceWays() { AdvanceForaging(); LivedOffTheLand(); }
    private void KeepWays(Keeper k)
    {
        var at = k.It(_foragedAt ?? -1); if (k.Loading) _foragedAt = at < 0 ? null : at; _trapsDay = k.It(_trapsDay); k.All(_trapsFound, k.Text, k.It); _readDay = k.It(_readDay); k.All(_read); _underSky = k.It(_underSky); var known = k.It(_sky is not null); var sky = k.It((int)(_sky ?? Weather.Clear)); if (k.Loading) _sky = known ? (Weather)sky : null;
        // Where the player stands is told each step, but only after the first one has moved them. Without this that one would count as walked in a safe place.
        var o = Outside; Sheltered = k.It(Sheltered); Outside = new Surroundings(k.It(o.Region)!, k.It(o.DangerTier), k.It(o.Safe), k.It(o.InFight), k.It(o.Campfire), k.It(o.Prepared), k.It(o.Aside), k.It(o.Below));
    }
}
