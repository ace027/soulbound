using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Birthrights that do something for other players: two or more people on the shared server.</summary>
public class OthersTests
{
    private static LifeState Gifted(PlayedRegion region, string? gift, bool awake = false, string race = "human")
    {
        var life = region.NewLife(race); life.Birthright = gift is null ? null : new BirthrightState { Id = gift, Points = awake ? 400 : 0, Level = awake ? 10 : 1 }; life.GiftRecord.Awakened = awake; return life;
    }
    private static (PlayedRegion Region, Beast Boar, Fighter Who, Fighter Friend) Two(string gift, bool awake = false, float apart = 2, string race = "human", bool alone = true)
    {
        var region = new PlayedRegion(Given.Stubborn, Given.Boar.On(Given.Map), 1); var b = region.Beasts[0]; if (alone) b.Mind.MoveTo(Given.Map.Land.On(b.At + new Vector2(0, 45)));
        var at = new PlayedRegion(Given.Stubborn, Given.Boar.On(Given.Map), 1).Beasts[0].At; return (region, b, region.Join("Gifted", Gifted(region, gift, awake), at + new Vector2(0, -2)), region.Join("Friend", Gifted(region, null, race: race), at + new Vector2(0, -2 - apart)));
    }
    private static void Pass(PlayedRegion region, double seconds, params (Fighter Who, Input Press)[] presses)
    {
        for (var i = 0; i * PlayedRegion.Seconds < seconds; i++) { region.Step(); foreach (var f in region.Fighters) f.Stands(region.Now, i == 0 ? [.. presses.Where(p => p.Who == f).Select(p => p.Press)] : []); } region.Step();
    }
    private static Input Press(Fighter f, Press what, double at, int other = Input.Nobody, string skill = "", Vector2 to = default) => new(f.LastInput + 1, what, at, (byte)other, skill, to);
    /// <summary>Somebody walks there, as fast as anybody may.</summary>
    private static void Walks(PlayedRegion region, Fighter who, Vector2 to, float speed)
    {
        for (var i = 0; i < 400 && Vector2.Distance(who.At, to) > 0.05f; i++)
        {
            region.Step(); var way = to - who.At; var far = Math.Min(way.Length(), speed * (float)PlayedRegion.Seconds); var at = who.At + Flat.Unit(way) * far;
            foreach (var f in region.Fighters) if (f == who) f.Hear(region.Now, new Spot(region.Now, at, Flat.YawTo(way), Given.Map.Land.Height(at.X, at.Y)), f.Moved, []); else f.Stands(region.Now);
        }
    }

    [Fact]
    public void AKindredSpiritLiftsWhoeverStandsNear()
    {
        double Gets(string gift, float apart) { var (region, _, who, friend) = Two(gift, apart: apart); friend.Life.Motes = who.Life.Motes = 0; Pass(region, 6); return friend.Life.Motes; }
        var usual = Gets("second_wind", 3); Assert.True(usual > 0); Assert.InRange(Gets("kindred_spirit", 3) / usual, 1.08, 1.101); Assert.Equal(usual, Gets("kindred_spirit", 18), 6);
        // It does nothing for itself, and two of them don't add up.
        var (region, _, one, other) = Two("kindred_spirit"); other.Life.Birthright = new BirthrightState { Id = "kindred_spirit" }; var third = region.Join("Third", Gifted(region, null), one.At + new Vector2(2, 0)); Pass(region, 1); Assert.Equal(1.1, third.Fight.Kindred, 9); Assert.Equal(1.1, one.Fight.Kindred, 9);
        other.Life.Birthright = null; Pass(region, 1); Assert.Equal(1, one.Fight.Kindred);
    }

    [Fact]
    public void AFightWonBesideSomebodyCountsForAKindredSpirit()
    {
        foreach (var together in new[] { true, false })
        {
            var (region, boar, who, friend) = Two("kindred_spirit", alone: false); boar.Mind.Provoke(who); Pass(region, 0.2); who.Fight.Engage(boar.Foe); friend.Fight.Engage(boar.Foe);
            if (together) region.Hurts(friend, boar, boar.Foe.MaxHp * 0.4); region.Hurts(who, boar, boar.Foe.Hp + 1); Pass(region, 8); Assert.Equal(together ? 1 : 0, who.Fight.Awakening.Done);
        }
    }

    [Fact]
    public void WhoeverStrikesTheOneThatWasCalledHitsHarderOnce()
    {
        double Hits(string? order, out double done, out bool refused)
        {
            var (region, boar, who, friend) = Two("commanders_voice", apart: 0.1f, alone: false); boar.Mind.Provoke(who); Pass(region, 0.1); friend.Fight.Engage(boar.Foe); boar.Foe.Hp = 1e6; var heard = 0; region.Told += (f, e) => { if (e.Kind == EventKind.Order) { Assert.Equal(friend, f); Assert.Equal("attack", e.Text); Assert.Equal(boar.Number, (int)e.A); heard++; } };
            if (order is not null) { Pass(region, 0.2, (who, Press(who, Played.Press.Order, region.Now + 0.01, boar.Number, order))); Assert.Equal(1, heard); }
            var had = boar.Foe.Hp; var hits = new List<double>();
            for (var i = 0; i < 2; i++) { var before = boar.Foe.Hp; friend.Do(() => { var swing = friend.Fight.StartSwing(0, false); Assert.NotNull(swing); friend.Fight.SwingLands(boar.Foe); }); hits.Add(before - boar.Foe.Hp); Pass(region, 1.2); }
            done = who.Fight.Awakening.Done; refused = region.RefusedPresses.Count > 0; return hits[0] / hits[1];
        }
        var plain = Hits(null, out var none, out _); var called = Hits("attack", out var one, out var no); Assert.Equal(0, none); Assert.Equal(1, one); Assert.False(no); Assert.InRange(called / plain, 1.1, 1.3);
    }

    [Fact]
    public void WhoeverIsCalledComesFasterAndTheVoiceRests()
    {
        var (region, _, who, friend) = Two("commanders_voice", apart: 7); var usual = friend.Fight.MoveMultiplier; var told = new List<string>(); region.Told += (f, e) => { if (e.Kind == EventKind.Order) told.Add(f.Name + e.Text); };
        Pass(region, 0.2, (who, Press(who, Played.Press.Order, region.Now + 0.01, skill: "stay"))); Assert.Equal(["Friendstay"], told); Assert.Equal(1.2, friend.Fight.MoveMultiplier / usual, 6); Assert.Equal(1, who.Fight.MoveMultiplier / usual, 6);
        Walks(region, friend, who.At + new Vector2(0, -2.5f), Given.Map.Player.Run * 1.19f); Assert.Equal(0, region.RefusedSteps); Assert.Equal(1, who.Fight.Awakening.Done);
        // Again at once is too soon, and "get back" says nothing to somebody whom nothing is after.
        Pass(region, 0.3, (who, Press(who, Played.Press.Order, region.Now + 0.01, skill: "stay"))); Assert.Equal(1, region.RefusedPresses[Played.Press.Order]); Pass(region, 15); Assert.Equal(usual, friend.Fight.MoveMultiplier, 6);
        Pass(region, 0.3, (who, Press(who, Played.Press.Order, region.Now + 0.01, skill: "return"))); Assert.Single(told); Pass(region, 16); Pass(region, 0.3, (who, Press(who, Played.Press.Order, region.Now + 0.01, skill: "dance"))); Assert.Equal(2, region.RefusedPresses[Played.Press.Order]);
    }

    [Fact]
    public void AMenderBringsPeopleBackAndCountsEachOnce()
    {
        foreach (var awake in new[] { false, true })
        {
            var (region, _, who, friend) = Two("mender", awake, 1); who.Life.Belongings!.Goods[PlayedRegion.Revival] = 3;
            for (var i = 0; i < 2; i++) { friend.Life.Hp = 0; Pass(region, 1.5, (who, Press(who, Played.Press.Help, region.Now + 0.01, friend.Number))); Assert.False(friend.Fight.Fallen); Assert.InRange(friend.Life.Hp / friend.Most(), awake ? 0.5 : 0.25, awake ? 0.52 : 0.27); }
            if (!awake) Assert.Equal(1, who.Fight.Awakening.Done);
        }
    }

    [Fact]
    public void AMenderMendsABodyOfStoneWithAKit()
    {
        var golem = Given.Content.Races.Values.First(r => r.Category == "construct").Id; var (region, _, who, friend) = Two("mender", apart: 1, race: golem); var goods = who.Life.Belongings!.Goods; friend.Life.Hp = friend.Most() * 0.4; void Mends() => Pass(region, 3.4, (who, Press(who, Played.Press.Help, region.Now + 0.01, friend.Number)));
        Mends(); var rested = friend.Life.Hp / friend.Most(); Assert.InRange(rested, 0.4, 0.46); goods["repair_kit"] = 2; Mends(); Assert.InRange(friend.Life.Hp / friend.Most(), rested + 0.25, rested + 0.31); Assert.Equal(1, goods["repair_kit"]); Assert.Equal(1, region.RefusedPresses[Played.Press.Help]);
        // Walking away before it is done spends nothing. Neither does somebody made of flesh.
        Pass(region, 1, (who, Press(who, Played.Press.Help, region.Now + 0.01, friend.Number))); Pass(region, 3, (who, Press(who, Played.Press.GuardUp, region.Now + 0.01))); Assert.Equal(1, goods["repair_kit"]);
        var (again, _, mender, flesh) = Two("mender", apart: 1); mender.Life.Belongings!.Goods["repair_kit"] = 1; flesh.Life.Hp = 5; Pass(again, 3.4, (mender, Press(mender, Played.Press.Help, again.Now + 0.01, flesh.Number))); Assert.Equal(1, again.RefusedPresses[Played.Press.Help]);
    }

    /// <summary>A player's game says that they went through a door, and where they stand now.</summary>
    private static void Enters(PlayedRegion region, Fighter who, int door, Vector2 to) { region.Step(); foreach (var f in region.Fighters) if (f == who) f.Hear(region.Now, new Spot(region.Now, to, f.Yaw, Given.Map.Land.Height(to.X, to.Y)), f.Moved, [Press(f, Played.Press.Door, region.Now, door, to: to)]); else f.Stands(region.Now); region.Step(); region.Step(); }

    [Fact]
    public void TwoDoorsLeadOneAnotherForWhoeverStepsIntoThem()
    {
        var (region, _, who, friend) = Two("threshold", apart: 3); DoorPair? told = null; region.Told += (f, e) => { if (f == friend && e.Kind == EventKind.Doors) told = DoorPair.Read(e, region.Now); }; var from = who.At; var far = from + new Vector2(0, 20);
        Pass(region, 0.3, (who, Press(who, Played.Press.Doors, region.Now + 0.01, to: from + new Vector2(0, 34)))); Assert.Empty(region.Others.Doors); Assert.Equal(1, region.RefusedPresses[Played.Press.Doors]);
        Pass(region, 0.3, (who, Press(who, Played.Press.Doors, region.Now + 0.01, to: far))); var door = Assert.Single(region.Others.Doors); Assert.NotNull(told); Assert.Equal((door.Number, door.Owner), (told.Number, told.Owner)); Assert.True(Vector3.Distance(door.B, told.B) < 0.02f && Math.Abs(told.Until - door.Until) < 0.01);
        var way = (door.A, door.B); var exit = DoorPair.Beside(way);
        // From three meters away nobody goes through, and nobody comes out anywhere else.
        Enters(region, friend, door.Number, exit); Assert.True(Vector2.Distance(friend.At, from) < 5); Assert.Equal(1, region.RefusedPresses[Played.Press.Door]);
        Walks(region, friend, door.A.Down(), 5); Enters(region, friend, door.Number, exit + new Vector2(6, 0)); Assert.Equal(2, region.RefusedPresses[Played.Press.Door]);
        Enters(region, friend, door.Number, exit); Assert.True(Vector2.Distance(friend.At, exit) < 0.1f); Assert.Equal(1, who.Fight.Awakening.Done); Assert.Equal(2, region.RefusedSteps);
        Walks(region, friend, door.B.Down(), 5); Enters(region, friend, door.Number, DoorPair.Beside((door.B, door.A))); Assert.True(Vector2.Distance(friend.At, from) < 5); Assert.Equal(1, who.Fight.Awakening.Done);   // the same person once
        Pass(region, 15); Assert.Empty(region.Others.Doors); Pass(region, 0.3, (who, Press(who, Played.Press.Doors, region.Now + 0.01, to: far))); Assert.Empty(region.Others.Doors);   // a minute has to pass
    }

    /// <summary>A way is only looked for when the doors could open, however often a game asks.</summary>
    [Fact]
    public void NobodyMakesTheRegionLookForWaysWithoutEnd()
    {
        var (region, _, who, friend) = Two("threshold", apart: 3); void Asks(Fighter f, float meters) => Assert.False(region.Others.Opens(f, f.At + new Vector2(0, 1), f.At + new Vector2(0, meters)));
        friend.Life.Birthright = null; Asks(friend, 20); Asks(who, 34); Assert.Equal(0, region.Others.Searches);   // one can't open any, and one wants them too far apart
        var far = who.At + new Vector2(0, 20); Assert.True(region.Others.Opens(who, who.At + new Vector2(0, 1), far)); Assert.Equal(1, region.Others.Searches); for (var i = 0; i < 5; i++) Asks(who, 20); Assert.Equal(1, region.Others.Searches);
    }

    /// <summary>Nobody opens a door into the deep stretch of the river, and trying costs no more than a second.</summary>
    [Fact]
    public void NoDoorOpensWhereNobodyCouldWalkTo()
    {
        var region = Two("threshold").Region; var land = region.Map.Land; Vector2 deep = Soulbound.World.Patch.Deep, shore = default; for (var i = 0; i < 16 && shore == default; i++) { var (z, x) = MathF.SinCos(i * MathF.PI / 8); var at = deep + new Vector2(x, z) * 20; if (land.On(at).Y > land.Water(at.X, at.Y) && land.Clear(land.On(at) + Vector3.UnitY * 1.4f, land.On(deep) + Vector3.UnitY)) shore = at; }
        Assert.NotEqual(default, shore); var who = region.Join("Diver", Gifted(region, "threshold", false), shore); Assert.False(region.Others.Opens(who, shore + Flat.Unit(deep - shore) * DoorPair.Beyond, deep)); Assert.Empty(region.Others.Doors); Assert.Equal(1, region.Others.Searches); Assert.Equal(GiftUse.NotReady, who.Fight.NextGift(null)); Pass(region, LiveCombat.DoorsAgainAfter + 0.1); Assert.Equal(GiftUse.Doors, who.Fight.NextGift(null));
        Assert.True(region.Others.Opens(who, shore + Flat.Unit(shore - deep) * DoorPair.Beyond, shore + Flat.Unit(shore - deep) * 12));
    }

    [Fact]
    public void WhoeverWasAwayWhenTheDoorsOpenedHearsOfThemLater()
    {
        var (region, _, who, friend) = Two("threshold", apart: 3); var heard = new List<string>(); region.Told += (f, e) => { if (e.Kind == EventKind.Doors) heard.Add(f.Name); }; friend.LetGo();
        Assert.True(region.Others.Opens(who, who.At, who.At + new Vector2(0, 20))); region.Step(); Assert.Equal([who.Name], heard); friend.Hold(anew: false); region.Step(); region.Step(); Assert.Equal([who.Name, friend.Name], heard);
        region.Join("Late", region.NewLife("human"), who.At + new Vector2(2, 0)); region.Step(); Assert.Equal([who.Name, friend.Name, "Late"], heard); friend.Hold(anew: true); region.Step(); region.Step(); Assert.Equal([who.Name, friend.Name, "Late", friend.Name], heard);
    }

    [Fact]
    public void ACreatureTakesADoorThatBringsItNearer()
    {
        var (region, boar, who, friend) = Two("threshold", apart: 3); var from = who.At; Pass(region, 0.3, (who, Press(who, Played.Press.Doors, region.Now + 0.01, to: from + new Vector2(0, 20)))); var door = Assert.Single(region.Others.Doors);
        boar.Mind.MoveTo(door.B); boar.Mind.Provoke(friend); region.Step(); region.Step(); Assert.True(Vector2.Distance(boar.At, friend.At) < 8, $"{boar.At} {friend.At}");
        var there = boar.At; boar.Mind.MoveTo(door.A); region.Step(); Assert.True(Vector2.Distance(boar.At, door.A.Down()) < 3);   // back it would be farther away
    }

    [Fact]
    public void WhatNeedsOthersIsOnlyDealtWhereOthersPlay()
    {
        var c = Given.Content; var needs = c.Birthrights.Values.Where(b => b.NeedsOthers).Select(b => b.Id).Order().ToList(); Assert.Equal(["commanders_voice", "kindred_spirit", "mender", "threshold"], needs); var past = LifeEngine.Create(c, c.Races["human"], 0); past.PlayMinutes = 600;
        HashSet<string> Dealt(bool others) => [.. Enumerable.Range(0, 4000).SelectMany(s => Birthrights.Deal(c, new SoulRecord { Lives = 1 }, c.Races["human"], new PastLife(past, null, [], Others: others), new Random(s)).Options).Select(o => o.Birthright.Id)];
        var own = Dealt(false); Assert.DoesNotContain(own, needs.Contains); var all = Dealt(true); Assert.All(needs, id => Assert.Contains(id, all));
        // And what the shared world doesn't know yet, only where nobody else plays.
        var alone = c.Birthrights.Values.Where(b => b.AloneOnly).Select(b => b.Id).Order().ToList(); Assert.Equal(["brewers_instinct", "green_thumb", "hearthkeeper"], alone); Assert.All(alone, id => Assert.Contains(id, own)); Assert.DoesNotContain(all, alone.Contains);
    }
}
