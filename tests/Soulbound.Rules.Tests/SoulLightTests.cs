using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

/// <summary>The color of a soul's light: it follows how the soul lives, changes little by little, and changes nothing else.</summary>
public class SoulLightTests
{
    private static ContentSet Content => TestData.Content;
    private static SoulLightAssumed Test => Content.Config.Assumed.SoulLight;

    private static LifeState Lived(params (string Tag, double Amount)[] deeds)
    {
        var l = TestData.NewLife(); foreach (var (tag, amount) in deeds) l.Lifetime[tag] = amount;
        return l;
    }

    private static SoulRecord After(params LifeState[] lives) { var soul = new SoulRecord(); foreach (var l in lives) SoulEngine.EndLife(Content, soul, l, null); return soul; }

    private static void Same(SoulLight a, SoulLight b)
    {
        Assert.Equal(a.First, b.First); Assert.Equal(a.Mercy, b.Mercy, 9); Assert.Equal(a.Cruelty, b.Cruelty, 9);
        foreach (var way in Test.Ways.Keys) Assert.Equal(a.Ways.GetValueOrDefault(way), b.Ways.GetValueOrDefault(way), 9);
    }

    [Fact]
    public void ANewSoulHasNoColorYet()
    {
        var light = SoulLight.Of(Content, new SoulRecord(), TestData.NewLife());
        Assert.Null(light.First); Assert.Equal(0, light.Fullness); Assert.Equal(0, light.Mercy); Assert.Equal(0, light.Cruelty);
    }

    [Theory]
    [InlineData("melee", "battle")]
    [InlineData("magic", "weaving")]
    [InlineData("crafting", "making")]
    [InlineData("exploration", "wandering")]
    [InlineData("social", "bonds")]
    [InlineData("meditation", "peace")]
    public void EveryWayOfPlayingHasItsOwnLight(string tag, string way) => Assert.Equal(way, SoulLight.Of(Content, new SoulRecord(), Lived((tag, 40))).First);

    [Fact]
    public void AFightWonWithMagicIsMagic() => Assert.Null(SoulLight.Of(Content, new SoulRecord(), Lived(("combat", 90), ("magic", 90))).Second);

    [Fact]
    public void TheFirstLifeCanFillASoulAndALaterOneMovesItAtMostHalfway()
    {
        var soul = After(Lived(("melee", 1e9))); Assert.Equal(1, soul.Ways["battle"], 3);
        var light = SoulLight.Of(Content, soul, Lived(("magic", 1e9)));
        Assert.Equal(1 - Test.MostPerLife, light.Ways["battle"], 3); Assert.Equal(Test.MostPerLife, light.Ways["weaving"], 3);
    }

    [Fact]
    public void ItChangesLittleByLittleAsALifeGoesOn()
    {
        var soul = After(Lived(("melee", 500))); var last = 0.0;
        for (var magic = 5; magic <= 500; magic += 5)
        {
            var now = SoulLight.Of(Content, soul, Lived(("magic", magic))).Mix["weaving"];
            Assert.InRange(now - last, 0, 0.12); last = now;   // also where magic overtakes fighting
        }
        Assert.True(last > 0.4);
    }

    [Fact]
    public void DyingNeverMakesItJump()
    {
        var soul = After(Lived(("melee", 80), ("exploration", 30), ("mercy", 12))); var life = Lived(("magic", 60), ("melee", 25), ("cruelty", 9), ("mercy", 3)); life.Mercy = 7; life.Cruelty = 4; soul.Mercy = 20;
        var before = SoulLight.Of(Content, soul, life); SoulEngine.EndLife(Content, soul, life, "dire_boar");
        Same(before, SoulLight.Of(Content, soul, null)); Same(before, SoulLight.Of(Content, soul, TestData.NewLife())); Assert.Equal((27, 4), (soul.Mercy, soul.Cruelty));   // deeds, not what the life leaned to
    }

    [Fact]
    public void MercyBrightensItAndNeverUndoesCruelty()
    {
        var cruel = SoulLight.Of(Content, new SoulRecord { Cruelty = 50 }, TestData.NewLife()); var both = SoulLight.Of(Content, new SoulRecord { Cruelty = 50, Mercy = 500 }, TestData.NewLife());
        Assert.True(cruel.Cruelty > 0); Assert.Equal(cruel.Cruelty, both.Cruelty); Assert.True(both.Mercy > cruel.Mercy);
        Assert.Equal(0, SoulLight.Of(Content, new SoulRecord { Mercy = 500 }, TestData.NewLife()).Cruelty);
    }

    [Fact]
    public void LookingAtItChangesNothing()
    {
        var soul = After(Lived(("melee", 80))); var kept = soul.Ways.ToDictionary(); var life = Lived(("magic", 60));
        SoulLight.Of(Content, soul, life);
        Assert.Equal(kept, soul.Ways); Assert.Equal(60, life.Lifetime["magic"]); Assert.Single(life.Lifetime);
    }

    [Fact]
    public void EveryWayIsNamedInWords() { foreach (var way in Test.Ways.Keys) Assert.Contains($"ui.soul.way.{way}", Content.Strings.Keys); }
}
