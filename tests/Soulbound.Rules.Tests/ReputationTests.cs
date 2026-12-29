using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Where a life stands with the twelve factions, what they keep of the soul, and what counts as mercy and cruelty (Numbers tab, Reputation and Karma values; Factions tab).</summary>
public class ReputationTests
{
    private const string Crown = "the_crown", Temple = "temple_of_the_dawn", Dwarves = "dwarf_holds", Goblins = "goblin_warbands", Bones = "bone_court", Lodge = "slayers_lodge", Cult = "rift_cult";
    private static FactionRules Rules => Content.Factions.Rules;
    private static double With(LifeState l, string faction) => Reputation.Of(l, faction);
    private static LifeState At(double crown, string race = "human") { var l = NewLife(race); l.Standings[Crown].Now = crown; return l; }
    private static LiveCombat Play(LifeState l, bool watched = false, bool nearTown = false) => new(Content, l, Content.Regions["sunfields"], new SavedLuck(1)) { Watched = () => watched, NearTown = () => nearTown };
    private static Foe Some(string id, double hp = 1e9) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = hp };
    private static void Peace(LiveCombat f) { for (var i = 0; i < 1000 && f.InFight; i++) f.Advance(0.1); Assert.False(f.InFight); }
    private static void Hit(LiveCombat f, Foe foe) { for (var i = 0; i < 100 && f.CurrentSwing is null && f.StartSwing() is null; i++) f.Advance(0.1); f.SwingLands(foe); }

    // ---- how a life begins ----------------------------------------------------------

    [Theory]
    [InlineData("human", 10, true)] [InlineData("elf", 0, true)] [InlineData("dwarf", 0, true)] [InlineData("beastfolk", 0, true)]
    [InlineData("goblin", -25, false)] [InlineData("slime", -25, false)] [InlineData("ghoul", -40, false)] [InlineData("clay_golem", 0, true)] [InlineData("wolf", -10, true)]
    public void AFirstLifeStartsWhereItsRaceDoes(string race, double crown, bool open)
    {
        var l = NewLife(race); Assert.Equal(12, l.Standings.Count); Assert.Equal(crown, With(l, Crown)); Assert.Equal(open, Reputation.TownOpen(l));
    }

    [Fact]
    public void NobodyIsBornHuntedOrHonored()
    {
        SoulRecord cruel = new() { Cruelty = 1e6 }, kind = new() { Mercy = 1e6 }; foreach (var f in Content.Factions.Factions) { cruel.Legacy[f.Id] = -50; kind.Legacy[f.Id] = 50; }
        foreach (var race in Content.Races.Values)
            foreach (var f in Content.Factions.Factions)
            {
                Assert.InRange(Reputation.TierAt(Rules, Reputation.Start(Content, race, cruel, f.Id)), Tier.Hostile, Tier.Trusted);
                Assert.InRange(Reputation.TierAt(Rules, Reputation.Start(Content, race, kind, f.Id)), Tier.Hostile, Tier.Trusted);
            }
        Assert.Equal(-59, Reputation.Start(Content, Content.Races["ghoul"], cruel, Temple));
    }

    [Fact]
    public void APaidBountyLeavesTheLegacyAsItWas()
    {
        double Kept(bool paid) { var l = NewLife(); Reputation.Deed(l, Crown, -90); if (paid) { Reputation.PayBounty(l, Crown); Assert.Equal(-59, With(l, Crown)); } var soul = new SoulRecord(); SoulEngine.EndLife(Content, soul, l, "dire_boar"); return soul.Legacy[Crown]; }
        Assert.True(Kept(false) < -20); Assert.Equal(Kept(false), Kept(true), 9);
    }

    [Fact]
    public void KarmaAndLegacyMoveAStart()
    {
        var soul = new SoulRecord { Mercy = 50, Cruelty = 50 }; soul.Legacy[Crown] = 8; var human = Content.Races["human"];   // half of the full pull
        Assert.Equal(10 + 5 - 10, Reputation.Start(Content, human, soul, Temple), 9); Assert.Equal(18, Reputation.Start(Content, human, soul, Crown), 9); Assert.Equal(2.5 - 5, Reputation.Start(Content, human, soul, "elven_courts"), 9);
    }

    [Fact]
    public void FormsThatTownsAcceptAreNoLongerBlamedForTheirRace()
    {
        var l = NewLife("goblin"); l.FormsTaken.Add("hobgoblin"); Reputation.Begin(l, null);
        Assert.Equal(0, With(l, Crown)); Assert.Equal(10, With(l, Goblins)); Assert.Equal(-25, With(l, Cult));
        var cruel = new SoulRecord(); cruel.Legacy[Crown] = -50; l = NewLife("goblin"); l.FormsTaken.Add("hobgoblin"); Reputation.Begin(l, cruel); Assert.Equal(-19, With(l, Crown)); Assert.True(Reputation.TownOpen(l));
        l = NewLife("goblin"); l.FormsTaken.Add("goblin_sneak"); Reputation.Begin(l, null); Assert.False(Reputation.TownOpen(l));
    }

    // ---- what deeds change ------------------------------------------------------------

    [Fact]
    public void ADeedSpillsOneStepToFriendsAndFoes()
    {
        var l = NewLife(); var before = l.Standings.ToDictionary(s => s.Key, s => s.Value.Now); var changed = Reputation.Deed(l, Crown, -20);
        Assert.Equal([(Crown, -20.0), (Temple, -10.0), (Dwarves, -10.0), (Goblins, 10.0), (Bones, 10.0)], changed);
        foreach (var (id, was) in before) Assert.Equal(was + changed.Where(c => c.Faction == id).Sum(c => c.By), With(l, id));   // the Lodge is a friend of the Temple's, and hears nothing
        Assert.True(l.Standings[Crown].Known); Assert.False(l.Standings[Temple].Known);
    }

    [Fact]
    public void WhateverHelpsTheRiftCultHurtsEveryoneElse()
    {
        var changed = Reputation.Deed(NewLife(), Cult, 8); Assert.Equal(12, changed.Count); Assert.All(changed.Skip(1), c => Assert.Equal(-4, c.By));
        Assert.DoesNotContain(Reputation.Deed(NewLife(), Crown, 8), c => c.Faction == Cult);
    }

    [Fact]
    public void WhatSpillsOverNeverMakesAnyoneHuntedOrHonored()
    {
        var l = At(0); l.Standings[Temple].Now = -20; l.Standings[Goblins].Now = 20; for (var i = 0; i < 20; i++) Reputation.Deed(l, Crown, -20);
        Assert.Equal(-100, With(l, Crown)); Assert.Equal(-59, With(l, Temple)); Assert.Equal(59, With(l, Goblins)); Assert.Empty(Reputation.Deed(l, Crown, -20));
        l.Standings[Temple].Now = -80; Reputation.Deed(l, Crown, 20); Assert.Equal(-70, With(l, Temple));   // but it may lead back
    }

    [Fact]
    public void FightingBackAloneMakesNobodyHunted()
    {
        var l = At(-55); Assert.Equal((Crown, -4.0), Reputation.Deed(l, Crown, -20, held: true)[0]); Assert.Equal(-59, With(l, Crown)); Assert.Empty(Reputation.Deed(l, Crown, -20, held: true));
        Reputation.Deed(l, Crown, -5); Assert.Equal(Tier.Hunted, Reputation.TierOf(l, Crown));
    }

    [Theory]
    [InlineData(-100, Tier.Hunted)] [InlineData(-60, Tier.Hunted)] [InlineData(-59, Tier.Hostile)] [InlineData(-20, Tier.Hostile)] [InlineData(-19, Tier.Wary)] [InlineData(19, Tier.Wary)]
    [InlineData(20, Tier.Trusted)] [InlineData(59, Tier.Trusted)] [InlineData(60, Tier.Honored)] [InlineData(89, Tier.Honored)] [InlineData(90, Tier.Sworn)] [InlineData(100, Tier.Sworn)]
    public void TheTiersBeginWhereTheTableSays(double at, Tier tier) => Assert.Equal(tier, Reputation.TierAt(Rules, at));

    [Theory]
    [InlineData(-59, 0)] [InlineData(-60, 50)] [InlineData(-69, 50)] [InlineData(-70, 100)] [InlineData(-80, 150)] [InlineData(-90, 200)] [InlineData(-100, 300)]
    public void OnlyTheHuntedHaveAPriceOnTheirHeads(double at, int coin) => Assert.Equal(coin, Reputation.Bounty(At(at), Crown));

    [Fact]
    public void SmallDeedsCountThreeTimesADayAndOnlyUpToThirty()
    {
        var l = At(0); for (var i = 0; i < 5; i++) Reputation.SmallDeed(l, Crown); Assert.Equal(3, With(l, Crown));
        for (var day = 0; day < 30; day++) { l.ClockMinutes += 40; for (var i = 0; i < 5; i++) Reputation.SmallDeed(l, Crown); } Assert.Equal(30, With(l, Crown));
        l.Standings[Crown].Now = 45; l.ClockMinutes += 40; Assert.Empty(Reputation.SmallDeed(l, Crown)); Assert.Equal(45, With(l, Crown));
    }

    // ---- in the game --------------------------------------------------------------------

    [Fact]
    public void KillingAGuardWhoLeftYouAloneCostsMore()
    {
        var f = Play(At(10), watched: true); var guard = Some("battlemage", 1); Hit(f, guard); Assert.False(guard.Alive); Assert.Equal(10 - 5 - 10, With(f.Life, Crown));
    }

    [Fact]
    public void ABlowNobodySawIsToldByWhoeverLivesThroughIt()
    {
        var f = Play(At(10)); var guard = Some("battlemage"); Hit(f, guard); Hit(f, guard); Assert.Equal(10, With(f.Life, Crown)); Peace(f); Assert.Equal(5, With(f.Life, Crown));
        f = Play(At(10)); guard = Some("battlemage", 1); Hit(f, guard); Peace(f); Assert.Equal(10, With(f.Life, Crown));   // the dead tell nobody
    }

    [Fact]
    public void AGuardWhoCameFirstNeverMakesYouHuntedAlone()
    {
        var f = Play(At(-58), watched: true); var guard = Some("battlemage", 1); f.Engage(guard); Hit(f, guard); Assert.Equal(-59, With(f.Life, Crown));
        f = Play(At(-58), watched: true); guard = Some("battlemage", 1); Hit(f, guard); Assert.Equal(-73, With(f.Life, Crown));
    }

    [Fact]
    public void ADangerousCreatureLessNearTheTownIsASmallDeed()
    {
        double After(string foe, bool near, int times = 1) { var f = Play(At(0), nearTown: near); for (var i = 0; i < times; i++) { Hit(f, Some(foe, 1)); Peace(f); } return With(f.Life, Crown); }
        Assert.Equal(1, After("bandit", true)); Assert.Equal(3, After("bandit", true, 4)); Assert.Equal(0, After("bandit", false)); Assert.Equal(0, After("slayer", true));   // a Slayer leaves a Human alone
    }

    [Fact]
    public void GiftsPleaseAndLiesAndThreatsCost()
    {
        var posy = Content.People.ById["posy_millard"]; MannerDef By(string kind) => Content.People.Manners.First(m => m.Kind == kind); var news = Content.People.Requests.Single(r => r.Id == "news");
        LiveCombat Talk(MannerDef how, bool watched) { for (var seed = 1UL; ; seed++) { var f = new LiveCombat(Content, NewLife(), Content.Regions["sunfields"], new SavedLuck(seed)) { Watched = () => watched }; if (f.Ask(posy, news, how) is { Use: TalkUse.Done, Works: false }) return f; } }
        Assert.Equal(5, With(Talk(By("lie"), false).Life, Crown)); Assert.Equal(7, With(Talk(By("threat"), true).Life, Crown)); Assert.Equal(10, With(Talk(By("threat"), false).Life, Crown));
    }

    [Fact]
    public void AStrangerPaysATenthMoreThanTheTrusted()
    {
        var iron = Content.Materials["iron"]; Assert.Equal((11, 11, 10, 10), (Merchant.Asks(At(-30), iron), Merchant.Asks(At(10), iron), Merchant.Asks(At(20), iron), Merchant.Asks(At(95), iron)));
        var worn = new Gear { Kind = "sword", Material = "iron", Condition = 0.5 }; Assert.Equal((6, 5), (Merchant.RepairCost(At(0), worn), Merchant.RepairCost(At(20), worn)));
    }

    // ---- what is left when a life ends ----------------------------------------------------

    [Fact]
    public void AQuarterOfWhatALifeChangedStaysWithTheSoul()
    {
        var soul = new SoulRecord(); var l = NewLife(); Reputation.Deed(l, Crown, 20); SoulEngine.EndLife(Content, soul, l, "dire_boar");
        Assert.Equal(5, soul.Legacy[Crown]); Assert.Equal(2.5, soul.Legacy[Temple]); Assert.Equal(-2.5, soul.Legacy[Goblins]); Assert.False(soul.Legacy.ContainsKey(Cult));   // not where it started
        SoulEngine.EndLife(Content, soul, NewLife(), "dire_boar"); Assert.Equal(3.75, soul.Legacy[Crown]);   // they forget a little of a soul they don't meet
        l = NewLife(); Reputation.Deed(l, Crown, 4); SoulEngine.EndLife(Content, soul, l, "dire_boar"); Assert.Equal(4.75, soul.Legacy[Crown]);
        for (var i = 0; i < 20; i++) { l = NewLife(); Reputation.Deed(l, Crown, 90); SoulEngine.EndLife(Content, soul, l, "dire_boar"); } Assert.Equal(50, soul.Legacy[Crown]);
    }

    [Fact]
    public void KarmaCountsDeedsAndKindnessOnceADay()
    {
        var l = NewLife(); l.Lifetime["mercy"] = 500; l.Lifetime["cruelty"] = 500; Assert.True(Karma.Kindness(l)); Assert.False(Karma.Kindness(l)); l.ClockMinutes += 40; Assert.True(Karma.Kindness(l)); Karma.Cruel(l, 2);
        var soul = new SoulRecord { Mercy = 10 }; SoulEngine.EndLife(Content, soul, l, "dire_boar"); Assert.Equal((12, 2), (soul.Mercy, soul.Cruelty)); Assert.Equal(12 / 62.0, Karma.Pull(Spec.Karma, soul.Mercy));
    }
}
