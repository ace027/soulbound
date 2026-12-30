using Soulbound.PlayedBots;
using Soulbound.Rules;

namespace Soulbound.Played.Tests;

/// <summary>Heavy attacks on the shared server: it counts the charge itself, breaks it where the blow falls, and shows it to everybody.</summary>
public class HeavyTests
{
    private static HeavyAttackAssumed Heavy => Given.Content.Config.Assumed.LiveCombat.Heavy;

    /// <summary>One player before a creature that does nothing. The heavy attack begins at 0.2 s.</summary>
    private static (PlayedRegion Region, Beast Beast, Fighter[] All, List<Event> Told) Begun(int players = 1)
    {
        var (region, b, all) = Given.Around(Given.Knight, players); List<Event> told = []; region.Told += (f, e) => { if (f == all[0]) told.Add(e); };
        while (region.Now < 0.2) { foreach (var f in all) f.Stands(region.Now); b.Foe.NextAttack = 1e9; region.Step(); }
        all[0].Stands(region.Now, new Input(1, Press.HeavyUp, region.Now)); region.Step(); Assert.True(all[0].Fight.HeavyHeld); return (region, b, all, told);
    }
    private static void Pass(PlayedRegion region, Beast b, Fighter[] all, double until) { while (region.Now < until) { foreach (var f in all) f.Stands(region.Now); b.Foe.NextAttack = 1e9; region.Step(); } }

    [Theory]
    [InlineData(0.4, 1, false)]   // it claims a full charge that it can't have
    [InlineData(1.5, 0, true)]    // and one that says too little loses nothing
    [InlineData(0.97, 1, true)]   // the two clocks differ by a hair
    public void TheServerCountsTheChargeItself(double held, int says, bool full)
    {
        var (region, b, all, told) = Begun(); var f = all[0]; var began = 0.2; Pass(region, b, all, began + held); told.Clear();
        f.Hear(region.Now, new Spot(began + held, f.At, f.Yaw), f.Moved, [new Input(2, Press.HeavyGo, began + held, (byte)says)]); region.Step(); region.Step(); var swing = f.Fight.CurrentSwing!;
        Assert.True(swing is { Heavy: true, Held: false }); Assert.Equal(full, swing.Charge >= 1); Assert.Equal(full, swing.Staggers); if (!full) Assert.InRange(swing.Charge, held - 0.06, held + 0.06); Assert.Equal(100 - Heavy.Stamina, f.Fight.Effort.Stamina, 6);
        Pass(region, b, all, region.Now + 0.5); var hit = Assert.Single(told, e => e.Kind == EventKind.Hit); Assert.Equal(2, hit.B); Assert.True(hit.A > 0); Assert.Equal(1, f.Life.Counter(LiveCounters.HeavyHits));
    }

    [Fact]
    public void ABlowBreaksTheChargeAndTheStrikeAfterItIsRefused()
    {
        var (region, b, all, told) = Begun(); var f = all[0]; Pass(region, b, all, 0.7); region.Launch(new Falling { By = b, Move = b.Kind.Moves[0], At = 0.8, From = f.At - Flat.Facing(0), Yaw = 0, Aimed = f }); Pass(region, b, all, 1.1);
        Assert.False(f.Fight.HeavyHeld); Assert.NotEqual(Doing.Charge, f.Doing); f.Stands(region.Now, new Input(2, Press.HeavyGo, region.Now, 1)); region.Step(); region.Step(); Assert.Null(f.Fight.CurrentSwing); Assert.Contains(told, e => e.Kind == EventKind.Refused && e.Who == 2); Assert.Equal(100, f.Fight.Effort.Stamina);
    }

    [Fact]
    public void EverybodySeesItAndWhetherItIsFull()
    {
        var (region, b, all, _) = Begun(2); Assert.Equal((Doing.Charge, 0), (all[0].Doing, all[0].Step)); Pass(region, b, all, 0.9); Assert.Equal((Doing.Charge, 0), (all[0].Doing, all[0].Step)); var since = all[0].DoingSince;
        Pass(region, b, all, 1.4); Assert.Equal((Doing.Charge, 1), (all[0].Doing, all[0].Step)); Assert.Equal(since, all[0].DoingSince);
        all[0].Stands(region.Now, new Input(2, Press.HeavyDown, region.Now)); region.Step(); region.Step(); Assert.Equal(Doing.Nothing, all[0].Doing); Assert.False(all[0].Fight.HeavyHeld); Assert.Equal(100, all[0].Fight.Effort.Stamina);
    }

    [Fact]
    public void NobodyRunsWhileCharging()
    {
        var (region, _, all, _) = Begun(); var f = all[0]; var moved = f.Moved; var at = f.At; for (var i = 0; i < 20; i++) { at += new System.Numerics.Vector2(0, -0.25f); f.Hear(region.Now, new Spot(region.Now, at, f.Yaw), f.Moved, []); region.Step(); }   // 5 m/s, as if nothing were in its hands
        Assert.True(f.Moved > moved); Assert.True(System.Numerics.Vector2.Distance(f.At, at) > 2);
    }

    [Fact]
    public void PlayedOverTheNetTheyLandAndAreSeldomRefused()
    {
        var table = new Table(Given.Stubborn, Given.Boar.On(Given.Map), Network.Usual, 6); for (ulong i = 0; i < 2; i++) table.Sit($"Bot {i}", "human", 40 + i, false).Bot.Heavies = true; var charges = 0; var full = 0; var was = new Doing[2];
        table.Run(60, () => { foreach (var (f, i) in table.Region.Fighters.Select((f, i) => (f, i))) { if (f.Doing == Doing.Charge && was[i] != Doing.Charge) charges++; if (f.Doing == Doing.Charge && f.Step == 1) full++; was[i] = f.Doing; } return false; });
        var landed = table.Region.Fighters.Sum(f => f.Life.Counter(LiveCounters.HeavyHits)); var refused = table.Region.RefusedPresses; int No(Press p) => refused.GetValueOrDefault(p);
        Assert.True(charges > 20 && full > 0 && landed > 15, $"{charges} charges, {full} updates with a full one, {landed} hits"); Assert.True(No(Press.HeavyUp) + No(Press.HeavyGo) <= charges / 10, $"of {charges}: {string.Join(", ", refused)}");
        Assert.True(table.Region.RefusedWhy.GetValueOrDefault("too fast") <= 2, string.Join(", ", table.Region.RefusedWhy));
    }
}
