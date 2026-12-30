using System.Numerics;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Things and work on the server: the bag, the stalls, piles on the ground, gathering and the stations. For every press there is somebody who cheats with it.</summary>
public class ThingsTests
{
    private static ContentSet C => Given.Content;
    private static MaterialDef Sold => Merchant.Materials(C).MaxBy(m => Outfit.Price(C, m) is var p && p < 60 ? p : 0)!;

    /// <summary>Players side by side, and no creatures.</summary>
    private sealed class Place
    {
        public readonly PlayedRegion Region; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses = new int[4];
        public Place(Vector2 at, int players = 1)
        {
            Region = new PlayedRegion(C, Given.Map with { Start = at, Creatures = [], Camps = [] }, 1); Region.Told += (f, e) => Heard.Add((f, e));
            Who = [.. Enumerable.Range(0, players).Select(i => Region.Join($"P{i}", Region.NewLife("human"), at + new Vector2(i * 0.4f, 0)))]; foreach (var f in Who) { Own(f).Coin = 100; Own(f).Goods.Clear(); } Pass(0.3); Heard.Clear();
        }
        public static Belongings Own(Fighter f) => f.Life.Belongings!;
        public Belongings Bag(int who = 0) => Own(Who[who]);
        public int Has(string what, int who = 0) => Bag(who).Goods.GetValueOrDefault(what);
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { Region.Step(); foreach (var f in Who) if (!f.Adrift) f.Stands(Region.Now); } }
        /// <summary>Press, and hear what comes of it.</summary>
        public int Says(Press what, int other = 0, string thing = "", Vector2 to = default, int who = 0)
        {
            var number = ++_presses[who]; Who[who].Stands(Region.Now, new Input(number, what, Region.Now, (ushort)other, thing, to)); Pass(0.1); return (int)(Told(who, EventKind.Answer).LastOrDefault(e => e.Who == number) is { Kind: EventKind.Answer } e ? e.A : -1);
        }
        public ItemUse Does(Chore c, int who = 0) => (ItemUse)Says(Press.Chore, (int)c.What, c.Id, new(c.Count, c.Place), who);
        public WorkUse Works(string recipe, int count = 1, int who = 0) => (WorkUse)Says(Press.Work, 0, recipe, new(count, 0), who);
        public ItemUse Picks(int place, int who = 0) => (ItemUse)Says(Press.Gather, place, who: who);
        public void Walks(Vector2 to, int who = 0) { var f = Who[who]; for (var i = 0; i < 2000 && Vector2.Distance(f.At, to) > 0.01f; i++) { Region.Step(); foreach (var g in Who) if (g != f) g.Stands(Region.Now); f.Hear(Region.Now, new Spot(Region.Now, f.At + Flat.Unit(to - f.At) * Math.Min(0.2f, Vector2.Distance(f.At, to)), 0), f.Moved, []); } Pass(0.3); }
        public IEnumerable<Event> Told(int who, EventKind kind) => Heard.Where(h => h.To == Who[who] && h.Heard.Kind == kind).Select(h => h.Heard);
        public Find Read(int who, EventKind kind) { var parts = Told(who, kind).ToList(); var last = parts.FindLastIndex(e => e.Part == 0); return Grounds.Read(C, [.. parts.Skip(last).Take(parts[last].Parts).SelectMany(e => e.Bytes.ToArray())]); }
        public string All(int who = 0) => string.Join(", ", new[] { $"{Bag(who).Coin} coin" }.Concat(Bag(who).All.Select(Chore.Like)).Concat(Bag(who).Goods.OrderBy(g => g.Key).Select(g => $"{g.Value} {g.Key}")));
    }

    /// <summary>A free spot this near, or a little farther.</summary>
    private static Vector2 Beside(Vector2 at, float gap) => Enumerable.Range(0, 200).Select(i => at + (gap + i * 0.005f) * new Vector2(MathF.Cos(i), MathF.Sin(i))).First(p => Vector2.Distance(Given.Map.Around(p, 0.6f), p) < 0.001f);
    private static int Growing(string key) => Array.FindIndex(Given.Map.Growing, g => g.Key == key);
    private static Place Near(string key, int players = 1) => new(Beside(Given.Map.Growing[Growing(key)].At.Down(), 1), players);
    private static Place Stall(int players = 1) => new(Beside(Given.Map.Stalls[0].At, 2), players);
    private static Place Station(string id) => new(Beside(Given.Map.Stations.First(s => s.Id == id).At, 1.8f));
    private static Place Field(int players = 1) => new(Given.Map.Clear(new(-60, 60), 1), players);

    [Fact]
    public void AStallTakesCoinAndGivesThings()
    {
        var t = Stall(); var m = Sold; var price = Merchant.Asks(t.Who[0].Life, m);
        Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Buy, m.Id))); Assert.Equal((100 - price, 1), (t.Bag().Coin, t.Has(m.Id))); Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Sell, m.Id))); Assert.Equal((100 - price + Merchant.Pays(C, m), 0), (t.Bag().Coin, t.Has(m.Id)));
        var piece = Merchant.Gear(C).First(g => Merchant.Asks(t.Who[0].Life, g) <= t.Bag().Coin); Assert.Equal(ItemUse.Done, t.Does(Chore.Buy(piece))); var mine = t.Bag().Bag.Single(g => Chore.Like(g) == Chore.Like(piece)); mine.Condition = 0.5;
        Assert.Equal(ItemUse.Done, t.Does(Chore.With(ChoreKind.Mend, t.Who[0].Life, mine))); Assert.Equal(1, mine.Condition); Assert.Equal(ItemUse.Done, t.Does(Chore.With(ChoreKind.Sell, t.Who[0].Life, mine))); Assert.DoesNotContain(mine, t.Bag().Bag);
    }

    /// <summary>The bars, what sleeps and what was looked at belong to the life on the server.</summary>
    [Fact]
    public void ThePageOfSkillsWorksOnTheServer()
    {
        var t = Field(); var life = t.Who[0].Life; foreach (var id in new[] { "power_strike", "battle_cry", "ember_touch", "endurance" }) life.Skills[id] = new SkillState { Id = id }; var fight = t.Who[0].Fight; var bar = fight.SkillBar.ToList();
        Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Bar, "", Place: 2))); t.Says(Press.Arrange, 0, bar[2]); Assert.Equal(bar[2], fight.SkillBar[0]); Assert.Contains(t.Told(0, EventKind.Life), _ => true);
        Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Bar, "", Place: 0))); Assert.Equal(bar, fight.SkillBar);
        Assert.Equal(ItemUse.Done, t.Does(Chore.Seen(life.Skills.Keys))); Assert.False(fight.IsNew("endurance"));
        foreach (var wrong in new Chore[] { new(ChoreKind.Bar, "", Place: 7), new(ChoreKind.Bar, "", Place: -1), Chore.Seen(["nothing", ""]) }) Assert.NotEqual(ItemUse.Done, t.Does(wrong));
    }

    [Fact]
    public void NobodyCheatsAtAStall()
    {
        var t = Stall(); t.Bag().Coin = 1; var all = t.All(); var life = t.Who[0].Life; var weapon = t.Bag().Main!;
        Assert.Equal(ItemUse.TooPoor, t.Does(new(ChoreKind.Buy, Sold.Id)));
        Assert.Equal(ItemUse.TooPoor, t.Does(Chore.Buy(Merchant.Gear(C)[0])));
        Assert.Equal(ItemUse.NotForSale, t.Does(new(ChoreKind.Buy, C.Materials.Values.First(m => !m.Sold).Id)));
        Assert.Equal(ItemUse.NotForSale, t.Does(Chore.Buy(new Gear { Kind = "sword", Material = "heartsteel", Quality = "legendary" })));
        Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "iron", 5)));   // there is none
        t.Bag().Goods["iron"] = 2; Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "iron", 3))); Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "iron", -3))); Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "iron", 0))); Assert.Equal(2, t.Has("iron")); t.Bag().Goods.Clear();
        Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "sword/heartsteel/legendary/", Place: 0))); Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, Chore.Like(weapon), Place: 7)));
        Assert.Equal(ItemUse.NotHere, t.Does(Chore.With(ChoreKind.Sell, life, weapon)));   // it is in the hand
        Assert.Equal(ItemUse.Done, t.Does(Chore.With(ChoreKind.TakeOff, life, weapon))); Assert.Equal(ItemUse.NotForSale, t.Does(Chore.With(ChoreKind.Sell, life, weapon))); Assert.Equal(ItemUse.Done, t.Does(Chore.With(ChoreKind.Wear, life, weapon)));   // what a soul is given at first
        Assert.Equal(all, t.All());
    }

    [Fact]
    public void NobodyTradesFarFromAStall()
    {
        var t = Field(); t.Bag().Goods["iron"] = 2; var all = t.All(); t.Bag().Main!.Condition = 0.5;
        Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Buy, Sold.Id))); Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Sell, "iron"))); Assert.Equal(ItemUse.NotHere, t.Does(Chore.With(ChoreKind.Mend, t.Who[0].Life, t.Bag().Main!)));
        Assert.Equal((all, 0.5), (t.All(), t.Bag().Main!.Condition));
    }

    [Fact]
    public void NonsenseDoesNothing()
    {
        var t = Stall(); t.Bag().Goods["iron"] = 3; var all = t.All(); var odd = new[] { 0f, -1, 1, 1e9f, float.NaN, float.PositiveInfinity, -1e30f };
        foreach (var kind in new[] { 0, 1, 6, 9, 10, 11, 12, 13, 77, 255 }) foreach (var id in new[] { "", "iro", "sword/", "////", "||", "a|ember_bolt|shard", new string('x', 60) }) foreach (var n in odd) t.Says(Press.Chore, kind, id, new(n, n));
        foreach (var p in new[] { Press.Gather, Press.PickUp }) foreach (var n in new[] { 0, 24, 255 }) t.Says(p, n); foreach (var n in odd) t.Says(Press.Work, 0, "sword:iron", new(n, n)); t.Says(Press.Work, 0, "nothing", new(1, 0)); t.Says(Press.Rest, 200);
        Assert.Equal(all, t.All()); Assert.Empty(t.Who[0].Holds.Piles); Assert.Null(t.Who[0].Fight.Work);
    }

    [Fact]
    public void WhatIsLaidDownLiesThereForItsOwnerAlone()
    {
        var t = Field(2); t.Bag().Goods["iron"] = 5; Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Drop, "iron", 3))); Assert.Equal(2, t.Has("iron")); var pile = Assert.Single(t.Who[0].Holds.Piles); Assert.Equal(3, t.Read(0, EventKind.Pile).Goods["iron"]); Assert.Empty(t.Told(1, EventKind.Pile));
        t.Does(new(ChoreKind.Drop, "iron")); Assert.Same(pile, Assert.Single(t.Who[0].Holds.Piles)); Assert.Equal(4, pile.What.Goods["iron"]);
        Assert.Equal(ItemUse.NotHere, (ItemUse)t.Says(Press.PickUp, pile.Number, who: 1)); Assert.Equal(0, t.Has("iron", 1));   // it is right beside them
        var at = t.Who[0].At; t.Walks(at + new Vector2(0, 6)); Assert.Equal(ItemUse.NotHere, (ItemUse)t.Says(Press.PickUp, pile.Number)); t.Walks(at);
        Assert.Equal(ItemUse.Done, (ItemUse)t.Says(Press.PickUp, pile.Number)); Assert.Equal(5, t.Has("iron")); Assert.Equal(4, t.Read(0, EventKind.Found).Goods["iron"]); Assert.Empty(t.Who[0].Holds.Piles); Assert.Equal(0, t.Told(0, EventKind.Pile).Last().Parts);
        Assert.Equal(ItemUse.NotHere, (ItemUse)t.Says(Press.PickUp, pile.Number)); Assert.Equal(5, t.Has("iron"));   // it is gone now
    }

    [Fact]
    public void WhatIsTooHeavyStaysInThePile()
    {
        var t = Field(); const int many = 5000; var pile = new Find(); pile.Add("iron", many);
        t.Region.Grounds.Lay(t.Who[0], pile); Assert.Equal(ItemUse.Done, (ItemUse)t.Says(Press.PickUp, 0)); var had = t.Has("iron"); Assert.InRange(had, 1, many - 1); Assert.Equal(many - had, t.Who[0].Holds.Piles[0].What.Goods["iron"]); Assert.Equal(ItemUse.TooHeavy, (ItemUse)t.Says(Press.PickUp, 0)); Assert.Equal(had, t.Has("iron"));
    }

    [Fact]
    public void PilesLieForADayAndNothingIsLostWhenThereAreMany()
    {
        var t = Field(); var f = t.Who[0]; var kinds = C.Materials.Keys.Take(60).ToList();
        for (var i = 0; i < 40; i++) { foreach (var id in kinds) { var one = new Find(); one.Add(id, 1); t.Region.Grounds.Lay(f, one); } t.Walks(f.At + new Vector2(0, 1.4f)); }
        Assert.Equal(Grounds.MostPiles, f.Holds.Piles.Count); Assert.Equal(40 * 60, f.Holds.Piles.Sum(p => p.What.Goods.Values.Sum())); Assert.Equal(f.Holds.Piles.Count, f.Holds.Piles.Select(p => p.Number).Distinct().Count());
        t.Region.Grounds.Step(); Assert.Equal(Grounds.MostPiles, f.Holds.Piles.Count); t.Pass(C.Config.Assumed.LiveWorld.DayMinutes * 60 + 1); Assert.Empty(f.Holds.Piles);
    }

    [Fact]
    public void AHeapOfThingsTravelsInParts()
    {
        var t = Field(); var heap = new Find(); foreach (var id in C.Materials.Keys.Take(30)) heap.Add(id, 1234); for (var i = 0; i < 60; i++) heap.Gear.Add(new Gear { Kind = "sword", Material = "iron", Quality = "fine", Condition = i / 100.0 });
        t.Region.Grounds.Lay(t.Who[0], heap); var parts = t.Told(0, EventKind.Pile).ToList(); Assert.InRange(parts.Count, 2, 40); Assert.All(parts, p => Assert.InRange(Packets.Bytes(1, p).Length, 1, 1100)); var read = t.Read(0, EventKind.Pile); Assert.Equal(heap.Goods.OrderBy(g => g.Key), read.Goods.OrderBy(g => g.Key)); Assert.Equal(heap.Gear.Select(g => g.Condition), read.Gear.Select(g => g.Condition));
    }

    [Fact]
    public void EverybodyHasPlantsOfTheirOwn()
    {
        var t = Near("sunwort", 2); var n = Growing("sunwort"); var seconds = C.Config.Spec.Gathering.Seconds;
        for (var i = 0; i < 2; i++) { Assert.Equal(ItemUse.Done, t.Picks(n, i)); t.Pass(seconds + 0.3); Assert.InRange(t.Has("sunwort", i), 1, 2); Assert.Equal((n, 1f), (t.Told(i, EventKind.Grown).Single().Who, t.Told(i, EventKind.Grown).Single().A)); Assert.Equal((int)Finding.Gathered, t.Told(i, EventKind.Found).First().Who); Assert.Equal(ItemUse.NotHere, t.Picks(n, i)); }
        t.Heard.Clear(); t.Pass(C.Config.Spec.Gathering.GrowsBackDays * C.Config.Assumed.LiveWorld.DayMinutes * 60); Assert.Equal(0f, t.Told(0, EventKind.Grown).Single().A); Assert.Equal(ItemUse.Done, t.Picks(n));
    }

    [Fact]
    public void ARareOneIsThereOnlyOnce()
    {
        var t = Near("wheelflower", 2); var n = Growing("wheelflower"); Assert.Equal(ItemUse.Done, t.Picks(n)); t.Pass(0.2); Assert.Equal(ItemUse.Done, t.Picks(n, 1)); t.Pass(C.Config.Spec.Gathering.Seconds + 0.5);
        Assert.InRange(t.Has("wheelflower"), 1, 2); Assert.Equal(0, t.Has("wheelflower", 1)); Assert.Null(t.Who[1].Fight.Gathering); Assert.Single(t.Told(1, EventKind.Stopped)); Assert.Equal(1f, t.Told(1, EventKind.Grown).Single().A); Assert.Equal(ItemUse.NotHere, t.Picks(n, 1));
    }

    [Fact]
    public void NobodyGathersFromAfarOrWhileWalking()
    {
        var t = Near("sunwort"); var n = Growing("sunwort"); Assert.Equal(ItemUse.NotHere, t.Picks(Growing("wheelflower"))); var at = t.Who[0].At; Assert.Equal(ItemUse.Done, t.Picks(n)); t.Walks(at + new Vector2(1, 0)); t.Pass(4); Assert.Equal(0, t.Has("sunwort")); Assert.Empty(t.Told(0, EventKind.Grown));
        t.Walks(at + Flat.Unit(at - Given.Map.Growing[n].At.Down()) * 3); Assert.Equal(ItemUse.NotHere, t.Picks(n)); t.Walks(at); Assert.Equal(ItemUse.Done, t.Picks(n)); t.Says(Press.Rest, 1); t.Pass(4); Assert.Equal(0, t.Has("sunwort"));
    }

    [Fact]
    public void WorkNeedsItsStationItsMaterialsAndItsTime()
    {
        var t = Station(Crafting.Forge); var r = C.Recipes["sword:iron"]; Assert.Equal(WorkUse.Lacking, t.Works(r.Id)); foreach (var (id, count) in r.Takes) t.Bag().Goods[id] = count * 3; var had = t.Has("iron");
        Assert.Equal(WorkUse.NotHere, t.Works(C.Recipes.Values.First(x => x.Station == Crafting.BrewingTable).Id)); Assert.Equal(WorkUse.Ready, t.Works(r.Id, 2)); t.Pass(r.Minutes * 60 - 2); Assert.Empty(t.Told(0, EventKind.Found)); t.Pass(3);
        Assert.Contains((Finding)t.Told(0, EventKind.Found).Single().Who, new[] { Finding.Made, Finding.Ruined }); Assert.Equal(r.Id, t.Told(0, EventKind.Found).Single().Text); t.Pass(r.Minutes * 60 + 1); Assert.Equal(2, t.Told(0, EventKind.Found).Count()); Assert.Equal((1f, (float)WorkUse.Ready), ((float)t.Told(0, EventKind.Stopped).Single().Who, t.Told(0, EventKind.Stopped).Single().A));
        Assert.Equal(2, t.Who[0].Life.Counter(Counters.Crafts));
    }

    [Fact]
    public void ASpellIsSetIntoAWeaponAtItsStationAndFilledAgain()
    {
        var t = Station(Crafting.Forge); var (f, blade) = (t.Who[0], t.Bag().Main!); f.Life.Skills["ember_bolt"] = new() { Id = "ember_bolt" }; var wish = Chore.Enchant(f.Life, blade, "ember_bolt", "shard"); var minutes = C.Imbuing.Enchanting.Minutes * 60; var at = f.At;
        Assert.Equal(ItemUse.TooPoor, t.Does(wish)); t.Bag().Goods["shard"] = 2; foreach (var bad in new[] { "ember_bolt|nothing", "nothing|shard", "flame_burst|shard", "ember_bolt" }) Assert.NotEqual(ItemUse.Done, t.Does(wish with { Id = $"{Chore.Like(blade)}|{bad}" })); Assert.Null(f.Fight.Enchanting);
        Assert.Equal(ItemUse.Done, t.Does(wish)); t.Pass(minutes / 2); t.Walks(at + Flat.Unit(at - Given.Map.Stations.First(s => s.Id == Crafting.Forge).At) * 3); Assert.Equal((float)WorkUse.NotHere, t.Told(0, EventKind.Stopped).Single().A); Assert.Null(f.Fight.Enchanting); Assert.Equal(ItemUse.NotHere, t.Does(wish)); Assert.Equal(2, t.Has("shard"));
        t.Walks(at); t.Heard.Clear(); Assert.Equal(ItemUse.Done, t.Does(wish)); t.Pass(minutes - 2); Assert.Null(blade.In?.Weave); t.Pass(3); var said = t.Told(0, EventKind.Stopped).Single(); Assert.Equal((3, "ember_bolt", (float)wish.Place), (said.Who, said.Text, said.A)); Assert.NotEmpty(t.Told(0, EventKind.Life)); Assert.Equal(1, t.Has("shard"));
        // Full, so there is nothing to fill. How a charge is filled, the tests of the rules say.
        var fill = Chore.With(ChoreKind.Fill, f.Life, blade); Assert.Equal(ItemUse.NotNow, t.Does(fill)); Assert.Equal(ItemUse.NotNow, t.Does(Chore.With(ChoreKind.Fill, f.Life, t.Bag().All.First(g => g.In is null))));
    }

    [Fact]
    public void ARuneIsCarvedAtItsStation()
    {
        var t = Station(Crafting.Forge); var f = t.Who[0]; var blade = new Gear { Kind = "sword", Material = "iron", Quality = "fine" }; t.Bag().Bag.Add(blade); t.Bag().Goods["crystal"] = 2; t.Bag().Goods["shard"] = 1; var wood = C.Materials.Values.First(m => m is { Kind: "wood", Grade: "common" }).Id; t.Bag().Goods[wood] = 1;
        var wish = Chore.Carve(f.Life, blade, "rune_of_winds", null); Assert.Equal(ItemUse.NotNow, t.Does(wish)); f.Life.FormsTaken.Add("runesmith"); Assert.NotEqual(ItemUse.Done, t.Does(Chore.Carve(f.Life, blade, "rune_of_nothing", null))); Assert.NotEqual(ItemUse.Done, t.Does(Chore.Carve(f.Life, blade, "rune_of_winds", "rune_of_life"))); Assert.Equal(ItemUse.NotHere, t.Does(new(ChoreKind.Practice, wood)));
        var minutes = C.Imbuing.Runes.Minutes * 60; Assert.Equal(ItemUse.Done, t.Does(wish)); t.Pass(minutes + 1); Assert.Equal(["rune_of_winds"], blade.In!.Runes); Assert.Equal(1, t.Has("crystal")); var said = t.Told(0, EventKind.Stopped).Single(); Assert.Equal((4, "rune_of_winds", (float)wish.Place), (said.Who, said.Text, said.A));
        Assert.Equal(ItemUse.Done, t.Does(Chore.Carve(f.Life, blade, "rune_of_life", "rune_of_winds"))); t.Pass(minutes + 1); Assert.Equal(["rune_of_life"], blade.In.Runes);
        t = Station(Crafting.Workbench); f = t.Who[0]; f.Life.FormsTaken.Add("runesmith"); t.Bag().Goods["shard"] = 1; t.Bag().Goods[wood] = 1; Assert.Equal(ItemUse.Done, t.Does(new(ChoreKind.Practice, wood))); t.Pass(minutes + 1); Assert.Equal(-1, t.Told(0, EventKind.Stopped).Single().A); Assert.Equal((0, 0, 1), (t.Has("shard"), t.Has(wood), (int)f.Life.Counter(LiveCounters.RunesPracticed)));
    }

    [Fact]
    public void WhoeverWalksAwayFromTheirWorkLeavesIt()
    {
        var t = Station(Crafting.Forge); var at = t.Who[0].At; var r = C.Recipes["sword:iron"]; foreach (var (id, count) in r.Takes) t.Bag().Goods[id] = count; Assert.Equal(WorkUse.Ready, t.Works(r.Id)); t.Pass(60);
        var away = at + Flat.Unit(at - Given.Map.Stations.First(s => s.Id == Crafting.Forge).At) * 3; t.Walks(away); Assert.Equal((float)WorkUse.NotHere, t.Told(0, EventKind.Stopped).Single().A); Assert.Null(t.Who[0].Fight.Work); var done = t.Who[0].Life.Begun[r.Id]; Assert.InRange(done, 55, 65);
        t.Pass(300); Assert.Equal(done, t.Who[0].Life.Begun[r.Id]); Assert.Equal(WorkUse.NotHere, t.Works(r.Id)); t.Walks(at); Assert.Equal(WorkUse.Ready, t.Works(r.Id)); t.Pass(r.Minutes * 60 - 50); Assert.Single(t.Told(0, EventKind.Found));
    }

    [Fact]
    public void AFightEndsAllOfIt()
    {
        var region = Given.Around(Given.Boar, 1); var f = region.Players[0]; List<Event> heard = []; region.Region.Told += (_, e) => heard.Add(e); f.Life.Belongings!.Goods["iron"] = 2; region.Beast.Mind.Provoke(f); f.Fight.Engage(region.Beast.Foe); Assert.True(f.Fight.InFight); var n = 0;
        foreach (var c in new Chore[] { new(ChoreKind.Drop, "iron"), new(ChoreKind.Buy, Sold.Id), Chore.With(ChoreKind.TakeOff, f.Life, f.Life.Belongings.Main!) }) { f.Stands(region.Region.Now, new Input(++n, Press.Chore, region.Region.Now, (ushort)c.What, c.Id, new(c.Count, c.Place))); region.Region.Step(); }
        for (var i = 0; i < 6; i++) region.Region.Step(); Assert.Equal(3, heard.Count(e => e.Kind == EventKind.Answer && e.A != (float)ItemUse.Done)); Assert.Equal(2, f.Life.Belongings.Goods["iron"]); Assert.NotNull(f.Life.Belongings.Main);
    }

    [Fact]
    public void WhatIsTooHeavyAfterAKillLiesAtTheFeet()
    {
        int piles = 0, bags = 0;
        for (var seed = 1ul; seed <= 20; seed++) foreach (var full in new[] { true, false })
            {
                var (region, b, who) = Given.Around(Given.Boar, 1, seed); var f = who[0]; List<Event> heard = []; region.Told += (_, e) => heard.Add(e); var own = f.Life.Belongings!; own.Goods.Clear(); if (full) own.Goods["iron"] = 5000; Assert.Equal(full, Outfit.Overloaded(f.Life));
                region.Hurts(f, b, b.Foe.Hp + 1); for (var i = 0; i < 200 && f.Fight.InFight; i++) { region.Step(); f.Stands(region.Now); }
                Assert.False(f.Fight.InFight); var lies = f.Holds.Piles.Sum(p => p.What.Goods.Values.Sum() + p.What.Gear.Count); var has = own.Goods.Where(g => g.Key != "iron").Sum(g => g.Value); if (full) { Assert.Equal(0, has); piles += lies; Assert.Equal(lies > 0, heard.Exists(e => e.Kind == EventKind.Found && (Finding)e.Who == Finding.Left)); } else { Assert.Equal(0, lies); bags += has; Assert.Equal(has > 0, heard.Exists(e => e.Kind == EventKind.Found && (Finding)e.Who == Finding.Loot)); }
            }
        Assert.Equal(bags, piles); Assert.True(piles > 5, $"{piles} things");
    }
}
