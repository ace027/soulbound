using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>Skill Interactions tab, Reactions.</summary>
public class ReactionTests
{
    private static ContentSet C => TestData.Content;
    private static StatusSpec Status => TestData.Spec.Status;
    private static readonly Dictionary<string, string> Table = new()
    {
        ["fire+water"] = "steam", ["fire+wind"] = "wildfire", ["earth+fire"] = "magma", ["earth+water"] = "mire", ["water+wind"] = "chill", ["earth+wind"] = "sandstorm", ["dark+light"] = "fracture_burst", ["earth+life"] = "overgrowth", ["dark+life"] = "rot",
    };

    [Fact]
    public void EveryPairOfMarksDoesWhatTheTableSaysInEitherOrder()
    {
        foreach (var a in Weave.Valence.Keys) foreach (var b in Weave.Valence.Keys)
        {
            var body = new Marks(); var ails = new Ailing(); Assert.Null(body.Hit(C, ails, a, 8, 0)); Assert.Equal(a, body.Now(0));
            var expected = a == b ? null : a == "null" || b == "null" ? "unravel" : Table.GetValueOrDefault(string.Join("+", new[] { a, b }.Order()));
            Assert.Equal(expected, body.Hit(C, ails, b, 8, 1)?.Id); Assert.Equal(expected is null ? b : null, body.Now(1));
        }
    }

    [Fact]
    public void AMarkFadesAndTheNextReactionHasToWait()
    {
        var body = new Marks(); var ails = new Ailing(); body.Hit(C, ails, "water", 8, 0); Assert.Null(body.Hit(C, ails, "earth", 8, 3)); Assert.Equal("earth", body.Now(3));
        Assert.Equal("mire", body.Hit(C, ails, "water", 8, 4)!.Id); Assert.Null(body.Hit(C, ails, "wind", 8, 4.5)); Assert.Null(body.Hit(C, ails, "water", 8, 5.9)); Assert.Equal("water", body.Now(5.9));
        Assert.Equal("chill", body.Hit(C, ails, "wind", 8, 6)!.Id);
    }

    [Theory]
    [InlineData(1)] [InlineData(4)] [InlineData(8)] [InlineData(14)] [InlineData(36)]
    public void AReactionIsNeverWorthMoreThanHalfOfItsHit(double power)
    {
        foreach (var id in C.Magic.Reactions.Kinds.Keys)
        {
            var r = Marks.Plan(C, id, power); var worth = r.Damage + r.Statuses.Sum(s => s.Power + C.Magic.PriceOf(s.Status, s.Seconds));
            Assert.InRange(worth, 0, power / 2 + 1e-9); Assert.All(r.Statuses, s => Assert.InRange(s.Seconds, 1e-9, Status.Effects[s.Status].Seconds));
        }
    }

    [Fact]
    public void AWeakHitHindersForAShorterTime()
    {
        PlannedStatus One(string id, double power, string status) => Marks.Plan(C, id, power).Statuses.Single(s => s.Status == status);
        Assert.Equal(2, One("mire", 4, "heavy_slow").Seconds); Assert.Equal(3, One("mire", 8, "heavy_slow").Seconds); Assert.Equal(2, One("overgrowth", 8, "bind").Seconds); Assert.Equal(1, One("sandstorm", 2, "blind").Seconds); Assert.Equal(4, One("chill", 8, "chill").Seconds);
        Assert.Equal((4, 4, 2), (One("magma", 8, "slow").Seconds, One("magma", 8, "burn").Seconds, One("magma", 8, "burn").Power)); Assert.Equal(2, One("magma", 4, "slow").Seconds);
        Assert.Equal((4, 2), (One("rot", 8, "rot").Seconds, One("rot", 8, "rot").Power)); Assert.Equal(2, One("rot", 4, "rot").Seconds);
        Assert.Equal(4, Marks.Plan(C, "fracture_burst", 8).Damage); Assert.Equal(2, One("wildfire", 8, "burn").Power);
        Assert.True(Marks.Plan(C, "unravel", 8).Def.Erases); var steam = Marks.Plan(C, "steam", 8).Def; Assert.Equal((3, 4), (steam.CloudMeters, steam.CloudSeconds));
        // The shorter time reaches the body, and big foes shake control off sooner.
        var ails = new Ailing(); new Marks().Suffer(C, ails, Marks.Plan(C, "mire", 4), 10); Assert.Equal(12, ails.Running["heavy_slow"].Until);
        var champion = new Ailing(); new Marks().Suffer(C, champion, Marks.Plan(C, "mire", 8), 0, lasts: 0.5, tier: "champion"); Assert.Equal(1.5, champion.Running["heavy_slow"].Until);
        var calamity = new Ailing(); new Marks().Suffer(C, calamity, Marks.Plan(C, "overgrowth", 8), 0, tier: "calamity"); Assert.Empty(calamity.Running);
    }

    [Fact]
    public void ABurnCountsAsAMarkForOneReactionOnly()
    {
        var body = new Marks(); var ails = new Ailing(); ails.Begin(Status, "burn", 0, 4);
        Assert.Equal("wildfire", body.Hit(C, ails, "wind", 8, 1)!.Id); Assert.True(ails.Has("burn"));
        Assert.Null(body.Hit(C, ails, "wind", 8, 3.5)); Assert.Equal("wind", body.Now(3.5));   // still burning, but spent
        // A new fire spell lights a new burn, which counts again. So does the mark of the first one: together they are one reaction.
        var second = new Marks(); var other = new Ailing(); second.Hit(C, other, "fire", 8, 0); other.Begin(Status, "burn", 0, 4);
        Assert.Equal("magma", second.Hit(C, other, "earth", 8, 0.5)!.Id); Assert.Null(second.Hit(C, other, "earth", 8, 2.6)); other.Begin(Status, "burn", 5.7, 4); Assert.Equal("magma", second.Hit(C, other, "earth", 8, 6)!.Id);
    }

    [Fact]
    public void WhatAReactionDidSetsNothingOff()
    {
        // Everything a reaction does comes back at the body as a triggered hit of every aspect, again and again. It must end at once.
        foreach (var id in C.Magic.Reactions.Kinds.Keys)
        {
            var body = new Marks(); var ails = new Ailing(); body.Suffer(C, ails, Marks.Plan(C, id, 8), 0);
            foreach (var a in Weave.Valence.Keys) Assert.Null(body.Hit(C, ails, a, 8, 3, triggered: true));
            Assert.Null(body.Now(3)); Assert.Null(body.Hit(C, ails, null, 8, 3));
            Assert.Null(body.Hit(C, ails, "wind", 8, 3));   // a burn that a reaction lit is no mark
        }
        // Two casters who hit as fast as they like get one reaction every two seconds.
        var foe = new Marks(); var on = new Ailing(); var count = 0; for (var i = 0; i <= 1000; i++) if (foe.Hit(C, on, i % 2 == 0 ? "light" : "dark", 8, i * 0.01) is not null) count++; Assert.InRange(count, 5, 6);
    }

    [Fact]
    public void WaterPutsOutAFriendsFireButNotWitchfire()
    {
        var friend = new Ailing(); friend.Begin(Status, "burn", 0, 4); var body = new Marks(); Assert.False(body.Soothe(friend, "wind")); Assert.True(body.Soothe(friend, "water")); Assert.False(friend.Has("burn")); Assert.False(body.Soothe(friend, "water"));
        friend.Begin(Status, "burn", 1, 4); body.Keep(friend); Assert.False(body.Soothe(friend, "water"));
        var steam = body.Hit(C, friend, "water", 8, 2)!; Assert.Equal("steam", steam.Id); body.Suffer(C, friend, steam, 2); Assert.True(friend.Has("burn"));
        body.Suffer(C, friend, Marks.Plan(C, "wildfire", 8), 2.1); body.Suffer(C, friend, steam, 2.2); Assert.True(friend.Has("burn"));   // it stays Witchfire
        var plain = new Ailing(); plain.Begin(Status, "burn", 0, 4); var near = new Marks(); near.Suffer(C, plain, steam, 1, target: false); Assert.True(plain.Has("burn")); near.Suffer(C, plain, steam, 1); Assert.False(plain.Has("burn"));
    }
}
