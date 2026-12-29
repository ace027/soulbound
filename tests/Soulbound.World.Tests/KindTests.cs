using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>Every creature that can stand in a world knows how to fight, and fights the way the Bestiary says.</summary>
public class KindTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static IEnumerable<CreatureDef> Living => C.Creatures.Values.Where(d => d.Tier != "calamity" && C.Areas.Lands.Any(l => l.Creatures.Contains(d.Id)));
    public static IEnumerable<object[]> Wild => Kind.Wild.Select(k => new object[] { k.Id });

    [Fact]
    public void EveryCreatureOfTheLandsHasMoves()
    {
        Assert.Equal([], Living.Where(d => !Kind.Knows(d.Id)).Select(d => d.Id)); Assert.True(Living.Count() > 35);
        Assert.Equal([], Kind.Wild.Where(k => !C.Creatures.ContainsKey(k.Id)).Select(k => k.Id)); Assert.True(Kind.Knows(C.Areas.Rules.Wanderer.Creature));
    }

    [Theory, MemberData(nameof(Wild))]
    public void AKindFightsTheWayItsBehaviorSays(string id)
    {
        var (k, d) = (Kind.Of(id), C.Creatures[id]);
        Assert.Equal(d.Behavior == "ambusher", k.LiesLow > 0); Assert.Equal(d.Behavior is "ambusher" or "skirmisher", k.DrawsBack > 0); Assert.Equal(d.Behavior is "caster" or "controller", k.Moves.Any(m => m.Under));
        Assert.Equal(d.Tier is "elite" or "champion" && d.Behavior != "ambusher", k.Warns > 0);
        Assert.All(k.Moves, m => { Assert.True(m.WindUp >= 0.6f); Assert.True(m.TooNear < m.From); Assert.True(m.From <= m.Length || m.Under); Assert.True(m.Under || k.Bulk + 0.3f < m.From, "its own body keeps the player out of its reach"); });
        // Wherever the player stands within its longest reach, something fits or it can walk to where it does.
        Assert.True(k.Moves[0].TooNear == 0, "it can do nothing against someone right in front of it");
    }

    [Theory, MemberData(nameof(Wild))]
    public void ItFindsThePlayerAndStrikes(string id)
    {
        var k = Kind.Of(id); var m = new Meadow(); var p = m.Join(0, 0); var (mind, body) = m.Put(id, 0, 7); mind.Provoke(p); var drew = false; var rose = 0f;
        var struck = 0; var before = Mood.Rest; m.Pass(25, () => { if (mind.Mood == Mood.Strike && before != Mood.Strike) struck++; before = mind.Mood; drew |= mind.Mood == Mood.Back; rose = MathF.Max(rose, mind.Aloft); if (mind.BlowIn is not null) Assert.Equal(0, mind.Aloft); return false; });
        Assert.True(struck >= 4, $"{struck} blows in 25 seconds"); Assert.True(body.Blows.Count(b => b.Outcome != BlowOutcome.Missed) >= 2, $"{body.Blows.Count} blows landed"); Assert.Equal(k.DrawsBack > 0, drew); Assert.Equal(k.Rises, rose);
    }

    [Fact]
    public void OneThatDrewBackComesAgain()
    {
        var m = new Meadow(); var p = m.Join(0, 0); var (mind, _) = m.Put("storm_hawk", 0, 5); mind.Provoke(p); m.Pass(20, () => mind.Mood == Mood.Back); Assert.Equal(Mood.Back, mind.Mood); var near = Vector3.Distance(mind.At, p.At);
        m.Pass(1.3); Assert.True(Vector3.Distance(mind.At, p.At) > near + 3); m.Pass(6, () => mind.Mood == Mood.WindUp); Assert.Equal(Mood.WindUp, mind.Mood);
    }
}
