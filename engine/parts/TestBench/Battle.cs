using System.Numerics;
using Soulbound.Engine.Contracts;

namespace Soulbound.Engine.TestBench;

internal readonly record struct SpellCast(Vector3 From, Vector3 To, int Aspect, bool Area);

/// <summary>
/// The Godot test's battle, number for number. It stands in for the server and moves everyone
/// 20 times a second from a fixed seed. This is not combat: no game rule is decided here.
/// Keep it in step with client/stress-test/scripts/Battle.cs. A test compares the two.
/// </summary>
internal sealed class Battle
{
    public const float Step = 0.05f;
    public const int SquadSize = 10, Seed = 20261226;

    public readonly int Players, Squads, Count;
    public readonly Vector3[] Prev, Now;
    public readonly float[] YawPrev, YawNow, ActionAt, Phase;
    public readonly Clip[] Action;
    public readonly bool[] Moving;
    public readonly List<SpellCast> Casts = [];

    /// <summary>Time of the last update.</summary>
    public float Time { get; private set; }

    private readonly Random _rng;
    private readonly Vector3[] _goal;
    private readonly float[] _nextAct;
    private int _ticks;

    public Battle(int players, int squads, int seed = Seed)
    {
        Players = players;
        Squads = squads;
        Count = players + squads * SquadSize;
        _rng = new Random(seed);
        Prev = new Vector3[Count]; Now = new Vector3[Count];
        YawPrev = new float[Count]; YawNow = new float[Count];
        ActionAt = new float[Count]; Phase = new float[Count];
        Action = new Clip[Count]; Moving = new bool[Count];
        _goal = new Vector3[Count]; _nextAct = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            Phase[i] = Rand(0, 2);
            _nextAct[i] = Rand(0, 2);
            Now[i] = i < players ? new Vector3(Rand(-45, 45), 0, Side(i) * Rand(25, 40)) : Slot(i);
            _goal[i] = Now[i];
            YawNow[i] = Side(i) > 0 ? MathF.PI : 0;
            Prev[i] = Now[i]; YawPrev[i] = YawNow[i];
        }
    }

    public bool IsPlayer(int i) => i < Players;
    public int SquadOf(int i) => (i - Players) / SquadSize;

    /// <summary>-1 or +1: which army this character belongs to.</summary>
    public int Side(int i) => (IsPlayer(i) ? i : SquadOf(i)) % 2 == 0 ? -1 : 1;

    private float Rand(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

    /// <summary>Added up in Godot's order. Vector3.Length may round differently, and one different step changes the whole battle.</summary>
    private static float Length(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);

    /// <summary>Turns the short way round, as Godot does.</summary>
    public static float LerpAngle(float from, float to, float weight)
    {
        float difference = (to - from) % MathF.Tau;
        return from + (2 * difference % MathF.Tau - difference) * weight;
    }

    /// <summary>Marches to contact over ten seconds, then sways back and forth in the melee.</summary>
    public Vector3 SquadCentre(int squad)
    {
        int side = squad % 2 == 0 ? -1 : 1, place = squad / 2;
        int columns = Math.Max(1, (Squads / 2 + 1) / 2), column = place % columns, rank = place / columns;
        float z = MathF.Max(2.5f + rank * 7f, 35f + rank * 9f - Time * 3.5f);
        z += 1.2f * MathF.Sin(Time * 0.5f + squad);
        float x = (column - (columns - 1) / 2f) * 8f + MathF.Sin(Time * 0.3f + squad * 2) * 1.5f;
        return new Vector3(x, 0, side * z);
    }

    private Vector3 Slot(int i)
    {
        int member = (i - Players) % SquadSize;
        float x = (member % 5 - 2) * 1.35f, z = (member / 5 - 0.5f) * 1.6f;
        x += 0.35f * MathF.Sin(Time * 0.9f + i * 1.7f);
        z += 0.35f * MathF.Cos(Time * 0.7f + i * 2.3f);
        return SquadCentre(SquadOf(i)) + new Vector3(x, 0, z);
    }

    /// <summary>How long an action keeps someone busy. The fallen stay down for two seconds.</summary>
    public static float Busy(Clip action) => Rig.Length(action) + (action == Clip.Fall ? 2f : 0f);

    public void Tick()
    {
        _ticks++;
        Time = _ticks * Step;
        for (int i = 0; i < Count; i++)
        {
            Prev[i] = Now[i];
            YawPrev[i] = YawNow[i];
            bool busy = Action[i] is not (Clip.Idle or Clip.Run);
            if (busy && Time - ActionAt[i] >= Busy(Action[i]))
            {
                Action[i] = Clip.Idle;
                busy = false;
            }

            Vector3 want = IsPlayer(i) ? _goal[i] : Slot(i);
            Vector3 to = want - Now[i];
            float speed = IsPlayer(i) ? 6f : 4f, dist = Length(to);
            bool rooted = Action[i] is Clip.Fall or Clip.Cast;
            if (!rooted && dist > 0.02f)
                Now[i] += to / dist * MathF.Min(dist, speed * Step);
            float moved = Length(Now[i] - Prev[i]) / Step;
            Moving[i] = moved > 1.2f;
            float face = Moving[i] ? MathF.Atan2(to.X, to.Z) : Side(i) > 0 ? MathF.PI : 0;
            YawNow[i] = LerpAngle(YawNow[i], face, 0.3f);

            if (IsPlayer(i) && dist < 0.3f && !busy)
                _goal[i] = new Vector3(Rand(-45, 45), 0, Side(i) * Rand(-3, 14));
            if (Time < _nextAct[i] || busy) continue;
            Act(i);
        }
    }

    private void Act(int i)
    {
        ActionAt[i] = Time;
        if (IsPlayer(i))
        {
            // About one skill every two seconds from each player.
            _nextAct[i] = Time + Rand(1.5f, 2.5f);
            bool spell = _rng.NextDouble() < 0.7;
            Action[i] = spell ? Clip.Cast : Clip.Attack;
            if (!spell) return;
            var target = new Vector3(Math.Clamp(Now[i].X + Rand(-12, 12), -48, 48), 0, -Side(i) * Rand(0, 14));
            Casts.Add(new SpellCast(Now[i] + new Vector3(0, 1.4f, 0), target, _rng.Next(Aspects.Count), _rng.NextDouble() < 0.5));
            return;
        }
        _nextAct[i] = Time + Rand(1.2f, 3f);
        if (MathF.Abs(Now[i].Z) > 18f) return; // still marching
        Action[i] = _rng.NextDouble() < 0.04 ? Clip.Fall : Clip.Attack;
    }
}
