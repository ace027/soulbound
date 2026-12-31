using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The other towns of a whole world on a server: what stands there, who lives there, and what they do when somebody misbehaves.</summary>
public class TownshipTests
{
    private static ContentSet C => Given.Content;
    private static readonly SeedLand Seed = new(C, 7);
    private static readonly Map World = Given.Whole.In(Seed);
    private static Township Thorn => World.Towns.First(t => t.Haven);

    private sealed class Test
    {
        public readonly PlayedRegion Region = new(C, World, 1); public readonly Fighter Who; public readonly List<Event> Heard = [];
        public Test(Vector2 at, double hour = 11, double standing = 20)
        {
            var w = C.Config.Assumed.LiveWorld; Region.Age = (9 * WorldClock.Hours + hour - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60; Region.Told += (_, e) => Heard.Add(e);
            var life = Region.NewLife("human"); life.BornClockMinutes = -1e5; life.Standings[Faction].Now = standing; Who = Region.Join("Ada", life, at); Run(0.2);
        }
        public static string Faction => C.People.Towns.Towns.Find(t => t.Id == Thorn.Id)!.Faction;
        public static string Post(string role) => C.People.Everybody.First(p => p.Home == Thorn.Id && p.Role == role).Id;
        public Vector3? At(string post) => Region.Folk.At(C.People.ById[post]);
        public void Beside(string post) { var at = At(post)!.Value.Down(); Who.Led(at + new Vector2(1, 0), 0); Run(0.2); }
        public void Run(double seconds, Func<bool>? until = null) { for (var i = 0; i < seconds / PlayedRegion.Seconds && until?.Invoke() != true; i++) { Region.Step(); foreach (var f in Region.Fighters) { f.Stands(Region.Now); if (!f.Fight.Fallen) f.Life.Hp = f.Most(); } } }
        public List<Event> News(AssaultNews what) => [.. Heard.Where(e => e.Kind == EventKind.Assault && e.Who == (int)what)];
    }

    [Fact]
    public void TheirWallsHousesAndLampsStandWhereThePlanHasThem()
    {
        foreach (var t in World.Towns.Where(t => t.Haven))
        {
            Vector3 On(double x, double z) { var at = Seed.Here(x, z); return World.Land.On(at) + new Vector3(0, 1, 0); }
            foreach (var wall in t.Plan.Things.Where(x => x.What == TownPlan.Wall)) Assert.True(World.Land.Hit(On(wall.X + wall.FaceX * 3, wall.Z + wall.FaceZ * 3), On(wall.X - wall.FaceX * 3, wall.Z - wall.FaceZ * 3), out _), $"{t.Id} has a hole in its wall");
            foreach (var (x, z) in t.Plan.Gates) { var (dx, dz) = ((x - t.Plan.Place.X) / TownPlan.WallAt, (z - t.Plan.Place.Z) / TownPlan.WallAt); Assert.True(World.Land.Passes(World.Land.On(Seed.Here(x + dx, z + dz)), World.Land.On(Seed.Here(x - dx, z - dz)), 1), $"a gate of {t.Id} is shut"); }
            Assert.Equal(7, t.Works.Count); Assert.NotEmpty(t.Plan.Things.Where(x => x.What == TownPlan.Lamp)); Assert.InRange(t.Gap(t.Shrine), 0, 0.1f);
        }
    }

    [Fact]
    public void AJettyCarriesWhoeverWalksOutToTheBoat()
    {
        foreach (var end in Seed.Earth.Boats.SelectMany(b => new[] { b.A, b.B })) for (var far = 0.0; far < end.Length; far += 0.5) { var on = Moorings.On(end, far, Seed); Assert.InRange(World.Land.Floor(on + Vector3.UnitY * 0.5f, out _) - on.Y, -0.02f, 0.3f); }
    }

    [Fact]
    public void TheirPeopleHaveTheirDayAndTalkToWhoeverComes()
    {
        var t = new Test(Thorn.Middle); var all = C.People.Everybody.Where(p => World.Towns.Any(w => w.Haven && w.Id == p.Home)).ToList(); Assert.Equal(World.Towns.Count(w => w.Haven) * C.People.Towns.Posts.Count, all.Count);
        foreach (var p in all) { if (t.At(p.Id) is not { } at) continue; Assert.InRange(at.Y - World.Land.Height(at.X, at.Z), -0.05f, 4); Assert.False(World.Land.Hit(at + new Vector3(0, 0.6f, 0), at + new Vector3(0, 1.7f, 0), out _)); }
        var smith = Test.Post("smith"); Assert.False(t.Region.Folk.Do(t.Who, new Say(SayKind.Chat, smith)).Done); t.Beside(smith); var said = t.Region.Folk.Do(t.Who, new Say(SayKind.Chat, smith)); Assert.True(said.Done); Assert.NotNull(said.Trait); Assert.Equal(Thorn.Id, t.Who.Life.Towns.Here);
        bool Forges() => t.Region.Grounds.Work(t.Who, C.Recipes.Values.First(r => r.Station == Crafting.Forge).Id, 1) != WorkUse.NotHere; t.Who.Led(Thorn.Works.First(w => w.Id == Crafting.Forge).At + new Vector2(1.6f, 0), 0); Assert.True(Forges()); t.Who.Led(Thorn.Shrine, 0); Assert.False(Forges());
        t.Who.Led(World.Town, 0); t.Run(0.2); Assert.Equal(People.TownHome, t.Who.Life.Towns.Here);
    }

    [Fact]
    public void NobodyThereAsksForWhatCantBeDoneHereYet()
    {
        var t = new Test(Thorn.Middle); var life = t.Who.Life; Assert.NotEmpty(Errands.On(life, Thorn.Id, life.Quests.BoardDay)); Assert.Empty(Quests.In(life, Thorn.Id));
        life.Towns.HasGround = null; Assert.NotEmpty(Quests.In(life, Thorn.Id)); Link.Renew(C, life, null); Assert.Empty(Quests.In(life, Thorn.Id));
    }

    [Fact]
    public void TheirTradersSellWhereTheyStand()
    {
        var t = new Test(Thorn.Middle + new Vector2(0, 300)); t.Who.Life.Belongings!.Coin = 500; var ware = Merchant.Materials(C)[0].Id; ItemUse Buys() => t.Region.Grounds.Do(t.Who, new Chore(ChoreKind.Buy, ware)); Assert.Equal(ItemUse.NotHere, Buys());
        t.Beside(Test.Post("trader")); Assert.Equal(ItemUse.Done, Buys());
        // Whoever is not welcome there only has the one before the gate.
        t.Who.Life.Standings[Test.Faction].Now = -45; Assert.Equal(ItemUse.NotHere, Buys()); t.Beside(Test.Post("gate_trader")); Assert.Equal(ItemUse.Done, Buys());
    }

    [Fact]
    public void TheirGuardsComeAndShutTheirOwnGate()
    {
        var t = new Test(Thorn.Middle); var guard = C.People.Everybody.Where(p => p.Home == Thorn.Id && Attacks.IsGuard(p)).First(p => t.At(p.Id) is not null).Id; t.Beside(guard); Assert.True(t.Region.Folk.Do(t.Who, new Say(SayKind.Attack, guard)).Done);
        var body = t.Region.Assaults.InFights.Single().Key; for (var i = 0; i < 400 && !t.Who.Fight.Alarmed; i++) { t.Who.Do(() => { if (t.Who.Fight.StartSwing() is not null) t.Who.Fight.SwingLands(body.Foe); }); t.Run(0.05); }
        Assert.True(t.Who.Fight.Alarmed); t.Run(25, () => t.Region.Assaults.InFights.Count > 1); Assert.True(t.Region.Assaults.InFights.Count > 1, "nobody comes"); Assert.All(t.Region.Assaults.InFights.Values, p => Assert.Equal(Thorn.Id, p.Home));
        Assert.False(Reputation.TownOpen(t.Who.Life, Thorn.Id)); Assert.True(Reputation.TownOpen(t.Who.Life)); Assert.NotEmpty(t.News(AssaultNews.Alarm));
        t.Who.Led(Thorn.Middle + new Vector2(0, 400), 0); t.Run(20, () => !t.Who.Fight.Alarmed); Assert.False(t.Who.Fight.Alarmed); t.Run(240, () => t.Region.Assaults.OnFoot.Count == 0 && t.Region.Assaults.InFights.Count == 0); Assert.Empty(t.Region.Assaults.OnFoot); Assert.Empty(t.Region.Assaults.InFights);
    }

    [Fact]
    public void WhoeverIsStruckThereRunsToTheirOwnGuards()
    {
        var t = new Test(Thorn.Middle); var post = C.People.Everybody.First(p => p.Home == Thorn.Id && !Attacks.FightsBack(C, p) && !p.Child && !p.Outside && t.At(p.Id) is not null).Id; t.Beside(post); Assert.True(t.Region.Folk.Do(t.Who, new Say(SayKind.Attack, post)).Done); var body = t.Region.Assaults.InFights.Single().Key; var from = body.At;
        for (var hp = body.Foe.Hp; body.Foe.Hp == hp;) { t.Who.Do(() => { if (t.Who.Fight.StartSwing() is not null) t.Who.Fight.SwingLands(body.Foe); }); t.Run(0.05); }
        t.Run(90, () => !t.Region.Assaults.InFights.ContainsKey(body)); Assert.NotEmpty(t.News(AssaultNews.Told)); Assert.InRange(Vector2.Distance(from, body.At), 1, 130); Assert.True(t.Who.Life.Wrongs.Exists(w => w.Person == post));
    }
}
