using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>More than two players in one region: what each of them is told, and that it all still fits.</summary>
public class CrowdTests
{
    private static readonly ContentSet C = Given.Content;

    /// <summary>What one connected player hears, in the order it comes.</summary>
    private sealed class Ear
    {
        public Sight? Sight; public readonly List<Event> Heard = []; public int Largest, Packets_, More;
        private readonly HashSet<int> _had = []; public int Last;
        public void Hear(byte[] packet)
        {
            Largest = Math.Max(Largest, packet.Length); Packets_++;
            Assert.True(Packets.Read(packet, (kind, r) =>
            {
                if (kind is not (PacketKind.State or PacketKind.Told)) return; r.ReadUInt32(); var events = kind == PacketKind.State ? null : Packets.ReadTold(r); if (events is null) { var (sight, _, told) = Packets.ReadState(r); Sight = sight; events = told; } else More++;
                foreach (var (number, e) in events) if (_had.Add(number)) { Heard.Add(e); while (_had.Contains(Last + 1)) Last++; }
            }));
        }
        public IEnumerable<string> Names => Heard.Where(e => e.Kind == EventKind.Met).Select(e => Eyes.Read(e).Name);
    }

    private sealed class Crowd
    {
        public readonly PlayedRegion Region; public readonly Host<int> Host; public readonly List<Ear> Ears = []; private readonly List<uint> _keys = []; private uint _said;
        public Crowd(Map map, int players, Func<string, LifeState>? born = null, params string[] also)
        {
            Region = new PlayedRegion(C, map, 1) { Also = also }; Host = new Host<int>(Region, (to, bytes) => { if (bytes[0] == (byte)PacketKind.Welcome) _keys[to] = BitConverter.ToUInt32(bytes, 1); Ears[to].Hear(bytes); }, new Random(1), born); for (var i = 0; i < players; i++) Comes($"P{i}");
        }
        public Fighter Comes(string name) { _keys.Add(0); Ears.Add(new()); Host.Receive(Ears.Count - 1, Packets.Hello((ulong)Ears.Count, name, "human"), Region.Now); return Region.Fighters.Find(f => f.Name == name)!; }
        /// <summary>Everybody stands where they are and says what they have heard.</summary>
        public void Pass(double seconds) { for (var end = Region.Now + seconds; Region.Now < end - 1e-6;) { _said++; for (var i = 0; i < Ears.Count; i++) if (Region.Fighters.Find(f => f.Name == Name(i) && !f.Gone) is { } f) Host.Receive(i, Packets.Play(_keys[i], _said, Ears[i].Last, f.Moved, new Spot(Region.Now, f.At, f.Yaw), []), Region.Now); Host.Step(); } }
        private readonly Dictionary<int, string> _names = [];
        private string Name(int ear) => _names.GetValueOrDefault(ear, $"P{ear}");
        public void Calls(int ear, string name) => _names[ear] = name;
        public void Leaves(int ear) { Host.Receive(ear, Packets.Bye(_keys[ear]), Region.Now); _names[ear] = ""; }
        public void Put(Fighter f, Vector2 at) { typeof(Fighter).GetProperty("At")!.SetValue(f, at); typeof(Legs).GetProperty("Height")!.SetValue(typeof(Fighter).GetField("_legs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(f), Region.Map.Land.On(at).Y); }
    }

    [Fact]
    public void NobodyIsToldOfWhatIsTooFarAway()
    {
        var t = new Crowd(Given.Map, 2); var (a, b) = (t.Region.Fighters[0], t.Region.Fighters[1]); t.Pass(0.2); Assert.Equal(["P0", "P1"], t.Ears[0].Names.Order()); Assert.Equal(2, t.Ears[0].Sight!.Fighters.Length);
        var all = t.Region.Beasts.Count(x => !x.Absent); var near = t.Region.Beasts.Count(x => !x.Absent && Vector2.Distance(x.At, a.At) < Eyes.Near); Assert.InRange(near, 1, all - 1); Assert.Equal(near, t.Ears[0].Sight!.Beasts.Length);
        // Somebody walks off. They stay in sight for a little longer than it takes to come into it.
        t.Put(b, a.At + new Vector2(Eyes.Near + 5, 0)); t.Pass(0.1); Assert.Equal(2, t.Ears[0].Sight!.Fighters.Length); t.Put(b, a.At + new Vector2(Eyes.Far + 1, 0)); t.Pass(0.1); Assert.Equal(0, Assert.Single(t.Ears[0].Sight!.Fighters).Number); Assert.Equal(1, Assert.Single(t.Ears[1].Sight!.Fighters).Number);
        t.Put(b, a.At + new Vector2(Eyes.Near + 5, 0)); t.Pass(0.1); Assert.Single(t.Ears[0].Sight!.Fighters); t.Put(b, a.At + new Vector2(Eyes.Near - 1, 0)); t.Pass(0.1); Assert.Equal(2, t.Ears[0].Sight!.Fighters.Length);
        Assert.Equal(2, t.Ears[0].Names.Count());   // the name comes once
    }

    [Fact]
    public void WhoeverTakesANumberIsNotTakenForWhoeverHadIt()
    {
        var t = new Crowd(Given.Map, 2); t.Pass(0.2); var old = t.Region.Fighters[1]; t.Leaves(1); for (var i = 0; i < 40 && old.Here; i++) t.Pass(0.5); Assert.False(old.Here); typeof(PlayedRegion).GetMethod("Free", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(t.Region, [old]);
        var now = t.Comes("New"); t.Calls(2, "New"); Assert.Equal(old.Number, now.Number); Assert.NotEqual(old.Came, now.Came); t.Pass(0.2); Assert.Contains("New", t.Ears[0].Names); Assert.Equal(now.Came, t.Ears[0].Sight!.Fighters.Single(f => f.Number == now.Number).Came);
    }

    [Fact]
    public void EightInOneFightFitIntoThePacketsAndHearOfEverything()
    {
        // Eight with the longest names stand in the middle of every creature there is. All creatures strike, everything burns, and each game still gets its whole life.
        var map = Given.Map; var middle = map.Creatures[0].At; map = map with { Start = map.Clear(middle + new Vector2(0, -8), 1), Creatures = [.. Enumerable.Range(0, 30).Select(i => new Home(map.Creatures[i % map.Creatures.Length].Kind, middle + 6 * Flat.Facing(i)))] };
        var t = new Crowd(map, 8, also: "ember_bolt"); foreach (var f in t.Region.Fighters) { t.Put(f, map.Start + Flat.Facing(f.Number)); typeof(Fighter).GetProperty("Skill")!.SetValue(f, "greater_disarming_strike"); }
        var marked = 0; for (var i = 0; i < 200; i++)
        {
            foreach (var f in t.Region.Fighters) { f.Life.Hp = f.Most(); typeof(Fighter).GetProperty("Skill")!.SetValue(f, "greater_disarming_strike"); foreach (var b in t.Region.Beasts) { f.Do(() => f.Fight.Engage(b.Foe)); if (!b.Angry) b.Mind.Provoke(f); } } t.Pass(0.05);
            foreach (var ear in t.Ears) { Assert.InRange(ear.Largest, 1, Packets.MostBytes); Assert.Equal(8, ear.Sight!.Fighters.Length); Assert.InRange(ear.Sight.Beasts.Length, 8, Eyes.MostBeasts); marked = Math.Max(marked, ear.Sight.Beasts.Count(b => b.Marked)); }
        }
        Assert.True(marked > 3, $"{marked}"); Assert.All(t.Ears, e => { Assert.Equal(8, e.Names.Count()); Assert.True(e.More > 0); var parts = e.Heard.Where(x => x.Kind == EventKind.Life).ToList(); Assert.True(parts.Count >= parts[0].B && parts[0].B > 1); });
        // Each is told first of what is after them.
        foreach (var f in t.Region.Fighters) { var after = t.Region.Beasts.Where(b => b.Target == f).Select(b => (ushort)b.Number).ToHashSet(); var shown = t.Ears[f.Number].Sight!.Beasts.Select(b => b.Number).ToHashSet(); Assert.True(after.IsSubsetOf(shown) || shown.IsSubsetOf(after)); }
    }

    [Fact]
    public void RoundedNumbersComeOutAsTheServerHasThem()
    {
        var region = new PlayedRegion(C, Given.Map, 1); var f = region.Join("One", region.NewLife("elf")); foreach (var b in region.Beasts) b.Mind.Provoke(f); f = region.Join("Two", region.NewLife("elf"), region.Beasts[0].At + new Vector2(0, 2)); foreach (var b in region.Beasts) b.Mind.Provoke(f); var marks = 0;
        for (var i = 0; i < 25_000; i++)   // more than the 1,024 s after which a short moment begins anew
        {
            f.Life.Hp = f.Most(); f.Stands(region.Now); region.Step(); if (i % 7 != 0) continue; var sight = Sight.Of(region); Sight? came = null; Assert.True(Packets.Read(Packets.State(5, sight with { Beasts = [.. sight.Beasts.Take(8)] }, default, [], out _), (_, r) => { r.ReadUInt32(); came = Packets.ReadState(r).Sight; }));
            Assert.True(came!.Same(sight with { Beasts = [.. sight.Beasts.Take(8)] })); foreach (var b in region.Beasts.Take(8)) { var v = came.Beasts[b.Number]; Assert.InRange(MathF.Abs(Flat.Between(v.Yaw, b.Yaw)), 0, 1e-4f); Assert.InRange(Vector2.Distance(v.Velocity, b.Velocity), 0, 0.02f); if (v.Marked) { marks++; Assert.Equal(b.BlowAt, v.BlowAt, 1e-4); } }
        }
        Assert.True(marks > 10);
    }

    [Fact]
    public void ACallForHelpSaysWhoAndWhereEvenFromFarAway()
    {
        var t = new Crowd(Given.Map, 3); var f = t.Region.Fighters[1]; t.Pass(0.2); t.Put(f, t.Region.Fighters[0].At + new Vector2(200, 0)); t.Region.Calls(f); t.Pass(0.2);
        var e = Assert.Single(t.Ears[0].Heard, x => x.Kind == EventKind.Calls); Assert.Equal(("P1", f.At.X, f.At.Y), (e.Text, e.B, e.C)); Assert.Equal(2, Assert.Single(t.Ears[1].Heard, x => x.Kind == EventKind.Calls).A);
    }

    [Fact]
    public void SnaresAreOnlyToldOfFromCloseBy()
    {
        var at = Given.Map.Camps[0].Snares[1]; var t = new Crowd(Given.Map with { Start = Given.Map.Clear(new(at.X, at.Z - 40), 1), Creatures = [.. Given.Map.Creatures.Where(c => c.Kind == "goblin_raider")] }, 2); foreach (var b in t.Region.Beasts) b.Foe.Hp = b.Foe.Hp; t.Pass(1);
        IEnumerable<Event> Traps(int who, EventKind kind = EventKind.Trap) => t.Ears[who].Heard.Where(e => e.Kind == kind); Assert.Equal(3, t.Region.Snares.All.Count); Assert.Empty(Traps(0));
        var f = t.Region.Fighters[0]; var seen = (float)C.Config.Spec.Traps.SeenMeters; t.Put(f, new(at.X, at.Z - seen)); t.Pass(0.1); var told = Traps(0).Select(e => Snares.Read(e)).ToList(); Assert.NotEmpty(told); Assert.All(told, x => { Assert.Equal((Trapped.Raiders, false), (x.Owner, x.Fresh)); Assert.InRange(Vector2.Distance(new((float)x.Trap.X, (float)x.Trap.Z), f.At), 0, seen + 3); }); Assert.Empty(Traps(1));
        // It closes. Whoever stands near sees that, also without having seen the snare.
        t.Put(f, new(at.X, at.Z)); t.Region.Snares.Trod(f); t.Pass(0.1); Assert.Single(Traps(0, EventKind.Sprung)); Assert.Single(Traps(1)); Assert.Single(Traps(1, EventKind.Sprung)); t.Pass(1); Assert.Equal(Traps(0).Count(), Traps(0).Select(e => Snares.Read(e).Number).Distinct().Count());   // each once
    }

    [Theory]
    [InlineData(5, 0.04)]
    [InlineData(6, 0.12)]
    public void EightTestPlayersFightTogetherAndEveryoneIsPaid(int seed, double delay)
    {
        var bout = new Bout("Raiders", "goblin_raider", 3); var t = new Table(C, bout.On(Given.Map), new Network(delay, 0.02, 0.05), (ulong)seed); for (var i = 0; i < 8; i++) t.Sit($"Bot {i}", i % 2 == 0 ? "human" : "dwarf", (ulong)(seed * 10 + i), i % 3 == 0);
        var start = new List<(double, double)>(); Assert.True(t.Run(120, () => { if (t.Region.Fighters.Count < 8) return false; if (start.Count == 0) start.AddRange(t.Region.Fighters.Select(f => ((double)f.Life.Belongings!.Coin, f.Life.Counter(Counters.Kills)))); return t.Region.Beasts.TrueForAll(b => !b.Solid); }));
        t.Settle(); Assert.Equal(0, t.Different); Assert.True(t.Compared > 8 * 100); Assert.Empty(Trials.Check(t, start)); Assert.All(t.Seats, s => Assert.Equal(7, s.Link.Others.Count())); Assert.All(t.Seats, s => Assert.All(s.Link.Others, o => Assert.Equal(t.Region.Fighters[o.Number].Name, o.Name)));
        // Nobody needs more than the 60 kB a second that the plan allows.
        Assert.InRange(t.Host.SentBytes / 1000.0 / t.Region.Now / 8, 1, 60);
    }
}
