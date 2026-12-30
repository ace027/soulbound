using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Townspeople: what they remember, what they pass on, and what a request comes to (Numbers tab, People values).</summary>
public class PeopleTests
{
    private const double Day = 40;
    private static PersonDef Who(string id) => Content.People.ById[id];
    private static MannerDef By(string id) => Content.People.Manners.Single(m => m.Id == id);
    private static RequestDef For(string id) => Content.People.Requests.Single(r => r.Id == id);
    private static LiveCombat Play(string race = "human", int seed = 1)
    {
        var life = NewLife(race); life.CurrentRegion = "sunfields"; life.Belongings = new Belongings(); return new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck((ulong)seed));
    }
    private static void Pass(LiveCombat f, double days) => f.Life.ClockMinutes += days * Day;

    [Fact]
    public void ThirtyPeopleLiveInDawnwickAndOnTheFarms()
    {
        Assert.Equal(30, Content.People.People.Count); Assert.Equal(24, Content.People.People.Count(p => p.Home == People.TownHome));
        foreach (var role in (string[])["ruler", "guard_captain", "priest", "healer", "innkeeper", "smith", "trader", "gate_trader", "bounty_clerk", "teacher", "elder", "mentor"]) Assert.Contains(Content.People.People, p => p.Role == role);
    }

    [Fact]
    public void TheWorldPicksItsLeadersAndKeepsThem()
    {
        var ruler = Who("crown_leader"); var names = Enumerable.Range(0, 60).Select(n => People.Name(Content, ruler, (ulong)n)).ToList();
        Assert.Equal(3, names.Distinct().Count()); Assert.All(names, n => Assert.False(n.Contains('_'))); Assert.Equal(names[7], People.Name(Content, ruler, 7)); Assert.Equal("Posy Millard", People.Name(Content, Who("posy_millard"), 7));
        Assert.True(Enumerable.Range(0, 60).Select(n => (names[n], People.Name(Content, Who("temple_leader"), (ulong)n))).Distinct().Count() > 3);   // the two posts are picked apart
    }

    [Fact]
    public void ThreeLinesInADayMakeATalkAndOnlyOneADay()
    {
        var f = Play(); var posy = Who("posy_millard"); f.Chat(posy); f.Chat(posy); Assert.Equal(0, People.Regard(f.Life, posy));
        f.Chat(posy); Assert.Equal(1, People.Regard(f.Life, posy)); for (var i = 0; i < 9; i++) f.Chat(posy); Assert.Equal(1, People.Regard(f.Life, posy));
        Pass(f, 1); f.Chat(posy); f.Chat(posy); Assert.Equal(1, People.Regard(f.Life, posy)); f.Chat(posy); Assert.Equal(2, People.Regard(f.Life, posy));
    }

    [Fact]
    public void TalkingShowsEachTraitInTurn()
    {
        var f = Play(); var posy = Who("posy_millard"); var shown = Enumerable.Range(0, 3).Select(_ => f.Chat(posy)).ToList(); Assert.Equal(posy.Traits, shown); Assert.Contains(f.Chat(posy), posy.Traits);
    }

    [Fact]
    public void FeelingsFollowTheMemories()
    {
        var l = NewLife(); var smith = Who("bertram_oake"); Assert.Equal(Feeling.Stranger, People.Feels(l, smith));
        People.Remember(l, smith, "quest"); Assert.Equal(Feeling.Friend, People.Feels(l, smith));
        People.Remember(l, smith, "saved"); People.Remember(l, smith, "promise"); Assert.Equal(20, People.Regard(l, smith)); Assert.Equal(Feeling.CloseFriend, People.Feels(l, smith));
        var other = Who("florian_dell"); People.Remember(l, other, "threat"); Assert.Equal(Feeling.Enemy, People.Feels(l, other));
    }

    [Fact]
    public void AStrongerMemoryPushesOutTheWeakest()
    {
        var l = NewLife(); var p = Who("cob_penny"); for (var i = 0; i < 8; i++) { l.ClockMinutes = i; People.Remember(l, p, i == 3 ? "lie" : "talk"); }
        l.ClockMinutes = 99; People.Remember(l, p, "saved"); var kept = l.People[p.Id].Memories;
        Assert.Equal(8, kept.Count); Assert.DoesNotContain(kept, m => m.Minute == 0); Assert.Contains(kept, m => m.Kind == "lie"); Assert.Contains(kept, m => m.Kind == "saved");
        for (var i = 0; i < 8; i++) People.Remember(l, p, "quest"); People.Remember(l, p, "talk"); Assert.DoesNotContain(l.People[p.Id].Memories, m => m.Kind == "talk");
    }

    [Fact]
    public void NewsTakesADayInTownAndThreeToTheFactionsPeopleOutside()
    {
        var f = Play(); People.Remember(f.Life, Who("posy_millard"), "saved"); PersonDef near = Who("aldous_finch"), far = Who("osric_vane"), stranger = Who("nan_sedge");
        Pass(f, 0.9); Assert.Equal((0, 0), (People.Regard(f.Life, near), People.Regard(f.Life, far)));
        Pass(f, 0.2); Assert.Equal((2, 0), (People.Regard(f.Life, near), People.Regard(f.Life, far))); Assert.Equal(2, People.Regard(f.Life, stranger));
        Pass(f, 2); Assert.Equal(2, People.Regard(f.Life, far)); Assert.Equal(10, People.Regard(f.Life, Who("posy_millard")));
        People.Remember(f.Life, Who("jory_latch"), "kin"); Pass(f, 1); Assert.Equal(-2, People.Regard(f.Life, near));   // the worse news wins
    }

    [Fact]
    public void PlainTalkIsNobodysNews()
    {
        var f = Play(); for (var i = 0; i < 3; i++) f.Chat(Who("posy_millard")); Pass(f, 5); Assert.Equal(0, People.Regard(f.Life, Who("aldous_finch")));
    }

    [Theory]
    [InlineData("posy_millard", "news", "plain", 50)]
    [InlineData("posy_millard", "self", "plain", 30)]
    [InlineData("posy_millard", "news", "warm", 65)]
    [InlineData("hake_dunmore", "news", "warm", 35)]
    [InlineData("bertram_oake", "news", "flatter", 50)]     // proud, but also honest: one makes up for the other
    [InlineData("posy_millard", "news", "lie", 40)]
    [InlineData("hake_dunmore", "news", "lie", 25)]
    [InlineData("jory_latch", "news", "threaten", 65)]      // timid, and far above a new soul
    [InlineData("hake_dunmore", "self", "threaten", 15)]
    public void TheChanceFollowsTheTable(string person, string request, string manner, int chance) => Assert.Equal(chance, People.Chance(NewLife(), Who(person), For(request), By(manner)));

    [Fact]
    public void FriendsHelpAndLevelsFrighten()
    {
        var l = NewLife(); var p = Who("bertram_oake"); People.Remember(l, p, "quest"); Assert.Equal(65, People.Chance(l, p, For("news"), By("plain"))); Assert.Equal(55, People.Chance(l, p, For("news"), By("lie")));
        Assert.Equal(50, People.Chance(l, p, For("news"), By("threaten"))); l.LifeLevel = p.Level + 5; Assert.Equal(65, People.Chance(l, p, For("news"), By("threaten")));
        l.LifeLevel = 60; Assert.Equal(90, People.Chance(l, p, For("news"), By("threaten")));
        for (var i = 0; i < 3; i++) People.Remember(l, p, "saved"); Assert.Equal(75, People.Chance(l, p, For("news"), By("plain"))); Assert.Equal(75, People.Chance(l, p, For("news"), By("flatter")));   // he is proud, but honest too
        l.LifeLevel = 60; Assert.Equal(95, People.Chance(l, Who("jory_latch"), For("news"), By("threaten")));
    }

    [Fact]
    public void ARequestIsTriedOnceADayAndToldForGood()
    {
        var p = Who("posy_millard"); int won = 0, lost = 0;
        for (var seed = 0; seed < 400; seed++)
        {
            var f = Play(seed: seed); var a = f.Ask(p, For("news"), By("plain")); Assert.Equal(TalkUse.Done, a.Use);
            if (a.Works) { won++; Assert.Equal(TalkUse.ToldAlready, f.Ask(p, For("news"), By("plain")).Use); Pass(f, 1); Assert.Equal(TalkUse.ToldAlready, f.MayAsk(p, For("news"))); }
            else { lost++; Assert.Equal(TalkUse.AskedToday, f.Ask(p, For("news"), By("warm")).Use); Assert.Equal(TalkUse.Done, f.MayAsk(p, For("self"))); Pass(f, 1); Assert.Equal(TalkUse.Done, f.MayAsk(p, For("news"))); }
        }
        Assert.InRange(won, 160, 240); Assert.Equal(400, won + lost);
    }

    [Fact]
    public void AskingIsSocialAndWaysOfAskingTeachToo()
    {
        LiveCombat Won(string manner) => Enumerable.Range(0, 200).Select(s => (F: Play(seed: s), S: s)).First(x => x.F.Ask(Who("jory_latch"), For("news"), By(manner)).Works).F;
        var honest = Won("plain").Life; Assert.True(honest.Lifetime["social"] > 0); Assert.Equal(0, honest.Lifetime.GetValueOrDefault("cruelty")); Assert.Equal(0, People.Regard(honest, Who("jory_latch")));
        Assert.True(Won("lie").Life.Lifetime["deceit"] > 0); Assert.Equal(0, People.Regard(Won("lie").Life, Who("jory_latch")));
        var cruel = Won("threaten").Life; Assert.True(cruel.Lifetime["cruelty"] > 0); Assert.Equal(-10, People.Regard(cruel, Who("jory_latch")));
        Assert.Equal(Spec.Affinity.Base["persuade"] * (1 + Content.Races["human"].NoveltyBonus), honest.Lifetime["social"], 6);
    }

    [Fact]
    public void ACaughtLieIsRemembered()
    {
        var f = Enumerable.Range(0, 200).Select(s => Play(seed: s)).First(x => !x.Ask(Who("hake_dunmore"), For("news"), By("lie")).Works); Assert.Equal(-3, People.Regard(f.Life, Who("hake_dunmore")));
    }

    [Fact]
    public void AnEnemyListensOnlyToAThreatUntilItIsMended()
    {
        var f = Play(); var p = Who("jory_latch"); People.Remember(f.Life, p, "threat"); Assert.Equal(Feeling.Enemy, People.Feels(f.Life, p));
        foreach (var m in Content.People.Manners.Where(m => m.Kind != "threat")) Assert.Equal(TalkUse.WontListen, f.Ask(p, For("news"), m).Use);
        Assert.Equal(TalkUse.Done, f.MayAsk(p, For("news"))); Assert.Equal(TalkUse.Done, f.Ask(p, For("news"), By("threaten")).Use);   // being ignored didn't use up the day
        f = Play(); People.Remember(f.Life, p, "threat"); for (var i = 0; i < 3; i++) f.Chat(p); Assert.Equal(-9, People.Regard(f.Life, p)); Assert.Equal(TalkUse.Done, f.Ask(p, For("news"), By("plain")).Use);
    }

    [Fact]
    public void NobodyThreatensAChild()
    {
        var f = Play(); var tibb = Who("tibb_millard"); Assert.DoesNotContain(People.Manners(Content, tibb), m => m.Kind == "threat"); Assert.Contains(People.Manners(Content, Who("jory_latch")), m => m.Kind == "threat");
        Assert.Equal(TalkUse.NotForThem, f.Ask(tibb, For("news"), By("threaten")).Use); Assert.Empty(f.Life.People);
    }

    [Fact]
    public void AGiftCountsOnceADayAndMustBeWorthIt()
    {
        var f = Play(); var own = f.Life.Belongings!; var p = Who("rill_tansy"); var cheap = Content.Materials.Values.First(m => Outfit.Price(Content, m) < 20); var n = (int)Math.Ceiling(20 / Outfit.Price(Content, cheap)); own.Goods[cheap.Id] = n * 3;
        Assert.Equal(TalkUse.TooLittle, f.Give(p, cheap.Id, n - 1)); Assert.Equal(n * 3, own.Goods[cheap.Id]);
        Assert.Equal(TalkUse.Done, f.Give(p, cheap.Id, n)); Assert.Equal(1, People.Regard(f.Life, p)); Assert.Equal(TalkUse.GivenToday, f.Give(p, cheap.Id, n)); Assert.Equal(n * 2, own.Goods[cheap.Id]);
        Pass(f, 1); Assert.Equal(TalkUse.Done, f.Give(p, cheap.Id, n)); Assert.Equal(2, People.Regard(f.Life, p));
        var mine = new Gear { Kind = "sword", Material = "iron", Quality = "standard", Condition = 1, Starting = true }; own.Bag.Add(mine); Pass(f, 1); Assert.Equal(TalkUse.NotHere, f.Give(p, mine));
        var spare = new Gear { Kind = "sword", Material = "iron", Quality = "standard", Condition = 1 }; own.Bag.Add(spare); Assert.Equal(TalkUse.Done, f.Give(p, spare)); Assert.DoesNotContain(spare, own.Bag);
    }

    [Fact]
    public void ATownClosedToAGoblinStillHasSomebodyOutside()
    {
        var f = Play("goblin"); var posy = Who("posy_millard"); Assert.Null(f.Chat(posy)); Assert.Equal(TalkUse.Refused, f.Ask(posy, For("news"), By("plain")).Use); Assert.Empty(f.Life.People);
        Assert.NotNull(f.Chat(Who("nan_sedge"))); Assert.NotNull(f.Chat(Who("osric_vane"))); f.Life.FormsTaken.Add("hobgoblin"); Reputation.Begin(f.Life, null); Assert.NotNull(f.Chat(posy));
    }

    [Fact]
    public void NobodyTalksInAFight()
    {
        var f = Play(); f.Engage(Combat.MakeFoe(Content, Content.Creatures["dire_boar"], 1)); Assert.Null(f.Chat(Who("posy_millard"))); Assert.Equal(TalkUse.NotNow, f.Ask(Who("posy_millard"), For("news"), By("plain")).Use);
    }

    /// <summary>Some lines state a rule of the game in words. If one of these fails, change the lines named here together with the rule.</summary>
    [Fact]
    public void WhatPeopleSayAboutTheRulesIsTrue()
    {
        Assert.Equal(0.4, Spec.Economy.SellToNpcFraction);               // selwick_marsh.news: a stall gives two fifths
        Assert.Equal(0.8, Spec.Items.BrokenWeaponDamage);                // bertram_oake.news: a broken blade cuts four fifths as well
        Assert.Equal(1.5, Spec.Items.OverloadMost, 3);                   // posy_millard.news: too heavy to run
        Assert.True(Spec.Items.OverloadSpeed < 1);
        Assert.Equal(60, Spec.Time.RevivalWindowRealMinutes);                // temple_leader.news, osric_vane.news: an hour
        Assert.Contains(Content.Gear.Values, g => g.Fizzle > 0);         // florian_dell.news: mail and plate break spells
        Assert.Equal(0, Content.Gear["robes"].Fizzle);
        Assert.Contains("undead", Content.Creatures["slayer"].Hunts);    // hake_dunmore.news: the hunter in the northern woods
    }

    // ---- the same in words that travel to a server ------------------------------------------------

    [Fact]
    public void WhatIsSaidInWordsComesToTheSame()
    {
        var (a, b) = (Play(), Play()); foreach (var f in new[] { a, b }) { f.Life.Belongings!.Coin = 500; f.Life.Belongings.Goods["iron"] = 40; } var smith = Who("bertram_oake");
        for (var day = 0; day < 12; day++)
        {
            Assert.Equal(a.Chat(smith), b.Do(new(SayKind.Chat, smith.Id), smith, 1).Trait);
            foreach (var r in Content.People.Requests) { var m = Content.People.Manners[day % Content.People.Manners.Count]; var x = a.Ask(smith, r, m); var y = b.Do(new(SayKind.Ask, smith.Id, r.Id, m.Id), smith, 1); Assert.Equal((x.Use == TalkUse.Done, x.Works, x.Earned?.Xp), (y.Done, y.Works, y.Earned?.Xp)); }
            Assert.Equal(a.Give(smith, "iron", 3) == TalkUse.Done, b.Do(new(SayKind.Give, smith.Id, "iron", Count: 3), smith, 1).Done); Pass(a, 1); Pass(b, 1);
        }
        Assert.Equal(People.Regard(a.Life, smith), People.Regard(b.Life, smith)); Assert.Equal(a.Life.Belongings!.Goods["iron"], b.Life.Belongings!.Goods["iron"]); Assert.True(b.Life.Belongings.Goods["iron"] < 40);
    }

    [Fact]
    public void WordsThatMakeNoSenseChangeNothing()
    {
        var f = Play(); var posy = Who("posy_millard"); var own = f.Life.Belongings!; own.Coin = 5; own.Goods["iron"] = 2; var axe = new Gear { Kind = "sword", Material = "iron", Quality = "fine" }; own.Bag.Add(axe);
        foreach (var s in new Say[] { new(0, posy.Id), new((SayKind)200, posy.Id), new(SayKind.Ask, posy.Id, "crown", "nicely"), new(SayKind.Ask, posy.Id), new(SayKind.Give, posy.Id, "iron", Count: 3), new(SayKind.Give, posy.Id, "iron", Count: -3), new(SayKind.Give, posy.Id, "sword/iron/fine/", Place: 7), new(SayKind.Give, posy.Id, "sword/iron/poor/", Place: 0), new(SayKind.Learn, posy.Id, "parry"), new(SayKind.Learn, posy.Id, "nothing"), new(SayKind.Pay, posy.Id), new(SayKind.WorkOff, posy.Id), new(SayKind.LastWords, posy.Id, "cob_penny"), new(SayKind.PayFine, posy.Id), new(SayKind.RefuseFine, posy.Id) })
            Assert.Equal(Reply.No, f.Do(s, posy, 1));
        Assert.Equal((5, 2, 1), (own.Coin, own.Goods["iron"], own.Bag.Count)); Assert.False(f.Life.People.TryGetValue(posy.Id, out var known) && known.Memories.Count > 0); Assert.Equal(0, f.Life.OutsideUntil);
        Assert.True(f.Do(Say.Gift(posy.Id, f.Life, axe), posy, 1).Done); Assert.Empty(own.Bag);
    }

    [Fact]
    public void OnlyAGuardTakesAFine()
    {
        var f = Play(); f.Life.Belongings!.Coin = 1000; f.Watched = () => true; f.GuardSees = _ => true; var cob = Who("cob_penny"); var threat = By("threaten"); f.Ask(cob, For(Content.People.Requests[0].Id), threat); Assert.True(f.Fine > 0); var guard = Content.People.People.First(Attacks.IsGuard);
        Assert.False(f.Do(new(SayKind.PayFine, cob.Id), cob, 1).Done); Assert.True(f.Do(new(SayKind.PayFine, guard.Id), guard, 1).Done); Assert.Equal(0, f.Fine); Assert.True(f.Life.Belongings.Coin < 1000); Assert.False(f.Do(new(SayKind.PayFine, guard.Id), guard, 1).Done);
        Pass(f, 1); var coin = f.Life.Belongings.Coin; Assert.True(f.Do(new(SayKind.Pay, cob.Id), cob, 1).Done); Assert.Equal(coin - 60, f.Life.Belongings.Coin); Assert.Null(Amends.Owed(f.Life, cob));
    }
}
