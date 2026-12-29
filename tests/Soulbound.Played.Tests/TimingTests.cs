using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Whose moment counts when messages take time.</summary>
public class TimingTests
{
    private const double Blow = 1.0;

    /// <summary>A knight's blow lands at 1.0 s. The player's messages arrive 0.05 s late, and the one with the guard, pressed 0.1 s before the blow, at some moment.</summary>
    private static (BlowOutcome? Came, double SettledAt) Guard(double arrives, double pressed = Blow - 0.1, double talksUntil = Blow - 0.12)
    {
        var (region, b, players) = Given.Around(Given.Knight, 1); var f = players[0]; double settled = -1; region.Told += (_, e) => { if (e.Kind == EventKind.Blow && settled < 0) settled = region.Now; };
        while (region.Now < Blow - 0.06) { f.Hear(region.Now, new Spot(Math.Min(region.Now - 0.05, talksUntil), f.At, f.Yaw), 0, []); region.Step(); }
        var move = b.Kind.Moves[0]; region.Launch(new Falling { By = b, Move = move, At = Blow, From = f.At - Flat.Facing(0), Yaw = 0, Aimed = f });
        for (var sent = false; region.Now < Blow + 0.6; region.Step())
            if (!sent && region.Now + PlayedRegion.Seconds >= arrives) { sent = true; f.Hear(arrives, new Spot(arrives - 0.05, f.At, f.Yaw), 0, [new Input(1, Press.GuardUp, pressed)]); }
            else if (!sent && region.Now - 0.05 <= talksUntil) f.Hear(region.Now, new Spot(region.Now - 0.05, f.At, f.Yaw), 0, []);
        var line = region.Journal.Lines.Where(l => l.What == What.Blow).ToList(); return (line.Count == 0 ? null : (BlowOutcome)line[0].N, settled);
    }

    [Fact]
    public void AGuardInTimeCountsEvenIfItsMessageIsOnTheWay() => Assert.Equal(BlowOutcome.Parried, Guard(Blow + 0.08).Came);

    [Fact]
    public void AfterAFifthOfASecondTheBlowIsSettledWithoutIt()
    {
        var (came, at) = Guard(Blow + 0.27); Assert.Equal(BlowOutcome.Hit, came); Assert.InRange(at, Blow + 0.19, Blow + 0.26);
    }

    [Fact]
    public void APressCantChangeWhatTheLastMessageAlreadyCovered() => Assert.Equal(BlowOutcome.Hit, Guard(Blow + 0.13, talksUntil: 99).Came);

    [Fact]
    public void ABladeThatArrivesIsToldAtOnceAndWithTheNextTwoPictures()
    {
        // The game's blade is up to one picture ahead of the server's, so one message alone could come a hair too early and cost 50 ms.
        var link = new Link(Given.Content, Given.Map, 1, "One", "human"); link.Receive(Packets.Welcome(5, 0), 0); link.Stand(default, 0); Assert.NotNull(link.Send(0));
        link.Stand(default, 0); Assert.Null(link.Send(0.016)); link.Stand(default, 0, hurry: true); Assert.NotNull(link.Send(0.032)); link.Stand(default, 0); Assert.NotNull(link.Send(0.048)); link.Stand(default, 0); Assert.NotNull(link.Send(0.064)); link.Stand(default, 0); Assert.Null(link.Send(0.080));
    }

    [Fact]
    public void ANewLifeDoesntBreakAChainOfSwings()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); var fight = Link.Renew(Given.Content, region.NewLife("human"), null); var first = fight.StartSwing()!; Assert.Equal(0, first.Step); fight.Advance(first.Seconds + 0.01);
        fight = Link.Renew(Given.Content, region.NewLife("human"), fight); var second = fight.StartSwing()!; Assert.Equal(1, second.Step); Assert.Null(fight.StartSwing());
    }

    [Fact]
    public void TheGameItselfKnowsAtOnceThatABlockAllowsACounter()
    {
        var life = new PlayedRegion(Given.Content, Given.Map, 1).NewLife("human"); life.Skills["counterblow"] = new SkillState { Id = "counterblow", LastUsedMinute = life.ClockMinutes }; var fight = Link.Renew(Given.Content, life, null);
        fight.MeetsGuard(); Assert.False(fight.StartSwing()!.Counter); fight.Advance(2);   // no guard, no counter
        fight.RaiseGuard(); fight.MeetsGuard(); Assert.True(fight.StartSwing()!.Counter);
    }

    [Fact]
    public void AHitDoesntWaitForALostPartOfALife()
    {
        var link = new Link(Given.Content, Given.Map, 1, "One", "human"); link.Receive(Packets.Welcome(5, 0), 0); var hit = Packets.Bytes(2, new Event(EventKind.Hit, 3, 12)); var paid = Packets.Bytes(3, new Event(EventKind.Paid, 1));
        void Hears(int update, params byte[][] events) => link.Receive(Packets.State(5, new Sight(update, [], []), default, events, out _), update * 0.05);
        Hears(1, hit, paid); Assert.Equal(EventKind.Hit, Assert.Single(link.Happened).Kind);
        Hears(2, hit, paid); Assert.Single(link.Happened);
        Hears(3, Packets.Bytes(1, new Event(EventKind.Raised, 0)), hit, paid); Assert.Equal([EventKind.Hit, EventKind.Raised, EventKind.Paid], link.Happened.Select(e => e.Kind));
    }

    [Fact]
    public void WhoeverIsThrownOffBalanceDoesntStrike()
    {
        var (region, b, players) = Given.Around(Given.Knight, 2); var blow = new Falling { By = b, Move = b.Kind.Moves[0], At = 0.3, From = players[0].At - Flat.Facing(0), Yaw = 0, Aimed = players[0] };
        region.Launch(blow); region.Stop(b, 0.2); for (var i = 0; i < 12; i++) region.Step(); Assert.True(blow.Stopped); Assert.DoesNotContain(region.Journal.Lines, l => l.What == What.Blow);
    }

    [Fact]
    public void OneBlowMeetsEachPlayerInTheirOwnWay()
    {
        var (region, b, players) = Given.Around(Given.Knight, 2); players[1].Hear(0, new Spot(0, players[0].At, 0), 0, []);   // both in the same spot
        var two = new PlayedRegion(Given.Content, Given.Knight.On(Given.Map), 1); b = two.Beasts[0]; var at = b.At + new System.Numerics.Vector2(0, -2); var guards = two.Join("Guards", two.NewLife("human"), at); var stands = two.Join("Stands", two.NewLife("human"), at);
        two.Launch(new Falling { By = b, Move = b.Kind.Moves[0], At = 0.4, From = at - Flat.Facing(0), Yaw = 0, Aimed = guards });
        for (var i = 1; i < 12; i++) { var now = i * PlayedRegion.Seconds; if (now < 0.29) guards.Stands(now); else guards.Stands(now, new Input(1, Press.GuardUp, 0.3)); stands.Stands(now); two.Step(); }
        var came = two.Journal.Lines.Where(l => l.What == What.Blow).ToDictionary(l => l.Player, l => (BlowOutcome)l.N); Assert.Equal(BlowOutcome.Parried, came[0]); Assert.Equal(BlowOutcome.Hit, came[1]); Assert.Equal(guards.Most(), guards.Life.Hp); Assert.True(stands.Life.Hp < stands.Most());
    }

    [Fact]
    public void ACreatureLeavesWhoeverDidNothingToItAlone()
    {
        var table = new Table(Given.Content, Given.Boar.On(Given.Map), Network.Usual, 4); table.Sit("Fights", "human", 1, false); table.Sit("Watches", "human", 2, false).Bot.Idle = true; var fought = false;
        Assert.True(table.Run(60, () => { var t = table.Region.Beasts[0].Target; if (t is not null) { fought = true; Assert.Equal("Fights", t.Name); } return !table.Region.Beasts[0].Solid; })); Assert.True(fought);
    }

    [Fact]
    public void ACreatureTurnsToWhoeverHurtItMost()
    {
        var (region, b, players) = Given.Around(Given.Knight, 2); b.Hurt(players[0], players[0].At, 0); region.Hurts(players[0], b, 5); region.Hurts(players[1], b, 60);
        for (var i = 0; i < 200 && b.Target != players[1]; i++) { foreach (var f in players) { f.Life.Hp = f.Most(); f.Stands(region.Now); } region.Step(); }
        Assert.Equal(players[1], b.Target);
    }
}
