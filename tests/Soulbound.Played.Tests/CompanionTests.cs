using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>Wild beasts that are fed, and tame ones that follow, through a server.</summary>
public class CompanionTests
{
    /// <summary>Boars that leave people alone until they are struck, so that nobody has to sneak up to them.</summary>
    private static readonly ContentSet C = Mild();
    private static ContentSet Mild() { var c = ContentSet.Load(Given.Data); c.Creatures["dire_boar"].Provoked = true; return c; }
    private const string Meat = "boar_meat";
    private static readonly Entered Ada = new(1, new Guid(1, 0, 0, new byte[8]), "Ada", new byte[32], 1);
    private static readonly double Waits = C.Config.Spec.Taming.Tiers[C.Creatures[Given.Boar.On(Given.Map).Creatures[0].Kind].Tier].Seconds;

    /// <summary>A few tamers around one boar that rests.</summary>
    private sealed class Field
    {
        public readonly PlayedRegion Region; public readonly Beast Boar; public readonly Fighter[] Who; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly int[] _presses = new int[2];
        public Field(int players = 2, ulong seed = 1, float away = 2, ContentSet? content = null)
        {
            Region = new PlayedRegion(content ?? C, Given.Boar.On(Given.Map), seed) { RealReturns = true }; Region.Told += (f, e) => Heard.Add((f, e)); Boar = Region.Beasts[0];
            Who = [.. Enumerable.Range(0, players).Select(i => { var f = Region.Join($"P{i}", Region.NewLife("human"), Boar.At + new Vector2(0, -away - i * 0.3f)); Able(f.Life); return f; })];
        }
        public void Pass(double seconds, Action? each = null) { for (var end = Region.Now + seconds - 1e-6; Region.Now < end;) { foreach (var f in Who) f.Stands(Region.Now); each?.Invoke(); Region.Step(); } }
        /// <summary>Press, and hear the answer as it would arrive in the player's game.</summary>
        public int Asks(int who, Press what, int which, string words = "")
        {
            var number = ++_presses[who]; Heard.Clear(); Who[who].Stands(Region.Now, new Input(number, what, Region.Now, (ushort)which, words, default)); Pass(0.1);
            var answer = Heard.Where(h => h.To == Who[who] && h.Heard.Kind == EventKind.Answer && h.Heard.Who == number).ToList(); Assert.True(answer.Count == 1, "every press is answered once"); return (int)answer[0].Heard.A;
        }
        public Sight Sees(Fighter f) => new Eyes(Region, f).Look(_ => { });
        public FoodUse Feeds(int who = 0) => (FoodUse)Asks(who, Press.Offer, Boar.Number);
        public int Tends(int who, TendKind what, string beast = "") => Asks(who, Press.Tend, (int)what, beast);
        public TamedBeast Tames(int who = 0)
        {
            Assert.Equal(FoodUse.Started, Feeds(who)); Heard.Clear(); Pass(Waits + 1); var mine = Assert.Single(Who[who].Fight.Pack.All); Assert.Contains(Heard, h => h.To == Who[who] && h.Heard is { Kind: EventKind.Pack, Who: (int)PackNews.Courted, A: (int)Courted.Tamed }); return mine;
        }
    }
    /// <summary>Somebody whom a boar hardly ever refuses.</summary>
    private static void Able(LifeState l) { foreach (var id in new[] { "animal_taming", "beast_master" }) l.Skills[id] = new SkillState { Id = id }; l.LifeLevel = 60; l.Belongings!.Goods.Clear(); l.Belongings.Goods[Meat] = 9; l.Belongings.Goods["bandage"] = 3; l.Hp = LifeEngine.Derive(l).MaxHp; }
    private static double Has(Fighter f, string id = Meat) => f.Life.Belongings!.Goods.GetValueOrDefault(id);

    [Fact]
    public void ATamedBeastFollowsOneAndIsGoneForEverybodyUntilAnotherComes()
    {
        var t = new Field(); var name = t.Boar.Foe.Who!; var turn = t.Boar.Turn; var mine = t.Tames(); Assert.Equal(name, mine.Who); Assert.False(t.Boar.Foe.Alive); Assert.Equal(8, Has(t.Who[0])); Assert.Empty(t.Who[1].Fight.Pack.All); Assert.Empty(t.Region.Beasts.Where(b => b.Solid));
        var pet = Assert.Single(t.Region.Companions.All); Assert.Same(t.Who[0], pet.Tamer); Assert.True(t.Region.Now < 200);
        foreach (var f in t.Who) { var sight = t.Sees(f); Assert.Equal(name[..name.IndexOf(' ')], Assert.Single(sight.Pets).Named(C)); }
        t.Pass(700); Assert.True(t.Boar.Foe.Alive); Assert.NotEqual(turn, t.Boar.Turn); Assert.NotEqual(name, t.Boar.Foe.Who);
    }

    /// <summary>The beast of awakened Beast Friend comes to its tamer's side here too, and both games are told.</summary>
    [Fact]
    public void ABoundBeastJoinsWhoeverIsItsFriend()
    {
        var t = new Field(away: 30); var f = t.Who[0]; f.Life.Birthright = new BirthrightState { Id = "beast_friend" }; f.Life.GiftRecord.Awakened = true; t.Pass(3);
        var mine = Assert.Single(f.Fight.Pack.Companions); Assert.True(Pack.Bound(mine)); Assert.Same(f, Assert.Single(t.Region.Companions.All).Tamer); Assert.Single(t.Heard, h => h.To == f && h.Heard is { Kind: EventKind.Pack, Who: (int)PackNews.Joined } e && e.Text == mine.Kind);
        foreach (var who in t.Who) Assert.Equal(mine.Kind, Assert.Single(t.Sees(who).Pets).Named(C)); t.Pass(5); Assert.Single(f.Fight.Pack.Companions);
    }

    [Fact]
    public void OnlyOneCanFeedABeastAtATime()
    {
        var t = new Field(); Assert.Equal(FoodUse.Started, t.Feeds(0)); Assert.Equal(FoodUse.NotCalm, t.Feeds(1)); Assert.Equal((8.0, 9.0), (Has(t.Who[0]), Has(t.Who[1]))); Assert.Equal(FoodUse.NotNow, t.Feeds(0)); Assert.Equal(8, Has(t.Who[0]));
        t.Who[0].Leave(); t.Pass(1); Assert.Equal(FoodUse.Started, t.Feeds(1));
    }

    [Fact]
    public void FoodIsOnlyOfferedToABeastThatIsThere()
    {
        var t = new Field(1); var f = t.Who[0]; Assert.Equal(FoodUse.TooFar, (FoodUse)t.Asks(0, Press.Offer, 200)); f.Life.Belongings!.Goods.Remove(Meat); Assert.Equal(FoodUse.NoFood, t.Feeds()); f.Life.Belongings.Goods[Meat] = 2;
        t.Region.Hurts(f, t.Boar, 1000); var has = Has(f); Assert.Equal(FoodUse.TooFar, t.Feeds()); Assert.Equal(has, Has(f));
        var far = new Field(1, away: 9); Assert.Equal(FoodUse.TooFar, far.Feeds()); Assert.Equal(9, Has(far.Who[0]));
    }

    [Fact]
    public void NobodyLooksAfterABeastOfSomebodyElse()
    {
        var t = new Field(); var mine = t.Tames(); var food = Has(t.Who[1]); foreach (var what in Enum.GetValues<TendKind>()) if (what is not (TendKind.Call or TendKind.GetOff)) Assert.Equal(0, t.Tends(1, what, mine.Who));
        Assert.Equal(food, Has(t.Who[1])); Assert.Same(mine, Assert.Single(t.Who[0].Fight.Pack.All)); Assert.Equal(0, t.Tends(0, (TendKind)99, mine.Who)); Assert.Equal(0, t.Tends(0, TendKind.Feed, "")); Assert.Equal((int)MountUse.NoMount, t.Tends(1, TendKind.Call));
        mine.Health = 0.5; Assert.Equal(1, t.Tends(0, TendKind.Bandage, mine.Who)); Assert.Equal(0, t.Tends(0, TendKind.Bandage, mine.Who)); Assert.Equal(2, Has(t.Who[0], "bandage")); t.Pass(20); Assert.True(mine.Health > 0.5);
        Assert.Equal(1, t.Tends(0, TendKind.Release, mine.Who)); t.Pass(0.2); Assert.Empty(t.Region.Companions.All); Assert.True(t.Who[0].Fight.Pack.IsFriend(mine.Who));
    }

    [Fact]
    public void AMountCarriesItsTamerUntilTheyStrike()
    {
        var t = new Field(); var f = t.Who[0]; var mine = t.Tames(); if (t.Who[0].Fight.Pack.Mount is null) Assert.Equal(1, t.Tends(0, TendKind.Saddle, mine.Who)); t.Pass(20); Assert.Empty(t.Region.Companions.All);
        Assert.Equal((int)MountUse.Started, t.Tends(0, TendKind.Call)); Assert.Equal((int)MountUse.NotNow, t.Tends(0, TendKind.Call)); t.Pass(C.Config.Spec.Taming.MountCallSeconds + 0.5); Assert.True(f.Fight.Riding);
        Assert.Empty(t.Sees(f).Pets); var p = Assert.Single(t.Sees(t.Who[1]).Pets); Assert.Equal((PetView.Mount, (byte)f.Number), (p.Place, p.Owner));   // their own game shows it by itself
        // It is as fast as the rules say, and no faster.
        float Runs(double speed) { var from = f.At; var at = f.At; for (var i = 0; i < 40; i++) { at += new Vector2((float)(speed * PlayedRegion.Seconds), 0); f.Hear(t.Region.Now, new Spot(t.Region.Now, at, f.Yaw), f.Moved, []); t.Who[1].Stands(t.Region.Now); t.Region.Step(); } return Vector2.Distance(from, f.At); }
        var ride = C.Config.Spec.Taming.MountMetersPerSecond; Assert.InRange(Runs(ride), ride * 1.8, ride * 2.05);
        f.Stands(t.Region.Now, new Input(f.LastInput + 1, Press.Swing, t.Region.Now, 0, "", default)); t.Pass(0.1); Assert.False(f.Fight.Riding);
    }

    [Fact]
    public void ACompanionFightsWhatItsTamerFights()
    {
        var c = Mild(); var t = new Field(1, content: c); var mine = t.Tames(); c.Creatures["dire_boar"].Provoked = false; var pet = t.Region.Companions.All[0]; var foe = t.Boar; for (var i = 0; i < 7000 && !foe.Foe.Alive; i++) t.Pass(0.1); Assert.True(foe.Foe.Alive); var f = t.Who[0];
        foe.Foe.Hp = 1e6; t.Heard.Clear(); t.Pass(25, () => f.Life.Hp = f.Most());
        Assert.True(pet.Bites > 3, $"{pet.Bites} bites, {foe.Mood} {foe.At} {pet.At} {f.At} {pet.Mind.Stands} fights {f.Fight.Pack.Fights(mine)} loyal {mine.Loyalty} {f.Fight.MayBite(mine, foe.Foe)} {f.Fight.Foes.Count}"); Assert.Equal(pet.Bites, t.Heard.Count(h => h.Heard is { Kind: EventKind.Pack, Who: (int)PackNews.Bit })); Assert.True(foe.Foe.Hp < 1e6 - 5);
    }

    /// <summary>Two games over a poor network: the tamer's and somebody else's.</summary>
    [Fact]
    public void BothGamesShowTheBeast()
    {
        var field = Given.Boar.On(Given.Map); var souls = new KeptSouls(); var t = new Table(C, field with { Start = field.Creatures[0].At + new Vector2(0, -2) }, Network.Usual, 3, souls); souls.Table = t; bool Run(double seconds, Func<bool>? until = null) => t.Run(seconds, () => { souls.Pass(); return until?.Invoke() == true; });
        Seat Sits(ulong seed, Entered who) { var seat = t.Sit("x", "human", seed, true, who); seat.Bot.Idle = true; Assert.True(Run(5, () => seat.Link.Ready)); return seat; }
        var ada = Sits(1, Ada); var eve = Sits(2, new(2, new Guid(2, 0, 0, new byte[8]), "Eve", new byte[32], 2)); var f = t.Region.Fighters[0]; foreach (var x in t.Region.Fighters) Able(x.Life); var heard = new List<Event>(); ada.Heard += heard.Add; Run(0.5);
        for (var tries = 0; !f.Fight.Pack.All.Any(); tries++)
        {
            Assert.True(tries < 4); Assert.True(Run(700, () => t.Region.Beasts[0] is { Solid: true } b && b.Mind.Calmly && Vector2.Distance(b.At, f.At) < 2.5f)); Assert.Equal(t.Region.Beasts[0].Foe.Who, ada.Link.Beasts[0].Foe.Who); ada.Link.Press(Press.Offer, 0); Run(5); var mine = ada.Link.Fight!;
            if (mine.Courting is null) continue; Assert.Same(ada.Link.Beasts[0].Foe, mine.Courting); Assert.InRange(mine.CourtShare, 0.02, 0.2); Assert.Null(eve.Link.Fight!.Courting); Run(Waits); Assert.Null(ada.Link.Fight!.Courting);
        }
        Run(3); var shown = Assert.Single(ada.Link.Fight!.Pack.All); Assert.Equal(f.Fight.Pack.All.Single().Who, shown.Who); Assert.Contains(heard, e => e is { Kind: EventKind.Pack, Who: (int)PackNews.Courted, A: (int)Courted.Tamed }); Assert.Empty(eve.Link.Fight!.Pack.All);
        foreach (var seat in new[] { ada, eve }) { var pet = Assert.Single(seat.Link.Sight!.Pets); Assert.Equal((byte)f.Number, pet.Owner); Assert.InRange(Vector2.Distance(pet.At, f.At), 0, 8); Assert.False(seat.Link.Beasts[0] is { Foe.Alive: true } b && b.Foe.Who == shown.Who); }
        // Hurt, then bandaged: the page says so while it works.
        f.Fight.Pack.Companions[0].Health = 0.4; Run(0.5); Assert.Equal(0.4, ada.Link.Fight!.Pack.Companions[0].Health, 0.02); ada.Link.Press(Press.Tend, (int)TendKind.Bandage, shown.Who); Run(1); Assert.True(ada.Link.Fight!.Pack.Companions[0].MendsFor > 0); Assert.Null(ada.Link.Fight.BandageFor(ada.Link.Fight.Pack.Companions[0]));
        // On its back, both see it.
        ada.Link.Press(Press.Tend, (int)TendKind.Saddle, shown.Who); Run(0.5); ada.Link.Press(Press.Tend, (int)TendKind.Call); Run(1); Assert.True(ada.Link.Fight!.MountIn > 0); Run(4); Assert.True(ada.Link.Fight!.Riding); Assert.Equal(PetView.Mount, Assert.Single(eve.Link.Sight!.Pets).Place); Assert.Empty(ada.Link.Sight!.Pets);
    }

    /// <summary>What is there once is there once, whatever moment the server is killed at.</summary>
    [Fact]
    public void ABeastIsNeverWildAndTameAtOnceNorLost()
    {
        var luck = new SavedLuck(5); var field = Given.Boar.On(Given.Map); var (tame, wild) = (0, 0);
        for (var i = 0ul; i < 24; i++)
        {
            var souls = new KeptSouls { Takes = 0.05 + luck.NextDouble() * 0.3 }; var t = new Table(C, field with { Start = field.Creatures[0].At + new Vector2(0, -2) }, Network.Usual, i, souls); souls.Table = t; bool Run(double seconds, Func<bool>? until = null) => t.Run(seconds, () => { souls.Pass(); return until?.Invoke() == true; });
            var ada = t.Sit("x", "human", i, true, Ada); ada.Bot.Idle = true; Assert.True(Run(5, () => ada.Link.Ready)); var f = t.Region.Fighters[0]; Able(f.Life); var boar = t.Region.Beasts[0]; var name = boar.Foe.Who!;
            ada.Link.Press(Press.Offer, boar.Number); Assert.True(Run(1, () => f.Fight.Courting is not null), $"{f.Fight.MayOffer(boar.Foe, 2, boar.Mind.Calmly)} {boar.Mood} {Vector2.Distance(boar.At, f.At)} {f.LastInput} {ada.Link.Beasts[0].Foe.Who}"); Run(Waits, () => f.Fight.CourtShare > 0.97); souls.Away = i % 4 == 0;
            if (!Run(4, () => f.Fight.Pack.All.Any())) continue;   // it would not
            Run(luck.NextDouble() * 0.6); t.Restart(); souls.Away = false; Assert.True(Run(5, () => t.Region.Fighters.Count == 1 && ada.Link.Ready)); Run(0.5);
            var mine = t.Region.Fighters[0].Fight.Pack.All.Any(b => b.Who == name); var there = t.Region.Beasts[0] is { Foe.Alive: true } b && b.Foe.Who == name; Assert.True(mine != there, $"seed {i}: tame {mine}, wild {there}"); if (mine) tame++; else wild++;
        }
        Assert.True(tame > 3 && wild > 3, $"{tame} tame and {wild} still wild");
    }

    /// <summary>A life that builds golems, with what they need.</summary>
    private static Golem Builds(Fighter f, string of = "iron", bool mount = false)
    {
        var l = f.Life; l.LifeLevel = 60; foreach (var id in new[] { "golem_craft", "golem_lord", "smithing" }) l.Skills[id] = new SkillState { Id = id, Level = 60 }; foreach (var id in new[] { of, "crystal", "shard", "repair_kit", "bandage" }) l.Belongings!.Goods[id] = 90;
        for (var luck = new SavedLuck(3); ;) if (f.Fight.Pack.Golems.Build(of, mount, luck) is { Use: GolemUse.Ready } done) { if (done.Made is { } made) return made; } else Assert.Fail("it can't be built");
    }

    [Fact]
    public void AGolemFollowsAndIsLookedAfterByItsMakerAlone()
    {
        var t = new Field(); var (f, other) = (t.Who[0], t.Who[1]); var g = Builds(f); t.Pass(0.2); var it = Assert.Single(t.Region.Companions.All); Assert.Same(g, it.Beast);
        foreach (var w in t.Who) { var seen = Assert.Single(t.Sees(w).Pets); Assert.Null(seen.Named(C)); Assert.Equal(Kind.Beside(C, g), seen.Looks(C)); Assert.True(seen.Stands); }
        foreach (var what in Enum.GetValues<TendKind>()) if (what is not (TendKind.Call or TendKind.GetOff)) Assert.Equal(0, t.Tends(1, what, g.Who)); foreach (var what in new[] { TendKind.Bandage, TendKind.Revive, TendKind.Saddle }) Assert.Equal(0, t.Tends(0, what, g.Who));   // it lacks nothing
        g.Health = 0.5; f.Life.PlayMinutes += 5; t.Pass(1.5); var kits = Has(f, "repair_kit"); Assert.Equal(1, t.Tends(0, TendKind.Bandage, g.Who)); Assert.True(g.Health > 0.7); Assert.Equal(kits - 1, Has(f, "repair_kit")); var fuel = g.Fuel; Assert.Equal(1, t.Tends(0, TendKind.Feed, g.Who)); Assert.True(g.Fuel > fuel + 30);
        f.Fight.Pack.Golems.Hurt(g, 1e6); t.Pass(0.2); Assert.False(Assert.Single(t.Sees(other).Pets).Stands); f.Life.PlayMinutes += 99; t.Pass(1.5); Assert.True(g.Dark); Assert.Empty(t.Region.Companions.All);
        Assert.Equal(1, t.Tends(0, TendKind.Revive, g.Who)); t.Pass(0.2); Assert.Single(t.Region.Companions.All); var iron = Has(f, "iron"); Assert.Equal(1, t.Tends(0, TendKind.Release, g.Who)); Assert.True(Has(f, "iron") > iron); t.Pass(0.2); Assert.Empty(t.Region.Companions.All); Assert.Equal(0, t.Tends(0, TendKind.Release, g.Who));
    }

    [Fact]
    public void AGolemFightsBesideABeastAndCarriesItsMaker()
    {
        var t = new Field(1); var f = t.Who[0]; var golem = Builds(f); var wood = Builds(f, "oak"); t.Pass(0.2); Assert.Equal(2, t.Region.Companions.All.Count); Assert.Equal([0, 1], t.Sees(f).Pets.Select(p => (int)p.Place)); Assert.Equal(2, t.Sees(f).Pets.Select(p => p.Kind).Distinct().Count());
        t.Heard.Clear(); t.Pass(12, () => { f.Do(() => f.Fight.Engage(t.Boar.Foe)); if (!t.Boar.Mind.Angry) t.Boar.Mind.Provoke(f); t.Boar.Foe.Hp = t.Boar.Foe.MaxHp; f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; }); Assert.Contains(t.Heard, h => h.Heard is { Kind: EventKind.Pack, Who: (int)PackNews.Bit, A: > 0 } && h.Heard.Text == golem.Who); Assert.Contains(t.Heard, h => h.Heard is { Kind: EventKind.Pack, Who: (int)PackNews.Bit } && h.Heard.Text == wood.Who);
        var calm = new Field(1); var rider = calm.Who[0]; var steed = Builds(rider, mount: true); calm.Pass(0.2); Assert.Empty(calm.Region.Companions.All); Assert.Equal((int)MountUse.Started, calm.Tends(0, TendKind.Call)); calm.Pass(C.Config.Spec.Taming.MountCallSeconds + 0.5); Assert.True(rider.Fight.Riding);
        var ridden = Assert.Single(calm.Sees(calm.Region.Join("P9", calm.Region.NewLife("human"), rider.At + new Vector2(0, -2))).Pets); Assert.Equal((PetView.Mount, Kind.Beside(C, steed)), (ridden.Place, ridden.Looks(C)));
    }

    /// <summary>In the player's own game a golem stands up and is taken apart while the fight goes on being shown.</summary>
    [Fact]
    public void TheGameOfItsMakerShowsAGolemComeAndGo()
    {
        var t = new Table(C, Given.Boar.On(Given.Map), Network.Usual, 3); var ada = t.Sit("x", "human", 3, true); ada.Bot.Idle = true; Assert.True(t.Run(5, () => ada.Link.Ready)); var f = t.Region.Fighters[0]; Golem Mine() => Assert.IsType<Golem>(Assert.Single(ada.Link.Fight!.Pack.Followers));
        Builds(f, "oak"); ada.Link.Press(Press.Weave, 1, "tech:strike:crush"); Assert.True(t.Run(4, () => ada.Link.Fight!.Pack.Followers.Any())); Assert.Equal("oak", Mine().Material);
        f.Life.GolemRecord.All[0].Health = 0.4; t.Run(0.5); Assert.Equal(0.4, Mine().Health, 0.02); ada.Link.Press(Press.Tend, (int)TendKind.Bandage, Mine().Who); t.Run(1); Assert.True(Mine().Health > 0.6);
        ada.Link.Press(Press.Tend, (int)TendKind.Release, Mine().Who); Assert.True(t.Run(2, () => !ada.Link.Fight!.Pack.Followers.Any())); t.Run(1); Assert.Empty(ada.Link.Sight!.Pets);
    }
}
