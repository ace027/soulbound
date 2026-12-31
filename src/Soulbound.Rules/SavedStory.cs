namespace Soulbound.Rules;

/// <summary>What a soul and a life remember for soul quests, oaths and birthrights, as parts of <see cref="SavedSoul"/> and <see cref="SavedLife"/>.</summary>
internal static class SavedStory
{
    /// <summary>What a soul remembers for its quests and skills.</summary>
    public static void Keep(Keeper k, SoulStory s)
    {
        k.All(s.Tally, k.Text, of => { of ??= []; k.All(of, k.Text, k.It); return of; });
        k.All(s.Done); k.All(s.Skills); k.All(s.Kept); k.All(s.Races); k.All(s.Known); k.All(s.OathsCompleted); k.All(s.OathsCarried); s.CountedLives = k.It(s.CountedLives);
        s.CarriedTitle = k.It(s.CarriedTitle); k.All(s.OathBoosts); k.All(s.Touched); k.All(s.Boons, k.Text, k.It);
    }

    /// <summary>
    /// A soul from before there were soul quests. The skills that it has known are in its Codex, so they count.
    /// Nobody wrote down how long its lives were or what they were spent on, so everything else begins at nothing, and no life that is over is looked at again.
    /// </summary>
    public static void Begin(ContentSet c, SoulRecord soul)
    {
        soul.Story.CountedLives = soul.Lives; soul.Story.Known.UnionWith(soul.Codex.Where(id => !c.RaceSkills.ById.ContainsKey(id)));
    }

    /// <summary>What ended a soul's lives has been counted only since there is a vengeance to swear. Of an older soul, only the last is known.</summary>
    internal static void KnowsKiller(ContentSet c, SoulRecord soul) { if (soul.LastKiller is { } killer && c.Creatures.ContainsKey(killer) && soul.Story.CountedLives >= soul.Lives && !soul.Story.Tally.ContainsKey(SoulTally.KilledBy)) SoulQuests.Note(soul.Story, SoulTally.KilledBy, killer); }

    /// <summary>What a life remembers for its oaths and its birthright.</summary>
    public static void Keep(Keeper k, LifeState l)
    {
        var o = l.OathRecord; k.All(o.SleptIn);
        k.All(o.Sworn, s =>
        {
            s = new SwornOath { Id = k.Text(s?.Id!), AtBirth = k.It(s?.AtBirth ?? false), Chosen = k.It(s?.Chosen), Since = k.It(s?.Since ?? 0), Count = k.It(s?.Count ?? 0), Ended = k.It(s?.Ended ?? false), Fulfilled = k.It(s?.Fulfilled ?? false), Warned = k.It(s?.Warned ?? false), Seconds = k.It(s?.Seconds ?? 0), Counted = k.Since(27) && k.It(s?.Counted ?? false) }; return s;
        });
        var g = l.GiftRecord; g.Awakened = k.It(g.Awakened); g.Done = k.It(g.Done); k.All(g.Different); k.All(g.Beaten); k.All(g.Grudges); g.Day = k.It(g.Day);
        g.Skin = k.It(g.Skin); g.SkinUntil = k.It(g.SkinUntil); g.UsedOn = k.It(g.UsedOn); g.Uses = k.It(g.Uses); k.All(g.Faults); g.Stolen = k.It(g.Stolen); g.StolenOn = k.It(g.StolenOn); g.Told = k.It(g.Told); k.All(g.Chests);
        g.Choice = k.Maybe(g.Choice, c => Choice(k, c));
        g.TookBack = k.It(g.TookBack); g.Welcomed = k.It(g.Welcomed); g.UsedWhileDown = k.It(g.UsedWhileDown); g.AlliesBrought = k.It(g.AlliesBrought); g.CompanionBackAt = k.It(g.CompanionBackAt);
        // A piece is one of the things that this life carries, so only its place among them is kept. What it no longer carries is forgotten.
        var things = l.Belongings?.All.ToList() ?? []; var pieces = g.Pieces.Where(p => things.Exists(t => ReferenceEquals(t, p.Piece))).ToList(); var n = k.It(pieces.Count); if (k.Loading) g.Pieces.Clear();
        for (var i = 0; i < n; i++)
        {
            var p = k.Loading ? null : pieces[i]; var at = k.It(p is null ? 0 : things.FindIndex(t => ReferenceEquals(t, p.Piece))); if (at < 0 || at >= things.Count) throw new InvalidDataException("a piece of this life's own work is missing");
            var read = new GiftPiece { Piece = things[at], Since = k.It(p?.Since ?? 0), Level = k.It(p?.Level ?? 0), Name = k.It(p?.Name) }; if (k.Loading) g.Pieces.Add(read);
        }
    }

    private static GiftChoice Choice(Keeper k, GiftChoice? c)
    {
        var q = c?.Quest; q = new HeldQuest { Id = k.Text(q?.Id!), Promised = k.It(q?.Promised ?? false), For = k.It(q?.For), Step = k.It(q?.Step ?? 0), Since = k.It(q?.Since ?? 0), Health = k.It(q?.Health ?? 0) }; var was = c?.Quest ?? q;
        k.All(k.Loading ? q.Parts : was.Parts); k.All(k.Loading ? q.Ways : was.Ways); k.All(k.Loading ? q.Tried : was.Tried, k.Text, k.It);
        var day = k.It(c?.Day ?? 0); var evolutions = k.It(c?.Evolutions ?? 0); c ??= new GiftChoice { Quest = q, Day = day, Evolutions = evolutions };
        c.Coin = k.It(c.Coin); k.All(c.Goods, k.Text, k.It); c.Xp = k.It(c.Xp); k.All(c.Affinity, k.Text, k.It); k.All(c.Counters, k.Text, k.It); k.All(c.Contexts, k.Text, k.It); k.All(c.Standings, k.Text, s => { s ??= new(); s.Now = k.It(s.Now); s.Changed = k.It(s.Changed); s.Hurt = k.It(s.Hurt); s.Grudge = k.It(s.Grudge); return s; });
        c.Mercy = k.It(c.Mercy); c.KindDay = k.It(c.KindDay); c.Payer = k.Text(c.Payer); c.PaidBefore = k.It(c.PaidBefore); c.PaidThen = k.It(c.PaidThen); c.Minute = k.It(c.Minute); return c;
    }
}
