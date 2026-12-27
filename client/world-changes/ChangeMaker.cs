namespace Soulbound.WorldChanges;

/// <summary>
/// Stands in for the server: decides what changes, tick by tick. The rates come from the test plan and are assumptions,
/// not game rules. World changes, ground and stats each have their own dice, so one can change without moving the others.
/// </summary>
internal sealed class ChangeMaker
{
    /// <summary>Pieces changed by one building action.</summary>
    public const int PiecesPerAction = 4;
    /// <summary>Actions are dealt out over blocks of two seconds, so totals are exact but moments are not.</summary>
    private const int BlockTicks = 2 * WorldUpdate.PerSecond;
    private const int RaisedWalls = World.RaisedPieces / PiecesPerAction;
    private const int FirstCollapse = 2 * WorldUpdate.PerSecond, CollapseEvery = 3 * WorldUpdate.PerSecond, CollapseRounds = 5;

    private enum WallState { None, Standing, Fallen }

    private readonly Town _town;
    private readonly Scenario _scenario;
    private readonly World _world;
    private readonly Dice _build, _dig, _stats;

    /// <summary>How many of a structure's pieces stand, counted from its first.</summary>
    private readonly int[] _standing;
    private readonly int[] _nearby;
    private readonly WallState[] _walls = new WallState[RaisedWalls];
    /// <summary>The raised walls as they were raised. The world only learns of them at the end of a tick.</summary>
    private readonly Piece[] _wallPieces = new Piece[World.RaisedPieces];
    private readonly (int MinX, int MinZ, int MaxX, int MaxZ)[] _wallAreas = new (int, int, int, int)[RaisedWalls];
    private readonly List<GroundChange> _toDig = [], _dug = [];
    private readonly int[] _buildAt = new int[BlockTicks], _digAt = new int[BlockTicks];
    private readonly int[] _everyone = [.. Enumerable.Range(0, World.Players + World.Soldiers)];

    public ChangeMaker(Town town, Scenario scenario, int seed)
    {
        _town = town;
        _scenario = scenario;
        _world = new World(town);
        (_build, _dig, _stats) = (new Dice((ulong)seed * 3), new Dice((ulong)seed * 3 + 1), new Dice((ulong)seed * 3 + 2));
        _standing = [.. town.Structures.Select(s => s.Count)];
        // The siege stays where the battle is, so every camera sees it: the front wall and the first rows of houses.
        _nearby = [.. Enumerable.Range(0, town.Structures.Count).Where(i => town.Structures[i] is var s && s.MinZ < Town.Front + 3000 && s.MinX < 5000 && s.MaxX > -5000)];
    }

    public WorldUpdate Next(int tick)
    {
        var pieces = new List<PieceChange>();
        var ground = new List<GroundChange>();
        var dust = new List<DustCloud>();
        if (_scenario is Scenario.Normal or Scenario.WorstCase)
        {
            if (tick % BlockTicks == 0)
            {
                bool worst = _scenario == Scenario.WorstCase;
                Deal(_build, _buildAt, worst ? 60 : 3);
                Deal(_dig, _digAt, worst ? 20 : 1);
            }
            for (int i = 0; i < _buildAt[tick % BlockTicks]; i++) Build(pieces, dust);
            for (int i = 0; i < _digAt[tick % BlockTicks]; i++) ground.Add(Dig());
        }
        else if (_scenario == Scenario.AllAtOnce && tick == FirstCollapse) Raze(pieces, dust);
        else if (_scenario == Scenario.BuildAndBreak && tick >= FirstCollapse && (tick - FirstCollapse) % CollapseEvery == 0)
        {
            int round = (tick - FirstCollapse) / CollapseEvery;
            if (round < 2 * CollapseRounds && round % 2 == 0) Raze(pieces, dust);
            else if (round < 2 * CollapseRounds) pieces.AddRange(_town.Pieces.Select((p, id) => new PieceChange(id, p)));
        }
        var update = new WorldUpdate(tick, [.. pieces], [.. ground], Stats(tick), [.. dust]);
        _world.Apply(update);
        return update;
    }

    private static void Deal(Dice dice, int[] at, int actions)
    {
        Array.Clear(at);
        for (int i = 0; i < actions; i++) at[dice.Below(at.Length)]++;
    }

    private void Raze(List<PieceChange> pieces, List<DustCloud> dust)
    {
        for (int id = 0; id < _town.Pieces.Count; id++) pieces.Add(new PieceChange(id, Fallen(id, _town.Pieces[id])));
        dust.AddRange(_town.Structures.Select(s => new DustCloud((s.MinX + s.MaxX) / 2, 0, (s.MinZ + s.MaxZ) / 2, 400)));
    }

    /// <summary>The same piece as rubble: at the foot of where it stood, a little aside, and higher if it fell onto others.</summary>
    private static Piece Fallen(int id, Piece p)
    {
        int Aside(int salt) => (int)((uint)(id * 7919 + salt) * 2654435761u >> 16) % 121 - 60;
        return p with { State = PieceState.Rubble, X = p.X + Aside(1), Y = p.Y / 20, Z = p.Z + Aside(2), Turn = (byte)(id % 4) };
    }

    private void Build(List<PieceChange> pieces, List<DustCloud> dust)
    {
        int dice = _build.Below(100);
        // When a kind of action isn't possible right now, the next one down is taken.
        if (dice < 10 && Raise(pieces)) return;
        if (dice is >= 10 and < 20 && BreakRaised(pieces, dust)) return;
        if (dice is >= 20 and < 30 && ClearRaised(pieces)) return;
        if (dice is >= 30 and < 65 && Rebuild(pieces)) return;
        Break(pieces, dust);
    }

    private void Break(List<PieceChange> pieces, List<DustCloud> dust)
    {
        // Of three places that can break, take the most damaged. So breaches grow instead of spreading evenly.
        int target = -1;
        for (int found = 0; found < 3;)
        {
            int s = _nearby[_build.Below(_nearby.Length)];
            if (_standing[s] < PiecesPerAction) continue;
            if (target < 0 || Damage(s) > Damage(target)) target = s;
            found++;
        }
        int first = _town.Structures[target].First + _standing[target] - PiecesPerAction;
        for (int id = first + PiecesPerAction - 1; id >= first; id--) pieces.Add(new PieceChange(id, Fallen(id, _town.Pieces[id])));
        _standing[target] -= PiecesPerAction;
        dust.Add(CloudOver(_town.Pieces[first], _town.Pieces[first + PiecesPerAction - 1]));
    }

    private int Damage(int structure) => _town.Structures[structure].Count - _standing[structure];

    private bool Rebuild(List<PieceChange> pieces)
    {
        int[] damaged = [.. _nearby.Where(s => Damage(s) >= PiecesPerAction)];
        if (damaged.Length == 0) return false;
        int target = damaged[_build.Below(damaged.Length)];
        int first = _town.Structures[target].First + _standing[target];
        for (int id = first; id < first + PiecesPerAction; id++) pieces.Add(new PieceChange(id, _town.Pieces[id]));
        _standing[target] += PiecesPerAction;
        return true;
    }

    private bool Raise(List<PieceChange> pieces)
    {
        int wall = Array.IndexOf(_walls, WallState.None);
        if (wall < 0) return false;
        for (int attempt = 0; attempt < 20; attempt++)
        {
            bool alongX = _build.Below(2) == 0;
            int x = _build.Between(-21, 17) * Town.Cell, z = _build.Between(-7, 2) * Town.Cell;
            const int length = PiecesPerAction * Town.Cell;
            var area = alongX ? (x, z - 50, x + length, z + 50) : (x - 50, z, x + 50, z + length);
            if (Enumerable.Range(0, RaisedWalls).Any(w => _walls[w] != WallState.None && Overlaps(_wallAreas[w], area, 200))) continue;
            var kind = _build.Below(2) == 0 ? PieceKind.Rampart : PieceKind.Thicket;
            for (int i = 0; i < PiecesPerAction; i++)
            {
                int along = i * Town.Cell + Town.Cell / 2;
                int px = alongX ? x + along : x, pz = alongX ? z : z + along;
                // It stands on the lowest ground beneath it, so there is no gap under it.
                float low = float.MaxValue;
                for (int d = -100; d <= 100; d += 50)
                    low = MathF.Min(low, _world.Ground.StandHeight((alongX ? px + d : px) / 100f, (alongX ? pz : pz + d) / 100f));
                var piece = new Piece(kind, PieceState.Whole, px, (int)MathF.Floor(low * 100), pz, (byte)(alongX ? 0 : 1));
                _wallPieces[wall * PiecesPerAction + i] = piece;
                pieces.Add(new PieceChange(RaisedId(wall) + i, piece));
            }
            _walls[wall] = WallState.Standing;
            _wallAreas[wall] = area;
            return true;
        }
        return false;
    }

    private int RaisedId(int wall) => _town.Pieces.Count + wall * PiecesPerAction;

    private static bool Overlaps((int MinX, int MinZ, int MaxX, int MaxZ) a, (int MinX, int MinZ, int MaxX, int MaxZ) b, int gap) =>
        a.MinX < b.MaxX + gap && b.MinX < a.MaxX + gap && a.MinZ < b.MaxZ + gap && b.MinZ < a.MaxZ + gap;

    private bool BreakRaised(List<PieceChange> pieces, List<DustCloud> dust)
    {
        if (Pick(WallState.Standing) is not { } wall) return false;
        var standing = _wallPieces.AsSpan(wall * PiecesPerAction, PiecesPerAction);
        for (int i = 0; i < PiecesPerAction; i++)
            pieces.Add(new PieceChange(RaisedId(wall) + i, Fallen(RaisedId(wall) + i, standing[i]) with { Y = standing[i].Y }));
        _walls[wall] = WallState.Fallen;
        dust.Add(CloudOver(standing[0], standing[^1]));
        return true;
    }

    private bool ClearRaised(List<PieceChange> pieces)
    {
        if (Pick(WallState.Fallen) is not { } wall) return false;
        for (int id = RaisedId(wall); id < RaisedId(wall) + PiecesPerAction; id++) pieces.Add(new PieceChange(id, default));
        _walls[wall] = WallState.None;
        return true;
    }

    private int? Pick(WallState state)
    {
        int[] found = [.. Enumerable.Range(0, RaisedWalls).Where(w => _walls[w] == state)];
        return found.Length == 0 ? null : found[_build.Below(found.Length)];
    }

    private static DustCloud CloudOver(Piece a, Piece b) => new((a.X + b.X) / 2, Math.Min(a.Y, b.Y), (a.Z + b.Z) / 2, 150);

    private GroundChange Dig()
    {
        int dice = _dig.Below(100);
        if (dice < 15 || dice < 25 && _dug.Count == 0)
        {
            if (_toDig.Count == 0) PlanTunnel();
            var next = _toDig[0];
            _toDig.RemoveAt(0);
            _dug.Add(next);
            return next;
        }
        if (dice < 25)
        {
            var oldest = _dug[0];
            _dug.RemoveAt(0);
            return oldest with { Kind = GroundKind.Collapse };
        }
        var kind = dice < 55 ? GroundKind.Crater : dice < 75 ? GroundKind.Mound : dice < 90 ? GroundKind.Wither : GroundKind.Regrow;
        var (x, z) = Spot(kind is GroundKind.Crater or GroundKind.Mound);
        int radius = _dig.Between(120, 150), y = kind switch
        {
            GroundKind.Crater => _dig.Between(16, 48),
            GroundKind.Mound => -_dig.Between(56, 88),
            _ => 0,
        };
        return new GroundChange(kind, x, y, z, x, y, z, radius);
    }

    /// <summary>A place on the battlefield. Ground that moves keeps clear of raised walls.</summary>
    private (int X, int Z) Spot(bool moves)
    {
        for (int attempt = 0; ; attempt++)
        {
            int x = _dig.Between(-44 * Ground.Metre, 44 * Ground.Metre), z = _dig.Between(-14 * Ground.Metre, 14 * Ground.Metre);
            int cx = x * 100 / Ground.Metre, cz = z * 100 / Ground.Metre;
            bool free = !moves || !Enumerable.Range(0, RaisedWalls).Any(w => _walls[w] != WallState.None && Overlaps(_wallAreas[w], (cx, cz, cx, cz), 250));
            if (free || attempt == 100) return (x, z);
        }
    }

    /// <summary>Down, along and up again: three changes of 6 m each. One in three passes under the town's front wall.</summary>
    private void PlanTunnel()
    {
        const int step = 6 * Ground.Metre, top = Ground.Metre / 2, deep = -15 * Ground.Metre / 4, radius = 3 * Ground.Metre / 2;
        bool sap = _dig.Below(3) == 0;
        int x = _dig.Between(-40, 22) * Ground.Metre, z = sap ? 4 * Ground.Metre : _dig.Between(-13, 13) * Ground.Metre;
        ReadOnlySpan<int> heights = [top, deep, deep, top];
        for (int i = 0; i < 3; i++)
            _toDig.Add(sap
                ? new GroundChange(GroundKind.Dig, x, heights[i], z + i * step, x, heights[i + 1], z + (i + 1) * step, radius)
                : new GroundChange(GroundKind.Dig, x + i * step, heights[i], z, x + (i + 1) * step, heights[i + 1], z, radius));
    }

    private StatChange[] Stats(int tick)
    {
        bool worst = _scenario is Scenario.WorstCase or Scenario.StatsOnly;
        if (!worst && _scenario != Scenario.Normal) return [];
        int perTick = worst ? _everyone.Length / WorldUpdate.PerSecond : 4, evolveEvery = worst ? 10 : 200;
        int[] who;
        if (worst)
        {
            // Everyone once a second, in a new order each second.
            int part = tick % WorldUpdate.PerSecond;
            if (part == 0) _stats.Shuffle<int>(_everyone);
            who = _everyone[(part * perTick)..((part + 1) * perTick)];
        }
        else
        {
            // Two player actions, each changing the one who acts and the one who is hit.
            var chosen = new List<int>();
            while (chosen.Count < perTick)
            {
                int i = _stats.Below(chosen.Count % 2 == 0 ? World.Players : _everyone.Length);
                if (!chosen.Contains(i)) chosen.Add(i);
            }
            who = [.. chosen];
        }
        var changes = new StatChange[who.Length];
        for (int i = 0; i < who.Length; i++) changes[i] = new StatChange(who[i], Fight(_world.Characters[who[i]]));
        if (tick % evolveEvery != evolveEvery / 2) return changes;

        // Players and soldiers take turns to evolve, where this update has one who still can.
        bool player = tick / evolveEvery % 2 == 0;
        int at = Array.FindIndex(changes, c => c.Now.Stage < 7 && c.Character < World.Players == player);
        if (at < 0) at = Array.FindIndex(changes, c => c.Now.Stage < 7);
        if (at >= 0) changes[at] = changes[at] with { Now = Evolve(changes[at].Now) };
        return changes;
    }

    private CharacterStats Fight(CharacterStats s)
    {
        int hp = s.Hp - _stats.Between(0, 12), will = s.Will + _stats.Between(2, 9);
        // Nobody dies here, because the battle doesn't know about it: at 0 HP someone heals them, and full Will is spent.
        return s with
        {
            Hp = (byte)(hp <= 0 ? 100 : hp),
            Will = (byte)(will >= 100 ? 15 : will),
            Level = (short)(s.Level + (_stats.Below(50) == 0 ? 1 : 0)),
        };
    }

    /// <summary>One part is added, or swapped if that place already has one.</summary>
    private CharacterStats Evolve(CharacterStats s)
    {
        s = s with { Stage = (byte)(s.Stage + 1), Evolutions = (byte)(s.Evolutions + 1), Hue = (short)((s.Hue + _stats.Between(60, 300)) % 360) };
        int kind = _stats.Between(1, 2), place = _stats.Below(3);
        static int Swap(int now, int kind) => now == 0 ? kind : 3 - now;
        return place switch
        {
            0 => s with { Head = (HeadPart)Swap((int)s.Head, kind) },
            1 => s with { Shoulders = (ShoulderPart)Swap((int)s.Shoulders, kind) },
            _ => s with { Back = (BackPart)Swap((int)s.Back, kind) },
        };
    }
}
