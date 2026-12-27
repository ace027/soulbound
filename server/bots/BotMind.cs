using Soulbound.Regions;

namespace Soulbound.Bots;

/// <summary>Decides what one bot does. It knows only the crowd it belongs to and its own position. The same seed makes the same choices from the same positions.</summary>
public sealed class BotMind : IBotMind
{
    private readonly Random _rng;
    private readonly Fight _fight;
    private readonly float _middleX;
    private readonly int _nextAction;
    private readonly double _worldChangeShare;
    private int _step, _actions, _walkUntil;
    private float _goalX, _goalZ;

    public BotMind(Scenario scenario, int player, int seed)
    {
        _rng = new Random(HashCode(seed, player));
        _fight = scenario.Fights.First(f => player >= f.FirstPlayer && player < f.FirstPlayer + f.Players);
        _middleX = _fight.X + (_fight.Battle ? Region.SideShift((player - _fight.FirstPlayer) % 2) : 0);
        _nextAction = _rng.Next(_fight.UpdatesPerAction);
        // In a battle or war the first fight's players make all the world changes; on a normal day everyone does.
        var first = scenario.Fights[0]; var makers = first.Battle ? first.Players : scenario.Players;
        if (!first.Battle || _fight == first) _worldChangeShare = Math.Min(1, scenario.WorldChangesPerSecond / ((double)makers * Scenario.UpdatesPerSecond / first.UpdatesPerAction));
    }

    private static int HashCode(int seed, int player) => unchecked(seed * 1_000_003 + player * 7919);   // not System.HashCode, which differs from run to run

    /// <summary>Called 20 times a second. Always gives a direction to walk in, in hundredths, and now and then an action.</summary>
    public Input? Step(float x, float z, int player, out sbyte moveX, out sbyte moveZ)
    {
        float dx = _goalX - x, dz = _goalZ - z; var d = MathF.Sqrt(dx * dx + dz * dz);
        if (_step == 0 || d < 0.5f || _step >= _walkUntil)
        {
            var angle = _rng.NextSingle() * MathF.Tau; var r = MathF.Sqrt(_rng.NextSingle()) * _fight.Radius;
            _goalX = _middleX + r * MathF.Cos(angle); _goalZ = _fight.Z + r * MathF.Sin(angle); _walkUntil = _step + 40 + _rng.Next(40);
            dx = _goalX - x; dz = _goalZ - z; d = MathF.Sqrt(dx * dx + dz * dz);
        }
        // Eight directions, as with keys, so the direction doesn't change at every step.
        var turn = MathF.Round(MathF.Atan2(dz, dx) / (MathF.PI / 4)) * (MathF.PI / 4);
        moveX = d < 0.5f ? (sbyte)0 : (sbyte)MathF.Round(100 * MathF.Cos(turn)); moveZ = d < 0.5f ? (sbyte)0 : (sbyte)MathF.Round(100 * MathF.Sin(turn));

        if (_step++ % _fight.UpdatesPerAction != _nextAction) return null;
        // Aim a few metres ahead, towards the middle of the fight.
        float ax = _fight.X - x + (_rng.NextSingle() - 0.5f) * 4, az = _fight.Z - z + (_rng.NextSingle() - 0.5f) * 4, a = MathF.Max(1, MathF.Sqrt(ax * ax + az * az)), ahead = MathF.Min(4, a);
        return new Input(player, _fight.Battle ? ActionKind.Burst : ActionKind.Strike, ++_actions, _rng.NextDouble() < _worldChangeShare, x + ax / a * ahead, z + az / a * ahead);
    }
}
