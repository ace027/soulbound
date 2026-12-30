using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Who is paid for a creature that several players fought.</summary>
public class PayTests
{
    private static double Kills(Fighter f) => f.Life.Counter(Counters.Kills);

    /// <summary>Each hurts it by a share of its health, the last one to the end, and all fights are over a little later.</summary>
    private static (PlayedRegion Region, Fighter[] Players) Shared(ulong seed, params double[] shares)
    {
        var (region, b, players) = Given.Around(Given.Boar, shares.Length, seed); var all = b.Foe.Hp;
        foreach (var f in players) f.Do(() => f.Fight.Engage(b.Foe));
        for (var i = shares.Length - 1; i >= 0; i--) region.Hurts(players[i], b, i == 0 ? b.Foe.Hp : all * shares[i]);
        Assert.False(b.Solid); for (var i = 0; i < 20; i++) region.Step(); Assert.All(players, f => Assert.False(f.Fight.InFight));
        return (region, players);
    }

    [Theory]
    [InlineData(0.79, 0.21, true)]
    [InlineData(0.81, 0.19, false)]
    public void AFifthOfTheDamageIsAKill(double first, double second, bool paid)
    {
        var (region, players) = Shared(1, first, second);
        Assert.Equal(1, Kills(players[0])); Assert.Equal(paid ? 1 : 0, Kills(players[1])); Assert.Equal(paid, players[1].Life.XpEarned > players[0].Life.XpEarned * 0.99);
        Assert.Equal(paid ? 2 : 1, region.Journal.Lines.Count(l => l.What == What.Share));
    }

    [Fact]
    public void WhoeverOwnsASkillThatGrewHearsWhatItBecame()
    {
        var link = Given.Content.Growth.Evolutions.First(e => Given.Content.Skills.TryGetValue(e.From, out _) && Given.Content.Skills.TryGetValue(e.To, out _) && e is { Usage: null, Deed: null } && Learns(e)); var (region, b, players) = Given.Around(Given.Boar, 1, 1); var f = players[0]; Learns(link, f.Life); var heard = new List<Event>(); region.Told += (_, e) => heard.Add(e);
        f.Do(() => f.Fight.Engage(b.Foe)); region.Hurts(f, b, b.Foe.Hp); for (var i = 0; i < 20; i++) region.Step();
        Assert.Contains($"{link.From}>{link.To}", heard.Single(e => e.Kind == EventKind.Paid).Text.Split(',')); Assert.True(f.Life.Skills.ContainsKey(link.To)); Assert.Contains(heard, e => e.Kind == EventKind.Life);

        static bool Learns(EvolutionLink e, LifeState? life = null)
        {
            life ??= LifeEngine.Create(Given.Content, Given.Content.Races["human"], 0); life.Skills[e.From] = new SkillState { Id = e.From, Level = e.AtMastery, UsesSingle = 5 }; return new SkillGrowth(life, life.Growth).Next(e.From) is { Waits: Waits.Nothing };
        }
    }

    [Fact]
    public void IfNobodyDidAFifthWhoeverDidMostIsPaid()
    {
        var (_, players) = Shared(1, 0.18, 0.17, 0.17, 0.16, 0.16, 0.16);
        Assert.Equal([1, 0, 0, 0, 0, 0], players.Select(Kills));
    }

    [Fact]
    public void CoinAndThingsAreSharedAndNothingIsMade()
    {
        var odd = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var (region, players) = Shared(seed, 0.5, 0.5); var left = region.Journal.Lines.Single(l => l.What == What.Left); var got = region.Journal.Lines.Where(l => l.What == What.Share).ToList();
            Assert.Equal(left.A, got.Sum(g => g.A)); Assert.Equal(left.N, got.Sum(g => g.N)); Assert.InRange(Math.Abs(got[0].A - got[1].A), 0, 1); if (left.A % 2 == 1) odd++;
            Assert.Empty(region.Journal.Check(region, [(players[0].Life.Belongings!.Coin - got[0].A, 0), (players[1].Life.Belongings!.Coin - got[1].A, 0)]));
        }
        Assert.True(odd > 0);
    }

    [Fact]
    public void WhoeverFellIsPaidButHasNotWon()
    {
        var (region, b, players) = Given.Around(Given.Boar, 2); foreach (var f in players) f.Do(() => f.Fight.Engage(b.Foe));
        region.Hurts(players[1], b, b.Foe.Hp / 2); players[1].Life.Hp = 0; for (var i = 0; i < 10; i++) region.Step(); Assert.False(players[1].Fight.InFight);
        var fights = players[1].Life.Counter(Counters.FightsWon); region.Hurts(players[0], b, b.Foe.Hp); for (var i = 0; i < 10; i++) region.Step();
        Assert.Equal(1, Kills(players[1])); Assert.True(players[1].Life.XpEarned > 0); Assert.Equal(0, players[1].Life.Hp); Assert.True(players[1].Fight.Fallen); Assert.Equal(fights, players[1].Life.Counter(Counters.FightsWon));
    }

    [Fact]
    public void AWholeCreatureOwesNobodyAnything()
    {
        var (region, b, players) = Given.Around(Given.Boar, 2); foreach (var f in players) f.Do(() => f.Fight.Engage(b.Foe));
        region.Hurts(players[1], b, b.Foe.Hp / 2); region.Healed(b); region.Hurts(players[0], b, b.Foe.Hp);
        Assert.Single(region.Journal.Lines, l => l.What == What.Share); for (var i = 0; i < 10; i++) region.Step(); Assert.Equal(0, Kills(players[1]));
    }
}
