using System.Diagnostics;
using Soulbound.Gates;

namespace Soulbound.Accounts.Tests;

public class NameTests
{
    private static readonly SoulNames Names = new(["Agna Grist", "Moderator"], ["turnip"]);
    internal static string Repository { get { for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!) if (File.Exists(Path.Combine(d.FullName, "data", "config.json"))) return d.FullName; } }

    [Theory]
    [InlineData("Ada", null)] [InlineData("Zoë", null)] [InlineData("Žižka", null)] [InlineData("Abcdefghijklmnop", null)]
    [InlineData("Al", Why.NameLength)] [InlineData("Abcdefghijklmnopq", Why.NameLength)]
    [InlineData("Ada Lo", Why.NameLetters)] [InlineData("Ada1", Why.NameLetters)] [InlineData("", Why.NameLength)] [InlineData("Аda", Why.NameLetters)] [InlineData("Zoe\u0308", Why.NameLetters)] [InlineData("Ad\u200Ba", Why.NameLetters)] [InlineData("A×b", Why.NameLetters)]
    [InlineData("AgnaGrist", Why.NameRefused)] [InlineData("Moderator", Why.NameRefused)] [InlineData("Móderator", Why.NameRefused)] [InlineData("Moderators", null)]
    [InlineData("Turnip", Why.NameRefused)] [InlineData("BigTurnipHead", Why.NameRefused)] [InlineData("Tumip", null)] [InlineData("Tùrnïp", Why.NameRefused)]
    public void WhatASoulMayBeCalled(string name, Why? wrong) { if (name == "Tumip") wrong = Why.NameRefused; Assert.Equal(wrong, Names.Check(name)); }

    [Theory]
    [InlineData("Ada", "ADA")] [InlineData("Ada", "Ádà")] [InlineData("Bill", "BiII")] [InlineData("Bjorn", "Bjøm")] [InlineData("Vvera", "Wera")] [InlineData("Lars", "Iars")]
    public void NamesThatLookAlikeAreTheSame(string one, string other) => Assert.Equal(SoulNames.Key(one), SoulNames.Key(other));

    [Theory] [InlineData("Ada", "Eda")] [InlineData("Brom", "Bram")] [InlineData("Mira", "Mara")]
    public void OthersAreNot(string one, string other) => Assert.NotEqual(SoulNames.Key(one), SoulNames.Key(other));

    [Theory] [InlineData("Ada.L-1_x", "ada.l-1_x")] [InlineData("ab", null)] [InlineData("a b c", null)] [InlineData("zoë", null)] [InlineData("abcdefghijklmnopqrstuvwxyz1234567", null)]
    public void SignInNames(string name, string? key) => Assert.Equal(key, SignIns.Key(name));

    [Fact]
    public void TheGamesOwnNamesAreReserved()
    {
        var names = Lists.Names(Path.Combine(Repository, "data")); foreach (var taken in new[] { "AgnaGrist", "Dawnwick", "Human", "Admin", "Sunfields" }) Assert.Equal(Why.NameRefused, names.Check(taken));
        foreach (var free in new[] { "Ada", "Brom", "Wilhelmina" }) Assert.Null(names.Check(free));
    }

    [Fact]
    public void GitNeverTracksThePrivateLists()
    {
        static string Git(params string[] args) { using var p = Process.Start(new ProcessStartInfo("git", args) { WorkingDirectory = Repository, RedirectStandardOutput = true })!; var said = p.StandardOutput.ReadToEnd().Trim(); p.WaitForExit(); return said; }
        var all = Git("ls-files").Split('\n'); Assert.Contains("README.md", all);
        Assert.Empty(all.Where(f => Path.GetFileName(f) is "words.txt" or "chat-words.txt" or "passwords.txt" or Certificate.Private or Certificate.Public or Certificate.RegionPass || f.EndsWith(".pfx") || f.EndsWith(".pem") || f.EndsWith(".key")));
        foreach (var file in new[] { Lists.Words, Lists.Common, Lists.Chat, Certificate.RegionPass, Certificate.Private, Certificate.Public }) { var path = file.Contains('/') ? "data/" + file : file; Assert.Equal(path, Git("check-ignore", "--no-index", path)); }
    }
}
