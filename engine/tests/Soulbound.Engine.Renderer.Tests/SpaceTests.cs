namespace Soulbound.Engine.Renderer.Tests;

public class SpaceTests
{
    [Fact]
    public void StretchesNeverOverlapAndAllComesBack()
    {
        var space = new Space("things", 10_000, 16);
        int all = space.Free;
        var random = new Random(5);
        var taken = new List<(int Start, int Length)>();
        for (int i = 0; i < 5000; i++)
        {
            if (taken.Count > 0 && (taken.Count > 40 || random.Next(2) == 0))
            {
                int at = random.Next(taken.Count);
                space.Give(taken[at].Start, taken[at].Length);
                taken.RemoveAt(at);
                continue;
            }
            int length = random.Next(1, 120), start = space.Take(length);
            Assert.True(start >= 0 && start + length <= all);
            Assert.All(taken, t => Assert.True(start + length <= t.Start || t.Start + t.Length <= start));
            taken.Add((start, length));
        }
        foreach (var (start, length) in taken) space.Give(start, length);
        Assert.Equal(all, space.Free);
        // One whole stretch again, not many small ones.
        Assert.Equal(0, space.Take(all));
    }

    [Fact]
    public void AFullBufferSaysSo()
    {
        var space = new Space("things", 64, 16);
        space.Take(40);
        Assert.Contains("things", Assert.Throws<InvalidOperationException>(() => { space.Take(17); }).Message);
    }
}
