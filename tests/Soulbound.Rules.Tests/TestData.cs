using Soulbound.Rules;

namespace Soulbound.Rules.Tests;

internal static class TestData
{
    private static readonly Lazy<ContentSet> Lazy = new(() => ContentSet.Load(DataDir));
    public static ContentSet Content => Lazy.Value;
    public static GameConfig Config => Content.Config;
    public static SpecConfig Spec => Config.Spec;

    public static string DataDir
    {
        get
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "data", "config.json"))) return Path.Combine(d.FullName, "data");
            throw new DirectoryNotFoundException("data/config.json not found above " + AppContext.BaseDirectory);
        }
    }

    /// <summary>A fresh life of the given race, at the world clock's zero.</summary>
    public static LifeState NewLife(string race = "human") => LifeEngine.Create(Content, Content.Races[race], 0);
}
