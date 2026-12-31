using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "People values", and the NPCs section of the Factions tab, for the towns that the seed lays out. Who runs which town, the posts and the size of every list are in people.json, "towns"; names and words are in strings.en.json.

/// <summary>How long the lists of first and last names are, one number for each time the lists grew.</summary>
public sealed class NameLists
{
    public int[] First { get; set; } = [];
    public int[] Last { get; set; } = [];
}

/// <summary>The written people who could hold a post: the traits of each. What they say is in strings.en.json.</summary>
public sealed class VoiceDef
{
    public int[] Size { get; set; } = [];
    public string[][] Traits { get; set; } = [];
}

/// <summary>The three written leaders of a faction.</summary>
public sealed class LeaderDef
{
    public string Role { get; set; } = "";
    public string[][] Traits { get; set; } = [];
}

/// <summary>A post that every town keeps filled.</summary>
public sealed class PostDef
{
    public string Id { get; set; } = "";
    public string Voice { get; set; } = "";
    /// <summary>Whom they serve, if it isn't the faction that runs the town.</summary>
    public string? Faction { get; set; }
    public int Level { get; set; } = 1;
    public string[] Close { get; set; } = [];
    public string[] Teaches { get; set; } = [];
    public string Work { get; set; } = "";
    public string Evening { get; set; } = "";
    public string Night { get; set; } = "";
    public bool Outside { get; set; }
    public bool Child { get; set; }
}

public sealed class FolkTown
{
    /// <summary>The haven, such as "thornwick".</summary>
    public string Id { get; set; } = "";
    /// <summary>Who runs it, and so whom it keeps out.</summary>
    public string Faction { get; set; } = "";
    public string Names { get; set; } = "";
    /// <summary>What those do who live off the land here.</summary>
    public string[] Workers { get; set; } = [];
}

public sealed class TownFolkSet
{
    /// <summary>How often the lists have grown, counted from 1. A life keeps the number it was born with.</summary>
    public int Lists { get; set; }
    public Dictionary<string, NameLists> Names { get; set; } = new();
    public Dictionary<string, VoiceDef> Voices { get; set; } = new();
    public int[] News { get; set; } = [];
    public Dictionary<string, LeaderDef> Leaders { get; set; } = new();
    /// <summary>The lessons a town's teacher gives, by the faction that runs it.</summary>
    public Dictionary<string, string[]> Teaches { get; set; } = new();
    public List<PostDef> Posts { get; set; } = [];
    public List<FolkTown> Towns { get; set; } = [];

    /// <summary>A list as it was when it had grown this often.</summary>
    internal static int SizeAt(int[] sizes, int lists) => sizes[Math.Clamp(lists, 1, sizes.Length) - 1];

    /// <summary>Every post of every town, without a name or traits: those follow from the world. See <see cref="Townsfolk"/>.</summary>
    internal IEnumerable<PersonDef> Empty()
    {
        foreach (var town in Towns)
        {
            var workers = 0;
            foreach (var p in Posts)
                yield return new PersonDef { Id = Townsfolk.Id(town.Id, p.Id), Role = p.Voice == "worker" ? town.Workers[workers++] : p.Voice, Faction = p.Faction ?? town.Faction, Level = p.Level, Home = town.Id, Outside = p.Outside, Child = p.Child, Close = [.. p.Close.Select(q => Townsfolk.Id(town.Id, q))], Teaches = p.Id == "teacher" ? Teaches.GetValueOrDefault(town.Faction, []) : p.Teaches, Work = p.Work, Evening = p.Evening, Night = p.Night };
        }
    }
}

/// <summary>The one the seed picked for a post: a name, and where their words are written.</summary>
/// <param name="Voice">Such as "voice" and "smith.2".</param>
/// <param name="Leader">Which of a faction's three leaders it is, or -1 for everybody else.</param>
public sealed record Picked(string Name, (string Kind, string Id) Voice, (string Land, string N) News, int Leader = -1);

/// <summary>What a life has done to the towns of its world and keeps, beyond the people it knows. Dawnwick's own gate is <see cref="LifeState.OutsideUntil"/>.</summary>
public sealed class LifeTowns
{
    /// <summary>How long the lists of names and voices were when this world began: <see cref="TownFolkSet.Lists"/>. Whoever this life knows stays who they are when the lists grow.</summary>
    public int Lists { get; set; } = 1;
    /// <summary>Until which minute each town's gate is shut for this life.</summary>
    public SortedDictionary<string, double> ShutUntil { get; } = new(StringComparer.Ordinal);
    /// <summary>The town whose merchants, guards and gates the player deals with now. The caller knows where that is, and it isn't saved.</summary>
    public string Here { get; set; } = People.TownHome;

    private IReadOnlyDictionary<string, PersonDef>? _folk;
    private (ulong Seed, int Lists) _of;
    /// <summary>Everybody as they were when the world began. Worked out once.</summary>
    internal IReadOnlyDictionary<string, PersonDef> Folk(ContentSet c, ulong seed) { if (_folk is null || _of != (seed, Lists)) { _of = (seed, Lists); _folk = Townsfolk.Of(c, seed, Lists); } return _folk; }

    private IReadOnlyDictionary<string, QuestDef>? _errands;
    private ulong _errandsOf;
    /// <summary>Everything the people of these towns could ask for. Worked out once.</summary>
    internal IReadOnlyDictionary<string, QuestDef> Errands(ContentSet c, ulong seed) { if (_errands is null || _errandsOf != seed) { _errandsOf = seed; _errands = Rules.Errands.Of(c, seed); } return _errands; }
    /// <summary>The day of the world on which each errand was last done.</summary>
    public SortedDictionary<string, int> Done { get; } = new(StringComparer.Ordinal);
    internal void Does(LifeState l, string errand) { Done[errand] = l.Quests.BoardDay; _today.Clear(); }
    private readonly Dictionary<string, IReadOnlyList<string>> _today = [];
    private (int Day, int Dead) _listed;
    /// <summary>What a town asks for today. It is drawn again on a new day, and when somebody has died.</summary>
    internal IReadOnlyList<string> Today(LifeState l, string town)
    {
        var now = (l.Quests.BoardDay, l.Dead.Count); if (_listed != now) { _today.Clear(); _listed = now; }
        if (!_today.TryGetValue(town, out var list)) _today[town] = list = Rules.Errands.On(l, town, l.Quests.BoardDay);
        return HasGround is { } has && list.Any(id => !has(Quests.Of(l, id))) ? [.. list.Where(id => has(Quests.Of(l, id)))] : list;
    }
    /// <summary>Whether there is a place for an errand. Around one town in several hundred the ground is too narrow for somebody to be led two ways. The caller knows the land, and it isn't saved.</summary>
    public Func<QuestDef, bool>? HasGround { get; set; }
    public void KeepDone(Keeper k) => k.All(Done, k.Text, k.It);

    /// <summary>The day of the last raid on each town that this life was there for, or that went by without it.</summary>
    public SortedDictionary<string, int> Raided { get; } = new(StringComparer.Ordinal);
    internal void KeepRaids(Keeper k, LifeState l)
    {
        k.All(Raided, k.Text, k.It); var town = k.Text(l.Quests.Raid?.Town ?? People.TownHome); var who = l.Quests.Raid?.Defenders.ToList() ?? []; k.All(who); if (l.Quests.Raid is not { } raid || town == People.TownHome) return;
        if (l.Content.People.Towns.Towns.TrueForAll(t => t.Id != town)) throw new UnknownContentException(town); foreach (var id in who) if (!l.Content.People.ById.ContainsKey(id)) throw new UnknownContentException(id); raid.Town = town; raid.Defenders = [.. who];
    }

    /// <summary>The targets of the bounty boards this life took on, by the number of their group. Those that were paid stay.</summary>
    public SortedDictionary<int, Bounty> Bounties { get; } = [];
    /// <summary>Who lives around the towns. The caller knows the land, and it isn't saved.</summary>
    public BountyGround? Wanted { get; set; }
    internal void KeepBounties(Keeper k)
    {
        List<Bounty> all = [.. Bounties.Values]; k.All(all, b => { var n = k.It(b?.Target ?? 0); var town = k.Text(b?.Town ?? ""); var week = k.It(b?.Week ?? 0); var done = k.It(b?.Done ?? false); var paid = k.It(b?.Paid ?? false); return b ?? new Bounty { Target = n, Town = town, Week = week, Done = done, Paid = paid }; });
        if (!k.Loading) return; Bounties.Clear(); foreach (var b in all) Bounties[b.Target] = b;
    }

    public bool Empty => Lists == 1 && ShutUntil.Count == 0;
    public void Keep(Keeper k) { Lists = k.It(Lists); k.All(ShutUntil, k.Text, k.It); }
}

/// <summary>Who lives in the towns of the seed. It follows from the world's seed alone, so nobody has to be saved, and everybody in the same world meets the same people.</summary>
public static class Townsfolk
{
    public static string Id(string town, string post) => $"{town}.{post}";

    /// <summary>Everybody of every town this world has, by their post.</summary>
    public static IReadOnlyDictionary<string, PersonDef> Of(ContentSet c, ulong seed, int lists)
    {
        var world = c.Lands.Facts(seed); var set = c.People.Towns; var all = new Dictionary<string, PersonDef>(); var seats = Seats(c, world);
        foreach (var town in set.Towns)
        {
            var land = c.Lands.Lands.Find(l => l.Areas[0] == town.Id)!.Id; if (!world.Has(land)) continue; var names = set.Names[town.Names]; var kind = town.Names == "newcomer" ? "newcomer" : $"names.{town.Names}";
            // Everybody has a first name of their own, and those with the same work don't say the same things. Whatever is added at the end of a list later comes after all this.
            var first = Order("first", TownFolkSet.SizeAt(names.First, lists)); var last = Order("last", TownFolkSet.SizeAt(names.Last, lists)); var news = Order("news", TownFolkSet.SizeAt(set.News, lists)); var met = new Dictionary<string, int>();
            for (var i = 0; i < set.Posts.Count; i++)
            {
                var post = set.Posts[i]; var p = c.People.ById[Id(town.Id, post.Id)]; var heard = (land, $"{news[i % news.Length] + 1}");
                if (post.Id == "leader" && seats.TryGetValue(town.Id, out var seat)) { all[p.Id] = Leader(c, p, town.Faction, seat, heard); continue; }
                var voices = Order("voice." + post.Voice, TownFolkSet.SizeAt(set.Voices[post.Voice].Size, lists)); var n = met[post.Voice] = met.GetValueOrDefault(post.Voice, -1) + 1; var voice = voices[n % voices.Length];
                var name = $"{c.Text(kind, "first", $"{first[i % first.Length] + 1}")} {c.Text(kind, "last", $"{last[i % last.Length] + 1}")}";
                all[p.Id] = With(p, set.Voices[post.Voice].Traits[voice], new Picked(name, ("voice", $"{post.Voice}.{voice + 1}"), heard));
            }
            int[] Order(string what, int size) => [.. Enumerable.Range(0, size).OrderBy(n => SeedDraw.Bits(seed, $"folk.{town.Id}.{what}", n))];
        }
        return all;
    }

    /// <summary>The towns that a faction's own leader lives in, and which of the three it is at first: the first home of the faction where it runs the town. Every other town has a reeve.</summary>
    private static Dictionary<string, int> Seats(ContentSet c, WorldFacts world)
    {
        var found = new Dictionary<string, int>();
        foreach (var f in c.Lands.FactionsOf(world))
        {
            if (!c.People.Towns.Leaders.ContainsKey(f.Id)) continue; var wanders = c.Lands.Factions.Find(x => x.Id == f.Id)!.Wanders;
            foreach (var land in wanders ? world.Lands : f.OnlyOutpost ? [] : f.Lands) if (c.People.Towns.Towns.Find(t => t.Id == c.Lands[land].Areas[0]) is { } town && town.Faction == f.Id) { found[town.Id] = f.Leader; break; }
        }
        return found;
    }

    private static PersonDef Leader(ContentSet c, PersonDef p, string faction, int which, (string, string) news)
    {
        var def = c.People.Towns.Leaders[faction]; return With(p, def.Traits[which], new Picked(c.Text("leader", $"{faction}.{which + 1}", "name"), ("leader", $"{faction}.{which + 1}"), news, which), def.Role, def.Traits.Length);
    }

    /// <summary>When a faction's leader dies, one of the other two follows.</summary>
    internal static PersonDef Heir(ContentSet c, PersonDef leader, string faction, int came) { var n = c.People.Towns.Leaders[faction].Traits.Length; var next = Leader(c, leader, faction, (leader.Pick!.Leader + came) % n, leader.Pick.News); return With(next, next.Traits, next.Pick!, next.Role, n, came); }

    private static PersonDef With(PersonDef p, string[] traits, Picked pick, string? role = null, int oneOf = 0, int came = 0) =>
        new() { Id = p.Id, Role = role ?? p.Role, Faction = p.Faction, Level = p.Level, Home = p.Home, Outside = p.Outside, Child = p.Child, Close = came == 0 ? p.Close : [], Teaches = p.Teaches, Work = p.Work, Evening = p.Evening, Night = p.Night, Traits = traits, OneOf = oneOf, Came = came, Pick = pick };
}
