using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>What the skills of the playable races' forms do on the shared server: a foe worn down by one player is worn down for everybody, and the player's own game hears of what woke.</summary>
public class RaceTests
{
    private static LifeState Life(PlayedRegion region, string race, string? form) { var life = region.NewLife(race); if (form is not null) life.FormsTaken.Add(form); return life; }
    private static (PlayedRegion Region, Beast Boar, Fighter Who, Fighter Friend) Two(string race, string? form)
    {
        var region = new PlayedRegion(Given.Stubborn, Given.Boar.On(Given.Map), 1); var b = region.Beasts[0];
        return (region, b, region.Join("Formed", Life(region, race, form), b.At + new Vector2(0, -1.5f)), region.Join("Friend", region.NewLife("human"), b.At + new Vector2(0, 1.5f)));
    }
    private static LiveCombat Mirror(PlayedRegion region, string race, string form) => new(Given.Content, Life(region, race, form), Given.Content.Regions["sunfields"], new Random(1)) { Shared = new SharedFight { Mirror = true } };

    [Fact]
    public void AFoeThatASlimeWearsDownIsWornDownForEverybody()
    {
        (double Suffers, double Deals) Fight(string? form)
        {
            var (region, boar, who, friend) = Two("slime", form); boar.Foe.Hp = 1e9; double suffers = 0, deals = 0;
            for (var i = 0; i < 6; i++) { who.Life.Hp = Given.Most(who); who.Do(() => { who.Fight.Engage(boar.Foe); boar.Foe.NextAttack = 0; who.Fight.FoeStrikes(boar.Foe, true); }); region.Step(); who.Stands(region.Now, []); friend.Stands(region.Now, []); }
            friend.Do(() => { friend.Fight.Engage(boar.Foe); boar.Foe.NextAttack = 0; suffers = friend.Fight.FoeStrikes(boar.Foe, true)!.Value.Damage; friend.Fight.StartSwing(); deals = friend.Fight.SwingLands(boar.Foe); }); return (suffers, deals);
        }
        var plain = Fight(null); var acid = Fight("acid_slime"); var dissolves = Fight("corrosion_slime");
        Assert.InRange(acid.Deals / plain.Deals, 1.005, 1.3); Assert.Equal(plain.Suffers, acid.Suffers, 6);
        Assert.Equal(0.7, dissolves.Suffers / plain.Suffers, 6);
    }

    [Fact]
    public void ThePlayersGameHearsThatItsBodyHeld()
    {
        var (region, boar, who, _) = Two("human", "exemplar"); var told = new List<Event>(); region.Told += (_, e) => told.Add(e);
        for (var i = 0; i < 400 && !told.Exists(Held); i++) { if (who.Life.Hp > 0) who.Life.Hp = 0.01; region.Step(); who.Stands(region.Now, []); }
        Assert.Contains(told, Held); Assert.False(who.Fight.Fallen); bool Held(Event e) => e.Kind == EventKind.Said && (Rules.Said)(int)e.B == Rules.Said.Skill;
    }

    [Fact]
    public void AMirrorAsksTheLowerPriceAfterAParryOnlyWhenTheRegionSaysSo()
    {
        var region = Two("human", null).Region; var f = Mirror(region, "human", "paragon"); f.Life.Skills["power_strike"] = new SkillState { Id = "power_strike" }; f.Advance(0.05); var usual = f.WillCost("power_strike");
        f.Say(Rules.Said.Skill, "perfect_form", 0, null); Assert.Equal(0.7, f.WillCost("power_strike") / usual, 6); f.Advance(6); Assert.Equal(usual, f.WillCost("power_strike"), 6);
    }

    [Fact]
    public void NobodyIsInADuelWhileAFriendFightsTheSameFoe()
    {
        var (region, boar, who, friend) = Two("human", "champion"); region.Step(); bool Stands() { var held = false; who.Do(() => { who.Fight.Engage(boar.Foe); held = !who.Fight.Suffer("fear"); }); return held; }
        Assert.True(Stands()); region.Hurts(who, boar, 1); Assert.True(Stands()); region.Hurts(friend, boar, 1); Assert.False(Stands());
    }
}
