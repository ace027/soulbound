using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The bounty boards of the towns (Numbers tab, "Quests and raids").</summary>
public class BountyTests(Xunit.Abstractions.ITestOutputHelper o)
{
    private static BountyRules Rules => Content.Quests.Bounties;
    private static readonly Dictionary<ulong, (WorldGround Ground, WorldLife Life)> Worlds = [];
    private static (WorldGround Ground, WorldLife Life) World(ulong seed) { lock (Worlds) { if (!Worlds.TryGetValue(seed, out var w)) { var g = WorldGround.Of(Content.Lands, WorldGenerator.Build(Content.Lands, seed)); Worlds[seed] = w = (g, new WorldLife(Content, g)); } return w; } }
    private readonly HashSet<int> _away = [];
    private LifeState Life(ulong seed)
    {
        var l = NewLife(); l.World = LifeWorld.New(Content, seed); l.CurrentRegion = "sunfields"; l.Belongings ??= new Belongings(); l.Belongings.Coin = 0; l.Quests.BoardDay = 0; foreach (var s in l.Standings.Values) s.Now = 0;
        var (ground, life) = World(seed); l.Towns.Wanted = new BountyGround(Content, ground, life, n => !_away.Contains(n)); return l;
    }
    private static LifeState Bare() { var l = NewLife(); l.CurrentRegion = "sunfields"; return l; }
    private static LiveCombat Play(LifeState l, ulong luck = 1) => new(Content, l, Content.Regions["sunfields"], new SavedLuck(luck));
    private static Foe Of(WorldGroup g) { var f = Combat.MakeFoe(Content, Content.Creatures[g.Creature], 1); f.Hp = 1; f.Herd = g.Number; return f; }
    private static List<string> Towns(ulong seed) { var facts = Content.Lands.Facts(seed); return [.. Content.People.Towns.Towns.Where(t => facts.Has(Content.Lands.Lands.Single(l => l.Areas[0] == t.Id).Id)).Select(t => t.Id), People.TownHome]; }
    private static void Beats(LiveCombat f, Foe foe) { for (var i = 0; foe.Alive; i++) { Assert.True(i < 500); f.Life.Hp = 50; if (f.StartSwing() is not null) f.SwingLands(foe); f.Advance(0.1); } }

    /// <summary>Every land has targets for three weeks without the same one twice, nearly always more than are drawn from. Only the quiet Sunfields may have fewer, down to a single one. All 400 worlds with SOULBOUND_ALL_WORLDS=1.</summary>
    [Fact]
    public void EveryBoardIsFullInEveryWorld()
    {
        var all = Environment.GetEnvironmentVariable("SOULBOUND_ALL_WORLDS") == "1"; var few = new List<string>(); var levels = new SortedDictionary<string, List<int>>();
        for (var seed = 1UL; seed <= (all ? 400UL : 3UL); seed++)
        {
            var l = Life(seed); foreach (var town in Towns(seed))
            {
                var land = Content.Lands.Lands.Single(x => x.Areas[0] == town); var strong = l.Towns.Wanted!.Strong(town); if (strong.Count < Rules.Nearest) { few.Add($"{town}:{seed} {strong.Count}"); Assert.True(town == People.TownHome || strong.Count >= 3 * Rules.Most, few[^1]); } var seen = new HashSet<int>();
                for (var week = 0; week < 6; week++)
                {
                    l.Quests.BoardDay = week * Rules.Days + 3; var board = Bounties.On(l, town); Assert.Equal([.. board.Select(g => g.Number)], Bounties.On(l, town).Select(g => g.Number)); Assert.Equal(Math.Min(Rules.Most, strong.Count) + 1, board.Count); Assert.Equal(land.Boss, board[^1].Creature); Assert.Equal(board.Count, board.Select(g => g.Number).Distinct().Count());
                    foreach (var g in board.SkipLast(1)) { seen.Add(g.Number); Assert.Equal(land.Id, g.Land); Assert.Contains(Content.Creatures[g.Creature].Tier, (string[])["elite", "champion"]); Assert.NotEqual("people", Content.Creatures[g.Creature].Family); if (!levels.TryGetValue(land.Id, out var of)) levels[land.Id] = of = []; of.Add(g.Level); }
                }
                Assert.InRange(seen.Count, Math.Min(4, strong.Count), Math.Min(Rules.Nearest, strong.Count));
            }
            if (all) lock (Worlds) Worlds.Remove(seed);
        }
        foreach (var (land, of) in levels) o.WriteLine($"{land}: level {of.Min()} to {of.Max()}, median {of.Order().ElementAt(of.Count / 2)}"); o.WriteLine($"{few.Count} boards have less to draw from: {string.Join(", ", few)}");
    }

    [Fact]
    public void OnceForEachTargetInALife()
    {
        var l = Life(1); var f = Play(l); foreach (var town in Towns(1))
        {
            l.Belongings!.Coin = 0; l.Quests.BoardDay = 0; var clerk = Bounties.Clerk(l, town); var board = Bounties.On(l, town).ToList(); var g = board[0]; var b = Take(g); Assert.Equal([.. board.Skip(1).Select(x => x.Number)], Bounties.On(l, town).Select(x => x.Number)); Assert.Equal(BountyUse.NotOnBoard, f.TakeBounty(town, g));
            Assert.Equal(0, f.Collect(clerk, b)); Beats(f, Of(g)); f.Advance(60); Assert.True(b.Done); Assert.False(f.GiveUp(b)); var pay = Rules.Coin[Content.Creatures[g.Creature].Tier]; Assert.Equal(pay, Bounties.CoinFor(l, g)); var had = l.Belongings.Coin;
            Assert.Equal(0, f.Collect(People.Now(l, Content.People.ById.Values.First(p => p.Role == "smith").Id), b)); Assert.Equal(pay, f.Collect(clerk, b)); Assert.Equal(had + pay, l.Belongings.Coin); Assert.Equal(0, f.Collect(clerk, b)); Assert.Equal(board.Count - 1, Bounties.On(l, town).Count);
            for (var week = 0; week < 40; week++) { l.Quests.BoardDay = week * Rules.Days; var on = Bounties.On(l, town); Assert.DoesNotContain(on, x => x.Number == g.Number); Assert.Equal(week == 0 ? board.Count - 1 : board.Count, on.Count); }
        }
        // Three a week and no more, and the boss once.
        l = Life(2); f = Play(l); var home = Towns(2)[0]; var all = Bounties.On(l, home).ToList(); foreach (var g in all) Take(g, home); Assert.Empty(Bounties.On(l, home)); Assert.Equal(300, Bounties.CoinFor(l, all[^1])); l.Quests.BoardDay = Rules.Days; Assert.Equal(Rules.Most, Bounties.On(l, home).Count); Assert.Equal(all.Count, Bounties.Held(l).Count());
        l.Standings["slayers_lodge"].Now = Content.Factions.Rules.Trusted; Assert.Equal(375, Bounties.CoinFor(l, all[^1])); Assert.Equal([63, 219], ((string[])["elite", "champion"]).Select(t => Bounties.CoinFor(l, l.Towns.Wanted!.Strong(home).FirstOrDefault(g => Content.Creatures[g.Creature].Tier == t) ?? new WorldGroup(0, "wyvern", 1, 1, "", "", 0, 0))));

        Bounty Take(WorldGroup g, string? at = null) { Assert.Equal(BountyUse.Done, f.TakeBounty(at ?? Towns(1).First(t => Bounties.On(l, t).Contains(g)), g)); return l.Towns.Bounties[g.Number]; }
    }

    [Fact]
    public void SomebodyElseWasFaster()
    {
        var l = Life(1); var f = Play(l); var town = Towns(1)[0]; var board = Bounties.On(l, town).ToList(); _away.Add(board[0].Number); var then = Bounties.On(l, town); Assert.Equal(board.Count, then.Count); Assert.DoesNotContain(board[0], then); _away.Clear();
        var news = new List<BountyNews>(); f.BountyMoved += (_, n) => news.Add(n); f.TakeBounty(town, board[1]); _away.Add(board[1].Number); var theirs = Of(board[1]); theirs.Hp = 0; f.Fell(theirs); Assert.Equal([BountyNews.Lost], news); Assert.Empty(l.Towns.Bounties); then = Bounties.On(l, town); Assert.Equal(board.Count, then.Count); Assert.DoesNotContain(board[1], then);
        // Handed back, it hangs there again, and nothing is lost.
        var had = l.Standings.ToDictionary(s => s.Key, s => s.Value.Now); f.TakeBounty(town, board[2]); Assert.True(f.GiveUp(l.Towns.Bounties[board[2].Number])); Assert.Contains(board[2], Bounties.On(l, town)); Assert.All(had, s => Assert.Equal(s.Value, l.Standings[s.Key].Now));
        // In a fight that goes on, whoever fell to the player counts at once.
        f.TakeBounty(town, board[2]); var own = Of(board[2]); var other = Of(board[3]); other.Hp = 1e6; Beats(f, own); f.Fell(own); Assert.Equal(BountyNews.Done, news[^1]); Assert.True(l.Towns.Bounties[board[2].Number].Done);
    }

    [Fact]
    public void WhomTheTownKeepsOutTakesNothing()
    {
        var l = Life(1); var f = Play(l); foreach (var town in Towns(1)) { l.Standings[Reputation.RulerOf(Content, town)].Now = -80; var g = Bounties.On(l, town)[0]; Assert.Equal(BountyUse.Standing, f.TakeBounty(town, g)); } Assert.Empty(l.Towns.Bounties);
    }

    [Fact]
    public void ASaveKeepsThem()
    {
        var l = Life(1); var f = Play(l); var town = Towns(1)[0]; var board = Bounties.On(l, town).ToList(); foreach (var g in board.Take(2)) f.TakeBounty(town, g); Beats(f, Of(board[0])); f.Advance(60); f.Collect(Bounties.Clerk(l, town), l.Towns.Bounties[board[0].Number]);
        var game = new SavedGame { Soul = new SoulRecord(), Life = l }; var back = SavedGame.Read(Content, game.Write(Content)); Assert.Equal([.. l.Towns.Bounties.Values.Select(b => (b.Target, b.Town, b.Week, b.Done, b.Paid))], back.Life!.Towns.Bounties.Values.Select(b => (b.Target, b.Town, b.Week, b.Done, b.Paid)));
        Assert.DoesNotContain("bounties", SavedGame.Read(Content, new SavedGame { Soul = new SoulRecord(), Life = Bare() }.Write(Content)).Parts.Keys);
    }
}
