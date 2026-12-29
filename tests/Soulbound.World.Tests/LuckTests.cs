using System.Numerics;
using Soulbound.World;

namespace Soulbound.World.Tests;

public class LuckTests
{
    /// <summary>What the game engine's own dice (RandomNumberGenerator, Godot 4.8) gave for these seeds. Saves from before the minds moved out of the engine hold their state.</summary>
    [Theory]
    [InlineData(1ul, 6818897392469921195ul, new[] { 0.625149965f, 4.358964920f, 5.162238121f, -2.816537619f }, new[] { 5, 0, 1, 6 })]
    [InlineData(42ul, 9342168596144522960ul, new[] { -1.697927952f, -0.867091179f, -2.586436272f, 1.105960369f }, new[] { 2, 6, 0, 5 })]
    [InlineData(9223372036854775807ul, 7370691873036143729ul, new[] { 6.793937683f, -2.937901497f, -2.809485674f, 0.794619322f }, new[] { 1, 2, 4, 0 })]
    public void ItIsTheEnginesOwn(ulong seed, ulong end, float[] shares, int[] whole)
    {
        var luck = new Luck(seed); for (var i = 0; i < 4; i++) { Assert.Equal(shares[i], luck.Between(-3f, 8f)); Assert.Equal(whole[i], luck.Between(0, 6)); }
        Assert.Equal(end, luck.State);
    }

    [Fact]
    public void ANumberFromOneToItselfCostsNoLuck() { var luck = new Luck(1); var before = luck.State; Assert.Equal(4, luck.Between(4, 4)); Assert.Equal(before, luck.State); }

    [Theory]
    [InlineData(Shape.Lane, 3, 1, 0, 2.9f, true)]
    [InlineData(Shape.Lane, 3, 1, 0.8f, 1, false)]
    [InlineData(Shape.Lane, 3, 1, 0, -1, false)]
    [InlineData(Shape.Cone, 3, 45, 1, 1.5f, true)]
    [InlineData(Shape.Cone, 3, 45, 2, 0.3f, false)]
    [InlineData(Shape.Cone, 3, 45, 0, -0.5f, true)]
    [InlineData(Shape.Circle, 3, 0, 0, -3.2f, true)]
    [InlineData(Shape.Circle, 3, 0, 0, -3.3f, false)]
    public void AMarkReachesWhoStandsInIt(Shape shape, float length, float width, float x, float z, bool reaches)
    {
        Assert.Equal(reaches, Move.Reaches(shape, length, width, Vector3.Zero, 0, new(x, 0, z)));
        Assert.Equal(reaches, Move.Reaches(shape, length, width, new(5, 0, 5), MathF.PI / 2, new(5 + z, 1, 5 - x)));   // turned to the side, and on a slope
    }

    [Fact]
    public void ItTurnsTheShortWayAround() { Assert.Equal(-0.1f, Space.Between(-3.1f, 3.0831853f), 4); Assert.Equal(3.2f, Space.Turn(3.1f, -3.0f, 1, 0.1f), 4); }
}
