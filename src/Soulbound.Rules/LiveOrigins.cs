namespace Soulbound.Rules;

/// <summary>
/// Where some of what a life owns came from: meat and fish that it got itself, and what carries Vita because it grew at home for an awakened Green Thumb. Things of a kind lie together, so only their number is kept, among the counters of the life.
/// What is its own goes first, into the pot and into the mouth. Here is also the home of a Hearthkeeper. Only for whoever plays alone so far.
/// </summary>
public sealed partial class LiveCombat
{
    private const string OwnHunt = "hunted_", OwnVita = "vita_", BegunWith = "under_way_";

    /// <summary>All there is of it, in the bag and in the chest at home.</summary>
    private int Owned(string id) => (Life.Belongings?.Goods.GetValueOrDefault(id) ?? 0) + (House?.Chest.Goods.GetValueOrDefault(id) ?? 0);
    private int OfMark(string mark, string id) => Life.Counters.TryGetValue(mark + id, out var n) ? (int)Math.Min(n, Owned(id)) : 0;
    private void Mark(string mark, string id, double by) { var n = Life.Counter(mark + id) + by; if (n > 0) Life.Counters[mark + id] = n; else Life.Counters.Remove(mark + id); }
    /// <summary>Some of it is gone for good. No more can be its own than what is left. What was only laid down may come back, so that isn't told here.</summary>
    private void Forgets(string id) { foreach (var mark in (string[])[OwnHunt, OwnVita]) if (Life.Counters.TryGetValue(mark + id, out var n) && Owned(id) is var left && n > left) Mark(mark, id, left - n); }

    /// <summary>What was somebody else's. It can't stand in for something of one's own that was lost on the way.</summary>
    private Find TakesOthers(Find find) { foreach (var id in find.Goods.Keys) Forgets(id); return Take(find); }

    /// <summary>How many of these are meat or fish the player got themselves, or were made of nothing else.</summary>
    public int HasHunted(string id) => OfMark(OwnHunt, id);
    /// <summary>How many of these carry Vita. They heal more.</summary>
    public int HasVita(string id) => OfMark(OwnVita, id);

    private static bool Hunts(MaterialDef m) => m.Kind is "meat" or "fish";
    /// <summary>The player has killed or caught this. It counts even if some of it is too heavy to take at once.</summary>
    private void Hunted(Find find) { if (!Mirrors) foreach (var (id, n) in find.Goods) if (Hunts(_c.Materials[id])) Mark(OwnHunt, id, n); }

    /// <summary>Whether all that goes into this is meat or fish of the player's own.</summary>
    private bool AllHunted(Recipe r) => r.Takes.All(t => Hunts(_c.Materials[t.Id]) && HasHunted(t.Id) >= t.Count);
    /// <summary>Whether something that grew at home for an awakened Green Thumb goes into it.</summary>
    public bool CarriesVita(Recipe r) => r.Craft is Crafting.Cooking or Crafting.Alchemy && r.Takes.Any(t => HasVita(t.Id) > 0);
    /// <summary>The work begins, and takes what it needs. Its own goes in first. Work can be left and taken up again days later, so what went in is remembered with it.</summary>
    private void GoesIn(Recipe r)
    {
        if (r.Craft == Crafting.Cooking && AllHunted(r)) Life.Counters[BegunWith + OwnHunt + r.Id] = 1; if (CarriesVita(r)) Life.Counters[BegunWith + OwnVita + r.Id] = 1;
        foreach (var (id, count) in r.Takes) foreach (var mark in (string[])[OwnHunt, OwnVita]) if (Math.Min(count, OfMark(mark, id)) is > 0 and var n) Mark(mark, id, -n);
    }
    /// <summary>It is done. Null if it was ruined: what can still be used of it is like any other.</summary>
    private void ComesOut(Recipe r, Find? made) { foreach (var mark in (string[])[OwnHunt, OwnVita]) if (Life.Counters.Remove(BegunWith + mark + r.Id) && made is not null) foreach (var (id, n) in made.Goods) Mark(mark, id, n); }
    /// <summary>One of these is eaten or drunk.</summary>
    private void TakesOne(string id) { foreach (var mark in (string[])[OwnHunt, OwnVita]) if (OfMark(mark, id) > 0) Mark(mark, id, -1); }

    // ---- Green Thumb -------------------------------------------------------------------------------------------

    /// <summary>Beds were picked at home.</summary>
    private void GiftGrew(Find find, IReadOnlyList<string> beds)
    {
        if (Mirrors || beds.Count == 0 || !Holds("green_thumb")) return; var vita = Gifts.GrowsVita; if (vita) foreach (var (id, n) in find.Goods) Mark(OwnVita, id, n);
        PracticeGift(); GiftDid("green_thumb", much: find.Goods.Values.Sum()); GiftStirred?.Invoke("green_thumb");
    }

    // ---- Hearthkeeper ------------------------------------------------------------------------------------------

    /// <summary>The day of its own play it last rested at home, for how many seconds it has rested there since that day or a fight began, and that it has shown itself in a fight and hasn't rested there since.</summary>
    private const string HearthDay = "hearth_day", HearthRest = "hearth_rest", HearthSeen = "hearth_seen";
    /// <summary>How many times as fast companions rest here. Without a Hearthkeeper a fire does nothing for them.</summary>
    private double BeastsRest => Holds("hearthkeeper") ? RestTimes : 1;

    /// <summary>An awakened Hearthkeeper is at their own fire or in their own house, where nobody who hasn't noticed them yet finds them. A fight ends that, until they have rested there again.</summary>
    public bool HiddenAtHome => Gifts.HidesAtHome && AtPeace && HearthTimes > 1 && !Life.Counters.ContainsKey(HearthSeen);
    /// <summary>Raiders know where to go, bosses fear nothing, and foes of a quest wait for the player.</summary>
    private bool HiddenFrom(Foe foe) => HiddenAtHome && !foe.Raids && !foe.Def.IsBoss && foe.ForQuest is null;

    private void AdvanceHearth(double seconds)
    {
        if (Mirrors || !Holds("hearthkeeper")) return; var c = Life.Counters;
        if (InFight) { if (!c.ContainsKey(HearthSeen)) c[HearthSeen] = 1; c.Remove(HearthRest); return; }
        if (!AtPeace || HearthTimes <= 1 || Time - _lastBlow < Spec.Healing.RestAfterSeconds) return;
        if (Life.Counter(HearthDay) != Today + 1) { c[HearthDay] = Today + 1; c.Remove(HearthRest); }
        var before = Life.Counter(HearthRest); if (before >= Gifts.HearthSeconds) return; c[HearthRest] = before + seconds; if (before + seconds < Gifts.HearthSeconds) return;
        c.Remove(HearthSeen); PracticeGift(); GiftStirred?.Invoke("hearthkeeper"); GiftDid("hearthkeeper", $"day:{Today}");   // alone nobody else comes, so each day of one's own counts as one guest
    }
}
