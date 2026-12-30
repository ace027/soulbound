using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>What the land itself has standing in a lair.</summary>
public static class LairLand
{
    /// <summary>The lair in the sea has its rocks and wrecks from the seed. Null where the fight has to bring its own.</summary>
    public static IReadOnlyList<(Vector3 At, float Radius)>? Has(SeedLand? land, string boss, Vector3 home, string thing)
    {
        if (boss != "drowned_leviathan" || land is null || land.Earth.LairRocks.Count == 0) return null;
        List<(Vector3, float)> Own(IEnumerable<LairRock> all) => [.. all.Select(r => { var at = land.Here(r.X, r.Z); return (new Vector3(at.X, 0, at.Y), (float)r.Radius * 0.8f); }).Where(r => Space.Length(Space.Flat(r.Item1 - home)) < 45)];
        return thing switch { "rock" when Own(land.Earth.LairRocks) is { Count: > 0 } rocks => rocks, "wreck" when Own(land.Earth.LairWrecks) is { Count: > 0 } wrecks => wrecks, _ => null };
    }
}

/// <summary>A mark as others are told of it. Its numbers stay the same as long as it lies there.</summary>
/// <param name="Move">Its place among the moves of the boss.</param>
/// <param name="ShowsAt">By the clock of whoever runs the fight.</param>
public readonly record struct MarkSeen(byte Number, byte Move, bool FromBody, bool False, Vector3 At, float Yaw, double ShowsAt, double LandsAt, float Warns, bool Whole = false, float UpTo = 0, IReadOnlyList<Spot>? Safe = null);
public readonly record struct GroundSeen(byte Number, string What, Shape Shape, Vector3 At, float Yaw, float Length, float Width, float Left, float Pulls);
/// <param name="Body">The number of its body, if it can be struck.</param>
public readonly record struct LairThingSeen(byte Number, string Kind, Vector3 At, float Radius, bool Glows, int Body = -1);

/// <summary>How a fight with a boss stands, for those who only watch it.</summary>
/// <param name="Middle">The middle of the lair.</param>
public sealed record LairSeen(Vector3 Middle, int Part, bool Fighting, bool Dark, bool OutOfReach, bool Aloft, float OpenFor, float SignFor, Vector3 Wind, IReadOnlyList<MarkSeen> Marks, IReadOnlyList<GroundSeen> Grounds, IReadOnlyList<LairThingSeen> Things);

/// <summary>A boss fight that somebody else decides, a server for instance. It is as it was last told of, and here only the marks run on by themselves.</summary>
public sealed class SeenFight : BossFight
{
    private readonly Dictionary<byte, (BossMark Mark, double ShowsAt, double LandsAt)> _marks = [];
    private readonly Dictionary<byte, BadGround> _grounds = [];
    private readonly Dictionary<byte, LairThing> _things = [];
    private readonly Dictionary<LairThing, int> _bodies = [];
    private Vector3 _wind; private bool _dark; private double _heard;

    public SeenFight(Mind mind, BossDef def, ILair lair) : base(mind, def, lair) => Things.Clear();

    public override bool Dark => _dark;
    public override Vector3 Wind => _wind;
    public override float? OpenEdge => Def.Id == "cloudbreaker" ? 0 : null;
    /// <summary>The number of the body that a thing has, or -1.</summary>
    public int Body(LairThing t) => _bodies.GetValueOrDefault(t, -1);

    /// <param name="now">What time it is where the fight is decided.</param>
    public void Hears(LairSeen s, double now)
    {
        _heard = now; if (s.Fighting && !Fighting) Time = 0; if (s.OpenFor > 0 && OpenFor <= 0) Mind.Looks("open"); else if (s.SignFor > 0 && SignFor <= 0) Mind.Looks("sign");
        (Part, Fighting, _dark, OpenFor, SignFor, _wind) = (s.Part, s.Fighting, s.Dark, s.OpenFor, s.SignFor, s.Wind); Foe.OutOfReach = s.OutOfReach; Foe.Aloft = s.Aloft;

        foreach (var k in s.Marks)
        {
            if (k.Move >= Def.Moves.Count) continue; if (!_marks.TryGetValue(k.Number, out var known) || known.Mark.Move != Def.Moves[k.Move] || Math.Abs(known.LandsAt - k.LandsAt) > 1)
            {
                var m = Def.Moves[k.Move]; if (known.Mark is { } old) Marks.Remove(old);
                known.Mark = new() { Move = m, Shape = Of(m), Length = (float)m.Length, Width = (float)m.Width, Warns = k.Warns, FromBody = k.FromBody, False = k.False, Whole = k.Whole, UpTo = k.Whole ? k.UpTo : float.MaxValue, Safe = [.. k.Safe ?? []] }; Marks.Add(known.Mark); if (k.FromBody && !k.False) Mind.Looks(m.Id);
            }
            known.Mark.At = k.At; known.Mark.Yaw = k.Yaw; _marks[k.Number] = known with { ShowsAt = k.ShowsAt, LandsAt = k.LandsAt };
        }
        foreach (var (n, (mark, _, _)) in _marks) if (!s.Marks.Any(k => k.Number == n)) { Marks.Remove(mark); _marks.Remove(n); }

        foreach (var g in s.Grounds)
        {
            if (!_grounds.TryGetValue(g.Number, out var known) || known.What != g.What || known.Yaw != g.Yaw) { if (known is not null) Grounds.Remove(known); Grounds.Add(_grounds[g.Number] = known = new() { What = g.What, Shape = g.Shape, Width = g.Width, Yaw = g.Yaw, Pulls = g.Pulls }); }
            known.At = g.At; known.Length = g.Length; known.Left = g.Left;
        }
        foreach (var (n, ground) in _grounds) if (!s.Grounds.Any(g => g.Number == n)) { Grounds.Remove(ground); _grounds.Remove(n); }

        foreach (var t in s.Things)
        {
            if (!_things.TryGetValue(t.Number, out var known) || known.Kind != t.Kind || Body(known) != t.Body) { if (known is not null) Forget(known); Things.Add(_things[t.Number] = known = new(t.Kind, OnGround(t.At), t.Radius)); if (t.Body >= 0) _bodies[known] = t.Body; }
            known.At = OnGround(t.At); known.Glows = t.Glows;
        }
        foreach (var (n, thing) in _things) if (!s.Things.Any(t => t.Number == n)) { Forget(thing); _things.Remove(n); }
        Passes(now, 0, null);
    }
    private void Forget(LairThing t) { Things.Remove(t); _bodies.Remove(t); }

    /// <summary>Time goes on until something new is heard.</summary>
    /// <param name="me">The player who watches. What pulls at them does so here, because their own game moves their body.</param>
    public void Passes(double now, float dt, IRival? me)
    {
        Time += dt; OpenFor = Math.Max(0, OpenFor - dt); SignFor = Math.Max(0, SignFor - dt); foreach (var (mark, shows, lands) in _marks.Values) (mark.ShowsIn, mark.LandsIn) = ((float)Math.Max(0, shows - now), (float)Math.Max(0, lands - now));
        foreach (var g in Grounds) g.Left = Math.Max(0, g.Left - dt); if (me is null || me.Down || !me.Here || !Fighting || !Within(me.At) || now - _heard > 1) return;
        foreach (var k in Marks) if (k.Move.Pulls > 0 && k.Shown && k.LandsIn > 0) Draws(me, k.At, (float)k.Move.Pulls, dt);
        foreach (var g in Grounds) if (g.Pulls > 0 && g.Reaches(me.At)) Draws(me, g.At, g.Pulls, dt);
        if (_wind != Vector3.Zero && Far(me.At + _wind * dt, Middle) < Radius - 1) me.Drawn(_wind * dt);
    }
}
