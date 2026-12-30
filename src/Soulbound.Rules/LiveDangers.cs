namespace Soulbound.Rules;

/// <summary>The dangers of the land in play. <see cref="Hazards"/> decides what comes and when; the caller says where the player is, and draws the marked spot.</summary>
public sealed partial class LiveCombat
{
    private readonly SavedLuck? _hazardDice;
    private string? _endedBy, _lastHazard, _struckBy;

    /// <summary>What is on its way, and how long until it comes. Null when no dice were given, and then nothing ever comes.</summary>
    public Hazards? Dangers { get; }

    /// <summary>Where the player is. The caller sees that, all but the fight.</summary>
    public Surroundings Outside { get; set; } = new("sunfields", 1, Safe: true);
    /// <summary>In a town or a Sanctuary. Only that ends a hazard that goes on hurting.</summary>
    public bool Sheltered { get; set; }

    /// <summary>A hazard goes on hurting until the player reaches a town or Sanctuary, and nobody can rest before that.</summary>
    public bool Lingers => Life.LingeringDamage > 0;
    /// <summary>Seconds of play until it hurts again.</summary>
    public double LingersNextIn => Math.Max(0, LifeEngine.HazardRepeats(Life) - Life.LingeringSeconds);

    /// <summary>Minutes of play for which something that was drunk still counts as prepared in this region.</summary>
    public double PreparedFor => _c.Config.Spec.Hazards.Regions.TryGetValue(Outside.Region, out var land) && Life.Prepared.TryGetValue(land.PreparedBy, out var until) ? Math.Max(0, until - Life.PlayMinutes) : 0;

    /// <summary>Minutes of play for which the torch in hand goes on burning.</summary>
    public double LitFor => Life.Prepared.TryGetValue(Light, out var until) ? Math.Max(0, until - Life.PlayMinutes) : 0;
    private const string Light = "light";
    /// <summary>By hand or in deep water. What was left of that torch is gone, and lighting takes a new one.</summary>
    private void PutOut() => Life.Prepared.Remove(Light);

    /// <summary>The land took this much health: a hazard, or one from before that goes on.</summary>
    public event Action<double>? LandHurt;
    /// <summary>A town or Sanctuary ended what went on hurting.</summary>
    public event Action? Treated;

    /// <summary>Time passes, on the life's clock and out in the land.</summary>
    private void AdvanceLand(double seconds)
    {
        var before = Life.Hp;
        LifeEngine.Advance(Life, seconds / 60, playing: !Fallen);   // the hour spent fallen isn't time lived
        if (Mirrors) { Dangers?.Show(seconds, InFight); Life.LingeringSeconds += Lingers ? seconds : 0; return; }   // the region says what the land does
        if (before > 0)
        {
            if (Sheltered && Lingers) { Life.LingeringDamage = 0; Treated?.Invoke(); }
            LifeEngine.PassHazardTime(Life, seconds); if (Fallen) Dangers?.Clear(); else Dangers?.Advance(seconds, Outside with { InFight = InFight, Prepared = Outside.Prepared || PreparedFor > 0 });
        }
        if (before > Life.Hp) { var damage = before - Life.Hp; Life.Hp = before; Suffers(damage, _lastHazard); LandHurt?.Invoke(damage); if (_struckBy is { } hazard) OutlivesHazard(hazard); }
        _struckBy = null; PassNight(); PassDeeds(seconds);
    }

    /// <summary>Harm that no creature does and no guard, armor or shield stops.</summary>
    private void Suffers(double damage, string? cause)
    {
        if (Mirrors) { Life.Hp = Math.Max(Math.Min(1, Life.Hp), Life.Hp - damage); StopCasting(); return; }   // a good guess, but only the region ends a life
        if (NothingHurts) return; var most = LifeEngine.Derive(Life).MaxHp; Life.Hp = Math.Max(KeepsStanding(null, damage, cause) ? 1 : 0, Life.Hp - damage); StepOut(); Wake(); StopCasting(); StopTaking(); ThrownOff();
        if (InFight) { _result.DamageTaken += damage; _result.MinHpFraction = Math.Min(_result.MinHpFraction, Life.Hp / most); }
        if (Fallen) Falls(null, cause);
    }

    /// <summary>Show what a region says of the dangers of the land.</summary>
    /// <param name="amount">Seconds until it comes, or the health it took.</param>
    public void Show(Omen what, string id, double amount)
    {
        if (!Mirrors) throw new InvalidOperationException("only a mirror shows another fight");
        if (what == Omen.Hurts) LandHurt?.Invoke(amount); else if (what == Omen.Ends) { Life.LingeringDamage = 0; Treated?.Invoke(); }
        else Dangers?.Show(what, id, _c.Config.Spec.Hazards.Regions.Values.Any(r => r.Sudden == id), Outside.DangerTier, amount);
    }

    /// <summary>Tell a region everything the land does.</summary>
    /// <param name="told">What, which one, and seconds until it comes or the health it took.</param>
    public void Listen(Action<Omen, string, double> told)
    {
        LandHurt += damage => told(Omen.Hurts, "", damage); Treated += () => told(Omen.Ends, "", 0); if (Dangers is not { } land) return;
        land.Announced += what => told(Omen.Comes, what.Id, land.SecondsLeft); land.Struck += what => told(Omen.Strikes, what.Id, 0); land.Avoided += what => told(Omen.Misses, what.Id, 0); land.Ignored += what => told(Omen.Nothing, what.Id, 0);
    }
}
