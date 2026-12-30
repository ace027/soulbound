using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Several worlds beside each other, each with a server of its own, and players who go from one to the next. All on the test's own time, and without a network.</summary>
public class BesideTests
{
    private static readonly ContentSet C = Given.Content;
    private static readonly Map Land = Map.Load();

    private sealed class Clock : TimeProvider
    {
        public double Now;
        public override long TimestampFrequency => 1_000_000;
        public override long GetTimestamp() => (long)(Now * TimestampFrequency);
        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(Now);
    }

    private sealed class Player
    {
        public required string Name; public required Guid Id; public required Bot Bot; public string Race = "human";
        public Link Link = null!; public string? At; public Entered Entry = null!; public int Number; public bool Away; public double BackAt;
        /// <summary>Every world they had a body in, with the lives of their soul by then.</summary>
        public readonly List<(string At, int Lives)> Been = [];
        public readonly List<float> Told = [];
        public readonly List<IReadOnlyList<WorldOffer>> Shown = [];
    }

    private sealed class Place { public required int Number; public Host<int>? Host; public PlayedRegion? Region; public HeldWorld? World; public double Began; public int Runs; }

    /// <summary>The three places, a gate that only says where to go, and everybody who plays.</summary>
    private sealed class Sky
    {
        public readonly Clock Time = new(); public readonly PassingAccounts Accounts; public readonly List<Place> Places = []; public readonly List<Player> Players = []; private int _numbers; private readonly double _faster;
        public readonly List<HeldWorld> Worlds = [];

        public Sky(double faster, int places = 3) { _faster = faster; Accounts = new(time: Time); for (var i = 1; i <= places; i++) { Places.Add(new Place { Number = i }); Open(Places[^1]); } }

        /// <summary>A server begins at this place, with the world that goes on there or the next one.</summary>
        public void Open(Place p)
        {
            p.World = Accounts.TakePlace(p.Number, (ulong)(100 + ++p.Runs * 10 + p.Number), TimeSpan.FromDays((p.Number - 1) * C.Config.Assumed.Turnings.ApartDays / _faster)).Result; Worlds.Add(p.World); p.Began = Time.Now;
            p.Region = new PlayedRegion(C, Land, (ulong)(p.Number * 100 + p.Runs)); p.Host = new Host<int>(p.Region, (to, bytes) => Players.Find(x => x.Number == to)?.Link.Receive(bytes, Time.Now), new SavedLuck((ulong)(p.Number * 7 + p.Runs)), souls: Accounts, time: Time, world: p.World, at: $"{p.Number}", faster: _faster); p.Host.Unread += (name, e) => throw new InvalidOperationException(name, e);
        }

        public Player Sit(string name, int seed, Func<IReadOnlyList<WorldOffer>, int>? picks = null, string race = "human")
        {
            var id = Accounts.Make(name, []).Result!.Id; Assert.Equal(Called.Done, Accounts.Call(id, name, name).Result); var p = new Player { Name = name, Id = id, Race = race, Bot = new Bot((ulong)seed, true) { Picks = picks, LetsGoAfter = 0.5 } }; Players.Add(p); Enter(p); return p;
        }

        /// <summary>Through the gate again, which says where this soul has to go.</summary>
        public void Enter(Player p)
        {
            p.Entry = Accounts.Enter(p.Id).Result!; p.At = KnownWorlds.Where(Accounts.Known().Result, Accounts.Home(p.Id).Result); p.Number = ++_numbers; p.Link = new Link(C, Land, 1, p.Name, p.Race) { Wish = Wish.None }; p.Away = p.At is null; if (p.Away) p.BackAt = Time.Now + 1;
        }

        public Place? Where(Player p) => Places.Find(x => x.Region!.Fighters.Exists(f => f.Here && f.Name == p.Name));
        public Fighter? Body(Player p) => Places.SelectMany(x => x.Region!.Fighters).FirstOrDefault(f => f.Here && f.Name == p.Name);
        public KeptSoul Kept(Player p) => Accounts.Peek(p.Id);
        public SoulRecord Soul(Player p) => SavedSoul.Read(C, Kept(p).Soul!);

        public string Tells() => string.Join("; ", Players.Select(p => $"{p.Name}: at {p.At} away {p.Away} unborn {p.Link.Unborn} unreadable {p.Link.Unreadable} dealt {p.Link.Dealt is not null} worlds {p.Link.Worlds?.Count} wish {p.Link.Wish.World} {p.Link.Wish.Birthright} elsewhere {p.Link.Elsewhere} welcomed {p.Link.Welcomed} bad {p.Link.BadPackets} over {p.Link.Over is not null} drawn {p.Link.Drawn is not null} been {string.Join(",", p.Been)} kept {Kept(p).World} {Kept(p).Adrift}")) + string.Join(";", Accounts.Known().Result) + string.Join(";", Places.Select(x => x.Host!.BadPackets));

        public bool Run(double seconds, Func<bool>? until = null)
        {
            for (var end = Time.Now + seconds; Time.Now < end;)
            {
                Time.Now += PlayedRegion.Seconds;
                foreach (var p in Players)
                {
                    if (p.Away) { if (Time.Now >= p.BackAt) Enter(p); continue; } var l = p.Link;
                    if (l.Elsewhere) { Say(p, l.Bye()); Enter(p); continue; }
                    l.Pass(Time.Now); while (l.Happened.TryDequeue(out var e)) if (e.Kind == EventKind.Ending) p.Told.Add(e.A);
                    if (l.Worlds is { } worlds && !p.Shown.Contains(worlds)) p.Shown.Add(worlds);
                    if (l.Over is { } over) p.Bot.Drifts(C, l, over); else if (l.Unborn) l.Wish = p.Bot.Wishes(C, l, p.Race);
                    if (l.Me is { } me && l.Fight is not null) { l.Stand(me.At, me.Yaw); var lives = Body(p)?.Life.Soul!.Lives; if (lives is { } n && Places.Find(x => $"{x.Number}" == p.At)!.World!.Name is var at && (p.Been.Count == 0 || p.Been[^1] != (at, n))) p.Been.Add((at, n)); }
                    if (l.Send(Time.Now) is { } packet) Say(p, packet);
                }
                foreach (var x in Places) { x.Host!.Step(); if (x.Host.Finished) Open(x); }
                if (until?.Invoke() == true) return true;
            }
            return until is null;
        }
        private void Say(Player p, byte[] packet) { var x = Places.Find(x => $"{x.Number}" == p.At)!; x.Host!.Receive(p.Number, packet, Time.Now - x.Began, new(p.Entry)); }
    }

    /// <summary>So fast that ninety days take a minute and a half.</summary>
    private const double Fast = 86400;

    [Fact]
    public void ThreeWorldsBeginAMonthApartAndASoulIsBornInTheOneItChose()
    {
        var sky = new Sky(1); Assert.Equal(["world 1", "world 2", "world 3"], sky.Worlds.Select(w => w.Name)); Assert.Equal([0, 30, 60], sky.Worlds.Select(w => (sky.Time.GetUtcNow().UtcDateTime - w.Born).TotalDays)); sky.Run(3);
        var ada = sky.Sit("ada", 1, o => o.Single(w => w.Number == 3).Number); var bo = sky.Sit("bo", 2, o => 0); Assert.True(sky.Run(20, () => sky.Players.TrueForAll(p => p.Been.Count == 1)), sky.Tells());
        Assert.Equal([1, 2, 3], ada.Shown[0].Select(w => w.Number)); Assert.Equal([90, 60, 30], ada.Shown[0].Select(w => Math.Round(w.Days))); Assert.Equal([Phase.Dawn, Phase.Age, Phase.Age], ada.Shown[0].Select(w => w.Phase)); Assert.All(ada.Shown[0], w => Assert.Equal((0, 300), (w.Living, w.Souls)));
        Assert.Equal(("world 3", 0), ada.Been[0]); Assert.Equal(("world 1", 0), bo.Been[0]);   // the Drift takes the one with most time left
        sky.Run(6); Assert.Equal(["world 3", "world 1"], sky.Players.Select(p => sky.Kept(p).World)); Assert.Equal([1, 0, 1], sky.Accounts.Known().Result.Select(w => w.Living));
    }

    [Fact]
    public void NobodyIsBornAgainWhereTheyJustLived()
    {
        var sky = new Sky(1); sky.Run(3); var ada = sky.Sit("ada", 3, o => o.Count(w => w.Number == 1) == 1 ? 1 : 0); Assert.True(sky.Run(20, () => ada.Been.Count == 1)); Assert.Equal("world 1", ada.Been[0].At);
        for (var life = 1; life <= 4; life++)
        {
            sky.Run(1); sky.Body(ada)!.Fell(); sky.Run(1); sky.Body(ada)!.Fight.LetGo(); Assert.True(sky.Run(30, () => ada.Been.Count == life + 1), $"life {life} never began: {sky.Tells()}");
            Assert.NotEqual(ada.Been[^2].At, ada.Been[^1].At); Assert.Equal(life, ada.Been[^1].Lives); Assert.DoesNotContain(ada.Shown[^1], w => KnownWorlds.Name(w.Number) == ada.Been[^2].At);
        }
        sky.Run(6); Assert.Equal(4, sky.Soul(ada).Lives); Assert.Equal(1, sky.Accounts.Known().Result.Sum(w => w.Living));
    }

    [Fact]
    public void AServerThatStopsLeavesEverybodyInTheirWorld()
    {
        var sky = new Sky(1); sky.Run(3); var ada = sky.Sit("ada", 4, _ => 2); Assert.True(sky.Run(20, () => ada.Been.Count == 1)); sky.Run(6); var life = sky.Body(ada)!.Life;
        foreach (var x in sky.Places) sky.Open(x); Assert.Equal(sky.Worlds.Take(3).Select(w => (w.Name, w.Born, w.Seed)), sky.Worlds.Skip(3).Select(w => (w.Name, w.Born, w.Seed)));
        sky.Enter(ada); Assert.True(sky.Run(20, () => sky.Body(ada) is not null)); Assert.Equal(2, sky.Where(ada)!.Number); Assert.Equal(life.Birthright!.Id, sky.Body(ada)!.Life.Birthright!.Id);
        // Whoever knocks at the wrong door is sent on.
        ada.Away = true; ada.BackAt = double.MaxValue; sky.Run(60); sky.Enter(ada); ada.At = "3"; Assert.True(sky.Run(20, () => sky.Body(ada) is not null)); Assert.Equal(2, sky.Where(ada)!.Number); Assert.Single(ada.Been);
    }

    [Fact]
    public void AWorldEndsAndEveryLifePassesOnOnceAndLosesNothing()
    {
        var sky = new Sky(Fast); sky.Run(3); var races = new FirstBirth(C, new SoulRecord()).Races.Select(r => r.Id).ToArray(); for (var i = 0; i < 8; i++) sky.Sit($"p{i}", 10 + i, i < 3 ? o => o.Any(w => w.Number == 3) ? 3 : 0 : null, races[i % races.Length]);
        Assert.True(sky.Run(20, () => sky.Players.TrueForAll(p => p.Been.Count > 0)), sky.Tells()); Assert.All(sky.Players.Take(3), p => Assert.Equal("world 3", p.Been[0].At)); var (ada, bo, cy) = (sky.Players[0], sky.Players[1], sky.Players[2]);
        // One of them earns something, one lies fallen, and one isn't there when it ends.
        var a = sky.Body(ada)!; LifeEngine.GainXp(a.Life, 500); a.Life.EarnedThisLife.Add("gust_step"); a.Life.Skills["gust_step"] = new SkillState { Id = "gust_step", Level = 3 }; sky.Run(6); cy.Away = true; cy.BackAt = double.MaxValue; sky.Body(bo)!.Fell(); bo.Bot.LetsGoAfter = null;
        Assert.True(sky.Run(60, () => sky.Places[2].Host!.WorldOver));
        Assert.Equal(90 - 60, sky.Time.Now, 0.2);
        Assert.NotEmpty(ada.Told);
        Assert.InRange(ada.Told[0], 0, 60);
        Assert.True(sky.Run(0.5, () => ada.Link.Over is not null && bo.Link.Over is not null));
        Assert.Null(ada.Link.Over!.KilledBy);
        Assert.Null(ada.Link.Over.EndedBy);
        Assert.Null(bo.Link.Over!.KilledBy);
        Assert.True(sky.Run(20, () => ada.Been.Count > 1 && bo.Been.Count > 1), sky.Tells());
        Assert.NotEqual("world 3", ada.Been[1].At);
        Assert.Contains("gust_step", sky.Body(ada)!.Life.Soul!.Codex);
        Assert.Equal((1, 1), (ada.Been[1].Lives, bo.Been[1].Lives));
        Assert.True(sky.Run(20, () => sky.Places[2].World!.Number == 4), sky.Tells());
        Assert.NotEqual(sky.Worlds[2].Seed, sky.Places[2].World!.Seed);
        Assert.Equal([1, 2, 4], sky.Accounts.Known().Result.Select(w => w.Number));
        // Whoever comes later finds their life at its end, and the Drift open.
        Assert.False(sky.Kept(cy).Adrift); cy.Away = false; sky.Enter(cy);
        Assert.True(sky.Run(20, () => cy.Been.Count > 1), sky.Tells());
        Assert.Equal(1, cy.Been[1].Lives);
        Assert.NotEqual("world 3", cy.Been[1].At);
        // And so on, for a year.
        sky.Run(300); Assert.True(sky.Worlds.Count >= 12, $"{sky.Worlds.Count} worlds"); foreach (var p in sky.Players) { Assert.True(p.Been.Count >= 4, $"{p.Name} lived {p.Been.Count} lives"); for (var i = 1; i < p.Been.Count; i++) { Assert.Equal(i, p.Been[i].Lives); Assert.NotEqual(p.Been[i - 1].At, p.Been[i].At); } }
        Assert.All(sky.Players.SelectMany(p => p.Shown).Where(o => o.Count > 0), o => Assert.DoesNotContain(o, w => w.Phase is Phase.Dusk or Phase.Over));
    }
}
