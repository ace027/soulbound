namespace Soulbound.Rules;

/// <summary>
/// The birthrights of people and crafts in a played life (Birthrights tab, "Bonds and people" and "Hearth and craft"). What each does stands in GiftPeople.cs; this asks it at the right moment and counts the deeds.
/// </summary>
public sealed partial class LiveCombat
{
    // ---- Familiar Face -----------------------------------------------------------------------------------------

    /// <summary>Factions that remember this soul meet it more kindly: at the first moment of a life, and once more when the birthright awakens.</summary>
    private void Remembered()
    {
        if (Mirrors || !Holds("familiar_face") || Life.Soul is not { } soul || Gifts.Welcomes(soul) is not { Count: > 0 } kinder) return;
        GiftStirred?.Invoke("familiar_face"); Welcomed?.Invoke(kinder); LooksAtName();
    }
    /// <summary>These factions remember the soul, and stand one step higher with it now.</summary>
    public event Action<IReadOnlyList<string>>? Welcomed;
    /// <summary>What the factions think has changed. A faction that remembers the soul and likes a deed lets the birthright grow, and each one that honors it counts.</summary>
    private void GiftNamed(IEnumerable<(string Faction, double By)> changed)
    {
        if (Mirrors || !Holds("familiar_face")) return; if (changed.Any(c => c.By > 0 && Life.Soul?.Legacy.GetValueOrDefault(c.Faction) > 0)) GiftStirs();
        foreach (var id in Life.Standings.Keys.Where(id => Reputation.TierOf(Life, id) >= Tier.Honored).ToList()) GiftDid("familiar_face", id);
    }

    // ---- crafts ------------------------------------------------------------------------------------------------

    /// <summary>Work is done, ruined or not. What that means to a Steady Forge, a Masterwork Spark, a Brewer's Instinct and a Living Workshop.</summary>
    private void GiftMakes(Recipe work, string? quality, Gear? piece)
    {
        if (Mirrors) return; var steps = Spec.Items.Quality.Keys.ToList(); bool Good(string least) => quality is not null && steps.IndexOf(quality) >= steps.IndexOf(least);
        if (Holds("steady_forge")) { if (Crafting.Risky(Life, work)) GiftStirs(); if (quality is null) { PracticeGift(); GiftStirred?.Invoke("steady_forge"); } if (work.Luck && Good("fine")) GiftDid("steady_forge"); }
        if (Holds("masterwork_spark") && work.Luck) { GiftStirs(); if (Good(GiftPowers.Masterwork)) { PracticeGift(); GiftStirred?.Invoke("masterwork_spark"); GiftDid("masterwork_spark"); } }
        if (Holds("brewers_instinct") && work.Craft == Crafting.Alchemy) { GiftStirs(); if (quality is not null) { PracticeGift(); GiftDid("brewers_instinct", work.Makes); } }
        if (piece is not null) Gifts.Made(piece);
    }

    // ---- Living Workshop ---------------------------------------------------------------------------------------

    /// <summary>A piece the player made and carries has gained a level.</summary>
    public event Action<Gear, int>? PieceGrew;
    private void AdvancePieces(double seconds)
    {
        if (Mirrors || !Holds("living_workshop") || Math.Floor(Time) == Math.Floor(Time - seconds)) return;
        foreach (var piece in Gifts.Ages()) { var (level, _) = Gifts.Known(piece); PracticeGift(); GiftStirred?.Invoke("living_workshop"); PieceGrew?.Invoke(piece, level); if (level >= (int)Value("levels")) GiftDid("living_workshop"); }
        if (Life.Belongings?.Worn.Any(g => !g.Broken && Gifts.Known(g).Level > 0) == true) GiftStirs();
    }
    /// <summary>The player gives a piece that has a level its name.</summary>
    public ItemUse Names(Gear g, string name) => !AtPeace ? ItemUse.NotNow : Life.Belongings?.All.Contains(g) != true || !Gifts.Names(g, GiftPowers.Clean(name)) ? ItemUse.NotHere : ItemUse.Done;

    // ---- Honeyed Words ----------------------------------------------------------------------------------------

    /// <summary>A fight that words have ended: with a foe, or with a band of a quest that would have had to be fought.</summary>
    private void GiftTalkedOut(Foe? foe) { if (Mirrors || !Holds("silver_tongue")) return; PracticeGift(); GiftDid("silver_tongue", foe: foe); }
}
