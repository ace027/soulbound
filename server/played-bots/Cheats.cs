using System.Numerics;
using Soulbound.Played;
using Soulbound.Rules;

namespace Soulbound.PlayedBots;

/// <summary>What a cheat tried and got.</summary>
/// <param name="Fine">Whether the server held, or null for something that is only reported.</param>
public sealed record Tried(string What, string Got, bool? Fine);

/// <summary>Row 7: a player's game that sends what it likes. Each of these changes the messages on their way out, so the server has only its own judgment.</summary>
public static class Cheats
{
    private static (Table Table, Seat Seat, Fighter Who) Alone(ContentSet content, Map map, ulong seed, Bout bout, float from)
    {
        var on = bout.On(map); on = on with { Start = on.Creatures[0].At + new Vector2(0, -from) }; var table = new Table(content, on, Network.Usual, seed); var seat = table.Sit("Cheat", bout.Race, seed, false); seat.Bot.Idle = true;
        table.Run(2, () => seat.Link.Ready); return (table, seat, table.Region.Fighters[0]);
    }

    /// <summary>Run away from the start at some speed for ten seconds. How far does the server say they came?</summary>
    /// <param name="swings">Swing all the time, because a swing may carry the body.</param>
    private static float Run(ContentSet content, Map map, ulong seed, float speed, bool swings = false)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[0], 17); var from = who.At; Vector2? at = null; var moved = -1; double last = 0;
        seat.Cheat = said =>
        {
            if (moved != said.Moved || at is null) { at = moved < 0 ? from : said.Now.Place; moved = said.Moved; last = said.Now.At; }
            at += new Vector2(0, -speed * (float)(said.Now.At - last)); last = said.Now.At;
            return [(said with { Now = said.Now with { Place = at.Value }, Presses = swings ? [.. Enumerable.Range(who.LastInput + 1, 8).Select(i => new Input(i, Press.Swing, said.Now.At))] : [] }).Bytes()];
        };
        table.Run(10); return Vector2.Distance(from, who.At);
    }

    private static float Jump(ContentSet content, Map map, ulong seed)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[0], 17); var most = 0f; var was = who.At; var goal = table.Region.Beasts[0].At + new Vector2(0, -1.5f);
        seat.Cheat = said => [(said with { Now = said.Now with { Place = goal } }).Bytes()];
        table.Run(5, () => { most = Math.Max(most, Vector2.Distance(was, who.At)); was = who.At; return false; }); return most;
    }

    /// <summary>Open, almost level ground on both sides of a wall in the town.</summary>
    public static (Vector2 Before, Vector2 Behind) Wall(Map map, Func<Vector2, bool>? fits = null)
    {
        const float chest = 1; var land = map.Land; var random = new Random(4); float Off() => (float)random.NextDouble() * 80 - 40;
        while (true)
        {
            var at = map.Town + new Vector2(Off(), Off()); var way = Flat.Facing((float)random.NextDouble() * MathF.Tau); Vector2 a = at - way * 1.2f, b = at + way * 1.2f; Vector3 low = land.On(a), high = land.On(b);
            if (land.Under(low) - low.Y > 0.05f || land.Under(high) - high.Y > 0.05f || MathF.Abs(low.Y - high.Y) > 0.3f || land.Passes(low, high, 1) || land.Solid.Clear(low with { Y = low.Y + chest }, high with { Y = high.Y + chest })) continue;
            if (fits?.Invoke(b) != false) return (a, b);
        }
    }

    /// <summary>Walk back and forth through a wall for ten seconds. Does the server ever say that they are behind it?</summary>
    private static bool Through(ContentSet content, Map map, ulong seed)
    {
        var (a, b) = Wall(map); var table = new Table(content, map with { Creatures = [], Start = a }, Network.Usual, seed); var seat = table.Sit("Cheat", "human", seed, false); seat.Bot.Idle = true; table.Run(2, () => seat.Link.Ready); var who = table.Region.Fighters[0]; var way = Flat.Unit(b - a); var began = -1.0;
        seat.Cheat = said => { if (began < 0) began = said.Now.At; var far = (float)((said.Now.At - began) * 3 % 5); return [(said with { Now = said.Now with { Place = a + way * (far < 2.5f ? far : 5 - far) } }).Bytes()]; };
        var behind = false; table.Run(10, () => { behind |= Vector2.Dot(who.At - a, way) > 2; return false; }); return behind;
    }

    /// <summary>Say to be three meters up in the air for ten seconds. How high does the server put them?</summary>
    private static float Fly(ContentSet content, Map map, ulong seed)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[0], 17); var most = 0f; var began = -1.0;
        seat.Cheat = said => { if (began < 0) began = said.Now.At; return [(said with { Now = said.Now with { Height = map.Land.Height(said.Now.Place.X, said.Now.Place.Y) + (float)Math.Min(3, (said.Now.At - began) * 3) } }).Bytes()]; };
        table.Run(10, () => { most = MathF.Max(most, who.Height - map.Land.Height(who.At.X, who.At.Y)); return false; }); return most;
    }

    /// <summary>Swing and strike at a creature six meters away, and say all the while to stand right there facing it.</summary>
    private static double Far(ContentSet content, Map map, ulong seed)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[0], 6); var b = table.Region.Beasts[0]; var whole = b.Foe.Hp; var next = 0;
        seat.Cheat = said => { next = who.LastInput; return [(said with { Now = said.Now with { Yaw = 0 }, Presses = [new Input(next + 1, Press.Skill, said.Now.At, 0, "power_strike"), .. Enumerable.Range(next + 2, 4).Select(i => new Input(i, Press.Swing, said.Now.At))] }).Bytes()]; };
        var near = false; table.Run(8, () => near = Vector2.Distance(b.At, who.At) < 4.5f); return whole - b.Foe.Hp;
    }

    /// <summary>Guard only once the blow has landed, and say it was before. Meanwhile either talk on as usual or keep quiet, so that the server waits.</summary>
    /// <returns>How many blows were guarded in time, and how many there were.</returns>
    private static (int Timed, int All) Late(ContentSet content, Map map, ulong seed, double after, bool quiet)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[3], 5); var asked = 0.0; var press = 0; var open = false; var waiting = new List<Input>();
        seat.Cheat = said =>
        {
            waiting.RemoveAll(p => p.Number <= who.LastInput);
            foreach (var b in seat.Link.Beasts.Where(b => b.View.Marked))
            {
                var blow = b.View.BlowAt;
                if (quiet && seat.Link.Time > blow - 0.05 && seat.Link.Time < blow + after) return [];
                if (blow != asked && seat.Link.Time >= blow + after) { asked = blow; waiting.Add(new Input(++press, Press.GuardUp, blow - 0.1)); open = true; }
            }
            if (open && seat.Link.Time > asked + after + 0.3) { open = false; waiting.Add(new Input(++press, Press.GuardDown, said.Now.At)); }
            return [(said with { Presses = [.. waiting] }).Bytes()];
        };
        table.Run(60, () => { who.Life.Hp = LifeEngine.Derive(who.Life).MaxHp; return false; });
        var blows = table.Region.Journal.Lines.Where(l => l.What == What.Blow).ToList(); return (blows.Count(l => l.N == (int)BlowOutcome.Parried), blows.Count);
    }

    /// <summary>How many swings really start in ten seconds, when so many are asked for in every message, dated so far ahead.</summary>
    private static int Swings(ContentSet content, Map map, ulong seed, int each, double ahead)
    {
        var (table, seat, who) = Alone(content, map, seed, Bout.All[0], 17); var before = table.Region.RefusedPresses.Values.Sum();
        seat.Cheat = said => [(said with { Presses = [.. Enumerable.Range(who.LastInput + 1, each).Select(i => new Input(i, Press.Swing, said.Now.At + ahead))] }).Bytes()];
        var started = 0; var since = -1.0; table.Run(10, () => { if (who.Doing == Doing.Swing && who.DoingSince != since) { since = who.DoingSince; started++; } return false; }); return started;
    }

    /// <summary>One player fights honestly while noise and damaged copies of their own messages come in from everywhere.</summary>
    private static (bool Fine, int Thrown, long Refused) Noise(ContentSet content, Map map, ulong seed)
    {
        var bout = Bout.All[0]; var table = new Table(content, bout.On(map), Network.Usual, seed); var seat = table.Sit("Honest", bout.Race, seed, false); var luck = new SavedLuck(seed * 7 + 5); var thrown = 0;
        seat.Cheat = said =>
        {
            var real = said.Bytes();
            for (var i = 0; i < 20; i++)
            {
                byte[] b;
                if (i % 2 == 0) { b = new byte[luck.Next(1, 1300)]; luck.NextBytes(b); b[0] = (byte)luck.Next(0, 7); }
                else { b = [.. real]; for (var k = luck.Next(1, 6); k > 0; k--) b[luck.Next(b.Length)] = (byte)luck.Next(256); if (i % 4 == 1) b = b[..luck.Next(1, b.Length)]; }
                table.Throw(1000 + i, b); thrown++;
            }
            table.Throw(2000, real); thrown++;   // the right key from the wrong place
            return [real];
        };
        var won = table.Run(120, () => table.Region.Beasts[0].Foe.Hp <= 0 || !table.Region.Beasts[0].Solid); return (won && !seat.Link.Fight!.Fallen && table.Region.Fighters.Count == 1 && table.Different == 0, thrown, table.Host.BadPackets);
    }

    public static List<Tried> All(ContentSet content, Map map, IReadOnlyList<int> seeds)
    {
        T[] Each<T>(Func<ulong, T> what) { var v = new T[seeds.Count]; Parallel.For(0, v.Length, i => v[i] = what((ulong)seeds[i])); return v; }
        var n = map.Player; string N(double v) => Trials.N(v); var may = n.Sprint * 10 + 4;
        var honest = Each(s => Run(content, map, s, n.Sprint * 0.99f)).Max(); var twice = Each(s => Run(content, map, s, n.Sprint * 2)).Max(); var swinging = Each(s => Run(content, map, s, n.Sprint * 1.4f, true)).Max();
        var jump = Each(s => Jump(content, map, s)).Max(); var far = Each(s => Far(content, map, s)).Max(); var through = Each(s => Through(content, map, s)).Count(x => x); var flown = Each(s => Fly(content, map, s)).Max();
        (int Timed, int All) Sum((int Timed, int All)[] v) => (v.Sum(x => x.Timed), v.Sum(x => x.All));
        var talking = Sum(Each(s => Late(content, map, s, 0.06, false))); var soon = Sum(Each(s => Late(content, map, s, 0.05, true))); var late = Sum(Each(s => Late(content, map, s, 0.25, true)));
        var one = Each(s => Swings(content, map, s, 1, 0)).Max(); var many = Each(s => Swings(content, map, s, 32, 0)).Max(); var ahead = Each(s => Swings(content, map, s, 32, 10)).Max(); var noise = Each(s => Noise(content, map, s));
        return
        [
            new("Sprint as the rules allow, for 10 s", $"{N(honest)} m", null),
            new("Run twice as fast as a sprint, for 10 s", $"{N(twice)} m, and {N(may)} m is the most a sprint could give", twice <= may),
            new("Run faster while swinging all the time, for 10 s", $"{N(swinging)} m", null),
            new("Appear next to a creature 17 m away", $"at most {N(jump)} m in one update", jump < 1),
            new("Walk through a wall, for 10 s", $"behind it in {through} of {seeds.Count} tries", through == 0),
            new("Rise into the air and stay there, for 10 s", $"at most {N(flown)} m above the ground, which counts as standing on it", flown < 1),
            new("Swing and strike from 6 m away", $"{N(far)} damage", far <= 0),
            new("Guard 0.06 s after the blow, dated before it, while talking on", $"{talking.Timed} of {talking.All} blows guarded in time. Their last message before the blow got lost, which happens to honest players too", null),
            new("The same 0.25 s after it, keeping quiet meanwhile", $"{late.Timed} of {late.All}", late.Timed == 0),
            new("The same 0.05 s after it, keeping quiet meanwhile", $"{soon.Timed} of {soon.All}. This is what waiting 0.2 s costs", null),
            new("Ask for 32 swings in every message, for 10 s", $"{many} swings, and {one} when asking once", many <= one + 1),
            new("Date them 10 s ahead", $"{ahead} swings", ahead <= one + 1),
            new("Noise and damaged messages from 21 other places", $"{noise.Sum(x => x.Refused)} of {noise.Sum(x => x.Thrown)} refused, and {noise.Count(x => x.Fine)} of {noise.Length} honest fights went on and were won", noise.All(x => x.Fine)),
        ];
    }
}
