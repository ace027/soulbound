namespace Soulbound.Rules;

/// <summary>Numbers tab, "Ferries", with first values.</summary>
public sealed class BoatSpec
{
    /// <summary>What a ride costs. The boat to the lair in the sea takes it once, for there and back.</summary>
    public int Coin { get; set; }
    /// <summary>About how long one is on deck, however far it is.</summary>
    public double Seconds { get; set; }
}

public enum BoatUse { Boarded, NotNow, TooPoor }

public sealed partial class LiveCombat
{
    /// <summary>What it costs to board. Back from the lair in the sea everybody is taken for nothing, so nobody is left there.</summary>
    public int Fare(BoatWay boat, bool back) => boat.Lair && back ? 0 : Spec.Boats.Coin;

    /// <summary>Go aboard, and pay. The jetties serve everybody, also those whom a town keeps out, and those who are hunted.</summary>
    public BoatUse Board(BoatWay boat, bool back)
    {
        if (!AtPeace || Fallen || Stuck || Deep) return BoatUse.NotNow; var fare = Fare(boat, back); if ((Life.Belongings?.Coin ?? 0) < fare) return BoatUse.TooPoor;
        StopWork(); StopTravel(); LowerGuard(); if (Riding) GetOff(); if (Life.Belongings is { } own) own.Coin -= fare; return BoatUse.Boarded;
    }
}
