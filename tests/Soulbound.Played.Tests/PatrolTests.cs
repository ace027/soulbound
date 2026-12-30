using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;
using Soulbound.World;
using Xunit;

namespace Soulbound.Played.Tests;

/// <summary>Those who come for the bounty on one of several players. They leave the others alone, and whoever strikes them shares the crime.</summary>
public class PatrolTests
{
    private static ContentSet C => Given.Content;
    private const string Crown = "the_crown";
    private static readonly Vector2 Field = new(-60, 60);
    private static PatrolRules Rules => C.Factions.Rules.Patrols;

    /// <summary>Players in the open on some day, and nobody else but those who come for the first one.</summary>
    private sealed class Field1
    {
        public readonly PlayedRegion Region; public readonly List<Fighter> Who = []; public readonly List<(Fighter To, Event Heard)> Heard = []; private readonly Dictionary<Fighter, (int Number, float Yaw)> _hands = [];
        public Field1(double standing, int players = 2, Action<LifeState>? with = null)
        {
            Region = new PlayedRegion(C, Given.Map with { Creatures = [], Camps = [] }, 1) { Age = 0 }; var w = C.Config.Assumed.LiveWorld; Region.Age = (9 * WorldClock.Hours + 20.5 - w.StartHour) / WorldClock.Hours * w.DayMinutes * 60; Region.Told += (f, e) => Heard.Add((f, e));
            for (var i = 0; i < players; i++) { var life = Region.NewLife("human"); if (i == 0) { life.Standings[Crown].Now = standing; with?.Invoke(life); } Comes($"P{i}", life, Field + new Vector2(i * 2, 0)); }
        }
        public Fighter Comes(string name, LifeState life, Vector2 at) { life.BornClockMinutes = -1e5; var f = Region.Join(name, life, at); Who.Add(f); return f; }
        /// <summary>Time goes by. Whoever is named strikes at a soldier as soon as one is near.</summary>
        public void Pass(double seconds, Func<bool>? until = null, params int[] strike)
        {
            for (var end = Region.Now + seconds; Region.Now < end - 1e-6 && until?.Invoke() != true;)
            {
                Region.Step();
                for (var i = 0; i < Who.Count; i++)
                {
                    var f = Who[i]; if (f.Gone) continue; var (number, yaw) = _hands.GetValueOrDefault(f); var presses = new List<Input>();
                    if (strike.Contains(i) && f.Fight.CurrentSwing is null && Soldiers.Where(b => b.Solid && Vector2.Distance(b.At, f.At) < 2.4f).MinBy(b => Vector2.Distance(b.At, f.At)) is { } b) { yaw = Flat.YawTo(b.At - f.At); presses.Add(new Input(++number, Press.Swing, Region.Now, 0)); }
                    _hands[f] = (number, yaw); f.Hear(Region.Now, new Spot(Region.Now, f.At, yaw), f.Moved, [.. presses]);
                }
            }
        }
        public Hunt? Hunt => Region.Patrols.Hunts.FirstOrDefault(); public List<Beast> Soldiers => Hunt?.Foes ?? [];
        public List<Event> News(int who, PatrolNews what) => [.. Heard.Where(h => h.To == Who[who] && h.Heard.Kind == EventKind.Patrol && h.Heard.Who == (int)what).Select(h => h.Heard)];
        public int Warned(int who) => Heard.Count(h => h.To == Who[who] && h.Heard.Kind == EventKind.Warned);
        public void Near() { Pass(60, () => Soldiers.Exists(b => Vector2.Distance(b.At, Who[0].At) < 4)); Assert.Contains(Soldiers, b => b.Angry); }
        public void Heal() { foreach (var f in Who) f.Life.Hp = f.Most(); }
    }

    [Fact]
    public void TheyComeForTheHuntedAndLeaveEverybodyElseAlone()
    {
        var t = new Field1(-65); t.Pass(1); var hunt = t.Hunt!; Assert.Equal((t.Who[0], 2), (hunt.For, hunt.Foes.Count)); Assert.All(hunt.Foes, b => Assert.InRange(Vector2.Distance(b.At, Field), Rules.FromMeters - 5, Rules.FromMeters + 5));
        var heard = Assert.Single(t.News(0, PatrolNews.Comes)); Assert.Equal((2, Crown), (heard.A, heard.Text)); Assert.Empty(t.News(1, PatrolNews.Comes)); Assert.Null(t.Region.Patrols.Look(t.Who[1]));
        t.Near(); for (var i = 0; i < 20; i++) { t.Pass(1); t.Heal(); Assert.All(t.Soldiers, b => { Assert.False(b.Mind.HostileTo(t.Who[1])); Assert.NotEqual(t.Who[1], b.Target); }); }
        Assert.Equal((2, 0), (t.Region.Patrols.Look(t.Who[0])!.Value.Left, t.Region.Patrols.Look(t.Who[0])!.Value.GiveUpIn)); Assert.NotEmpty(t.Heard.Where(h => h.To == t.Who[0] && h.Heard.Kind == EventKind.Blow));
    }

    [Fact]
    public void TheFirstBlowOfAHelperOnlyWarnsAndTheSecondSharesTheCrime()
    {
        var t = new Field1(-65); t.Pass(1); t.Near(); var farmer = C.People.People[0].Id; t.Region.Folk.Where = p => p.Id == farmer ? t.Who[1].Feet + new Vector3(4, 0, 0) : null; var crown = t.Who[1].Life.Standings[Crown]; var had = crown.Now; var whole = t.Soldiers.Sum(b => b.Foe.Hp);
        t.Pass(20, () => { t.Heal(); return t.Warned(1) > 0; }, 1); Assert.Equal(1, t.Warned(1)); Assert.Equal(whole, t.Soldiers.Sum(b => b.Foe.Hp)); Assert.Equal(had, crown.Now); Assert.Empty(t.Who[1].Fight.Shared!.After);
        t.Pass(Justice.Grace - 0.2, null, 1); Assert.Equal(whole, t.Soldiers.Sum(b => b.Foe.Hp));   // the rest of the same chain does nothing either
        t.Pass(20, () => { t.Heal(); return t.Soldiers.Sum(b => b.Foe.Hp) < whole; }, 1); Assert.Equal(1, t.Warned(1)); Assert.Equal(2, t.Who[1].Fight.Shared!.After.Count); Assert.Equal(2, t.Who[1].Fight.Shared!.Meddled.Count);
        t.Pass(60, () => { t.Heal(); return t.Soldiers.TrueForAll(b => !b.Foe.Fights); }, 1); t.Pass(30, () => t.Hunt is null && !t.Who[1].Fight.InFight); Assert.True(crown.Now < had);
        Assert.Contains(t.Heard, h => h.To == t.Who[1] && h.Heard.Kind == EventKind.Standing && Justice.Read(h.Heard).Any(c => c.Faction == Crown && c.By < 0));
    }

    [Fact]
    public void ASoldierIsKilledByEverybodyWhoStruckHim()
    {
        var t = new Field1(-65, 3); foreach (var f in t.Who) Assert.Equal(OathRefusal.None, f.Life.Vows.Swear("gentle_path", true)); t.Pass(1); t.Near(); t.Region.Patrols.Joins(t.Who[1], t.Hunt!); var b = t.Soldiers[0];
        void Hit(int who) { var f = t.Who[who]; for (var hp = b.Foe.Hp; b.Foe.Hp >= hp;) { f.Do(() => { if (f.Fight.StartSwing() is not null) f.Fight.SwingLands(b.Foe); }); if (b.Foe.Hp < hp) b.Hurt(f, f.At, 0); t.Region.Step(); t.Heal(); } }
        Hit(1); Hit(0); Assert.All(t.Who, f => Assert.False(f.Life.Oathbreaker)); b.Foe.Hp = 1; Hit(0); t.Region.Step(); Assert.False(b.Foe.Alive); Assert.Equal([true, true, false], t.Who.Select(f => f.Life.Oathbreaker));
    }

    [Fact]
    public void WhoeverStandsInForTheHuntedIsNotHuntedThemselves()
    {
        var t = new Field1(-65); var (one, two) = (t.Who[0], t.Who[1]); two.Life.Skills["guardians_vow"] = new SkillState { Id = "guardians_vow" }; t.Pass(1); t.Near(); var crown = two.Life.Standings[Crown].Now;
        two.Do(() => Assert.Equal(SkillUse.Started, two.Fight.StartSkill("guardians_vow", []))); t.Pass(60, () => { one.Life.Hp = 0.5; return !two.Fight.Vowing; }); Assert.False(one.Fight.Fallen); Assert.False(two.Fight.Fallen); Assert.True(two.Life.Hp < two.Most());
        Assert.Empty(two.Fight.Shared!.After); Assert.True(two.Fight.AtPeace); Assert.Equal(crown, two.Life.Standings[Crown].Now); Assert.All(t.Soldiers, b => { Assert.False(b.Mind.HostileTo(two)); Assert.NotEqual(two, b.Target); });
        // Once for each fight, and then again a while later.
        two.Do(() => Assert.Equal(SkillUse.Busy, two.Fight.StartSkill("guardians_vow", []))); t.Pass(C.Config.Assumed.LiveCombat.LeaveFightSeconds + 0.5, () => { one.Life.Hp = one.Most(); return false; }); two.Do(() => Assert.Equal(SkillUse.Started, two.Fight.StartSkill("guardians_vow", [])));
    }

    [Fact]
    public void AHelperIsPaidNothingForThem()
    {
        var t = new Field1(-65); t.Pass(1); t.Near(); var (one, two) = (t.Who[0].Life, t.Who[1].Life); var had = (two.Belongings!.Coin, two.XpEarned, two.Belongings.Goods.Values.Sum()); t.Region.Patrols.Joins(t.Who[1], t.Hunt!); var xp = one.XpEarned;
        foreach (var b in t.Soldiers.ToList()) { t.Region.Hurts(t.Who[0], b, b.Foe.MaxHp * 0.4); t.Region.Hurts(t.Who[1], b, b.Foe.Hp); }
        t.Pass(30, () => t.Hunt is null && !t.Who[0].Fight.InFight && !t.Who[1].Fight.InFight); Assert.Null(t.Hunt); Assert.Single(t.News(0, PatrolNews.Beaten)); Assert.True(one.XpEarned > xp); Assert.Equal(had, (two.Belongings!.Coin, two.XpEarned, two.Belongings.Goods.Values.Sum())); Assert.Null(one.Patrol);
    }

    [Fact]
    public void AnythingWithAnAreaPassesOverThem()
    {
        var t = new Field1(-65); t.Pass(1); t.Near(); t.Pass(5, () => t.Soldiers.Exists(b => Vector2.Distance(b.At, t.Who[0].At) < 3)); var ground = new Nearby(t.Region, t.Who[1]); var at = t.Who[0].Feet; Assert.Empty(ground.Near((at.X, at.Y, at.Z), 20)); Assert.NotEmpty(new Nearby(t.Region, t.Who[0]).Near((at.X, at.Y, at.Z), 20));
    }

    [Fact]
    public void WhoFallsToThemHasPaidAndOnlyThey()
    {
        var t = new Field1(-80); t.Pass(1); Assert.Equal(4, t.Soldiers.Count); t.Pass(120, () => t.Who[0].Fight.Fallen); Assert.True(t.Who[0].Fight.Fallen); t.Pass(1); Assert.Null(t.Hunt); Assert.Null(t.Who[0].Life.Patrol);
        Assert.Equal(Crown, Assert.Single(t.News(0, PatrolNews.Paid)).Text); Assert.Equal(Rules.Settled, t.Who[0].Life.Standings[Crown].Now); Assert.Empty(t.News(1, PatrolNews.Paid));
    }

    [Fact]
    public void TheyGiveUpWhenNobodySeesThePlayer()
    {
        var t = new Field1(-65, 1); t.Pass(1); foreach (var b in t.Soldiers) b.Mind.Vanish(); t.Pass(1); Assert.Null(t.Hunt); Assert.Single(t.News(0, PatrolNews.Beaten));   // nobody is left to look for them
        t = new Field1(-65, 1); t.Pass(1); t.Who[0].Life.Hp = 5000; var hidden = t.Who[0].Fight; for (var i = 0; i < 95 && t.Hunt is not null; i++) { foreach (var b in t.Soldiers) hidden.Blind(b.Foe, 2); t.Pass(1); }
        Assert.Null(t.Hunt); Assert.Single(t.News(0, PatrolNews.Gone)); Assert.Equal(9, t.Who[0].Life.LastPatrol); t.Pass(30); Assert.Null(t.Hunt);   // and no more of them today
    }

    [Fact]
    public void WhoeverLeavesAndComesBackIsHuntedAgain()
    {
        var t = new Field1(-65, 1); t.Pass(1); var f = t.Who[0]; var life = f.Life; Assert.NotNull(life.Patrol); f.Leave(); t.Pass(0.1); Assert.Null(t.Hunt); Assert.NotNull(life.Patrol);
        t.Comes("P0", life, Field); t.Pass(1); Assert.Equal((t.Who[1], 2), (t.Hunt!.For, t.Soldiers.Count(b => b.Solid))); Assert.Empty(t.News(1, PatrolNews.Comes));   // they know already
    }

    [Fact]
    public void AStandingThatChangesIsToldAfterTheLife()
    {
        var t = new Field1(0, 1); t.Heard.Clear(); t.Who[0].Fight.Shared!.After.Clear(); var guard = C.People.ById[C.Quests.Rules.Raids.Guards[0]]; t.Region.Folk.Where = p => p.Id == guard.Id ? t.Who[0].Feet + new Vector3(3, 0, 0) : null;
        Assert.True(t.Who[0].Fight.Watched!()); t.Region.Folk.Where = _ => null; Assert.False(t.Who[0].Fight.Watched!());
    }
}
