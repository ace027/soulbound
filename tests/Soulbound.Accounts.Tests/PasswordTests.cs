using Soulbound.Gates;

namespace Soulbound.Accounts.Tests;

public class PasswordTests
{
    /// <summary>Few rounds, so that the tests are quick.</summary>
    internal static readonly Passwords Quick = new(["a well known phrase"], rounds: 10);

    [Theory]
    [InlineData("green kettle by the sea", null)] [InlineData("gx7Kq2!mWz9p", null)] [InlineData("zwölf Bären tanzen", null)]
    [InlineData("gx7Kq2!mWz9", Why.PasswordShort)] [InlineData("A well KNOWN phrase", Why.PasswordCommon)]
    [InlineData("password1234", Why.PasswordCommon)] [InlineData("Soulbound12345", Why.PasswordCommon)] [InlineData("aaaaaaaaaaaaaaaa", Why.PasswordCommon)] [InlineData("abcabcabcabcabcabcabc", Why.PasswordCommon)]
    [InlineData("qwertyuiop123", Why.PasswordCommon)] [InlineData("adalovelace1234", Why.PasswordCommon)]
    public void WhichAreGoodEnough(string password, Why? wrong) => Assert.Equal(wrong, Quick.Check(password, "adalovelace"));

    [Fact] public void HalfACharacterIsNone() => Assert.Equal(Why.PasswordCommon, Quick.Check("half \ud800 a character", "ada"));

    [Fact] public void TooLong() { Assert.Null(Quick.Check(string.Concat(Enumerable.Repeat("xk4!Qz", 21)), "ada")); Assert.Equal(Why.PasswordLong, Quick.Check(string.Concat(Enumerable.Repeat("xk4!Qz", 22)), "ada")); }

    [Fact]
    public void OnlyTheRightOneFits()
    {
        var kept = Quick.Make("zwölf Bären tanzen"); Assert.True(Quick.Fits("zwölf Bären tanzen", kept)); Assert.True(Quick.Fits("zwo\u0308lf Ba\u0308ren tanzen", kept)); Assert.False(Quick.Fits("Zwölf Bären tanzen", kept));
        Assert.False(Quick.Fits("zwölf Bären tanzen", null)); Assert.False(Quick.Fits("nobody has this password", null)); Assert.False(Quick.Fits("\ud800", kept)); Assert.NotEqual(kept, Quick.Make("zwölf Bären tanzen"));
    }

    [Fact]
    public void TheRealOneIsSlowAndOldHashesStayGoodWhenItGetsSlower()
    {
        var real = new Passwords([]); var kept = real.Make("green kettle by the sea"); Assert.Equal(600_000, BitConverter.ToInt32(kept)); Assert.True(Quick.Fits("green kettle by the sea", kept)); Assert.True(real.Fits("green kettle by the sea", Quick.Make("green kettle by the sea")));
    }
}

public class TallyTests
{
    [Fact]
    public void AfterSoManyOneHasToWaitUntilTheFirstIsLongAgo()
    {
        var t = 0.0; var tally = new Tally(3, TimeSpan.FromSeconds(60), () => t); for (var i = 0; i < 3; i++) { Assert.Equal(0, tally.Try("a")); t += 10; }
        Assert.Equal(30, tally.Try("a")); Assert.Equal(0, tally.Try("b")); t = 60; Assert.Equal(0, tally.Try("a")); Assert.Equal(10, tally.Try("a")); tally.Undo("a"); Assert.Equal(0, tally.Try("a"));
    }
}
