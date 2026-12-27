using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.Characters.Tests;

public class BodyChooserTests
{
    /// <summary>One player far away, then soldiers in a line from the camera.</summary>
    private sealed class Line(int soldiers)
    {
        private readonly BodyChooser _chooser = new(Enumerable.Range(0, soldiers + 1).Select(i => i == 0 ? CharacterKind.Player : CharacterKind.Soldier));
        private readonly Body[] _bodies = new Body[soldiers + 1];

        /// <summary>Returns the soldiers with a full body.</summary>
        public int[] At(RenderSettings settings, bool restarted, params float[] distances)
        {
            var people = distances.Prepend(500).Select(d => new CharacterState { Position = new Vector3(0, 0, d) }).ToArray();
            int full = _chooser.Choose(people, Vector3.Zero, settings, restarted, _bodies);
            Assert.Equal(Body.Player, _bodies[0]);
            int[] chosen = [.. Enumerable.Range(0, distances.Length).Where(i => _bodies[i + 1] == Body.Soldier)];
            Assert.Equal(chosen.Length + 1, full);
            return chosen;
        }
    }

    private static readonly RenderSettings Settings = new();

    [Fact]
    public void ASoldierKeepsTheFullBodyUntilTheOuterEdge()
    {
        var line = new Line(1);
        Assert.Empty(line.At(Settings, false, 30));
        Assert.Equal([0], line.At(Settings, false, 27));
        Assert.Equal([0], line.At(Settings, false, 32));
        Assert.Empty(line.At(Settings, false, 34));
        Assert.Empty(line.At(Settings, false, 30));
    }

    [Fact]
    public void TheNearestGoFirstButNobodyLosesTheirBodyToANewcomer()
    {
        var line = new Line(4);
        var two = Settings with { FullBodyLimit = 2 };
        Assert.Equal([1, 3], line.At(two, false, 20, 5, 15, 10));
        Assert.Equal([1, 3], line.At(two, false, 1, 25, 2, 30));
        Assert.Equal([0, 1], line.At(two, false, 1, 25, 2, 40));
    }

    [Fact]
    public void ARestartForgetsWhoHadABody()
    {
        var line = new Line(1);
        Assert.Equal([0], line.At(Settings, false, 27));
        Assert.Empty(line.At(Settings, true, 30));
    }

    [Fact]
    public void EveryoneMeansEveryoneAndLeavesNothingBehind()
    {
        var line = new Line(3);
        Assert.Equal([0, 1, 2], line.At(Settings with { EveryoneAnimated = true, FullBodyLimit = 1 }, false, 1, 30, 200));
        Assert.Equal([0], line.At(Settings, false, 1, 30, 200));
    }
}
