using System.Numerics;
using System.Text;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Souls that outlive the server, at a table where the database is made up and can be slow or away.</summary>
public class KeepingTests
{
    private static readonly Entered Ada = new(1, new Guid(1, 0, 0, new byte[8]), "Ada", new byte[32], 1), Eve = new(2, new Guid(2, 0, 0, new byte[8]), "Eve", new byte[32], 2), Bob = new(3, new Guid(3, 0, 0, new byte[8]), "Bob", new byte[32], 3);

    private static (Table Table, KeptSouls Souls) Set(Bout? bout = null, ulong seed = 1, Vector2? start = null) { var souls = new KeptSouls(); var t = new Table(Given.Content, bout is null ? Given.Map with { Creatures = [], Camps = [], Start = start ?? Given.Map.Start } : bout.On(Given.Map), Network.Usual, seed, souls); souls.Table = t; return (t, souls); }
    private static bool Run(Table t, KeptSouls s, double seconds, Func<bool>? until = null) { var met = t.Run(seconds, () => { s.Pass(); return until?.Invoke() == true; }); return met; }
    private static Seat Enter(Table t, KeptSouls s, Entered who, string race = "human", ulong seed = 5) { var seat = t.Sit("Liar", race, seed, true, who); Assert.True(Run(t, s, 5, () => seat.Link.Ready)); return seat; }

    [Fact]
    public void ASoulIsBornOnceAndComesBackAsItLeft()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada, "elf"); ada.Bot.Idle = true; var life = ada.Link.Fight!.Life; Assert.Equal(("Ada", "elf", 1, 1), (ada.Link.Me!.Value.Name, life.Race.Id, life.LifeLevel, life.Stage));
        Assert.Equal(ada.Link.Wish.Birthright, life.Birthright!.Id); Assert.Equal(Outfit.FirstWeapons(Given.Content)[ada.Link.Wish.Weapon].Kind, life.Belongings!.Main!.Kind); Assert.Equal("sunfields", life.CurrentRegion); Assert.Equal(ada.Link.Wish.Answers.OrderBy(a => a.Key), s.Soul(Ada).FirstWords.OrderBy(a => a.Key));
        var f = t.Region.Fighters[0]; f.Life.Hp = 7; f.Life.Belongings!.Coin = 41; ada.Body.Place(ada.Body.At + new Vector2(3, 1)); Run(t, s, 1); var at = f.At; t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); Assert.Empty(t.Host.Places());
        var again = Enter(t, s, Ada, seed: 6); var now = t.Region.Fighters[0]; Assert.NotSame(f, now); Assert.False(again.Link.Unborn); Assert.Equal(("elf", 41, life.Birthright.Id), (now.Life.Race.Id, now.Life.Belongings!.Coin, now.Life.Birthright!.Id)); Assert.InRange(now.Life.Hp - f.Life.Hp, 0, 5);
        Assert.True(Vector2.Distance(at, now.At) < 0.1f, $"{at} became {now.At}"); Assert.Equal(LifeEngine.Derive(now.Life).MaxHp, again.Link.Me!.Value.MostHealth, 1);
    }

    [Fact]
    public void WhatWasDealtForTheFirstBirthStaysWhateverHappens()
    {
        var (t, s) = Set(); var ada = t.Sit("x", "human", 5, true, Ada); Assert.True(Run(t, s, 5, () => ada.Link.Dealt is not null)); var dealt = ada.Link.Dealt!; Assert.NotNull(s.All[Ada.Account].Kept.Draw); Assert.Null(s.Life(Ada)); ada.Playing = false;
        t.Restart(); var two = t.Sit("x", "dwarf", 6, true, Ada); two.Playing = false; List<byte[]> heard = [];
        // Other answers, another race, and a birthright that nobody dealt.
        foreach (var id in Given.Content.Birthrights.Values.Where(b => b.Playable && !dealt.Options.Any(o => o.Id == b.Id)).Select(b => b.Id)) { t.Throw(two.Address, Packets.Hello(1, "x", "dwarf", new(Given.Content.SoulQuestions.ToDictionary(q => q.Id, q => q.Answers[0].Id), "dwarf", id, 0))); Run(t, s, 0.3); }
        Assert.Empty(t.Region.Fighters); two.Playing = true; Assert.True(Run(t, s, 5, () => two.Link.Ready)); Assert.Equal(dealt.Race, two.Link.Dealt!.Race); Assert.Equal(dealt.Options, two.Link.Dealt.Options); Assert.Equal(dealt.Odds, two.Link.Dealt.Odds); Assert.Equal(3, dealt.For(Given.Content).Options.Count); Assert.Equal("human", two.Link.Fight!.Life.Race.Id); Assert.Contains(two.Link.Fight.Life.Birthright!.Id, dealt.Options.Select(o => o.Id));
        Assert.Null(s.All[Ada.Account].Kept.Draw);
    }

    /// <summary>The server is killed again and again in the middle of fights, while the players go on. Whatever their screens have shown as earned is there, and at most ten seconds are undone.</summary>
    [Fact]
    public void NothingThatWasShownIsLostWhenTheServerIsKilled()
    {
        var luck = new SavedLuck(7); var kills = 0; var atOnce = 0; var undone = 0.0;
        for (var seed = 1ul; seed <= 4; seed++)
        {
            var (t, s) = Set(Given.Boar, seed); s.Takes = 0.1 * seed; Seat[] seats = [Enter(t, s, Ada, seed: seed * 10), Enter(t, s, Eve, "elf", seed * 10 + 1)]; Entered[] who = [Ada, Eve];
            for (var i = 0; i < 5; i++)
            {
                // Every other time it is killed at the very moment a screen shows something new, and else at any.
                int Shows() => seats.Sum(x => x.Link.Life is { } l && SavedGame.LifeFrom(Given.Content, l) is var life ? life.LifeLevel + life.Skills.Count + life.Skills.Values.Sum(k => k.Level) : 0); var first = Shows();
                Run(t, s, 3 + luck.NextDouble() * 25 + i % 2 * 60, () => { foreach (var x in t.Region.Fighters) x.Life.Hp = Math.Max(x.Life.Hp, 0.5 * x.Most()); return i % 2 == 1 && Shows() > first; }); if (i % 2 == 1 && Shows() > first) atOnce++;
                var shown = seats.Select(x => (Life: SavedGame.LifeFrom(Given.Content, x.Link.Life!), Coin: x.Link.Fight!.Life.Belongings!.Coin)).ToArray(); var before = t.Now; t.Restart(); kills++;
                for (var j = 0; j < 2; j++)
                {
                    var kept = s.Life(who[j])!; var had = shown[j].Life; Assert.True(kept.LifeLevel >= had.LifeLevel && kept.FormLevel >= had.FormLevel, $"level {had.LifeLevel} was shown and {kept.LifeLevel} is kept");
                    Assert.Empty(had.Skills.Where(k => !(kept.Skills.TryGetValue(k.Key, out var now) && now.Level >= k.Value.Level))); Assert.Empty(had.TitlesEarned.Except(kept.TitlesEarned)); undone = Math.Max(undone, before - s.All[who[j].Account].At);
                }
                Assert.True(Run(t, s, 5, () => t.Region.Fighters.Count == 2 && seats.All(x => x.Link.Welcomed && x.Link.Sight!.Update <= t.Region.Steps)), "the games find the new server by themselves");
                for (var j = 0; j < 2; j++) { var f = t.Region.Fighters.Single(f => f.Name == who[j].Name); Assert.Equal(s.Life(who[j])!.XpEarned, f.Life.XpEarned, 3); }
            }
        }
        Assert.Equal(20, kills); Assert.InRange(undone, 0, 10); Assert.True(atOnce >= 3, $"{atOnce} at the moment of a gain");
    }

    /// <summary>A title is earned on the server. The player's own game says so once, and shows it.</summary>
    [Fact]
    public void ATitleReachesThePlayer()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; Run(t, s, 1); var f = t.Region.Fighters[0]; var told = new List<string>(); t.Region.Told += (_, e) => { if (e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Titled) told.Add(e.Text); }; Assert.Null(Titles.Shown(ada.Link.Fight!.Life));
        foreach (var beast in Given.Content.Creatures.Values.Where(c => c.Tags.Contains("beast")).Take(6)) f.Life.AddDistinct("species", beast.Id); f.Fight.Engage(Combat.MakeFoe(Given.Content, Given.Content.Creatures["dire_boar"], 1));   // it is nowhere near, so the fight ends by itself
        Assert.True(Run(t, s, 30, () => Titles.Shown(ada.Link.Fight!.Life) == "monster_hunter")); Assert.Equal(["monster_hunter"], told); Assert.Contains("monster_hunter", s.Life(Ada)!.Titles);
    }

    [Fact]
    public void WhileTheDatabaseIsAwayNothingIsShownAsEarned()
    {
        var (t, s) = Set(Given.Boar); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; Run(t, s, 1); var f = t.Region.Fighters[0]; s.Away = true; Assert.True(t.Host.Behind < 0.1);
        LifeEngine.GainXp(f.Life, 500); t.Region.Over(f, new EncounterSummary { Xp = 500, LevelsGained = 1 }); var level = ada.Link.Fight!.Life.LifeLevel; Assert.True(f.Life.LifeLevel > level);
        Run(t, s, 4); Assert.Equal(level, ada.Link.Fight.Life.LifeLevel); Assert.Equal(0, ada.Paid); Assert.InRange(t.Host.Behind, 3.5, 4.2); Run(t, s, 2); Assert.True(t.Host.Behind > Host<int>.MostBehind);
        s.Away = false; Assert.True(Run(t, s, 2, () => ada.Link.Fight.Life.LifeLevel == f.Life.LifeLevel)); Assert.Equal(500, ada.Paid); Assert.True(t.Host.Behind < 0.1);
    }

    [Fact]
    public void WhoeverTakesTheSoulLastHasIt()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var here = t.Region.Fighters[0]; here.Life.Belongings!.Coin = 10; Run(t, s, 6); Assert.Equal(10, s.Life(Ada)!.Belongings!.Coin);
        var there = new Table(Given.Content, Given.Map with { Creatures = [], Camps = [] }, Network.Usual, 2, s); Seat? other = null; other = there.Sit("x", "human", 8, true, Ada); double from = t.Now;
        Assert.True(there.Run(10, () => { t.Run(0.05); s.Pass(); return other.Link.Ready; })); here.Life.Belongings.Coin = 99; ada.Playing = false; Run(t, s, 12); Assert.True(here.Gone); Assert.Empty(t.Host.Places()); Assert.Equal(10, s.Life(Ada)!.Belongings!.Coin);
    }

    [Fact]
    public void ASoulThatCantBeReadIsLeftAsItIs()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); t.Leave(ada); Run(t, s, 13); var (hold, kept, at) = s.All[Ada.Account]; byte[] newer = [.. kept.Life!]; newer[0] = 200; s.All[Ada.Account] = (hold, kept with { Life = newer }, at); var writes = s.Writes; string? told = null; t.Host.Unread += (name, _) => told = name;
        var again = t.Sit("x", "human", 9, true, Ada); Run(t, s, 5); Assert.True(again.Link.Unreadable); Assert.False(again.Link.Ready); Assert.Equal("Ada", told); Assert.Equal(writes, s.Writes); Assert.Same(newer, s.All[Ada.Account].Kept.Life);
    }

    [Fact]
    public void SomebodyWhoLeftMakesRoomForAnother()
    {
        var (t, s) = Set(); t.Region.Room = 2; var ada = Enter(t, s, Ada); var eve = Enter(t, s, Eve, seed: 6); var bob = t.Sit("x", "human", 7, true, Bob); Run(t, s, 2); Assert.False(bob.Link.Unborn);
        t.Leave(ada); Assert.True(Run(t, s, 18, () => bob.Link.Ready)); Assert.Equal(2, t.Region.Fighters.Count); Assert.Equal(ada.Link.You, bob.Link.You); Run(t, s, 1); Assert.Equal(["Bob", "Eve"], eve.Link.Sight!.Fighters.Select(f => f.Name).Order());
    }

    [Fact]
    public void AFallenBodyKeepsItsRealHour()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); var f = t.Region.Fighters[0]; f.Life.Hp = 0; Run(t, s, 1); t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); var left = s.All[Ada.Account].At; t.Time.Skipped += 1800;
        Enter(t, s, Ada, seed: 6); var now = t.Region.Fighters[0]; Assert.True(now.Fight.Fallen); Assert.False(now.Fight.LifeOver); Assert.InRange(now.Fight.RevivalSecondsLeft, 1700, 1800.5);
    }

    /// <summary>Ember Touch grew into Flame Burst, which begins at mastery 0. Whoever only counted skills and mastery could miss that.</summary>
    [Fact]
    public void ASkillThatGrewIsSafeBeforeItsPlayerHearsOfIt()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; Run(t, s, 1); var f = t.Region.Fighters[0]; foreach (var id in (string[])["ember_touch", "ember_bolt"]) f.Life.Skills[id] = new SkillState { Id = id, Level = 10, UsesGroup = 9 }; t.Region.Over(f, new EncounterSummary()); Assert.True(Run(t, s, 2, () => Shown().Skills.ContainsKey("ember_touch")));
        s.Away = true; Assert.Equal(["flame_burst"], LifeEngine.EvolveSkills(f.Life)); t.Region.Over(f, new EncounterSummary { EvolvedSkills = { "flame_burst" } });
        Run(t, s, 3); Assert.True(Shown().Skills.ContainsKey("ember_touch")); Assert.False(Shown().Skills.ContainsKey("flame_burst"));
        s.Away = false; s.Takes = 0.5; Assert.True(Run(t, s, 5, () => Shown().Skills.ContainsKey("flame_burst"))); Assert.True(s.Life(Ada)!.Skills.ContainsKey("flame_burst")); Assert.Equal((10, "flame_burst"), (s.Life(Ada)!.Growth.UsedUp["ember_touch"].Mastery, s.Life(Ada)!.Growth.UsedUp["ember_touch"].Into));
        LifeState Shown() => SavedGame.LifeFrom(Given.Content, ada.Link.Life!);
    }

    [Fact]
    public void ASleepingSkillComesBackAsleep()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; foreach (var id in (string[])["ember_bolt", "frost_bolt"]) f.Life.Skills[id] = new SkillState { Id = id, Level = 3 }; Assert.True(f.Fight.Sleep("ember_bolt", true)); Run(t, s, 1);
        t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); var again = Enter(t, s, Ada, seed: 6); var now = t.Region.Fighters[0].Fight; Assert.NotSame(f.Fight, now);
        Assert.Equal((true, false), (now.Asleep("ember_bolt"), now.Asleep("frost_bolt"))); Assert.Equal(3, now.Life.Skills["ember_bolt"].Level); Assert.DoesNotContain("ember_bolt", now.SkillBar); Assert.Contains("frost_bolt", now.SkillBar);
        Assert.True(again.Link.Fight!.Asleep("ember_bolt")); Assert.DoesNotContain("ember_bolt", again.Link.Fight.SkillBar);
    }

    [Fact]
    public void TrapsInTheGroundAreBackInTheBagAfterAKill()
    {
        var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; f.Life.Belongings!.Goods[Snares.Snare] = 2; Run(t, s, 1); ada.Link.Press(Press.Lay, skill: Snares.Snare, to: f.At + Flat.Facing(f.Yaw) * Snares.Ahead); Run(t, s, 9);
        Assert.Equal(1, f.Life.Belongings.Goods[Snares.Snare]); t.Restart(); Assert.True(Run(t, s, 5, () => t.Region.Fighters.Count == 1)); Assert.Equal(2, t.Region.Fighters[0].Life.Belongings!.Goods[Snares.Snare]); Assert.Empty(t.Region.Snares.All);
    }

    private static int Of(LifeState l, string what) => l.Belongings!.Goods.GetValueOrDefault(what);
    private static int Lying(Fighter f, string what) => f.Holds.Piles.Sum(p => p.What.Goods.GetValueOrDefault(what));

    /// <summary>The bag and what lies around are written in one step, so a kill between laying something down and taking it up neither loses nor doubles it.</summary>
    [Fact]
    public void AKillBetweenLayingDownAndTakingUpLosesAndDoublesNothing()
    {
        var luck = new SavedLuck(3); var (t, s) = Set(); s.Takes = 0.15; var ada = Enter(t, s, Ada); ada.Bot.Idle = true; t.Region.Fighters[0].Life.Belongings!.Goods["iron"] = 20; Run(t, s, 6); int between = 0, moved = 0;
        for (var i = 0; i < 30; i++)
        {
            Run(t, s, luck.NextDouble() * 7, () => { if (luck.NextDouble() < 0.03) { moved++; if (luck.NextDouble() < 0.5) ada.Link.Press(new Chore(ChoreKind.Drop, "iron", 1 + (int)(luck.NextDouble() * 4))); else ada.Link.Press(Press.PickUp, 0); } return false; });
            var before = Of(t.Region.Fighters[0].Life, "iron"); Assert.Equal(20, before + Lying(t.Region.Fighters[0], "iron")); t.Restart(); Assert.True(Run(t, s, 5, () => t.Region.Fighters.Count == 1 && ada.Link.Sight!.Update <= t.Region.Steps));
            var f = t.Region.Fighters[0]; if (Of(f.Life, "iron") != before) between++; Assert.Equal(20, Of(f.Life, "iron") + Lying(f, "iron")); Run(t, s, 0.5); Assert.Equal((Of(f.Life, "iron"), Lying(f, "iron")), (Of(ada.Link.Fight!.Life, "iron"), ada.Link.Piles.Values.Sum(p => p.What.Goods["iron"])));
        }
        Assert.True(between > 5, $"{between} kills undid something"); Assert.True(moved > 50, $"{moved} times things went to and fro");
    }

    [Fact]
    public void PilesAndPickedPlantsWaitForWhoeverLeaves()
    {
        var spot = Array.FindIndex(Given.Map.Growing, g => g.Key == "sunwort"); var (t, s) = Set(); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; f.Life.Belongings!.Goods["iron"] = 5; f.Holds.Picked["sunwort"] = t.Region.Now + 1200; ada.Link.Press(new Chore(ChoreKind.Drop, "iron", 5)); Run(t, s, 1);
        t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); t.Time.Skipped += 600; ada = Enter(t, s, Ada, seed: 6); ada.Bot.Idle = true; Run(t, s, 0.5); Assert.Equal(5, Assert.Single(ada.Link.Piles).Value.What.Goods["iron"]); Assert.Equal(spot, Assert.Single(ada.Link.Picked)); f = t.Region.Fighters[0]; Assert.InRange(f.Holds.Picked["sunwort"] - t.Region.Now, 575, 600);
        t.Leave(ada); Assert.True(Run(t, s, 13, () => f.Gone)); t.Time.Skipped += Given.Content.Config.Assumed.LiveWorld.DayMinutes * 60; ada = Enter(t, s, Ada, seed: 7); ada.Bot.Idle = true; Run(t, s, 0.5); Assert.Empty(ada.Link.Piles); Assert.Empty(ada.Link.Picked);
    }

    /// <summary>The player's own game says at once that work begins, and shows what comes of it as soon as the server has said so.</summary>
    [Fact]
    public void ThePlayersGameFollowsTheWork()
    {
        var fire = Given.Map.Stations.Last(x => x.Id == Crafting.CookingFire); var (t, s) = Set(start: fire.At + new Vector2(-1.6f, -1)); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; var r = Given.Content.Recipes.Values.First(x => x.Station == Crafting.CookingFire && Crafting.Knows(f.Life, x)); foreach (var (id, n) in r.Takes) f.Life.Belongings!.Goods[id] = 3 * n; Run(t, s, 6);
        t.Region.Tell(f, new Event(EventKind.Life, 0)); Run(t, s, 0.5); var mine = ada.Link.Fight!; Assert.Equal(3 * r.Takes[0].Count, Of(mine.Life, r.Takes[0].Id));
        Assert.True(Vector2.Distance(f.At, fire.At) < Grounds.StationReach, $"stands at {f.At}, {Vector2.Distance(f.At, fire.At)} m from the fire"); Assert.Equal(WorkUse.Ready, mine.StartWork(r.Id, 2)); ada.Link.Press(Press.Work, skill: r.Id, to: new(2, 0)); Run(t, s, 1); Assert.Equal((r.Id, 2), (f.Fight.Work?.Id, f.Fight.WorkLeft)); Assert.Equal(f.Fight.WorkShare(r), ada.Link.Fight.WorkShare(r), 0.05);
        Run(t, s, r.Minutes * 60); Assert.Equal((r.Id, 1), (ada.Link.Fight.Work?.Id, ada.Link.Fight.WorkLeft)); Run(t, s, r.Minutes * 60 + 1); Assert.Null(f.Fight.Work); Assert.Null(ada.Link.Fight.Work); Assert.Equal(f.Life.Belongings!.Goods.OrderBy(g => g.Key), ada.Link.Fight.Life.Belongings!.Goods.OrderBy(g => g.Key)); Assert.Equal(2, f.Life.Counter(Counters.Crafts));
        // Something the server doesn't allow: the game's own guess is taken back.
        ada.Link.Fight.StartWork(r.Id); ada.Link.Press(Press.Work, skill: "sword:iron", to: new(1, 0)); Run(t, s, 1); Assert.Equal(f.Life.Belongings.Goods.OrderBy(g => g.Key), ada.Link.Fight.Life.Belongings!.Goods.OrderBy(g => g.Key));
    }

    [Fact]
    public void ThePlayersGameSeesWhenASpellIsInTheWeapon()
    {
        var bench = Given.Map.Stations.First(x => x.Id == Crafting.Workbench); var (t, s) = Set(start: bench.At + new Vector2(-1.6f, -1)); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; f.Life.Skills["ember_bolt"] = new() { Id = "ember_bolt" }; f.Life.Belongings!.Goods["shard"] = 2; Run(t, s, 6);
        t.Region.Tell(f, new Event(EventKind.Life, 0)); Run(t, s, 0.5); var mine = ada.Link.Fight!; var blade = mine.Life.Belongings!.Main!; Assert.Equal(Crafting.Workbench, mine.EnchantsAt(blade));
        Assert.Equal(ImbueUse.Ready, mine.StartEnchanting(blade, "ember_bolt", "shard")); ada.Link.Press(Chore.Enchant(mine.Life, blade, "ember_bolt", "shard")); Run(t, s, 1); Assert.NotNull(f.Fight.Enchanting); Assert.NotNull(ada.Link.Fight.Enchanting);
        Run(t, s, Given.Content.Imbuing.Enchanting.Minutes * 60 + 1); Assert.Null(f.Fight.Enchanting); Assert.Null(ada.Link.Fight.Enchanting); Assert.Equal("ember_bolt", ada.Link.Fight.Life.Belongings!.Main!.In!.Weave!.Skill);
    }

    /// <summary>Theft and a finished rune once came with the same number, so the work never ended on the player's screen.</summary>
    [Fact]
    public void ThePlayersGameSeesWhenAPracticeRuneIsDone()
    {
        var wood = Given.Content.Materials.Values.First(m => m.Kind == "wood").Id; var bench = Given.Map.Stations.First(x => x.Id == Crafting.Workbench); var (t, s) = Set(start: bench.At + new Vector2(-1.6f, -1)); var ada = Enter(t, s, Ada); ada.Bot.Idle = true; var f = t.Region.Fighters[0]; f.Life.FormsTaken.Add("runesmith"); f.Life.Belongings!.Goods["shard"] = 1; f.Life.Belongings.Goods[wood] = 1; Run(t, s, 6);
        t.Region.Tell(f, new Event(EventKind.Life, 0)); Run(t, s, 0.5); Assert.Equal(ImbueUse.Ready, ada.Link.Fight!.StartPractice(wood)); ada.Link.Press(new Chore(ChoreKind.Practice, wood)); Run(t, s, 1); Assert.NotNull(f.Fight.Practicing); Assert.NotNull(ada.Link.Fight.Practicing);
        Run(t, s, Given.Content.Imbuing.Runes.Minutes * 60 + 1); Assert.Null(f.Fight.Practicing); Assert.Null(ada.Link.Fight.Practicing); Assert.Equal(1, ada.Link.Fight.Life.Counter(LiveCounters.RunesPracticed));
    }
}
