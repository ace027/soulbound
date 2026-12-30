using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The great ones of a whole world, with several players in their lairs.</summary>
public class LairTests
{
    private static readonly ContentSet C = Given.Content;
    /// <summary>Two worlds that have all of them between them.</summary>
    private sealed class Land(ulong seed) { public SeedLand Seed { get; } = new(C, seed); public Map Map => field ??= Given.Whole.In(Seed); public List<WorldGroup> Great => field ??= [.. new WorldLife(C, Seed.Earth).Groups.Where(g => C.Bosses.ById.ContainsKey(g.Creature))]; }
    private static readonly Land[] Lands = [new(7), new(10)];
    private static Land Of(string boss) => Lands.First(l => l.Great.Exists(g => g.Creature == boss));
    public static IEnumerable<object[]> Bosses => C.Bosses.ById.Keys.Select(b => new object[] { b });

    private sealed class Test
    {
        public Land Land { get; }
        public PlayedRegion Region { get; }
        public WorldGroup Group { get; }
        public Fighter Ada { get; }
        public Fighter Ben { get; }
        public Dictionary<Fighter, List<Event>> Told { get; } = [];
        public Test(string boss, float away = 6)
        {
            Land = Of(boss); Region = new(C, Land.Map, 1); Region.Told += (f, e) => (Told.TryGetValue(f, out var all) ? all : Told[f] = []).Add(e); Group = Land.Great.First(g => g.Creature == boss); Ada = Joins("Ada", new(away, 0)); Ben = Joins("Ben", new(-away, 2)); Run(1);
        }
        public Fighter Joins(string name, Vector2 off) { var life = Region.NewLife("human"); life.LifeLevel = Group.Level; life.Hp = LifeEngine.Derive(life).MaxHp; return Region.Join(name, life, Middle + off); }
        public Vector2 Middle => Land.Seed.Here(Group.X, Group.Z);
        public (Beast Boss, BossFight Fight) Lair => Region.Lairs.All.Single(l => l.Boss.Mind.Herd == Group.Number);
        public Beast Boss => Lair.Boss;
        public BossFight Fight => Lair.Fight;
        /// <summary>Everybody is as well as ever after each update, so that a fight goes on for as long as a test needs.</summary>
        public void Run(double seconds, Func<bool>? until = null, bool tended = true)
        {
            for (var i = 0; i < seconds / PlayedRegion.Seconds; i++) { Region.Step(); foreach (var f in Region.Fighters) { f.Stands(Region.Now); if (tended && !f.Fight.Fallen) f.Life.Hp = f.Most(); } if (until?.Invoke() == true) return; }
        }
        public void Angers() { Boss.Mind.Provoke(Ada); Run(0.2); }
        public void Falls(Beast b, params Fighter[] by) { foreach (var f in by) Region.Hurts(f, b, b.Foe.MaxHp / by.Length / 2); b.Foe.Hp = 1; Region.Hurts(by[^1], b, 1); }
    }

    [Theory, MemberData(nameof(Bosses))]
    public void EveryoneHearsTheSameOfAWholeFight(string boss)
    {
        var t = new Test(boss); var (body, fight) = t.Lair; Assert.Equal(t.Group.Level, body.Foe.Level); Assert.False(fight.Fighting); t.Angers(); Assert.True(fight.Fighting);
        var seen = new Watcher(body); var marks = 0; var most = 0; var parts = new HashSet<int>(); var hit = 0;
        for (var third = 0; third < 3; third++)
        {
            body.Foe.Hp = body.Foe.MaxHp * (0.95 - third * 0.33);
            t.Run(45, () =>
            {
                foreach (var (b, how) in t.Region.Lairs.Look(t.Ada))
                {
                    var packet = Packets.Lair(7, t.Region.Steps, b, fight.Def, how); most = Math.Max(most, packet.Length); Assert.InRange(packet.Length, 1, Packets.MostBytes); (int Boss, LairSeen How)? read = null;
                    Assert.True(Packets.Read(packet, (kind, r) => { Assert.Equal(PacketKind.Lair, kind); Assert.Equal(7u, r.ReadUInt32()); Assert.Equal(t.Region.Steps, r.ReadInt32()); read = LairPacket.Read(r, t.Region.Now, (_, _) => fight.Def); }));
                    seen.Fight.Hears(read!.Value.How, t.Region.Now); parts.Add(seen.Fight.Part); marks = Math.Max(marks, seen.Fight.Marks.Count);
                    Assert.Equal(fight.Marks.Count, seen.Fight.Marks.Count); Assert.Equal(fight.Dark, seen.Fight.Dark); Assert.Equal(fight.Fighting, seen.Fight.Fighting); Assert.Equal(fight.OpenEdge, seen.Fight.OpenEdge); Assert.Equal(fight.Things.Count(x => !x.Gone && (x.Foe is null || x.Foe.Alive)), seen.Fight.Things.Count + fight.Things.Count(x => !x.Gone && x.Foe is { Alive: true } && !t.Region.Beasts.Exists(o => o.Foe == x.Foe && !o.Absent)));
                    foreach (var k in fight.Marks) Assert.Contains(seen.Fight.Marks, s => s.Move == k.Move && (k.Whole || s.Shape == k.Shape) && Space.Distance(Space.Flat(s.At), Space.Flat(k.At)) < 0.03f && Math.Abs(s.LandsIn - Math.Max(0, k.LandsIn)) < 0.01 && Math.Abs(s.ShowsIn - Math.Max(0, k.ShowsIn)) < 0.01 && s.Whole == k.Whole && s.Safe.Count == k.Safe.Count && s.False == k.False && (k.Whole || s.Length == k.Length));
                }
                return false;
            });
        }
        foreach (var f in (Fighter[])[t.Ada, t.Ben]) { hit += t.Told[f].Count(e => e.Kind == EventKind.Blow && e.Who == body.Number); Assert.Contains(t.Told[f], e => e.Kind == EventKind.Lair && e.Text == "part"); }
        Assert.True(parts.SetEquals([1, 2, 3]), $"parts {string.Join(" ", parts)}, now {fight.Part}, health {body.Foe.Hp / body.Foe.MaxHp:0.00}, fighting {fight.Fighting}, open {fight.OpenFor}, marks {string.Join(" ", fight.Marks.Select(k => k.Move.Id))}, away {body.Foe.OutOfReach} {body.Foe.Aloft}, {body.Mood}, standing {fight.Standing.Count}, {t.Ada.Fight.Fallen} {t.Ben.Fight.Fallen}, {Vector2.Distance(t.Ada.At, t.Middle):0.0} m"); Assert.True(marks > 0, $"no marks, {fight.Time:0} s, {body.Mood}, {fight.Standing.Count}, target {fight.Target}, mind {body.At - t.Middle}"); Assert.True(hit > 3, $"{hit} blows"); Assert.Equal(0, t.Region.RefusedSteps); Assert.True(most > 40, $"{most}");
        t.Falls(body, t.Ada, t.Ben); t.Run(10); Assert.False(fight.Fighting); Assert.DoesNotContain(t.Region.Beasts, b => !b.Absent && b.Came?.What is Errand.Helps or Errand.Thing && b.Foe.Alive);
    }

    /// <summary>A lair in the game of a player, without anything to see.</summary>
    private sealed class Watcher : ILair
    {
        public Watcher(Beast boss) { Around = boss.Region.Ground; Middle = boss.Mind.Home; var mind = new Mind(boss.Kind, Around, new Body(), Middle, 0, 1); mind.Becomes(new Foe { Def = boss.Foe.Def, Level = boss.Foe.Level, Lf = boss.Foe.Lf, Hp = boss.Foe.Hp, MaxHp = boss.Foe.MaxHp }); Fight = new SeenFight(mind, C.Bosses.ById[boss.Kind.Id], this); }
        public Around Around { get; }
        public Vector3 Middle { get; }
        public SeenFight Fight { get; }
        private sealed class Body : IBody { public Vector3 At { get; set; } public float Yaw { get; set; } public bool Shown { get; set; } }
    }

    [Fact]
    public void BothArePaidOnceForAllAndItStaysAwayAsLongAsForOne()
    {
        var t = new Test("bone_regent"); t.Angers(); var coin = (t.Ada.Life.Belongings!.Coin, t.Ben.Life.Belongings!.Coin); var body = t.Boss; t.Falls(body, t.Ada, t.Ben); t.Run(3);
        Assert.All((Fighter[])[t.Ada, t.Ben], f => Assert.Contains(t.Told[f], e => e.Kind == EventKind.Paid)); Assert.True(t.Ada.Life.Belongings.Coin > coin.Item1 && t.Ben.Life.Belongings.Coin > coin.Item2); Assert.True(Math.Abs(t.Ada.Life.Belongings.Coin - coin.Item1 - (t.Ben.Life.Belongings.Coin - coin.Item2)) <= 1);
        t.Run(8); Assert.Empty(t.Region.Lairs.All); for (var i = 0; i < 6; i++) t.Joins($"P{i}", new(80 + i, 0)); foreach (var f in t.Region.Fighters) f.Led(t.Middle + new Vector2(90, 0), 0);
        var days = WorldLife.ReturnsAfterMinutes(C, "bone_regent") * 60; Assert.Equal(24 * 3600, days, 60.0); t.Region.Age += days - 60; t.Run(2); Assert.Empty(t.Region.Lairs.All); t.Region.Age += 120; t.Run(2); Assert.Single(t.Region.Lairs.All);
    }

    [Fact]
    public void WhoClearsItsHelpersDoesTheirPart()
    {
        var t = new Test("bone_regent"); t.Angers(); t.Run(60, () => t.Fight.Helpers.Count > 1); var helper = t.Region.Beasts.First(b => b.Came?.What == Errand.Helps && !b.Absent); Assert.Same(t.Boss.Foe, helper.Foe.CalledBy); var coin = t.Ben.Life.Belongings!.Coin;
        helper.Foe.Hp = t.Boss.Foe.MaxHp; t.Region.Hurts(t.Ben, helper, t.Boss.Foe.MaxHp * 0.6); helper.Foe.Hp = 0; t.Region.Hurts(t.Ben, helper, 1); t.Run(1); Assert.Equal(coin, t.Ben.Life.Belongings.Coin);
        var body = t.Boss; body.Foe.Hp = 1; t.Region.Hurts(t.Ada, body, body.Foe.MaxHp * 0.5); t.Run(1); Assert.True(t.Ben.Life.Belongings.Coin > coin);
    }

    [Fact]
    public void WhatCanBeBrokenHasABodyForEverybody()
    {
        var t = new Test("bone_regent"); t.Angers(); t.Boss.Foe.Hp = t.Boss.Foe.MaxHp * 0.6; t.Run(30, () => t.Region.Beasts.Exists(b => b.Came?.What == Errand.Thing)); var chest = t.Region.Beasts.Single(b => b.Came?.What == Errand.Thing);
        var (kind, foe) = chest.Came!.Belongs(C, chest.Kind.Id, t.Boss.Foe)!.Value; Assert.Equal(("chest", chest.Foe.MaxHp, chest.Foe.Armor, chest.Foe.Level), (foe.Def.Id, foe.MaxHp, foe.Armor, foe.Level)); Assert.Equal(chest.Kind.Bulk, kind.Bulk); Assert.Same(t.Boss.Foe, foe.CalledBy);
        Assert.Equal(0, t.Fight.OpenFor); t.Region.Hurts(t.Ben, chest, chest.Foe.Hp); t.Run(0.2); Assert.True(t.Fight.OpenFor > 5, $"{t.Fight.OpenFor} {t.Fight.Fighting} {t.Fight.Part} {t.Fight.Time} {chest.Foe.Hp} {chest.Mood} {t.Fight.Standing.Count} {t.Boss.Mood}"); Assert.Contains(t.Told[t.Ada], e => e.Kind == EventKind.Lair && e.Text == "open"); t.Run(5); Assert.True(chest.Absent);
    }

    /// <summary>The mark comes down at one moment. What a player did until then counts, even if the server only hears of it a little later.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void WhoLeftTheMarkInTimeIsNotStruck(bool leaves)
    {
        var t = new Test("storm_king", 14); t.Angers(); t.Ben.Led(t.Ada.At + new Vector2(200, 0), 0); BossMark? mark = null; t.Run(60, () => (mark = t.Fight.Marks.Find(k => k.Under == t.Ada && k.Shown && k.LandsIn < 0.35f)) is not null); Assert.NotNull(mark);
        var from = t.Ada.At; var out1 = Vector2.Normalize(from - mark.At.Down() is { } off && off.Length() > 0.01f ? off : Vector2.UnitX); var lands = t.Region.Now + mark.LandsIn; var before = t.Told[t.Ada].Count(e => e.Kind == EventKind.Blow); var speed = 8f; Vector2 At(double when) => from + out1 * (leaves ? (float)Math.Max(0, when - (lands - 0.32)) * speed : 0);
        // The messages take 120 ms.
        while (t.Region.Now < lands + 0.5) { t.Region.Step(); var said = t.Region.Now - 0.12; t.Ada.Hear(t.Region.Now, new Spot(said, At(Math.Min(said, lands + 0.1)), 0), t.Ada.Moved, []); }
        var struck = t.Told[t.Ada].Count(e => e.Kind == EventKind.Blow) > before; if (leaves) Assert.True(!struck || Vector2.Distance(At(lands), mark.At.Down()) < mark.Length, "struck outside of it"); else Assert.True(struck);
    }

    [Fact]
    public void AThrownBodyMayGoWhereItWasThrown()
    {
        var t = new Test("storm_king"); var from = t.Ada.At; t.Run(1); ((IRival)t.Ada).Thrown(new Vector3(6, 0, 0)); var e = t.Told[t.Ada].Last(x => x.Kind == EventKind.Thrown); Assert.Equal((6, 0), (e.A, e.B)); var speed = MathF.Sqrt(2 * 14 * 6);
        for (var age = 0.05f; age < 1; age += 0.05f) { t.Region.Step(); var gone = MathF.Min(speed * age - 7 * age * age, 6); if (speed - 14 * age < 0) gone = 6; t.Ada.Hear(t.Region.Now, new Spot(t.Region.Now, from + new Vector2(gone, 0), 0), t.Ada.Moved, []); }
        Assert.Equal(0, t.Region.RefusedSteps); Assert.Equal(6, Vector2.Distance(from, t.Ada.At), 1.0);
    }

    [Fact]
    public void ItIsWholeAgainOnceEverybodyHasLeft()
    {
        var t = new Test("riftborn"); t.Angers(); t.Region.Hurts(t.Ada, t.Boss, t.Boss.Foe.MaxHp * 0.4); t.Run(20); var middle = t.Middle; t.Ada.Led(middle + new Vector2(100, 0), 0); t.Run(35); Assert.True(t.Fight.Fighting);   // Ben is still there
        t.Ben.Led(middle + new Vector2(100, 3), 0); t.Run(C.Bosses.Rules.EmptySeconds + C.Bosses.Rules.WholeSeconds + 3); Assert.False(t.Fight.Fighting); Assert.Equal(t.Boss.Foe.MaxHp, t.Boss.Foe.Hp);
    }

    [Fact]
    public void OneThatIsBackSoonerThanItPaysIsKnownAfterTheServerStops()
    {
        var t = new Test("old_dragon"); var sleeper = t.Group; Assert.True(WorldLife.PaysAgainAfterMinutes(C, sleeper.Creature) > 0); t.Angers(); t.Falls(t.Boss, t.Ada); t.Run(1); var now = DateTime.UtcNow; var kept = t.Region.Kept(now);
        var again = new PlayedRegion(C, t.Land.Map, 1) { Age = t.Region.Age + t.Region.Now }; Worlds.Read(again, kept, now); again.Age += WorldLife.ReturnsAfterMinutes(C, sleeper.Creature) * 60 + 5; var who = again.Join("Cleo", again.NewLife("human"), t.Middle + new Vector2(90, 0)); for (var i = 0; i < 40; i++) { again.Step(); who.Stands(again.Now); }
        Assert.True(again.Lairs.All.Single().Boss.Foe.Spent);
    }
}
