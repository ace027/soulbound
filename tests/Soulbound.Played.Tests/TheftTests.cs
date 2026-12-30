using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Theft among several players: whether a hand reaches, who sees it, and that nobody is too late.</summary>
public class TheftTests
{
    private static ContentSet C => Given.Content;
    private const string Crown = "the_crown", League = "merchant_league", Bakery = "bakery", Baker = "posy_millard", Captain = "wenna_straik", Phantom = "phantom_thief";
    private static PersonDef Who(string id) => C.People.ById[id];
    private static Vector3 Lies(string place) => Given.Map.Wares.Single(w => w.Id == place).At;

    private sealed class Street
    {
        public readonly PlayedRegion Region; public readonly List<Fighter> All = []; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly Dictionary<Fighter, int> _presses = [];
        private readonly Dictionary<string, Vector3> _stand = [];
        /// <summary>Nobody of the town is about, except whom a test puts there.</summary>
        public Street(Vector2 at, int players = 2, double hour = 11, Home[]? creatures = null, Action<LifeState>? with = null, string race = "human")
        {
            Region = new PlayedRegion(C, Given.Map with { Creatures = creatures ?? [], Camps = [], Posts = [] }, 1); var w = C.Config.Assumed.LiveWorld; Region.Age = (9 * WorldClock.Hours + hour - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60; Region.Told += (f, e) => Heard.Add((f, e));
            Region.Folk.Where = p => _stand.TryGetValue(p.Id, out var on) ? on : null;
            for (var i = 0; i < players; i++) { var life = Region.NewLife(race); life.BornClockMinutes = -1e5; life.Standings[Crown].Now = 20; with?.Invoke(life); All.Add(Region.Join($"P{i}", life, at + new Vector2(0.5f * i, 0))); }
        }
        public void Stands(string who, Vector2 at) => _stand[who] = Region.Map.Land.On(at);
        public void Pass(double seconds, Func<bool>? until = null) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;) { Region.Step(); foreach (var f in All) f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, []); } }
        public void Press(int who, Press what, int other = 0, string skill = "") { var f = All[who]; var n = _presses[f] = _presses.GetValueOrDefault(f) + 1; f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, [new Input(n, what, Region.Now, (byte)other, skill)]); }
        /// <summary>The hand goes in. What the server says to it.</summary>
        public TheftUse Steal(int who, string place, int creature = 0) { var told = Heard.Count; Press(who, Played.Press.Steal, creature, place); Pass(0.1); return (TheftUse)(int)Heard.Skip(told).Single(h => h.To == All[who] && h.Heard.Kind == EventKind.Answer).Heard.A; }
        public List<(Loose What, Find Got)> Took(int who) => [.. Heard.Where(h => h.To == All[who] && h.Heard.Kind == EventKind.Stole).Select(h => (Loose.Read(h.Heard), Grounds.Read(C, h.Heard.Bytes.ToArray())))];
        public int Coin(int who) => All[who].Life.Belongings!.Coin;
    }

    /// <summary>A step away from something, on free ground.</summary>
    private static Vector2 Beside(string place) { var at = Lies(place).Down(); for (var a = 0f; ; a += 0.3f) if (at + Flat.Facing(a) * 1.2f is var p && Given.Map.Free(p, 0.35f)) return p; }

    [Fact]
    public void TheServerKnowsWhereEveryPlaceIsAndNothingRareLiesThere()
    {
        var rules = C.Factions.Rules.Theft; Assert.Equal(rules.Places.Select(p => p.Id).Order(), Given.Map.Wares.Select(w => w.Id).Order());
        // What is Rare or better has to be there once for everybody, as with plants. As long as nothing like that lies about, every place is each player's own.
        Assert.All(rules.Places.SelectMany(p => p.Holds), g => Assert.DoesNotContain(C.Materials[g.Id].Grade, new[] { "rare", "epic", "legendary" }));
    }

    [Fact]
    public void EveryPlayerCanEmptyAPlaceForThemselves()
    {
        var t = new Street(Beside(Bakery)); Assert.Equal(TheftUse.Done, t.Steal(0, Bakery)); Assert.Equal(TheftUse.Done, t.Steal(1, Bakery)); Assert.Empty(t.Took(0)); t.Pass(2.5);
        var (a, b) = (t.Took(0).Single(), t.Took(1).Single()); Assert.True(a.What.Unseen && b.What.Unseen); Assert.Equal(a.Got.Goods, b.Got.Goods); foreach (var (id, n) in a.Got.Goods) Assert.Equal(n, t.All[1].Life.Belongings!.Goods[id]);
        Assert.Equal(TheftUse.Bare, t.Steal(0, Bakery)); Assert.Equal(1, t.All[0].Life.Counter(Counters.TheftsUnseen)); Assert.Equal(20, t.All[0].Life.Standings[Crown].Now);
    }

    [Fact]
    public void WhoeverSeesItTellsAndOnlyTheThiefPays()
    {
        var at = Beside(Bakery); var t = new Street(at); t.Stands(Baker, at + new Vector2(0, 1.5f)); var owner = Who(Baker).Faction; double Now(int i) => t.All[i].Life.Standings[owner].Now; var had = (Now(0), Now(1));
        Assert.Equal(TheftUse.Done, t.Steal(0, Bakery)); t.Pass(2.5); var took = t.Took(0).Single(); Assert.False(took.What.Unseen); Assert.Equal([Baker], took.What.SeenBy); Assert.True(Now(0) < had.Item1); Assert.Equal(had.Item2, Now(1)); Assert.Single(t.All[0].Life.Wrongs); Assert.Empty(t.All[1].Life.Wrongs);
    }

    [Fact]
    public void AGuardWhoSeesItAsksForAFineAndTakesTheGoodsBack()
    {
        var at = Beside(Bakery); var t = new Street(at, with: l => l.Belongings!.Coin = 500); t.Stands(Captain, at + new Vector2(0, 1.5f)); t.Steal(0, Bakery); t.Pass(3); var got = t.Took(0).Single().Got; Assert.True(t.All[0].Fight.Fine > 0);
        Assert.Contains(t.Heard, h => h.To == t.All[0] && h.Heard.Kind == EventKind.Assault && h.Heard.Who == (int)AssaultNews.Asks); var fine = t.All[0].Fight.Fine;
        Assert.True(t.Region.Folk.Do(t.All[0], new Say(SayKind.PayFine, Captain)).Done); Assert.Equal(500 - fine, t.Coin(0)); Assert.All(got.Goods.Keys, id => Assert.Equal(0, t.All[0].Life.Belongings!.Goods.GetValueOrDefault(id))); Assert.Equal(0, t.All[1].Fight.Fine);
    }

    [Fact]
    public void WalkingOffOrLettingGoStopsIt()
    {
        var t = new Street(Beside(Bakery)); t.Steal(0, Bakery); t.Steal(1, Bakery); t.Press(0, Press.Rest, 3); t.All[1].Led(t.All[1].At + new Vector2(0, 1.2f), 0); t.Pass(3); Assert.Empty(t.Took(0)); Assert.Empty(t.Took(1));
        Assert.Contains(t.Heard, h => h.To == t.All[1] && h.Heard.Kind == EventKind.Stopped && h.Heard.Who == (int)Halt.Theft); Assert.Equal(TheftUse.Done, t.Steal(0, Bakery)); Assert.Equal(TheftUse.NotNow, t.Steal(1, "smithy"));
    }

    [Fact]
    public void AFriendInFrontTurnsTheirHeadAndTheThiefEmptiesThePocket()
    {
        var at = Beside("meadow"); var t = new Street(at, with: l => l.Skills[Phantom] = new SkillState { Id = Phantom, Level = 1 }); t.Stands(Baker, at); var (thief, friend) = (t.All[0], t.All[1]);
        friend.Led(at + new Vector2(0, 2), 0); thief.Led(at + new Vector2(0, -1.4f), 0); t.Press(0, Press.Sneak); t.Pass(2); var (_, yaw) = t.Region.Folk.Stance(Who(Baker))!.Value; Assert.InRange(MathF.Abs(Flat.Between(yaw, 0)), 0, 0.05f);
        var coin = t.Coin(0); Assert.Equal(TheftUse.Done, t.Steal(0, Baker)); t.Pass(1.5); Assert.Equal(coin + C.Factions.Rules.Theft.PocketCoin, t.Coin(0)); Assert.True(t.Took(0).Single().What.Unseen); Assert.Equal(TheftUse.Bare, t.Steal(0, Baker));
        // The friend stands before their eyes, and has a pocket to empty of their own another time.
        Assert.Equal(TheftUse.NotNow, t.Steal(1, Baker)); Assert.True(Theft.HasPurse(friend.Life, Who(Baker)));
        // Once the thief stands up, they look around.
        friend.Led(at + new Vector2(0, 30), 0); t.Press(0, Press.Stand); t.Pass(2); (_, yaw) = t.Region.Folk.Stance(Who(Baker))!.Value; Assert.InRange(MathF.Abs(Flat.Between(yaw, MathF.PI)), 0, 0.05f);
    }

    [Fact]
    public void WhatACreatureCarriesIsThereOnce()
    {
        var at = Beside("meadow"); var t = new Street(at, creatures: [new Home("goblin_raider", at + new Vector2(0, 12))], with: l => l.Belongings!.Goods["sleep_pollen"] = 1); var b = t.Region.Beasts.First();
        foreach (var f in t.All) { f.Led(b.At - Flat.Facing(b.Yaw) * (b.Kind.Bulk + 1.2f) + new Vector2(0.2f * f.Number, 0), b.Yaw); f.Fight.Sneak(true); } t.All[0].Do(() => Assert.Equal(ItemUse.Done, t.All[0].Fight.Use("sleep_pollen", _ => [b.Foe]))); t.Pass(1.5);
        var (first, second) = (t.Steal(0, ""), t.Steal(1, "")); Assert.Equal((TheftUse.Done, TheftUse.Done), (first, second)); t.Pass(1.5); Assert.Single(t.Took(0).Concat(t.Took(1))); Assert.True(b.Foe.Robbed); Assert.Equal(TheftUse.Bare, t.Steal(1, ""));
    }
}
