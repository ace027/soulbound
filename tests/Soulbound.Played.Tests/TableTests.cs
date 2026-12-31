using System.Net;
using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Whole fights over a made-up network, and what goes over it.</summary>
public class TableTests
{
    private static Table Fight(ulong seed, Network network, Bout? bout = null, double seconds = 20)
    {
        var table = new Table(Given.Content, (bout ?? Bout.All[1]).On(Given.Map), network, seed); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", seed * 10 + i, false); table.Run(seconds); return table;
    }

    [Fact]
    public void EverybodyInTheRegionLivesInAWorldThatKnowsTheSameSkills()
    {
        var c = ContentSet.Load(Given.Data); c.Lands.Rules.DrawCounts = true; var region = new PlayedRegion(c, Given.Map, 1);
        var known = new[] { "human", "elf" }.Select(race => region.Join(race, region.NewLife(race)).Fight.Life.World!.Skills).ToList(); Assert.NotNull(known[0]); Assert.Equal(known[0], known[1]);
        var back = region.NewLife("human"); back.World = new LifeWorld(region.Fighters[0].Fight.Life.World!.Seed, 1) { Skills = KnownSkills.Of([1, 2]) }; Assert.Equal(KnownSkills.Of([1, 2]), region.Join("back", back).Fight.Life.World!.Skills);   // a life that comes back keeps what it was drawn with
    }

    [Fact]
    public void TheSameSeedGivesTheSameFight()
    {
        var (a, b, c) = (Fight(7, Network.Usual), Fight(7, Network.Usual), Fight(8, Network.Usual));
        Assert.True(a.Region.Journal.Lines.Count > 10); Assert.Equal(a.Region.Journal.Lines, b.Region.Journal.Lines); Assert.Equal(a.Host.SentBytes, b.Host.SentBytes); Assert.NotEqual(a.Region.Journal.Lines, c.Region.Journal.Lines);
    }

    [Fact]
    public void EverythingArrivesEvenOverABadNetwork()
    {
        var table = Fight(3, new Network(0.08, 0.04, 0.25)); Assert.Equal(0, table.Different); Assert.True(table.Compared > 300);
        Assert.All(table.Seats, s => { Assert.NotNull(s.Link.Life); Assert.Equal(1, table.Region.Fighters.Count(f => f.Name == s.Name)); }); Assert.Contains(table.Region.Journal.Lines, l => l.What == What.Over); Assert.Empty(Trials.Check(table, [.. table.Region.Fighters.Select(f => (Start(f), 0.0))]));
        double Start(Fighter f) => f.Life.Belongings!.Coin - table.Region.Journal.Lines.Where(l => l.What == What.Over && l.Player == f.Number).Sum(l => l.B);
    }

    [Fact]
    public void AFriendHelpsUpOnceForEachPotion()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); var up = region.Join("Up", region.NewLife("human")); var down = region.Join("Down", region.NewLife("human")); down.Life.Hp = 0; Assert.Equal(1, up.Potions); var n = 0;
        void Help() { up.Stands(region.Now, new Input(++n, Press.Help, region.Now, 1)); for (var i = 0; i < 25; i++) { region.Step(); up.Stands(region.Now); } }
        for (var i = 0; i < 5; i++) { region.Step(); up.Stands(region.Now); }
        Help(); Assert.False(down.Fight.Fallen); Assert.Equal(0.25, down.Life.Hp / down.Most(), 2); Assert.Equal(0, up.Potions); Assert.Single(region.Journal.Lines, l => l.What == What.Raised);
        down.Life.Hp = 0; Help(); Assert.True(down.Fight.Fallen);
    }

    [Theory]
    [InlineData(1ul)]
    [InlineData(2ul)]
    [InlineData(3ul)]
    [InlineData(4ul)]
    public void WhoeverDropsOutLosesNothingAndComesBackAsTheyWere(ulong seed) { for (var kind = 0; kind < Dropouts.Kinds; kind++) { var wrong = Dropouts.Play(Given.Content, Given.Map, kind, seed).Wrong; Assert.True(wrong.Count == 0, string.Join("; ", wrong)); }; }

    [Fact]
    public void ABodyNobodyHoldsStaysForAMinuteAtMost()
    {
        var (region, b, players) = Given.Around(Given.Boar, 1); var f = players[0]; var far = region.Join("Far", region.NewLife("human"), b.At + new Vector2(0, -20)); far.LetGo();
        var rests = region.Join("Rests", region.NewLife("human"), Vector2.Zero); rests.LetGo(); region.Step(); Assert.False(rests.Here);   // at the shrine, it goes at once
        for (var i = 0; i < 198; i++) region.Step(); Assert.True(far.Here); for (var i = 0; i < 3; i++) region.Step(); Assert.False(far.Here);   // elsewhere without a fight, after ten seconds
        f.LetGo(); for (var i = 0; i < 1190; i++) { f.Life.Hp = f.Most(); f.Do(() => { f.Fight.Engage(b.Foe); f.Fight.FoeStrikes(b.Foe, false, true); }); region.Step(); }
        Assert.True(f.Here); for (var i = 0; i < 20; i++) region.Step(); Assert.False(f.Here);
    }

    [Fact]
    public void CheatsGetNothing() => Assert.All(Cheats.All(Given.Content, Given.Map, [1, 2]), t => Assert.True(t.Fine != false, $"{t.What}: {t.Got}"));

    [Fact]
    public void AnotherTicketDoesntOpenSomebodysBody()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1) { Room = 2 }; var sent = new List<int>(); var host = new Host<int>(region, (to, _) => sent.Add(to), new Random(1));
        host.Receive(1, Packets.Hello(11, "One", "human"), 0); host.Receive(2, Packets.Hello(22, "Two", "elf"), 0); Assert.Equal([1, 2], sent); sent.Clear();
        host.Receive(3, Packets.Hello(33, "Three", "human"), 0); host.Receive(4, Packets.Hello(0, "One", "human"), 0); Assert.Empty(sent); Assert.Equal(2, region.Fighters.Count); Assert.Equal(2, host.BadPackets);
        host.Receive(5, Packets.Hello(11, "One", "human"), 0); Assert.Equal([5], sent); Assert.Equal(2, region.Fighters.Count);   // the right ticket from a new place is the same player
    }

    [Fact]
    public void OnlyRacesOfThePlayedGameAndFairNamesGetIn()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); var host = new Host<int>(region, (_, _) => { }, new Random(1));
        host.Receive(1, Packets.Hello(1, "One", "dragonblood"), 0); host.Receive(1, Packets.Hello(1, "", "human"), 0); host.Receive(1, Packets.Hello(1, new string('a', 25), "human"), 0); Assert.Empty(region.Fighters); Assert.Equal(3, host.BadPackets);
    }

    [Fact]
    public void TheWholeWorldFitsInAPacketAndComesOutTheSame()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); for (var i = 0; i < 8; i++) region.Join(new string('W', Host<int>.MostName), region.NewLife("beastfolk")); region.Step();
        var sight = Sight.Of(region); var e = Packets.Bytes(4, new Event(EventKind.Life, 9, 1, 2, 3, "x", new byte[Packets.LifePartBytes])); var bytes = Packets.State(5, sight, new Own(3, 1.5f, 1, [1, 2]), [e, e, e], out var fit); var sent = fit.Count;
        Assert.InRange(bytes.Length, 1, Packets.MostBytes); Assert.InRange(sent, 1, 3);
        Assert.True(Packets.Read(bytes, (kind, r) => { Assert.Equal(PacketKind.State, kind); Assert.Equal(5u, r.ReadUInt32()); var (s, own, events) = Packets.ReadState(r); Assert.True(s.Same(sight)); Assert.Equal([1, 2], own.Fighting); Assert.Equal(new Own(3, 1.5f, 1, own.Fighting), own); Assert.Equal(sent, events.Count); Assert.Equal(4, events[0].Number); Assert.Equal("x", events[0].Event.Text); Assert.Equal(Packets.LifePartBytes, events[0].Event.Bytes.Length); }));
    }

    [Fact]
    public void TheMapPutsEverybodyOnOpenGround()
    {
        var map = Given.Map; Assert.Equal(map.Start, map.Around(map.Start, 0.32f)); foreach (var c in map.Creatures) { Assert.True(Vector2.Distance(c.At, map.Around(c.At, Kind.Of(c.Kind).Bulk)) < 0.5f, $"{c.Kind} at {c.At} stands in something"); Assert.True(Given.Content.Creatures.ContainsKey(c.Kind)); Assert.NotEmpty(Kind.Of(c.Kind).Moves); }
    }

    [Fact]
    public async Task ItWorksOverThisMachinesOwnNetworkAndNoOther()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); using var server = new UdpServer(region, 0); var stop = false; var running = Task.Run(() => server.Run(() => !Volatile.Read(ref stop)));
        var link = new Link(Given.Content, Given.Map, 77, "One", "human"); using (var line = new UdpLine(link, new IPEndPoint(IPAddress.Loopback, server.Port))) for (var i = 0; i < 600 && !link.Ready; i++) { line.Hear(); link.Pass(UdpLine.Here); line.Talk(); await Task.Delay(10); }
        Volatile.Write(ref stop, true); await running; Assert.True(link.Ready); Assert.Equal("One", link.Me!.Value.Name); Assert.True(IPAddress.IsLoopback(server.Address));
    }

    [Fact]
    public void AGameThatStuttersIsNeverPutBack()
    {
        // The body lunges at its target within one long frame, and has to stop in front of it.
        var strikes = 0; for (ulong seed = 1; seed <= 8; seed++)
        {
            var t = new Table(Given.Content, new Bout("Boars", "dire_boar", 3).On(Given.Map), Network.Usual, seed, "power_strike") { Stutters = 0.1 }; var ada = t.Sit("Ada", "human", seed, true); t.Run(40, () => t.Region.Beasts.TrueForAll(b => !b.Foe.Alive));
            strikes += ada.Hits.GetValueOrDefault("power_strike"); Assert.True(t.Region.RefusedSteps == 0, $"seed {seed}: {string.Join(", ", t.Region.RefusedWhy)}");
        }
        Assert.True(strikes > 10, $"{strikes}");
    }

    [Fact]
    public void AWorldWithHundredsOfCreaturesStillKnowsWhichOneIsStruck()
    {
        // A press names its target by number, and a whole world has far more than a byte can count.
        var map = new Bout("Boar", "dire_boar", 1).On(Given.Map); var t = new Table(Given.Content, map, Network.Usual, 1, "power_strike"); var boar = Kind.Of("dire_boar"); var home = map.Creatures[0].At; t.Region.Beasts[0].Away();
        for (var i = 0; i < 300; i++) t.Region.Comes(boar, map.Within(home + new Vector2(0, 500)), 0, new(Errand.Wild, 1)); var foe = t.Region.Comes(boar, home, 0, new(Errand.Wild, 1))!; Assert.True(foe.Number > byte.MaxValue);
        var ada = t.Sit("Ada", "human", 1, true); t.Run(60, () => !foe.Foe.Alive); Assert.False(foe.Foe.Alive); Assert.True(ada.Hits.GetValueOrDefault("power_strike") > 0); Assert.Equal(0, t.Region.RefusedSteps);
    }
}
