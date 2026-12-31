using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Attacks on the people of a town that several players see, the guards who come for it, and the dead who are dead for all of them.</summary>
public class AssaultTests
{
    private static ContentSet C => Given.Content;
    private const string Crown = "the_crown", Smith = "bertram_oake", Captain = "wenna_straik";
    private static PersonDef Who(string id) => C.People.ById[id];

    /// <summary>Players in the town by day, beside somebody.</summary>
    private sealed class Town
    {
        public readonly PlayedRegion Region; public readonly List<Fighter> All = []; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly Dictionary<Fighter, (int Number, float Yaw)> _hands = [];
        public Town(string beside, int players = 2, double standing = 20, Action<LifeState>? with = null)
        {
            Region = new PlayedRegion(C, Given.Map with { Creatures = [], Camps = [], Posts = [] }, 1); var w = C.Config.Assumed.LiveWorld; Region.Age = (9 * WorldClock.Hours + 11 - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60; Region.Told += (f, e) => Heard.Add((f, e));
            for (var i = 0; i < players; i++) { var life = Region.NewLife("human"); life.Standings[Crown].Now = standing; with?.Invoke(life); Comes($"P{i}", life, beside, i); }
        }
        public Fighter Comes(string name, LifeState life, string beside, int i = 0) { life.BornClockMinutes = -1e5; var f = Region.Join(name, life, Beside(beside, i)); All.Add(f); return f; }
        /// <summary>Free ground a step away from them.</summary>
        public Vector2 Beside(string id, int i = 0) { var at = Region.Folk.At(Who(id))!.Value.Down(); for (var a = i * 0.9f; ; a += 0.3f) if (at + Flat.Facing(a) * 1.4f is var p && Region.Map.Free(p, 0.35f)) return p; }
        public void Pass(double seconds, Func<bool>? until = null, params int[] strike)
        {
            for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;)
            {
                Region.Step();
                for (var i = 0; i < All.Count; i++)
                {
                    var f = All[i]; if (f.Gone) continue; var (number, yaw) = _hands.GetValueOrDefault(f); var presses = new List<Input>();
                    if (strike.Contains(i) && f.Fight.CurrentSwing is null && Region.Assaults.InFights.Keys.Where(b => b.Solid && Vector2.Distance(b.At, f.At) < 2.4f).MinBy(b => Vector2.Distance(b.At, f.At)) is { } b) { yaw = Flat.YawTo(b.At - f.At); presses.Add(new Input(++number, Press.Swing, Region.Now, 0)); }
                    _hands[f] = (number, yaw); f.Hear(Region.Now, new Spot(Region.Now, f.At, yaw), f.Moved, [.. presses]);
                }
            }
        }
        public bool Attack(int who, string id) => Region.Folk.Do(All[who], new Say(SayKind.Attack, id)).Done;
        public Beast? Body(string id) => Region.Assaults.InFights.FirstOrDefault(t => t.Value.Id == id).Key;
        public List<Event> News(int who, AssaultNews what) => [.. Heard.Where(h => h.To == All[who] && h.Heard.Kind == EventKind.Assault && h.Heard.Who == (int)what).Select(h => h.Heard)];
        /// <summary>So many blows that land, one after the other.</summary>
        public void Hit(int who, string id, int times = 1) { var (f, b) = (All[who], Body(id)!); for (var n = 0; n < times && b.Foe.Alive;) { var hp = b.Foe.Hp; f.Do(() => { if (f.Fight.StartSwing() is not null) f.Fight.SwingLands(b.Foe); }); if (b.Foe.Hp < hp) { n++; b.Hurt(f, f.At, 0); } Region.Step(); Heal(); } }
        public void Kill(int who, string id) { Body(id)!.Foe.Hp = 1; Hit(who, id); Region.Step(); }
        public void Heal() { foreach (var f in All) if (!f.Fight.Fallen) f.Life.Hp = f.Most(); }
        public void AllHeal(double seconds, Func<bool>? until = null, params int[] strike) { for (var i = 0; i < seconds * 2 && until?.Invoke() != true; i++) { Pass(0.5, until, strike); Heal(); } }
    }

    [Fact]
    public void WhoCannotFightRunsToAGuardAndThenGoesBackToTheirDay()
    {
        var t = new Town(Smith); var day = t.Region.Folk.At(Who(Smith))!.Value; Assert.True(t.Attack(0, Smith)); var body = t.Body(Smith)!; Assert.Equal((Errand.Person, Smith, 0f), (body.Came!.What, body.Came.Mark, t.News(0, AssaultNews.Begins).Single().A)); Assert.Null(t.Region.Folk.At(Who(Smith)));
        Assert.False(t.Attack(1, Smith)); Assert.True(t.All[0].Fight.Concerns(body.Foe)); Assert.False(t.All[1].Fight.Concerns(body.Foe));
        t.Hit(0, Smith); t.Pass(60, () => t.Body(Smith) is null); Assert.Null(t.Body(Smith)); Assert.Contains(t.Region.Assaults.OnFoot, a => a.Who.Id == Smith && a.After is null);
        Assert.Contains(t.All[0].Life.Wrongs, w => w.Person == Smith); Assert.Empty(t.All[1].Life.Wrongs); t.Pass(0.5); Assert.False(t.All[0].Fight.InFight);
        t.Pass(120, () => t.Region.Assaults.On(Smith) is null); Assert.Null(t.Region.Assaults.On(Smith)); Assert.InRange(Vector3.Distance(day, t.Region.Folk.At(Who(Smith))!.Value), 0, 3);
    }

    [Fact]
    public void AFightTheTownSeesBringsTheGuardsForOnePlayerOnly()
    {
        var t = new Town(Captain); Assert.True(t.Attack(0, Captain)); Assert.Equal(1f, t.News(0, AssaultNews.Begins).Single().A); var body = t.Body(Captain)!; t.Hit(0, Captain, 2); Assert.True(t.All[0].Fight.Alarmed);
        t.AllHeal(20, () => t.Region.Assaults.InFights.Count > 1); Assert.True(t.Region.Assaults.InFights.Count > 1); Assert.Single(t.News(0, AssaultNews.Alarm)); Assert.False(t.All[1].Fight.Alarmed); Assert.All(t.Region.Assaults.InFights.Keys, b => { Assert.False(b.Mind.HostileTo(t.All[1])); Assert.NotEqual(t.All[1], b.Target); });
        Assert.False(Reputation.TownOpen(t.All[0].Life)); Assert.True(Reputation.TownOpen(t.All[1].Life));
        t.All[0].Led(new(-60, 0), 0); t.AllHeal(20, () => !t.All[0].Fight.Alarmed); Assert.False(t.All[0].Fight.Alarmed); Assert.Single(t.News(0, AssaultNews.Calm)); t.Pass(2); Assert.Empty(t.Region.Assaults.InFights);
        t.Pass(240, () => t.Region.Assaults.OnFoot.Count == 0); Assert.Empty(t.Region.Assaults.OnFoot);
    }

    [Fact]
    public void WhoeverHelpsIsWarnedAndThenAnAttackerToo()
    {
        var t = new Town(Captain); t.Attack(0, Captain); t.Hit(0, Captain); var crown = t.All[1].Life.Standings[Crown]; var had = crown.Now;
        t.AllHeal(20, () => t.Heard.Exists(h => h.To == t.All[1] && h.Heard.Kind == EventKind.Warned), 1); Assert.Equal(had, crown.Now); Assert.Empty(t.All[1].Fight.Shared!.After);
        t.AllHeal(20, () => t.All[1].Fight.Alarmed, 1); Assert.True(t.All[1].Fight.Alarmed); Assert.True(crown.Now < had); Assert.Contains(t.All[1].Life.Wrongs, w => w.Person == Captain);
    }

    [Fact]
    public void TheDeadAreDeadForEverybodyAndTheSameOneFollows()
    {
        var t = new Town(Smith, 3, with: l => l.Quests.Board.Clear()); t.Attack(0, Smith); var body = t.Body(Smith)!; t.All[1].Fight.Shared!.After.Add(body.Foe); t.Hit(1, Smith); var cruel = t.All.Select(f => f.Life.Cruelty).ToList(); t.Kill(0, Smith); t.Region.Step();
        Assert.All(t.All, f => Assert.False(Losses.Lives(f.Life, Smith))); Assert.Equal([true, true, false], t.All.Select(f => f.Life.Dead[Smith].Mine)); Assert.Single(t.All.Select(f => (f.Life.Dead[Smith].Follower, f.Life.Dead[Smith].Followed)).Distinct());
        Assert.Equal([true, true, false], t.All.Zip(cruel).Select(x => x.First.Life.Cruelty > x.Second)); Assert.Equal([1f, 1f, 0f], Enumerable.Range(0, 3).Select(i => t.News(i, AssaultNews.Killed).Single().A)); Assert.True(t.All[1].Fight.Alarmed); Assert.False(t.All[2].Fight.Alarmed);
        // Somebody who comes later finds them dead too, and so does whoever begins a new life here.
        var late = t.Comes("late", t.Region.NewLife("human"), Captain, 3); Assert.False(Losses.Lives(late.Life, Smith)); Assert.False(late.Life.Dead[Smith].Mine); Assert.False(t.Region.Assaults.Lives(Smith)); Assert.Null(t.Region.Folk.Do(late, new(SayKind.Attack, Smith)).Trait);
        // The world remembers it, whether a server runs or not.
        var again = new PlayedRegion(C, t.Region.Map, 1) { Age = t.Region.Age + t.Region.Now }; Worlds.Read(again, Worlds.Write(t.Region, DateTime.UnixEpoch), DateTime.UnixEpoch); Assert.False(again.Assaults.Lives(Smith)); var other = again.Join("other", again.NewLife("human")); Assert.Equal(t.All[0].Life.Dead[Smith].Follower, other.Life.Dead[Smith].Follower);
        again.Age += (C.Factions.Rules.Attacks.NewcomerDays + 0.1) * C.Config.Spec.Time.InGameDayRealMinutes * 60; Assert.True(again.Assaults.Lives(Smith)); var after = again.Join("after", again.NewLife("human")); Assert.True(Losses.Lives(after.Life, Smith)); Assert.True(People.Now(after.Life, Smith).Came > 0);
    }

    [Fact]
    public void WhoeverHadStruckThemHasBrokenTheOathNotToKill()
    {
        var t = new Town(Smith, 3, with: l => Assert.Equal(OathRefusal.None, l.Vows.Swear("gentle_path", true))); t.Attack(0, Smith); t.All[1].Fight.Shared!.After.Add(t.Body(Smith)!.Foe); t.Hit(1, Smith); t.Hit(0, Smith); Assert.All(t.All, f => Assert.True(f.Life.Vows.Any));
        t.Kill(0, Smith); t.Region.Step(); Assert.Equal([true, true, false], t.All.Select(f => f.Life.Oathbreaker)); Assert.Equal([true, true, false], t.All.Select(f => t.Heard.Exists(h => h.To == f && h.Heard.Kind == EventKind.Said && h.Heard.Text.Contains("gentle_path"))));
    }

    [Fact]
    public void EachPlayerMayHearTheLastWords()
    {
        var t = new Town(Smith, 3); t.Attack(0, Smith); t.Kill(0, Smith); t.Pass(2); foreach (var f in t.All) f.Fight.CalmDown(); var body = t.Body(Smith)!; Assert.False(body.Mind.Buried); t.All[2].Led(body.At + new Vector2(1.2f, 0), 0);
        Assert.True(t.Region.Folk.Do(t.All[2], new(SayKind.LastWord, Smith)).Done); Assert.False(t.Region.Folk.Do(t.All[2], new(SayKind.LastWord, Smith)).Done); Assert.Equal(LastWords.Heard, t.All[2].Life.Dead[Smith].Words); Assert.Equal(LastWords.Lost, t.All[1].Life.Dead[Smith].Words);
        t.Pass(C.Factions.Rules.Attacks.DyingSeconds + 6); Assert.Null(t.Body(Smith)); Assert.False(t.Region.Folk.Do(t.All[1], new(SayKind.LastWord, Smith)).Done);
    }

    [Fact]
    public void AGuardWhoSawItAsksForAFine()
    {
        var t = new Town(Captain, 1, with: l => l.Belongings!.Coin = 5000); var guard = C.People.People.First(p => Attacks.IsGuard(p) && p.Id != Captain); var real = t.Region.Folk.Where; t.Region.Folk.Where = p => p.Id == guard.Id ? t.All[0].Feet + new Vector3(6, 0, 0) : p.Id == Captain ? real(p) : null;
        t.Attack(0, Captain); var body = t.Body(Captain)!; t.Hit(0, Captain); t.Pass(0.2); var asks = t.News(0, AssaultNews.Asks).Single(); Assert.Equal((1f, guard.Id), (asks.A, asks.Text)); t.Heal(); var hp = t.All[0].Life.Hp; t.Pass(6); Assert.True(t.All[0].Life.Hp >= hp);   // nobody strikes whoever thinks about it
        var coin = t.All[0].Life.Belongings!.Coin; var fine = t.All[0].Fight.Fine; Assert.False(t.Region.Folk.Do(t.All[0], new(SayKind.PayFine, Captain)).Done); Assert.True(t.Region.Folk.Do(t.All[0], new(SayKind.PayFine, guard.Id)).Done); Assert.Equal(coin - fine, t.All[0].Life.Belongings!.Coin);
        t.Pass(0.2); Assert.Null(t.Body(Captain)); Assert.False(t.All[0].Fight.Alarmed); t.Pass(3); Assert.Single(t.News(0, AssaultNews.Asks)); Assert.False(t.All[0].Fight.InFight);
    }

    [Fact]
    public void WhoeverDoesntPayIsLedOutAndWhoeverWalksOffHasTheGuardsAfterThem()
    {
        foreach (var way in new[] { "refuse", "wait", "walk", "on" })
        {
            var t = new Town(Captain, 1); var guard = C.People.People.First(p => Attacks.IsGuard(p) && p.Id != Captain); var real = t.Region.Folk.Where; var spot = t.All[0].Feet + new Vector3(6, 0, 0); t.Region.Folk.Where = p => p.Id == guard.Id ? spot : p.Id == Captain ? real(p) : null;
            t.Attack(0, Captain); t.Hit(0, Captain); t.Pass(0.2); Assert.Single(t.News(0, AssaultNews.Asks)); var f = t.All[0];
            if (way == "refuse") Assert.True(t.Region.Folk.Do(f, new(SayKind.RefuseFine, guard.Id)).Done); else if (way == "wait") t.AllHeal(Assaults.AnswerSeconds + 1); else if (way == "on") Assert.True(t.Region.Folk.Do(f, new(SayKind.GoOn, guard.Id)).Done); else { f.Led(f.At + new Vector2(0, -12), 0); t.Pass(0.2); }
            Assert.Equal(way is "walk" or "on", f.Fight.Alarmed); Assert.False(Reputation.TownOpen(f.Life)); if (!f.Fight.Alarmed) { Assert.True(Vector2.Distance(f.At, t.Region.Map.Town) > t.Region.Map.TownRadius); t.Pass(1); Assert.Null(t.Body(Captain)); Assert.Equal(0, f.Fight.Fine); }
        }
    }

    [Fact]
    public void GuardsAtTheirPostsKnowWhoIsHunted()
    {
        var guard = C.People.People.First(p => p.Role == "guard" && p.Home == "dawnwick"); var t = new Town(guard.Id); Assert.Empty(t.Region.Assaults.InFights); t.All[0].Life.Standings[Crown].Now = -65; t.Pass(1); Assert.NotNull(t.Body(guard.Id)); Assert.NotEmpty(t.News(0, AssaultNews.Knows)); Assert.Empty(t.News(1, AssaultNews.Knows));
        t.All[0].Led(t.Region.Map.Town + new Vector2(4.4f, -74), 0); t.Pass(8); var had = t.All[0].Life.Hp; t.Pass(5); Assert.True(t.All[0].Life.Hp >= had);   // beside the trader at the gate they are left alone
    }

    [Fact]
    public void ChildrenHolyGroundAndThoseOnTheRoadAreLeftAlone()
    {
        var t = new Town("tibb_millard", 1); Assert.False(t.Attack(0, "tibb_millard")); Assert.False(t.Attack(0, Captain)); Assert.False(t.Attack(0, "nobody"));   // a child, somebody far off, and nobody at all
        t = new Town("aldous_finch", 1); Assert.False(t.Attack(0, "aldous_finch"));   // in the temple
        t = new Town(Smith, 1, with: l => l.VowKeeper = true); Assert.False(t.Attack(0, Smith));
    }

    [Fact]
    public void ThereIsAWayBetweenAllThePlacesOfTheTown()
    {
        var region = new PlayedRegion(C, Given.Map, 1); var map = region.Map; var paths = region.Assaults.Paths; var all = map.People.Select(p => p.Day.X is var x ? new Vector2(x, p.Day.Y) : default).ToList(); var town = all.Where(p => Vector2.Distance(p, map.Town) < map.TownRadius - 3).ToList();
        foreach (var a in town) foreach (var b in town) { var way = paths.Through(a, b); Assert.Equal((a, b), (way.Points[0], way.Points[^1])); for (var m = 1f; m < way.Length - 1; m += 0.5f) { var at = way.After(m).At; Assert.True(map.Free(at, 0.2f) || Vector2.Distance(at, a) < 2 || Vector2.Distance(at, b) < 2, $"{a} to {b} at {at}"); } }
        var farm = all.First(p => Vector2.Distance(p, map.Town) > map.TownRadius + 20); var gate = map.Town + new Vector2(0, -64); var outside = paths.Through(town[0], farm); Assert.Contains(Enumerable.Range(0, (int)outside.Length), m => Vector2.Distance(outside.After(m).At, gate) < 3);
    }
}
