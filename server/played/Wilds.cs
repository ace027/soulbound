using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>
/// The wild groups of a whole world. <see cref="Herds"/> knows where they live and which have lost someone. Here the few near any player get bodies, each in a place that nobody has at that moment, as raiders do.
/// Those on the hand-made ground around Dawnwick live there for good and have nothing to do with this.
/// </summary>
public sealed class Wilds
{
    /// <summary>How often to look who is near, in seconds. A running player gets 4 m farther in that time.</summary>
    private const int LookEvery = 10;
    private readonly PlayedRegion _region;
    private readonly Herds _herds;
    private readonly List<(Beast Body, int Group)> _bodies = [];
    private readonly List<(double X, double Z)> _players = [];

    internal Wilds(PlayedRegion region, SeedLand land)
    {
        _region = region; Life = new(region.Content, land.Earth); Land = land;
        _herds = new(region.Content, Life) { Patience = Herds.SharedPatience, Returned = g => region.Snares.Returned(g) };
    }

    /// <summary>Who lives where in this world, and what grows where.</summary>
    public WorldLife Life { get; }
    public SeedLand Land { get; }
    public IReadOnlyCollection<int> Awake => _herds.Awake;
    public int Left(int group) => _herds.Left(group);
    public IEnumerable<Beast> Of(int group) => _bodies.Where(b => b.Group == group).Select(b => b.Body);

    /// <summary>Anything but at peace: in a fight or chasing, held or asleep, on the way home, lying there, or waiting for somebody's word.</summary>
    private bool Busy(int group) { foreach (var (b, of) in _bodies) if (of == group && !b.Absent && b.Mood is not (Mood.Rest or Mood.Roam)) return true; return false; }

    internal void Step()
    {
        for (var i = _bodies.Count - 1; i >= 0; i--)
        {
            // Whoever has fallen is missing from that moment on, so that a server that stops now doesn't bring them back.
            var (b, group) = _bodies[i]; if (!b.Missed && b.Mood is Mood.Dead or Mood.Gone) { b.Missed = true; _herds.Loses(group, _region.Age + _region.Now, b.Mood == Mood.Gone ? _region.Content.Config.Spec.Sparing.StaysAwayDays * _region.DayMinutes * 60 : Returns(_herds[group])); }
            if (b.Absent) _bodies.RemoveAt(i);
        }
        if (_region.Steps % LookEvery != 0) return;
        _players.Clear(); foreach (var f in _region.Fighters) if (f.Here && !Map.Under(f.At)) _players.Add(Land.There(f.At.X, f.At.Y));
        _herds.Look(_region.Age + _region.Now, _players, Busy, Put, g => { _region.Snares.Sleeps(g); foreach (var b in Of(g.Number).ToList()) { b.PutAway(); _bodies.RemoveAll(o => o.Body == b); } });
    }

    /// <summary>How long a group stays away that loses somebody now. Many players in its area bring it back sooner.</summary>
    private double Returns(WorldGroup g)
    {
        var many = _players.Count(p => _region.Country!.Where.AreaAt(p.X, p.Z) == g.Area); return WorldLife.ReturnsAfterMinutes(_region.Content, g.Creature) * 60 / WorldLife.ReturnsFaster(_region.Content, g.Creature, many);
    }

    private void Put(WorldGroup g, int many)
    {
        if (_region.Content.Creatures[g.Creature].Tier == "calamity") return;   // the great ones have their lairs, and those aren't here yet
        var kind = Kind.InTheWild(g.Creature); _region.Snares.Wakes(g);
        for (var i = 0; i < many; i++) { var (at, yaw) = Herds.Stands(g, kind, i); if (_region.Comes(kind, Land.Here(g.X, g.Z) + at, yaw, new(Errand.Wild, g.Level), g.Number) is { } b) _bodies.Add((b, g.Number)); }
    }

    /// <summary>Which groups have lost someone, and when they are whole again. Those who stand are at home and well when the world wakes.</summary>
    internal byte[] Kept() => Keeper.Save(_region.Content, SavedGame.PlayFormat, _herds.KeepLosses);
    internal void Wake(byte[] kept) => Keeper.Load(_region.Content, kept, SavedGame.PlayFormat, _herds.KeepLosses);
}
