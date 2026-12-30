using System.Numerics;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.World.Tests;

/// <summary>A bare lair where computer players fight a boss, on its flat floor and without a picture. They see a mark after a moment, and walk out of as many as they are good for.</summary>
internal sealed class Pit : Around, ILair
{
    public const float Dt = 1 / 30f;
    public Pit(ContentSet content, string boss, int level, ulong seed)
    {
        Content = content; Luck = new(seed * 7919 + 13); var kind = new Kind(boss, "human", [new("windup", "gore", Shape.Circle, 3, 0, 1, 0.1f, 0.5f)]) { Bulk = (float)content.Bosses.ById[boss].Bulk, Notice = 40, GiveUp = 200, Roams = 0 };
        Boss = new Mind(kind, this, Body, Vector3.Zero, 0, seed) { Level = level }; Boss.Reset(); Fight = BossFight.For(Boss, this);
    }

    public Paper Body { get; } = new();
    public Mind Boss { get; }
    public BossFight Fight { get; }
    public Luck Luck { get; }
    public List<Fighter> Party { get; } = [];
    /// <summary>The ten draughts of each kind that everybody carries are filled up again, or are all there is.</summary>
    public bool Endless { get; init; } = true;
    public List<string> Told { get; } = [];
    private readonly List<Mind> _helpers = [];
    public int Steps { get; private set; }

    public override ContentSet Content { get; }
    public override double Time => Steps * (double)Dt;
    public override IReadOnlyList<IRival> Rivals => Party;
    public override float Height(float x, float z) => 0;
    public override Vector3 Clear(Vector3 at, float radius) => at;
    public override bool Safe(Vector3 at) => false;
    public override bool InTown(Vector3 at) => false;
    /// <summary>What took how much from the party, in full bars of health.</summary>
    public SortedDictionary<string, double> Took { get; } = [];
    private void Took_(string what, IRival on, double damage) => Took[what] = Took.GetValueOrDefault(what) + damage / LifeEngine.Derive(on.Fight.Life).MaxHp;
    public override Blow? Strikes(Mind boss, IRival on, BossBlow blow) { var got = base.Strikes(boss, on, blow); if (got is { } b) Took_(Told.LastOrDefault() ?? "", on, b.Damage); return got; }
    public override void Burns(Mind boss, IRival on, double power) { var was = on.Fight.Life.Hp; base.Burns(boss, on, power); Took_("ground", on, was - on.Fight.Life.Hp); }
    public override void Lands(Mind mind, float ago) { var was = Party.ConvertAll(p => p.Fight.Life.Hp); base.Lands(mind, ago); for (var i = 0; i < was.Count; i++) Took_("helpers", Party[i], was[i] - Party[i].Fight.Life.Hp); }
    Around ILair.Around => this;
    public Vector3 Middle => Vector3.Zero;
    Mind? ILair.Call(string kind, Foe foe, Vector3 at) { var m = new Mind(Kind.Of(kind) with { GiveUp = 300, Warns = 0, Notice = 60 }, this, new Paper(), at, 0, (ulong)Luck.Between(1, 1 << 30)) { Level = foe.Level }; m.Reset(); m.Becomes(foe); _helpers.Add(m); foreach (var h in _helpers) h.Others = [.. _helpers, Boss]; return m; }
    void ILair.Dismiss(Mind helper) => _helpers.Remove(helper);
    void ILair.Happens(string what, Vector3 at) => Told.Add(what);

    public Fighter Join(string weapon, double avoids, bool opens, float x = 0, float z = 12)
    {
        var life = LifeEngine.Create(Content, Content.Races["human"], 0); life.LifeLevel = Boss.Level; life.CurrentRegion = "sunfields"; var gear = Outfit.FirstWeapons(Content).First(g => g.Kind == (weapon == "spells" ? "staff" : weapon) && (g.Aspect is null or "light" or "wind")); Outfit.Begin(life, gear);
        life.Belongings!.Main = new Gear { Kind = gear.Kind, Material = gear.Material, Aspect = gear.Aspect, Quality = "masterwork" }; life.Belongings.Goods["healing_draught"] = life.Belongings.Goods["mana_draught"] = 10;
        foreach (var id in weapon switch { "sword" => new[] { "power_strike", "battle_cry", "parry", "second_wind", "adrenaline" }, "bow" => ["steady_aim", "second_wind", "adrenaline"], _ => ["radiant_bolt", "gale_bolt", "second_wind", "adrenaline"] }) if (Content.Skills.ContainsKey(id)) life.Skills[id] = new SkillState { Id = id };
        var stats = LifeEngine.Derive(life); life.Hp = stats.MaxHp; life.Motes = stats.MaxMotes;
        var one = new Fighter(this, new LiveCombat(Content, life, Content.Regions["sunfields"], new SavedLuck((ulong)Luck.Between(1, 1 << 30)), new SavedLuck((ulong)Luck.Between(1, 1 << 30))), weapon, avoids, opens) { At = new(x, 0, z) }; Party.Add(one); return one;
    }

    public void Pass(double seconds, Func<bool>? until = null)
    {
        for (var i = 0; i < seconds / Dt && until?.Invoke() != true; i++) { Steps++; Boss.Step(Dt); foreach (var h in _helpers.ToArray()) h.Step(Dt); foreach (var p in Party) p.Step(Dt); foreach (var m in _helpers.Append(Boss)) if (!m.Foe.Alive && m.Solid) m.StruckByAnother(m.At + Space.Up); }   // a wound can kill as well
    }

    /// <summary>Until the boss is beaten or nobody can be brought back any more.</summary>
    public (bool Won, double Minutes, int Falls, int Openings) Play(double minutes)
    {
        Boss.Provoke(Party[0]); Pass(minutes * 60, () => !Boss.Foe.Alive || Party.TrueForAll(p => p.Down)); return (!Boss.Foe.Alive, Steps * Dt / 60, Party.Sum(p => p.Falls), _openings);
    }
    private int _openings; internal void Count() => _openings = Math.Max(_openings, Fight.Openings);
    /// <summary>All helpers, those who just fell among them.</summary>
    public IReadOnlyList<Mind> Called => _helpers;
    public IEnumerable<Mind> Helpers => _helpers.Where(h => h.Foe.Alive);
}

/// <summary>A computer player. It walks, and has nothing but its weapon and draughts.</summary>
internal sealed class Fighter(Pit pit, LiveCombat fight, string weapon, double avoids, bool opens) : IRival
{
    private const float Walks = 5.2f, SeesAfter = 0.4f, HelpSeconds = 3;
    private readonly Dictionary<object, (float At, bool Leaves)> _seen = []; private float _still, _helping, _climbs; private bool _landed; private (Bolt? Bolt, Swing? Shot, Foe At, float In)? _flies; private Vector3 _was;
    public LiveCombat Fight => fight;
    public Vector3 At { get; set; }
    public bool Down => fight.Fallen;
    public bool Still => _still > 0.2f;
    public bool Attacking => fight.CurrentSwing is not null;
    public float Lift => 0;
    public int Falls { get; private set; }
    public double Dealt { get; private set; }
    /// <summary>The most of its health that one second took.</summary>
    public double Worst { get; private set; }
    private readonly List<(double At, double Hp)> _past = [];
    void IRival.Thrown(Vector3 by) => At += by;
    void IRival.Drawn(Vector3 by) => At += by;
    void IRival.Put(Vector3 at) { At = at; if (Space.Length(at) > pit.Fight.Radius) _climbs = 12; }
    bool IRival.Fights(Foe foe) => true;

    private bool Leaves(object what, double chance) { if (!_seen.TryGetValue(what, out var s)) _seen[what] = s = ((float)pit.Time, pit.Luck.Between(0f, 1f) < chance); return s.Leaves && pit.Time - s.At >= SeesAfter; }

    private readonly Dictionary<BossMark, bool> _guards = []; private bool Guards(BossMark k) { if (!_guards.TryGetValue(k, out var g)) { if (_guards.Count > 50) _guards.Clear(); _guards[k] = g = pit.Luck.Between(0f, 1f) < avoids; } return g; }

    public void Step(float dt)
    {
        var was = fight.Fallen; var before = fight.Life.Hp; fight.Advance(dt); pit.Count(); if (fight.Fallen) { if (!_down) { _down = true; Falls++; } return; } _down = false;
        var stats = LifeEngine.Derive(fight.Life); _past.Add((pit.Time, fight.Life.Hp)); _past.RemoveAll(p => pit.Time - p.At > 0.95); Worst = Math.Max(Worst, (_past.Max(p => p.Hp) - fight.Life.Hp) / stats.MaxHp);
        if (_quit) return; _was = At; Act(dt, stats); if (Space.Length(At) > pit.Fight.Radius && _climbs <= 0) At = Space.Unit(At) * pit.Fight.Radius; _still = Space.Distance(_was, At) < 0.001f ? _still + dt : 0;
        if (_seen.Count > 200) _seen.Clear();
    }
    private bool _down, _quit;
    /// <summary>It gives up and is far away from now on.</summary>
    public void Quits(Vector3 to) { At = to; _quit = true; }
    public int Drunk { get; private set; }
    /// <summary>They carry ten of each, because more would be too heavy to roll with, and never run out here unless the pit says so. How many it took is counted.</summary>
    private bool Drinks(string id) { if (fight.Use(id) != ItemUse.Done) return false; Drunk++; if (pit.Endless) fight.Life.Belongings!.Goods[id] = 10; return true; }

    /// <summary>Whether a blow that it has seen will land there.</summary>
    private bool Coming(Vector3 at) => pit.Fight.Marks.Exists(k => k is { Shown: true, False: false } && k.Reaches(at) && Leaves(k, avoids));

    private void Go(Vector3 to, float dt) { var way = Space.Flat(to - At); var far = Space.Length(way); if (fight.Rooted || fight.Helpless) return; var on = At + Space.Unit(way) * 0.6f; if (!pit.Fight.Grounds.Exists(g => g.Power > 0 && g.Reaches(At)) && pit.Fight.Grounds.Exists(g => g.Power > 0 && g.What != "blight" && g.Reaches(on) && Leaves(g, 0.9))) return; if (Coming(on) && !Coming(At)) return; At += Space.Unit(way) * Math.Min(far, Walks * (float)fight.Freedom * (fight.CurrentSwing is null && fight.CurrentTechnique is null ? 1 : 0.33f) * dt); }

    private void Act(float dt, Stats stats)
    {
        var b = pit.Fight; if (_climbs > 0) { _climbs -= dt; if (_climbs <= 0) At = Space.Unit(At) * (b.Radius - 2); return; }
        if (_flies is { } f) { if (f.In <= dt) { _flies = null; Hits(f.At, f.Bolt is { } bolt ? fight.BoltLands(bolt, f.At) : fight.ArrowLands(f.Shot!, f.At)); } else _flies = f with { In = f.In - dt }; }
        if (fight.Casting && Goes() is { } prey && fight.Release() is { } away) _flies = (away, null, prey.Foe, Space.Distance(prey.At, At) / 30);
        if (fight.RunsFrom is not null) { Go(At + Space.Flat(At - pit.Boss.At), dt); return; }

        // Out of what it saw coming, if it is good enough.
        foreach (var k in b.Marks) if (k is { Shown: true, False: false } && k.Reaches(At) && Leaves(k, k.Warns >= 3 ? 1 - (1 - avoids) * (1 - avoids) : avoids)) 
        {
            // There is time to walk out of every big one. Out of an ordinary one it may take a roll at the last moment.
            fight.LowerGuard(); var way = Clear(k); if (k.Move.Big || Space.Distance(way, At) < Walks * k.LandsIn) Go(way, dt); else if (k.LandsIn < 0.25f && fight.StartDodge()) At += Space.Unit(way - At) * 2; return;
        }
        // Too late to walk, but not too late to raise the guard.
        if (b.Marks.Exists(k => k is { Shown: true, False: false, LandsIn: < 0.35f, Whole: false } && k.Reaches(At) && Guards(k))) { if (!fight.Guarding) fight.RaiseGuard(); if (fight.Guarding) return; } else fight.LowerGuard();
        var cuts = opens && fight.Life.Hp > 0.4 * stats.MaxHp && b.Advice(this) is { Item2.Foe: not null };   // whoever cuts down a bud stands in its blight for that
        foreach (var g in b.Grounds) if (g.Power > 0 && g.Reaches(At) && !(cuts && g.What == "blight") && Leaves(g, 0.9)) { Go(Out(g), dt); return; }
        foreach (var t in b.Things) if (t.Kind == "light" && t.Of == this && Space.Distance(t.At, At) < 5 && Leaves(t, avoids)) { Go(At + Space.Unit(Space.Flat(At - t.At)) * 3 + Space.Cross(Space.Up, Space.Unit(Space.Flat(At - t.At))), dt); return; }
        if (fight.Life.Hp < 0.55 * stats.MaxHp && fight.PotionReadyIn <= 0 && Drinks("healing_draught")) return;
        if (weapon == "spells" && fight.Life.Motes < 0.4 * stats.MaxMotes && fight.Life.Hp > 0.8 * stats.MaxHp && fight.PotionReadyIn <= 0 && Drinks("mana_draught")) return;
        if (fight.Life.Hp < 0.3 * stats.MaxHp && Space.Distance(pit.Boss.At, At) < 13) { Go(At + Space.Unit(Space.Flat(At - pit.Boss.At)) * 3 + Space.Cross(Space.Up, Space.Unit(Space.Flat(At - pit.Boss.At))) * 2, dt); return; }
        if (pit.Party.Find(p => p.Down && !p.Fight.LifeOver && pit.Party.Where(o => !o.Down).MinBy(o => Space.Distance(o.At, p.At)) == this) is { } lies) { if (Space.Distance(lies.At, At) > 1.5f) { _helping = 0; Go(lies.At, dt); } else if ((_helping += dt) > HelpSeconds) { _helping = 0; lies.GetsUp(); } return; }
        if (opens && b.Advice(this) is { } tip) { if (tip.Strike is { Foe: { } foe } thing) { Strike(foe, thing.At, thing.Radius, dt); return; } if (Space.Distance(Space.Flat(tip.To), Space.Flat(At)) > 0.3f) { Go(tip.To, dt); return; } if (pit.Boss.Foe.OutOfReach || b is not HollowTitan and not StormKing) { Shoots(dt); return; } }
        if (Goes() is { } it) Strike(it.Foe, it.At, it.Bulk, dt);
    }

    /// <summary>The nearest place that none of the blows it has seen will reach, or else one that this blow doesn't.</summary>
    private Vector3 Clear(BossMark k)
    {
        var way = k.WayOut(At); if (!Coming(way)) return way; for (var far = 0.5f; far < 14; far += 0.5f) for (var i = 0; i < 16; i++) { var p = At + Space.Facing(i * Space.Tau / 16) * far; if (Space.Length(p) < pit.Fight.Radius && !Coming(p)) return p; }
        return way;
    }

    private Vector3 Out(BadGround g) { var best = At; var near = 99f; for (var i = 0; i < 12; i++) for (var far = 0.5f; far < 16; far += 0.5f) { var p = At + Space.Facing(i * Space.Tau / 12) * far; if (Space.Length(p) > pit.Fight.Radius || pit.Fight.Grounds.Exists(o => o.Power > 0 && o.Reaches(p))) continue; if (far < near) (near, best) = (far, p); break; } return best; }

    private void GetsUp() { if (!fight.Fallen) return; if (!fight.Revive()) { fight.Advance(0.001); fight.Revive(); } }

    /// <summary>Whom it goes for: a helper that is close, or else the boss.</summary>
    private Mind? Goes() { var near = pit.Helpers.Where(h => Space.Distance(h.At, At) < 7).MinBy(h => Space.Distance(h.At, At)); return near ?? (pit.Boss.Foe is { Alive: true, OutOfReach: false } foe && (!foe.Aloft || weapon != "sword") ? pit.Boss : null); }

    /// <summary>Strike while standing where it has to be, if anything is in reach.</summary>
    private void Shoots(float dt) { if (Goes() is { } it && (weapon != "sword" || Space.Distance(it.At, At) < 2.5f + it.Bulk)) Strike(it.Foe, it.At, it.Bulk, dt); }

    private void Strike(Foe foe, Vector3 at, float bulk, float dt)
    {
        var gap = Space.Length(Space.Flat(at - At)) - bulk; var reach = weapon switch { "sword" => 2.2f, "bow" => 18, _ => 15 }; if (gap > reach) { Go(at, dt); return; }
        // Whoever strikes with a blade does so from the side, where neither jaws nor tail reach so easily.
        if (weapon == "sword" && foe == pit.Boss.Foe && Space.Off(pit.Boss.Yaw, At - at) is < 50 or > 130) { var side = Space.Facing(pit.Boss.Yaw + MathF.PI / 2); if (Space.Dot(side, At - at) < 0) side = -side; Go(at + side * (bulk + 1.8f), dt); }
        if (weapon == "spells") { foreach (var id in (string[])["radiant_bolt", "gale_bolt"]) if (fight.StartSkill(id, []) == SkillUse.Started) return; Swings(foe, gap); return; }
        if (weapon == "sword") { if (fight.CrySecondsLeft <= 0 && fight.CanPay("battle_cry") && fight.StartSkill("battle_cry", [foe]) == SkillUse.Started) return; if (fight.CanPay("power_strike") && fight.StartSkill("power_strike", [foe]) == SkillUse.Started) { Hits(foe, fight.TechniqueLands(foe)); return; } }
        Swings(foe, gap);
    }

    private void Swings(Foe foe, float gap)
    {
        if (fight.CurrentSwing is null) _landed = false; if (fight.StartSwing() is { } swing) { _landed = false; if (swing.Shot) { _flies = (null, swing, foe, gap / 40); _landed = true; } } if (_landed || fight.CurrentSwing is not { Shot: false } || gap > 2.4f) return; _landed = true; Hits(foe, fight.SwingLands(foe, 90));
    }

    private void Hits(Foe foe, double damage)
    {
        if (damage <= 0) return; Dealt += damage; if (foe == pit.Boss.Foe) { pit.Boss.Dealt(this, damage); pit.Boss.Hurt(this, At, 0); } else if (pit.Called.FirstOrDefault(h => h.Foe == foe) is { } h) { h.Dealt(this, damage); h.Hurt(this, At, 0); }
    }
}
