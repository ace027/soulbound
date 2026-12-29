using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>Which wild groups of a world stand in it, and when beaten ones come back.</summary>
public class HerdTests
{
    private static readonly ContentSet C = new Meadow().Content;
    private static readonly WorldLife Life = new(C, WorldGround.Of(C.Lands, WorldGenerator.Build(C.Lands, 4)));

    private readonly Herds _herds = new(C, Life);
    private readonly Dictionary<int, int> _here = [];
    private readonly HashSet<int> _busy = [];
    private int _woken;
    private void Look(double now, params (double, double)[] at) => _herds.Look(now, at, _busy.Contains, (g, n) => { _here.Add(g.Number, n); _woken++; }, g => Assert.True(_here.Remove(g.Number)));
    private static double Off(WorldGroup a, WorldGroup b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    private static WorldGroup Pack => Life.Groups.First(g => g.Count >= 3 && C.Creatures[g.Creature].Tier == "lesser");

    [Fact]
    public void OnlyTheGroupsNearSomebodyAreAwake()
    {
        var a = Pack; var b = Life.Groups.MaxBy(g => Off(a, g))!; Look(0, (a.X, a.Z), (b.X, b.Z)); Assert.Equal(Life.Groups.Where(g => Off(a, g) <= Herds.Wakes || Off(b, g) <= Herds.Wakes).Select(g => g.Number).Order(), _here.Keys.Order()); Assert.Equal(_here.Keys.Order(), _herds.Awake);
        Look(1, (a.X + 190, a.Z)); Assert.Contains(a.Number, _here.Keys); Assert.DoesNotContain(b.Number, _here.Keys);
        _busy.Add(a.Number); Look(2, (a.X + 230, a.Z)); Assert.Contains(a.Number, _here.Keys); _busy.Clear(); Look(3, (a.X + 230, a.Z)); Assert.DoesNotContain(a.Number, _here.Keys);
        var before = _woken; Look(4, (a.X + 230, a.Z)); Assert.Equal(before, _woken);
    }

    [Fact]
    public void ABeatenGroupIsBackAfterItsTimeAndNeverInSight()
    {
        var g = Pack; var wait = WorldLife.ReturnsAfterMinutes(C, g.Creature) * 60; Look(0, (g.X, g.Z)); Assert.Equal(g.Count, _here[g.Number]);
        _herds.Loses(g.Number, 100); Assert.Equal(g.Count - 1, _herds.Left(g.Number)); Assert.Equal(100 + wait, _herds.FullAt(g.Number)); _herds.Loses(g.Number, 160); Assert.Equal(160 + wait, _herds.FullAt(g.Number));
        Look(200, (g.X + 250, g.Z)); Look(210, (g.X, g.Z)); Assert.Equal(g.Count - 2, _here[g.Number]);   // going away and coming back heals them, but brings nobody back
        Look(161 + wait, (g.X + 59, g.Z)); Assert.Equal(g.Count - 2, _here[g.Number]); Look(162 + wait, (g.X + 61, g.Z)); Assert.Equal(g.Count, _here[g.Number]); Assert.Null(_herds.FullAt(g.Number));
    }

    [Fact]
    public void OneWaitsLongerWhereItWasLetGo() { var g = Pack; _herds.Loses(g.Number, 0, 9000); _herds.Loses(g.Number, 10); Assert.Equal(9000, _herds.FullAt(g.Number)); for (var i = 0; i < 9; i++) _herds.Loses(g.Number, 20); Assert.Equal(0, _herds.Left(g.Number)); }

    [Fact]
    public void ASaveKeepsTheLossesAndWhoIsAwake()
    {
        var g = Pack; Look(0, (g.X, g.Z)); _herds.Loses(g.Number, 50); var saved = Keeper.Save(C, 1, _herds.Keep); var again = new Herds(C, Life); Keeper.Load(C, saved, 1, again.Keep);
        Assert.Equal(_herds.Awake, again.Awake); Assert.Equal((_herds.Left(g.Number), _herds.FullAt(g.Number)), (again.Left(g.Number), again.FullAt(g.Number))); Assert.Equal(saved, Keeper.Save(C, 1, again.Keep));
    }
}
