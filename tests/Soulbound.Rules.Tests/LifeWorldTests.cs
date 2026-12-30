using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Every life has a world of its own, and nothing about which one is rolled twice.</summary>
public class LifeWorldTests
{
    [Fact]
    public void EveryLifeOfASoulGetsAnotherWorldAndItIsKnownBefore()
    {
        var soul = new SoulRecord(); var seen = new HashSet<ulong>();
        for (var n = 0; n < 200; n++)
        {
            var life = NewLife(); life.World = LifeWorld.New(Content, LifeWorld.Next(soul, 5)); Assert.True(seen.Add(life.World.Seed)); Assert.False(life.World.Moved);
            // The soul is saved in the Drift and comes back: the next world is still the same one.
            _ = new SoulInTheDrift(Content, soul, life, null); Assert.Equal(life.World, soul.LastWorld); var again = SavedSoul.Read(Content, SavedSoul.Write(Content, soul)); Assert.Equal(soul.LastWorld, again.LastWorld); Assert.Equal(LifeWorld.Next(soul, 5), LifeWorld.Next(again, 77));
        }
    }

    [Fact]
    public void TwoSoulsBeginInDifferentWorlds() => Assert.NotEqual(LifeWorld.Next(new SoulRecord(), 1), LifeWorld.Next(new SoulRecord(), 2));

    [Fact]
    public void ALifeWithoutAWorldDoesNotTakeTheLastOneFromItsSoul()
    {
        var soul = new SoulRecord { LastWorld = new(9, 1) }; _ = new SoulInTheDrift(Content, soul, NewLife(), null); Assert.Equal(new LifeWorld(9, 1), soul.LastWorld);
    }

    [Fact]
    public void ALifeThatWasSavedOnOlderLandSaysSo() => Assert.True(new LifeWorld(3, WorldGround.Version - 1).Moved);
}
