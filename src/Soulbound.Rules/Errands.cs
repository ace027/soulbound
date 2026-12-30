using System.Text.Json.Serialization;

namespace Soulbound.Rules;

// Numbers tab, "Quests and raids", for the towns that the seed lays out. The templates are in quests.json, "towns", and their words in strings.en.json under "errand". Dawnwick's own quests are written by hand and have nothing to do with this.

/// <summary>A place that a template names: out in the land, on the way there, or aside of it, and a few meters from its middle.</summary>
public sealed class ErrandSpot
{
    /// <summary>out, between or aside.</summary>
    public string At { get; set; } = "";
    public double X { get; set; }
    public double Z { get; set; }
}

/// <summary>A quest or small task that the seed fills in. It names posts instead of people, "small", "big" and "band" instead of creatures, and "plant" instead of a material.</summary>
public sealed class ErrandDef
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Giver { get; set; } = "";
    public bool Small { get; set; }
    /// <summary>The lands where it makes no sense.</summary>
    public string[] NotIn { get; set; } = [];
    public Dictionary<string, ErrandSpot> Spots { get; set; } = new();
    public List<QuestFoes> Foes { get; set; } = [];
    public List<QuestStep> Steps { get; set; } = [];
    public List<EndingDef> Endings { get; set; } = [];
}

/// <summary>Where the places of errands may lie, in meters.</summary>
public sealed class ErrandReach
{
    /// <summary>How far from the middle of the town.</summary>
    public double From { get; set; }
    public double To { get; set; }
    /// <summary>How far from the closest road or trail, at least and at most.</summary>
    public double Near { get; set; }
    public double Road { get; set; }
    /// <summary>How far from the places of other errands, and from wild groups.</summary>
    public double Apart { get; set; }
    /// <summary>So much ground around the middle can be stood on.</summary>
    public double Room { get; set; }
}

public sealed class ErrandSet
{
    /// <summary>A small task that was done doesn't come up again in the same town for so many days.</summary>
    public int Days { get; set; }
    public ErrandReach Reach { get; set; } = new();
    /// <summary>The voice that speaks for a band, by its creature.</summary>
    public Dictionary<string, string> Bands { get; set; } = new();
    /// <summary>Who makes the roads unsafe in each land.</summary>
    public Dictionary<string, string> Band { get; set; } = new();
    /// <summary>What somebody can ask for, if it grows around the haven.</summary>
    public string[] Plants { get; set; } = [];
    public List<ErrandDef> Errands { get; set; } = [];
}

/// <summary>One errand of one town, with everything the seed decides about it.</summary>
public sealed record TownErrand(ErrandDef Def, string Town, string Land, IReadOnlyDictionary<string, string> Creatures, string Plant)
{
    /// <summary>The level of its foes: that of their kind around this haven.</summary>
    public IReadOnlyDictionary<string, int> Levels { get; init; } = new Dictionary<string, int>();
}

/// <summary>What people of the other towns need. It follows from the world's seed, so only what a life has done about it is saved.</summary>
public static class Errands
{
    public const string Small = "small", Big = "big", Band = "band", Plant = "plant";
    public static string Id(string town, string errand) => $"{town}.{errand}";

    /// <summary>Every errand of every town in this world, by its id.</summary>
    internal static IReadOnlyDictionary<string, QuestDef> Of(ContentSet c, ulong seed)
    {
        var world = c.Lands.Facts(seed); var all = new Dictionary<string, QuestDef>();
        foreach (var town in c.People.Towns.Towns)
        {
            var land = c.Lands.Lands.Find(l => l.Areas[0] == town.Id)!; if (!world.Has(land.Id)) continue;
            foreach (var def in c.Quests.Towns.Errands) if (!def.NotIn.Contains(land.Id)) all[Id(town.Id, def.Id)] = Fill(c, seed, land, def);
        }
        return all;
    }

    /// <summary>What the seed makes of one template in one town.</summary>
    internal static QuestDef Fill(ContentSet c, ulong seed, LandDef land, ErrandDef def)
    {
        var set = c.Quests.Towns; var town = land.Areas[0]; var id = Id(town, def.Id); var haven = Areas.Of(c, land.Id, AreaKind.Haven); var living = Areas.Living(c, haven); var band = set.Band[land.Id];
        Dweller Pick(IEnumerable<Dweller> of, int nth) { var some = of.ToList(); return some[(int)(SeedDraw.Share(seed, "errand." + id, nth) * some.Count)]; }
        var small = Pick(living.Where(d => d.Creature.Tier == "lesser" && !set.Bands.ContainsKey(d.Creature.Id)), 0); var big = Pick(living.Where(d => d.Creature.Tier == "common"), 1); var levels = c.Areas.Rules.Levels[haven.Tier - 1];
        var who = new Dictionary<string, string> { [Small] = small.Creature.Id, [Big] = big.Creature.Id, [Band] = band }; var share = SeedDraw.Share(seed, "errand." + id, 2) * .5;   // the weaker half, for they come in numbers
        var level = new Dictionary<string, int> { [Small] = small.LevelAt(share), [Big] = big.LevelAt(share), [Band] = new Dweller(c.Creatures[band], levels[0], levels[1]).LevelAt(share) };
        var grows = Areas.Growing(c, haven).Select(g => g.What.Id).Where(set.Plants.Contains).ToList(); var plant = grows[(int)(SeedDraw.Share(seed, "errand." + id, 3) * grows.Count)];
        string? Who(string? one) => one is null ? null : one == Band ? set.Bands[band] : Townsfolk.Id(town, one);
        return new QuestDef
        {
            Id = id, Kind = def.Kind, Giver = Who(def.Giver)!, Region = land.Id, Small = def.Small, Tier = haven.Tier, From = new TownErrand(def, town, land.Id, who, plant) { Levels = level },
            Foes = def.Foes.ConvertAll(f => new QuestFoes { Id = f.Id, Creature = who[f.Creature], Count = f.Count, At = f.At, Waits = f.Waits, Level = level[f.Creature] }),
            Steps = def.Steps.ConvertAll(s => new QuestStep { Ways = s.Ways.ConvertAll(w => w.Filled(Who(w.With), [.. w.Who.Select(p => Who(p)!)], w.Material == Plant ? plant : w.Material)) }),
            Endings = def.Endings.ConvertAll(e => new EndingDef { Id = e.Id, At = e.At, With = Who(e.With), Style = e.Style, Returns = e.Returns, Tags = e.Tags }),
        };
    }

    /// <summary>
    /// What a town asks for on one day: the same draw for everybody in this world, less what this life has done. What is done today leaves the list and nothing comes in its place.
    /// A finished quest never comes again, a small task not before some days have passed.
    /// </summary>
    public static IReadOnlyList<string> On(LifeState l, string town, int day)
    {
        if (l.World is not { } world) return []; var set = l.Content.Quests; var done = l.Towns.Done; var list = new List<string>();
        bool Rests(QuestDef q) => done.TryGetValue(q.Id, out var on) && on < day && (!q.Small || day - on < set.Towns.Days);
        var order = l.Towns.Errands(l.Content, world.Seed).Values.Where(q => q.From!.Town == town).Select(q => (Quest: q, By: SeedDraw.Bits(world.Seed, "errands." + q.Id, day))).OrderBy(x => x.By).Select(x => x.Quest).Where(q => !Rests(q)).ToList();
        foreach (var (small, most) in new[] { (false, set.Rules.Quests), (true, set.Rules.Tasks) }) list.AddRange(order.Where(q => q.Small == small).Take(most).Where(q => !done.ContainsKey(q.Id) || done[q.Id] < day).Where(q => Losses.CanBeDone(l, q)).Select(q => q.Id));
        return list;
    }

    /// <summary>The words of an errand, with the people, creatures and places of its town in them.</summary>
    internal static string Words(LifeState l, QuestDef q, string key)
    {
        var c = l.Content; var from = q.From!; var post = Townsfolk.Id(from.Town, ""); if (key.StartsWith("says." + post, StringComparison.Ordinal)) key = "says." + key[(5 + post.Length)..];
        var named = new HashSet<string>(); return c.Strings.TryGetValue($"errand.{from.Def.Id}.{key}", out var said) ? Put(said, One) : key;

        string One(string word) => word switch
        {
            "town" => Areas.PlaceName(c, from.Town), Plant => c.Name("material", from.Plant).ToLowerInvariant(),
            Small or Big or Band => c.Text("errand", "word", $"{from.Creatures[word]}.one"), "smalls" or "bigs" or "bands" => c.Text("errand", "word", $"{from.Creatures[word[..^1]]}.many"),
            _ => People.Name(c, People.Now(l, Townsfolk.Id(from.Town, word)), l.World?.Seed ?? 0) is var name && named.Add(word) ? name : name.Split(' ')[0],   // after that the first name will do
        };
    }

    /// <summary>Every word in braces is replaced.</summary>
    internal static string Put(string said, Func<string, string> by)
    {
        var made = new System.Text.StringBuilder(); var at = 0;
        while (said.IndexOf('{', at) is >= 0 and var open) { var shut = said.IndexOf('}', open); made.Append(said, at, open - at).Append(by(said[(open + 1)..shut])); at = shut + 1; }
        return made.Append(said, at, said.Length - at).ToString();
    }

    internal static void Check(ContentSet c, List<string> errs)
    {
        var set = c.Quests.Towns; var posts = c.People.Towns.Posts.Select(p => p.Id).ToHashSet(); string[] creatures = [Small, Big, Band];
        foreach (var (creature, voice) in set.Bands) if (!c.Creatures.ContainsKey(creature) || !c.Quests.Voices.Exists(v => v.Id == voice)) errs.Add($"errands: nobody speaks for '{creature}'");
        foreach (var town in c.People.Towns.Towns)
        {
            var land = c.Lands.Lands.Find(l => l.Areas[0] == town.Id)!; var haven = Areas.Of(c, land.Id, AreaKind.Haven); if (!set.Band.TryGetValue(land.Id, out var band) || !set.Bands.ContainsKey(band)) errs.Add($"errands: no band in {land.Id}");
            foreach (var tier in (string[])["lesser", "common"]) if (!Areas.Living(c, haven).Any(d => d.Creature.Tier == tier && !set.Bands.ContainsKey(d.Creature.Id))) errs.Add($"errands: nothing {tier} lives around {town.Id}");
            foreach (var d in Areas.Living(c, haven)) Word(d.Creature.Id); if (band is not null) Word(band); if (!Areas.Growing(c, haven).Any(g => set.Plants.Contains(g.What.Id))) errs.Add($"errands: nothing to pick around {town.Id}");
        }
        void Word(string creature) { foreach (var n in (string[])["one", "many"]) if (!c.Strings.ContainsKey($"errand.word.{creature}.{n}")) errs.Add($"errands: no word for {n} '{creature}'"); }
        foreach (var twice in set.Errands.GroupBy(e => e.Id).Where(g => g.Count() > 1)) errs.Add($"two errands are called {twice.Key}");
        foreach (var e in set.Errands)
        {
            void Bad(string why) => errs.Add($"errand {e.Id}: {why}"); if (!posts.Contains(e.Giver)) Bad($"nobody holds the post '{e.Giver}'"); foreach (var land in e.NotIn) if (!c.Lands.Lands.Exists(l => l.Id == land)) Bad($"unknown land '{land}'");
            foreach (var s in e.Spots.Values) if (s.At is not ("out" or "between" or "aside") || Math.Sqrt(s.X * s.X + s.Z * s.Z) > set.Reach.Room) Bad("a spot too far out"); foreach (var f in e.Foes) if (!creatures.Contains(f.Creature)) Bad($"unknown creature '{f.Creature}'");
            foreach (var at in e.Foes.Select(f => f.At).Concat(e.Steps.SelectMany(s => s.Ways).SelectMany(w => w.Via is { } via ? w.At.Append(via) : w.At)).Concat(e.Endings.Select(x => x.At).OfType<string>())) if (!e.Spots.ContainsKey(at)) Bad($"unknown spot '{at}'");
            foreach (var who in e.Steps.SelectMany(s => s.Ways).SelectMany(w => w.Who.Append(w.With)).Concat(e.Endings.Select(x => x.With)).OfType<string>()) if (who != Band && !posts.Contains(who)) Bad($"nobody holds the post '{who}'");
            foreach (var (key, said) in c.Strings.Where(s => s.Key.StartsWith($"errand.{e.Id}.", StringComparison.Ordinal))) Put(said, word => { if (word is not ("town" or Plant or Small or Big or Band or "smalls" or "bigs" or "bands") && !posts.Contains(word)) Bad($"{key} names '{word}'"); return ""; });
        }
    }
}
