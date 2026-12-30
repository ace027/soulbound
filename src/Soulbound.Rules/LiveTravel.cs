namespace Soulbound.Rules;

/// <summary>World tab, "Leyline travel", with first values.</summary>
public sealed class LeylineSpec
{
    /// <summary>What a journey costs. A spirit pays as much Resonance, and nothing while it is wholly on the astral side.</summary>
    public double Motes { get; set; }
    /// <summary>How long one stands still at a shrine before it takes one along.</summary>
    public double Seconds { get; set; }
    /// <summary>Whoever has come this near to a shrine has visited it, and can use it from there.</summary>
    public double VisitMeters { get; set; }
}

public enum LeyUse { Started, NotNow, Hunted, Unknown, NoMotes }

/// <summary>
/// From one shrine to another along the leylines. The rules know which shrines a life has visited and what a journey costs. Where the shrines stand, and whether the player stays at one, the caller knows.
/// </summary>
public sealed partial class LiveCombat
{
    /// <summary>The old wayshrine by Dawnwick. Every life begins beside it, so every life has visited it.</summary>
    public const string Wayshrine = "wayshrine";
    private const string ShrinesSeen = "shrines";
    private string? _leyTo;
    private double _leyAt;

    /// <summary>Where the player is about to go, while they stand still for it. A saved game forgets it, and nothing has been paid by then.</summary>
    public string? LeyTo => _leyTo;
    public double LeyShare => _leyTo is null ? 0 : Math.Clamp(1 - (_leyAt - Time) / Spec.Leylines.Seconds, 0, 1);
    /// <summary>The leylines have taken them. The caller puts them down at that shrine.</summary>
    public event Action<string>? LeyTaken;
    /// <summary>They stopped, or somebody stopped them.</summary>
    public event Action? LeyBroken;

    /// <summary>What a journey costs somebody: motes, or Resonance for a spirit.</summary>
    public static double LeyPrice(LeylineSpec rules, bool spirit, double manifestation) => spirit && manifestation <= 0 ? 0 : rules.Motes;

    public bool Visited(string shrine) => shrine == Wayshrine || Life.HasMet(ShrinesSeen, shrine);
    /// <summary>The player has come to this shrine.</summary>
    /// <returns>Whether that is new.</returns>
    public bool Visit(string shrine) { if (Visited(shrine)) return false; Life.AddDistinct(ShrinesSeen, shrine); return true; }

    private bool LeyHunted => Life.Patrol is not null || Life.Quests.Raid is not null || Patrols.Hunter(Life) is not null;
    private bool LeyStill => AtPeace && !Fallen && !Stuck && !Deep && !Dodging && !Guarding && Taking is null && CurrentSwing is null && CurrentTechnique is null && Handling is null && Work is null && Gathering is null && Courting is null && !Riding;

    /// <summary>Whether the leylines would take the player to a shrine now. If not, it says why.</summary>
    public LeyUse MayTravel(string to) => LeyHunted ? LeyUse.Hunted : !Visited(to) ? LeyUse.Unknown : Life.Motes < Spec.Leylines.Motes ? LeyUse.NoMotes : !AtPeace || Fallen || Stuck || Deep ? LeyUse.NotNow : LeyUse.Started;

    /// <summary>Stand still for the leylines. The motes are only taken when they take the player.</summary>
    public LeyUse StartTravel(string to)
    {
        if (_leyTo is not null) return LeyUse.NotNow; var may = MayTravel(to); if (may != LeyUse.Started) return may;
        LowerGuard(); StopWork(); if (Riding) GetOff(); if (!LeyStill) return LeyUse.NotNow; _leyTo = to; _leyAt = Time + Spec.Leylines.Seconds; return may;
    }

    /// <summary>The player moved. Nothing is lost.</summary>
    public void StopTravel() { if (_leyTo is null) return; _leyTo = null; LeyBroken?.Invoke(); }

    private void AdvanceTravel()
    {
        if (_leyTo is not { } to) return; if (!LeyStill || LeyHunted || Life.Motes < Spec.Leylines.Motes) { StopTravel(); return; } if (Time < _leyAt) return;
        _leyTo = null; Life.Motes -= Spec.Leylines.Motes; LeyTaken?.Invoke(to);
    }
}
