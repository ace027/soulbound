using System.Numerics;
using Soulbound.Accounts;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>The dungeon that everybody shares: its door, its walls, who lives there, the chest and the core.</summary>
public class DepthsTests
{
    private static ContentSet C => Given.Content;
    private static readonly Ruin Ruin = Map.Ruin;
    private static double Day => C.Config.Assumed.LiveWorld.DayMinutes * 60;

    private sealed class Below
    {
        public readonly PlayedRegion Region; public readonly List<Fighter> All = []; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly Dictionary<Fighter, int> _presses = [];
        public readonly List<string> PutBack = [];
        public Below(int players = 2, bool peaceful = false, Home[]? creatures = null)
        {
            Region = new PlayedRegion(C, Given.Whole with { Creatures = creatures ?? [], QuestFoes = [], Posts = [], Camps = peaceful ? [] : Given.Whole.Camps }, 1) { Age = 5.2 * Day }; Region.Told += (f, e) => { Heard.Add((f, e)); if (e.Kind == EventKind.Moved && e.Text != Depths.Door) PutBack.Add($"{f.Name} at {f.Feet}: {e.Text}"); };
            for (var i = 0; i < players; i++) All.Add(Region.Join($"P{i}", Region.NewLife("human"), Region.Map.Door is { } d ? new Vector2(d.X, d.Z) + new Vector2(0.4f * i, 0) : default));
            if (peaceful) foreach (var b in Region.Depths.Dwellers) Slay(b, null);
        }
        public void Pass(double seconds, Func<bool>? until = null) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;) { Region.Step(); foreach (var f in All) if (f.Here) f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, []); } }
        public void Press(int who, Delving what) { var f = All[who]; var n = _presses[f] = _presses.GetValueOrDefault(f) + 1; f.Hear(Region.Now, new Spot(Region.Now, f.At, f.Yaw), f.Moved, [new Input(n, Played.Press.Delve, Region.Now, (ushort)what)]); Pass(0.1); }
        public void Enter() { for (var i = 0; i < All.Count; i++) Press(i, Delving.Through); Assert.All(All, f => Assert.True(Map.Under(f.At))); }
        public void Put(int who, Vector3 at) { All[who].Led(at.Down(), 0, Depths.Door); Pass(0.1); }
        /// <summary>Walk as a game does it, through the halls.</summary>
        public bool Walk(int who, Vector3 to, double seconds = 30)
        {
            for (var end = Region.Now + seconds; Region.Now < end;)
            {
                var f = All[who]; var way = Ruin.Way(f.Feet, to).Down() - f.At; if (Vector2.Distance(f.At, to.Down()) < 0.3f) return true; Region.Step(); var step = Ruin.Fits(f.At + Flat.Unit(way) * Math.Min(way.Length(), Region.Map.Player.Run * 0.95f * (float)PlayedRegion.Seconds), 0.35f) - f.At;
                foreach (var o in All) o.Hear(Region.Now, new Spot(Region.Now, o == f ? f.At + step : o.At, Flat.YawTo(way)), o.Moved, []);
            }
            return false;
        }
        /// <summary>One of them strikes it down.</summary>
        public void Slay(Beast b, Fighter? by) { if (by is null) { b.Mind.Miss(false, 0); return; } by.Do(() => by.Fight.Engage(b.Foe)); by.Do(() => b.Foe.Hp = 0); Assert.False(b.Foe.Alive); }
        public Beast Of(Kind kind) => Region.Depths.Dwellers.First(b => b.Kind == kind);
        public DepthsNews Last(int who) => DepthsNews.Read(Heard.Last(h => h.To == All[who] && h.Heard.Kind == EventKind.Depths).Heard);
        public int Found(int who) => Heard.Count(h => h.To == All[who] && h.Heard.Kind == EventKind.Found);
        public int Shards => All.Sum(f => f.Life.Belongings!.Goods.GetValueOrDefault("shard"));
    }

    [Fact]
    public void ThroughTheDoorAndBack()
    {
        var t = new Below(peaceful: true); t.Enter(); Assert.All(t.All, f => Assert.InRange(f.Height, -70.3f, -69.7f)); Assert.All(t.All, f => Assert.True(f.Fight.Outside.Safe)); Assert.All(t.All, f => Assert.False(f.Fight.Sheltered)); Assert.All(t.All, f => Assert.True(f.Fight.Outside.Below));
        t.Press(0, Delving.Through); Assert.False(Map.Under(t.All[0].At)); Assert.InRange(Vector2.Distance(t.All[0].At, new(t.Region.Map.Door!.Value.X, t.Region.Map.Door.Value.Z)), 0.9f, 1.1f); Assert.True(Map.Under(t.All[1].At));
        Assert.True(t.Walk(1, Ruin.Middle(1))); t.Press(1, Delving.Through); Assert.True(Map.Under(t.All[1].At)); Assert.Empty(t.PutBack);   // the way out is only at the entrance
    }

    [Fact]
    public void NobodyFleesThroughTheDoorIntoTheDungeonButEverybodyMayFleeFromIt()
    {
        var t = new Below(1, creatures: [new("goblin_raider", Given.Whole.Door is { } d ? new Vector2(d.X, d.Z) + Flat.Facing(d.W) * 4 : default)]); t.Region.Beasts[0].Mind.Provoke(t.All[0]); t.Pass(4, () => t.All[0].Fight.InFight); Assert.True(t.All[0].Fight.InFight); t.Press(0, Delving.Through); Assert.False(Map.Under(t.All[0].At));
        t = new Below(1); t.Enter(); var r = t.Of(Kind.Raider); t.All[0].Do(() => t.All[0].Fight.Engage(r.Foe)); Assert.True(t.All[0].Fight.InFight); t.Press(0, Delving.Through); Assert.False(Map.Under(t.All[0].At));
    }

    [Fact]
    public void AnHonestWalkThroughEveryRoomIsNeverRefused()
    {
        var t = new Below(1, peaceful: true); t.Enter(); foreach (var room in new[] { 0, 1, 2, 1, 3, 4, 2, 3, 0 }) Assert.True(t.Walk(0, Ruin.Middle(room), 60), $"room {room}, at {t.All[0].At - Ruin.At(0, 0).Down()}"); Assert.Empty(t.PutBack);
    }

    [Fact]
    public void WallsStandWhereTheGameHasThem()
    {
        var land = Given.Whole.Land; (float Left, float Near, float Right, float Far)[] rooms = [(-8, 0, 8, 14), (-10, 20, 10, 38), (-32, 20, -16, 38), (16, 22, 30, 36), (-12, 44, 12, 68)]; var on = -69.7f; Vector3 At(float x, float z) => Ruin.At(x, z) with { Y = on };
        foreach (var (left, near, right, far) in rooms)
        {
            Assert.InRange(land.Under(At((left + right) / 2 + 3, near + 4)), -70.1f, -69.6f); var side = near + 3; var middle = left + 3;   // away from the halls, which open in the middle of a wall
            Assert.False(land.Passes(At(left + 1, side), At(left - 2, side), 1), $"left of {left}"); Assert.False(land.Passes(At(right - 1, side), At(right + 2, side), 1), $"right of {right}"); Assert.False(land.Passes(At(middle, near + 1), At(middle, near - 2), 1), $"before {near}"); Assert.False(land.Passes(At(middle, far - 1), At(middle, far + 2), 1), $"behind {far}");
        }
        foreach (var (from, to) in new[] { (At(0, 12), At(0, 22)), (At(-8, 29), At(-18, 29)), (At(8, 29), At(18, 29)), (At(0, 36), At(0, 46)) }) Assert.True(land.Passes(from, to, 1), $"{from} to {to}");
    }

    [Fact]
    public void ThoseWhoLiveThereComeThroughTheHallsAndStayBetweenTheWalls()
    {
        var t = new Below(1); t.Enter(); var f = t.All[0]; t.Put(0, Ruin.Middle(1)); var bandits = t.Region.Depths.Dwellers.Where(b => b.Kind == Kind.Bandit).ToList(); t.Pass(3, () => bandits.Exists(b => b.Angry)); Assert.Contains(bandits, b => b.Angry);
        t.Put(0, Ruin.At(0, 8)); var came = false; for (var i = 0; i < 400 && !came; i++) { f.Life.Hp = LifeEngine.Derive(f.Life).MaxHp; t.Pass(0.05); Assert.All(t.Region.Depths.Dwellers, b => Assert.True(Ruin.Holds(b.Feet), $"{b.Kind.Id} at {b.Feet - Ruin.At(0, 0)}")); came = bandits.Exists(b => Ruin.Room(b.Feet) == 0 && Vector2.Distance(b.At, f.At) < 3); }
        Assert.True(came); t.Press(0, Delving.Through); t.Pass(20); Assert.DoesNotContain(t.Region.Depths.Dwellers, b => b.Angry || !Map.Under(b.At));   // nobody comes out after them
    }

    [Fact]
    public void TheChestIsForEachOfThemOncePerDay()
    {
        var t = new Below(peaceful: true); t.Enter(); t.Region.Depths.Tell(t.All[0]); t.Region.Depths.Tell(t.All[1]); for (var i = 0; i < 2; i++) t.Put(i, Ruin.Chest + new Vector3(-1.2f, 0, 0.4f * i)); var coin = t.All.ConvertAll(f => f.Life.Belongings!.Coin);
        t.Press(0, Delving.Chest); Assert.True(t.All[0].Life.Belongings!.Coin > coin[0]); Assert.Equal(coin[1], t.All[1].Life.Belongings!.Coin); Assert.True(t.Last(0).Open); Assert.False(t.Last(1).Open);
        t.Press(0, Delving.Chest); Assert.Equal(1, t.Found(0)); t.Press(1, Delving.Chest); Assert.Equal(1, t.Found(1)); Assert.True(t.Last(1).Open);
        t.Region.Age += Day; t.Pass(0.1); Assert.False(t.Last(0).Open); t.Press(0, Delving.Chest); Assert.Equal(2, t.Found(0));
    }

    [Fact]
    public void ARoomFillsAgainTheNextDayAndNeverAroundSomebody()
    {
        var t = new Below(); t.Enter(); var room = t.Region.Depths.Dwellers.Where(b => b.Mind.Room == 0).ToList(); foreach (var b in room) t.Slay(b, t.All[0]); t.Pass(8); Assert.All(room, b => Assert.False(b.Foe.Alive));
        t.Region.Age += Day; t.Pass(1); Assert.All(room, b => Assert.False(b.Foe.Alive)); t.Press(0, Delving.Through); t.Pass(1); Assert.All(room, b => Assert.False(b.Foe.Alive));   // the other one is still there
        t.Press(1, Delving.Through); t.Pass(0.2); Assert.All(room, b => Assert.True(b.Foe.Alive)); Assert.All(room, b => Assert.InRange(b.Feet.Y, -70.2f, -69.6f));
    }

    [Fact]
    public void TheCoreBreaksOnceAndForEverybody()
    {
        var t = new Below(3); t.Enter(); var guard = t.Of(Kind.Guardian); foreach (var b in t.Region.Depths.Dwellers) if (b != guard) t.Slay(b, null); t.Put(0, Ruin.At(0, 53.2f)); t.Press(0, Delving.Core); Assert.False(t.Region.Depths.Dark);   // not past its guardian
        // Two of them beat it, and the third is only there.
        foreach (var f in t.All.Take(2)) { f.Do(() => f.Fight.Engage(guard.Foe)); f.Do(() => guard.Foe.Hp -= guard.Foe.MaxHp * 0.4); } t.Slay(guard, t.All[0]); t.Pass(6); t.Put(2, Ruin.At(1, 53.2f)); var had = t.All.ConvertAll(f => f.Life.Belongings!.Goods.GetValueOrDefault("shard"));
        t.Press(2, Delving.Core); Assert.True(t.Region.Depths.Dark); Assert.Equal(had.Sum() + C.Config.Spec.Items.DungeonLoot["shard"].CoreCrystals, t.Shards); Assert.Equal(had[2], t.All[2].Life.Belongings!.Goods.GetValueOrDefault("shard"));
        Assert.All(new[] { 0, 1, 2 }, i => Assert.Equal(Depths.DarkDays, t.Last(i).Days)); Assert.Equal(3, t.Heard.Count(h => h.Heard.Kind == EventKind.Depths && h.Heard.Who == 2)); var all = t.Shards; t.Press(0, Delving.Core); Assert.Equal(all, t.Shards);
        // Nothing fills again in the dark, and the lamps burn low.
        t.Pass(2); Assert.Equal(0, t.Region.Depths.Power); for (var i = 0; i < 3; i++) t.Put(i, Ruin.At(i, 2)); for (var i = 0; i < 3; i++) t.Press(i, Delving.Through); t.Region.Age += 3 * Day; t.Pass(1); Assert.All(t.Region.Depths.Dwellers, b => Assert.False(b.Foe.Alive));
    }

    [Fact]
    public void WhatBecameOfItIsKeptWhileNoServerRuns()
    {
        var t = new Below(1); t.Enter(); var now = new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc); foreach (var b in t.Region.Depths.Dwellers.Where(b => b.Mind.Room is 0 or 4)) t.Slay(b, t.All[0]); t.Put(0, Ruin.Chest + new Vector3(-1.2f, 0, 0)); t.Pass(6, () => !t.All[0].Fight.InFight); var taken = new List<TakenThing>(); t.Region.Took += (_, place, back) => taken.Add(new(place, now.AddSeconds(back)));
        var born = now.AddSeconds(-t.Region.Age - t.Region.Now); PlayedRegion Next(double later, IReadOnlyList<TakenThing> finds) { var r = new PlayedRegion(C, Given.Whole with { Creatures = [], QuestFoes = [] }, 1); r.Wake(new("w", 2, born, t.Region.Kept(now), finds), now.AddSeconds(later)); return r; }
        var soon = Next(20, []); Assert.Equal(t.Region.Depths.Dwellers.Select(b => b.Foe.Alive), soon.Depths.Dwellers.Select(b => b.Foe.Alive)); soon.Step(); Assert.Equal(t.Region.Depths.Dwellers.Select(b => b.Foe.Alive), soon.Depths.Dwellers.Select(b => b.Foe.Alive));
        var late = Next(Day, []); late.Step(); Assert.All(late.Depths.Dwellers, b => Assert.True(b.Foe.Alive)); Assert.False(late.Depths.Dark);
        t.Put(0, Ruin.At(0, 53.2f)); t.Press(0, Delving.Core); Assert.True(t.Region.Depths.Dark); Assert.Equal(["ruin:core"], taken.Select(x => x.Place)); var dark = Next(Day, taken); dark.Step(); Assert.True(dark.Depths.Dark); Assert.Equal(0, dark.Depths.Power); Assert.Contains(dark.Depths.Dwellers, b => !b.Foe.Alive);
        var sixth = Next(6.5 * 86400, taken); sixth.Step(); Assert.True(sixth.Depths.Dark); var grown = Next((Depths.DarkDays + 0.1) * 86400, taken); grown.Step(); Assert.False(grown.Depths.Dark); Assert.All(grown.Depths.Dwellers, b => Assert.True(b.Foe.Alive));
    }

    [Fact]
    public void TheMimicWakesWhenSomebodyReachesForIt()
    {
        var t = new Below(); t.Enter(); var m = t.Of(Kind.Mimic); t.Put(0, m.Feet + new Vector3(-1.6f, 0, 0)); t.Pass(1); Assert.False(m.Angry); t.Press(0, Delving.Mimic); Assert.True(m.Angry); t.Pass(0.2); Assert.Same(t.All[0], m.Target);
    }
}
