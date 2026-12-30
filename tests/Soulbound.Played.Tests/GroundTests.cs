using System.Numerics;
using Soulbound.PlayedBots;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Played.Tests;

/// <summary>The body on the real ground: where it can go, what a fall and the water do, and what the land brings.</summary>
public class GroundTests
{
    private static Terrain Land => Given.Map.Land;

    /// <summary>One player far from every creature, whose game says where the body is, twenty times a second.</summary>
    private sealed class Walker
    {
        public readonly PlayedRegion Region; public readonly Fighter Who; private int _presses; public readonly List<Event> Heard = [];
        public Walker(Vector2 at, params string[] also)
        {
            Region = new PlayedRegion(Given.Content, Given.Map with { Creatures = [] }, 1) { Also = also }; Region.Told += (_, e) => Heard.Add(e); Who = Region.Join("Walker", Region.NewLife("human"), at); Says(at, Who.Height);
        }
        public string Why => string.Join(", ", Region.RefusedWhy.Select(w => $"{w.Value} {w.Key}"));
        public void Says(Vector2 at, float height, params Input[] presses) { Speaks(at, height, presses); Region.Step(); Who.Stands(Region.Now); }
        public void Speaks(Vector2 at, float height, params Input[] presses) { Region.Step(); Who.Hear(Region.Now, new Spot(Region.Now, at, 0, height), Who.Moved, presses); }
        /// <summary>Walks there as the game does, with its feet on what is under them.</summary>
        public void Walks(Vector2 to, float speed = 5.5f)
        {
            for (var n = 0; n < 4000 && Vector2.Distance(Who.At, to) > 0.01f && Region.RefusedSteps == 0; n++)
            {
                Region.Step(); var at = Who.At + Flat.Unit(to - Who.At) * MathF.Min(speed * (float)PlayedRegion.Seconds, Vector2.Distance(Who.At, to)); Who.Hear(Region.Now, new Spot(Region.Now, at, 0, Land.Under(new(at.X, Who.Height, at.Y))), Who.Moved, []); Region.Step(); Who.Hear(Region.Now, new Spot(Region.Now, Who.At, 0, Who.Height), Who.Moved, []);
            }
        }
        /// <summary>In the air as gravity has it, from a jump or off an edge, until it lands.</summary>
        public int Flies(Vector2 way, float speed, bool jump, float extra = 0)
        {
            var from = Who.Height; var began = Region.Now + PlayedRegion.Seconds; var body = Given.Map.Player; var press = jump ? new[] { new Input(++_presses, Press.Jump, began) } : []; var steps = 0;
            for (; steps < 200; steps++)
            {
                Region.Step(); var t = (float)(Region.Now - began); var at = Who.At + way * (float)PlayedRegion.Seconds; var y = from + speed * t - body.Gravity * t * t / 2 + extra; var floor = Land.Under(new(at.X, Who.Height, at.Y)); var down = steps > 0 && y <= floor;
                Who.Hear(Region.Now, new Spot(Region.Now, at, 0, down ? floor : y), Who.Moved, steps == 0 ? press : []); if (Region.RefusedSteps > 0) return steps; if (down) { Region.Step(); Who.Stands(Region.Now); return steps; }
            }
            return steps;
        }
    }

    [Fact]
    public void NobodyWalksThroughAWall()
    {
        var (a, b) = Cheats.Wall(Given.Map); var w = new Walker(a); w.Walks(b); Assert.Equal("a wall", Assert.Single(w.Region.RefusedWhy).Key); Assert.True(Vector2.Distance(w.Who.At, b) > 0.5f);
        var back = new Walker(b); back.Walks(b + Flat.Unit(b - a) * 0.5f); Assert.Equal("", back.Why);
    }

    [Fact]
    public void ABodyCrossesTheWholeLandWithoutBeingPutBack()
    {
        // Up hills, over the bridge, through the ruins: wherever a straight way has nothing in it.
        var random = new Random(9); var walked = 0.0; var ways = 0;
        while (walked < 3000)
        {
            var from = Given.Map.Middle + new Vector2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1) * (Given.Map.PlayRadius * 0.65f); var to = from + Flat.Facing((float)random.NextDouble() * MathF.Tau) * 60; var free = true; var foot = Land.On(from); foot.Y = Land.Under(foot);
            for (var i = 1; i <= 240 && free; i++) { var at = Vector2.Lerp(from, to, i / 240f); var next = new Vector3(at.X, Land.Under(new(at.X, foot.Y, at.Y)), at.Y); free = MathF.Abs(next.Y - foot.Y) < 0.25f && Land.Water(at.X, at.Y) < next.Y + 1 && Land.Passes(foot, next, 1) && Given.Map.Within(at) == at; foot = next; }
            if (!free) continue; var w = new Walker(from); w.Walks(to); Assert.Equal("", w.Why); Assert.Equal(w.Who.Life.Hp, w.Who.Most(), 3); walked += 60; ways++;
        }
        Assert.True(ways >= 50);
    }

    [Fact]
    public void NobodyFliesAndAJumpIsNoHigherThanItIs()
    {
        var at = Given.Map.Start; var honest = new Walker(at); var steps = honest.Flies(new(3, 0), Given.Map.Player.JumpSpeed, true); Assert.Equal("", honest.Why); Assert.InRange(steps, 8, 40); Assert.Equal(honest.Who.Most(), honest.Who.Life.Hp, 3);
        var silent = new Walker(at); silent.Flies(default, Given.Map.Player.JumpSpeed, false); Assert.Equal("in the air", Assert.Single(silent.Region.RefusedWhy).Key);   // it never said that it jumped
        var strong = new Walker(at); strong.Flies(default, Given.Map.Player.JumpSpeed * 1.6f, true); Assert.Equal("in the air", Assert.Single(strong.Region.RefusedWhy).Key);
        var hovers = new Walker(at); for (var i = 0; i < 40; i++) hovers.Says(at, honest.Who.Height + 1.2f); Assert.Contains("in the air", hovers.Region.RefusedWhy.Keys);
        var digs = new Walker(at); digs.Says(at, digs.Who.Height - 3); Assert.Equal("under the ground", Assert.Single(digs.Region.RefusedWhy).Key);
    }

    /// <summary>The edge of a roof: a place on it, one beside it on the ground, and how high it is.</summary>
    private static (Vector2 On, Vector2 Beside, float Roof) Roof()
    {
        var random = new Random(3);
        while (true)
        {
            var at = Given.Map.Town + new Vector2((float)random.NextDouble() * 80 - 40, (float)random.NextDouble() * 80 - 40); var roof = Land.Floor(Land.On(at) + Vector3.UnitY * 20, out var normal); if (roof - Land.Height(at.X, at.Y) < 6.5f || normal.Y < Terrain.Steepest) continue;
            for (var i = 0; i < 16; i++)
            {
                var beside = at + Flat.Facing(i * MathF.Tau / 16) * 1.5f; var foot = Land.Floor(Land.On(beside) + Vector3.UnitY * 20, out _); if (foot - Land.Height(beside.X, beside.Y) > 0.1f) continue; var clear = true; for (var k = 0; k < 8; k++) { var p = beside + Flat.Facing(k * MathF.Tau / 8) * 0.5f; clear &= Land.Floor(Land.On(p) + Vector3.UnitY * 20, out _) - Land.Height(p.X, p.Y) < 0.1f; } if (!clear) continue;
                if (Land.Passes(new(at.X, roof, at.Y), new(beside.X, roof, beside.Y), 1)) return (at, beside, roof);
            }
        }
    }

    [Fact]
    public void WhoeverComesDownHasFallenEvenIfTheySayNothingOfIt()
    {
        var (on, beside, roof) = Roof(); var body = Given.Map.Player; var ground = Land.Height(beside.X, beside.Y); var high = roof - ground;
        var honest = new Legs(Land, body, 1); honest.Stand(on, roof); Assert.False(honest.Aloft); Assert.Null(honest.Step(on, beside, roof, 0.05, false).Why); Assert.True(honest.Aloft); var fell = 0f;
        for (var i = 1; i < 100 && honest.Aloft; i++) { var t = i * 0.05f; var tread = honest.Step(beside, beside, MathF.Max(ground, roof - body.Gravity * t * t / 2), 0.05 + t, false); Assert.Null(tread.Why); fell += tread.Fell; }
        Assert.InRange(fell, high - 0.1f, high + 0.1f);
        var liar = new Legs(Land, body, 1); liar.Stand(on, roof); Assert.Null(liar.Step(on, beside, roof, 0.05, false).Why); var down = liar.Step(beside, beside, ground, 0.1, false); Assert.Null(down.Why); Assert.InRange(down.Fell, high - 0.1f, high + 0.1f);
        var climber = new Legs(Land, body, 1); climber.Stand(beside); Assert.NotNull(climber.Step(beside, on, roof, 0.3, false).Why);
        var leaps = new Legs(Land, body, 1); leaps.Stand(beside); leaps.Jump(0); Assert.NotNull(leaps.Step(beside, on, roof, 0.3, false).Why);
    }

    [Fact]
    public void AFallHurtsAsMuchAsInTheGame()
    {
        var w = new Walker(Given.Map.Start); var life = w.Region.NewLife("human"); var most = w.Who.Most(); var legs = new Legs(Land, Given.Map.Player, 1); var (on, beside, roof) = Roof(); legs.Stand(on, roof); legs.Step(on, beside, roof, 0.05, false); var fell = legs.Step(beside, beside, Land.Height(beside.X, beside.Y), 0.1, false).Fell;
        var hurt = w.Who.Fight.Land(fell); Assert.Equal(Falls.Share(life, fell, 0) * most, hurt, 6); Assert.True(hurt > 0); Assert.Equal(most - hurt, w.Who.Life.Hp, 6);
    }

    [Fact]
    public void DeepWaterCarriesSlowsAndDrowns()
    {
        var middle = Given.Map.Deep[Given.Map.Deep.Length / 2]; var way = Vector2.UnitX; for (var i = 0; i < 16; i++) { var bank = middle + Flat.Facing(i * MathF.Tau / 16) * 14; if (Land.Water(bank.X, bank.Y) < Land.Height(bank.X, bank.Y) - 0.3f && Land.Height(bank.X, bank.Y) < Land.Water(middle.X, middle.Y) + 2.5f) { way = Flat.Unit(bank - middle); break; } }
        var w = new Walker(middle + way * 14); var level = Land.Water(middle.X, middle.Y); Assert.False(w.Who.Deep);
        void Goes(Vector2 to, float speed, float depth = 1.4f, int most = 2000)
        {
            for (var i = 0; i < most && Vector2.Distance(w.Who.At, to) > 0.05f && w.Region.RefusedSteps == 0; i++) { var at = w.Who.At + Flat.Unit(to - w.Who.At) * MathF.Min(speed * 0.1f, Vector2.Distance(w.Who.At, to)); var floor = Land.Under(new(at.X, w.Who.Height, at.Y)); w.Says(at, MathF.Max(floor, MathF.Min(MathF.Max(level - depth, w.Who.Height - 0.3f), Math.Max(floor, level - depth)))); }
        }
        var swims = Given.Map.Player.Run * (float)w.Who.Fight.WaterSpeed(false); Goes(middle, swims); Assert.Equal("", w.Why); Assert.True(w.Who.Deep); Assert.True(w.Who.Fight.Afloat); Assert.False(w.Who.Fight.Under); Assert.Equal(w.Who.Most(), w.Who.Life.Hp, 3);
        for (var i = 0; i < 200; i++) w.Says(middle, level - 1.4f - MathF.Min(1.2f, i * 0.1f)); Assert.Equal("", w.Why); Assert.True(w.Who.Fight.Under); Assert.True(w.Who.Fight.Effort.Breath < w.Who.Fight.Effort.MostBreath);
        for (var i = 0; i < 6000 && !w.Who.Fight.Fallen; i++) w.Says(middle, level - 2.6f); Assert.True(w.Who.Fight.Fallen); Assert.Equal(Doing.Down, w.Who.Doing);
        var fast = new Walker(middle + way * 14); w = fast; Goes(middle, swims); Assert.Equal("", w.Why); Goes(Given.Map.Deep[^1], Given.Map.Player.Sprint); Assert.Equal("too fast", Assert.Single(fast.Region.RefusedWhy).Key);
    }

    [Fact]
    public void AJumpUpOrDownASlopeIsNoFlight()
    {
        // This was taken for flying once, when real games walked over the whole land.
        var random = new Random(5); var jumps = 0;
        while (jumps < 60)
        {
            var at = Given.Map.Middle + new Vector2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1) * (Given.Map.PlayRadius * 0.6f); var way = Flat.Facing((float)random.NextDouble() * MathF.Tau); var foot = Land.On(at); var free = Land.Under(foot) - foot.Y < 0.01f && Land.Water(at.X, at.Y) < foot.Y;
            for (var i = 1; i <= 28 && free; i++) { var next = at + way * i * 0.25f; var on = Land.On(next); free = MathF.Abs(on.Y - foot.Y) < 0.2f && Land.Under(on) - on.Y < 0.01f && Land.Water(next.X, next.Y) < on.Y && Land.Clear(foot with { Y = foot.Y + 1 }, on with { Y = on.Y + 1 }); foot = on; }
            if (!free) continue; var w = new Walker(at); w.Walks(at + way * 0.5f); w.Flies(way * Given.Map.Player.Run, Given.Map.Player.JumpSpeed, true); Assert.Equal("", w.Why); jumps++;
        }
    }

    [Theory, InlineData(true), InlineData(false)]
    public void AHikeWithJumpsOverHillsIsNeverRefused(bool told)
    {
        // A body as the game moves it, sixty times a second with a long frame now and then, that often jumps again the moment it lands.
        // Now and then such a jump was refused, because the server had not heard of the rock it landed on. The game tells of a landing at once now. Where that message is lost, the server works it out.
        var body = Given.Map.Player; var jumps = 0; var refused = new List<string>();
        for (var seed = 1; seed <= 60; seed++)
        {
            var random = new Random(seed); float Any(float from, float to) => from + (to - from) * (float)random.NextDouble(); Vector2 Somewhere() => Flat.Facing(Any(0, MathF.Tau));
            Vector2 at; do at = Given.Map.Middle + new Vector2(Any(-1, 1), Any(-1, 1)) * (Given.Map.PlayRadius * 0.6f); while (Land.Water(at.X, at.Y) > Land.Height(at.X, at.Y) - 1 || Land.Under(Land.On(at) with { Y = 99 }) > Land.On(at).Y + 0.1f);
            var w = new Walker(at); var region = w.Region; var began = region.Now; var time = began; var road = new Queue<(double At, Spot Spot, Input[] Presses)>(); var unheard = new List<Input>(); var sent = 0.0; var number = 0;
            float y = w.Who.Height, eased = y, air = 0, run = body.Run, turns = 2, waits = Any(0, 2); var stands = true; var stood = true; var way = Somewhere(); var speed = Vector2.Zero;
            while (time < began + 60 && region.RefusedSteps == 0)
            {
                var dt = random.Next(200) == 0 ? Any(0.05f, 0.2f) : 1 / 60f; time += dt; var tells = false;
                if ((turns -= dt) < 0) { turns = Any(0.5f, 4); way = Somewhere(); run = random.Next(2) == 0 ? body.Run : body.Sprint; }
                if ((waits -= dt) < 0 && stands) { waits = random.Next(3) == 0 ? 0 : Any(0.4f, 3); air = body.JumpSpeed; stands = false; jumps++; unheard.Add(new Input(++number, Press.Jump, time)); tells = true; }
                speed = Vector2.Lerp(speed, way * run, 1 - MathF.Exp(-(stands ? 14 : 3.5f) * dt)); var to = at + speed * dt; var floor = Land.Under(new(to.X, y, to.Y));
                // It turns back from water, from the end of the land, and from whatever the real feet would run into.
                if (Land.Water(to.X, to.Y) > floor - 0.5f || Given.Map.Within(to) != to || Land.Under(new(to.X, y + 1.4f, to.Y)) > y + 0.42f || stands && floor > y + 0.3f || !Land.Passes(new(at.X, y, at.Y), new(to.X, MathF.Max(y, floor), to.Y), 1)) { way = Somewhere(); speed = default; to = at; floor = Land.Under(new(at.X, y, at.Y)); }
                at = to; if (stands && floor < eased - 0.45f) stands = false;
                if (stands) y = eased += (floor - eased) * (1 - MathF.Exp(-22 * dt)); else { air -= body.Gravity * dt; y += air * dt; if (y <= floor && air < 0) { y = eased = floor; stands = true; air = 0; } }
                if (stands != stood) { stood = stands; tells |= told; }
                if (tells || time - sent >= 0.05 - 1e-6) { sent = time; road.Enqueue((time + 0.04 + Any(0, 0.02f), new Spot(time, at, 0, y), [.. unheard])); }
                while (region.Now + PlayedRegion.Seconds <= time)
                {
                    region.Step(); while (road.TryPeek(out var m) && m.At <= region.Now) { road.Dequeue(); w.Who.Hear(region.Now, m.Spot, w.Who.Moved, m.Presses); unheard.RemoveAll(p => p.Number <= w.Who.LastInput); }
                }
            }
            if (region.RefusedSteps > 0 && !region.RefusedWhy.ContainsKey("a wall")) refused.Add($"{w.Why} after {time - began:0.0} s with seed {seed}");   // this body has no width, so it can touch a wall that the real one keeps away from
        }
        Assert.Equal("", string.Join("; ", refused)); Assert.True(jumps > 1500, $"Only {jumps} jumps");
    }

    [Fact]
    public void WhoeverLandsOnARimMayJumpFromItButNotFromTheAir()
    {
        var (on, beside, roof) = Roof(); var way = Vector2.Normalize(beside - on); float held = 0, free = 1; for (var i = 0; i < 20; i++) { var half = (held + free) / 2; var p = Vector2.Lerp(on, beside, half); if (Land.Under(new(p.X, roof, p.Y)) > roof - 1) held = half; else free = half; }
        var rim = Vector2.Lerp(on, beside, held); Assert.NotNull(Lands(0.2f)); Assert.Null(Lands(0.8f));
        float? Lands(float past) { var legs = new Legs(Land, Given.Map.Player, 1); var at = rim + way * past; legs.Stand(at, roof + 0.4f); return legs.Touch(at, 1); }
    }

    [Fact]
    public void WhoeverIsRefusedInTheAirComesDownAndDoesNotGlide()
    {
        var (on, beside, roof) = Roof(); var ground = Land.Height(beside.X, beside.Y); var g = Given.Map.Player.Gravity; var legs = new Legs(Land, Given.Map.Player, 1); legs.Stand(on, roof); Assert.Null(legs.Step(on, beside, roof, 0.05, false).Why);
        var at = 0.05; string? why = null; while (why is null && at < 5) { at += 0.05; why = legs.Step(beside, beside, roof, at, false).Why; } Assert.Equal("in the air", why); Assert.InRange(at, 0.1, 0.4); Assert.Equal(0, legs.Refused(at));
        // Its own game puts it back, and it falls from there a moment later.
        var honest = new Legs(Land, Given.Map.Player, 1); honest.Stand(on, roof); honest.Step(on, beside, roof, 0.05, false); honest.Refused(0.1); var fell = 0f; for (var t = 0.0; honest.Aloft; t += 0.05) { var tread = honest.Step(beside, beside, MathF.Max(ground, roof - g * (float)(t * t) / 2), 0.3 + t, false); Assert.Null(tread.Why); fell += tread.Fell; } Assert.InRange(fell, roof - ground - 0.1f, roof - ground + 0.1f);
        // Whoever goes on hanging there falls at once.
        why = null; for (var i = 0; why is null && i < 100; i++) { at += 0.05; why = legs.Step(beside, beside, roof, at, false).Why; } Assert.Equal("in the air", why); Assert.InRange(legs.Refused(at), roof - ground - 0.1f, roof - ground + 0.1f); Assert.False(legs.Aloft); Assert.Equal(ground, legs.Height, 2);
    }

    [Theory, InlineData(0.1f), InlineData(0.4f)]
    public void AJumpFromARunDownhillCounts(float above)
    {
        // The game eases a running body down a slope, so it is drawn a little above it. Such a jump was once taken for a second one in the air, and what followed for flying.
        var w = new Walker(Given.Map.Start); var on = w.Who.Height; w.Speaks(w.Who.At, on + above); w.Flies(Vector2.UnitX * 5, Given.Map.Player.JumpSpeed, true); Assert.Equal("", w.Why); Assert.DoesNotContain(w.Heard, e => e.Kind == EventKind.Refused);
        // Pressing twice on the way up is still one jump, for somebody without the gift.
        var twice = new Walker(Given.Map.Start); twice.Speaks(twice.Who.At, on + 0.05f, new Input(1, Press.Jump, twice.Region.Now)); twice.Speaks(twice.Who.At, on + above, new Input(2, Press.Jump, twice.Region.Now)); for (var i = 0; i < 12; i++) twice.Region.Step(); Assert.Contains(twice.Heard, e => e.Kind == EventKind.Refused);
    }

    [Fact]
    public void ABodyRestsOnARimAFootWideButNotFartherOut()
    {
        // A game that ran over the railing of the bridge was put back: its body still rested on the rail while its middle was past it.
        var (on, beside, roof) = Roof(); float held = 0, free = 1; for (var i = 0; i < 20; i++) { var half = (held + free) / 2; var p = Vector2.Lerp(on, beside, half); if (Land.Under(new(p.X, roof, p.Y)) > roof - 1) held = half; else free = half; }
        var way = Vector2.Normalize(beside - on); var rim = Vector2.Lerp(on, beside, held); Assert.Null(Hangs(0.25f)); Assert.Equal("in the air", Hangs(0.6f));
        string? Hangs(float past)
        {
            var legs = new Legs(Land, Given.Map.Player, 1); var out2 = rim + way * past; var high = Land.Under(new(rim.X - way.X * 0.05f, roof + 0.5f, rim.Y - way.Y * 0.05f)); legs.Stand(rim - way * 0.05f, high); var why = legs.Step(rim - way * 0.05f, out2, high, 0.05, false).Why;
            for (var at = 0.1; at < 3 && why is null; at += 0.05) why = legs.Step(out2, out2, high, at, false).Why; return why;
        }
    }

    [Fact]
    public void LightningComesWhereTheyStoodAndSteppingAsideIsEnough()
    {
        var rules = Given.Content.Config; var spot = (float)rules.Assumed.LiveDangers.SpotMeters; var hits = 0; var misses = 0;
        foreach (var aside in new[] { false, true })
        {
            var at = Given.Map.Start + new Vector2(0, 30); var w = new Walker(at); var land = w.Who.Fight.Dangers!; Assert.False(w.Who.Fight.Outside.Safe);
            Event Came(Omen what) => w.Heard.LastOrDefault(e => e.Kind == EventKind.Land && e.Who == (int)what);
            for (var i = 0; i < 2000 && land.Coming?.Sudden != true; i++) { land.Clear(); land.Advance(1e7, w.Who.Fight.Outside); } var comes = Came(Omen.Comes); Assert.Equal(land.Coming!.Id, comes.Text); Assert.Equal(at, new(comes.A, comes.B)); Assert.InRange(Event.Until(comes.C, w.Who.Known), land.SecondsLeft - 0.01, land.SecondsLeft + 0.01);
            if (aside) w.Walks(at + new Vector2(spot + 0.5f, 0)); for (var i = 0; i < 200 && land.Coming is not null; i++) w.Says(w.Who.At, w.Who.Height);
            Assert.Null(land.Coming); if (aside) { misses++; Assert.Equal(comes.Text, Came(Omen.Misses).Text); Assert.Equal(w.Who.Most(), w.Who.Life.Hp, 3); continue; }
            hits++; Assert.Equal(comes.Text, Came(Omen.Strikes).Text); Assert.True(w.Who.Life.Hp < w.Who.Most()); Assert.True(w.Who.Fight.Lingers); Assert.True(Came(Omen.Hurts).C > 0);
            // A shelter ends what goes on hurting.
            w.Walks(new(0, 5), 5); Assert.Equal("", w.Why); Assert.True(w.Who.Fight.Sheltered); Assert.False(w.Who.Fight.Lingers); Assert.Equal(EventKind.Land, Came(Omen.Ends).Kind);
        }
        Assert.Equal((1, 1), (hits, misses));
    }

    [Fact]
    public void WhatIsBehindAWallIsNeitherSeenNorHit()
    {
        var free = Given.Map with { Town = new(5000, 5000) }; var (a, b) = Cheats.Wall(Given.Map, at => free.Clear(at, 1) == at); var map = free with { Creatures = [new Home("dire_boar", b)] }; var region = new PlayedRegion(Given.Content, map, 1) { Also = ["radiant_bolt"] }; var boar = region.Beasts[0]; Assert.True(Vector2.Distance(boar.At, b) < 1.5f);
        var who = region.Join("Mage", region.NewLife("human"), a); for (var i = 0; i < 4; i++) { region.Step(); who.Stands(region.Now); } Assert.False(Land.Sees(who.Feet, 1, boar.Feet, boar.Kind.Middle)); var whole = boar.Foe.Hp;
        void Goes(double seconds, params Input[] presses) { for (var i = 0; i < seconds / PlayedRegion.Seconds; i++) { region.Step(); who.Stands(region.Now, i == 0 ? presses : []); } }
        var way = Flat.Unit(boar.At - a); Goes(Given.Content.Config.Assumed.LiveCombat.CastSeconds + 0.1, new Input(1, Press.Skill, region.Now + 0.05, Input.Nobody, "radiant_bolt")); Goes(1, new Input(2, Press.Loose, region.Now + 0.05, 0, "", way)); Assert.Equal(whole, boar.Foe.Hp); Assert.False(who.Fight.Casting);
    }
}
