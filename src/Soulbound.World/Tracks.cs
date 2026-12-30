using System.Numerics;

namespace Soulbound.World;

/// <summary>One mark that a foot has left.</summary>
public readonly record struct Track(double Time, Vector3 At);

/// <summary>Where one creature went.</summary>
public sealed class Trail(object of)
{
    private readonly List<Track> _marks = [];
    public object Of { get; } = of;
    /// <summary>A beast ran from a fight that it had lost, or gave up a chase and went home. Such tracks everybody sees.</summary>
    public bool Fled { get; internal set; }
    /// <summary>It leads home after a chase, which is never far.</summary>
    public bool Home { get; internal set; }
    /// <summary>It is gone or at home, so nothing more is added.</summary>
    public bool Ended { get; internal set; }
    /// <summary>The number of the first mark that is still there. The marks before it have faded.</summary>
    public int First { get; private set; }
    public IReadOnlyList<Track> Marks => _marks;
    internal void Add(Track t) => _marks.Add(t);
    internal void Fade(double before) { var n = 0; while (n < _marks.Count && _marks[n].Time < before) n++; if (n > 0) { _marks.RemoveRange(0, n); First += n; } }
}

/// <summary>The tracks that living bodies leave behind, for a world or a region of it. Everybody there sees the same ones, as far as their senses let them.</summary>
/// <param name="seconds">For how long a mark is there.</param>
/// <param name="step">Meters from one to the next.</param>
public sealed class Tracks(double seconds, double step)
{
    private readonly Dictionary<object, Trail> _trails = [];
    public IEnumerable<Trail> All => _trails.Values;

    /// <summary>Somebody is here now. Whoever flies or floats leaves nothing, and the caller doesn't tell of them.</summary>
    /// <param name="home">They go home after a chase.</param>
    /// <param name="flees">They run away or go home. Once they are there that trail has its end, and what they do then leaves no marks until it has faded.</param>
    public void Walks(object who, Vector3 at, double now, bool flees = false, bool home = false)
    {
        if (!flees && _trails.TryGetValue(who, out var way) && way.Fled) { way.Ended = true; return; }
        if (!_trails.TryGetValue(who, out var t) || t.Ended || flees && (!t.Fled || t.Home != home)) { if (t is not null && flees && !t.Ended) t.Ended = true; _trails[who] = t = new Trail(who) { Fled = flees, Home = home }; }
        if (t.Marks.Count == 0 || Space.Distance(t.Marks[^1].At, at) >= step) t.Add(new(now, at));
    }

    /// <summary>One look at a creature: where it went, or that it is gone. What floats leaves nothing.</summary>
    public void Watch(Mind of, double now)
    {
        var home = of.Mood == Mood.Home && of.Foe.Def.Flees && !of.Foe.Patrol; var goes = home || of.Mood == Mood.Flee || of.Mood == Mood.Gone && !of.Away && _trails.GetValueOrDefault(of.Foe) is { Fled: true, Ended: false };
        if (of.Kind.Floats || of.Hidden || !goes && !of.Solid) Ends(of.Foe); else Walks(of.Foe, of.At, now, goes, home);
    }

    /// <summary>
    /// What somebody sees of the tracks here. Whatever fled left marks that anybody sees from near. A nose for it also follows the freshest other trail that begins near, as far as it reaches.
    /// </summary>
    /// <param name="near">From how far a mark is found.</param>
    /// <param name="smells">Whether their nose has this mark.</param>
    /// <param name="reach">How far they follow a trail that they have found.</param>
    public IEnumerable<(Trail Of, Track Mark)> Seen(Vector3 at, double near, Func<Trail, Track, bool> smells, double reach)
    {
        Trail? best = null; var fresh = double.NegativeInfinity;
        foreach (var t in _trails.Values)
        {
            var close = double.NegativeInfinity; foreach (var m in t.Marks) if (Space.Distance(m.At, at) <= near && smells(t, m)) close = Math.Max(close, m.Time); if (t.Fled && double.IsFinite(close)) close += seconds;   // what ran away goes first
            if (close > fresh) (best, fresh) = (t, close);
        }
        foreach (var t in _trails.Values) foreach (var m in t.Marks) if (Space.Distance(m.At, at) is var far && (t.Fled && far <= near || t == best && far <= reach && smells(t, m))) yield return (t, m);
    }

    /// <summary>It is dead or gone.</summary>
    public void Ends(object who) { if (_trails.TryGetValue(who, out var t)) t.Ended = true; }

    /// <summary>What is too old fades.</summary>
    public void Step(double now)
    {
        foreach (var (who, t) in _trails.ToList()) { t.Fade(now - seconds); if (t.Marks.Count == 0) _trails.Remove(who); }
    }
}

/// <summary>Somebody who follows tracks on foot.</summary>
/// <param name="least">Meters of a trail that have to be followed for it to count.</param>
/// <param name="within">How near to the marks one has to stay.</param>
/// <param name="leastHome">The same as <paramref name="least"/> for a trail that leads home.</param>
public sealed class Tracker(double least, double within, double leastHome)
{
    /// <summary>How many marks somebody may miss at a bend.</summary>
    private const int Skips = 4;
    private readonly Dictionary<Trail, (int On, double Far)> _on = [];
    /// <summary>Whoever was followed to the end already. One that runs twice counts once.</summary>
    private readonly HashSet<object> _done = [];

    /// <summary>The player stands here now.</summary>
    /// <returns>The trail whose end they have just reached, if there is one.</returns>
    public Trail? Step(Tracks tracks, Vector3 at, Func<Trail, bool> sees)
    {
        Trail? reached = null; foreach (var gone in _on.Keys.Where(t => t.Marks.Count == 0).ToList()) _on.Remove(gone);
        foreach (var t in tracks.All)
        {
            var known = _on.TryGetValue(t, out var is_); if (_done.Contains(t.Of) || !sees(t) || Nearest(t, at) is not { } near) continue; var n = t.First + near;
            if (!known || n < is_.On - Skips || n > is_.On + Skips) is_ = (n, 0);
            else if (n > is_.On) { for (var i = Math.Max(is_.On, t.First); i < n; i++) is_.Far += Space.Distance(t.Marks[i - t.First].At, t.Marks[i - t.First + 1].At); is_.On = n; }
            if (t.Ended && n >= t.First + t.Marks.Count - 1 && is_.Far >= (t.Home ? leastHome : least)) { _done.Add(t.Of); reached = t; }
            _on[t] = is_;
        }
        return reached;
    }

    /// <summary>How far somebody has followed a trail, in meters.</summary>
    public double Followed(Trail t) => _on.TryGetValue(t, out var is_) ? is_.Far : 0;

    private int? Nearest(Trail t, Vector3 at)
    {
        int? best = null; var gap = within; for (var i = t.Marks.Count - 1; i >= 0; i--) if (Space.Distance(t.Marks[i].At, at) is var far && far < gap) { gap = far; best = i; }
        return best;
    }
}
