namespace Soulbound.Rules;

/// <summary>
/// One soul as bytes, and back: everything that outlasts a life, its Ways included. It stands beside <see cref="SavedLife"/>, which is the life being lived.
/// Both start with their own version and need nothing else, so a server can keep them as they are.
/// </summary>
public static class SavedSoul
{
    /// <summary>Raise this when something is added, and read it only <c>if (k.Since(...))</c>.</summary>
    private const byte Format = 5;   // 2 added the kind of creature that ended the last life, 3 what the factions remember; from then on karma counts deeds, 4 the last world, 5 what soul quests and Soul skills remember

    public static byte[] Write(ContentSet c, SoulRecord soul) => Keeper.Save(c, Format, k => Keep(k, soul));
    public static SoulRecord Read(ContentSet c, byte[] saved) { var soul = new SoulRecord(); Keeper.Load(c, saved, Format, k => Keep(k, soul)); return soul; }

    private static void Keep(Keeper k, SoulRecord s)
    {
        s.Lives = k.It(s.Lives); s.Depth = k.It(s.Depth); s.EssenceBank = k.It(s.EssenceBank); s.LifetimeEssence = k.It(s.LifetimeEssence); s.Mercy = k.It(s.Mercy); s.Cruelty = k.It(s.Cruelty);
        s.RaceInfluenceCategory = k.It(s.RaceInfluenceCategory); s.LastBirthright = k.It(s.LastBirthright); s.PendingBirthright = k.It(s.PendingBirthright); s.PendingTitle = k.It(s.PendingTitle);
        k.All(s.AffinityMemory, k.Text, k.It); k.All(s.Ways, k.Text, k.It); k.All(s.FirstWords, k.Text, k.Text); k.All(s.LivesWithTitle, k.Text, k.It); k.All(s.DeathsByType, k.Text, k.It);
        k.All(s.PendingEchoes); k.All(s.Codex); k.All(s.BirthrightsHeld); k.All(s.BirthrightsGlimpsed);
        if (k.Since(2)) s.LastKiller = k.It(s.LastKiller);
        // Before, both tallies added up affinity, which nearly every life earns. That number says nothing about deeds, so they begin again.
        if (k.Since(3)) k.All(s.Legacy, k.Text, k.It); else s.Mercy = s.Cruelty = 0;
        if (k.Since(4) && k.It(s.LastWorld is not null)) s.LastWorld = new(k.It(s.LastWorld?.Seed ?? 0), k.It(s.LastWorld?.Land ?? 0));
        if (k.Since(5)) SavedStory.Keep(k, s.Story); else SavedStory.Begin(k.Content, s);
        if (k.Loading) SavedStory.KnowsKiller(k.Content, s);
    }
}
