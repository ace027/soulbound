using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;
using V3 = System.Numerics.Vector3;

namespace Soulbound.Game;

/// <summary>Any creature, as the player sees it. What it thinks and does is decided by its <see cref="Soulbound.World.Mind"/>, which a server runs too; this gives that mind a body among the walls and shows what it does.</summary>
public sealed partial class Creature : Actor, IBody
{
    private LiveCombat _fight = null!;
    private Effects _effects = null!;
    private Player _player = null!;
    private Soulbound.World.IDen? _den;
    private Feet? _feet;
    private Mark _mark = null!;
    private float _shown;
    private bool _bare;

    internal Mind Mind { get; private set; } = null!;
    public Kind Kind { get; private set; } = null!;
    public Foe Foe => Mind.Foe;
    /// <summary>The dungeon room it belongs to, or -1 out in the open.</summary>
    public int Room => Mind.Room;
    /// <summary>It lives in a den of the seed.</summary>
    public bool Deep => _den is Den;
    public float Bulk => Kind.Bulk;
    /// <summary>How many degrees from the way it faces a point lies: 0 is right in front, 180 right behind.</summary>
    public float OffFace(Vector3 at) => Space.Off(Yaw, (at - Position).Plain());
    /// <summary>The same, and to which side: above 0 or below.</summary>
    public float AroundFace(Vector3 at) => Space.Around(Yaw, (at - Position).Plain());
    public Vector3 Middle => Position + Vector3.Up * Kind.Middle;
    public bool Solid => Mind.Solid;
    public bool Angry => Mind.Angry;
    /// <summary>A mimic nobody has touched yet.</summary>
    public bool Hidden => Told ? Kind == Kind.Mimic && _told == Mood.Rest && Foe.Alive && !Angry : Mind.Hidden;
    /// <summary>Thrown off balance, for the tests.</summary>
    internal bool Dazed => Mind.Mood == Mood.Stagger;
    /// <summary>Whether it goes for this player without being struck first.</summary>
    public bool Hostile => Mind.Hostile;
    /// <summary>It stands here for a quest or came with a raid, and never comes back.</summary>
    public bool Once => Mind.Once;
    /// <summary>It gave up the chase and walks back.</summary>
    public bool Heading => Mind.Mood == Mood.Home;
    /// <summary>Where it goes while nothing else is on its mind: to a guard, or to somebody the player brings along.</summary>
    public Vector3? Orders { get => Mind.Orders?.Seen(); set => Mind.Orders = value?.Plain(); }
    /// <summary>The person this is, by name.</summary>
    public string? Named { get; private set; }
    /// <summary>How long the body lies there before it is gone.</summary>
    public float Lingers { get => Mind.Lingers; set => Mind.Lingers = value; }
    /// <summary>Nothing is left to see.</summary>
    public bool Buried => Mind.Buried;
    /// <summary>Where nobody who walks the town strikes the player.</summary>
    public Func<Vector3, bool>? Haven { set => Mind.Haven = value is null ? null : r => value(r.At.Seen()); }
    /// <summary>Its hands are free for somebody other than the player.</summary>
    public new bool Free => Mind.Free;
    /// <summary>It has surrendered and waits for the player's word.</summary>
    public bool Yields => Mind.Yields;
    /// <summary>It was let go, and is on its way or already away.</summary>
    public bool Left => Mind.Mood == Mood.Gone;
    /// <summary>Seconds until the blow lands, or null when none is coming. The test bot reads this the way a person reads the mark.</summary>
    public float? BlowIn => Mind.BlowIn;
    public float Reach => Mind.Move.Length;
    /// <summary>The blow it is making, or made last, is a blade or a body.</summary>
    public bool Melee => Mind.Move.Melee;
    /// <summary>It rests or roams, and isn't wary.</summary>
    public bool Calmly => Mind.Calmly;
    /// <summary>It guards its dungeon.</summary>
    public bool Guards => Kind.KeepsRoom;
    /// <summary>A blow is so close that its picture must not stop: the player reads the moment from it.</summary>
    public bool AboutToStrike => BlowIn is < 0.3f;
    /// <summary>Someone sneaks near it and it isn't sure yet, for the tests.</summary>
    internal bool Wary => Mind.Wary;
    public bool Runs => Mind.RunsForHelp;
    public bool RanThere => Mind.RanThere;
    /// <summary>Something is in the way, so they have to look for another.</summary>
    public bool Stuck => Mind.Stuck;
    /// <summary>Whether it could strike back at the player where they stand.</summary>
    public bool CanAnswer => Mind.CanAnswer(_me);
    /// <summary>A thing in a lair that can be broken. Nobody is angry there, but one may aim at it.</summary>
    public bool Breaks => Kind.Still;

    public IReadOnlyList<Creature> Others { get; set; } = [];
    /// <summary>The player's companions. It goes for whoever is nearest, them or the player.</summary>
    public IReadOnlyList<Companion> Beasts { get; set; } = [];
    /// <summary>A blow of its reached one of them.</summary>
    public Action<Creature, Companion, double>? Mauled;
    public Action<Creature, Blow>? Attacked;
    /// <summary>It heard something, and will find the player in a moment.</summary>
    public Action<Creature>? Wondered;
    /// <summary>It was struck down after it had surrendered.</summary>
    public Action<Creature>? Betrayed;
    /// <summary>It has seen the player and gives them time to leave.</summary>
    public Action<Creature>? Warned;

    /// <summary>What its choices and its weak spot follow from. It stays the same while the list of creatures changes.</summary>
    public ulong Luck { get; private set; }
    public void Setup(Kind kind, World world, LiveCombat fight, Effects effects, Player player, Vector3 home, float yaw, ulong seed, Soulbound.World.IDen? den = null, int room = -1, int level = 1, int herd = -1)
    {
        Luck = seed; Kind = kind; _fight = fight; _effects = effects; _player = player; _den = den;
        Load(world, kind.Model, kind.Stand == "ready" && !kind.Hides ? ["idle", "ready", "walk", "run"] : [.. new HashSet<string>([.. kind.Rests, kind.Stand, kind.RunClip, .. kind.Roams > 0 || kind.FourLegs ? [kind.Floats ? "drift" : "walk"] : Array.Empty<string>()])]);
        Model.Scale = Vector3.One * kind.Scale;
        if (kind.StandIn is { } color) PaintPlain(new Color(color));
        if (den is not null || kind.Townsfolk) AddChild(_feet = new Feet().Setup(Math.Min(kind.Bulk * 0.75f, 0.55f), Math.Max(1.2f, 1.7f * kind.Scale)));
        AddChild(_mark = new Mark());
        _me = new Me(this); Nearby = new Here(this); Mind = new Mind(kind, Nearby, this, home.Plain(), yaw, seed, den, room) { Others = new Minds(this), Pets = new Pets(this), Level = level, Herd = herd };
        Reset();
    }

    /// <summary>What its mind knows of the world around it.</summary>
    internal Around Nearby { get; private set; } = null!;
    /// <summary>It looks like this, and not like its model.</summary>
    public void LooksLike(Node3D shape) { Model.Visible = false; _shaped = true; AddChild(shape); }
    private bool _shaped;

    // ---- what happens to it: its mind decides what comes of that -------------------------

    public void Reset() => Mind.Reset();
    public void Step(float dt) => Mind.Step(dt);
    /// <summary>Everything about it that moves, so it goes on from the middle of whatever it was doing.</summary>
    public void Keep(Keeper k) => Mind.Keep(k);
    /// <summary>What marks it for its quest or raid, now and whenever it is made anew. One that waits minds its own business until someone strikes it.</summary>
    public void Serve(Action<Foe> mark, bool waits) => Mind.Serve(mark, waits);
    /// <summary>It stands in for a person of the town, and looks like them.</summary>
    public void StandsFor(Person who, Foe foe) { Mind.Becomes(foe); Named = who.Called; _bare = !Person.Armed(who.Def); who.Lend(Parts, Model); Arm(true); }
    /// <summary>One plain color all over.</summary>
    public void Wears(Color color) => PaintPlain(color);
    /// <summary>It is gone already, and nobody saw it go.</summary>
    public void Vanish() => Mind.Vanish();
    /// <summary>It goes away, without a fight.</summary>
    public void SendOff() => Mind.SendOff();
    /// <summary>It goes along with the player. Out in the open another takes its place, as after a kill.</summary>
    public void Follow() => Mind.Follow();
    public void Forget() => Mind.Forget();
    /// <summary>A blow at somebody other than the player.</summary>
    public void Swing(Vector3 at) { Mind.Swing(at.Plain()); _swings = 0.55f; }
    /// <summary>Somebody other than the player struck it.</summary>
    public void StruckByAnother(Vector3 from) => Mind.StruckByAnother(from.Plain());
    /// <param name="push">Meters it is thrown back. 0 is only the jolt of the blow.</param>
    public void Hurt(Vector3 from, int step, float push = 0) { if (!Told) Mind.Hurt(_me, from.Plain(), step, push); }
    /// <summary>Knocked off balance: whatever it was about to do doesn't happen. A spell already in the air still arrives.</summary>
    /// <param name="seconds">For how long. Not said: as long as a stagger ever holds.</param>
    public void Stagger(float? seconds = null) { if (!Told) Mind.Stagger(0, seconds); }
    /// <summary>Nearly beaten. A thinking foe drops its blade, kneels and waits for the player's word. A beast runs.</summary>
    public void GiveUp() => Mind.GiveUp();
    /// <summary>Someone reached for the chest.</summary>
    public void Wake() => Mind.Wake(_me);
    /// <summary>Make it angry, as a blow would.</summary>
    public void Provoke() { if (!Told) Mind.Provoke(_me); }
    /// <summary>Swapped to another place by a birthright.</summary>
    public void MoveTo(Vector3 at) { if (Told) Position = at; else Mind.MoveTo(at.Plain()); }
    /// <summary>Let it live somewhere else, for a film.</summary>
    internal void Settle(Vector3 at) => Mind.Settle(at.Plain());
    /// <summary>Somebody who doesn't fight runs this way, until they are there.</summary>
    public void RunAlong(Way way) => Mind.RunAlong(way);
    /// <summary>For filming: the same creature with more health. Call it before the fight starts.</summary>
    public void Toughen(double times) => Mind.Becomes(new Foe { Def = Foe.Def, Level = Foe.Level, Lf = Foe.Lf, Armor = Foe.Armor, Hp = Foe.MaxHp * times, MaxHp = Foe.MaxHp * times, ForQuest = Foe.ForQuest, Raids = Foe.Raids, Empty = Foe.Empty, Who = Foe.Who });

    /// <summary>Whether its body would fit standing at a point. In the open that also means outside safe ground.</summary>
    public bool Fits(Vector3 at)
    {
        if (_den is null && (World.Safe(at) || World.Clear(at, Bulk * 0.82f).DistanceTo(at) > 0.05f)) return false;
        for (var i = 0; i < 8; i++)
        {
            var ray = PhysicsRayQueryParameters3D.Create(at + Vector3.Up * 0.9f, at + Vector3.Up * 0.9f + Vector3.Right.Rotated(Vector3.Up, i * Mathf.Pi / 4) * Math.Min(Bulk, 0.6f), Feet.Ground);
            if (GetWorld3D().DirectSpaceState.IntersectRay(ray).Count > 0) return false;
        }
        return true;
    }

    public Vector3 KeepOut(Vector3 p, float radius)
    {
        var off = Flat(p - Position); var min = Bulk + radius - 0.15f;
        return off.Length() >= min || Mathf.Abs(p.Y - Position.Y) > 3 ? p : (Position + (off.LengthSquared() < 1e-4f ? Facing : off.Normalized()) * min) with { Y = p.Y };
    }

    private static Vector3 Flat(Vector3 v) => v with { Y = 0 };

    // ---- what its mind asks of its body -------------------------------------------------

    V3 IBody.At { get => Position.Plain(); set => Position = value.Seen(); }
    bool IBody.Shown { get => Visible; set => Visible = value; }
    bool IBody.Feels => _feet is not null;
    V3 IBody.Walk(V3 by) { var at = _feet!.Walk(Position, by.Seen(), true); at.Y = _feet.Floor; return at.Plain(); }
    bool IBody.Sees(V3 at) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(Position + Vector3.Up, at.Seen() + Vector3.Up, Feet.Ground)).Count == 0;
    IWay? IBody.Path(V3 to) => Way.ThroughGate(World, new(Position.X, Position.Z), new(to.X, to.Z));

    void IBody.Show(string clip, float blend, float pace) => Show(clip, blend, pace);
    void IBody.Pace(float pace) => Pace(pace);
    void IBody.Arm(bool armed) => Arm(armed);
    /// <summary>With its blade in hand, or without it.</summary>
    private void Arm(bool armed) { if (Part("sword") is { } blade) blade.Visible = armed && !_bare; }
    void IBody.Fresh(bool whole) { if (whole) Model.Position = Vector3.Zero; else Thaw(); }
    void IBody.Sink(float meters) => Model.Position = new Vector3(0, -meters, 0);
    void IBody.Settle(float dt, bool slope) { Settle(dt); Stirs(dt); if (slope) LieAlong(); if (Kind.Rises > 0 && Solid) Rise(dt); if (Kind.LiesLow > 0) LieLow(dt); Hang(dt); }
    private float _aloft, _low = 1;
    /// <summary>Up while it draws back, and down in time for its blow.</summary>
    private void Rise(float dt) { _aloft = Mathf.MoveToward(_aloft, Mind.Aloft, dt * Kind.Rises * 2.5f); Model.Position = Vector3.Up * _aloft; }
    /// <summary>One that lies in wait presses itself to the ground until the player is near.</summary>
    private void LieLow(float dt)
    {
        var up = Mathf.MoveToward(_low, Mind.Low && Position.DistanceTo(_player.Position) > Kind.LiesLow ? 0.35f : 1, dt * 3); if (up == _low) return;
        _low = up; Model.Scale = new Vector3(1, up, 1) * Kind.Scale;
    }
    private void LieAlong() { var up = World.Normal(Position.X, Position.Z); var f = Facing; f = (f - up * f.Dot(up)).Normalized(); Basis = new Basis(up.Cross(f).Normalized(), up, f); }
    void IBody.Ghost(float dt)
    {
        if (!Foe.Def.Tags.Contains("spirit")) return;
        Model.Position = new Vector3(0, Mathf.Sin(Mind.Bob * 1.7f) * 0.08f, 0);
        var share = (float)Foe.Manifestation / 100; if (Mathf.Abs(share - _shown) < 0.004f) return;
        _shown = share; foreach (var p in Parts) p.SetInstanceShaderParameter("manifest", share);
    }

    void IBody.Mark(bool shown) => _mark.Visible = shown;
    void IBody.Fill(float share, float fade) => _mark.Fill(share, fade);
    void IBody.Lay(Move move, V3 at, float yaw) => Lay(move, at.Seen(), yaw);
    private void Lay(Move move, Vector3 at, float yaw) { var floor = Position.Y; _mark.Lay(move.Shape, at, yaw, move.Length, move.Width, new Color(move.Tint), move.Star, _den is null ? World.Height : (_, _) => floor); }
    void IBody.Begins(Move move) => Begins(move);
    void IBody.Springs(IRival at) { if (LifeEngine.IsActive(_fight.Life, "danger_sense") || _fight.Holds("danger_sense")) Sprung?.Invoke(this); }
    /// <summary>It springs an ambush, and the player feels where it comes from.</summary>
    public Action<Creature>? Sprung { get; init; }
    /// <summary>It let its blow go, whether that reaches anybody or not.</summary>
    public Action<Creature, Move>? Released { get; init; }
    /// <summary>It is about to let a spell go.</summary>
    internal bool Weaves => Mind.Mood == Mood.WindUp && !(Told ? _move : Mind.Move).Melee && LiveCombat.Casts(Foe);
    /// <summary>It isn't standing still.</summary>
    internal bool Moves { get; private set; }
    private Vector3 _stood; private float _stoodFor;
    private void Stirs(float dt) { if (Flat(Position - _stood).Length() > 0.3f * dt + 0.002f) _stoodFor = 0; else _stoodFor += dt; _stood = Position; Moves = _stoodFor < 0.4f; }
    /// <summary>No wall stands between its body and somebody who stands there.</summary>
    internal bool InSight(Vector3 foot) => GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(foot + Vector3.Up, Middle, Feet.Ground)).Count == 0;
    private void Begins(Move move) { Show(move.WindClip, 0.08f, move.WindSpeed); Flash(new Color(move.Tint), 0.35f); }
    void IBody.Strikes(Move move, V3 prey)
    {
        Released?.Invoke(this, move); if (move.StrikeClip is { } clip) Show(clip, 0.03f); else Pace(1);
        if (move.Slash is { } step) _effects.Slash(this, step, Kind.Scale);
        if (move.Bolt) _effects.Bolt(Middle + Facing * 0.5f, Position + Facing * move.Length + Vector3.Up * Kind.Middle, move.Length / 38, new Color(move.Tint));
        else if (move.Lunge > 0 && !Kind.Floats) _effects.Dust(Position - Facing * Bulk, 8);
        if (move.Under) _effects.Ring(prey.Seen() + Vector3.Up * 0.3f, move.Length, new Color(move.Tint), 0.4f);
        if (Kind.Floats) _effects.Ring(Middle, move.Length, new Color(move.Tint), 0.4f);
    }

    /// <summary>A boss makes a move. It borrows the clips of the plain bodies until it has its own.</summary>
    void IBody.Does(string what)
    {
        var fast = (float)(_fight.Life.Content.Bosses.ById.GetValueOrDefault(Kind.Id)?.Run ?? Kind.Run) / Kind.RunPace;
        switch (what)
        {
            case "run": Show(Kind.RunClip, 0.2f, Kind.Floats ? 1 : fast); break;
            case "stand": Show(Kind.Stand, 0.25f); break;
            case "open": Show(Kind.Daze, 0.1f, 0.5f); Flash(Colors.White, 1); break;
            case "sign" or "fly" or "up" or "dive": Show(Kind.Stand, 0.2f); Flash(new Color(Kind.Moves[0].Tint), 1); break;
            default: var wind = Kind.Moves[^1]; Show(wind.WindClip, 0.1f, wind.WindSpeed * 0.8f); Flash(new Color(wind.Tint), 0.35f); break;
        }
    }
    /// <summary>What a boss marked comes down.</summary>
    internal void LetsGo() { if (Kind.Moves[^1].StrikeClip is { } clip) Show(clip, 0.03f); else Pace(1); }

    void IBody.Flinch(float strength) => Flash(Colors.White, strength);
    void IBody.Falls() { if (Clip != "down") Show("down", 0.06f); else Pace(1); }
    void IBody.Notices() { _effects.Notice(this); if (Kind.Warns <= 0 && Combat.TooStrong(_fight.Life, Foe)) Warned?.Invoke(this); }
    void IBody.Wonders(bool hostile) { _effects.Wonder(this); if (hostile) Wondered?.Invoke(this); }
    void IBody.Warns() { if (Mind.Herd < 0 || Kind.All.Contains(Kind) || Combat.TooStrong(_fight.Life, Foe)) Warned?.Invoke(this); }
    void IBody.Betrayed() => Betrayed?.Invoke(this);
    void IBody.Attacks(Blow blow) => Attacked?.Invoke(this, blow);
    void IBody.Mauls(IPet pet, double damage) { var b = (Companion)pet; b.Hurt(Position); Mauled?.Invoke(this, b, damage); }

    // ---- what its mind sees around it -----------------------------------------------------

    private Me _me = null!;

    /// <summary>The player. Alone in the world, there is nobody else to go for.</summary>
    private sealed class Me(Creature of) : IRival
    {
        public LiveCombat Fight => of._fight;
        public V3 At => of._player.Position.Plain();
        public bool Down => of._player.Down;
        public bool Still => of._player.Speed < 0.3f;
        public bool Attacking => of._player.Attacking;
        public float Lift => of._player.Lift;
        public void Thrown(V3 by) => of._player.Thrown(by.Seen());
        public void Drawn(V3 by) => of._player.Drawn(by.Seen());
        public void Put(V3 at) => of._player.Put(at.Seen());
    }

    private sealed class Here(Creature of) : Around
    {
        private readonly IRival[] _rivals = [of._me];
        public override ContentSet Content => of._fight.Life.Content;
        public override double Time => of._fight.Time;
        public override IReadOnlyList<IRival> Rivals => _rivals;
        public override double DayMinutes => of.World.Days.DayMinutes;
        /// <summary>In the world of a seed everybody stays away as long as the wild groups do.</summary>
        public override double Returns(Kind kind) => of.World.Wide is null ? kind.Returns : WorldLife.ReturnsAfterMinutes(Content, kind.Id) * 60;
        /// <summary>One that swims lies half out of the water.</summary>
        public override float Height(float x, float z) { var ground = of.World.Height(x, z); return of.Kind.Swims ? Math.Max(ground, of.World.Water(new Vector3(x, ground, z)) - of.Bulk * 0.35f) : ground; }
        public override V3 Clear(V3 at, float radius) => of.Kind.Swims ? at : of.World.Clear(at.Seen(), radius).Plain();
        public override bool Safe(V3 at) => of.World.Safe(at.Seen());
        public override bool InTown(V3 at) => World.InTown(at.Seen());
        public override void Made(Mind mind) { if (Content.Config.Spec.Taming.Beasts.ContainsKey(mind.Kind.Id)) mind.Foe.Who = of._fight.Pack.NameFor(mind.Kind.Id); }
    }

    private abstract class Row<T>(Creature of) : IReadOnlyList<T>
    {
        protected Creature Of => of;
        public abstract int Count { get; }
        public abstract T this[int index] { get; }
        public IEnumerator<T> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
    private sealed class Minds(Creature of) : Row<Mind>(of) { public override int Count => Of.Others.Count; public override Mind this[int index] => Of.Others[index].Mind; }
    private sealed class Pets(Creature of) : Row<IPet>(of) { public override int Count => Of.Beasts.Count; public override IPet this[int index] => Of.Beasts[index]; }

    // ---- looks ---------------------------------------------------------------------

    private void PaintPlain(Color color)
    {
        var main = Look.Alive(Look.Plain(color)); var dark = Look.Alive(Look.Plain(color.Darkened(0.30f))); var pale = Look.Alive(Look.Plain(color.Lightened(0.45f)));
        foreach (var part in Parts)
        {
            var name = part.Name.ToString(); if (name.StartsWith("face")) { part.Visible = false; continue; }
            if (name.StartsWith("sword")) continue;
            for (var i = 0; i < part.Mesh.GetSurfaceCount(); i++) part.SetSurfaceOverrideMaterial(i, name.StartsWith("hair") ? dark : part.Mesh.SurfaceGetMaterial(i).ResourceName is "skin" ? pale : part.Mesh.SurfaceGetMaterial(i).ResourceName is "leather" or "cloth_slate" or "cloth_sash" ? dark : main);
        }
    }
}
