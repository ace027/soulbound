using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>Foes who give up: most thinking ones surrender, and the rest fight to the end (Numbers tab, Sparing and promises).</summary>
public class SparingTests
{
    /// <summary>Here every thinking foe gives up, except where a test asks for the chance that it doesn't.</summary>
    private static readonly ContentSet Content = Sure(0);
    private static ContentSet Sure(double fightsOn) { var c = ContentSet.Load(DataDir); c.Config.Spec.Sparing.FightsOnChance = fightsOn; return c; }
    private static LiveCombat With(ContentSet c, ulong luck) { var l = NewLife(); l.CurrentRegion = "sunfields"; l.Belongings = new Belongings(); return new LiveCombat(c, l, c.Regions["sunfields"], new SavedLuck(luck)); }
    private static Foe Some(string id, double hp = 100, double max = 100) => new() { Def = Content.Creatures[id], Level = 1, Lf = 1, Hp = hp, MaxHp = max };
    private static LiveCombat Play(LifeState? life = null) { var l = life ?? NewLife(); l.CurrentRegion = "sunfields"; l.Belongings ??= new Belongings(); return new LiveCombat(Content, l, Content.Regions["sunfields"], new SavedLuck(1)); }
    private static double Hit(LiveCombat f, Foe foe) { for (var i = 0; i < 100 && f.CurrentSwing is null && f.StartSwing() is null; i++) f.Advance(0.1); var damage = f.SwingLands(foe); f.Advance(1); return damage; }
    private static EncounterSummary? Peace(LiveCombat f) { EncounterSummary? end = null; for (var i = 0; i < 1000 && f.InFight; i++) end = f.Advance(0.1) ?? end; Assert.False(f.InFight); return end; }
    /// <summary>A foe with so much health that one blow brings it just below a fifth of it.</summary>
    private static Foe Nearly(string id) => Some(id, 200.5, 1000);
    /// <summary>A boar that a quest is about: letting it run is one of the quest's ways.</summary>
    private static Foe Asked() { var boar = Nearly("dire_boar"); boar.ForQuest = "fence:boar:0"; return boar; }
    private static FightResult Fight(string foe, double letsGo, LifeState l, int seed) { l.LifeLevel = 12; l.Hp = 1e6; return Combat.Fight(Content, l, [Combat.MakeFoe(Content, Content.Creatures[foe], 1)], new FightOptions { Region = Content.Regions["sunfields"], LetsGoChance = letsGo, FleeBelowHp = 0 }, new Random(seed)); }

    [Fact]
    public void ThinkingFoesSurrenderBeastsRunAndTheRestNeverGiveUp()
    {
        string[] With(string? how) => [.. Content.Creatures.Values.Where(c => c.GivesUp == how).Select(c => c.Id).Order()];
        Assert.Equal(["bandit", "banshee", "bounty_leader", "bounty_soldier", "cultist", "death_knight", "fae_trickster", "goblin_raider", "hobgoblin_captain", "knight", "lamia", "ogre", "slayer", "townsperson", "townsperson_able", "townsperson_master", "wight", "winter_fae_knight", "young_dragon"], With("surrenders"));
        Assert.Equal(Content.Creatures.Values.Where(c => c.Tier != "calamity" && (c.Tags.Contains("beast") || c.Family == "dragonkin")).Select(c => c.Id).Order(), With("flees").Append("young_dragon").Order());
        foreach (var c in With(null).Select(id => Content.Creatures[id])) Assert.True(c.GuardsTown || c.Tier == "calamity" || c.Tags.Intersect(["construct", "undead", "null", "light", "fire", "ice", "earth", "lightning", "spirit", "absorb", "trickery"]).Any(), c.Id);
    }

    // ---- in the game ---------------------------------------------------------------------

    [Fact]
    public void ABanditGivesUpAndIsLetGoForHalfItsCoin()
    {
        var f = Play(); var bandit = Nearly("bandit"); var told = 0; f.GaveUp += foe => { Assert.Same(bandit, foe); told++; }; f.Engage(bandit); Assert.False(f.Surrendered(bandit)); Assert.Null(f.Spare(bandit));
        Assert.True(Hit(f, bandit) > 0); Assert.Equal(1, told); Assert.True(f.Surrendered(bandit)); Assert.True(bandit.Alive); Assert.True(f.InFight); f.Advance(3); Assert.Null(f.FoeStrikes(bandit, true));
        var coin = f.Spare(bandit)!.Value; Assert.InRange(coin, Math.Floor(Spec.Economy.CreatureCoin["lesser"] / 2), Math.Ceiling(Spec.Economy.CreatureCoin["lesser"] / 2)); Assert.Equal(coin, f.Life.Belongings!.Coin); Assert.Null(f.Spare(bandit)); Assert.Equal(0, f.SwingLands(bandit));
        var end = Peace(f)!; Assert.Equal((0, 1), (end.Kills, end.Spared)); Assert.Equal(0, end.Loot.Coin); Assert.True(end.Xp > 0);
        var l = f.Life; Assert.Equal((1, 0), (l.Counter(Counters.Spares), l.Counter(Counters.Kills))); Assert.Equal(1, l.Counter(Counters.FightsWon)); Assert.True(l.Lifetime["mercy"] > 0); Assert.Equal((1, 0), (l.Mercy, l.Cruelty));
    }

    [Fact]
    public void StrikingDownSomeoneWhoSurrenderedIsCruel()
    {
        var f = Play(); var bandit = Nearly("bandit"); f.Engage(bandit); Hit(f, bandit); f.Advance(1); bandit.Hp = 0.1; Hit(f, bandit); Assert.False(bandit.Alive); Peace(f);
        Assert.Equal((1, 0), (f.Life.Counter(Counters.Kills), f.Life.Counter(Counters.Spares))); Assert.Equal((0, 2), (f.Life.Mercy, f.Life.Cruelty));
        f = Play(); bandit = Some("bandit", 0.1); f.Engage(bandit); Hit(f, bandit); Peace(f); Assert.Equal((0, 0), (f.Life.Mercy, f.Life.Cruelty));   // it never got to give up
    }

    [Fact]
    public void StrikingDownTheSurrenderedCountsOnceADayWhileOtherCrueltyAlwaysCounts()
    {
        var l = Play().Life; Assert.True(Karma.Heartless(l)); Assert.False(Karma.Heartless(l)); Assert.Equal(2, l.Cruelty);
        Karma.Cruel(l, 5); Karma.Cruel(l, 5); Assert.Equal(12, l.Cruelty); l.ClockMinutes += Spec.Time.InGameDayRealMinutes; Assert.True(Karma.Heartless(l)); Assert.Equal(14, l.Cruelty); Assert.Equal(0, l.Mercy);
    }

    [Fact]
    public void WhoeverIsLetGoIsNoKillForAnything()
    {
        var f = Play(); var bandit = Nearly("bandit"); f.Engage(bandit); Hit(f, bandit); f.Spare(bandit); Peace(f);
        Assert.DoesNotContain(f.Life.Counters, c => c.Key.Contains("kill") && c.Value > 0); Assert.Null(f.Life.DistinctItems("species")); Assert.Empty(f.Life.Titles);
    }

    [Fact]
    public void ARaiderWhoWasLetGoTellsNobodyWhoStruckThem()
    {
        double Told(bool spare) { var f = Play(); f.Watched = () => false; var raider = spare ? Nearly("goblin_raider") : Some("goblin_raider", 500); var side = raider.Side = "the_crown"; f.Engage(raider); var before = Reputation.Of(f.Life, side); Assert.True(Hit(f, raider) > 0); if (spare) Assert.NotNull(f.Spare(raider)); Peace(f); return Reputation.Of(f.Life, side) - before; }
        Assert.Equal(0, Told(spare: true)); Assert.True(Told(spare: false) < 0);
    }

    [Theory]
    [InlineData("bandit")] [InlineData("dire_boar")]
    public void WhoeverIsLetGoLeavesNothingButCoin(string id)
    {
        var luck = new SavedLuck(5); Find left = new(); var coin = 0; var half = Content.Creatures[id].Surrenders ? Spec.Economy.CreatureCoin[Content.Creatures[id].Tier] / 2 : 0;
        for (var i = 0; i < 60; i++)
        {
            var f = new LiveCombat(Content, NewLife(), Content.Regions["sunfields"], luck); f.Life.CurrentRegion = "sunfields"; f.Life.Belongings = new Belongings(); var foe = id == "dire_boar" ? Asked() : Nearly(id); f.Engage(foe); Hit(f, foe); Assert.True(foe.GaveUp); if (foe.Def.Surrenders) f.Spare(foe); else f.GotAway(foe);
            var end = Peace(f)!; Assert.Equal((0, 1), (end.Kills, end.Spared)); Assert.True(end.Loot.Empty && end.TooHeavy.Empty); Assert.Empty(f.Life.Belongings.Goods); Assert.Empty(f.Life.Belongings.Bag); Assert.InRange(f.Life.Belongings.Coin, Math.Floor(half), Math.Ceiling(half)); coin += f.Life.Belongings.Coin; left.Add(Loot.From(Content, foe.Def, luck));
        }
        Assert.InRange(coin, 60 * half - 15, 60 * half + 15); Assert.True(left.Goods.Count + left.Gear.Count > 0); if (id == "dire_boar") Assert.Contains(left.Goods.Keys, g => Content.Materials[g].Kind == "meat");   // struck down, they would have left something
    }

    [Fact]
    public void NothingAlreadyOnItsWayHurtsWhoeverHasJustGivenUp()
    {
        var f = Play(); var bandit = Nearly("bandit"); f.Engage(bandit); f.Inflict(bandit, "burn", 50); for (var i = 0; i < 100 && f.CurrentSwing is null && f.StartSwing() is null; i++) f.Advance(0.1);
        f.SwingLands(bandit); Assert.True(bandit.GaveUp); var left = bandit.Hp; Assert.Empty(f.Ails(bandit)); Assert.False(f.Inflict(bandit, "burn", 50));
        f.Advance(0.5); for (var i = 0; i < 20 && f.StartSwing() is null; i++) f.Advance(0.02); Assert.Equal(0, f.SwingLands(bandit)); f.Advance(3); Assert.Equal(left, bandit.Hp); Assert.True(Hit(f, bandit) > 0);
    }

    [Fact]
    public void ABeastThatRunsIsSparedButIsNoKindness()
    {
        var f = Play(); var boar = Asked(); f.Engage(boar); Hit(f, boar); Assert.True(boar.GaveUp); Assert.False(f.Surrendered(boar)); Assert.Null(f.Spare(boar)); f.GotAway(boar); var end = Peace(f)!;
        Assert.Equal((0, 1), (end.Kills, end.Spared)); Assert.Equal(1, f.Life.Counter(Counters.Spares)); Assert.Equal(0, f.Life.Mercy); Assert.True(f.Life.Lifetime["mercy"] > 0); Assert.Equal(0, f.Life.Belongings!.Coin);
        f = Play(); boar = Asked(); f.Engage(boar); Hit(f, boar); boar.Hp = 0.1; Hit(f, boar); Peace(f); Assert.Equal((1, 0), (f.Life.Counter(Counters.Kills), f.Life.Cruelty));   // a hunt is no cruelty
    }

    [Fact]
    public void WhoeverIsLeftAloneSlipsAwayWithTheirCoin()
    {
        var f = Play(); var bandit = Nearly("bandit"); f.Engage(bandit); Hit(f, bandit); var end = Peace(f)!; Assert.Equal(1, end.Spared); Assert.Equal((1, 0), (f.Life.Mercy, f.Life.Belongings!.Coin)); Assert.True(bandit.Spared);
    }

    [Theory]
    [InlineData("dire_boar")] [InlineData("forest_wolf")] [InlineData("shadow_panther")] [InlineData("fire_drake")]
    public void BeastsFightToTheEnd(string id) { var f = Play(); var beast = Nearly(id); f.Engage(beast); for (var i = 0; i < 3; i++) Hit(f, beast); Assert.False(beast.GaveUp); beast.Hp = 0.1; Hit(f, beast); Peace(f); Assert.Equal((1, 0), (f.Life.Counter(Counters.Kills), f.Life.Counter(Counters.Spares))); }

    [Fact]
    public void SomeThinkingFoesFightOnAndDecideOnlyOnce()
    {
        var on = 0; var usual = Sure(TestData.Content.Config.Spec.Sparing.FightsOnChance); Assert.Equal(0.3, usual.Config.Spec.Sparing.FightsOnChance);
        for (var n = 1UL; n <= 400; n++)
        {
            var f = With(usual, n); var told = 0; f.FightsOn += _ => told++; var bandit = Nearly("bandit"); f.Engage(bandit); Hit(f, bandit); Assert.Equal(bandit.GaveUp ? 0 : 1, told); if (bandit.GaveUp) continue;
            on++; for (var i = 0; i < 5; i++) Hit(f, bandit); Assert.False(bandit.GaveUp); Assert.Equal(1, told); Assert.True(bandit.Fights);
        }
        Assert.InRange(on, 90, 150);
        var again = With(usual, 7); var same = With(usual, 7); Foe a = Nearly("bandit"), b = Nearly("bandit"); again.Engage(a); same.Engage(b); Hit(again, a); Hit(same, b); Assert.Equal((a.GaveUp, a.Hp), (b.GaveUp, b.Hp));
    }

    [Fact]
    public void WhoeverFightsOnStillDoesAfterSavingAndMayChooseAgainOnceHealed()
    {
        var never = Sure(1); var f = With(never, 3); var bandit = Nearly("bandit"); f.Engage(bandit); Hit(f, bandit); Assert.True(bandit.Fights);
        // Now every foe that has to choose would give up, but this one has chosen.
        var back = Play(f.Life); Keeper.Load(Content, Keeper.Save(never, SavedGame.PlayFormat, f.Keep), SavedGame.PlayFormat, back.Keep); var again = Assert.Single(back.Foes); Assert.NotSame(bandit, again); Assert.Equal(bandit.Hp, again.Hp);
        for (var i = 0; i < 5; i++) Hit(back, again); Assert.False(again.GaveUp); Assert.True(again.Fights); again.Hp = 200.5; Hit(back, again); Assert.True(again.GaveUp);
    }

    [Fact]
    public void WhoeverAQuestIsAboutAndNamedPeopleAlwaysGiveUp()
    {
        var never = Sure(1);
        for (var n = 1UL; n <= 20; n++)
        {
            var asked = Nearly("goblin_raider"); asked.ForQuest = "third:raiders:0"; var named = Nearly("townsperson"); named.Person = "hollis_furrow"; var other = Nearly("goblin_raider");
            foreach (var foe in new[] { asked, named, other }) { var f = With(never, n); f.Engage(foe); Hit(f, foe); Assert.Equal(foe != other, foe.GaveUp); }
        }
    }

    [Fact]
    public void AMimicFightsToTheEnd() { var f = Play(); var mimic = Nearly("mimic"); f.Engage(mimic); for (var i = 0; i < 5; i++) Hit(f, mimic); Assert.False(mimic.GaveUp); }

    [Fact]
    public void AFightWithSomeoneWhoGaveUpIsSavedAsItStands()
    {
        var f = Play(); Foe bandit = Nearly("bandit"), boar = Asked(), other = Some("bandit", 1e6, 1e6); f.Engage(bandit); f.Engage(boar); f.Engage(other); Hit(f, bandit); Hit(f, boar); f.GotAway(boar);
        var saved = Keeper.Save(Content, SavedGame.PlayFormat, f.Keep); var back = Play(f.Life); Keeper.Load(Content, saved, SavedGame.PlayFormat, back.Keep);
        var (one, two, three) = (back.Foes[0], back.Foes[1], back.Foes[2]); Assert.True(back.Surrendered(one)); Assert.True(two is { Spared: true, Alive: false }); Assert.True(three.Fights); Assert.Null(back.FoeStrikes(one, true)); Assert.NotNull(back.Spare(one));
    }

    // ---- in the simulator --------------------------------------------------------------------

    [Fact]
    public void ABotLetsGoOrDoesNot()
    {
        for (var seed = 1; seed <= 20; seed++)
        {
            var kind = Fight("goblin_raider", 1, NewLife(), seed); var hard = Fight("goblin_raider", 0, NewLife(), seed); Assert.True(kind.Won); Assert.True(hard.Won);
            Assert.Equal(1, kind.Spared.Count + kind.Killed.Count); Assert.Empty(hard.Spared); Assert.Single(hard.Killed); Assert.True(kind.Seconds <= hard.Seconds);
        }
        Assert.All(Enumerable.Range(1, 20), seed => Assert.Empty(Fight("ember_sprite", 1, NewLife(), seed).Spared));
    }
}
