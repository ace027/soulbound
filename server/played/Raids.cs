using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What players hear of a raid, see <see cref="EventKind.Raid"/>.</summary>
public enum RaidNews : byte
{
    /// <summary>The bell rings, and they will be here in A minutes.</summary>
    Bell = 1,
    /// <summary>They come. A is 1 if somebody mighty leads them.</summary>
    Begins,
    /// <summary>A creature did A harm to the guard of post C, or that guard to it.</summary>
    StrikesGuard, GuardStrikes,
    /// <summary>The one who leads them turns back. The text says of what kind they are.</summary>
    TurnsBack,
    /// <summary>It is over. A is 1 if this player has defended the town.</summary>
    Over,
}

/// <summary>How a raid stands, as one player sees it.</summary>
/// <param name="Coming">The bell has rung, and they are still on their way.</param>
/// <param name="Left">How many of them still fight.</param>
/// <param name="Share">How much of what it takes to have defended the town this player has done, in hundredths.</param>
/// <param name="Guards">The health of the guard at each post in hundredths, 0 for one who is down, or <see cref="Nobody"/>.</param>
public sealed record RaidView(bool Coming, byte Left, byte Share, byte[] Guards)
{
    public const byte Nobody = 255;
    internal const int Bytes = 8;
}

/// <summary>
/// Raids on the town of a region. There is one raid for the whole town: more of them come if more players are there when the bell rings, and whoever did enough to at least one of them has defended the town.
/// The guards win without help, so everybody may join, dress wounds or stay away. While nobody is near, nothing of it is played out, and it goes the way it always goes.
/// </summary>
public sealed class RaidGround
{
    /// <summary>As in the game played alone: from how far a raid is still played out, how far guards and raiders reach, and how long it waits for somebody to be there or for the last of them to turn back.</summary>
    public const float Near = 85, Reach = 2.8f;
    public const double AwaySeconds = 45, AloneSeconds = 20;
    private const double GuardSwing = 1.5;
    /// <summary>From how far the blows between guards and raiders are seen.</summary>
    private const float Seen = 70;
    /// <summary>The hour at which the day of a raid is over.</summary>
    private const double LastHour = 23;
    /// <summary>The guards need this long to walk to their posts.</summary>
    private const double WalkSeconds = 40;

    private readonly PlayedRegion _region;
    private readonly Vector3[] _posts;
    private readonly SavedLuck _dice;
    private readonly List<Beast> _foes = [];
    /// <summary>What each player has done so far, by name: to each raider and for the guards, in shares of a raider's health. Whoever leaves and comes back goes on with it.</summary>
    private readonly Dictionary<string, Dictionary<int, double>> _done = [];
    private const int ForGuards = -1;
    private readonly HashSet<string> _killed = [];
    /// <summary>Who has been at the gate since they came, and who has never gone farther from it than somebody who holds it.</summary>
    private readonly HashSet<string> _atGate = [], _stayed = [];
    /// <summary>What the last raid was: who held the gate alone against its Champion, and which guards were there.</summary>
    private string _heldBy = ""; private double[] _stood = [];
    private double _raidStrikesAt, _guardsStrikeAt, _awayFor, _aloneFor, _unmetFor, _rangAt = double.NegativeInfinity;
    private int _further;
    private bool _led;

    private ContentSet Content => _region.Content;
    private RaidRules Rules => Content.Quests.Rules.Raids;

    /// <summary>The raid under way.</summary>
    public Raid? Now { get; private set; }
    /// <summary>Those who came, the leader last.</summary>
    public IReadOnlyList<Beast> Foes => _foes;
    /// <summary>The day the bell last rang, and the last day whose raid was fought out.</summary>
    public int Rang { get; private set; } = -1;
    public int Over { get; private set; } = -1;
    private bool _mighty;

    internal RaidGround(PlayedRegion region) { _region = region; _dice = new(region.Seed * 53 + 7); _posts = [.. region.Map.Posts.Select(p => region.Map.Land.On(p))]; }

    private int Day => _region.Quests.Day;
    /// <summary>There is a raid today, and it isn't over yet.</summary>
    public bool Ahead => _posts.Length > 0 && Raids.On(Content, Day) && Over < Day && (Now is not null || _region.Hour < LastHour);
    /// <summary>The bell has rung for today's raid, and it hasn't begun yet.</summary>
    private bool Coming => Now is null && Rang == Day && Ahead;

    /// <summary>The bell has rung, or they are here.</summary>
    public bool Busy => Now is not null || Coming;
    /// <summary>Nobody steals from the people of Dawnwick or strikes them while raiders come. The other towns have nothing to do with it.</summary>
    internal bool Stops(Fighter f) => Busy && f.Life.Towns.Here == People.TownHome;

    /// <summary>Where a guard stands who has gone to their post.</summary>
    internal Vector3? On(string person) => (Now is not null || Coming && _region.Now > _rangAt + WalkSeconds) && Array.IndexOf(Rules.Guards, person) is >= 0 and var i && Now?.Guards[i] is null or >= 0 ? _posts[i] : null;

    private void Tell(Fighter f, RaidNews what, float a = 0, float b = 0, float c = 0, string text = "") => _region.Tell(f, new Event(EventKind.Raid, (int)what, a, b, c, text));
    private void TellAll(RaidNews what, float a = 0, string text = "") { foreach (var f in _region.Fighters) if (f.Here && (Map.Under(f.At) || Vector2.Distance(f.At, _region.Map.Town) < Heard)) Tell(f, what, a, text: text); }
    /// <summary>As far as the bell of Dawnwick is heard.</summary>
    private const float Heard = 900;
    private void TellNear(Vector3 at, RaidNews what, double harm, Beast b, int guard) { if (harm > 0) foreach (var f in _region.Fighters) if (f.Here && !f.Adrift && Vector3.Distance(f.Feet, at) < Seen) Tell(f, what, (float)harm, b.Number, guard); }

    // ---- who did what -------------------------------------------------------------------------------

    private void Adds(string who, int to, double share) { if (!_done.TryGetValue(who, out var done)) _done[who] = done = []; done[to] = done.GetValueOrDefault(to) + share; }
    internal void Struck(Beast b, Fighter by, double damage) { if (Now is not null && _foes.IndexOf(b) is >= 0 and var i) Adds(by.Name, i, damage / b.Foe.MaxHp); }
    internal void Kills(Fighter by) { if (Now is not null) _killed.Add(by.Name); }
    /// <summary>How much of what makes a defender this player has done. 1 is enough.</summary>
    public double ShareOf(string name) => _done.TryGetValue(name, out var done) ? done.Values.Max() / Rules.PartOfOne : 0;

    /// <summary>Blows that were stopped and wounds that were dressed, which each player's own fight knows of.</summary>
    private void Gather()
    {
        var one = _foes.Count == 0 ? 0 : _foes[0].Foe.MaxHp;
        foreach (var f in _region.Fighters) if (f.Fight.Shared is { ForTheTown: > 0 } fight) { if (Now is not null && one > 0) Adds(f.Name, ForGuards, fight.ForTheTown / one); fight.ForTheTown = 0; }
    }

    /// <summary>The gate is held alone by whoever never left it, with no other player there, and who did nearly all the harm to the Champion.</summary>
    private void Watch()
    {
        var near = _region.Fighters.Where(f => f.Here && Vector2.Distance(f.At, _posts[1].Down()) <= Forms.GateMeters).Select(f => f.Name).ToHashSet(); _atGate.UnionWith(near); _stayed.IntersectWith(near);
    }
    private string Held(Raid raid) => raid.ByAChampion && _atGate.Count == 1 && _stayed.FirstOrDefault() is { } name && _foes.FindIndex(b => b.Kind.Id == Rules.Champion) is >= 0 and var i && (!_foes[i].Foe.Alive || _foes[i].Foe.GaveUp)
        && 1 - Math.Max(0, _foes[i].Foe.Hp) / _foes[i].Foe.MaxHp - (_done.GetValueOrDefault(name)?.GetValueOrDefault(i) ?? 0) <= 1 - Forms.GateShare + 1e-6 ? name : "";
    private FormDeedValues Forms => Content.Config.Assumed.FormDeeds;

    // ---- one update -----------------------------------------------------------------------------------

    internal void Step()
    {
        if (_posts.Length == 0) return; Gather();
        foreach (var f in _region.Fighters) Settle(f);
        if (Now is not { } raid) { Wait(); return; }
        const double dt = PlayedRegion.Seconds; var late = Day != raid.Day || _region.Hour >= LastHour; var fought = _foes.Exists(b => b.Fought);
        if (!_region.Fighters.Exists(f => f.Here && !f.Fight.Fallen && Vector3.Distance(f.Feet, _posts[1]) < Near)) { if ((_awayFor += dt) >= AwaySeconds && !fought) { foreach (var b in _foes) if (!b.Foe.GaveUp) b.Mind.SendOff(); Ends(raid); } return; }
        Watch(); _awayFor = 0; if (late && !fought) { foreach (var b in _foes) if (!b.Foe.GaveUp) b.Mind.SendOff(); Ends(raid); return; }
        March(raid);
        // A leader whose host is beaten turns back, unless somebody has a fight with them. The guards alone would need half an hour for a champion.
        var solid = _foes.Where(b => b.Solid).ToList(); if (solid is not [{ Angry: false, Foe.GaveUp: false } last] || last.Kind.Id != Rules.Leader && last.Kind.Id != Rules.Champion) _aloneFor = 0;
        else if ((_aloneFor += dt) >= AloneSeconds) { last.Mind.SendOff(); TellAll(RaidNews.TurnsBack, text: last.Kind.Id); }
        // With nobody left to stand in their way they take what they came for and go.
        if (raid.Guards.All(g => g < 0) && !fought && solid.Count > 0) { if ((_unmetFor += dt) >= AwaySeconds) foreach (var b in solid) b.Mind.SendOff(); } else _unmetFor = 0;
        if (_foes.TrueForAll(b => !b.Solid)) Ends(raid);
    }

    /// <summary>The bell, and then they come.</summary>
    private void Wait()
    {
        if (!Ahead) return; var hour = _region.Hour; var comes = Raids.Hour(Content, _region.WorldSeed, Day);
        if (Rang != Day && hour >= Raids.BellHour(Content, _region.WorldSeed, Day) && hour < comes)
        {
            var town = _region.Fighters.Where(f => f.Here && (Vector2.Distance(f.At, _region.Map.Town) < _region.Map.TownRadius || Vector3.Distance(f.Feet, _posts[1]) < Near)).ToList();
            Rang = Day; _rangAt = _region.Now; _further = Math.Max(0, town.Count - 1); _led = town.Exists(f => f.Life.Stage >= Rules.LeaderFromStage); TellAll(RaidNews.Bell, (float)((comes - hour) / WorldClock.Hours * _region.DayMinutes));
        }
        if (Rang == Day && hour >= comes) Begin(Raids.Of(Content, _region.WorldSeed, Day, _further, _led, _region.Assaults.Free));
    }

    private void Begin(Raid raid)
    {
        Now = raid; _awayFor = _aloneFor = _unmetFor = 0; _done.Clear(); _killed.Clear(); _foes.Clear(); _atGate.Clear(); _stayed.Clear(); _stayed.UnionWith(_region.Fighters.Where(f => f.Here).Select(f => f.Name)); _heldBy = "";
        for (var i = 0; i < raid.Foes.Count; i++) if (_region.Comes(Kind.Of(raid.Foes[i]), _region.Map.RaidFrom + new Vector2((i % 3 - 1) * 1.8f, -(i / 3) * 2.4f), 0, new(Errand.Raid)) is { } b) _foes.Add(b);
        Watch(); TellAll(RaidNews.Begins, raid.ByAChampion ? 1 : 0);
    }

    private void Ends(Raid raid) { Gather(); _heldBy = Held(raid); _stood = raid.Guards; Now = null; Over = raid.Day; _mighty = raid.ByAChampion; foreach (var f in _region.Fighters) Settle(f, seen: f.Here); }

    /// <summary>What the last raid means for one player: whether they defended the town, and that nobody can get ready for it any more. Their life says for which day that is done, so it never comes twice.</summary>
    /// <param name="seen">They were in the world when it ended.</param>
    private void Settle(Fighter f, bool seen = false)
    {
        if (seen) _toHear.Add(f.Name); if (Now is not null || Over < 0 || f.Life.Quests.LastRaid >= Over || f.Gone || f.Over || f.Fight.LifeOver || !f.Fight.AtPeace && !f.Fight.Fallen) return;
        var share = ShareOf(f.Name); var end = f.Fight.RaidOver(new Raid { Day = Over, ByAChampion = _mighty, Guards = _stood }, share >= 1, share, _killed.Contains(f.Name), f.Name == _heldBy); if (end.Earned is { } sum) _region.Grounds.Taught(f, sum);
        foreach (var q in f.Life.Quests.Held.Where(q => Quests.Def(f.Life, q).Raid && !Quests.Choosing(f.Life, q)).ToList()) f.Fight.NoLongerPossible(q);
        if (Over == Day) f.Life.Quests.Board.RemoveAll(id => Content.Quests.ById[id].Raid);
        _region.Tell(f, new Event(EventKind.Life, 0)); if (_toHear.Remove(f.Name) || end.Defended) Tell(f, RaidNews.Over, end.Defended ? 1 : 0);
    }
    private readonly HashSet<string> _toHear = [];

    internal void Joined(Fighter f) => Settle(f);

    // ---- raiders and guards ------------------------------------------------------------------------------

    private void March(Raid raid)
    {
        var standing = Enumerable.Range(0, _posts.Length).Where(i => raid.Guards[i] > 0).ToList();
        // Each goes for the guard next to it. Whoever a player keeps busy, or who comes near one, minds the player.
        foreach (var b in _foes) b.Mind.Orders = !b.Foe.Fights ? null : standing.Count > 0 ? _posts[standing.MinBy(i => Vector3.Distance(_posts[i], b.Feet))] : _posts[1];
        if (_raidStrikesAt <= _region.Now)
        {
            _raidStrikesAt = _region.Now + Content.Config.Assumed.Combat.CreatureAttackIntervalSeconds;
            foreach (var b in _foes) if (b.Mind.Free) foreach (var i in standing) if (Vector3.Distance(_posts[i], b.Feet) < Reach) { b.Mind.Swing(_posts[i]); TellNear(b.Feet, RaidNews.StrikesGuard, Raids.StrikesGuard(Content, raid, b.Foe, i, Variance), b, i); break; }
        }
        if (_guardsStrikeAt > _region.Now) return; _guardsStrikeAt = _region.Now + GuardSwing;
        foreach (var i in standing) if (_foes.Where(b => b.Solid && b.Foe.Fights && Vector3.Distance(b.Feet, _posts[i]) < Reach).MinBy(b => b.Foe.Hp) is { } b)
        {
            var harm = Raids.GuardStrikes(Content, raid, i, b.Foe, Variance); TellNear(b.Feet, RaidNews.GuardStrikes, harm, b, i); if (harm > 0) foreach (var f in _region.Fighters) f.Fight.GuardHelps(b.Foe, i); _region.WoundedByTown(b, harm, _posts[i]);
        }
    }
    private double Variance() => 1 + (_dice.NextDouble() * 2 - 1) * Content.Config.Assumed.Combat.DamageVariance;

    // ---- what players do and see -----------------------------------------------------------------------------

    /// <summary>A player dresses the wounds of a guard who stands beside them.</summary>
    internal QuestUse Dress(Fighter f, string guard)
    {
        if (Now is not { } raid || Array.IndexOf(Rules.Guards, guard) is not (>= 0 and var i) || Vector3.Distance(_posts[i], f.Feet) > Townsfolk.Reach + Townsfolk.Lets) return QuestUse.NotHere;
        var use = QuestUse.NotNow; f.Do(() => use = f.Fight.DressWounds(i, raid)); return use;
    }

    internal RaidView? Look(Fighter f) => Now is null && !Coming ? null : new(Now is null, (byte)_foes.Count(b => Now is not null && b.Foe.Alive && b.Solid), (byte)Math.Clamp(Math.Floor(ShareOf(f.Name) * 100), 0, 100), Now is null ? [] : [.. Now.Guards.Select(g => g < 0 ? RaidView.Nobody : (byte)Math.Clamp(Math.Ceiling(g * 100), 0, 100))]);

    // ---- kept with the world -----------------------------------------------------------------------------------

    private HashSet<string>[] Named => [_killed, _atGate, _stayed];

    internal void Write(BinaryWriter w)
    {
        w.Write(Rang); w.Write(_further); w.Write(_led); w.Write(Over); w.Write(_mighty); w.Write(_done.Count); foreach (var (name, done) in _done) { w.Write(name); w.Write(done.Count); foreach (var (to, share) in done) { w.Write(to); w.Write(share); } }
        foreach (var some in Named) { w.Write(some.Count); foreach (var name in some) w.Write(name); } w.Write(_heldBy); w.Write(_stood.Length); foreach (var g in _stood) w.Write(g); w.Write(Now is not null); if (Now is not { } raid) return;
        w.Write(raid.Day); w.Write(raid.ByAChampion); w.Write(raid.Guards.Length); foreach (var g in raid.Guards) w.Write(g);
        w.Write(_foes.Count); foreach (var b in _foes) { w.Write(b.Kind.Id); w.Write(b.At.X); w.Write(b.At.Y); w.Write(b.Yaw); w.Write(b.Foe.Hp); w.Write(b.Solid && !b.Foe.GaveUp); }
    }

    internal void Read(BinaryReader r)
    {
        Rang = r.ReadInt32(); _further = r.ReadInt32(); _led = r.ReadBoolean(); Over = r.ReadInt32(); _mighty = r.ReadBoolean(); for (var n = r.ReadInt32(); n > 0; n--) { var name = r.ReadString(); for (var k = r.ReadInt32(); k > 0; k--) Adds(name, r.ReadInt32(), r.ReadDouble()); }
        foreach (var some in Named) for (var n = r.ReadInt32(); n > 0; n--) some.Add(r.ReadString()); _heldBy = r.ReadString(); _stood = new double[r.ReadInt32()]; for (var i = 0; i < _stood.Length; i++) _stood[i] = r.ReadDouble(); if (!r.ReadBoolean()) return;
        Now = new Raid { Day = r.ReadInt32(), ByAChampion = r.ReadBoolean(), Guards = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadDouble())] };
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var kind = r.ReadString(); var at = new Vector2(r.ReadSingle(), r.ReadSingle()); var yaw = r.ReadSingle(); var hp = r.ReadDouble(); var stands = r.ReadBoolean(); if (_region.Comes(Kind.Of(kind), at, yaw, new(Errand.Raid)) is not { } b) continue;
            _foes.Add(b); if (stands) b.Foe.Hp = Math.Clamp(hp, 1, b.Foe.MaxHp); else b.Mind.Vanish();   // where it stands in the list says who has struck it
        }
    }
}
