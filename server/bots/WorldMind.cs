using Soulbound.Regions;

namespace Soulbound.Bots;

/// <summary>Decides what a bot does. Places are the world's, not a region's.</summary>
public interface IBotMind
{
    /// <summary>Called 20 times a second. Always gives a direction to walk in, in hundredths, and now and then an action.</summary>
    Input? Step(float x, float z, int player, out sbyte moveX, out sbyte moveZ);
}

/// <summary>Walks to and fro over one border of the <see cref="WorldMap"/>, 5 to 45 m past it each time, and attacks the creatures near it every two seconds. As many of the attacks change the world as on a normal day.</summary>
public sealed class WorldMind(int player, int seed) : IBotMind
{
    private const int UpdatesPerAction = 2 * Scenario.UpdatesPerSecond;
    private static readonly double WorldChangeShare = ShareOf(Scenario.Make("normal"));
    private readonly WorldMap.Border _border = WorldMap.BorderOf(player);
    private readonly Random _rng = new(unchecked(seed * 1_000_003 + player * 7919));
    private int _step, _actions, _side = 1;
    private float _past, _along;

    private static double ShareOf(Scenario s) => s.WorldChangesPerSecond * (double)UpdatesPerAction / Scenario.UpdatesPerSecond / s.Players;

    public Input? Step(float x, float z, int player, out sbyte moveX, out sbyte moveZ)
    {
        // "past" is how far beyond the border, "along" how far beside its middle.
        float past = _border.Down ? z - _border.Z : x - _border.X, along = _border.Down ? x - _border.X : z - _border.Z;
        if (_step == 0 || (past - _past) * _side >= 0) { if (_step > 0) _side = -_side; _past = _side * (5 + 40 * _rng.NextSingle()); _along = 16 * _rng.NextSingle() - 8; }
        var turn = MathF.Round(MathF.Atan2(_along - along, _past - past) / (MathF.PI / 4)) * (MathF.PI / 4);
        sbyte over = (sbyte)MathF.Round(100 * MathF.Cos(turn)), beside = (sbyte)MathF.Round(100 * MathF.Sin(turn));
        if (over == 0) over = (sbyte)_side;   // never only sideways
        (moveX, moveZ) = _border.Down ? (beside, over) : (over, beside);

        if (_step++ % UpdatesPerAction != player % UpdatesPerAction) return null;
        var reach = past + Math.Clamp((past < 0 ? -12 : 12) - past, -4, 4);
        var (ax, az) = _border.Down ? (x, _border.Z + reach) : (_border.X + reach, z);
        return new Input(player, ActionKind.Strike, ++_actions, _rng.NextDouble() < WorldChangeShare, ax, az);
    }
}
