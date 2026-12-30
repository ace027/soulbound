using Soulbound.Accounts;
using Soulbound.Gates;
using Soulbound.Testing;

namespace Soulbound.Accounts.Tests;

/// <summary>What every keeper of accounts must do, whether it writes to a database or not.</summary>
public abstract class StoreTests
{
    protected abstract Task<IKept> New(TimeSpan? entryLasts = null);
    private static readonly byte[] Password = [1, 2, 3];
    private static async Task<Guid> Named(IAccounts a, string signIn, string name) { var who = await a.Make(signIn, Password); Assert.Equal(Called.Done, await a.Call(who!.Id, name, SoulNames.Key(name))); return who.Id; }

    public virtual async Task AnAccountHasOneSoulAndASignInNameIsThereOnce()
    {
        var a = await New(); var made = await a.Make("ada", Password); Assert.NotNull(made); Assert.Null(await a.Make("ada", [9])); Assert.Null(await a.Find("eve"));
        var found = await a.Find("ada"); Assert.Equal(made.Id, found!.Id); Assert.Equal(Password, found.Password); Assert.Null(found.Name);
        var many = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => a.Make("brom", [(byte)i]))); Assert.Single(many, m => m is not null);
    }

    public virtual async Task ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt()
    {
        var a = await New(); var ada = await Named(a, "ada", "Bill"); var eve = (await a.Make("eve", Password))!.Id;
        Assert.Equal(Called.HasName, await a.Call(ada, "Other", "other")); Assert.Equal(Called.Taken, await a.Call(eve, "BiII", SoulNames.Key("BiII"))); Assert.Equal(Called.NoAccount, await a.Call(Guid.NewGuid(), "Zed", "zed"));
        Assert.Equal(Called.Done, await a.Call(eve, "Eve", "eve")); Assert.Equal("Bill", (await a.Find("ada"))!.Name);
    }

    public virtual async Task OnlyTheNewestEntryIsGood()
    {
        var a = await New(); var id = (await a.Make("ada", Password))!.Id; Assert.Null(await a.Enter(id)); await a.Call(id, "Ada", "ada");
        var one = await a.Enter(id); var two = await a.Enter(id); Assert.True(two!.Made > one!.Made); Assert.Null(await a.Look(one.Id)); var seen = await a.Look(two.Id); Assert.Equal((id, "Ada", two.Made), (seen!.Account, seen.Name, seen.Made)); Assert.Equal(two.Key, seen.Key); Assert.Equal(32, two.Key.Length); Assert.NotEqual(one.Key, two.Key);
        await a.Leave(id); Assert.Null(await a.Look(two.Id)); Assert.Null(await a.Look(12345)); Assert.Null(await a.Enter(Guid.NewGuid()));
    }

    public virtual async Task AnEntryEnds() { var a = await New(TimeSpan.FromMilliseconds(200)); var e = await a.Enter(await Named(a, "ada", "Ada")); Assert.NotNull(await a.Look(e!.Id)); await Task.Delay(400); Assert.Null(await a.Look(e.Id)); }

    public virtual async Task OnlyWhoeverTookASoulLastCanWriteIt()
    {
        var a = await New(); var id = await Named(a, "ada", "Ada"); var e = (await a.Enter(id))!; var one = (await a.Take(e))!; Assert.Equal((id, new KeptSoul()), (one.Account, one.Kept)); Assert.True(await a.Keep(one, new([1], [2]))); Assert.True(await a.Keep(one, new([3], [4], [5], [6])));
        // The same entry in a second region: the first one's hands are empty from now on.
        var two = (await a.Take(e))!; Assert.True(two.Hold > one.Hold); Assert.False(await a.Keep(one, new([9], [9]))); var k = two.Kept; Assert.Equal<byte>([3, 4, 5, 6], [.. k.Soul!, .. k.Life!, .. k.Stay!, .. k.Draw!]);
        // All of it or nothing, so what isn't there any more is gone.
        Assert.True(await a.Keep(two, new([7], [8]))); var next = (await a.Enter(id))!; Assert.Null(await a.Take(e)); Assert.True(await a.Keep(two, new([7], [9]))); var three = (await a.Take(next))!; Assert.Equal<byte>([7, 9], [.. three.Kept.Soul!, .. three.Kept.Life!]); Assert.Null(three.Kept.Stay); Assert.Null(three.Kept.Draw);
        Assert.False(await a.Keep(two, new([1]))); Assert.False(await a.Keep(three with { Account = Guid.NewGuid() }, new([1]))); Assert.Null(await a.Take(next with { Account = Guid.NewGuid() }));
    }

    public virtual async Task AWorldGoesOnAndWhatIsTakenFromItGoesWithTheSoul()
    {
        var a = await New(); var e = (await a.Enter(await Named(a, "ada", "Ada")))!; var ada = (await a.Take(e))!; var one = await a.TakeWorld("sunfields"); Assert.Null(one.State); Assert.Empty(one.Finds); Assert.InRange((DateTime.UtcNow - one.Born).TotalSeconds, -1, 5);
        Assert.True(await a.KeepWorld(one, [7])); var later = new DateTime(2099, 1, 2, 3, 4, 5, DateTimeKind.Utc); Assert.True(await a.Keep(ada, new([1], [2]), one, [new("flower", later), new("vein", DateTime.UtcNow.AddMilliseconds(-1))]));
        // Another server takes the world. It knows everything, and the first one can do nothing any more, neither to the world nor to a soul that took something from it.
        var two = await a.TakeWorld("sunfields"); Assert.True(two.Hold > one.Hold); Assert.Equal(one.Born, two.Born); Assert.Equal<byte>([7], two.State!); Assert.Equal([new TakenThing("flower", later)], two.Finds);
        Assert.False(await a.KeepWorld(one, [8])); Assert.False(await a.Keep(ada, new([3], [3]), one, [new("vein", later)])); Assert.True(await a.Keep(ada, new([4], [4]))); Assert.True(await a.Keep(ada, new([5], [5]), two, [new("flower", later.AddDays(1))]));
        // Somebody whose soul is elsewhere takes nothing either.
        var again = (await a.Take(e))!; Assert.Equal<byte>([5, 5], [.. again.Kept.Soul!, .. again.Kept.Life!]); Assert.False(await a.Keep(ada, new([6], [6]), two, [new("vein", later)])); Assert.Equal([new TakenThing("flower", later.AddDays(1))], (await a.TakeWorld("sunfields")).Finds); Assert.Null((await a.TakeWorld("other")).State);
        // However many begin at the same time, only one of them has it in the end.
        var many = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => a.TakeWorld("third"))); Assert.Single(await Task.WhenAll(many.Select(w => a.KeepWorld(w, [1]))), kept => kept);
    }

    public virtual async Task AModeratorCanTakeANameAway()
    {
        var a = await New(); var id = await Named(a, "ada", "Rude"); var e = await a.Enter(id); Assert.False(await a.Unname("nobody")); Assert.True(await a.Unname("rude"));
        Assert.Null(await a.Look(e!.Id)); Assert.Null(await a.Enter(id)); Assert.Null((await a.Find("ada"))!.Name); Assert.Equal(Called.Refused, await a.Call(id, "Rude", "rude")); Assert.Equal(Called.Done, await a.Call(id, "Nice", "nice"));
    }

    public virtual async Task AnOwnerCanHaveEverythingDeleted()
    {
        var a = await New(); var id = await Named(a, "ada", "Ada"); var e = await a.Enter(id); var held = (await a.Take(e!))!; await a.Keep(held, new([1], [2])); Assert.True(await a.Delete("ada")); Assert.False(await a.Delete("ada"));
        Assert.Null(await a.Find("ada")); Assert.Null(await a.Look(e!.Id)); Assert.Null(await a.Take(e)); Assert.False(await a.Keep(held, new([1], [2]))); await Named(a, "ada", "Ada");
    }

    public virtual async Task WishesAndBlocksAreKept()
    {
        var a = await New(); var ada = await Named(a, "ada", "Ada"); var eve = await Named(a, "eve", "Eve"); var (wishes, blocked) = await a.Wishes(ada); Assert.Equal(default, wishes); Assert.Empty(blocked);
        await a.Wish(ada, new(Whispers.Known, true)); await a.Wish(ada, new(Whispers.None, false, true)); await a.Block(ada, eve, true); await a.Block(ada, eve, true); await a.Block(ada, Guid.NewGuid(), true); (wishes, blocked) = await a.Wishes(ada); Assert.Equal(new(Whispers.None, false, true), wishes); Assert.Equal([(eve, "Eve")], blocked);
        Assert.Equal((eve, "Eve"), await a.Named("eve")); Assert.Null(await a.Named("zed")); await a.Unname("eve"); Assert.Equal([(eve, "?")], (await a.Wishes(ada)).Blocked); await a.Block(ada, eve, false); Assert.Empty((await a.Wishes(ada)).Blocked); await a.Block(ada, eve, true); await a.Delete("eve"); Assert.Empty((await a.Wishes(ada)).Blocked);
    }

    public virtual async Task PenaltiesHoldForTheirTime()
    {
        var a = await New(); var ada = await Named(a, "ada", "Ada"); Assert.Empty((await a.Penalties(ada))!); Assert.Null(await a.Penalties(Guid.NewGuid())); var e = await a.Enter(ada); await a.Penalize(ada, Penalty.Mute, TimeSpan.FromMilliseconds(300)); Assert.NotNull(await a.Look(e!.Id));
        var mute = Assert.Single((await a.Penalties(ada))!); Assert.Equal(Penalty.Mute, mute.What); await Task.Delay(500); Assert.Empty((await a.Penalties(ada))!); await a.Penalize(ada, Penalty.World, null); Assert.Null((await a.Penalties(ada))!.Single().Until); Assert.Null(await a.Look(e.Id));
        // A mistake can be taken back, for this soul alone.
        var eve = await Named(a, "eve", "Eve"); await a.Penalize(eve, Penalty.Account, null); await a.Lift(ada); Assert.Empty((await a.Penalties(ada))!); Assert.Single((await a.Penalties(eve))!); Assert.NotNull(await a.Enter(ada));
    }

    public virtual async Task AReportWaitsForAPersonAndIsThenForgotten()
    {
        var a = await New(); var ada = await Named(a, "ada", "Ada"); var eve = await Named(a, "eve", "Eve"); var bob = await Named(a, "bob", "Bob"); var t = DateTime.UtcNow; KeptLine Line(Guid who, string name, string text, int s, bool about = false) => new(t.AddSeconds(s), who, name, Channel.World, text, about);
        Assert.Null(await a.Next()); var one = await a.Report(ada, eve, Reason.Insult, [Line(bob, "Bob", "before", 0), Line(eve, "Eve", "it", 1, true)]); await a.Add(one, Line(ada, "Ada", "after", 2)); var two = await a.Report(bob, eve, Reason.Name, []); await a.Penalize(eve, Penalty.Mute, TimeSpan.FromHours(1));
        var r = (await a.Next())!; Assert.Equal((one, Reason.Insult, eve, "Eve", 2), (r.Id, r.Why, r.About, r.Name, r.Reports)); Assert.Equal([("Bob", "before", false), ("Eve", "it", true), ("Ada", "after", false)], r.Lines.Select(l => (l.Name, l.Text, l.About))); Assert.Equal(Penalty.Mute, Assert.Single(r.Before).What); Assert.Equal(two, (await a.Next(one))!.Id);
        // Whoever has their account deleted is gone from other people's reports too.
        await a.Delete("bob"); Assert.Null(await a.Next(one)); Assert.Equal(["it", "after"], (await a.Next())!.Lines.Select(l => l.Text)); await a.Settle(one); Assert.Null(await a.Next()); await a.Add(one, Line(ada, "Ada", "late", 3));
        var three = await a.Report(ada, eve, Reason.Spam, [Line(eve, "Eve", "x", 5, true)]); Assert.Equal(0, await a.Sweep(DateTime.UtcNow.AddDays(89))); Assert.Equal(2, await a.Sweep(DateTime.UtcNow.AddDays(91))); Assert.Null(await a.Next()); Assert.True(three > one);
    }
}

public class PassingStoreTests : StoreTests
{
    protected override Task<IKept> New(TimeSpan? entryLasts = null) => Task.FromResult<IKept>(new PassingAccounts(entryLasts));
    [Fact] public override Task AnAccountHasOneSoulAndASignInNameIsThereOnce() => base.AnAccountHasOneSoulAndASignInNameIsThereOnce();
    [Fact] public override Task ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt() => base.ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt();
    [Fact] public override Task OnlyTheNewestEntryIsGood() => base.OnlyTheNewestEntryIsGood();
    [Fact] public override Task AnEntryEnds() => base.AnEntryEnds();
    [Fact] public override Task OnlyWhoeverTookASoulLastCanWriteIt() => base.OnlyWhoeverTookASoulLastCanWriteIt();
    [Fact] public override Task AWorldGoesOnAndWhatIsTakenFromItGoesWithTheSoul() => base.AWorldGoesOnAndWhatIsTakenFromItGoesWithTheSoul();
    [Fact] public override Task AModeratorCanTakeANameAway() => base.AModeratorCanTakeANameAway();
    [Fact] public override Task AnOwnerCanHaveEverythingDeleted() => base.AnOwnerCanHaveEverythingDeleted();
    [Fact] public override Task WishesAndBlocksAreKept() => base.WishesAndBlocksAreKept();
    [Fact] public override Task PenaltiesHoldForTheirTime() => base.PenaltiesHoldForTheirTime();
    [Fact] public override Task AReportWaitsForAPersonAndIsThenForgotten() => base.AReportWaitsForAPersonAndIsThenForgotten();
}

public class PostgresStoreTests(TestPostgres postgres) : StoreTests, IClassFixture<TestPostgres>
{
    protected override async Task<IKept> New(TimeSpan? entryLasts = null) => await PostgresAccounts.Open(postgres.New(), entryLasts);
    [PostgresFact] public override Task AnAccountHasOneSoulAndASignInNameIsThereOnce() => base.AnAccountHasOneSoulAndASignInNameIsThereOnce();
    [PostgresFact] public override Task ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt() => base.ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt();
    [PostgresFact] public override Task OnlyTheNewestEntryIsGood() => base.OnlyTheNewestEntryIsGood();
    [PostgresFact] public override Task AnEntryEnds() => base.AnEntryEnds();
    [PostgresFact] public override Task OnlyWhoeverTookASoulLastCanWriteIt() => base.OnlyWhoeverTookASoulLastCanWriteIt();
    [PostgresFact] public override Task AWorldGoesOnAndWhatIsTakenFromItGoesWithTheSoul() => base.AWorldGoesOnAndWhatIsTakenFromItGoesWithTheSoul();
    [PostgresFact] public override Task AModeratorCanTakeANameAway() => base.AModeratorCanTakeANameAway();
    [PostgresFact] public override Task AnOwnerCanHaveEverythingDeleted() => base.AnOwnerCanHaveEverythingDeleted();
    [PostgresFact] public override Task WishesAndBlocksAreKept() => base.WishesAndBlocksAreKept();
    [PostgresFact] public override Task PenaltiesHoldForTheirTime() => base.PenaltiesHoldForTheirTime();
    [PostgresFact] public override Task AReportWaitsForAPersonAndIsThenForgotten() => base.AReportWaitsForAPersonAndIsThenForgotten();

    [PostgresFact]
    public async Task AccountsOutliveAHardStopOfTheDatabase()
    {
        var where = postgres.New(); var a = await PostgresAccounts.Open(where); var who = (await a.Make("ada", [1]))!; await a.Call(who.Id, "Ada", "ada"); var e = (await a.Enter(who.Id))!; await a.Keep((await a.Take(e))!, new([1], [2])); await a.DisposeAsync();
        postgres.Stop(); postgres.Start(); await using var b = await PostgresAccounts.Open(where); Assert.Equal("Ada", (await b.Find("ada"))!.Name); var again = (await b.Enter(who.Id))!; Assert.True(again.Made > e.Made); Assert.Equal([2], (await b.Take(again))!.Kept.Life);
    }

    [PostgresFact]
    public async Task ProgramsMayStartTogether() { var where = postgres.New(); await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ => await (await PostgresAccounts.Open(where)).DisposeAsync())); }
}
