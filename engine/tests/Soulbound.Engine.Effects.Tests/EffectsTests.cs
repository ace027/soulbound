using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Soulbound.Engine.Contracts;
using Soulbound.Engine.Effects;
using Soulbound.Engine.Host;
using Soulbound.Engine.StandIns;

namespace Soulbound.Engine.Effects.Tests;

/// <summary>What can be checked without drawing.</summary>
public class EffectsTests
{
    private static readonly Font Everyday = new(Font.Everyday);

    private static ShaderLayout Layout(string shader) => Shaders.Load(typeof(EffectsPart).Assembly, shader).Layout;

    [Fact]
    public void UploadedStructsHaveTheSizeShadersExpect()
    {
        Assert.Equal(48, Unsafe.SizeOf<Spells.Spell>());
        Assert.Equal(48, Unsafe.SizeOf<Letter>());
        Assert.Equal(12, Layout("plate.frag").Offsets["Ink.Grow"]);
        Assert.Equal(16, Layout("plate.frag").Offsets["Ink.Spread"]);
        Assert.Equal(12, Layout("aura.vert").Offsets["Now.NewestAge"]);
    }

    [Fact]
    public void ThePartFillsTheEffectsSlot()
    {
        var parts = new PartFinder([typeof(EffectsPart).Assembly], typeof(StandInRenderer).Assembly, new HashSet<string>());
        Assert.Equal(typeof(EffectsPart), parts.TypeOf(PartSlot.Effects));
    }

    [Fact]
    public void ScreenColorsComeBackFromLinearLight()
    {
        var picked = new Vector3(0.01f, 0.35f, 1);
        Assert.True(Vector3.Distance(picked, Spells.Srgb(Colors.Linear(picked))) < 1e-4f);
    }

    [Theory]
    [InlineData(1 / 240f)]
    [InlineData(1 / 60f)]
    [InlineData(0.1f)]
    public void EveryAuraSparkIsBornOnceAtAnyFrameRate(float step)
    {
        var births = new List<int>();
        for (int frame = 1; frame * step < 5; frame++)
        {
            var (first, last) = Auras.BirthsBetween(10 + (frame - 1) * step, 10 + frame * step);
            for (int b = first; b <= last; b++) births.Add(b);
        }
        Assert.Equal(Enumerable.Range(births[0], births.Count), births);
        Assert.InRange(births.Count, 5 / Auras.Every - 5, 5 / Auras.Every + 1);
    }

    [Fact]
    public void ALongPauseFillsEachAuraRowOnce()
    {
        var (first, last) = Auras.BirthsBetween(3, 60);
        Assert.Equal(Enumerable.Range(0, Auras.Count), Enumerable.Range(first, last - first + 1).Select(Auras.Row).Order());
        Assert.Equal(Auras.Count - 1, Auras.Row(-1));
    }

    [Fact]
    public void TextIsCenteredAndLinesGoDown()
    {
        var font = Everyday;
        var letters = new List<Letter>();
        font.Write(letters, "Player 1\nStage 7", 26, 0.006f, centered: true, owner: 5);
        Assert.Equal(7 + 6, letters.Count); // Spaces have no square.
        Assert.All(letters, l => Assert.Equal(5u, l.Owner));
        // The empty border around a letter is part of its square, so the middle is only nearly 0.
        Assert.InRange(letters.Min(l => l.From.X) + letters.Max(l => l.To.X), -0.02f, 0.02f);
        Assert.True(letters.Take(7).Min(l => l.From.Y) > letters.Skip(7).Min(l => l.From.Y));

        letters.Clear();
        font.Write(letters, "Ab", 26);
        Assert.True(letters[0].To.Y <= Font.Spread && letters[0].From.X < letters[1].From.X);
    }

    [Fact]
    public void LettersDoNotOverlapInTheAtlas()
    {
        var font = Everyday;
        var letters = new List<Letter>();
        font.Write(letters, string.Concat(Font.Everyday.Select(c => (char)c)), 26);
        var boxes = letters.Select(l => (X0: l.UvFrom.X, Y0: l.UvTo.Y, X1: l.UvTo.X, Y1: l.UvFrom.Y)).Distinct().ToList();
        Assert.True(boxes.Count > 150);
        for (int i = 0; i < boxes.Count; i++)
        {
            Assert.True(boxes[i] is { X0: >= 0, Y0: >= 0, X1: <= 1, Y1: <= 1 });
            for (int j = 0; j < i; j++)
                Assert.False(boxes[i].X0 < boxes[j].X1 && boxes[j].X0 < boxes[i].X1 && boxes[i].Y0 < boxes[j].Y1 && boxes[j].Y0 < boxes[i].Y1);
        }
    }

    [Fact]
    public void UnknownLettersShowAsAMark()
    {
        var font = Everyday;
        var letters = new List<Letter>();
        font.Write(letters, "\u4E2D\U0001F525", 26); // A Chinese letter and an emoji of two halves.
        Assert.Equal(2, letters.Count);
        Assert.Equal(letters[0].UvFrom, letters[1].UvFrom);
    }
}
