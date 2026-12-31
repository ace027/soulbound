using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Everything a player can strike with besides a blade, and the birthrights: over a made-up network, and press by press.</summary>
public class SkillTests
{
    [Theory]
    [InlineData("ember_bolt", "ember_bolt")]
    [InlineData("tide_bolt", "tide_bolt")]
    [InlineData("held:ember_bolt", "ember_bolt", 2)]
    [InlineData("ember_touch", "ember_touch")]
    [InlineData("light_flare", "light_flare")]
    [InlineData("bow", "arrow")]
    [InlineData("only:blade_dance", "blade_dance")]
    [InlineData("blink", "")]
    [InlineData("swap", "")]
    [InlineData("anchor_point", "")]
    [InlineData("rewind", "")]
    [InlineData("duelists_call", "")]
    public void ItLandsAndNobodyIsPutBack(string also, string lands, int least = 5)
    {
        var table = new Table(Given.Stubborn, Given.Boar.On(Given.Map), Network.Usual, 2, also.Split('+')); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", 20 + i, false); table.Run(40);
        Assert.Equal(0, table.Different); Assert.All(table.Seats, s => { Assert.True(s.Hits.GetValueOrDefault(lands) >= least, $"{lands} landed {s.Hits.GetValueOrDefault(lands)} times"); Assert.Equal(1, s.PlacedBack); Assert.InRange(s.Refused, 0, 2); });   // everybody is placed once, at the start
    }

    /// <summary>Long enough for a known spell, and not so long that it is lost.</summary>
    private static double Woven => Given.Content.Config.Assumed.LiveCombat.CastSeconds + 0.1;

    /// <summary>One boar that rests, and players who are told what to press.</summary>
    private sealed class Hands
    {
        public readonly PlayedRegion Region; public readonly Beast Boar; public readonly Fighter[] Who; private readonly int[] _presses;
        public Hands(int players, float from, params string[] also) : this(players, from, 1, also) { }
        public Hands(int players, float from, int beasts, params string[] also)
        {
            Region = new PlayedRegion(Given.Content, (Given.Boar with { Count = beasts }).On(Given.Map), 1) { Also = also }; Boar = Region.Beasts[0]; _presses = new int[players];
            Who = [.. Enumerable.Range(0, players).Select(i => Region.Join($"P{i}", Region.NewLife("human"), Boar.At + new Vector2(i * 1.5f, -from)))];
        }
        public Input Press(Press what, int who = 0, byte other = Input.Nobody, string skill = "", Vector2 to = default) { Region.Step(); var p = new Input(++_presses[who], what, Region.Now, other, skill, to); var f = Who[who]; f.Hear(Region.Now, new Spot(Region.Now, what == Soulbound.Played.Press.Gift && to != default ? to : f.At, f.Yaw), f.Moved, [p]); return p; }
        /// <summary>Nobody moves, and the messages keep coming.</summary>
        public void Pass(double seconds, Func<bool>? until = null) { for (var end = Region.Now + seconds; Region.Now < end && until?.Invoke() != true;) { Region.Step(); foreach (var f in Who) f.Stands(Region.Now); } }
        public int Refused(Press what) => Region.RefusedPresses.GetValueOrDefault(what);
        /// <summary>The body stands somewhere else a moment later.</summary>
        public void Goes(Vector2 to, int who = 0) { Region.Step(); Who[who].Hear(Region.Now, new Spot(Region.Now, to, Who[who].Yaw), Who[who].Moved, []); Region.Step(); Who[who].Stands(Region.Now); }
    }

    [Fact]
    public void ASpellOnlyLeavesTheHandWhenItIsWoven()
    {
        var h = new Hands(1, 15, "ember_bolt"); var whole = h.Boar.Foe.Hp; h.Pass(0.2); h.Press(Press.Skill, skill: "ember_bolt"); h.Pass(0.1); Assert.Equal(Doing.Cast, h.Who[0].Doing); Assert.Equal("ember_bolt", h.Who[0].Skill);
        h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(0.2); Assert.Equal(1, h.Refused(Press.Loose)); Assert.True(h.Who[0].Fight.Casting); Assert.Equal(whole, h.Boar.Foe.Hp);
        h.Pass(0.2); var motes = h.Who[0].Life.Motes; h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(0.1); Assert.True(h.Who[0].Life.Motes < motes); Assert.Equal(whole, h.Boar.Foe.Hp);   // it flies first
        h.Pass(2); Assert.True(h.Boar.Foe.Hp < whole); Assert.Equal(1, h.Refused(Press.Loose)); var burning = h.Boar.Foe.Hp;
        h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(0.2); Assert.Equal(2, h.Refused(Press.Loose)); Assert.True(burning > 0);   // one spell, one bolt
    }

    [Fact]
    public void ABoltGoesTheWayItWasThrownAndEndsAtAWallThePlayerSaw()
    {
        foreach (var (way, wall, hits) in new[] { (new Vector2(0, 1), false, true), (new Vector2(0, -1), false, false) })
        {
            var h = new Hands(1, 15, "radiant_bolt"); var whole = h.Boar.Foe.Hp; h.Pass(0.2); h.Press(Press.Skill, skill: "radiant_bolt"); h.Pass(Woven); h.Press(Press.Loose, other: 0, to: way); h.Pass(2); Assert.Equal(hits, h.Boar.Foe.Hp < whole);
        }
    }

    [Fact]
    public void TheSpellsOfTwoPlayersReactWithEachOther()
    {
        var h = new Hands(2, 12, "ember_bolt", "tide_bolt"); h.Pass(0.2); var said = new List<(int Who, string What)>(); foreach (var (f, i) in h.Who.Select((f, i) => (f, i))) f.Fight.Reacted += (_, id) => said.Add((i, id));
        void Throws(int who, string spell) { var to = h.Boar.At - h.Who[who].At; h.Press(Press.Skill, who, skill: spell); h.Pass(Woven); h.Press(Press.Loose, who, other: 0, to: to / to.Length()); }
        Throws(0, "ember_bolt"); h.Pass(2, () => h.Boar.Foe.Marks?.Now(h.Region.Now) is not null); Assert.Equal("fire", h.Who[1].Fight.MarkOn(h.Boar.Foe)); Assert.Empty(said);   // the other one sees it as well
        Throws(1, "tide_bolt"); h.Pass(2, () => said.Count > 0); Assert.Equal((1, "steam"), Assert.Single(said)); Assert.Null(h.Boar.Foe.Marks!.Now(h.Region.Now)); Assert.DoesNotContain("burn", h.Boar.Foe.Ailing!.Running.Keys);
        Assert.Single(h.Who[1].Fight.Patches); h.Pass(5); Assert.Empty(h.Who[1].Fight.Patches);
    }

    [Fact]
    public void WhoeverAReactionReachesJoinsTheFight()
    {
        var h = new Hands(1, 12, beasts: 2, "ember_bolt", "gale_bolt"); var beside = h.Region.Beasts[1]; Keeps(); h.Pass(0.2); void Keeps() => beside.Mind.MoveTo(h.Region.Map.Land.On(h.Boar.At + new Vector2(3, 2)));
        void Throws(string spell) { h.Press(Press.Skill, skill: spell); h.Pass(Woven); h.Press(Press.Loose, other: 0, to: new(0, 1)); }
        Throws("ember_bolt"); h.Pass(2, () => h.Boar.Foe.Marks?.Now(h.Region.Now) is not null); Assert.False(beside.Angry); Throws("gale_bolt"); h.Pass(2, () => { Keeps(); return beside.Foe.Ailing?.Running.ContainsKey("burn") == true; });
        Assert.Contains("burn", beside.Foe.Ailing!.Running.Keys); h.Pass(0.2); Assert.True(beside.Angry); Assert.Same(h.Who[0], beside.Target);
    }

    [Fact]
    public void GrownSpellsReachMoreThanOne()
    {
        // A lance goes through the first and hits the second.
        var h = new Hands(1, 8, beasts: 2, "searing_lance"); var (near, far) = (h.Region.Beasts[0], h.Region.Beasts[1]); double[] Lost() => [.. h.Region.Beasts.Where(b => b.ForQuest is null).Select(b => b.Foe.MaxHp - b.Foe.Hp)]; Line(3); h.Pass(0.2);
        var told = new List<Event>(); h.Region.Told += (_, e) => told.Add(e); Throws("searing_lance"); h.Pass(1.5, () => Lost().All(x => x > 0)); Assert.All(Lost(), x => Assert.True(x > 0)); Assert.Equal([0, 1], told.Where(e => e.Kind == EventKind.Hit).Select(e => (int)e.Who)); h.Pass(0.6); Assert.Equal((true, true), (near.Angry, far.Angry));

        // A burst reaches the one beside, and the one who threw it is told of that too.
        h = new Hands(1, 8, beasts: 2, "flame_burst"); (near, far) = (h.Region.Beasts[0], h.Region.Beasts[1]); told.Clear(); h.Region.Told += (_, e) => told.Add(e); Line(2.5f); h.Pass(0.2); Throws("flame_burst"); h.Pass(1.5, () => Lost()[0] > 0);
        Assert.All(Lost(), x => Assert.True(x > 0)); var side = Assert.Single(told, e => e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Burst); Assert.Equal((1, "flame_burst"), (side.Who, side.Text)); h.Pass(0.6); Assert.Equal((true, true), (near.Angry, far.Angry));

        // Around the caster, and the picture says which spell it was.
        h = new Hands(1, 3, beasts: 2, "radiant_burst"); told.Clear(); h.Region.Told += (_, e) => told.Add(e); Line(1.5f); h.Pass(0.2); h.Press(Press.Skill, skill: "radiant_burst"); h.Pass(0.1); Assert.All(Lost(), x => Assert.True(x > 0)); Assert.Equal((Doing.Raise, "radiant_burst"), (h.Who[0].Doing, h.Who[0].Skill));
        Assert.Equal(2, told.Count(e => e.Kind == EventKind.Hit && e.Text == "radiant_burst")); Assert.All(h.Region.Beasts.Where(b => b.ForQuest is null), b => Assert.Contains("blind", b.Foe.Ailing!.Running.Keys));

        void Line(float gap) => h.Region.Beasts[1].Mind.MoveTo(h.Region.Map.Land.On(h.Region.Beasts[0].At + new Vector2(0, gap)));
        void Throws(string spell) { h.Press(Press.Skill, skill: spell); h.Pass(Woven); h.Press(Press.Loose, other: 0, to: new(0, 1)); }
    }

    [Fact]
    public void ATechniqueHitsEverybodyItReaches()
    {
        const string sweep = "tech:sweep:crush"; var h = new Hands(1, 1.9f, beasts: 3, sweep); var told = new List<Event>(); h.Region.Told += (_, e) => told.Add(e); double Lost(int i) => h.Region.Beasts[i].Foe.MaxHp - h.Region.Beasts[i].Foe.Hp;
        Put(1, new(1.5f, 0)); Put(2, new(0, -4.5f)); h.Pass(0.2); h.Who[0].Fight.FillWill(); h.Press(Press.Skill, other: 0, skill: sweep); h.Pass(0.1); Assert.Equal((Doing.Strike, sweep), (h.Who[0].Doing, h.Who[0].Skill)); h.Pass(1);
        Assert.True(Lost(0) > 0 && Lost(1) > 0); Assert.Equal(0, Lost(2)); var hits = told.Where(e => e.Kind == EventKind.Hit).ToList(); Assert.Equal([(0, 2f), (1, (float)Fighter.Also)], hits.Select(e => ((int)e.Who, e.B)).Order()); Assert.All(hits, e => Assert.Equal(2, (int)e.C & 2));   // both were thrown off balance

        // A flurry: one blow, and two more that find the same creature.
        const string flurry = "tech:flurry:swift"; h = new Hands(1, 1.9f, flurry); told.Clear(); h.Region.Told += (_, e) => told.Add(e); h.Pass(0.2); h.Who[0].Fight.FillWill(); h.Press(Press.Skill, other: 0, skill: flurry); h.Pass(1.2); Assert.Equal([2f, 3f, 3f], told.Where(e => e.Kind == EventKind.Hit).Select(e => e.B));
        void Put(int i, Vector2 beside) => h.Region.Beasts[i].Mind.MoveTo(h.Region.Map.Land.On(h.Boar.At + beside));
    }

    [Fact]
    public void AProjectionFliesByItselfAndALungeComesFromFartherAway()
    {
        const string wave = "tech:projection:sever", lunge = "tech:lunge:pierce", strike = "tech:strike:pierce";
        var h = new Hands(1, 8, "will-rank:3", wave); var whole = h.Boar.Foe.Hp; h.Pass(0.2); h.Who[0].Fight.FillWill(); h.Press(Press.Skill, other: 0, skill: wave); var from = h.Who[0].At; h.Pass(0.5); Assert.Equal(whole, h.Boar.Foe.Hp); h.Pass(1); Assert.True(h.Boar.Foe.Hp < whole); Assert.Equal(from, h.Who[0].At);
        foreach (var (skill, far, starts) in new[] { (lunge, 10f, true), (strike, 10f, false), (strike, 5f, true) })
        {
            h = new Hands(1, far, skill); h.Pass(0.2); h.Who[0].Fight.FillWill(); h.Press(Press.Skill, other: 0, skill: skill); h.Pass(0.1); Assert.Equal(starts ? 0 : 1, h.Refused(Press.Skill));
        }
    }

    [Fact]
    public void StancesAndASurgeAreSeenByBothPlayers()
    {
        const string cut = "tech:strike:sever";
        double Until(bool casts)
        {
            var k = new Hands(1, 1.9f, "will-rank:3", cut, WillPlaces.Imbue); k.Pass(0.2); var by = k.Who[0].Fight; by.Engage(k.Boar.Foe); by.FillWill(); k.Press(Press.Skill, skill: WillPlaces.Imbue); k.Pass(0.1); by.FillWill(); var hp = k.Boar.Foe.Hp; var from = k.Region.Now; k.Press(Press.Skill, other: 0, skill: cut); var soon = false; k.Pass(1, () => { k.Boar.Foe.Casting = casts; soon |= k.Who[0].Step == 1; return k.Boar.Foe.Hp < hp; }); Assert.Equal(casts, soon); return k.Region.Now - from;
        }
        Assert.InRange(Until(true), 0.25, 0.4); Assert.InRange(Until(false), 0.5, 0.7);
        const string stance = "tech:stance:steel"; var h = new Hands(2, 1.9f, "will-rank:3", stance, WillPlaces.Surge, WillPlaces.Imbue); h.Pass(0.2); var fight = h.Who[0].Fight; fight.Engage(h.Boar.Foe); fight.FillWill();
        h.Press(Press.Skill, skill: WillPlaces.Imbue); h.Pass(0.1); fight.FillWill(); h.Press(Press.Skill, skill: WillPlaces.Surge); h.Pass(0.1); fight.FillWill(); h.Press(Press.Skill, skill: stance); h.Pass(0.1); Assert.Equal(0, h.Refused(Press.Skill));
        var seen = Sight.Of(h.Region).Fighters[0]; Assert.Equal((true, true, stance), (seen.Surging, seen.Imbued, seen.Stance)); var own = Own.Of(h.Region, h.Who[0]); Assert.InRange(own.Surge, 5, 6); Assert.InRange(own.Imbued, 9, 10); Assert.Equal(stance, own.Stance);
        // It is the same after the way through a packet, and shows in the player's own game.
        (Sight Sight, Own Own, List<(int, Event)> Events) read = default; Assert.True(Packets.Read(Packets.State(1, Sight.Of(h.Region), own, [], out _), (_, r) => { r.ReadUInt32(); read = Packets.ReadState(r); })); Assert.True(read.Sight.Same(Sight.Of(h.Region))); Assert.Equal((own.Surge, own.Imbued, own.Stance), (read.Own.Surge, read.Own.Imbued, read.Own.Stance));
        var mirror = Link.Renew(Given.Content, h.Who[0].Life, null); string? stood = null; mirror.StanceChanged += id => stood = id; mirror.Show([h.Boar.Foe], fight.Within); Assert.True(mirror.Surging && mirror.WeaponImbued); Assert.Equal((stance, stance), (mirror.Stance, stood));
        h.Press(Press.Skill, skill: stance); h.Pass(0.1); Assert.Null(fight.Stance); mirror.Show([h.Boar.Foe], fight.Within); Assert.Null(mirror.Stance);
    }

    [Fact]
    public void ATrailLiesWhereThePlayerWentAndEverybodySeesIt()
    {
        var h = new Hands(2, 10, "ember_trail"); h.Pass(0.2); var whole = h.Boar.Foe.Hp; h.Press(Press.Skill, skill: "ember_trail"); h.Pass(0.1); var from = h.Who[0].At;
        for (var i = 1; i <= 12; i++) h.Goes(from + new Vector2(i * 0.4f, 0)); Assert.InRange(h.Who[0].Fight.Patches.Count, 3, 5); Assert.Empty(h.Who[1].Fight.Patches);
        Sight s = null!; Assert.True(Packets.Read(Packets.State(5, Sight.Of(h.Region), new Own(1, 1, 1, [1]), [], out _), (_, r) => { r.ReadUInt32(); s = Packets.ReadState(r).Sight; })); Assert.Equal(h.Who[0].Fight.Patches.Count, s.Patches.Length); Assert.All(s.Patches, p => Assert.Equal("ember_trail", Magic.Named(Given.Content, p.Reaction)));
        h.Boar.Mind.MoveTo(h.Region.Map.Land.On(from + new Vector2(1, 0.5f))); h.Pass(1.5, () => h.Boar.Foe.Hp < whole); Assert.True(h.Boar.Foe.Hp < whole); Assert.True(h.Boar.Angry); h.Pass(12); Assert.Empty(h.Who[0].Fight.Patches);
    }

    [Fact]
    public void ASpellInAWeaponCostsAChargeThenWaitsAndFillsUpAtTheShrine()
    {
        var h = new Hands(1, 10, "held:ember_bolt"); h.Pass(0.2); var me = h.Who[0]; var set = me.Life.Belongings!.Main!.In!.Weave!; var (whole, motes) = (h.Boar.Foe.Hp, me.Life.Motes); Assert.False(me.Life.Skills.ContainsKey("ember_bolt"));
        void Throws() { var to = h.Boar.At - me.At; h.Press(Press.Skill, skill: LiveCombat.MainCharge); h.Pass(Woven); h.Press(Press.Loose, other: 0, to: to / to.Length()); }
        Throws(); h.Pass(2, () => h.Boar.Foe.Hp < whole); Assert.True(h.Boar.Foe.Hp < whole); Assert.Equal(5, set.Charges, 6); Assert.True(me.Life.Motes >= motes);
        h.Press(Press.Skill, skill: LiveCombat.MainCharge); h.Pass(1); Assert.Equal(5, set.Charges, 6); Assert.InRange(me.Fight.ChargeWait, 20, 30); Assert.False(me.Fight.OnLeyline);
        var near = new Hands(1, 10, "held:ember_bolt"); var f = near.Region.Join("Near", near.Region.NewLife("human"), new Vector2(3, 0)); near.Region.Step(); f.Stands(near.Region.Now); near.Region.Step(); Assert.True(f.Fight.OnLeyline);
    }

    [Fact]
    public void ASteamCloudHidesEverybodyFromWhoeverIsInIt()
    {
        var h = new Hands(2, 12, "ember_bolt", "tide_bolt"); h.Pass(0.2); var steam = false; h.Region.Told += (_, e) => steam |= e.Kind == EventKind.Said && e.Text == "steam";
        void Throws(int who, string spell) { var to = h.Boar.At - h.Who[who].At; h.Press(Press.Skill, who, skill: spell); h.Pass(Woven); h.Press(Press.Loose, who, other: 0, to: to / to.Length()); }
        Throws(0, "ember_bolt"); h.Pass(2, () => h.Boar.Foe.Marks?.Now(h.Region.Now) is not null); Assert.True(h.Boar.Angry); Throws(1, "tide_bolt"); h.Pass(2, () => steam); Assert.True(steam);
        var from = h.Region.Now; Assert.All(h.Who, f => Assert.True(f.Fight.Blinded(h.Boar.Foe))); Assert.True(h.Boar.NextAttack > from + 1); var blows = h.Region.Journal.Lines.Count(l => l.What == What.Blow);
        h.Pass(8, () => h.Region.Now >= h.Boar.NextAttack - 0.1); Assert.Equal(blows, h.Region.Journal.Lines.Count(l => l.What == What.Blow)); h.Pass(8); Assert.All(h.Who, f => Assert.False(f.Fight.Blinded(h.Boar.Foe)));
    }

    /// <summary>What the other player's game is told: whose mark it is doesn't matter, and neither does whose cloud.</summary>
    [Fact]
    public void BothPlayersAreShownTheMarkTheReactionAndTheCloud()
    {
        var h = new Hands(2, 12, "ember_bolt", "tide_bolt"); h.Pass(0.2); var told = new List<(int Who, string What)>(); h.Region.Told += (f, e) => { if (e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Reaction) { Assert.Equal(0, e.Who); told.Add((f.Number, e.Text)); } };
        void Throws(int who, string spell) { var to = h.Boar.At - h.Who[who].At; h.Press(Press.Skill, who, skill: spell); h.Pass(Woven); h.Press(Press.Loose, who, other: 0, to: to / to.Length()); }
        var mirror = Link.Renew(Given.Content, h.Region.NewLife("human"), null); var foe = Combat.MakeFoe(Given.Content, h.Boar.Foe.Def, 1);
        void Look()
        {
            Sight s = null!; Assert.True(Packets.Read(Packets.State(5, Sight.Of(h.Region), new Own(1, 1, 1, [1]), [], out _), (_, r) => { r.ReadUInt32(); s = Packets.ReadState(r).Sight; })); Assert.True(s.Same(Sight.Of(h.Region)));
            var (aspect, left) = Magic.Read(s.Beasts[0].Aspect); mirror.Show(foe, aspect, left); mirror.Show(s.Patches.Select(p => (Magic.Named(Given.Content, p.Reaction)!, (double)p.X, (double)p.Y, (double)p.Z, p.Left / 10.0)));
        }
        Look(); Assert.Null(mirror.MarkOn(foe)); Throws(0, "ember_bolt"); h.Pass(2, () => h.Boar.Foe.Marks?.Now(h.Region.Now) is not null); Look(); Assert.Equal("fire", mirror.MarkOn(foe)); Assert.InRange(mirror.MarkLeft(foe), 0.9, 1); h.Pass(1); Look(); var later = mirror.MarkLeft(foe); Assert.InRange(later, 0.1, 0.9);
        Throws(1, "tide_bolt"); h.Pass(2, () => told.Count > 0); Assert.Equal([(0, "steam"), (1, "steam")], told.Order()); Look(); Assert.Null(mirror.MarkOn(foe)); var cloud = Assert.Single(mirror.Patches); Assert.Equal("steam", cloud.Reaction); Assert.True(Vector3.Distance(new((float)cloud.X, (float)cloud.Y, (float)cloud.Z), h.Boar.Feet) < 1.5f);
        h.Pass(1); mirror.Advance(1); Look(); Assert.Same(cloud, Assert.Single(mirror.Patches)); h.Pass(5); Look(); Assert.Empty(mirror.Patches);
    }

    [Fact]
    public void OneArrowForEachDrawOfTheBow()
    {
        var h = new Hands(1, 12, "bow"); var whole = h.Boar.Foe.Hp; h.Pass(0.2); h.Press(Press.Swing); h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(0.2); Assert.Equal(1, h.Refused(Press.Loose));
        h.Press(Press.Swing); h.Pass(2); h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(1); Assert.Equal(whole, h.Boar.Foe.Hp);   // let the string go too late, and the draw was for nothing
        h.Press(Press.Swing); h.Pass(0.35); for (var i = 0; i < 5; i++) h.Press(Press.Loose, other: 0, to: new(0, 1)); h.Pass(1.5); Assert.True(h.Boar.Foe.Hp < whole); var once = whole - h.Boar.Foe.Hp; Assert.InRange(once, 1, 40); Assert.True(h.Refused(Press.Loose) >= 6);
    }

    /// <summary>The arrows of a skill are the region's: it says when they land, and whoever is near sees them fly.</summary>
    [Fact]
    public void RapidFireSendsFiveArrowsAndTheArcherStays()
    {
        var h = new Hands(2, 12, "bow", "rapid_fire"); var whole = h.Boar.Foe.Hp = 4000; h.Pass(0.2); var told = new List<(Fighter To, Event E)>(); h.Region.Told += (f, e) => told.Add((f, e)); h.Who[0].Fight.FillWill(); var from = h.Who[0].At; h.Press(Press.Skill, other: 0, skill: "rapid_fire"); h.Pass(2);
        Assert.Equal(0, h.Refused(Press.Skill)); Assert.Equal(from, h.Who[0].At); Assert.True(h.Boar.Foe.Hp < whole); Assert.Equal(5, told.Count(x => x.To == h.Who[1] && x.E.Kind == EventKind.Loosed && x.E.Text.StartsWith("arrow"))); Assert.Equal(5, told.Count(x => x.To == h.Who[0] && x.E.Kind == EventKind.Hit && x.E.Text == "rapid_fire"));
        var sword = new Hands(1, 5, "rapid_fire"); sword.Pass(0.2); sword.Who[0].Fight.FillWill(); sword.Press(Press.Skill, other: 0, skill: "rapid_fire"); sword.Pass(0.1); Assert.Equal(1, sword.Refused(Press.Skill));
    }

    [Fact]
    public void AWarCryLiftsBothPlayersAndFrightensTheBoar()
    {
        var h = new Hands(2, 3, "war_cry"); foreach (var f in h.Who) f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Boar.Mind.Provoke(h.Who[0]); h.Pass(0.1); h.Press(Press.Skill, skill: "war_cry"); h.Pass(0.1);
        Assert.All(h.Who, f => Assert.InRange(f.Fight.CrySecondsLeft, 7.5, 8)); Assert.True(h.Boar.Foe.WarShakenUntil > h.Region.Now); Assert.True(h.Who[1].Fight.Flees(h.Boar.Foe)); var gap = Vector2.Distance(h.Boar.At, h.Who[0].At); h.Pass(1.5); Assert.True(Vector2.Distance(h.Boar.At, h.Who[0].At) > gap + 3);
    }

    [Fact]
    public void ATauntTurnsTheBoarForFourSecondsAndTeachesNobodyWhoOnlyShouts()
    {
        var h = new Hands(2, 3, "taunt"); foreach (var f in h.Who) f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Boar.Mind.Provoke(h.Who[1]); h.Pass(0.1); Assert.Equal(h.Who[1], h.Boar.Mind.Target); h.Press(Press.Skill, skill: "taunt"); h.Pass(0.2);
        Assert.Equal(0, h.Refused(Press.Skill)); Assert.Equal(h.Who[0], h.Boar.Mind.Target); Assert.True(h.Who[0].Fight.Taunts(h.Boar.Foe)); Assert.False(h.Who[1].Fight.Taunts(h.Boar.Foe)); Assert.Equal(0, h.Who[1].Fight.CrySecondsLeft);
        h.Boar.Foe.Hp = 4000; h.Boar.Mind.Dealt(h.Who[1], 100); h.Pass(3.5); Assert.Equal(h.Who[0], h.Boar.Mind.Target); h.Pass(4); Assert.False(h.Who[0].Fight.Taunts(h.Boar.Foe));
        h.Who[0].Do(() => h.Who[0].Fight.FillWill()); h.Press(Press.Skill, skill: "taunt"); h.Pass(0.1); Assert.Equal(1, h.Refused(Press.Skill));   // not again so soon
    }

    [Fact]
    public void AThrownThingIsLaidDownByTheRegionForWhoeverThrewIt()
    {
        var h = new Hands(2, 7); h.Boar.Foe.Hp = 4000; var f = h.Who[0]; f.Life.Belongings!.Goods["iron"] = 2; h.Pass(0.2); var told = new List<(Fighter To, Event E)>(); h.Region.Told += (to, e) => told.Add((to, e));
        h.Press(Press.Take, other: 0, skill: "iron", to: Input.Thrown); h.Pass(1.6); Assert.Equal(1, f.Life.Belongings.Goods["iron"]); Assert.True(h.Boar.Foe.Hp < 4000); var pile = Assert.Single(f.Holds.Piles); Assert.Equal(1, pile.What.Goods["iron"]); Assert.Empty(h.Who[1].Holds.Piles); Assert.InRange(System.Numerics.Vector3.Distance(pile.At, h.Boar.Feet), 0, 3);
        Assert.Single(told, x => x.To == h.Who[1] && x.E.Kind == EventKind.Loosed && x.E.Text.StartsWith("throwing")); Assert.Contains(told, x => x.To == f && x.E.Kind == EventKind.Pile); Assert.DoesNotContain(told, x => x.To == h.Who[1] && x.E.Kind == EventKind.Pile); Assert.Equal(1, f.Life.Counter(LiveCounters.ThingsThrown));
        h.Press(Press.Take, other: 0, skill: "steel", to: Input.Thrown); h.Pass(0.1); Assert.Equal(1, h.Refused(Press.Take)); h.Press(Press.Take, other: Input.Nobody, to: Input.Thrown); h.Pass(0.1); Assert.Null(f.Fight.ToThrow);   // nothing one doesn't carry, and off the belt again
    }

    [Fact]
    public void FortressKeepsTheFeetOnTheServerToo()
    {
        var h = new Hands(1, 3, "fortress"); var f = h.Who[0]; f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Pass(0.2); h.Press(Press.Skill, skill: "fortress"); h.Pass(0.2); Assert.True(f.Fight.Planted); var (from, moved) = (f.At, f.Moved); h.Pass(1); h.Goes(from + new Vector2(0, -5)); Assert.Equal(moved + 1, f.Moved); Assert.InRange(Vector2.Distance(from, f.At), 0, 1.5f);
        h.Press(Press.Jump); h.Pass(0.1); Assert.False(f.Fight.Planted);
    }

    [Fact]
    public void ABattleCryGivesHeartToWhoeverStandsNearAndIsSeenByEverybody()
    {
        var h = new Hands(3, 3); h.Goes(h.Boar.At + new Vector2(1.6f, -3), 1); var far = h.Region.Join("Far", h.Region.NewLife("human"), h.Boar.At + new Vector2(0, -60)); foreach (var f in h.Who) f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Boar.Mind.Provoke(h.Who[0]); h.Pass(0.1);
        h.Press(Press.Skill, skill: "battle_cry"); h.Pass(0.1); Assert.All(h.Who, f => Assert.True(f.Fight.CrySecondsLeft > 0)); Assert.Equal(0, far.Fight.CrySecondsLeft); Assert.True(h.Boar.Foe.ShakenUntil > h.Region.Now); Assert.True(Suffering.Read(Given.Content, Sight.Of(h.Region).Beasts[0].Ails).Shaken);
        var own = Own.Of(h.Region, h.Who[1]); Assert.True(own.Cry > 0);
        h.Pass(Given.Content.Config.Assumed.LiveCombat.BattleCryLastsSeconds); Assert.All(h.Who, f => Assert.Equal(0, f.Fight.CrySecondsLeft)); Assert.False(Suffering.Read(Given.Content, Sight.Of(h.Region).Beasts[0].Ails).Shaken);
    }

    [Theory]
    [InlineData("gust_step")]
    [InlineData("tactical_retreat")]
    public void ALeapCarriesAsFarAsItSaysAndNotTwice(string leap)
    {
        var h = new Hands(1, 14, leap); var f = h.Who[0]; f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Pass(0.2); var meters = (float)f.Fight.LeapMeters(leap); var from = f.At; var moved = f.Moved;
        h.Press(Press.Skill, skill: leap); h.Goes(from + new Vector2(0, -meters)); Assert.Equal(from + new Vector2(0, -meters), f.At); Assert.Equal(moved, f.Moved); Assert.Equal(Doing.Leap, f.Doing);
        h.Goes(f.At + new Vector2(0, -meters)); Assert.Equal(moved + 1, f.Moved);   // the same leap again
        h.Pass(3); h.Goes(f.At + new Vector2(0, -meters)); Assert.Equal(moved + 2, f.Moved);
    }

    [Fact]
    public void ABirthrightLeadsNoFartherThanItMay()
    {
        var h = new Hands(1, 17, "blink"); var f = h.Who[0]; h.Pass(0.2); var from = f.At; var may = (float)f.Fight.Value("metres");
        h.Press(Press.Gift, to: from + new Vector2(0, -may * 2)); h.Pass(0.1); Assert.Equal(from, f.At); Assert.Equal(1, h.Refused(Press.Gift));
        h.Press(Press.Gift, to: from + new Vector2(0, -may)); h.Pass(0.1); Assert.Equal(from + new Vector2(0, -may), f.At); h.Press(Press.Gift, to: from); h.Pass(0.1); Assert.Equal(2, h.Refused(Press.Gift));   // not twice in a row
        var s = new Hands(1, 5, "swap"); var boar = s.Boar.At; var mine = s.Who[0].At; s.Pass(0.1); boar = s.Boar.Where(s.Region.Now); s.Press(Press.Gift, other: 0, to: boar); s.Pass(0.05); Assert.True(Vector2.Distance(s.Who[0].At, boar) < 0.01f); Assert.True(Vector2.Distance(s.Boar.At, mine) < 1);
        var a = new Hands(1, 12, "anchor_point"); var start = a.Who[0].At; a.Pass(0.2); a.Press(Press.Gift); a.Pass(0.2); a.Goes(start + new Vector2(0, -0.4f)); a.Press(Press.Gift, to: start + new Vector2(5, 0)); a.Pass(0.1); Assert.Equal(1, a.Refused(Press.Gift)); a.Press(Press.Gift, to: start); a.Pass(0.1); Assert.Equal(start, a.Who[0].At);
    }

    /// <summary>A slow machine draws a long frame: the press and the ground walked after it come in one message.</summary>
    [Theory]
    [InlineData(2.0f, 0)]
    [InlineData(6.0f, 1)]
    public void AfterABirthrightALongFrameWalksOn(float on, int back)
    {
        var h = new Hands(1, 17, "blink"); var f = h.Who[0]; h.Pass(0.2); var to = f.At + new Vector2(0, -(float)f.Fight.Value("metres")); var moved = f.Moved; for (var i = 0; i < 4; i++) h.Region.Step();
        f.Hear(h.Region.Now, new Spot(h.Region.Now, to + new Vector2(0, -on), 0), f.Moved, [new Input(1, Press.Gift, h.Region.Now, To: to)]); h.Region.Step(); Assert.Equal(back, f.Moved - moved); Assert.Equal(0, h.Refused(Press.Gift));
    }

    /// <summary>Somebody else pushes the creature away in the middle of a strike, and the body goes after it.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void AStrikeGoesAfterACreatureThatIsPushedAway(int way, int back)
    {
        var h = new Hands(1, 5); var f = h.Who[0]; f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); h.Pass(0.2); var moved = f.Moved; h.Press(Press.Skill, other: 0, skill: "power_strike"); Assert.Equal(0, h.Refused(Press.Skill));
        h.Boar.Mind.MoveTo((h.Boar.At + new Vector2(0, 3)).Up()); for (var i = 0; i < 6; i++) { h.Region.Step(); f.Hear(h.Region.Now, new Spot(h.Region.Now, f.At + new Vector2(0, 1.05f * way), 0), f.Moved, []); }
        h.Region.Step(); if (back == 0) Assert.Equal(moved, f.Moved); else Assert.True(f.Moved > moved);
    }

    /// <summary>The creature has one timer, whoever strikes it. The server says of each strike whether it threw it.</summary>
    [Fact]
    public void TheFourthStrikeInARowNoLongerThrowsACreature()
    {
        var h = new Hands(2, 1.6f); h.Boar.Foe.Hp = 1e6; h.Pass(0.2); List<bool> threw = [];
        for (var i = 0; i < 5; i++)
        {
            var f = h.Who[i % 2]; f.Do(() => { f.Fight.Engage(h.Boar.Foe); f.Fight.FillWill(); }); f.Life.Hp = 1e6; h.Boar.Mind.MoveTo((f.At + new Vector2(0, 1.6f)).Up()); var before = h.Boar.Foe.Hp;
            h.Press(Press.Skill, who: i % 2, other: 0, skill: "power_strike"); h.Pass(1.1, () => h.Boar.Foe.Hp < before); Assert.True(h.Boar.Foe.Hp < before, $"strike {i}"); threw.Add(f.Fight.StrikeThrew > 0); h.Pass(1.1);
        }
        Assert.Equal([true, true, true, false, false], threw);
    }

    [Fact]
    public void APotionIsDrunkOnTheServer()
    {
        var h = new Hands(1, 17, "healing_draught"); var f = h.Who[0]; h.Pass(0.2); f.Life.Hp = 5; var had = f.Life.Belongings!.Goods["healing_draught"]; h.Press(Press.Take, skill: "healing_draught"); h.Pass(3); Assert.Equal(had - 1, f.Life.Belongings.Goods["healing_draught"]); Assert.True(f.Life.Hp > 20);
        h.Press(Press.Take, skill: "no_such_thing"); h.Pass(0.2); Assert.Equal(1, h.Refused(Press.Take));
    }

    [Fact]
    public void WhatAPlayerDoesForThemselvesHappensOnTheServer()
    {
        var h = new Hands(1, 17, "mend", "mana_shield", "shadow_meld"); var f = h.Who[0]; h.Pass(0.2); f.Life.Hp = 5; h.Press(Press.Skill, skill: "mend"); h.Pass(Woven); Assert.Equal(5, f.Life.Hp, 0); h.Press(Press.Loose); h.Pass(0.1); Assert.True(f.Life.Hp > 8, $"{f.Life.Hp}");
        f.Life.Motes = LifeEngine.Derive(f.Life).MaxMotes; f.Do(() => f.Fight.Engage(h.Boar.Foe)); f.Fight.FillWill(); h.Pass(1.5); h.Press(Press.Skill, skill: "mana_shield"); h.Pass(0.2); Assert.True(f.Fight.ShieldSecondsLeft > 0); Assert.Equal("mana_shield", f.Skill);
        Assert.False(h.Region.Night); h.Press(Press.Skill, skill: "shadow_meld"); h.Pass(1.5); Assert.Equal(1, h.Refused(Press.Skill)); Assert.False(f.Fight.Unseen);   // it is day
    }

    [Fact]
    public void WhatAPlayerSuffersTravelsWithThem()
    {
        var own = new Own(3, 1.5f, 1, [1, 2], 12, 0, 2.5f, 0, 60, 3, 4, [(2, 1.25f, -1), (5, 3, 0)]); var region = new PlayedRegion(Given.Content, Given.Map, 1); region.Join("One", region.NewLife("human")); region.Step();
        Assert.True(Packets.Read(Packets.State(5, Sight.Of(region), own, [], out _), (_, r) => { r.ReadUInt32(); var came = Packets.ReadState(r).Own; Assert.Equal(own.Ails!, came.Ails!); Assert.Equal(own.Fighting, came.Fighting); Assert.Equal(own with { Ails = null, Fighting = [] }, came with { Ails = null, Fighting = [] }); }));
        var effects = Given.Content.Config.Spec.Status.Effects.Keys.ToList(); Assert.True(effects.Count < 16); var some = new[] { effects[0], effects[^1] }; var (ails, shaken) = Suffering.Read(Given.Content, Suffering.Of(Given.Content, some, true)); Assert.Equal(some, ails); Assert.True(shaken);
    }

    /// <summary>Most of it is rare, so each part has a sign that says whether it comes. No two may have the same sign, and all may come at once.</summary>
    [Fact]
    public void EverythingRareAboutAPlayerTravelsAloneAndAllAtOnce()
    {
        var region = new PlayedRegion(Given.Content, Given.Map, 1); region.Join("One", region.NewLife("human")); region.Step(); var none = new Own(3, 1.5f, 1, [6, 200]); var sight = Sight.Of(region);
        byte[] Put(Own own) => Packets.State(5, sight, own, [], out _); Own Read(byte[] bytes) { var came = none; Assert.True(Packets.Read(bytes, (_, r) => { r.ReadUInt32(); came = Packets.ReadState(r).Own; })); return came; }
        Own[] parts = [none with { Cry = 1 }, none with { Shield = 2 }, none with { Ward = 3 }, none with { Borrowed = 4 }, none with { Answers = [5] }, none with { Courts = (2, 0.5f) }, none with { Mount = 6 }, none with { Surge = 7 }, none with { Imbued = 8 }, none with { Stance = "iron_stance" }, none with { After = [9, 201] }];
        var all = Read(Put(none with { Cry = 1, Shield = 2, Ward = 3, Borrowed = 4, Answers = [5], Courts = (2, 0.5f), Mount = 6, Surge = 7, Imbued = 8, Stance = "iron_stance", After = [9, 201] }));
        Assert.Equal((1f, 2f, 3f, 4f, 6f, 7f, 8f, "iron_stance"), (all.Cry, all.Shield, all.Ward, all.Borrowed, all.Mount, all.Surge, all.Imbued, all.Stance)); Assert.Equal([5], all.Answers); Assert.Equal([9, 201], all.After); Assert.Equal(((sbyte)2, 0.5f), all.Courts!.Value); Assert.Equal([6, 200], all.Fighting);
        foreach (var own in parts) { Assert.Equal(Put(own), Put(Read(Put(own)))); Assert.NotEqual(Put(none), Put(own)); }
    }

    [Fact]
    public void TheServerCountsTheSwingThePlayerSaw()
    {
        var h = new Hands(1, 17); h.Pass(0.2); h.Press(Press.Swing, other: 2); h.Pass(0.1); Assert.Equal(0, h.Who[0].Step);   // nobody begins with the last of a chain
        h.Pass(3); h.Press(Press.Swing, other: 0); h.Pass(0.1); h.Pass(0.7, () => h.Who[0].Fight.CurrentSwing is null); h.Press(Press.Swing, other: 1); h.Pass(0.1); Assert.Equal(1, h.Who[0].Step);
    }
}
