using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played;

/// <summary>What a player hears of those who came for their bounty, see <see cref="EventKind.Patrol"/>.</summary>
public enum PatrolNews : byte
{
    /// <summary>They have set out. A is how many, B and C where they are from here, and the text who sent them.</summary>
    Comes = 1,
    Beaten, Gone,
    /// <summary>They got the player. The text says who has paid.</summary>
    Paid,
}

/// <summary>How a hunt stands for the one who is hunted.</summary>
/// <param name="Left">How many of them still fight.</param>
/// <param name="GiveUpIn">Seconds until they give up, or 0 while one of them sees the player.</param>
public readonly record struct HuntView(byte Left, byte GiveUpIn);

/// <summary>Those who are out for one player.</summary>
public sealed class Hunt
{
    public required Fighter For { get; init; }
    public required Patrol What { get; init; }
    public List<Beast> Foes { get; } = [];
    internal Vector3 LastSeen;
    internal double UnseenFor, LookAgain;
    internal int Looks;
}

/// <summary>
/// Those who come for a bounty: they set out far from the player, go to where they were last seen, look around there, and give up when nobody sees them for a while. <see cref="Patrols"/> says who comes and when.
/// They came for one player and leave everybody else alone. Whoever strikes them all the same shares the crime, and nobody pays for it.
/// </summary>
public sealed class PatrolGround(PlayedRegion region)
{
    private const float LooksAround = 14;
    private readonly List<Hunt> _hunts = [];

    private PatrolRules Rules => region.Content.Factions.Rules.Patrols;
    public IReadOnlyList<Hunt> Hunts => _hunts;
    /// <summary>The hunt this one belongs to.</summary>
    public Hunt? Of(Beast b) => b.Came?.What == Errand.Patrol ? _hunts.Find(h => h.Foes.Contains(b)) : null;

    private void Tell(Fighter f, PatrolNews what, float a = 0, Vector2 from = default, string text = "") => region.Tell(f, new Event(EventKind.Patrol, (int)what, a, from.X, from.Y, text));

    internal void Joined(Fighter f) => f.Fight.BountyPaid += faction => { region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, PatrolNews.Paid, text: faction); };

    /// <summary>Somebody struck them for the one they are after.</summary>
    internal void Joins(Fighter f, Hunt hunt) { foreach (var b in hunt.Foes) { f.Fight.Shared!.After.Add(b.Foe); f.Fight.Shared.Meddled.Add(b.Foe); } }

    internal HuntView? Look(Fighter f) => _hunts.Find(h => h.For == f) is not { } h ? null : new((byte)h.Foes.Count(b => b.Foe.Fights), h.UnseenFor <= 0 ? (byte)0 : (byte)Math.Clamp(Math.Ceiling(Rules.GiveUpSeconds - h.UnseenFor), 1, 255));

    internal void Step()
    {
        foreach (var h in _hunts.ToList()) if (h.For.Gone || !h.For.Here || h.For.Over || h.For.Life.Patrol != h.What) Ends(h, null);   // whoever comes back to the world is hunted again
        foreach (var f in region.Fighters)
        {
            if (!f.Here || f.Gone || f.Over) continue; if (_hunts.Find(h => h.For == f) is { } on) { Step(on); continue; }
            if (f.Life.Patrol is { } before) { if (f.Fight.Fallen) f.Fight.EndPatrol(); else Begin(f, before, From(f) ?? region.Map.Within(f.At + new Vector2(0, -(float)Rules.FromMeters))); continue; }
            if (f.Adrift || f.Fight.Fallen || Map.Under(f.At) || Vector2.Distance(f.At, region.Map.Town) < Rules.TownMeters || region.Map.Safe(f.At) || !Patrols.Due(f.Life, PlayedRegion.WorldSeed, region.Quests.Day, region.Hour) || !f.Quiet || From(f) is not { } from) continue;
            Patrol? comes = null; f.Do(() => comes = f.Fight.BeginPatrol(PlayedRegion.WorldSeed, region.Quests.Day, region.Hour)); if (comes is null) continue;
            Begin(f, comes, from); region.Tell(f, new Event(EventKind.Life, 0)); Tell(f, PatrolNews.Comes, comes.Soldiers + (comes.Led ? 1 : 0), from - f.At, comes.Faction);
        }
    }

    /// <summary>Open ground as far off as they appear, behind the player's back if there is any, and never in the town.</summary>
    private Vector2? From(Fighter f)
    {
        for (var i = 0; i < 16; i++)
        {
            var at = f.At + Flat.Facing(f.Yaw + MathF.PI + (i % 2 * 2 - 1) * ((i + 1) / 2) * MathF.Tau / 16) * (float)Rules.FromMeters;
            if (region.Map.Within(at) == at && Vector2.Distance(region.Map.Clear(at, 1), at) < 0.01f && region.Map.Land.Water(at.X, at.Y) < -900) return at;
        }
        return null;
    }

    private void Begin(Fighter f, Patrol patrol, Vector2 at)
    {
        var h = new Hunt { For = f, What = patrol, LastSeen = f.Feet }; _hunts.Add(h);
        for (var i = 0; i < patrol.Soldiers + (patrol.Led ? 1 : 0); i++)
            if (region.Comes(Kind.Of(i == patrol.Soldiers ? Rules.Leader : Rules.Soldier), at + new Vector2((i % 2 * 2 - 1) * 1.4f, i / 2 * 2.2f), 0, new(Errand.Patrol, Mark: patrol.Faction)) is { } b) { h.Foes.Add(b); f.Fight.Shared!.After.Add(b.Foe); }
    }

    private void Step(Hunt h)
    {
        var f = h.For; const double dt = PlayedRegion.Seconds; if (f.Fight.Fallen) { f.Fight.EndPatrol(); Ends(h, null); return; }
        if (h.Foes.TrueForAll(b => !b.Solid) && !f.Fight.InFight) { f.Fight.EndPatrol(); Ends(h, PatrolNews.Beaten); return; }
        if (region.Map.Safe(f.At)) { f.Fight.EndPatrol(); Ends(h, PatrolNews.Gone); return; }
        // Whoever sees the player tells the others.
        if (h.Foes.Exists(b => b.Angry && b.Target == f && f.Fight.Sees(b.Foe)))
        {
            h.LastSeen = f.Feet; h.UnseenFor = h.LookAgain = 0; h.Looks = 0; foreach (var b in h.Foes) if (b.Foe.Fights && !b.Angry && Vector3.Distance(b.Feet, f.Feet) < 30) b.Mind.Provoke(f);
        }
        else if ((h.UnseenFor += dt) >= Rules.GiveUpSeconds) { f.Fight.EndPatrol(); Ends(h, PatrolNews.Gone); return; }
        else if (h.UnseenFor >= h.LookAgain && h.Foes.Exists(b => b.Foe.Fights && Vector3.Distance(b.Feet, h.LastSeen) < LooksAround + 6)) { h.LookAgain = h.UnseenFor + 9; h.Looks++; }
        var around = h.Looks == 0 ? h.LastSeen : h.LastSeen + new Vector3(MathF.Sin(h.Looks * 2.4f), 0, MathF.Cos(h.Looks * 2.4f)) * LooksAround; foreach (var b in h.Foes) b.Mind.Orders = b.Foe.Fights ? around : null;
    }

    private void Ends(Hunt h, PatrolNews? why)
    {
        _hunts.Remove(h); foreach (var b in h.Foes) if (b.Solid) b.Mind.SendOff(); if (h.For.Gone || !h.For.Here) return;
        region.Tell(h.For, new Event(EventKind.Life, 0)); if (why is { } news) Tell(h.For, news);
    }
}
