using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.Played;

public enum EventKind : byte { Hit = 1, Blow, Refused, Moved, Paid, Raised, Life }

/// <summary>Something one player has to hear of, whatever gets lost on the way. What the numbers mean depends on the kind.</summary>
/// <param name="Who">The creature or player it is about, or the number of the press that was refused.</param>
/// <param name="Bytes">For <see cref="EventKind.Life"/>, a part of the saved life; A is which part and B how many there are.</param>
public readonly record struct Event(EventKind Kind, int Who, float A = 0, float B = 0, float C = 0, string Text = "", ReadOnlyMemory<byte> Bytes = default);

/// <summary>
/// A few creatures of the open Sunfields and the players who fight them together, 20 updates a second. It has no network and no clock: <see cref="Step"/> moves its time, and whoever runs it brings what players sent with <see cref="Fighter.Hear"/>.
/// The same start and the same messages at the same moments always give the same fights.
/// </summary>
public sealed class PlayedRegion
{
    public const double Seconds = 0.05;
    /// <summary>How long a body stays in a fight after its player's connection is lost.</summary>
    public const double AdriftSeconds = 60;
    private readonly RegionDef _place;
    private readonly ulong _seed;
    private readonly SavedLuck _loot;
    private readonly List<Falling> _falling = [];
    private readonly Dictionary<(Beast, Fighter), double> _wounds = [];
    private int _steps;

    public ContentSet Content { get; }
    public Map Map { get; }
    internal Ground Ground { get; }
    public double Now => _steps * Seconds;
    public int Steps => _steps;
    public List<Beast> Beasts { get; } = [];
    public List<Fighter> Fighters { get; } = [];
    public Journal Journal { get; } = new();
    /// <summary>What players have to hear of.</summary>
    public event Action<Fighter, Event>? Told;
    /// <summary>How often something a player asked for wasn't possible, by what it was.</summary>
    public Dictionary<Press, int> RefusedPresses { get; } = [];
    public int RefusedSteps { get; private set; }

    public PlayedRegion(ContentSet content, Map map, ulong seed)
    {
        Content = content; Map = map; _seed = seed; _place = content.Regions["sunfields"]; _loot = new SavedLuck(seed * 41 + 5);
        Ground = new Ground(this);
        foreach (var h in map.Creatures) Beasts.Add(new Beast(this, Beasts.Count, Kind.Of(h.Kind), h.At, seed * 1009 + (ulong)Beasts.Count));
        Mind[] minds = [.. Beasts.Select(b => b.Mind)]; foreach (var m in minds) { m.Others = minds; m.Reset(); }
    }

    /// <summary>The game's rules, but nobody gives up. With two players it isn't settled whose word counts then, so this test leaves it out.</summary>
    public static ContentSet Rules(string dataFolder) { var c = ContentSet.Load(dataFolder); foreach (var d in c.Creatures.Values) d.GivesUp = null; return c; }

    /// <summary>A new life like the one the game's "--trained" start gives: Parry, Power Strike, Battle Cry and the level that takes, and one Revival potion, so that two can help each other up.</summary>
    public const string Revival = "revival_potion";
    public LifeState NewLife(string race)
    {
        var life = LifeEngine.Create(Content, Content.Races[race], 0);
        foreach (var id in new[] { "parry", "power_strike", "battle_cry" }) if (!life.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id, LastUsedMinute = life.ClockMinutes };
        LifeEngine.GainXp(life, Formulas.XpToReachFormLevel(Content.Config.Spec.Levels, Map.Player.TrainedLevel) - life.FormXp); life.Hp = LifeEngine.Derive(life).MaxHp;
        life.CurrentRegion = "sunfields"; life.VisitedRegions.Add("sunfields"); Outfit.Begin(life, null); life.Belongings!.Goods[Revival] = 1;
        return life;
    }

    public Fighter Join(string name, LifeState life, Vector2? at = null)
    {
        var seed = _seed * 7919 + (ulong)Fighters.Count * 104729; var fight = new LiveCombat(Content, life, _place, new SavedLuck(seed + 1), new SavedLuck(seed + 2)) { Shared = new SharedFight() };
        var f = new Fighter(this, Fighters.Count, name, fight, at ?? Map.Start + new Vector2(1.5f * Fighters.Count, 0)); Fighters.Add(f); return f;
    }

    public void Step()
    {
        _steps++;
        foreach (var b in Beasts) b.Step(Now, (float)Seconds);
        foreach (var f in Fighters) f.Catch(Now);
        _falling.RemoveAll(b => b.At < Now - Fighter.Patience - Seconds);
        foreach (var f in Fighters) if (f.Leaves(AdriftSeconds)) f.Leave();
    }

    // ---- blows ---------------------------------------------------------------------------

    internal void Launch(Falling blow) { _falling.Add(blow); foreach (var f in Fighters) f.Await(blow); }

    /// <summary>A creature was thrown off balance at a moment. A blade that would have landed later doesn't, for everyone who is still waiting for it. A spell already in the air does.</summary>
    internal void Stop(Beast b, double at) { foreach (var f in _falling) if (f.By == b && f.At > at && f.Move.Melee) f.Stopped = true; }

    internal void Struck(Fighter f, Falling blow, Blow came)
    {
        Tell(f, new Event(EventKind.Blow, blow.By.Number, (float)came.Damage, (float)came.Outcome, came.Staggers ? 1 : 0));
        Journal.Add(new(Now, What.Blow, blow.By.Number, blow.By.Turn, f.Number, came.Damage, (int)came.Outcome));
    }

    // ---- who hurt what, and who is paid ------------------------------------------------------

    internal void Healed(Beast b) { foreach (var key in _wounds.Keys.Where(k => k.Item1 == b).ToList()) _wounds.Remove(key); Journal.Add(new(Now, What.Healed, b.Number, b.Turn)); }

    internal void Wounded(Beast b, Fighter by, double damage)
    {
        _wounds[(b, by)] = _wounds.GetValueOrDefault((b, by)) + damage; b.Mind.Dealt(by, damage); Journal.Add(new(Now, What.Hurt, b.Number, b.Turn, by.Number, damage));
        if (b.Foe.Alive || b.Mood == Mood.Dead) return;
        b.Mind.Dies(); Pay(b);
    }

    /// <summary>
    /// Whoever did at least a fifth of all damage gets the whole experience and the kill, or whoever did most if nobody did that much. Coin is shared evenly, and each thing goes to one of them by luck.
    /// Someone who has fallen is paid too, as long as they can still be brought back.
    /// </summary>
    private void Pay(Beast b)
    {
        var hurt = Fighters.Select(f => (Who: f, Damage: _wounds.GetValueOrDefault((b, f)))).Where(h => h.Damage > 0).ToList(); var all = hurt.Sum(h => h.Damage); var share = Content.Config.Spec.DefeatCondition.MinDamageShare;
        var paid = hurt.Where(h => h.Damage >= share * all).ToList(); if (paid.Count == 0) paid = [hurt.MaxBy(h => h.Damage)];
        paid.RemoveAll(h => h.Who.Fight.LifeOver);
        var left = Loot.From(Content, b.Foe.Def, _loot); Journal.Add(new(Now, What.Left, b.Number, b.Turn, -1, left.Coin, Things(left)));
        var parts = paid.Select(_ => new Find()).ToList();
        if (paid.Count > 0)
        {
            foreach (var p in parts) p.Coin = left.Coin / paid.Count;
            for (var i = left.Coin % paid.Count; i > 0; i--) parts[_loot.Next(parts.Count)].Coin++;
            foreach (var (id, count) in left.Goods) for (var i = 0; i < count; i++) parts[_loot.Next(parts.Count)].Add(id, 1);
            foreach (var g in left.Gear) parts[_loot.Next(parts.Count)].Gear.Add(g);
        }
        foreach (var f in Fighters)
        {
            var i = paid.FindIndex(p => p.Who == f); var own = _wounds.GetValueOrDefault((b, f)); if (i >= 0) Journal.Add(new(Now, What.Share, b.Number, b.Turn, f.Number, parts[i].Coin, Things(parts[i])));
            if (f.Fight.Beaten(b.Foe, own, all - own, hurt.Count, i < 0 ? null : parts[i]) is { } owed) Over(f, owed);
        }
        Healed(b);
    }

    private static int Things(Find f) => f.Goods.Values.Sum() + f.Gear.Count;

    /// <summary>A fight is over for this player, or they were paid outside of one.</summary>
    internal void Over(Fighter f, EncounterSummary end)
    {
        Journal.Add(new(Now, What.Over, -1, 0, f.Number, end.Xp, end.Kills, end.Loot.Coin));
        Tell(f, new Event(EventKind.Paid, end.Kills, (float)end.Xp, end.Loot.Coin, end.LevelsGained, string.Join(',', end.NewSkills))); Tell(f, new Event(EventKind.Life, 0));
    }

    internal void Raised(Fighter f, Fighter by)
    {
        Journal.Add(new(Now, What.Raised, -1, 0, f.Number, by.Number));
        foreach (var each in new[] { f, by }) Tell(each, new Event(EventKind.Raised, f.Number, by.Number));
    }

    // ---- what players hear ---------------------------------------------------------------------

    internal void Tell(Fighter f, Event e) => Told?.Invoke(f, e);
    internal void Count(Fighter f, Press what) => RefusedPresses[what] = RefusedPresses.GetValueOrDefault(what) + 1;
    internal void Refused(Fighter f) { RefusedSteps++; Tell(f, new Event(EventKind.Moved, f.Moved, f.At.X, f.At.Y)); }
}
