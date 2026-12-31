using System.Numerics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.Server;

namespace Soulbound.Played.Tests;

/// <summary>What the tests start from.</summary>
internal static class Given
{
    internal static string Data { get { for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!) if (File.Exists(Path.Combine(d.FullName, "data", "config.json"))) return Path.Combine(d.FullName, "data"); } }
    public static readonly ContentSet Content = ContentSet.Load(Data);
    /// <summary>The same, but nobody gives up: for tests that need a long fight.</summary>
    public static readonly ContentSet Stubborn = Unbent();
    private static ContentSet Unbent() { var c = ContentSet.Load(Data); foreach (var d in c.Creatures.Values) d.GivesUp = null; return c; }
    /// <summary>The same, but every thinking foe that is nearly beaten surrenders: for tests of what happens then.</summary>
    public static readonly ContentSet Yielding = Kneel();
    private static ContentSet Kneel() { var c = ContentSet.Load(Data); c.Config.Spec.Sparing.FightsOnChance = 0; return c; }
    /// <summary>With the dungeon.</summary>
    public static readonly Map Whole = Map.Load();
    public static readonly Map Map = Whole.Above;
    public static Bout Boar => Bout.All[0];
    public static Bout Knight => Bout.All[3];

    /// <summary>A few players around one creature, without any network.</summary>
    public static (PlayedRegion Region, Beast Beast, Fighter[] Players) Around(Bout bout, int players, ulong seed = 1)
    {
        var region = new PlayedRegion(Content, bout.On(Map), seed); var b = region.Beasts[0];
        return (region, b, [.. Enumerable.Range(0, players).Select(i => region.Join($"P{i}", region.NewLife(bout.Race), b.At + Vector2.Transform(new Vector2(0, -2), Matrix3x2.CreateRotation(i))))]);
    }

    /// <summary>One player does damage, as if a swing had landed.</summary>
    public static void Hurts(this PlayedRegion region, Fighter who, Beast b, double damage) { b.Foe.Hp -= damage; region.Wounded(b, who, damage); }
    public static double Most(this Fighter f) => LifeEngine.Derive(f.Life).MaxHp;
    /// <summary>A message with nothing new, as an honest game sends at least 20 times a second.</summary>
    public static void Stands(this Fighter f, double at, params Input[] presses) => f.Hear(at, new Spot(at, f.At, f.Yaw), f.Moved, presses);
}
