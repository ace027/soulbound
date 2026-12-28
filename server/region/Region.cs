using System.Diagnostics;
using System.Numerics;
using Soulbound.Regions.Ground;
using Soulbound.Regions.Saving;
using Soulbound.Rules;

namespace Soulbound.Regions;

public readonly record struct ActionResult(int Player, int ActionId, int Hits, double Damage);
/// <summary>A player who comes in, as saved: from another region, or when a server starts again. See <see cref="PlayerRecord"/>.</summary>
public readonly record struct Arrival(int Player, byte[] Record);
/// <summary>A player who went over the border. The record already holds their place in the region they go to.</summary>
public readonly record struct Departure(int Player, int To, byte[] Record);

/// <summary>One hit, by and on whoever. Fell: it took the last of their health.</summary>
public readonly record struct Hit(int From, int To, double Damage, bool Fell);

/// <summary>What happened in the region so far.</summary>
public sealed record Totals(long Actions, long PlayerHits, long SquadHits, long CreatureHits, long StatChanges, long WorldChangeActions, long ThingsChanged, long Falls, long Deaths, long Levels, long Skills, long Evolutions)
{
    public static Totals operator -(Totals a, Totals b) => new(a.Actions - b.Actions, a.PlayerHits - b.PlayerHits, a.SquadHits - b.SquadHits, a.CreatureHits - b.CreatureHits, a.StatChanges - b.StatChanges,
        a.WorldChangeActions - b.WorldChangeActions, a.ThingsChanged - b.ThingsChanged, a.Falls - b.Falls, a.Deaths - b.Deaths, a.Levels - b.Levels, a.Skills - b.Skills, a.Evolutions - b.Evolutions);
}

/// <summary>
/// One region of the world, updated 20 times a second. The seed and the inputs of every update decide everything, so the same inputs always give the same region.
/// It knows nothing of the network, the clock or saving; the server around it does. Not safe to use from two threads.
/// </summary>
public sealed class Region
{
    // Assumptions for the load test, not game rules: the spec gives no speeds, ranges or soldier stats.
    private const float Tick = 1f / Scenario.UpdatesPerSecond, PlayerSpeed = 6, SquadSpeed = 4, CreatureSpeed = 5, IdleSpeed = 1.5f;
    private const float AimRange = 20, AimRadius = 10, SquadSight = 40, SquadReach = 12, CreatureSight = 30, CreatureReach = 3;
    private const int BurstTargets = 5, ThinkEvery = 10, SquadHitEvery = 20, CreatureHitEvery = 30, SoldierLevel = 10, MostNeighbours = 256, FallsPerDeath = 50, MostXpToGo = 250, OrderEvery = 400;
    private const string SoldierTier = "common", RegionId = "verdant_deep";

    private readonly ContentSet _c;
    private readonly Random _rng;
    private readonly ActionLog? _log;
    private readonly StepTimes _times;
    private readonly Fighter[] _all;
    private readonly Grid _grid = new(Scenario.Size);
    private readonly Fighter[] _targets = new Fighter[BurstTargets], _neighbours = new Fighter[MostNeighbours];
    private readonly List<Input> _actions = [];
    private readonly List<ActionResult> _results = [];
    private readonly List<Gain> _gains = [];
    private readonly List<Departure> _departures = [];
    private readonly PlayerRecord _records = new();
    private readonly Random _gifts;
    private readonly double[] _owed = new double[Enum.GetValues<GainKind>().Length];
    private readonly List<Hit> _hits = [];
    private readonly CreatureTierStats _soldier;
    private readonly double _soldierLevelFactor;
    private readonly bool _tookOver;
    private long _actionCount, _playerHits, _squadHits, _creatureHits, _statChanges, _worldChangeActions, _thingsChanged, _falls, _deaths, _levels, _skills, _evolutions;

    public Scenario Scenario { get; }
    public IGround Ground { get; }
    /// <summary>How many updates have finished.</summary>
    public int Updates { get; private set; }
    public IReadOnlyList<Player> Players { get; }
    public IReadOnlyList<Squad> Squads { get; }
    public IReadOnlyList<Creature> Creatures { get; }
    /// <summary>Everyone, by id. For looking up who is near a point, use <see cref="Grid"/>.</summary>
    public IReadOnlyList<Fighter> Everyone => _all;
    public Grid Grid => _grid;
    /// <summary>What the last update's actions did and what players gained in it.</summary>
    public IReadOnlyList<ActionResult> Results => _results;
    public IReadOnlyList<Gain> Gains => _gains;
    /// <summary>Who left in the last update.</summary>
    public IReadOnlyList<Departure> Departures => _departures;
    /// <summary>Every hit of the last update, for telling those who are near.</summary>
    public IReadOnlyList<Hit> Hits => _hits;
    public Totals Totals => new(_actionCount, _playerHits, _squadHits, _creatureHits, _statChanges, _worldChangeActions, _thingsChanged, _falls, _deaths, _levels, _skills, _evolutions);

    /// <param name="empty">Start without players. They come in as arrivals in the first update, when a server takes over from one that stopped.</param>
    public Region(ContentSet content, Scenario scenario, int seed, IGround? ground = null, ActionLog? log = null, StepTimes? times = null, bool empty = false)
    {
        _c = content; Scenario = scenario; _rng = new Random(seed); _gifts = new Random(~seed); _log = log; _times = times ?? new StepTimes(); _tookOver = empty;
        Ground = ground ?? new OpenField(seed);
        _soldier = content.Config.Assumed.Combat.CreatureTiers[SoldierTier];
        _soldierLevelFactor = Formulas.LevelFactor(content.Config.Spec.Levels, SoldierLevel);

        var players = new Player[scenario.Players]; var squads = new List<Squad>(); var creatures = new List<Creature>();
        var races = content.Races.Values.ToArray();
        var kinds = content.SimulatedCreatures.Where(d => d.Regions.Contains(RegionId) && d.Tier is "lesser" or "common").ToArray();
        (float X, float Z) Near(Fight f, float shift = 0)
        {
            var angle = _rng.NextSingle() * MathF.Tau; var r = MathF.Sqrt(_rng.NextSingle()) * f.Radius;
            return (f.X + shift + r * MathF.Cos(angle), f.Z + r * MathF.Sin(angle));
        }
        foreach (var f in scenario.Fights)
            for (var i = 0; i < f.Players; i++)
            {
                var side = f.Battle ? i % 2 : 0; var (x, z) = Near(f, f.Battle ? SideShift(side) : 0);
                var life = LifeEngine.Create(content, races[_rng.Next(races.Length)], 0);
                LifeEngine.GainXp(life, _rng.NextDouble() * 3000);   // a mix of levels
                if (scenario.NearEvolution) StartNearEvolution(life);
                life.Hp = LifeEngine.Derive(life).MaxHp; var id = f.FirstPlayer + i;
                players[id] = new Player { Id = id, Side = side, Radius = 0.5f, Life = life, X = x, Z = z, Present = !empty };
            }
        for (var id = 0; id < players.Length; id++) players[id] ??= new Player { Id = id, Side = 0, Radius = 0.5f, Life = LifeEngine.Create(content, races[0], 0), Present = false };
        foreach (var f in scenario.Fights)
            for (var i = 0; i < f.SquadsPerSide * 2; i++)
            {
                var side = i % 2; var (x, z) = Near(f, SideShift(side)); var hp = _soldier.Hp * _soldierLevelFactor * Squad.Soldiers;
                squads.Add(new Squad { Id = players.Length + squads.Count, Side = side, Radius = 1.5f, MaxHp = hp, Hp = hp, Armor = _soldier.Armor * _soldierLevelFactor, X = x, Z = z, Fight = f, HomeX = x, HomeZ = z, ReadyAt = i % SquadHitEvery });
            }
        void AddCreature(float x, float z, bool fights)
        {
            var foe = Combat.MakeFoe(content, kinds[_rng.Next(kinds.Length)], 5 + _rng.Next(11));
            creatures.Add(new Creature { Id = players.Length + squads.Count + creatures.Count, Side = 2, Radius = 0.7f, Foe = foe, Fights = fights, X = x, Z = z, HomeX = x, HomeZ = z, GoalX = x, GoalZ = z, ReadyAt = creatures.Count % CreatureHitEvery });
        }
        foreach (var f in scenario.Fights) for (var i = 0; i < f.Creatures; i++) { var (x, z) = Near(f); AddCreature(x, z, true); }
        while (creatures.Count < scenario.Creatures) AddCreature((_rng.NextSingle() - 0.5f) * (Scenario.Size - 100), (_rng.NextSingle() - 0.5f) * (Scenario.Size - 100), false);

        Players = players; Squads = squads; Creatures = creatures;
        _all = [.. players, .. squads, .. creatures];
        _grid.Rebuild(_all);
    }

    /// <summary>The two sides of a battle stand a little apart but mingle.</summary>
    public static float SideShift(int side) => side == 0 ? -5 : 5;

    /// <summary>Puts a new life at the 10th form level that lets it evolve, less up to about as much XP as a player here earns in five minutes.</summary>
    private void StartNearEvolution(LifeState l)
    {
        var gate = _c.Config.Spec.Levels.StageGates[0];
        LifeEngine.GainXp(l, Formulas.XpToReachFormLevel(_c.Config.Spec.Levels, gate) - l.XpEarned - _gifts.NextDouble() * MostXpToGo);
    }

    /// <summary>Plays one update. Arrivals come in first. Inputs of one player are used in order. Actions happen after everyone has moved. Whoever crossed a border leaves at the end.</summary>
    public void Update(ReadOnlySpan<Input> inputs, IReadOnlyList<Arrival>? arrivals = null)
    {
        _results.Clear(); _gains.Clear(); _hits.Clear(); _actions.Clear(); _departures.Clear();
        var t = Stopwatch.GetTimestamp();
        if (arrivals is not null) foreach (var a in arrivals) Arrive(a);
        t = _times.Add(Step.Saving, t);
        foreach (var input in inputs)
        {
            if (!_all[input.Player].Present) throw new ArgumentException($"player {input.Player} is not here");
            _log?.Add(Updates, input);
            if (input.Action != ActionKind.None) { _actions.Add(input); continue; }
            var length = MathF.Sqrt(input.X * input.X + input.Z * input.Z); var shorten = length > 1 ? 1 / length : 1;
            var p = (Player)_all[input.Player]; p.MoveX = input.X * shorten; p.MoveZ = input.Z * shorten;
        }
        t = _times.Add(Step.Log, t);
        Ground.Update(Updates);
        t = _times.Add(Step.WorldChanges, t);
        foreach (var c in Creatures) Think(c);
        t = _times.Add(Step.Creatures, t);
        Ground.FindWays();
        foreach (var s in Squads) Think(s);
        t = _times.Add(Step.Squads, t);
        foreach (var p in Players) if (p.Present) { p.X += p.MoveX * PlayerSpeed * Tick; p.Z += p.MoveZ * PlayerSpeed * Tick; }
        Collide();
        t = _times.Add(Step.Move, t);

        foreach (var action in _actions) Act((Player)_all[action.Player], action);   // times its own stats and world changes
        foreach (var s in Squads) if (Updates >= s.ReadyAt && InReach(s, s.Target, SquadReach)) { _squadHits++; s.ReadyAt = Updates + SquadHitEvery; Strike(s, s.Target!, _soldier.Power, _soldierLevelFactor); }
        foreach (var c in Creatures) if (Updates >= c.ReadyAt && InReach(c, c.Target, CreatureReach)) { _creatureHits++; c.ReadyAt = Updates + CreatureHitEvery; Strike(c, c.Target!, _c.Config.Assumed.Combat.CreatureTiers[c.Foe.Def.Tier].Power, c.Foe.Lf); }
        t = _times.Add(Step.Combat, t);
        if (Scenario.PlannedGains is { } plan) HandOut(plan);
        if (Scenario.Borders is { } borders && Updates < Scenario.BordersCloseAt) foreach (var p in Players) if (p.Present && Over(p, borders) is var to and >= 0) Leave(p, to);
        _times.Add(Step.Saving, t);
        Updates++;
    }

    // ---- creatures and squads -------------------------------------------------

    private void Think(Creature c)
    {
        if (!c.Fights)
        {
            if ((Updates + c.Id) % 200 == 0) { c.GoalX = c.HomeX + (_rng.NextSingle() - 0.5f) * 30; c.GoalZ = c.HomeZ + (_rng.NextSingle() - 0.5f) * 30; }
            Go(c, c.GoalX, c.GoalZ, IdleSpeed);
            return;
        }
        if ((Updates + c.Id) % ThinkEvery == 0)
        {
            var angry = c.AngryAt >= 0 && c.AngryAt < Players.Count ? Players[c.AngryAt] : null;
            c.Target = angry is not null && InReach(c, angry, CreatureSight) ? angry : _grid.Nearest(c.X, c.Z, CreatureSight, c.Side, true, _targets.AsSpan(0, 1)) > 0 ? _targets[0] : null;
        }
        if (c.Target is null) Go(c, c.HomeX, c.HomeZ, CreatureSpeed);
        else if (!InReach(c, c.Target, CreatureReach * 0.5f)) Go(c, c.Target.X, c.Target.Z, CreatureSpeed);
    }

    private static void Go(Fighter f, float goalX, float goalZ, float speed)
    {
        float dx = goalX - f.X, dz = goalZ - f.Z, d = MathF.Sqrt(dx * dx + dz * dz), go = MathF.Min(speed * Tick, d);
        if (d > 0.1f) { f.X += dx / d * go; f.Z += dz / d * go; }
    }

    private void Think(Squad s)
    {
        if ((Updates + s.Id) % ThinkEvery == 0) s.Target = _grid.Nearest(s.X, s.Z, SquadSight, s.Side, false, _targets.AsSpan(0, 1)) > 0 ? _targets[0] : null;
        var chases = !Scenario.SquadsMarch && s.Target is not null;
        if (Scenario.SquadsMarch) Order(s); else if (InReach(s, s.Target, SquadReach * 0.8f)) return;
        var (x, z) = Ground.Way(s.Id - Players.Count, s.X, s.Z, chases ? s.Target!.X : s.HomeX, chases ? s.Target!.Z : s.HomeZ);
        s.X += x * SquadSpeed * Tick; s.Z += z * SquadSpeed * Tick;
    }

    /// <summary>Every 20 seconds a marching squad is sent somewhere else, in turn to the battlefield and 25 to 110 m behind it. Half of them start each way.</summary>
    private void Order(Squad s)
    {
        if ((Updates + s.Id * 7) % OrderEvery != 0) return;
        var back = ((Updates + s.Id * 7) / OrderEvery + s.Id) % 2 == 0; var f = s.Fight;
        s.HomeX = f.X + (_rng.NextSingle() - 0.5f) * (back ? 120 : 2 * f.Radius);
        s.HomeZ = f.Z + (back ? 25 + _rng.NextSingle() * 85 : (_rng.NextSingle() - 0.5f) * 2 * f.Radius);
    }

    private static bool InReach(Fighter a, Fighter? b, float reach)
    {
        if (b is not { Present: true }) return false;
        float dx = a.X - b.X, dz = a.Z - b.Z, far = reach + a.Radius + b.Radius;
        return dx * dx + dz * dz <= far * far;
    }

    // ---- movement ---------------------------------------------------------------

    private void Collide()
    {
        _grid.Rebuild(_all);
        foreach (var f in _all)
        {
            if (!f.Present) continue;
            var n = _grid.Around(f.X, f.Z, f.Radius + 1.5f, _neighbours);
            for (var i = 0; i < n; i++)
            {
                var o = _neighbours[i];
                if (o.Id <= f.Id) continue;   // each pair once
                float dx = o.X - f.X, dz = o.Z - f.Z, apart = f.Radius + o.Radius, d2 = dx * dx + dz * dz;
                if (d2 >= apart * apart) continue;
                var d = MathF.Sqrt(d2);
                if (d < 1e-4f) { dx = 1; dz = 0; d = 1; d2 = 0; }
                var push = (apart - MathF.Sqrt(d2)) / 2;
                f.X -= dx / d * push; f.Z -= dz / d * push; o.X += dx / d * push; o.Z += dz / d * push;
            }
        }
        foreach (var f in _all)
        {
            if (!f.Present) continue;
            float x = f.X, z = f.Z;
            Ground.PushOut(ref x, ref z, f.Radius); KeepInside(ref x, ref z);
            f.X = x; f.Z = z;
        }
    }

    /// <summary>Everyone stops at the edge. A player who reaches an edge with a region behind it leaves at the end of the update: see <see cref="Over"/>.</summary>
    private static void KeepInside(ref float x, ref float z)
    {
        const float edge = Scenario.Size / 2;
        x = Math.Clamp(x, -edge, edge); z = Math.Clamp(z, -edge, edge);
    }

    // ---- arriving and leaving ----------------------------------------------------

    /// <summary>Whoever crosses a border starts this far inside, so that a small push doesn't send them straight back.</summary>
    private const float Inside = 1;

    private void Arrive(in Arrival a)
    {
        var p = (Player)_all[a.Player];
        if (p.Present) throw new InvalidOperationException($"player {p.Id} arrived twice");
        _records.Read(_c, a.Record, p, Updates); p.Present = true;
        _log?.Add(Updates, EntryKind.Arrived, p.Id, a.Record);
        if (_tookOver && Updates == 0) p.MaySkip = true;
    }

    /// <summary>The region a player at the edge goes to, or -1.</summary>
    private static int Over(Player p, Borders b)
    {
        const float edge = Scenario.Size / 2;
        return p.X <= -edge ? b.West : p.X >= edge ? b.East : p.Z <= -edge ? b.North : p.Z >= edge ? b.South : -1;
    }

    private void Leave(Player p, int to)
    {
        const float across = Scenario.Size - Inside, edge = Scenario.Size / 2;
        if (p.X <= -edge) p.X += across; else if (p.X >= edge) p.X -= across; else p.Z += p.Z <= -edge ? across : -across;
        p.Crossings++; p.Present = false;
        foreach (var s in Squads) if (s.Target == p) s.Target = null;
        foreach (var c in Creatures) { if (c.Target == p) c.Target = null; if (c.AngryAt == p.Id) c.AngryAt = -1; }
        var record = _records.Write(p, Updates + 1);
        _departures.Add(new Departure(p.Id, to, record)); _log?.Add(Updates, EntryKind.Left, p.Id, record, to);
    }

    // ---- planned gains -----------------------------------------------------------

    /// <summary>Gives random players what the plan says is due. They are real gains: the player really has the level or skill afterwards.</summary>
    private void HandOut(GainRates plan)
    {
        var here = 0; foreach (var p in Players) if (p.Present) here++;
        if (here == 0) return;
        foreach (var (kind, rate) in (ReadOnlySpan<(GainKind, double)>)[(GainKind.Level, plan.Levels), (GainKind.Skill, plan.Skills), (GainKind.Evolution, plan.Evolutions), (GainKind.Death, plan.Deaths)])
            for (_owed[(int)kind - 1] += here * rate / (3600.0 * Scenario.UpdatesPerSecond); _owed[(int)kind - 1] >= 1 && GiveSomeone(kind); _owed[(int)kind - 1]--) { }
    }

    /// <summary>Returns false if nobody can have it now, such as an evolution before anyone has acted. Then it stays due.</summary>
    private bool GiveSomeone(GainKind kind)
    {
        for (var tries = 0; tries < 50; tries++) { var p = Players[_gifts.Next(Players.Count)]; if (p.Present && Give(p, kind)) return true; }
        return false;
    }

    private bool Give(Player p, GainKind kind)
    {
        var l = p.Life; var levels = _c.Config.Spec.Levels;
        switch (kind)
        {
            case GainKind.Level: GiveXp(p, Formulas.XpToNextLevel(levels, l.FormLevel) - l.FormXp); return true;
            case GainKind.Death: p.Deaths++; _deaths++; Gained(p, GainKind.Death, p.Deaths); return true;
            case GainKind.Skill:
                var skill = _c.SimulatedSkills.ElementAt(_gifts.Next(_c.SimulatedSkills.Count())).Id;
                if (l.Skills.ContainsKey(skill)) return false;
                l.Skills[skill] = new SkillState { Id = skill, LastUsedMinute = l.ClockMinutes }; l.SkillsUnlocked++; l.EarnedThisLife.Add(skill); NewSkill(p, skill);
                return true;
            default:   // enough XP to evolve at their next action
                if (LifeEngine.AtGate(l) || Formulas.GateToLeaveStage(levels, l.Stage) is not { } gate || !l.Race.Forms.Any(f => f.Stage == l.Stage + 1 && f.From.Contains(l.FormId) && LifeEngine.RuleHolds(l, f.Rule))) return false;
                GiveXp(p, Formulas.XpToReachFormLevel(levels, gate) - Formulas.XpToReachFormLevel(levels, l.FormLevel) - l.FormXp);
                return true;
        }
    }

    private void GiveXp(Player p, double xp)
    {
        _log?.Add(new LogEntry { Update = Updates, Kind = EntryKind.Xp, Who = p.Id, A = xp });
        if (LifeEngine.GainXp(p.Life, xp) is var gained and > 0) { _levels += gained; Gained(p, GainKind.Level, p.Life.LifeLevel); }
    }

    // ---- fighting ----------------------------------------------------------------

    private void Act(Player me, in Input action)
    {
        float dx = action.X - me.X, dz = action.Z - me.Z, d = MathF.Sqrt(dx * dx + dz * dz), shorten = d > AimRange ? AimRange / d : 1;
        float x = me.X + dx * shorten, z = me.Z + dz * shorten;
        var most = action.Action == ActionKind.Burst ? BurstTargets : 1;
        var power = action.Action == ActionKind.Burst ? _c.Skills["ember_touch"].Power!.Value : _c.Config.Assumed.Combat.BasicAttackPower;
        var hits = _grid.Nearest(x, z, AimRadius, me.Side, false, _targets.AsSpan(0, most));
        var attack = LifeEngine.Derive(me.Life).AttackScalar; double damage = 0; var first = hits > 0 ? _targets[0] : null;
        for (var i = 0; i < hits; i++) { _playerHits++; damage += Strike(me, _targets[i], power, attack); }
        me.Actions++; me.LastAction = action.ActionId; me.MaySkip = false; _actionCount++;
        _results.Add(new ActionResult(me.Id, action.ActionId, hits, damage));

        var t = Stopwatch.GetTimestamp(); var start = t;
        if (action.ChangesWorld) { _worldChangeActions++; _thingsChanged += Ground.Change(me.Id, x, z); t = _times.Add(Step.WorldChanges, t); }
        if (first is not null) t = Learn(me, action.Action, first, t);
        _times.Take(Step.Combat, t - start);
    }

    /// <summary>One hit, whoever deals it. Damage and Will follow the Numbers tab; blocks, dodges, resistances and spirit bands are left out.</summary>
    private double Strike(Fighter from, Fighter to, double power, double attackScalar)
    {
        var spec = _c.Config.Spec; double damage, gained = 0, mine = 0;
        switch (to)
        {
            case Player p:
                var theirs = LifeEngine.Derive(p.Life);
                damage = Formulas.Damage(spec.Combat, power, attackScalar, Formulas.Mitigation(spec.Combat, theirs.Armor, theirs.LevelFactor));
                p.Hp -= damage; p.Life.Bump(Counters.DamageTaken, damage);
                gained = AddWill(p, theirs, Formulas.WillFromDamage(spec.Will, damage, theirs.MaxHp, p.Hp / theirs.MaxHp));
                break;
            case Squad s:
                damage = Formulas.Damage(spec.Combat, power, attackScalar, Formulas.Mitigation(spec.Combat, s.Armor, _soldierLevelFactor));
                s.Hp -= damage; gained = Math.Min(s.Morale, damage / s.MaxHp); s.Morale -= gained;
                break;
            case Creature c:
                damage = Formulas.Damage(spec.Combat, power, attackScalar, Formulas.Mitigation(spec.Combat, c.Foe.Armor, c.Foe.Lf));
                c.Hp -= damage; c.AngryAt = from.Id;
                break;
            default: throw new InvalidOperationException();
        }
        _statChanges += 2;   // health, and Will, morale or whom a creature is angry at
        if (from is Player me) { mine = AddWill(me, LifeEngine.Derive(me.Life), spec.Will.Hit); _statChanges++; }
        _log?.Add(new LogEntry { Update = Updates, Kind = EntryKind.Hit, Who = from.Id, Other = to.Id, A = damage, B = gained, C = mine });
        var fell = to.Hp <= 0; _hits.Add(new Hit(from.Id, to.Id, damage, fell));
        if (fell) Fall(to, from as Player);
        return damage;
    }

    private double AddWill(Player p, Stats stats, double amount)
    {
        var before = p.Will;
        p.Will = Math.Max(before, Math.Min(Formulas.MaxWill(_c.Config.Spec.Will, stats.Resolve), before + amount));
        return p.Will - before;
    }

    /// <summary>
    /// Whoever runs out of health is helped up on the spot at once, so the crowd stays the same size. Players here fall about once a second, far more than in a real fight,
    /// so only every 50th fall of a player counts as a death, which is a permanent event that must be saved.
    /// </summary>
    private void Fall(Fighter f, Player? by)
    {
        switch (f)
        {
            case Player p:
                p.Hp = LifeEngine.Derive(p.Life).MaxHp; p.Will = 0; p.Falls++; _falls++;
                if (p.Falls % FallsPerDeath == 0 && Scenario.PlannedGains is null) { p.Deaths++; _deaths++; Gained(p, GainKind.Death, p.Deaths); }
                break;
            case Squad s: s.Hp = s.MaxHp; s.Morale = 1; break;
            case Creature c: c.Hp = c.Foe.MaxHp; c.AngryAt = -1; break;
        }
        _log?.Add(new LogEntry { Update = Updates, Kind = EntryKind.BackUp, Who = f.Id, A = f.Hp });
        if (by is null) return;
        by.Life.Bump(Counters.Kills); by.Life.Bump(Counters.FormKills);
        if (f is Creature dead) by.Life.AddDistinct("species", dead.Foe.Def.Id);
    }

    /// <summary>What an action teaches: affinity, XP, mastery, skills and evolution. Returns the time it finished.</summary>
    private long Learn(Player me, ActionKind kind, Fighter target, long t)
    {
        var l = me.Life; var spec = _c.Config.Spec;
        LifeEngine.Advance(l, (Updates - me.ActedAt) / (60.0 * Scenario.UpdatesPerSecond), playing: true); me.ActedAt = Updates;
        var magic = kind == ActionKind.Burst;
        var id = target switch { Creature c => c.Foe.Def.Id, Player p => p.Life.Race.Id, _ => "soldiers" };
        IEnumerable<string> theirTags = target is Creature known ? known.Foe.Def.Tags : [];
        string[] tags = magic ? ["combat", "magic", "fire", .. theirTags] : ["combat", "melee", .. theirTags];
        var ev = LifeEngine.AddEvent(l, tags, spec.Affinity.Base["hit"], 1, Formulas.Context("hit", id, RegionId), spec.Affinity.Outcome.Success, 1);
        _log?.Add(new LogEntry { Update = Updates, Kind = EntryKind.Xp, Who = me.Id, A = ev.Xp });
        var levels = LifeEngine.GainXp(l, ev.Xp);
        if (levels > 0) { _levels += levels; Gained(me, GainKind.Level, l.LifeLevel); }
        l.Bump(magic ? Counters.RangedHits : Counters.BlocksMade);
        foreach (var (skill, state) in l.Skills)
        {
            var before = state.Level;
            LifeEngine.Practice(l, skill, _c.Config.Assumed.SkillEffects.MasteryPointsPerUse);
            if (state.Level > before) foreach (var made in LifeEngine.EvolveSkills(l)) NewSkill(me, made);
            break;
        }
        foreach (var skill in LifeEngine.CheckUnlocks(l)) NewSkill(me, skill);
        if (LifeEngine.AtGate(l) && LifeEngine.Evolve(l) is { } form)
        {
            _evolutions++; Gained(me, GainKind.Evolution, l.Stage, form.Id);
            _log?.Add(new LogEntry { Update = Updates, Kind = EntryKind.Evolved, Who = me.Id, A = l.Stage, B = l.Hp });
        }
        return _times.Add(Step.Stats, t);
    }

    private void NewSkill(Player p, string skill) { _skills++; Gained(p, GainKind.Skill, 0, skill); }
    private void Gained(Player p, GainKind kind, int value, string? what = null) => _gains.Add(new Gain(Updates, p.Id, kind, value, what));

    // ---- checking ------------------------------------------------------------------

    /// <summary>A fingerprint of everyone's place and stats, and of the ground.</summary>
    public string Fingerprint()
    {
        var hash = 14695981039346656037UL;
        void Mix(ulong v) { hash ^= v; hash *= 1099511628211UL; hash = BitOperations.RotateLeft(hash, 23); }
        void MixNumber(double v) => Mix((ulong)BitConverter.DoubleToInt64Bits(v));
        void MixText(string s) { foreach (var ch in s) Mix(ch); }
        foreach (var f in _all) if (f.Present) { MixNumber(f.X); MixNumber(f.Z); MixNumber(f.Hp); }
        foreach (var s in Squads) MixNumber(s.Morale);
        foreach (var c in Creatures) Mix((ulong)c.AngryAt);
        foreach (var p in Players)
        {
            if (!p.Present) continue;
            var l = p.Life;
            MixNumber(p.Will); Mix((ulong)p.Falls); Mix((ulong)p.Deaths); MixNumber(l.XpEarned); MixNumber(l.FormXp); Mix((ulong)l.LifeLevel); MixText(l.FormId);
            foreach (var tally in (Tally[])[l.Current, l.Lifetime, l.Form, l.Counters]) foreach (var (name, v) in tally) { MixText(name); MixNumber(v); }
            foreach (var (id, s) in l.Skills) { MixText(id); MixNumber(s.Points); }
        }
        Mix(Ground.Fingerprint());
        return hash.ToString("x16");
    }
}
