using System.Numerics;
using Soulbound.Rules;

namespace Soulbound.World;

/// <summary>Breath, bite and tail. Below two thirds it takes off and draws three lanes of fire across its lair. The old dragon in its nest fights the same way, without the roar.</summary>
public sealed class AshenWyrm(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private double _taken; private float _breathAt = -1; private BossMark? _last; private IRival? _chased;

    protected override void Begins() { _breathAt = -1; _last = null; Foe.Aloft = false; NotBefore("breath", 5); }
    protected override void PartBegins() { if (Part == 2) NotBefore("flight", 1); else NotBefore("roar", 1); }
    protected override bool Special()
    {
        if (_breathAt >= 0 && Time >= _breathAt) { _breathAt = -1; Start(Def.Move("breath")); return true; }
        if (Part < 2 || !Due("flight", Of("flightEvery"))) return false;
        Foe.Aloft = true; _taken = 0; Mind.Looks("fly"); var m = Def.Move("fire_lane"); var warns = (float)m.Warns; ToTheRim();
        for (var i = 0; i < m.Count; i++) { var shows = 1.2f + i * (float)m.Gap; var chases = i == m.Count - 1; var k = Mark(m.Id, At, 0, shows, chases ? warns + 1.8f : warns); if (chases) _last = k; }
        return true;
    }
    private void ToTheRim() => Mind.Comes(Middle + Space.Facing(Luck.Between(0, Space.Tau)) * (Radius - 2));
    private void Aim(BossMark k, IRival at) { k.At = At; k.Yaw = Space.YawTo(Space.Flat(at.At - At)); Mind.Yaws(k.Yaw); }
    protected override void Shows(BossMark k) { if (k.Move.Id != "fire_lane") return; if (Marks.FindIndex(m => m.Move.Id == "fire_lane") is var first && Marks[first] != k) return; if (Standing.Count > 0) { _chased = Standing[Luck.Between(0, Standing.Count - 1)]; Aim(k, _chased); } }
    protected override void Always(float dt)
    {
        if (!Foe.Aloft || _last is not { Shown: true } k || Marks.Count > 1 || _chased is not { } c || !Standing.Contains(c)) return;
        if (k.LandsIn > k.Move.Warns) Aim(k, c); else k.Under ??= c;   // it follows one of them, and then it is on its way
    }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id == "roar") { _breathAt = Time + 1; Busy(1.2f); return; }
        if (k.Move.Id != "fire_lane") return; if (k != _last) { Mind.Comes(Middle + Space.Facing(k.Yaw) * (Radius - 2)); return; }
        var f = Space.Facing(k.Yaw); var hit = _chased is { } c ? Things.Find(t => t.Kind == "pillar" && Space.Flat(t.At - k.At) is var to && Space.Dot(to, f) > 0 && Space.Length(to - f * Space.Dot(to, f)) < Of("pillarMeters") && Far(t.At, _spot) < Of("pillarNear")) : null; _last = null; Foe.Aloft = false;
        Mind.Comes(hit?.At ?? Middle + f * (Radius * 0.5f)); Busy(1); if (hit is not null) Opens();
    }
    private Vector3 _spot;
    internal override void Hurt(IRival by, double damage) { if (!Foe.Aloft) return; _taken += damage; if (_taken < Of("fallShare") * Foe.MaxHp) return; Foe.Aloft = false; _last = null; Marks.Clear(); if (!Opens()) Busy(1); }
    protected override void Away(float dt) { if (_chased is { } c && _last is { } k && k.LandsIn > k.Move.Warns - 0.05f) _spot = c.At; }
    public override (Vector3, LairThing?)? Advice(IRival me)
    {
        if (!Foe.Aloft || !MayOpen || _last is not { } k || k.Shown && _chased != me || !k.Shown && k.ShowsIn > 1.5f) return null;
        return Things.Where(t => t.Kind == "pillar").MinBy(t => Far(t.At, me.At)) is { } p ? (p.At + Space.Unit(Space.Flat(p.At - At)) * (p.Radius + 1), null) : null;
    }
}

/// <summary>Bolts, a circle under a player, and skeletons. From the second part on its heart lies in a chest in one of four graves.</summary>
public sealed class BoneRegent(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private LairThing? _chest;
    protected override void Begins() => _chest = null;
    protected override void PartBegins() { if (_chest is not null || Part < 2) return; var graves = Things.FindAll(t => t.Kind == "grave"); _chest = Breakable("chest", graves[Luck.Between(0, graves.Count - 1)].At, 0.8f, Of("chestHealth"), Of("chestArmor")); }
    protected override void Always(float dt)
    {
        if (_chest is not { Gone: false } c) return; c.Glows = Marks.Count > 0;
        if (!c.Foe!.Alive) { c.Gone = true; Opens(); } else if (Part == 3) Heals(Of("healShare") * dt);
    }
    public override (Vector3, LairThing?)? Advice(IRival me) => _chest is { Gone: false } c ? (c.At, c) : null;
}

/// <summary>Bite, waves and whirlpools. It dives and comes up under somebody, and gets stuck if that is a wreck.</summary>
public sealed class DrownedLeviathan(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private float _under, _dives;
    protected override void PartBegins() { if (Part == 2) Later(5); else NotBefore("lightning", 6); }
    private void Later(float seconds) { NotBefore("dive", seconds); _dives = Time + seconds; }
    protected override bool Special()
    {
        if (Part == 3 && Due(Def.Move("lightning"))) { Everywhere("lightning", [.. Things.Where(t => t.Kind == "rock").Select(t => new Spot(Shape.Circle, t.At, 0, t.Radius, 0))]); return true; }
        if (Part < 2 || !Due("dive", Of("diveEvery"))) return false; _dives = Time + Of("diveEvery"); Foe.OutOfReach = true; _under = Of("underSeconds"); Mind.Looks("dive"); Lair.Happens("dive", At); return true;
    }
    protected override void Away(float dt) { if (_under <= 0) return; _under -= dt; if (_under > 0) return; if ((Target ?? Nearest(Middle)) is { } r) Mark("surface", r.At); else _under = 0.5f; }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id != "surface") return; Foe.OutOfReach = false; Mind.Comes(k.At); if (Things.Exists(t => t.Kind == "wreck" && Far(t.At, k.At) <= t.Radius + Of("wreckMeters"))) Opens();
    }
    public override (Vector3, LairThing?)? Advice(IRival me)
    {
        if (Part < 2 || !MayOpen || !(Foe.OutOfReach && _under > 0 || !Foe.OutOfReach && _dives - Time < 4)) return null;
        return Things.Where(t => t.Kind == "wreck").MinBy(t => Far(t.At, me.At)) is { } w ? (w.At + Space.Unit(Space.Flat(me.At - w.At)) * (w.Radius + 1), null) : null;
    }
}

/// <summary>Lanes of thorns and roots. Three buds spread blight, and heal her at the end, until somebody cuts them.</summary>
public sealed class MotherOfThorns(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private readonly List<(LairThing Bud, BadGround Blight)> _buds = []; private float _since;
    protected override void Begins() => _buds.Clear();
    protected override void PartBegins() { if (Part == 2) NotBefore("buds", 1); }
    protected override void Always(float dt)
    {
        var had = _buds.Count; foreach (var (bud, blight) in _buds) if (bud.Foe!.Alive) { blight.Left = 3; blight.Length = Math.Min(Of("blightMost"), blight.Length + Of("blightGrows") * dt); if (Part == 3) Heals(Of("healShare") * dt); } else { bud.Gone = true; blight.Left = Math.Min(blight.Left, 2); }
        _buds.RemoveAll(b => b.Bud.Gone); if (had > 0 && _buds.Count == 0) { Things.RemoveAll(t => t.Kind == "bud"); if (Time - _since <= Of("budsWithin")) Opens(); }
        if (Part < 2 || _buds.Count > 0 || !Free || !Due("buds", Of("budsEvery"))) return;
        _since = Time; var turn = Luck.Between(0, Space.Tau); var many = (int)Of("buds"); for (var i = 0; i < many; i++) { var at = Middle + Space.Facing(turn + i * Space.Tau / many) * (Radius * 0.3f); var bud = Breakable("bud", at, 0.6f, Of("budHealth"), Of("budArmor")); var blight = new BadGround { What = "blight", At = bud.At, Length = 1, Left = 3, Power = Of("blightPower") }; Grounds.Add(blight); _buds.Add((bud, blight)); }
        Lair.Happens("buds", At);
    }
    public override (Vector3, LairThing?)? Advice(IRival me) => _buds.Count == 0 ? null : _buds.MinBy(b => Far(b.Bud.At, me.At)).Bud is var bud ? (bud.At, bud) : null;
}

/// <summary>Bolts, and lightning under one after another. In its storm only three standing stones are safe, and in the end only one of them is left.</summary>
public sealed class StormKing(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private IEnumerable<LairThing> Stones => Things.Where(t => t is { Kind: "stone", Gone: false });
    protected override void PartBegins() { if (Part == 2) NotBefore("storm", 3); }
    protected override bool Special() { if (Part < 2 || !Due(Def.Move("storm"))) return false; Everywhere("storm", [.. Stones.Select(t => new Spot(Shape.Circle, t.At, 0, t.Radius, 0))]); return true; }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id == "storm" && Part == 3 && Stones.Count() > 1) { var all = Stones.ToList(); var gone = all[Luck.Between(0, all.Count - 1)]; gone.Gone = true; Lair.Happens("breaks", gone.At); }
        if (k.Move.Id == "strike" && Stones.Any(t => Far(t.At, k.At) <= k.Length + t.Radius * 0.5f && Far(t.At, At) <= Of("stoneMeters"))) Opens();
    }
    public override (Vector3, LairThing?)? Advice(IRival me) => MayOpen && Marks.Exists(k => k.Move.Id == "strike" && k.Under == me && k.LandsIn > k.Warns * 0.45f) && Stones.MinBy(t => Far(t.At, At)) is { } s ? (s.At + Space.Unit(Space.Flat(me.At - s.At)) * 1.5f, null) : null;
}

/// <summary>Slow sweeps and stamps. It drains the motes of whoever stays near, and in the end draws everybody in and bursts, unless its open core is struck.</summary>
public sealed class HollowTitan(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private readonly Dictionary<IRival, float> _near = []; private double _taken; private BossMark? _burst;
    protected override void Begins() { _near.Clear(); _burst = null; }
    protected override void PartBegins() { if (Part == 3) NotBefore("core", 3); }
    protected override void Always(float dt)
    {
        if (_burst is not null && !Marks.Contains(_burst)) _burst = null; if (Part < 2) return;
        foreach (var r in Standing) { var now = Far(r.At, At) <= Of("drainMeters") ? _near.GetValueOrDefault(r) + dt : 0; _near[r] = now; if (now > 3) r.Does(() => r.Fight.BossDrains(Of("drainPerSecond") * dt)); }
    }
    protected override bool Special() { if (Part < 3 || !Due("core", Of("coreEvery"))) return false; _taken = 0; _burst = Mark("burst", At); Mind.Looks("core"); Lair.Happens("core", At); return true; }
    /// <summary>Its core lies open while it draws everybody in.</summary>
    public bool CoreOpen => _burst is not null;
    internal override void Hurt(IRival by, double damage) { if (_burst is null || (_taken += damage) < Of("coreShare") * Foe.MaxHp) return; _burst = null; if (!Opens()) Marks.Clear(); }
    public override (Vector3, LairThing?)? Advice(IRival me) => _burst is { LandsIn: > 2 } ? (At, null) : null;
}

/// <summary>Void bolts, and steps to behind somebody. Tears join two places, and its own bolt can come back out of one.</summary>
public sealed class Riftborn(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private float _close; private readonly Dictionary<IRival, float> _through = []; private readonly HashSet<BossMark> _back = [];
    private List<LairThing> Tears => Things.FindAll(t => t.Kind == "tear");
    protected override void Begins() { _through.Clear(); _back.Clear(); NotBefore("step", 6); }
    protected override void PartBegins() { if (Part == 2) NotBefore("tears", 1); else NotBefore("void", 8); }
    protected override void Always(float dt)
    {
        if (Time > _close) Things.RemoveAll(t => t.Kind == "tear");
        if (Tears is [var a, var b]) foreach (var r in Standing) foreach (var (into, outOf) in ((LairThing, LairThing)[])[(a, b), (b, a)]) if (Far(r.At, into.At) < 0.9f && _through.GetValueOrDefault(r) < Time) { _through[r] = Time + 3; r.Put(OnGround(outOf.At + Space.Unit(Space.Flat(Middle - outOf.At)) * 1.5f)); Lair.Happens("through", outOf.At); break; }
    }
    protected override bool Special()
    {
        if (Part >= 2 && Due("tears", Of("tearsEvery"))) { _close = Time + Of("tearsLast"); var way = Space.Facing(Luck.Between(0, Space.Tau)) * (Radius * 0.5f); foreach (var at in (Vector3[])[Middle + way, Middle - way]) Things.Add(new("tear", OnGround(at), Of("tearMeters"))); Lair.Happens("tears", At); }
        if (Part == 3 && Due(Def.Move("void"))) { Everywhere("void", [], Radius - Of("rim")); return true; }
        if (Target is not { } t || !Due("step", Of("stepEvery"))) return false;
        var to = t.At + Space.Unit(Space.Flat(t.At - At)) * (3 + Mind.Bulk * 0.4f); if (Far(to, Middle) > Radius - 1) to = t.At - Space.Unit(Space.Flat(t.At - At)) * 3; Mind.Comes(to); Lair.Happens("step", to); Start(Def.Move("rend")); return true;
    }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id != "bolt") return; if (_back.Remove(k)) { if (Move.Reaches(Shape.Lane, k.Length, Of("throughMeters") * 2, k.At, k.Yaw, At)) Opens(); return; }
        if (Tears is not [var a, var b]) return; var f = Space.Facing(k.Yaw);
        foreach (var (into, outOf) in ((LairThing, LairThing)[])[(a, b), (b, a)]) if (Move.Reaches(Shape.Lane, k.Length, into.Radius * 2, k.At, k.Yaw, into.At)) { _back.Add(Mark("bolt", outOf.At, k.Yaw, busy: false)); return; }
    }
    public override (Vector3, LairThing?)? Advice(IRival me)
    {
        if (!MayOpen || Tears is not [var a, var b]) return null; var (near, far) = Far(a.At, At) < Far(b.At, At) ? (b, a) : (a, b); if (Target != me) return null;
        var line = Space.Unit(Space.Flat(near.At - far.At)); return (near.At + line * 2.2f, null);   // so that it stands between the two when it shoots
    }
}

/// <summary>Three riders one after another, and the Huntsman's bow. Two false Huntsmen ride with him for a while: no hoofbeats, no dust and no shadow.</summary>
public sealed class WildHunt(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private float _until, _came; private IEnumerable<LairThing> False => Things.Where(t => t is { Kind: "false", Gone: false });
    protected override void Begins() { _until = 0; NotBefore("riders", 6); }
    protected override void PartBegins() { if (Part == 2) NotBefore("false", 1); else NotBefore("all_riders", 5); }
    protected override void Always(float dt)
    {
        foreach (var t in False) if (!t.Foe!.Alive) { t.Gone = true; Lair.Happens("gone", t.At); } if (Time > _until) Things.RemoveAll(t => t.Kind == "false"); else if (Due("pretends", 2.5f)) foreach (var t in False) if (Nearest(t.At) is { } r) Marks.Add(Pretended(t, r));
    }
    private BossMark Pretended(LairThing t, IRival r) { var m = Def.Move("bow"); return new() { Move = m, Shape = Shape.Lane, Length = (float)m.Length, Width = (float)m.Width, At = t.At, Yaw = Space.YawTo(Space.Flat(r.At - t.At)), LandsIn = (float)m.Warns, Warns = (float)m.Warns, False = true }; }
    protected override bool Special()
    {
        if (Part == 3 && Due(Def.Move("all_riders")))
        {
            var yaw = Luck.Between(0, Space.Tau); var mean = Vector3.Zero; foreach (var r in Standing) mean += r.At; mean = new(mean.X / Standing.Count, 0, mean.Z / Standing.Count); var f = Space.Facing(yaw); var side = new Vector3(f.Z, 0, -f.X);
            var off = Math.Clamp(Space.Dot(Space.Flat(mean - Middle), side) + (Luck.Between(0, 1) == 0 ? 1 : -1) * Luck.Between(5f, 10f), -Radius * 0.6f, Radius * 0.6f); Everywhere("all_riders", [new(Shape.Lane, OnGround(Middle + side * off - f * Radius * 1.5f), yaw, Radius * 3, Of("gap"))]); return true;
        }
        if (Part >= 2 && Due("false", Of("falseEvery")))
        {
            _came = Time; _until = Time + Of("falseLast"); var turn = Luck.Between(0, Space.Tau); Vector3 Place(int i) => OnGround(Middle + Space.Facing(turn + i * Space.Tau / 3) * (Radius * 0.5f)); Mind.Comes(Place(0)); for (var i = 1; i < 3; i++) Breakable("false", Place(i), Mind.Bulk, 1, 0); Lair.Happens("false", At); return true;
        }
        if (!Due(Def.Move("riders"))) return false; var m = Def.Move("riders"); var first = Luck.Between(0, Standing.Count - 1);
        for (var i = 0; i < m.Count; i++) { var r = Standing[(first + i) % Standing.Count]; var yaw = Luck.Between(0, Space.Tau); Mark("riders", r.At - Space.Facing(yaw) * (Radius), yaw, i * (float)m.Gap); }
        Mind.Looks("riders"); return true;
    }
    internal override void Hurt(IRival by, double damage) { if (Time < _until && Time - _came > 1.5f && False.Any()) { if (Opens()) { _until = 0; Things.RemoveAll(t => t.Kind == "false"); } } }
}

/// <summary>A greatsword, two charges and two ogres. Near his banners he and his people hit harder, and he comes in anger for one that is pulled down.</summary>
public sealed class Warlord(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private readonly Dictionary<LairThing, float> _pulls = []; private Vector3? _robbed; private bool _swung;
    private IEnumerable<LairThing> Banners => Things.Where(t => t.Kind == "banner");
    protected override float Pace => Part == 3 ? Of("alonePace") : 1;
    protected override void Begins() { _pulls.Clear(); _robbed = null; _swung = false; }
    protected override void PartBegins() { if (Part == 2) NotBefore("banner", 1); }
    private bool Near(Vector3 at) => Banners.Any(b => Far(b.At, at) <= Of("bannerMeters"));
    protected override double More(BossMove m) => Near(At) ? 1 + Of("bannerMore") : 1;
    protected override void Always(float dt)
    {
        foreach (var h in Helpers) h.Foe.HitsMore = Near(h.At) ? Of("bannerMore") : 0;
        foreach (var b in Banners.ToList())
        {
            var by = Standing.FirstOrDefault(r => Far(r.At, b.At) <= Of("pullMeters")); var now = by is null ? 0 : _pulls.GetValueOrDefault(b) + dt; _pulls[b] = now; if (now < Of("pullSeconds")) continue;
            Things.Remove(b); _pulls.Remove(b); Lair.Happens("pulled", b.At); if (MayOpen) (_robbed, _swung) = (b.At, false);
        }
    }
    protected override Vector3? Goal() => _robbed is { } b && !_swung ? b : null;
    protected override bool Special()
    {
        if (_robbed is { } there && !_swung) { if (Far(At, there) > 6) return true; var aim = Nearest(there) is { } r ? r.At : there; Mind.Yaws(Space.YawTo(Space.Flat(aim - At))); Mark("anger", At, Mind.Yaw); _swung = true; Mind.Looks("anger"); return true; }
        if (Part < 2 || Banners.Count() >= (int)Of("banners") || !Due("banner", Of("bannerEvery"))) return false; Things.Add(new("banner", At, 0.5f)); Lair.Happens("banner", At); Busy(1); return true;
    }
    protected override void HasLanded(BossMark k) { if (k.Move.Id == "anger") { _robbed = null; Opens(); } }
    protected override void Shows(BossMark k) { if (k.Move.Id == "charge" && Target is { } t) { k.At = At; k.Yaw = Space.YawTo(Space.Flat(t.At - At)); Mind.Yaws(k.Yaw); } }
    public override (Vector3, LairThing?)? Advice(IRival me) => MayOpen && _robbed is null && Banners.MinBy(b => Far(b.At, me.At)) is { } b ? (b.At, null) : null;
}

/// <summary>Beak and wings, on a ledge that is open to one side. It dives out of the clouds, and its beak sticks in a spur of rock.</summary>
public sealed class Cloudbreaker(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private float _up, _open, _next; private int _left; private Vector3 _blows; private float _wind; private readonly Dictionary<IRival, float> _below = [];
    /// <summary>The way out over the edge. Everywhere else there is a wall, or a net.</summary>
    public override float? OpenEdge => _open;
    protected override void Begins() { _open = Mind.Home == Middle ? 0 : Space.YawTo(Space.Flat(Mind.Home - Middle)); _wind = 0; _below.Clear(); }
    protected override void PartBegins() { if (Part == 2) Later(4); else NotBefore("wind", 6); }
    private void Later(float seconds) { NotBefore("dives", seconds); _next = Time + seconds; }
    /// <summary>Whether somebody was thrown off and is on the lower ledge or on the way back up. They still belong to the fight.</summary>
    public override bool Below(IRival r) { if (!_below.ContainsKey(r)) return false; if (Far(r.At, Middle) > Radius) return true; _below.Remove(r); return false; }
    protected override void Always(float dt)
    {
        if (Part == 3 && Due("wind", Of("windEvery"))) { _wind = Of("windSeconds"); _blows = Space.Facing(Luck.Between(0, Space.Tau)); Lair.Happens("wind", At + _blows); }
        if (_wind <= 0) return; _wind -= dt; foreach (var r in Standing) if (Far(r.At + _blows * Of("windSpeed") * dt, Middle) < Radius - 1) r.Drawn(_blows * Of("windSpeed") * dt);
    }
    public override Vector3 Wind => _wind > 0 ? _blows * Of("windSpeed") : Vector3.Zero;
    protected override void Throws(IRival r, Vector3 way, float meters)
    {
        var to = r.At + way * meters; if (Far(to, Middle) <= Radius - 0.5f) { r.Thrown(way * meters); return; } var out_ = Space.Unit(Space.Flat(to - Middle));
        if (Space.Off(_open, out_) > Of("ledgeDegrees") / 2) { r.Thrown(OnGround(Middle + out_ * (Radius - 0.7f)) - r.At); return; }
        r.Does(() => r.Fight.BossThrowsDown(Foe, Of("fallShare"))); _below[r] = Time; r.Put(Middle + out_ * (Radius + 5)); Lair.Happens("falls", r.At);
    }
    protected override bool Special() { if (Part < 2 || !Due("dives", Of("diveEvery"))) return false; _next = Time + Of("diveEvery"); Foe.OutOfReach = true; _up = Of("upSeconds"); _left = Part == 3 ? 2 : 1; Mind.Looks("up"); Lair.Happens("up", At); return true; }
    protected override void Away(float dt) { if (_up <= 0) return; _up -= dt; if (_up > 0) return; if ((Target ?? Nearest(Middle)) is { } r) Mark("dive", r.At); else _up = 0.5f; }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id != "dive") return; Mind.Comes(k.At); _left--; if (Things.Exists(t => t.Kind == "spur" && Far(t.At, k.At) <= t.Radius + Of("spurMeters")) && Opens()) return; if (_left > 0) { _up = 1; return; } Foe.OutOfReach = false;
    }
    public override (Vector3, LairThing?)? Advice(IRival me)
    {
        if (Part < 2 || !MayOpen || !(_up > 0 || !Foe.OutOfReach && _next - Time < 3)) return null; return Things.Where(t => t.Kind == "spur").MinBy(t => Far(t.At, me.At)) is { } s ? (s.At + Space.Unit(Space.Flat(me.At - s.At)) * (s.Radius + 0.6f), null) : null;
    }
}

/// <summary>Slow lights that follow, and waves. It calls everybody to a lantern of their own, and puts out all other light at the end.</summary>
public sealed class Lamplighter(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private readonly Dictionary<LairThing, float> _lights = []; private readonly List<(LairThing Lantern, IRival By, float At)> _touched = []; private readonly HashSet<(LairThing, IRival)> _on = [];
    private IEnumerable<LairThing> Lanterns => Things.Where(t => t.Kind == "lantern");
    /// <summary>Seconds until whoever is called has to be at their lantern. 0 while nobody is.</summary>
    public float Calls { get; private set; }
    public override bool Dark => Part == 3 && Fighting;
    protected override void Begins() { _lights.Clear(); _touched.Clear(); _on.Clear(); Calls = 0; NotBefore("lights", 1); }
    protected override void PartBegins() { if (Part == 2) NotBefore("calls", 3); }
    protected override void Always(float dt)
    {
        if (Free && Standing.Count > 0 && Due("lights", Of("lightsEvery"))) for (var i = 0; i < (int)Of("lights"); i++) { var l = new LairThing("light", At + Space.Facing(Mind.Yaw + (i - 1) * 0.8f) * 1.5f, Of("lightMeters")) { Of = Standing[Luck.Between(0, Standing.Count - 1)], Glows = true }; _lights[l] = Of("lightLasts"); Things.Add(l); }
        foreach (var (l, left) in _lights.ToArray())
        {
            var by = l.Of is { } o && Standing.Contains(o) ? o : l.Of = Nearest(l.At); _lights[l] = left - dt; if (by is null || left <= dt) { _lights.Remove(l); Things.Remove(l); continue; }
            var way = Space.Flat(by.At - l.At); l.At += Space.Unit(way) * Math.Min(Of("lightSpeed") * dt, Space.Length(way)); l.At = OnGround(l.At); if (Space.Length(way) > l.Radius) continue;
            _lights.Remove(l); Things.Remove(l); Lair.Happens("light", l.At); Lair.Around.Judges(by, () => Lair.Around.Strikes(Mind, by, new(Of("lightPower"), false, false)));
        }
        if (Part >= 2 && Free && Standing.Count > 0 && Calls <= 0 && Due("calls", Of("callEvery")))
        {
            var free = Lanterns.ToList(); var far = 0f; foreach (var r in Standing) { if (free.Count == 0) break; var mine = free.MinBy(t => Far(t.At, r.At))!; free.Remove(mine); mine.Of = r; mine.Glows = true; far = Math.Max(far, Far(mine.At, r.At)); }
            Calls = Math.Max(3, far / (float)Rules.WalkSpeed + (float)Rules.SeesAfter + 0.5f); Lair.Happens("calls", At);
        }
        else if (Calls > 0 && (Calls -= dt) <= 0) { Calls = 0; foreach (var t in Lanterns) { if (t.Of is { } r && Standing.Contains(r) && Far(r.At, t.At) > Of("lanternMeters")) r.Does(() => r.Fight.Suffer("stun", by: Foe, seconds: Of("daze"))); t.Of = null; t.Glows = Part == 3; } }
        foreach (var t in Lanterns) foreach (var r in Standing)
        {
            var on = Far(r.At, t.At) <= t.Radius + 0.8f; if (!on) { if (Far(r.At, t.At) > t.Radius + 2) _on.Remove((t, r)); continue; } if (!_on.Add((t, r))) continue; _touched.Add((t, r, Time)); Lair.Happens("touch", t.At);
        }
        _touched.RemoveAll(x => Time - x.At > Of("touchesWithin")); if (MayOpen && Lanterns.Any(t => _touched.Count(x => x.Lantern == t) >= (int)Of("touches"))) { _touched.Clear(); Opens(); }
    }
    public override (Vector3, LairThing?)? Advice(IRival me)
    {
        if (Calls > 0) return Lanterns.FirstOrDefault(t => t.Of == me) is { } mine ? (mine.At, null) : null; if (!MayOpen) return null;
        // The nearest who are needed go to it. One player alone goes there, a few steps away, and back.
        var t = _touched.Count > 0 ? _touched[^1].Lantern : Lanterns.MinBy(t => Far(t.At, me.At)); if (t is null || Standing.Count(r => r != me && !_on.Contains((t, r)) && Far(r.At, t.At) < Far(me.At, t.At)) >= (int)Of("touches")) return null;
        return _on.Contains((t, me)) ? Standing.Count >= (int)Of("touches") ? null : (t.At + Space.Unit(Space.Flat(Middle - t.At)) * (t.Radius + 3), null) : (t.At, null);
    }
}

/// <summary>Blind. It comes up under whoever ran last, and loses everybody when nobody makes a sound.</summary>
public sealed class GlassWyrm(Mind mind, BossDef def, ILair lair) : BossFight(mind, def, lair)
{
    private float _under, _quiet, _heard; private IRival? _last; private bool _rises; private readonly Dictionary<IRival, Vector3> _was = [];
    protected override void Begins() { _under = _quiet = 0; _last = null; _rises = false; _was.Clear(); NotBefore("under", 9); }
    private bool Loud(IRival r, float dt) { var moved = _was.TryGetValue(r, out var was) && Far(was, r.At) > 0.15f * dt; _was[r] = r.At; return moved && (!r.Fight.Sneaking || Grounds.Exists(g => g.What == "glass" && g.Reaches(r.At))); }
    protected override void Always(float dt)
    {
        var any = false; foreach (var r in Standing) if (Loud(r, dt)) { any = true; _last = r; _heard = Time; if (!Foe.OutOfReach && Grounds.Exists(g => g.What == "glass" && g.Reaches(r.At))) Mind.Turns(Space.Flat(r.At - At), 0.5f, dt); } _quiet = any ? 0 : _quiet + dt;
        if (Part == 3) foreach (var g in Grounds.ToArray()) if (g.What == "glass" && !Grounds.Exists(h => h.What == "heat" && h.At == g.At)) Grounds.Add(new() { What = "heat", At = g.At, Length = g.Length + 1.5f, Left = g.Left, Power = Of("heatPower") });
    }
    protected override bool Special() { if (!Due("under", Of("underEvery"))) return false; Foe.OutOfReach = true; _under = _quiet = 0; _rises = false; Mind.Looks("dive"); Lair.Happens("dive", At); return true; }
    protected override void Away(float dt)
    {
        if (_rises) return; _under += dt;
        if (_quiet >= Of("stillSeconds") && MayOpen) { Foe.OutOfReach = false; Mind.Comes(Middle + Space.Facing(Luck.Between(0, Space.Tau)) * Luck.Between(2f, Radius * 0.7f)); Opens(); return; }
        if (_under < Of("underLeast") || Time - _heard > 0.5f && _under < Of("underMost")) return; if ((_last is { } l && Standing.Contains(l) ? l : Nearest(Middle)) is not { } r) return; _rises = true; Mark("surface", r.At);
    }
    protected override void HasLanded(BossMark k)
    {
        if (k.Move.Id != "surface") return; Foe.OutOfReach = false; Mind.Comes(k.At); if (Part >= 2) Grounds.Add(new() { What = "glass", At = k.At, Length = Of("glassMeters"), Left = Of("glassLasts") });
    }
    public override (Vector3, LairThing?)? Advice(IRival me) => Foe.OutOfReach && MayOpen && !_rises ? (me.At, null) : null;
}
