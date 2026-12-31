namespace Soulbound.Rules.Tests;

/// <summary>Echo Hearing, Long Memory, Warning Chill, Appraiser's Eye, Treasure Nose, Second Chance and Crossroads in the played game, from birth and awake.</summary>
public class SenseGiftsInPlayTests
{
    private static ContentSet Content => TestData.Content;
    private static double Day => Content.Config.Spec.Time.InGameDayRealMinutes;
    private static LifeState Life(string? gift, bool awake = false, params string[] skills)
    {
        var l = TestData.NewLife(); l.CurrentRegion = "sunfields"; l.LifeLevel = 5; l.Belongings = new(); foreach (var s in skills) l.Skills[s] = new SkillState { Id = s };
        if (gift is not null) { l.Birthright = new BirthrightState { Id = gift }; if (awake) { l.Birthright.Points = 400; l.Birthright.Level = 10; l.GiftRecord.Awakened = true; } }
        l.Hp = LifeEngine.Derive(l).MaxHp; return l;
    }
    private static LiveCombat Play(LifeState l, int seed = 1, bool mirror = false) => new(Content, l, Content.Regions["sunfields"], new Random(seed)) { Outside = new Surroundings("sunfields", 1), Shared = mirror ? new SharedFight { Mirror = true } : null };
    private static LiveCombat Play(string? gift, bool awake = false, params string[] skills) => Play(Life(gift, awake, skills));
    private static Foe Foe(string kind = "dire_boar", int level = 5, double hp = 1e6) { var f = Combat.MakeFoe(Content, Content.Creatures[kind], level); return new Foe { Def = f.Def, Level = level, Lf = f.Lf, Hp = hp, MaxHp = hp, Armor = f.Armor }; }
    private static double Done(LiveCombat f) => f.Awakening.Done;
    private static void Near(LiveCombat f, Foe foe, double seconds, double meters, bool moves, bool seen) { for (var t = 0.0; t < seconds; t += 0.1) { f.Hears([(foe, meters, moves, seen)]); f.Advance(0.1); } }
    private static LiveCombat Again(LiveCombat f) { var back = Play(f.Life); Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, back.Keep); return back; }

    // ---- Echo Hearing ----

    [Fact]
    public void WhoIsHeardBeforeTheyAreSeenCounts()
    {
        var f = Play("echo_hearing"); var one = Foe(); Near(f, one, 1.5, 12, true, false); Assert.Equal(0, Done(f)); Near(f, one, 0.3, 12, true, true); Assert.Equal(1, Done(f)); Near(f, one, 1.5, 12, true, false); Near(f, one, 0.3, 12, true, true); Assert.Equal(1, Done(f));   // each of them once
        var brief = Foe(); Near(f, brief, 0.5, 12, true, false); Near(f, brief, 0.3, 12, true, true); var still = Foe(); Near(f, still, 2, 12, false, false); Near(f, still, 0.3, 12, false, true); var far = Foe(); Near(f, far, 2, 16, true, false); Near(f, far, 0.3, 12, true, true); var late = Foe(); Near(f, late, 2, 12, true, false); f.Advance(11); Near(f, late, 0.3, 12, true, true); Assert.Equal(1, Done(f));
        var comes = Foe(); f.Engage(comes); Near(f, comes, 2, 12, true, false); Near(f, comes, 0.3, 2, true, true); Assert.Equal(2, Done(f));   // one that comes from behind
        var known = Foe(); Near(f, known, 1, 12, true, true); Near(f, known, 3, 12, true, false); Near(f, known, 0.3, 12, true, true); Assert.Equal(2, Done(f)); f.Advance(31); Near(f, known, 3, 12, true, false); Near(f, known, 0.3, 12, true, true); Assert.Equal(3, Done(f));   // it was seen a moment ago, and then not for long
        var weak = Foe(level: 1); var strong = Play(Life("echo_hearing")); strong.Life.LifeLevel = 20; Near(strong, weak, 2, 12, true, false); Near(strong, weak, 0.3, 12, true, true); Assert.Equal(0, Done(strong));
        var none = Play((string?)null); Near(none, Foe(), 2, 12, true, false); Near(none, Foe(), 0.3, 12, true, true); Assert.Equal(0, Done(none));
        Assert.True(LiveCombat.InView(-60) && !LiveCombat.InView(61));
    }

    [Fact]
    public void WhatWasHeardIsKeptOverASave()
    {
        var f = Play("echo_hearing"); var one = Foe(); Near(f, one, 1.5, 12, true, false); void All(Keeper k, LiveCombat of) { one = k.Who(k.Loading ? null : one); of.Keep(k); }
        var back = Play(f.Life); Keeper.Load(Content, Keeper.Save(Content, SavedGame.PlayFormat, k => All(k, f)), SavedGame.PlayFormat, k => All(k, back)); Near(back, one, 0.3, 12, true, true); Assert.Equal(1, Done(back));
    }

    // ---- Warning Chill ----

    [Fact]
    public void AnAmbushAnnouncesItself()
    {
        double Waits(string? gift, params string[] skills) { var f = Play(gift, false, skills); var foe = Foe("mimic"); f.Engage(foe); return foe.NextAttack - f.Time; }
        var s = Content.Config.Spec.Stealth; Assert.Equal(s.AmbushSignSeconds, Waits(null), 6); Assert.Equal(s.DangerSenseSignSeconds, Waits("danger_sense"), 6); Assert.Equal(3, Waits("danger_sense", "danger_sense"), 6);
    }

    [Fact]
    public void AFirstBlowThatWasEscapedCounts()
    {
        var f = Play("danger_sense"); Foe Ambush() { var foe = Foe("mimic"); f.Engage(foe); while (f.Time < foe.NextAttack) f.Advance(0.05); f.Life.Hp = 1e6; return foe; }
        f.FoeStrikes(Ambush(), true); Assert.Equal(0, Done(f)); var next = Ambush(); f.FoeStrikes(next, false); Assert.Equal(1, Done(f)); while (f.Time < next.NextAttack) f.Advance(0.05); f.FoeStrikes(next, false); Assert.Equal(1, Done(f));   // only the first blow
        var boar = Foe(); f.Engage(boar); while (f.Time < boar.NextAttack) f.Advance(0.05); f.FoeStrikes(boar, false); Assert.Equal(1, Done(f));
    }

    [Fact]
    public void AwakenedItWarnsOfTraps()
    {
        Assert.False(Play("danger_sense").Gifts.FindsThings || Play((string?)null).Gifts.FindsThings); var awake = Play("danger_sense", true).Gifts; Assert.True(awake.FindsThings && awake.FindsTrap(15) && !awake.FindsTrap(15.1)); Assert.Equal(Glimpse.Nothing, awake.Unveils(null, 5, body: false));
        Assert.True(Play(null, false, "keen_eye").Gifts.FindsTrap(15));
    }

    // ---- Long Memory ----

    private static LifeState Remembers(string? gift, bool awake = false)
    {
        var l = Life(gift, awake); l.Counters[Counters.DamageTaken] = 20; l.Counters[Counters.NearDeathFights] = 1; l.Counters[Counters.Ambushes] = 5; l.Counters[Counters.TerrorFoesFaced] = 1; l.Counters[LiveCounters.PlantsPicked] = 4; l.Counters[LiveCounters.OreMined] = 3; l.Counters[LiveCounters.CriticalHits] = 2; return l;
    }

    [Fact]
    public void MoreSkillsAreHintedAtFromTheFirstDeedOn()
    {
        var anyone = Play(Remembers(null)); Assert.Equal(["danger_sense", "fear_resistance"], anyone.NearlyEarned(anyone.Gifts.HintsShown(3)).Select(n => n.Skill.Id)); var f = Play(Remembers("old_soul")); Assert.Equal(6, f.NearlyEarned(f.Gifts.HintsShown(3)).Count);
    }

    [Fact]
    public void WhatItHintedAtCountsOnceItIsEarned()
    {
        var f = Play(Remembers("old_soul")); f.Advance(0.1); f.Life.Skills["danger_sense"] = new SkillState { Id = "danger_sense" }; f.Life.Skills["dual_wield"] = new SkillState { Id = "dual_wield" }; f.Advance(1.1); Assert.Equal(1, Done(f)); f.Advance(5); Assert.Equal(1, Done(f));
        var g = Play(Remembers("old_soul")); g.Advance(0.1); g = Again(g); g.Life.Skills["fear_resistance"] = new SkillState { Id = "fear_resistance" }; g.Advance(1.1); Assert.Equal(1, Done(g));
        var m = Play(Remembers("old_soul"), mirror: true); m.Advance(0.1); m.Life.Skills["danger_sense"] = new SkillState { Id = "danger_sense" }; m.Advance(1.1); Assert.Equal(0, Done(m));
    }

    [Fact]
    public void AwakenedItAsksTheChronicleOnce()
    {
        Assert.Empty(Play(Remembers("old_soul")).MayAsk(6)); Assert.Empty(Play(Remembers(null)).MayAsk(6)); var l = Remembers("old_soul", true); l.Current["fire"] = 60; var f = Play(l); var may = f.MayAsk(6); Assert.Equal(6, may.Count); Assert.Equal("ember_touch", may[0].Id);   // affinity is never hinted at, so it is what one would ask for
        var shown = f.NearlyEarned(6).Select(n => n.Skill.Id).ToList(); Assert.DoesNotContain(f.MayAsk(999), s => shown.Contains(s.Id) || s.Id is "devourer" or "mend"); Assert.False(f.Asks("danger_sense") || f.Asks("no such skill")); Assert.True(f.Asks("ember_touch")); Assert.Equal("ember_touch", f.Gifts.Told); Assert.Empty(f.MayAsk(6)); Assert.False(f.Asks("frost_grip"));
    }

    // ---- Appraiser's Eye ----

    [Fact]
    public void EveryDifferentThingCounts()
    {
        var f = Play("appraisers_eye"); f.Inspects("iron"); f.Inspects("iron"); f.Inspects("oak"); f.Inspects("nothing such"); Assert.Equal(2, f.Life.GiftRecord.Different.Count); Assert.True(f.Gifts.Appraises);
    }

    [Fact]
    public void APieceRemembersWhoMadeIt()
    {
        var l = Life(null); l.Belongings!.Coin = 100000; var f = Play(l); var like = Merchant.Gear(Content)[0]; Assert.Equal(ItemUse.Done, f.Buy(like)); Assert.Equal(Maker.Smith, l.Belongings.Bag[^1].By); Assert.Equal(Maker.Unknown, new Gear().By);
        var work = Content.Recipes.Values.First(r => r.Gear is not null && !Crafting.Risky(l, r) && r.Station is not null); foreach (var (id, count) in work.Takes) l.Belongings.Goods[id] = count; f.StartWork(work.Id, 1); for (var i = 0; i < 4000 && f.Work is not null; i++) f.Advance(0.1);
        Assert.Equal(Maker.Self, l.Belongings.Bag[^1].By); var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)); Assert.Equal([Maker.Smith, Maker.Self], back.Belongings!.Bag.Select(g => g.By));
    }

    // ---- Treasure Nose ----

    private static MaterialDef Rare => Content.Materials.Values.First(m => m.Gather == "plant" && m.Grade == "rare" || m.Gather == "wood" && m.Grade == "rare" || m.Gather == "ore" && m.Grade == "rare");

    [Fact]
    public void WhatGlintsAndWasTakenCounts()
    {
        var f = Play("treasure_nose"); f.Life.Belongings!.Coin = 0; Assert.True(f.Glints(Rare, 20) && !f.Glints(Rare, 21) && !f.Glints(Content.Materials["iron"], 1)); void Take(string id) { Assert.Equal(ItemUse.Done, f.Gather(id)); for (var i = 0; i < 100 && f.Gathering is not null; i++) f.Advance(0.1); }
        Take(Rare.Id); Assert.Equal(1, Done(f)); Take("iron"); Assert.Equal(1, Done(f)); f.Plunder(false, "shard", "a"); Assert.Equal(2, Done(f)); f.Plunder(true, "shard", "a"); Assert.Equal(2, Done(f));
    }

    [Fact]
    public void AwakenedAChestHoldsOneThingMoreOnce()
    {
        int Many(LiveCombat f, string? dungeon) => f.Plunder(false, "heart", dungeon).Found.Goods.Where(g => Content.Materials[g.Key].Grade == "epic").Sum(g => g.Value);
        var plain = Enumerable.Range(1, 200).Sum(i => Many(Play(Life("treasure_nose"), i), "a")); var awake = Enumerable.Range(1, 200).Sum(i => Many(Play(Life("treasure_nose", true), i), "a")); Assert.Equal(plain + 200, awake);
        var f = Play("treasure_nose", true); f.Plunder(false, "heart", "a"); f.Plunder(false, "heart", "a"); f.Plunder(false, "heart", "b"); f.Plunder(false, "heart"); Assert.Equal(["a", "b"], f.Life.GiftRecord.Chests.Order());
    }

    // ---- Second Chance ----

    [Fact]
    public void RuinedWorkIsTriedAgain()
    {
        (int Ruined, int Again) Makes(string? gift)
        {
            var l = Life(gift); l.Skills["smithing"] = new SkillState { Id = "smithing" }; var work = Content.Recipes.Values.First(r => r.Craft == "smithing" && Crafting.Risky(l, r)); int ruined = 0, again = 0;
            for (var n = 0; n < 300; n++) { var f = Play(l, n); f.GiftStirred += id => again += id == "second_chance" ? 1 : 0; f.Made += m => ruined += m.Quality is null ? 1 : 0; l.PlayMinutes += Day; l.Belongings!.Goods.Clear(); foreach (var (id, count) in work.Takes) l.Belongings.Goods[id] = count; Assert.Equal(WorkUse.Ready, f.StartWork(work.Id, 1)); for (var i = 0; i < 4000 && f.Work is not null; i++) f.Advance(0.5); }
            return (ruined, again);
        }
        var plain = Makes(null); var lucky = Makes("second_chance"); Assert.Equal(0, plain.Again); Assert.True(lucky.Again > 0); Assert.Equal(plain.Ruined, lucky.Ruined + lucky.Again);
    }

    [Fact]
    public void AskingIsTriedAgainAndCosts()
    {
        var p = Content.People.ById.Values.First(p => !p.Child); (int Yes, int Again) Asks(string? gift) { int yes = 0, again = 0; for (var i = 0; i < 400; i++) { var f = Play(Life(gift), i); f.GiftStirred += id => again += id == "second_chance" ? 1 : 0; if (f.Ask(p, Content.People.Requests[0], Content.People.Manners.Single(m => m.Id == "plain")).Works) yes++; } return (yes, again); }
        var plain = Asks(null); var lucky = Asks("second_chance"); Assert.InRange(plain.Yes, 1, 399); Assert.Equal((plain.Yes + lucky.Again, 0), (lucky.Yes, plain.Again)); Assert.True(lucky.Again > 0);
    }

    // ---- Crossroads ----

    [Fact]
    public void AChoiceItShowedCountsAndCanBeTakenBack()
    {
        (LiveCombat, HeldQuest) At(bool awake) { var l = Life("crossroads", awake); l.Belongings!.Coin = 100; foreach (var s in l.Standings.Values) s.Now = 30; var f = Play(l); l.Quests.Board.Add("fence"); Assert.Equal(QuestUse.Done, f.Take(Content.Quests.ById["fence"], false)); var q = Quests.Holds(l, "fence")!; q.Ways.Add("turnips"); q.Step = Content.Quests.ById["fence"].Steps.Count; return (f, q); }
        var (f, q) = At(false); var end = Content.Quests.ById["fence"].Endings; Assert.Equal(end.Count, f.Gifts.Branches(q).Count); Assert.NotNull(f.Choose(q, end[0])); Assert.Equal(1, Done(f)); Assert.Equal(QuestUse.NotHere, f.TakeBack());
        (f, q) = At(true); var coin = f.Life.Belongings!.Coin; f.Choose(q, end[0]); Assert.True(f.Life.Belongings.Coin > coin); HeldQuest? moved = null; f.QuestMoved += x => moved = x; Assert.Equal(QuestUse.Done, f.TakeBack()); Assert.Equal((coin, q), (f.Life.Belongings.Coin, moved)); Assert.True(Quests.Choosing(f.Life, q)); Assert.NotNull(f.Choose(q, end[1])); Assert.Equal(QuestUse.NotHere, f.TakeBack());   // once in a life
    }

    /// <summary>Who made a thing is new in life format 23 and play format 30. The formats before belong to others, and are read as they wrote them. The four bars and what a life remembers of its deeds, both empty here and at the end, came after it.</summary>
    [Fact]
    public void ThingsFromBeforeTheirMakersWereKnownAreReadAsTheyWereWritten()
    {
        Gear Sword(Maker by) => new() { Kind = "sword", Material = "iron", Quality = "fine", By = by }; byte[] Whole(Maker by) { var l = TestData.NewLife(); l.Belongings = new(); l.Belongings.Bag.Add(Sword(by)); l.Belongings.Coin = 7; var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); return room.ToArray(); }
        var one = Whole(Maker.Self); var other = Whole(Maker.Smith); var at = Enumerable.Range(0, one.Length).Single(i => one[i] != other[i]); const byte now = SavedLife.Format, before = 23; Assert.Equal(now, one[0]); var deeds = 4 + Keeper.Save(Content, now, new DeedRecord().Keep).Length + 4 + Keeper.Save(Content, now, new RaceRecord().Keep).Length; const int nights = 8 + 1 + 1 + 4; var homes = 4 + Keeper.Save(Content, now, TestData.NewLife().Homes.Keep).Length;
        byte[] old = [before, .. one[1..at], .. one[(at + 1)..^(1 + 4 * SavedBars.Most + 4 + deeds + homes + nights)]]; var life = SavedLife.Read(Content, new BinaryReader(new MemoryStream(one)));
        foreach (Action<Keeper> part in (Action<Keeper>[])[k => SavedStory.Keep(k, life), life.GolemRecord.Keep]) { var its = Keeper.Save(Content, now, part); old[old.AsSpan().LastIndexOf(its)] = before; }   // parts within it say the version too
        var pack = Keeper.Save(Content, now, life.Pack.Keep); var packThen = Keeper.Save(Content, before, life.Pack.Keep); var from = old.AsSpan().LastIndexOf(pack); old = [.. old[..(from - 4)], .. BitConverter.GetBytes(packThen.Length), .. packThen, .. old[(from + pack.Length)..]];   // the beasts in the pen came later
        var room = new MemoryStream(old); var back = SavedLife.Read(Content, new BinaryReader(room)); Assert.Equal(old.Length, room.Position); Assert.Equal(("sword", "fine", Maker.Unknown, 7), (back.Belongings!.Bag[0].Kind, back.Belongings.Bag[0].Quality, back.Belongings.Bag[0].By, back.Belongings.Coin));
        foreach (var format in (byte[])[27, 28, 29, 30, 31]) { var find = new Find { Coin = 3 }; find.Gear.Add(Sword(Maker.Self)); Find? lies = null; Keeper.Load(Content, Keeper.Save(Content, format, k => LiveCombat.Keep(k, find)), SavedGame.PlayFormat, k => lies = LiveCombat.Keep(k, (Find?)null)); Assert.Equal((3, format < 31 ? Maker.Unknown : Maker.Self), (lies!.Coin, lies.Gear[0].By)); }
    }
}
