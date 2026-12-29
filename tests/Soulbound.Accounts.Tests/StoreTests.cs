using Soulbound.Gates;
using Soulbound.Testing;

namespace Soulbound.Accounts.Tests;

/// <summary>What every keeper of accounts must do, whether it writes to a database or not.</summary>
public abstract class StoreTests
{
    protected abstract Task<IAccounts> New(TimeSpan? entryLasts = null);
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

    public virtual async Task ASoulIsKeptAndAnOlderEntryCantWriteOverIt()
    {
        var a = await New(); var id = await Named(a, "ada", "Ada"); Assert.Null(await a.Kept(id)); var one = (await a.Enter(id))!; Assert.True(await a.Keep(one, new([1], [2]))); Assert.True(await a.Keep(one, new([3], [4])));
        var two = (await a.Enter(id))!; Assert.True(await a.Keep(two, new([5], [6]))); Assert.False(await a.Keep(one, new([7], [8]))); var kept = await a.Kept(id); Assert.Equal([5], kept!.Soul); Assert.Equal([6], kept.Life);
        Assert.False(await a.Keep(two with { Account = Guid.NewGuid() }, new([1], [1])));
    }

    public virtual async Task AModeratorCanTakeANameAway()
    {
        var a = await New(); var id = await Named(a, "ada", "Rude"); var e = await a.Enter(id); Assert.False(await a.Unname("nobody")); Assert.True(await a.Unname("rude"));
        Assert.Null(await a.Look(e!.Id)); Assert.Null(await a.Enter(id)); Assert.Null((await a.Find("ada"))!.Name); Assert.Equal(Called.Refused, await a.Call(id, "Rude", "rude")); Assert.Equal(Called.Done, await a.Call(id, "Nice", "nice"));
    }

    public virtual async Task AnOwnerCanHaveEverythingDeleted()
    {
        var a = await New(); var id = await Named(a, "ada", "Ada"); var e = await a.Enter(id); await a.Keep(e!, new([1], [2])); Assert.True(await a.Delete("ada")); Assert.False(await a.Delete("ada"));
        Assert.Null(await a.Find("ada")); Assert.Null(await a.Look(e!.Id)); Assert.Null(await a.Kept(id)); Assert.False(await a.Keep(e, new([1], [2]))); await Named(a, "ada", "Ada");
    }
}

public class PassingStoreTests : StoreTests
{
    protected override Task<IAccounts> New(TimeSpan? entryLasts = null) => Task.FromResult<IAccounts>(new PassingAccounts(entryLasts));
    [Fact] public override Task AnAccountHasOneSoulAndASignInNameIsThereOnce() => base.AnAccountHasOneSoulAndASignInNameIsThereOnce();
    [Fact] public override Task ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt() => base.ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt();
    [Fact] public override Task OnlyTheNewestEntryIsGood() => base.OnlyTheNewestEntryIsGood();
    [Fact] public override Task AnEntryEnds() => base.AnEntryEnds();
    [Fact] public override Task ASoulIsKeptAndAnOlderEntryCantWriteOverIt() => base.ASoulIsKeptAndAnOlderEntryCantWriteOverIt();
    [Fact] public override Task AModeratorCanTakeANameAway() => base.AModeratorCanTakeANameAway();
    [Fact] public override Task AnOwnerCanHaveEverythingDeleted() => base.AnOwnerCanHaveEverythingDeleted();
}

public class PostgresStoreTests(TestPostgres postgres) : StoreTests, IClassFixture<TestPostgres>
{
    protected override async Task<IAccounts> New(TimeSpan? entryLasts = null) => await PostgresAccounts.Open(postgres.New(), entryLasts);
    [PostgresFact] public override Task AnAccountHasOneSoulAndASignInNameIsThereOnce() => base.AnAccountHasOneSoulAndASignInNameIsThereOnce();
    [PostgresFact] public override Task ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt() => base.ANameIsGivenOnceAndNobodyElseCanHaveOneLikeIt();
    [PostgresFact] public override Task OnlyTheNewestEntryIsGood() => base.OnlyTheNewestEntryIsGood();
    [PostgresFact] public override Task AnEntryEnds() => base.AnEntryEnds();
    [PostgresFact] public override Task ASoulIsKeptAndAnOlderEntryCantWriteOverIt() => base.ASoulIsKeptAndAnOlderEntryCantWriteOverIt();
    [PostgresFact] public override Task AModeratorCanTakeANameAway() => base.AModeratorCanTakeANameAway();
    [PostgresFact] public override Task AnOwnerCanHaveEverythingDeleted() => base.AnOwnerCanHaveEverythingDeleted();

    [PostgresFact]
    public async Task AccountsOutliveAHardStopOfTheDatabase()
    {
        var where = postgres.New(); var a = await PostgresAccounts.Open(where); var who = (await a.Make("ada", [1]))!; await a.Call(who.Id, "Ada", "ada"); var e = (await a.Enter(who.Id))!; await a.Keep(e, new([1], [2])); await a.DisposeAsync();
        postgres.Stop(); postgres.Start(); await using var b = await PostgresAccounts.Open(where); Assert.Equal("Ada", (await b.Find("ada"))!.Name); Assert.Equal([2], (await b.Kept(who.Id))!.Life); Assert.True((await b.Enter(who.Id))!.Made > e.Made);
    }

    [PostgresFact]
    public async Task ProgramsMayStartTogether() { var where = postgres.New(); await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ => await (await PostgresAccounts.Open(where)).DisposeAsync())); }
}
