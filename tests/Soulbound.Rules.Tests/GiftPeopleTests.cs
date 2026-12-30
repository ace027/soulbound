using Soulbound.Rules;
using static Soulbound.Rules.Tests.TestData;

namespace Soulbound.Rules.Tests;

/// <summary>The birthrights of bonds and crafts, and Threshold.</summary>
public partial class GiftPowersTests
{
    [Fact]
    public void ThresholdOpensTwoDoors()
    {
        var one = With("threshold"); Assert.Equal((0, 0, 15, 0, 0, 15), (one.Now.OpensDoors(30.1, true, 0), one.Now.OpensDoors(10, false, 0), one.Now.OpensDoors(30, true, 0), one.Now.OpensDoors(5, true, 59.9), Other().Now.OpensDoors(5, true, 0), one.Now.OpensDoors(5, true, 60)));
        var wanted = With("threshold"); wanted.Life.Standings[C.Factions.Rules.Patrols.Factions[0]].Now = -70; Assert.Equal(0, wanted.Now.OpensDoors(5, true, 0));
        var awake = Awake("threshold"); Assert.Equal(60, awake.Now.OpensDoors(30, true, 0)); var place = new Findable("mill", "sunfields"); Assert.Equal(0, awake.Now.OpensFar(place, "sunfields", false, 100)); awake.Life.ContextsSeen[Formulas.Context("discover", place.Id, place.Land)] = 1;
        Assert.Equal((0, 0, 0), (awake.Now.OpensFar(place, "saltmarch", false, 100), awake.Now.OpensFar(place, "sunfields", true, 100), awake.Now.OpensFar(place, "sunfields", false, 59))); Assert.Equal(1, awake.Now.UsesLeft); Assert.Equal(60, awake.Now.OpensFar(place, "sunfields", false, 100)); Assert.Equal(0, awake.Now.OpensFar(place, "sunfields", false, 500)); Assert.Equal(60, awake.Now.OpensDoors(3, true, 500));
        one.Life.ContextsSeen[Formulas.Context("discover", place.Id, place.Land)] = 1; Assert.Equal(0, one.Now.OpensFar(place, "sunfields", false, 1000));
    }

    [Fact]
    public void HoneyedWordsMakeAGoodStart()
    {
        void Stand(One x, double at) { foreach (var s in x.Life.Standings.Values) s.Now = at; }
        var one = With("silver_tongue"); var other = Other(); var p = C.People.ById["hollis_furrow"]; Stand(one, 0); Stand(other, 0); Assert.Equal(1 + C.Factions.Rules.Wary, 1 / one.Now.Buys, 9); Assert.Equal(1, other.Now.Buys); Stand(one, 30); Assert.Equal(1, one.Now.Buys); Stand(one, -40); Assert.Equal(1, one.Now.Buys);
        Stand(one, 0); Assert.Equal(People.Regard(other.Life, p) + 3, one.Now.Regard(p)); Assert.Equal(Feeling.Stranger, one.Now.Feels(p));
        // Whoever anybody else would still have to win over is a friend already.
        foreach (var x in new[] { one, other }) while (People.Regard(x.Life, p) < C.People.Rules.Friend - 3) People.Remember(x.Life, p, C.People.Rules.Memories.MinBy(m => m.Value <= 0 ? 99 : m.Value).Key);
        Assert.Equal((Feeling.Friend, People.Feels(other.Life, p)), (one.Now.Feels(p), other.Now.Feels(p))); Assert.Equal(Feeling.Stranger, other.Now.Feels(p));
        var small = new RequestDef { Id = "x", Size = "small" }; var ask = new MannerDef { Id = "a" }; var threat = new MannerDef { Id = "t", Kind = "threat" }; Assert.Equal(Math.Min(95, other.Now.Chance(p, small, ask) + C.People.Rules.Request.Friend), one.Now.Chance(p, small, ask)); Assert.Equal(other.Now.Chance(p, small, threat), one.Now.Chance(p, small, threat));
    }

    [Fact]
    public void AnAwakenedHoneyedTongueEndsAFight()
    {
        var foe = new Foe { Def = C.Creatures["bandit"], Level = 1, Lf = 1, Hp = 10, MaxHp = 10 }; var one = Awake("silver_tongue"); var r = C.People.Rules.Request; Assert.Equal(r.Start - r.Size["real"], one.Now.TalksDown(foe, 10)); Assert.Null(one.Now.TalksDown(foe, 10.1)); Assert.Null(With("silver_tongue").Now.TalksDown(foe, 1)); Assert.Null(Other().Now.TalksDown(foe, 1));
        foe.Hp = 9; Assert.False(one.Now.TriesToTalk(foe, 1)); foe.Hp = 10; Assert.True(one.Now.TriesToTalk(foe, 1)); Assert.False(one.Now.TriesToTalk(foe, 1)); one.Life.PlayMinutes += Day; Assert.True(one.Now.TriesToTalk(foe, 1));
        // With the skill, the one of the day is there for the time in which the skill has to wait.
        var both = Awake("silver_tongue", "silver_tongue"); Assert.True(both.Now.TalksDown(foe, 1) > one.Now.TalksDown(foe, 1, 0).GetValueOrDefault()); Assert.True(both.Now.TriesToTalk(foe, 1)); Assert.Equal(1, both.Now.UsesLeft); Assert.True(both.Now.TriesToTalk(foe, 1, since: 5)); Assert.Equal(0, both.Now.UsesLeft); Assert.False(both.Now.TriesToTalk(foe, 1, since: 5));
        Assert.Null(one.Now.TalksDown(new Foe { Def = C.Creatures["forest_wolf"], Level = 1, Lf = 1, Hp = 10, MaxHp = 10 }, 1));
    }

    [Fact]
    public void KindredSpiritsHelpWhoStandsNear() => Assert.Equal((1.1, 1, 1), (Math.Round(With("kindred_spirit").Now.AlliesRegain(15), 9), With("kindred_spirit").Now.AlliesRegain(15.1), Other().Now.AlliesRegain(1)));

    [Fact]
    public void FamiliarFacesAreWelcome()
    {
        var soul = new SoulRecord(); string[] f = [.. C.Factions.Factions.Select(x => x.Id).Take(5)]; soul.Legacy[f[0]] = 5; soul.Legacy[f[1]] = 5; soul.Legacy[f[2]] = -5; soul.Legacy[f[3]] = 1; var r = C.Factions.Rules;
        var one = With("familiar_face"); double At(int i) => one.Life.Standings[f[i]].Now; double[] now = [-40, 5, 5, 45, 5]; for (var i = 0; i < 5; i++) one.Life.Standings[f[i]].Now = now[i];
        Assert.Equal([f[0], f[1]], one.Now.Welcomes(soul)); Assert.Equal(Tier.Wary, Reputation.TierOf(one.Life, f[0])); Assert.Equal((r.Trusted, 5, 45, 5), (At(1), At(2), At(3), At(4))); Assert.Empty(one.Now.Welcomes(soul)); Assert.All(one.Life.Standings.Values, s => Assert.Equal(0, s.Changed));
        one.Record.Awakened = true; Assert.Equal([f[0]], one.Now.Welcomes(soul)); Assert.Equal(r.Trusted, At(0)); Assert.Equal(45, At(3)); one.Life.Standings[f[0]].Now = 0; Assert.Empty(one.Now.Welcomes(soul)); Assert.Empty(Other().Now.Welcomes(soul));
    }

    [Fact]
    public void SpiritSpeakersGiveTheFallenTime()
    {
        var one = Awake("spirit_speaker"); Assert.True(one.Now.HearsFallen && With("spirit_speaker").Now.HearsFallen); Assert.False(Other().Now.HearsFallen); Assert.Equal(0, With("spirit_speaker").Now.GivesTime(false));
        Assert.Equal(0, one.Now.GivesTime(true)); Assert.Equal(30, one.Now.GivesTime(false)); Assert.Equal(0, one.Now.GivesTime(false)); one.Life.PlayMinutes += Day; Assert.Equal(30, one.Now.GivesTime(false));
    }

    [Fact]
    public void AnOrderHelpsWhoFollowsIt()
    {
        var one = With("commanders_voice").Now; Assert.False(one.Calls("attack", 0) || one.Calls("dance", 0) || one.Calls("stay", 0, "wolf") || Other().Now.Calls("stay", 0)); Assert.True(one.Calls("attack", 0, "wolf")); Assert.False(one.Calls("stay", 14.9));
        Assert.Equal((1, 1, 1.2, 1, 1), (one.Follows("ann", true, "attack", 1, "boar"), one.Follows("ann", true, "stay", 1), one.Follows("ann", true, "attack", 1, "wolf"), one.Follows("ann", true, "attack", 2, "wolf"), one.Follows("rex", false, "attack", 2, "wolf")));
        Assert.Equal((1.2, 1.3, 1), (one.Follows("ben", true, "attack", 4.9, "wolf", cry: 1.1), one.Follows("cay", true, "attack", 4.9, "wolf", cry: 1.3), one.Follows("dan", true, "attack", 5, "wolf")));   // never on top of a cry
        Assert.True(one.Calls("return", 15)); Assert.Equal((1, 1.2), (one.Follows("ann", true, "attack", 16, "wolf"), one.Follows("ann", true, "return", 16))); var awake = Awake("commanders_voice").Now; awake.Calls("stay", 0); Assert.Equal(1.2, awake.Follows("rex", false, "stay", 1)); Assert.True(awake.OrderMeters > 0);
    }

    [Fact]
    public void SteadyForgesWasteNothing()
    {
        var one = With("steady_forge", "smithing"); var risky = C.Recipes.Values.First(r => r.Craft == "smithing" && Crafting.Risky(one.Life, r) && r.Takes.Any(t => C.Materials[t.Id].Kind == "crystal" || t.Count > 1)); var usual = Crafting.Chances(one.Life, risky); Assert.Equal(usual, one.Now.Chances(risky)); Assert.Equal(risky.Takes.Select(t => (t.Id, t.Count)), one.Now.Scrap(risky)); Assert.Equal(Crafting.Scrap(C, risky), Other().Now.Scrap(risky));
        var awake = Awake("steady_forge", "smithing").Now.Chances(risky); Assert.DoesNotContain(awake, w => w.Quality is null); Assert.Equal(1, awake.Sum(w => w.Chance), 9); var worst = usual.Last(w => w.Quality is not null); Assert.Equal(worst.Chance + usual.Single(w => w.Quality is null).Chance, awake[^1].Chance, 9); Assert.Equal(worst.Quality, awake[^1].Quality);
    }

    [Fact]
    public void ASparkMakesItOneStepBetter()
    {
        var one = With("masterwork_spark", "smithing"); var plain = C.Recipes.Values.First(r => r.Craft == "smithing" && r.Luck && !Crafting.Risky(one.Life, r)); var steps = C.Config.Spec.Items.Quality.Keys.ToList(); double Mean(IEnumerable<(string? Quality, double Chance)> w) => w.Sum(x => steps.IndexOf(x.Quality!) * x.Chance);
        var usual = Crafting.Chances(one.Life, plain); Assert.Equal(Mean(usual) + .1, Mean(one.Now.Chances(plain)), 9); Assert.Equal(Mean(usual) + .2, Mean(Awake("masterwork_spark", "smithing").Now.Chances(plain)), 9);
        // Ruined stays ruined, and nothing gets better than a Masterwork.
        var risky = C.Recipes.Values.First(r => r.Craft == "smithing" && Crafting.Risky(one.Life, r)); Assert.Equal(Crafting.Chances(one.Life, risky)[^1], one.Now.Chances(risky)[^1]);
        foreach (var level in new[] { 1, 5, 10 }) foreach (var r in C.Recipes.Values.Where(r => r.Craft == "smithing" && !Crafting.TooHard(one.Life, r))) { one.Life.Skills["smithing"].Level = level; if (Crafting.TooHard(one.Life, r)) continue; var was = Crafting.Chances(one.Life, r); var now = one.Now.Chances(r); Assert.Equal(1, now.Sum(w => w.Chance), 9); Assert.True(now.Max(w => w.Quality is null ? -1 : steps.IndexOf(w.Quality)) <= Math.Max(steps.IndexOf("masterwork"), was.Max(w => w.Quality is null ? -1 : steps.IndexOf(w.Quality)))); }
        one.Life.Skills["smithing"].Level = 1; var rng = new Random(4); var better = Enumerable.Range(0, 4000).Count(_ => one.Now.Rolls(plain, rng) == one.Now.Chances(plain)[0].Quality) / 4000.0; Assert.InRange(better, one.Now.Chances(plain)[0].Chance - .03, one.Now.Chances(plain)[0].Chance + .03);
    }

    [Fact]
    public void BrewersKnowTheirPotions()
    {
        var one = With("brewers_instinct").Now; var brew = C.Recipes.Values.First(r => r.Craft == "alchemy"); Assert.True(one.SeesOutcome(brew)); Assert.False(one.SeesOutcome(C.Recipes.Values.First(r => r.Craft == "smithing")) || Other().Now.SeesOutcome(brew));
        var potions = C.Materials.Values.Where(m => m.Use is { Potion: true }).ToList(); foreach (var u in potions.Select(m => m.Use!)) { var now = one.Drinks(u); Assert.Equal((u.Lasts * 1.25, u.Days * 1.25, u.Health, u.Motes, u.Strength, u.Over), (now.Lasts, now.Days, now.Health, now.Motes, now.Strength, now.Over)); Assert.Same(u, Other().Now.Drinks(u)); }
        var food = C.Materials.Values.First(m => m.Use is { Potion: false }).Use!; Assert.Same(food, one.Drinks(food));

        // Awakened it mixes exactly as a Grand Alchemist does, and being both changes nothing.
        var awake = Awake("brewers_instinct").Now; var master = Other("grand_alchemist"); var both = Awake("brewers_instinct", "grand_alchemist"); var pairs = 0;
        string Say((UseDef One, UseDef Other, double Price)? m) => m is { } x ? System.Text.Json.JsonSerializer.Serialize(new[] { x.One, x.Other }) + x.Price : "none";
        foreach (var a in potions) foreach (var b in potions) { var mine = Say(awake.Mixes(a.Id, b.Id)); Assert.Equal(Say(master.Now.Mixes(a.Id, b.Id)), mine); Assert.Equal(mine, Say(both.Now.Mixes(a.Id, b.Id))); if (mine != "none") pairs++; Assert.Null(one.Mixes(a.Id, b.Id)); }
        Assert.True(pairs > 0); Assert.Null(awake.Mixes("iron", "wood"));
    }

    [Fact]
    public void GentleHandsTakeHalfTheTime() => Assert.All(C.Config.Spec.Taming.Beasts.Keys, b => Assert.Equal(Taming.Seconds(Other().Life, C.Creatures[b]) / 2, Taming.Seconds(With("gentle_hands").Life, C.Creatures[b])));

    [Fact]
    public void MendersRepairWhereTheyStand()
    {
        var one = With("mender"); var own = one.Life.Belongings = new Belongings(); var blade = new Gear { Kind = "sword", Material = C.Materials.Values.First(m => m is { Grade: "common", Kind: "metal" }).Id, Condition = 0 }; var kit = Crafting.Kit(C, blade)!.Id;
        Assert.Equal(ItemUse.NotForSale, one.Now.Mends(blade, true)); own.Goods[kit] = 2; Assert.Equal(ItemUse.NotNow, one.Now.Mends(blade, false)); Assert.Equal(ItemUse.Done, one.Now.Mends(blade, true)); Assert.Equal((1, 1), (blade.Condition, own.Goods[kit])); Assert.Equal(ItemUse.NoNeed, one.Now.Mends(blade, true)); Assert.Equal((3, 0), (one.Now.MendSeconds, Other().Now.MendSeconds)); Assert.True(3 < C.Config.Spec.Crafting.RepairMinutes * 60);
        Assert.Equal((0, 0, 0, 0), (one.Now.MendsConstruct("humanoid", .5, kit, true), one.Now.MendsConstruct("construct", .5, kit, false), one.Now.MendsConstruct("construct", 0, kit, true), one.Now.MendsConstruct("construct", 1, kit, true))); Assert.Equal(.25, one.Now.MendsConstruct("construct", .5, kit, true)); Assert.Empty(own.Goods); Assert.Equal(0, one.Now.MendsConstruct("construct", .5, kit, true));
        own.Goods[kit] = 1; Assert.Equal(.1, one.Now.MendsConstruct("construct", .9, kit, true), 9); var usual = C.Config.Assumed.Revival.RevivedHpFraction; Assert.Equal((usual, .5, .8, usual), (one.Now.RevivesWith(usual), Awake("mender").Now.RevivesWith(usual), Awake("mender").Now.RevivesWith(.8), Other().Now.RevivesWith(usual)));
    }

    [Fact]
    public void TheWorkshopLives()
    {
        var one = With("living_workshop"); var l = one.Life; var own = l.Belongings = new Belongings(); Gear New() => new() { Kind = "sword", Material = "iron" }; var blade = New(); var bought = New(); own.Main = blade; own.Bag.Add(bought); one.Now.Made(blade); one.Now.Made(blade); Assert.Single(one.Record.Pieces);
        l.PlayMinutes += 3 * Day - 1; Assert.Empty(one.Now.Ages()); Assert.False(one.Now.Names(blade, "Old Faithful")); Assert.Equal(1, one.Now.Better(blade)); l.PlayMinutes += 1; Assert.Equal([blade], one.Now.Ages()); Assert.Empty(one.Now.Ages());
        Assert.False(one.Now.Names(blade, " ") || one.Now.Names(blade, new string('a', 25)) || one.Now.Names(bought, "Mine")); Assert.True(one.Now.Names(blade, " Old Faithful ")); Assert.Equal((1, "Old Faithful"), one.Now.Known(blade)); Assert.Equal(1.03, one.Now.Better(blade), 9); Assert.Equal(1, one.Now.Better(bought));
        l.PlayMinutes += 3 * Day; one.Now.Ages(); Assert.Equal(1.06, one.Now.Better(blade), 9); l.PlayMinutes += 30 * Day; one.Now.Ages(); Assert.Equal((3, 1.09), (one.Now.Known(blade).Level, Math.Round(one.Now.Better(blade), 9))); blade.Condition = 0; Assert.Equal(1, one.Now.Better(blade)); blade.Condition = 1;
        // Put away for a moment it is an ordinary piece again.
        own.Main = null; one.Now.Ages(); own.Main = blade; Assert.Equal((0, null), one.Now.Known(blade)); var other = Other(); other.Now.Made(blade); Assert.Empty(other.Record.Pieces);
    }
}
