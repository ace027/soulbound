namespace Soulbound.Rules.Tests;

/// <summary>Familiar Face, Steady Forge, Masterwork Spark, Brewer's Instinct, Mender, Living Workshop and Honeyed Words in the played game, from birth and awake.</summary>
public class PeopleGiftsInPlayTests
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
    private static double Done(LiveCombat f) => f.Awakening.Done;
    private static Recipe Work(LifeState l, string craft, bool risky) => Content.Recipes.Values.First(r => r.Craft == craft && r.Luck && Crafting.Risky(l, r) == risky && Crafting.Knows(l, r) && !Crafting.TooHard(l, r));
    private static Finished Makes(LiveCombat f, Recipe work)
    {
        Finished? done = null; void Hears(Finished m) => done = m; f.Made += Hears; foreach (var (id, count) in work.Takes) f.Life.Belongings!.Goods[id] = count; Assert.Equal(WorkUse.Ready, f.StartWork(work.Id, 1)); for (var i = 0; i < 4000 && done is null; i++) f.Advance(0.5); f.Made -= Hears; return done!;
    }

    // ---- Familiar Face ----

    [Fact]
    public void AFactionThatRemembersTheSoulMeetsItMoreKindly()
    {
        var soul = new SoulRecord(); string[] f = [.. Content.Factions.Factions.Select(x => x.Id).Take(3)]; soul.Legacy[f[0]] = 5; soul.Legacy[f[1]] = 5; var r = Content.Factions.Rules;
        LiveCombat At(string gift, bool mirror = false) { var l = Life(gift); l.BelongTo(soul); foreach (var s in l.Standings.Values) s.Now = 0; l.Standings[f[1]].Now = -50; return Play(l, mirror: mirror); }
        var one = At("familiar_face"); List<string> kinder = []; one.Welcomed += who => kinder.AddRange(who); one.Advance(0.1); Assert.Equal([f[0], f[1]], kinder); Assert.Equal((Tier.Trusted, Tier.Wary, Tier.Wary), (Reputation.TierOf(one.Life, f[0]), Reputation.TierOf(one.Life, f[1]), Reputation.TierOf(one.Life, f[2])));
        one.Advance(5); Play(one.Life).Advance(0.1); Assert.Equal(r.Trusted, one.Life.Standings[f[0]].Now);   // once, also after a save
        foreach (var none in new[] { At("momentum"), At("familiar_face", mirror: true) }) { none.Advance(0.1); Assert.Equal(0, none.Life.Standings[f[0]].Now); }
        // Honored by two of them, and it awakens. Then they rise once more, never above Trusted.
        one.Life.Birthright!.Points = 400; one.Life.Birthright.Level = 10; foreach (var id in f[1..]) { Assert.False(one.GiftAwake); one.Life.Standings[id].Now = r.Honored; one.Life.Standings[f[0]].Now = -5; var by = one.Life.Standings[id]; one.Tell([(id, 1.0)]); }
        Assert.Equal(2, Done(one)); Assert.True(one.GiftAwake); Assert.Equal(r.Trusted, one.Life.Standings[f[0]].Now);
    }

    // ---- crafts ----

    [Fact]
    public void ASteadyForgeGivesEverythingBackAndAwakenedRuinsNothing()
    {
        (int Ruined, bool Whole, double Deed) Tries(string? gift, bool awake)
        {
            var l = Life(gift, awake, "smithing"); var work = Work(l, "smithing", true); var ruined = 0; var whole = true; LiveCombat? f = null;
            for (var n = 0; n < 200; n++) { f = Play(l, n); l.Belongings!.Goods.Clear(); if (Makes(f, work).Quality is not null) continue; ruined++; whole &= work.Takes.All(t => l.Belongings.Goods.GetValueOrDefault(t.Id) == t.Count); }
            return (ruined, whole, Done(f!));
        }
        var plain = Tries(null, false); Assert.True(plain.Ruined > 0 && !plain.Whole); var steady = Tries("steady_forge", false); Assert.True(steady.Ruined > 0 && steady.Whole); Assert.True(steady.Deed > 0); Assert.Equal(0, Tries("steady_forge", true).Ruined);
    }

    [Fact]
    public void ASparkMakesMasterworksThatCount()
    {
        var l = Life("masterwork_spark", true, "smithing"); l.GiftRecord.Awakened = false; l.Skills["smithing"].Level = 9; var ask = Play(l).Gifts; var work = Content.Recipes.Values.Where(r => r.Craft == "smithing" && r.Luck && Crafting.Knows(l, r) && !Crafting.TooHard(l, r)).MaxBy(r => ask.Chances(r).Where(w => w.Quality == GiftPowers.Masterwork).Sum(w => w.Chance))!; var best = 0; LiveCombat? f = null; for (var n = 0; n < 200 && best < 3; n++) { f = Play(l, n); if (Makes(f, work).Quality == GiftPowers.Masterwork) best++; }
        Assert.Equal(3, best); Assert.Equal(3, Done(f!));
    }

    [Fact]
    public void EveryKindOfPotionCountsAndLastsLonger()
    {
        var f = Play(Life("brewers_instinct", false, "alchemy")); var brews = Content.Recipes.Values.Where(r => r.Craft == "alchemy" && Crafting.Knows(f.Life, r) && !Crafting.TooHard(f.Life, r) && !r.Daring).DistinctBy(r => r.Makes).Take(2).ToList(); Assert.Equal(2, brews.Count);
        foreach (var brew in brews.Append(brews[0])) for (var n = 0; n < 50 && Makes(f, brew).Quality is null; n++) { } Assert.Equal(2, Done(f));
        var potion = Content.Materials.Values.First(m => m.Use is { Potion: true, Lasts: > 0 }); Assert.Equal(1.25 * potion.Use!.Lasts, f.UseOf(potion.Id)!.Lasts, 9); Assert.Equal(potion.Use.Lasts, Play(Life(null)).UseOf(potion.Id)!.Lasts);
    }

    // ---- Mender ----

    [Fact]
    public void AMenderNeedsThreeSeconds()
    {
        double Takes(string? gift)
        {
            var l = Life(gift); var blade = new Gear { Kind = "sword", Material = "iron", Condition = 0.2 }; l.Belongings!.Main = blade; l.Belongings.Goods[Crafting.Kit(Content, blade)!.Id] = 1; var f = Play(l); Assert.Equal(ItemUse.Done, f.RepairWithKit(blade)); var began = f.Time; while (blade.Condition < 1) f.Advance(0.1); return f.Time - began;
        }
        Assert.Equal(3, Takes("mender"), 1); Assert.Equal(60 * Content.Config.Spec.Crafting.RepairMinutes, Takes(null), 1);
    }

    // ---- Living Workshop ----

    [Fact]
    public void WhatOneMadeGrowsWithBeingCarried()
    {
        var l = Life("living_workshop", false, "smithing"); var f = Play(l); var work = Content.Recipes.Values.First(r => r.Gear?.Kind == "sword" && !Crafting.Risky(l, r)); var blade = Makes(f, work).Got.Gear[0]; Assert.Equal((0, null), f.Gifts.Known(blade)); l.Belongings!.Bag.Remove(blade); l.Belongings.Main = blade; var plain = Outfit.Edge(l); List<int> grew = []; f.PieceGrew += (g, level) => { if (ReferenceEquals(g, blade)) grew.Add(level); };
        Assert.Equal(ItemUse.NotHere, f.Names(blade, "Dawn")); l.PlayMinutes += 3 * Day; f.Advance(1); Assert.Equal([1], grew); Assert.Equal(1.03 * plain, Outfit.Edge(l), 9); Assert.Equal(ItemUse.Done, f.Names(blade, " Dawn's  <b>Edge</b> ")); Assert.Equal((1, "Dawn's bEdgeb"), f.Gifts.Known(blade)); Assert.Equal(ItemUse.NotHere, f.Names(blade, "<>"));
        l.PlayMinutes += 6 * Day; f.Advance(1); Assert.Equal(1, Done(f)); Assert.Equal(1.09 * plain, Outfit.Edge(l), 9); var room = new MemoryStream(); SavedLife.Write(l, new BinaryWriter(room)); room.Position = 0; var back = SavedLife.Read(Content, new BinaryReader(room)); Assert.Equal((3, "Dawn's bEdgeb"), Play(back).Gifts.Known(back.Belongings!.Main!)); Assert.Equal(1.09 * plain, Outfit.Edge(back), 9);
        l.Belongings.Main = null; f.Advance(1); l.Belongings.Main = blade; Assert.Equal(plain, Outfit.Edge(l), 9);   // it was out of their hands
        var suit = new Gear { Kind = "jerkin", Material = "leather" }; l.Belongings.Suit = suit; var armor = Outfit.Armor(l); f.Gifts.Made(suit); l.PlayMinutes += 3 * Day; f.Advance(1); Assert.Equal(1.03 * armor, Outfit.Armor(l), 9);
    }

    // ---- Honeyed Words ----

    [Fact]
    public void HoneyedWordsMakePricesAndOpinionsBetter()
    {
        var one = Play(Life("silver_tongue")); var other = Play(Life("momentum")); var p = Content.People.ById["posy_millard"]; var like = Merchant.Gear(Content)[0]; int Asks(LiveCombat f, double at) { f.Life.Standings[Reputation.TownRuler].Now = at; return Merchant.Asks(f.Life, like); }
        var listed = Asks(other, 30); Assert.Equal((listed, listed), (Asks(one, 30), Asks(one, 0))); Assert.True(Asks(other, 0) > listed); Assert.Equal(Asks(other, -40), Asks(one, -40));   // nobody forgives a crime for a kind word
        Assert.Equal(People.Regard(other.Life, p) + 3, People.Regard(one.Life, p)); var bot = Life("silver_tongue"); Assert.Equal(People.Regard(other.Life, p), People.Regard(bot, p));   // the simulator does without
        var news = Content.People.Requests.First(r => r.Id == "news"); while (People.Regard(other.Life, p) < Content.People.Rules.Friend - 3) foreach (var x in new[] { one, other }) People.Remember(x.Life, p, Content.People.Rules.Memories.Where(m => m.Value > 0).MinBy(m => m.Value).Key);
        Assert.Equal((Feeling.Friend, Feeling.Stranger), (People.Feels(one.Life, p), People.Feels(other.Life, p))); var plain = Content.People.Manners.First(m => m.Id == "plain"); Assert.True(one.Chance(p, news, plain) > other.Chance(p, news, plain));
    }

    [Fact]
    public void AnAwakenedHoneyedTongueTalksOneFoeADayOutOfAFight()
    {
        Foe Bandit() { var f = Combat.MakeFoe(Content, Content.Creatures["bandit"], 5); return new Foe { Def = f.Def, Level = 5, Lf = f.Lf, Hp = f.MaxHp, MaxHp = f.MaxHp, Armor = f.Armor }; }
        var young = Play(Life("silver_tongue")); var foe = Bandit(); young.Engage(foe); Assert.Null(young.TalksDown(foe, 5)); int works = 0;
        for (var seed = 0; seed < 60; seed++)
        {
            var f = Play(Life("silver_tongue", true), seed); Foe one = Bandit(), two = Bandit(); bool? heard = null; f.Talked += (_, w) => heard = w; f.Engage(one); f.Engage(two); Assert.NotNull(f.TalksDown(one, 5)); Assert.Equal(1, f.Gifts.UsesLeft);
            Assert.True(f.TalkTo(one, 5)); one.Hp -= 1; for (var i = 0; i < 25; i++) f.Advance(0.1); Assert.Null(heard); Assert.Equal(1, f.Gifts.UsesLeft);   // broken off, so nothing is spent
            Assert.True(f.TalkTo(two, 5)); for (var i = 0; i < 25; i++) f.Advance(0.1); Assert.NotNull(heard); Assert.Equal((0, heard), (f.Gifts.UsesLeft, two.GaveUp)); if (heard == true) works++; var three = Bandit(); f.Engage(three); Assert.Null(f.TalksDown(three, 5));
        }
        Assert.InRange(works, 10, 40);
        // Before that the skill Silver Tongue does it, and what it ends counts for the deed.
        var counted = 0; for (var seed = 0; seed < 20; seed++) { var f = Play(Life("silver_tongue", false, "silver_tongue"), seed); var one = Bandit(); f.Engage(one); Assert.True(f.TalkTo(one, 5)); for (var i = 0; i < 25; i++) f.Advance(0.1); Assert.Equal(one.GaveUp ? 1 : 0, Done(f)); if (one.GaveUp) counted++; } Assert.InRange(counted, 1, 19);
        var mirror = Play(Life("silver_tongue", true), mirror: true); var there = Bandit(); mirror.Engage(there); Assert.True(mirror.TalkTo(there, 5)); for (var i = 0; i < 25; i++) mirror.Advance(0.1); Assert.Equal((1, false), (mirror.Gifts.UsesLeft, there.GaveUp));   // the region decides
    }
}
