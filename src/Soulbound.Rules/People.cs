using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "People values", and the NPCs section of the Factions tab. Who lives where and every number is in people.json; what they say is in strings.en.json.

/// <summary>A named person: who they are, never what has happened to them.</summary>
public sealed class PersonDef
{
    public string Id { get; set; } = "";
    public string Role { get; set; } = "";
    public string Faction { get; set; } = "";
    public string[] Traits { get; set; } = [];
    public int Level { get; set; } = 1;
    /// <summary>The place they belong to: news spreads through it first.</summary>
    public string Home { get; set; } = "";
    /// <summary>They stand outside the gate, and talk to those the town keeps out.</summary>
    public bool Outside { get; set; }
    public bool Child { get; set; }
    /// <summary>Family and close friends, who grieve for them. It goes both ways.</summary>
    public string[] Close { get; set; } = [];
    /// <summary>How many written people could hold this post. The world's seed picks one. 0 for everybody else.</summary>
    public int OneOf { get; set; }
    /// <summary>The skills they give lessons in.</summary>
    public string[] Teaches { get; set; } = [];
    /// <summary>Where they are by day, in the evening and at night. The client knows where these places lie.</summary>
    public string Work { get; set; } = "";
    public string Evening { get; set; } = "";
    public string Night { get; set; } = "";
    /// <summary>For somebody who came after another: how many held the post before them, and which of the written newcomers they are, counted from 0.</summary>
    [JsonIgnore] public int Came { get; internal init; }
    [JsonIgnore] public int Written { get; internal init; }
    /// <summary>For the people of a seed's town: who the seed picked. Null for everybody who is written by hand, and for newcomers.</summary>
    [JsonIgnore] public Picked? Pick { get; internal init; }
}

/// <summary>Who can come to a town when somebody in it has died: names, and how they talk.</summary>
public sealed class NewcomerRules
{
    public int FirstNames { get; set; }
    public int LastNames { get; set; }
    /// <summary>The traits of each written voice.</summary>
    public string[][] Voices { get; set; } = [];
    [JsonIgnore] public int All => FirstNames * LastNames;
}

public sealed class RequestRules
{
    public int Start { get; set; }
    /// <summary>Points off for each size of request.</summary>
    public Dictionary<string, int> Size { get; set; } = new();
    public int Friend { get; set; }
    public int CloseFriend { get; set; }
    /// <summary>For words that fit one of their traits. The same comes off for words that offend one.</summary>
    public int Fits { get; set; }
    public int Lie { get; set; }
    public int LieToSuspicious { get; set; }
    public int ThreatPerLevel { get; set; }
    public int ThreatMost { get; set; }
    public int Lowest { get; set; }
    public int Highest { get; set; }
}

/// <summary>A way of putting a request, and the traits it sits well or badly with.</summary>
public sealed class MannerDef
{
    public string Id { get; set; } = "";
    public string[] Fits { get; set; } = [];
    public string[] Offends { get; set; } = [];
    /// <summary>"lie", "threat", or null for an honest word.</summary>
    public string? Kind { get; set; }
    /// <summary>What asking like this teaches, besides being social.</summary>
    public string[] Tags { get; set; } = [];
}

/// <summary>Something to ask a person for.</summary>
public sealed class RequestDef
{
    public string Id { get; set; } = "";
    public string Size { get; set; } = "";
}

public sealed class PeopleRules
{
    public int MemoriesKept { get; set; }
    /// <summary>What each kind of memory is worth.</summary>
    public Dictionary<string, int> Memories { get; set; } = new();
    /// <summary>Memories nobody passes on.</summary>
    public string[] Private { get; set; } = [];
    public int Friend { get; set; }
    public int CloseFriend { get; set; }
    public int Enemy { get; set; }
    public double GossipHomeDays { get; set; }
    public double GossipFactionDays { get; set; }
    public int Hearsay { get; set; }
    public int LinesInATalk { get; set; }
    /// <summary>How long people mourn, and have no work to give.</summary>
    public double MourningDays { get; set; }
    public double GiftWorth { get; set; }
    public RequestRules Request { get; set; } = new();
    public NewcomerRules Newcomers { get; set; } = new();
    /// <summary>Traits come in pairs, and nobody has both of one.</summary>
    public string[][] Traits { get; set; } = [];
}

public sealed class PeopleSet
{
    public int SchemaVersion { get; set; }
    public PeopleRules Rules { get; set; } = new();
    public List<MannerDef> Manners { get; set; } = [];
    public List<RequestDef> Requests { get; set; } = [];
    /// <summary>The people of Dawnwick and its farms, each written by hand.</summary>
    public List<PersonDef> People { get; set; } = [];
    /// <summary>The other towns, whose people the seed picks.</summary>
    public TownFolkSet Towns { get; set; } = new();

    private Dictionary<string, PersonDef>? _byId;
    /// <summary>After a test has changed the lists.</summary>
    internal void Rebuild() => _byId = null;
    /// <summary>Everybody by their post. Those of the seed's towns have no name and no traits here: ask <see cref="Rules.People.Holder"/> who holds the post in a life's world.</summary>
    [JsonIgnore] public IReadOnlyDictionary<string, PersonDef> ById => _byId ??= People.Concat(Towns.Empty()).ToDictionary(p => p.Id);
}

/// <summary>One thing a person remembers about a soul, and the minute of the soul's life it happened.</summary>
public readonly record struct Memory(string Kind, double Minute);

/// <summary>What has passed between this life and one person.</summary>
public sealed class Acquaintance
{
    public List<Memory> Memories { get; } = [];
    /// <summary>The day of the last word, and how many lines were said on it.</summary>
    public int Day { get; set; } = -1;
    public int Lines { get; set; }
    public int GiftDay { get; set; } = -1;
    /// <summary>The day each request was last tried.</summary>
    public Dictionary<string, int> Asked { get; } = [];
    /// <summary>What they have told, once and for all.</summary>
    public HashSet<string> Told { get; } = [];
    /// <summary>Traits that have shown themselves.</summary>
    public HashSet<string> Seen { get; } = [];
}

public enum Feeling { Enemy, Stranger, Friend, CloseFriend }

/// <summary>Why a person won't have it, or that they will.</summary>
public enum TalkUse { Done, NotNow, Refused, AskedToday, ToldAlready, NotForThem, WontListen, NotHere, GivenToday, TooLittle, Oath }

/// <summary>What people think of a life, and what a request comes to. Nothing here rolls or changes anything but <see cref="Remember"/>.</summary>
public static class People
{
    public static int DayOf(LifeState l) => DayAt(l, l.WorldMinutes);
    public static int DayAt(LifeState l, double minute) => (int)Math.Floor(minute / l.Content.Config.Spec.Time.InGameDayRealMinutes);

    /// <summary>The name of a person. Of those who could hold a post, the world's seed picks one, and the same world always has the same.</summary>
    public static string Name(ContentSet c, PersonDef p, ulong world)
    {
        if (p.Pick is { } pick) return pick.Name;
        if (p.OneOf > 0) return c.Text("person", p.Id, $"name.{(Pick(p, world) - 1 + p.Came) % p.OneOf + 1}");   // one of the others follows
        var r = c.People.Rules.Newcomers; return p.Came == 0 ? c.Text("person", p.Id, "name") : $"{c.Text("newcomer", "first", $"{p.Written % r.FirstNames + 1}")} {c.Text("newcomer", "last", $"{p.Written / r.FirstNames + 1}")}";
    }

    /// <summary>What a person says. Newcomers have voices of their own, and those who can hold a written post have its words.</summary>
    public static string Words(ContentSet c, PersonDef p, string what) => p.Pick is { } pick ? what == "news" ? c.Text("news", pick.News.Land, pick.News.N) : c.Text(pick.Voice.Kind, pick.Voice.Id, what) : p.Came == 0 || p.OneOf > 0 ? c.Text("person", p.Id, what) : c.Text("newcomer", $"voice.{VoiceOf(c, p.Written) + 1}", what);
    private static int VoiceOf(ContentSet c, int written) { var r = c.People.Rules.Newcomers; return (written * 5 + written / r.FirstNames) % r.Voices.Length; }

    /// <summary>Who holds a post when a life's world begins.</summary>
    public static PersonDef Holder(LifeState l, string post)
    {
        var p = l.Content.People.ById[post]; if (p.Traits.Length > 0) return p; return l.Towns.Folk(l.Content, l.World?.Seed ?? 0).GetValueOrDefault(post, p);
    }

    /// <summary>Who holds a post in this life: whoever always did, or the newcomer. Between the two it is the one who died last.</summary>
    public static PersonDef Now(LifeState l, string post)
    {
        var (many, last) = Losses.Gone(l, post); if (last is null) return Holder(l, post);
        return l.WorldMinutes >= last.Followed ? After(l, post, many, last) : many == 1 ? Holder(l, post) : After(l, post, many - 1, l.Dead[Losses.Key(post, many - 2)]);
    }

    /// <summary>One of the dead, as they were.</summary>
    public static PersonDef Was(LifeState l, string dead)
    {
        var post = Losses.Post(dead); if (post == dead) return Holder(l, post);
        var n = int.Parse(dead[(post.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture); return After(l, post, n, l.Dead[Losses.Key(post, n - 1)]);
    }

    private static PersonDef After(LifeState l, string post, int came, Death before)
    {
        if (before.Next is { } made) return made; var p = Holder(l, post); var c = l.Content; if (p.Pick is { Leader: >= 0 }) return before.Next = Townsfolk.Heir(c, p, p.Faction, came);
        return before.Next = new PersonDef { Id = p.Id, Role = p.Role, Faction = p.Faction, Level = p.Level, Home = p.Home, Outside = p.Outside, OneOf = p.OneOf, Teaches = p.Teaches, Work = p.Work, Evening = p.Evening, Night = p.Night, Traits = p.OneOf > 0 ? p.Traits : c.People.Rules.Newcomers.Voices[VoiceOf(c, before.Follower)], Came = came, Written = before.Follower };
    }

    /// <summary>Which of the written newcomers comes after somebody. The world's seed picks, and nobody comes twice while others are left.</summary>
    internal static int Follower(LifeState l, PersonDef p, ulong world, int many)
    {
        var all = l.Content.People.Rules.Newcomers.All; var z = world ^ (ulong)(many + 1) * 0x9E3779B97F4A7C15UL; foreach (var letter in p.Id) z = (z ^ letter) * 0x100000001B3UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; var at = (int)((z ^ (z >> 27)) % (ulong)all); for (var i = 0; i < all && l.Dead.Values.Any(d => d.Follower == at); i++) at = (at + 1) % all; return at;
    }

    private static int Pick(PersonDef p, ulong world)
    {
        var z = world; foreach (var letter in p.Id) z = (z ^ letter) * 0x100000001B3UL;   // each post is picked for itself
        z ^= z >> 31; return (int)(z % (ulong)p.OneOf) + 1;
    }

    /// <summary>What this person makes of the soul in front of them: their own memories, and a little of what others say.</summary>
    public static int Regard(LifeState l, PersonDef p)
    {
        var own = l.People.TryGetValue(p.Id, out var known) ? Likes(l, known) + known.Memories.Sum(m => Math.Min(0, Worth(l.Content, m.Kind))) : 0;
        return own + Losses.Blamed(l, p) * Worth(l.Content, "kin") + Math.Sign(Heard(l, p)) * l.Content.People.Rules.Hearsay + (Honeyed(l) ? (int)l.Content.Birthrights[l.Birthright!.Id].Values["regard"] : 0);
    }
    /// <summary>Born with Honeyed Words: everybody starts out with a better opinion, and those who are wary ask no more than of somebody they trust. The simulator does without.</summary>
    public static bool Honeyed(LifeState l) => l.Played && l.Birthright?.Id == "silver_tongue";

    /// <summary>What they like the player for. Charm makes it more, and does nothing about what they hold against them.</summary>
    private static int Likes(LifeState l, Acquaintance known) => (int)Math.Floor(known.Memories.Sum(m => Math.Max(0, Worth(l.Content, m.Kind))) * l.Powers.Trust + 1e-9);

    public static Feeling Feels(LifeState l, PersonDef p) => FeelsAt(l.Content, Regard(l, p));
    /// <summary>What an opinion of this much comes to.</summary>
    public static Feeling FeelsAt(ContentSet c, int regard)
    {
        var r = c.People.Rules;
        return regard >= r.CloseFriend ? Feeling.CloseFriend : regard >= r.Friend ? Feeling.Friend : regard <= r.Enemy ? Feeling.Enemy : Feeling.Stranger;
    }

    /// <summary>What has reached them by now, good and bad together. News takes a day to go round a place, and three to reach a faction's people elsewhere.</summary>
    private static int Heard(LifeState l, PersonDef p)
    {
        var rules = l.Content.People.Rules; var day = l.Content.Config.Spec.Time.InGameDayRealMinutes; var sum = 0;
        foreach (var (id, other) in l.People)
        {
            if (id == p.Id || !l.Content.People.ById.TryGetValue(id, out var from)) continue;
            Tells(from, other, l.WorldMinutes);
        }
        void Tells(PersonDef from, Acquaintance about, double until) { var days = NewsDays(l.Content, from, p); foreach (var m in about.Memories) if (l.Since(m.Minute, until) >= days * day && !rules.Private.Contains(m.Kind)) sum += Worth(l.Content, m.Kind); }
        foreach (var (id, d) in l.Dead) if (d.Knew is { } knew) Tells(l.Content.People.ById[Losses.Post(id)], knew, d.Minute);   // the dead tell nothing more
        foreach (var (id, d) in l.Dead) if (!p.Close.Contains(id) && Losses.KnownTo(l, id, d, p)) sum += Worth(l.Content, "kin");
        return sum;
    }

    /// <summary>How many days news from one person takes to reach another.</summary>
    internal static double NewsDays(ContentSet c, PersonDef from, PersonDef to) => from.Home == to.Home ? c.People.Rules.GossipHomeDays : from.Faction == to.Faction ? c.People.Rules.GossipFactionDays : double.PositiveInfinity;

    private static int Worth(ContentSet c, string memory) => c.People.Rules.Memories.GetValueOrDefault(memory);

    public static Acquaintance Known(LifeState l, PersonDef p) { if (!l.People.TryGetValue(p.Id, out var known)) l.People[p.Id] = known = new Acquaintance(); return known; }

    /// <summary>They will remember this. Only the strongest memories stay; of equally strong ones, the newer.</summary>
    public static void Remember(LifeState l, PersonDef p, string kind)
    {
        var known = Known(l, p); var kept = known.Memories; kept.Add(new Memory(kind, l.WorldMinutes)); if (kept.Count > l.Content.People.Rules.MemoriesKept) kept.Remove(kept.MinBy(m => Math.Abs(Worth(l.Content, m.Kind))));   // the first of the weakest, and so the oldest
        if (l.Played && Feels(l, p) >= Feeling.Friend && known.Told.Add(BecameFriend)) l.Bump(LiveCounters.PeopleBefriended);
    }

    /// <summary>Among what they have told: that they became a friend, which counts once in a life, whatever comes after.</summary>
    private const string BecameFriend = "became.friend";

    /// <summary>The chance in a hundred that a request works, put like this. The player sees it before they choose.</summary>
    public static int Chance(LifeState l, PersonDef p, RequestDef request, MannerDef manner, int skill = 0)
    {
        var r = l.Content.People.Rules.Request; var chance = r.Start - r.Size[request.Size] + r.Fits * Math.Sign(p.Traits.Count(manner.Fits.Contains) - p.Traits.Count(manner.Offends.Contains));
        if (manner.Kind == "threat") chance += Math.Clamp((l.LifeLevel - p.Level) * r.ThreatPerLevel, 0, r.ThreatMost);
        else chance += Feels(l, p) switch { Feeling.CloseFriend => r.CloseFriend, Feeling.Friend => r.Friend, _ => 0 } + ByStanding(l, p);
        if (manner.Kind == "lie") chance -= r.Lie + (p.Traits.Contains("suspicious") ? r.LieToSuspicious : 0);
        return Math.Clamp(chance + skill, r.Lowest, r.Highest);
    }

    /// <summary>What standing with their faction does to a request. A threat rests on strength instead.</summary>
    private static int ByStanding(LifeState l, PersonDef p) =>
        l.Content.Factions.Rules.Requests[Reputation.TierOf(l, p.Faction) switch { <= Tier.Hostile => "hostile", Tier.Wary => "wary", Tier.Trusted => "trusted", _ => "honored" }];

    /// <summary>One of the leaders of a faction.</summary>
    public static bool Leads(PersonDef p) => p.OneOf > 0 || p.Pick is { Leader: >= 0 };
    /// <summary>Whether this person speaks to this life at all. Inside a town that is closed to it, nobody does.</summary>
    public static bool Speaks(LifeState l, PersonDef p) => p.Outside || Reputation.TownOpen(l, p.Home);
    public const string TownHome = "dawnwick";

    /// <summary>An enemy gives in to a threat, and answers nothing else. Small talk and gifts can still mend it.</summary>
    public static bool Listens(LifeState l, PersonDef p, MannerDef manner) => manner.Kind == "threat" || Feels(l, p) != Feeling.Enemy;

    /// <summary>The ways a request can be put to this person. Nobody threatens a child.</summary>
    public static IEnumerable<MannerDef> Manners(ContentSet c, PersonDef p) => c.People.Manners.Where(m => m.Kind != "threat" || !p.Child);
}

/// <summary>What came of a request.</summary>
public sealed record Answer(TalkUse Use, bool Works = false, EncounterSummary? Earned = null);

/// <summary>Talking, in a played life. The caller knows who stands close enough. Whatever a request came to is decided here at once, so the caller can save it before showing it.</summary>
public sealed partial class LiveCombat
{
    private TalkUse MayTalk(PersonDef p) => !AtPeace ? TalkUse.NotNow : !People.Speaks(Life, p) ? TalkUse.Refused : TalkUse.Done;

    /// <summary>One more line of a talk. The third of a day is what makes it a talk they remember.</summary>
    private void Line(PersonDef p)
    {
        var known = People.Known(Life, p); var today = People.DayOf(Life); if (known.Day != today) { known.Day = today; known.Lines = 0; }
        if (++known.Lines == _c.People.Rules.LinesInATalk) { People.Remember(Life, p, "talk"); Pleases(); Earns(); }
    }

    /// <summary>Pass the time of day. Returns the trait that shows in what they say, or null if they won't talk.</summary>
    public string? Chat(PersonDef p)
    {
        if (MayTalk(p) != TalkUse.Done) return null;
        var known = People.Known(Life, p); var trait = p.Traits.FirstOrDefault(t => !known.Seen.Contains(t)) ?? p.Traits[(People.DayOf(Life) + (known.Day == People.DayOf(Life) ? known.Lines : 0)) % p.Traits.Length];
        Line(p); known.Seen.Add(trait); Audience(p);
        return trait;
    }

    /// <summary>Whether a request can be tried now, without trying it.</summary>
    /// <param name="manner">How. Null asks for any way at all.</param>
    public TalkUse MayAsk(PersonDef p, RequestDef request, MannerDef? manner = null)
    {
        if (MayTalk(p) is not TalkUse.Done and var why) return why;
        if (!Life.People.TryGetValue(p.Id, out var known)) return TalkUse.Done;
        return known.Told.Contains(request.Id) ? TalkUse.ToldAlready : known.Asked.GetValueOrDefault(request.Id, -1) == People.DayOf(Life) && !MayTryAgain(known.Asked, request.Id, manner) ? TalkUse.AskedToday : TalkUse.Done;
    }

    /// <summary>Whether they were asked for it today already.</summary>
    public bool Asked(PersonDef p, RequestDef request) => Life.People.TryGetValue(p.Id, out var known) && known.Asked.GetValueOrDefault(request.Id, -1) == People.DayOf(Life);

    /// <summary>Ask for something. One try a day for each request and person, or two with the skill for it.</summary>
    public Answer Ask(PersonDef p, RequestDef request, MannerDef manner)
    {
        if (MayAsk(p, request, manner) is not TalkUse.Done and var why) return new Answer(why);
        if (manner.Kind == "threat" && p.Child) return new Answer(TalkUse.NotForThem);
        if (!People.Listens(Life, p, manner)) return new Answer(TalkUse.WontListen);   // and so it isn't the day's try
        if (OathStopsWords(manner)) return new Answer(TalkUse.Oath);
        var chance = Chance(p, request, manner); var works = _rng.NextDouble() * 100 < chance || GiftTries(chance / 100.0); var known = People.Known(Life, p);
        HasTried(known.Asked, request.Id, manner, works); if (works) { known.Told.Add(request.Id); Won(p, manner.Kind); }
        Line(p); if (manner.Kind == "threat") Wronged(p, "threat", Watched?.Invoke() == true); else if (manner.Kind == "lie" && !works) Wronged(p, "lie", true);
        var outcome = works ? Spec.Affinity.Outcome.Success : Spec.Affinity.Outcome.Failure;
        var ev = LifeEngine.AddEvent(Life, All.Bots.ActionTags["persuade"].Concat(manner.Tags), Spec.Affinity.Base["persuade"], 1, Formulas.Context("persuade", p.Id, Region.Id), outcome, Region.DangerTier);
        var earned = new EncounterSummary { Xp = ev.Xp, LevelsGained = LifeEngine.GainXp(Life, ev.Xp) }; earned.NewSkills.AddRange(LifeEngine.CheckUnlocks(Life));
        return new Answer(TalkUse.Done, works, earned);
    }

    /// <summary>What a gift is worth to them: its price when new, and less if it is worn.</summary>
    public double GiftWorth(string material, int count) => Outfit.Price(_c, _c.Materials[material]) * count;
    public double GiftWorth(Gear g) => Outfit.Price(_c, g) * g.Condition;

    /// <summary>Give some of a material. They take one gift a day.</summary>
    public TalkUse Give(PersonDef p, string material, int count)
    {
        if (count < 1 || Life.Belongings is not { } own || own.Goods.GetValueOrDefault(material) < count) return TalkUse.NotHere;
        if (MayGive(p, GiftWorth(material, count)) is not TalkUse.Done and var why) return why;
        Spend(own, material, count); Given(p);
        return TalkUse.Done;
    }

    /// <summary>Give coin. It counts as any other gift does: enough of it, and one a day.</summary>
    public TalkUse GiveCoin(PersonDef p, int coin)
    {
        if (coin < 1 || Life.Belongings is not { } own || own.Coin < coin) return TalkUse.NotHere; if (MayGive(p, coin) is not TalkUse.Done and var why) return why;
        own.Coin -= coin; Given(p); return TalkUse.Done;
    }

    /// <summary>Give a piece from the bag. What a life was born with can't be given away, as it can't be sold.</summary>
    public TalkUse Give(PersonDef p, Gear g)
    {
        if (Life.Belongings is not { } own || !own.Bag.Contains(g) || g.Starting) return TalkUse.NotHere;
        if (MayGive(p, GiftWorth(g)) is not TalkUse.Done and var why) return why;
        own.Bag.Remove(g); Given(p);
        return TalkUse.Done;
    }

    private TalkUse MayGive(PersonDef p, double worth) =>
        MayTalk(p) is not TalkUse.Done and var why ? why : People.Known(Life, p).GiftDay == People.DayOf(Life) ? TalkUse.GivenToday : worth < _c.People.Rules.GiftWorth ? TalkUse.TooLittle : TalkUse.Done;

    private void Given(PersonDef p) { People.Known(Life, p).GiftDay = People.DayOf(Life); Line(p); People.Remember(Life, p, "gift"); Pleases(); Earns(); Tell(Reputation.SmallDeed(Life, p.Faction)); }
}
