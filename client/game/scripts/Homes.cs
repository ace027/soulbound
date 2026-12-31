using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;
using Soulbound.World;

namespace Soulbound.Game;

/// <summary>
/// A camp and a home in the played game: stones from the rocks, choosing where something stands, raising it, and what stands already. <see cref="LiveCombat"/> decides what it costs and gives, and
/// <see cref="BuildGround"/> whether the land allows it. Only for whoever plays alone; the shared world follows.
/// </summary>
public partial class Main
{
    private const string TheCamp = "camp", TheClaim = "claim";
    private const float TurnsBy = 15, Aside = 1.3f, HouseRises = 1, StoneReach = 2.4f, SiteReach = 2.2f, ChestReach = 2.1f, BedReach = 0.5f, HiveReach = 1.1f;
    private static readonly Color Good = new("7fe0a0"), Bad = new("ff7a6a");

    /// <summary>What the player is choosing a place for, and what it would look like there.</summary>
    private sealed class Placing(string what, string? craft, Node3D look, float ahead) { public readonly string What = what; public readonly string? Craft = craft; public readonly Node3D Look = look; public readonly float Ahead = ahead; public float Turn; public Vector3 At; public string? Wrong; public readonly StandardMaterial3D Tint = new() { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Good with { A = 0.4f } }; }

    private Node3D? _homes;
    private Placing? _placing;
    private HomeScreen? _homePage;
    private BuildGround? _ground;
    private readonly List<(BuildingSite Site, Node3D Look)> _rising = [];
    private readonly List<(Node3D Roof, Func<System.Numerics.Vector2, bool> Under)> _roofs = [];
    private Stations.Station? _campFire, _bench;
    private string _built = "";
    /// <summary>What grows, by the building it stands in, and the sign over it once it is ripe.</summary>
    private readonly List<(Building At, Bed? Bed, Node3D? Look, Node3D Sign)> _sprouts = [];
    private int _homeSteps;
    private Vector3 _buildAt;

    private HouseSpec HouseIs => _content.Settlements.House;
    private Building? Cottage => _fight.CanBuild ? _fight.House : null;

    private void BeginHomes()
    {
        StopPlacing(); _built = "?"; _ground = null;
        _fight.HomeClaimed += _ => { _hud.Notice("home.claimed"); _effects.Ring(_player.Position + Vector3.Up * 0.2f, 3, Hud.Gold, 1, 0); };
        _fight.Raised += b => { _hud.Notice("home.raised", _content.Name("building", b.Id)); _effects.Ring(_world.On(b.At.X, b.At.Y) + Vector3.Up, 6, Hud.Gold, 1, 0); OutOfTheWalls(b); };
        _fight.RaisingHalts += s => _hud.Notice("home.lacks", Lacking(s));
        _fight.HomeWarned += w => _hud.Notice(w switch { HomeWarning.DayLeft => "home.day_left", HomeWarning.Unpaid => "home.unpaid", _ => "home.lapsed" }, $"{_content.Settlements.Decline.UnpaidDaysAlone:0}");
        _fight.CampStands += _ => _hud.Notice("home.camp_stands"); _fight.CampGone += _ => { if (!_fight.Pitching) _hud.Notice("home.camp_gone"); };
        _fight.Harvested += (b, find, left, sum) =>
        {
            _hud.Found(Things.Lines(_content, find)); _effects.Sparks(_world.On(b.At.X, b.At.Y) + Vector3.Up * 0.6f, Vector3.Up, new Color("dff5c0"), 12, 3); if (!left.Empty) { _hud.Found([Ui.Word(_content, "found.left", Things.Listed(_content, left))]); _piles.Lay(left, AtFeet()); } OnGained(sum);
        };
        _world.AtHome = p => _fight.HouseWorks && Cottage is { } h && HouseIs.Holds(h, new(p.X, p.Z));
        ShowHomes();
    }

    private string Lacking(BuildingSite s) => string.Join(", ", _fight.Lacks(s).Select(l => Things.Name(_content, l.Material, l.Count)));

    /// <summary>The land with everything that lives on it, as the rule for building sees it.</summary>
    private BuildGround Ground => _ground ??= new(_content, new Terrain(_world.Land.Shape, _world.Wide?.Shape, new Solids([], [], [], [])), _world.Wide?.Life,
        [.. Herd.Append(MageAt).Concat(Wilds.Select(w => new Vector3(w.X, 0, w.Z))).Select(p => new System.Numerics.Vector2(p.X, p.Z)), .. _content.Quests.Quests.SelectMany(q => q.Foes).Select(f => QuestSpots[f.At]).Distinct().Select(p => p.Plain())]);

    // ---- stones from the rocks ----------------------------------------------------------------------

    private (string Word, Action Use)? OfferRock()
    {
        if (!_fight.CanBuild || !_fight.AtPeace || _fight.Gathering is not null || _placing is not null || _growing.Rock(_player.Position) is not { } rock) return null;
        _offered = _content.Strings["material.fieldstone.spot"]; return ("gather.rock", () => Pick(rock));
    }

    // ---- choosing a place ---------------------------------------------------------------------------

    /// <summary>From the page of things: a tent out of oak, or the claim stone.</summary>
    private ItemUse BuildFrom(string material) { if (!_fight.CanBuild || Dungeon.Under(_player.Position)) return ItemUse.NotNow; Place(material == "claim_stone" ? TheClaim : TheCamp); return ItemUse.Done; }

    /// <param name="craft">What a workshop is for.</param>
    private void Place(string what, string? craft = null)
    {
        StopPlacing(); if (_fight.Riding) _fight.GetOff(); var look = new Node3D(); AddChild(look); var wide = what is TheCamp or TheClaim ? 0 : (float)_content.Settlements.BuildingById[what].Radius;
        if (what == TheCamp) Shapes.Tent(look); else if (what == TheClaim) Shapes.ClaimStone(look, true); else Build(look, what, craft, 1, solid: false);
        _placing = new(what, craft, look, wide + 3) { Turn = Mathf.Round(Mathf.RadToDeg(_camera.Yaw + Mathf.Pi) / TurnsBy) * TurnsBy };
        foreach (var part in look.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()) { part.MaterialOverride = _placing.Tint; part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
        LookWhere();
    }

    private void StopPlacing() { _placing?.Look.QueueFree(); _placing = null; }

    /// <summary>While a place is being chosen, the hands do nothing else. Walking and looking go on.</summary>
    private Intent WatchPlacing(Intent want)
    {
        if (_placing is not { } p) return want;
        if (!_fight.AtPeace || _player.Down || want.Dodge || want.Bag || want.Evolve || want.Beasts || want.Ride || Dungeon.Under(_player.Position)) { StopPlacing(); return want with { Dodge = false }; }
        if (want.Weave) p.Turn -= TurnsBy; if (want.Arrange) p.Turn += TurnsBy; LookWhere(); if ((want.Attack || want.Use) && p.Wrong is null) { if (SetHere(p)) StopPlacing(); }
        return want with { Attack = false, Hold = false, Heavy = false, Guard = false, Use = false, Using = false, Weave = false, Arrange = false, Skill = 0, Take = false, Gift = false };
    }

    /// <summary>A small thing stands a little to the right, or the player would hide it.</summary>
    private void LookWhere()
    {
        var p = _placing!; var small = p.What is TheCamp or TheClaim; var at = _player.Position + _camera.Forward * p.Ahead + _camera.Right * (small ? Aside : 0); p.At = _world.On(at.X, at.Z); p.Wrong = WhyNot(p.What, new(at.X, at.Z), p.Craft); p.Tint.AlbedoColor = (p.Wrong is null ? Good : Bad) with { A = 0.4f };
        p.Look.GlobalPosition = small ? p.At : p.At with { Y = Foot(p.What, new(at.X, at.Z), p.Turn) }; p.Look.RotationDegrees = new Vector3(0, p.Turn, 0);
    }

    /// <summary>Why something can't stand there, as the end of a key. Null if it can.</summary>
    private string? WhyNot(string what, System.Numerics.Vector2 at, string? craft = null)
    {
        var radius = what == TheCamp ? 2.2f : what == TheClaim ? 0.8f : (float)_content.Settlements.BuildingById[what].Radius;
        if (what == TheCamp && Ground.Camp(at) is not NoGround.None and var no) return no.ToString().ToLowerInvariant();
        if (what == TheClaim) { if (_fight.CanClaim(at) is not ClaimRefusal.None and var taken) return taken == ClaimRefusal.Home ? "home" : "claimed"; if (Ground.Claim(at) is not NoGround.None and var bad) return bad.ToString().ToLowerInvariant(); if (ErrandsNear(at) is { } errand) return errand; }
        if (what is not (TheCamp or TheClaim)) { if (_fight.CanSet(what, at, craft) is not RaiseRefusal.None and var why) return why switch { RaiseRefusal.Enough => "enough", RaiseRefusal.Blocked => "blocked", _ => "outside" }; if (!Ground.Level(at, radius, HouseRises)) return "steep"; }
        if (what != TheCamp && _fight.Camp is { } camp && System.Numerics.Vector2.Distance(camp.At, at) < radius + 2.5f) return "blocked";
        if (_fight.Built is { } home && what != TheClaim && (System.Numerics.Vector2.Distance(home.Stone, at) < radius + 1 || home.Buildings.Select(b => (b.Id, b.At)).Concat(home.Sites.Select(s => (s.Id, s.At))).Any(b => System.Numerics.Vector2.Distance(b.At, at) < radius + _content.Settlements.BuildingById[b.Id].Radius))) return "blocked";
        var there = new Vector3(at.X, 0, at.Y); return _world.Clear(there, radius).DistanceTo(there) > 0.05f ? "tree" : null;
    }

    /// <summary>The foes of a town's errands come and go, so nobody may live where they stand. The places of a town are looked for beside the game, and until they are known nobody can claim ground there.</summary>
    private string? ErrandsNear(System.Numerics.Vector2 at)
    {
        if (_errandLand is not { } land) return null; var (x, z) = land.There(at.X, at.Y); var gap = _content.Settlements.Claim.FromCreaturesMeters;
        foreach (var t in land.Towns) if (t.Place.Kind == PlaceKind.Haven && Math.Sqrt((t.Place.X - x) * (t.Place.X - x) + (t.Place.Z - z) * (t.Place.Z - z)) < land.Errands.Farthest + gap) { if (!KnowsErrands(t.Place.Id)) return "looking"; if (land.Errands.FoesNear(t.Place.Id, x, z, gap)) return "creatures"; }
        return null;
    }

    private bool SetHere(Placing p)
    {
        var at = new System.Numerics.Vector2(p.At.X, p.At.Z);
        if (p.What == TheCamp) { if (_fight.Pitch(at, p.Turn) != HomeUse.Done) return false; _buildAt = _player.Position; return true; }
        return p.What == TheClaim ? _fight.PlantStone(at) == HomeUse.Done : _fight.SetSite(p.What, at, p.Turn, p.Craft) is not null;
    }

    /// <summary>What the line above the belt says while a place is chosen.</summary>
    private void TellPlacing(Placing p) => _hud.Tell(p.Wrong is null ? Ui.Word(_content, p.What switch { TheCamp => "home.set_camp", TheClaim => "home.set_claim", _ => "home.set_site" }) : Ui.Word(_content, $"home.no.{p.Wrong}"), p.Wrong is null ? Hud.Ink : Bad);

    // ---- working on it -------------------------------------------------------------------------------

    /// <summary>Called with <see cref="WatchWork"/>: where the player stands, and whether their hands are still at it.</summary>
    private void WatchHomes(Intent want)
    {
        var here = _player.Position; _fight.HereAt = Dungeon.Under(here) || _den is not null ? null : new(here.X, here.Z);
        var off = want.Move.LengthSquared() > 0.01f || _player.Position.DistanceTo(_buildAt) > 0.6f || _player.Attacking || _player.Down;
        if (_fight.Pitching && off) _fight.StopPitching(); if (_fight.Raising is not null && (off || !want.Using)) _fight.StopRaising();
        if (_homePage is not null && (!_fight.AtPeace || _player.Down)) CloseHome();
    }

    private (string Word, Action Use)? OfferHome()
    {
        if (!_fight.CanBuild || !_fight.AtPeace || _fight.Raising is not null || _placing is not null || _fight.Built is not { } home || Dungeon.Under(_player.Position)) return null; var at = new System.Numerics.Vector2(_player.Position.X, _player.Position.Z);
        if (Cottage is { } house && ChestAt(house).DistanceTo(_player.Position with { Y = 0 }) < ChestReach) return ("home.chest", () => OpenHome(chest: true));
        if (_fight.Pen is { } pen && (!home.Ruin || _fight.Pack.Penned.Count > 0) && Front(pen, Shapes.PenHalf).DistanceTo(_player.Position with { Y = 0 }) < StoneReach) return ("home.pen", () => OpenHome(pen)); if (home.Ruin) return null;
        if (System.Numerics.Vector2.Distance(home.Stone, at) < StoneReach) return ("home.stone", () => OpenHome(chest: false));
        if (Bench is { } bench && _fight.Workshop is { } shop && !_fight.Works(shop) && bench.DistanceTo(_player.Position with { Y = 0 }) < StoneReach) return ("home.workshop_rests", () => _hud.Notice("home.unpaid", $"{_content.Settlements.Decline.UnpaidDaysAlone:0}"));
        if (_stations.Near(_player.Position) is not null) return null;   // whoever stands at a workbench wants to work there, even beside a site
        if (OfferGrowing(home, at) is { } grows) return grows;
        if (home.Sites.Where(s => System.Numerics.Vector2.Distance(s.At, at) < _content.Settlements.BuildingById[s.Id].Radius + SiteReach).MinBy(s => System.Numerics.Vector2.Distance(s.At, at)) is not { } site) return null;
        _offered = Ui.Word(_content, "home.raise", _content.Name("building", site.Id), $"{_fight.RaisedShare(site) * 100:0}"); return ("home.site", () => Raise(site));
    }

    /// <summary>At a farm plot, the garden or the hive: take what is ripe, or see what can be planted.</summary>
    private (string Word, Action Use)? OfferGrowing(Settlement home, System.Numerics.Vector2 at)
    {
        float Gap(Building b) => System.Numerics.Vector2.Distance(b.At, at) - (float)_content.Settlements.BuildingById[b.Id].Radius;
        if (home.Buildings.Where(b => b.Id is "farm_plot" or "garden" or "beehive" && Gap(b) < (b.Id == "beehive" ? HiveReach : BedReach)).MinBy(Gap) is not { } b) return null; var name = _content.Name("building", b.Id); string Minutes() => $"{Math.Ceiling(_fight.NextInMinutes(b) ?? 0):0}";
        if (!_fight.Works(b)) { _offered = Ui.Word(_content, "home.grows_rests", name); return ("home.grows", () => _hud.Notice("home.unpaid", $"{_content.Settlements.Decline.UnpaidDaysAlone:0}")); }
        if (b.Id == "beehive") { var honey = _fight.Waiting(b); _offered = honey > 0 ? Ui.Word(_content, "home.honey", honey) : Ui.Word(_content, "home.no_honey", Minutes()); return ("home.grows", () => { if (honey > 0) _fight.Harvest(b); }); }
        if (_fight.Ripe(b) > 0) { _offered = Ui.Word(_content, "home.harvest", name); return ("home.grows", () => _fight.Harvest(b)); }
        _offered = b.Beds.Count < _fight.Beds(b) ? Ui.Word(_content, "home.plant", name) : Ui.Word(_content, "home.growing", name, Minutes()); return ("home.grows", () => OpenHome(b));
    }

    private void Raise(BuildingSite site)
    {
        var came = _fight.Raise(site); if (came == HomeUse.Lacking) { _hud.Notice("home.lacks", Lacking(site)); return; } if (came != HomeUse.Done) return;
        var to = new Vector3(site.At.X, 0, site.At.Y) - _player.Position with { Y = 0 }; if (to.Length() > 0.1f) _player.Place(_player.Position, Mathf.Atan2(to.X, to.Z)); _buildAt = _player.Position;
    }

    // ---- the page -------------------------------------------------------------------------------------

    private void OpenHome(bool chest) => OpenHome(chest ? Cottage : null);
    /// <param name="at">The house for its chest, a farm plot, the garden or the pen. Null for the claim stone.</param>
    private void OpenHome(Building? at)
    {
        if (_homePage is not null || _player.Down) return; if (!MayEvolve) { _hud.Notice("bag.not_now"); return; }
        Pause(true); AddChild(_homePage = new HomeScreen()); _homePage.Closed += CloseHome; _homePage.Builds = (id, craft) => { CloseHome(); Place(id, craft); }; _homePage.TooHeavy = what => _piles.Lay(what, AtFeet()); _homePage.Beasts = () => { GatherBeasts(); ShowHomes(); }; _homePage.Setup(_content, _fight, at); if (_bot is null) Hold(false);
    }
    private void CloseHome() { if (_homePage is null) return; _homePage.QueueFree(); _homePage = null; Pause(false); if (_bot is null && !_tryGifts) Hold(true); }

    // ---- what stands there -----------------------------------------------------------------------------

    /// <summary>As high as the highest ground under it, so that no grass grows through the boards.</summary>
    private float Floor(System.Numerics.Vector2 at, float turn)
    {
        var top = float.MinValue; var side = new Basis(Vector3.Up, Mathf.DegToRad(turn)); for (var i = -2; i <= 2; i++) for (var j = -2; j <= 2; j++) { var p = side * new Vector3(i * (float)HouseIs.WideMeters / 4, 0, j * (float)HouseIs.DeepMeters / 4); top = Math.Max(top, _world.Height(at.X + p.X, at.Y + p.Z)); } return top + 0.06f;
    }
    /// <summary>How high a building stands: a house on its floor, a workshop on the bare ground at its bench, and everything else on the ground in its middle.</summary>
    private float Foot(string what, System.Numerics.Vector2 at, float turn) { if (what == "house") return Floor(at, turn); if (what != "workshop") return _world.Height(at.X, at.Y); var bench = BenchOf(at, turn); return _world.Height(bench.X, bench.Z); }
    private static Vector3 BenchOf(System.Numerics.Vector2 at, float turn) => new Vector3(at.X, 0, at.Y) + new Basis(Vector3.Up, Mathf.DegToRad(turn)) * Shapes.BenchIn;
    /// <summary>Where one works in the workshop.</summary>
    private Vector3? Bench => _fight.Workshop is { } shop ? BenchOf(shop.At, shop.Turn) : null;
    private string StationFor(string? craft) => Crafting.ForWorkshops(_content).First(w => w.Craft == craft).Station;

    /// <summary>How much higher or lower the ground lies around a building than in its middle, for the parts that stand on the ground themselves.</summary>
    private Func<Vector3, float> Lie(System.Numerics.Vector2 at, float turn) { var foot = _world.Height(at.X, at.Y); var by = new Basis(Vector3.Up, Mathf.DegToRad(turn)); return p => { var q = by * p; return _world.Height(at.X + q.X, at.Y + q.Z) - foot; }; }

    /// <summary>Puts up the stand-in of a building. Returns its roof, or nothing where there is none.</summary>
    /// <param name="lie">How the ground lies under it. Flat while a place is being chosen.</param>
    private Node3D? Build(Node3D on, string what, string? craft, float drop, bool solid, Func<Vector3, float>? lie = null)
    {
        switch (what) { case "farm_plot" or "garden": Shapes.Beds(on, _content.Settlements.BuildingById[what].Gives!.Beds, lie ?? (_ => 0)); return null; case "beehive": Shapes.Hive(on, solid); return null; case "pen": Shapes.Pen(on, lie ?? (_ => 0), solid); return null; }
        if (what != "workshop") return Shapes.House(on, HouseIs, drop, solid); var roof = Shapes.Workshop(on, solid); if (!solid) { var bench = new Node3D { Position = Shapes.BenchIn }; on.AddChild(bench); Shapes.Station(bench, StationFor(craft)); } return roof;
    }

    private Vector3 Front(Building b, float ahead, float aside = 0) => new Vector3(b.At.X, 0, b.At.Y) + new Basis(Vector3.Up, Mathf.DegToRad(b.Turn)) * new Vector3(aside, 0, ahead);
    private Vector3 ChestAt(Building house) => Front(house, Shapes.ChestIn.Z, Shapes.ChestIn.X);

    /// <summary>The walls are up. Whoever stood where they are now stands before the door.</summary>
    private void OutOfTheWalls(Building b)
    {
        ShowHomes(); if (b.Id == "workshop" && Bench is { } bench && bench.DistanceTo(_player.Position with { Y = 0 }) < 1.8f) { var before = Front(b, 2.4f); _player.Place(_world.On(before.X, before.Z), Mathf.DegToRad(b.Turn) + Mathf.Pi); } if (b.Id is "beehive" or "pen" && System.Numerics.Vector2.Distance(b.At, new(_player.Position.X, _player.Position.Z)) < _content.Settlements.BuildingById[b.Id].Radius) { var before = Front(b, (float)_content.Settlements.BuildingById[b.Id].Radius + 0.6f); _player.Place(_world.On(before.X, before.Z), Mathf.DegToRad(b.Turn) + Mathf.Pi); } if (b.Id != "house" || !HouseIs.Holds(b, new(_player.Position.X, _player.Position.Z), 0.6)) return; var at = Front(b, (float)HouseIs.DeepMeters / 2 + 2.6f); _player.Place(_world.On(at.X, at.Z), Mathf.DegToRad(b.Turn) + Mathf.Pi);
    }

    private void StepHomes()
    {
        if (!_fight.CanBuild) return; if (_homeSteps++ % 4 == 0) { ShowHomes(); Grow(); } if (_homes is not { } all) return; all.Visible = _world.Below is null;
        foreach (var (site, look) in _rising) { var share = (float)_fight.RaisedShare(site); if (Math.Abs(look.Scale.Y - Math.Max(0.05f, share)) > 0.004f) look.Scale = new Vector3(1, Math.Max(0.05f, share), 1); }
        foreach (var (roof, under) in _roofs) roof.Visible = !under(new(_player.Position.X, _player.Position.Z));
    }

    /// <summary>Plants stand as high as they have grown, and a small light says that something can be taken.</summary>
    private void Grow()
    {
        foreach (var (at, bed, look, sign) in _sprouts)
        {
            if (bed is null || look is null) { sign.Visible = _fight.Works(at) && _fight.Waiting(at) > 0; continue; } var share = (float)_fight.Grown(at, bed); sign.Visible = share >= 1 && _fight.Works(at); var high = 0.25f + 0.75f * share; if (Math.Abs(look.Scale.Y - high) > 0.01f || share >= 1 && look.Scale.Y < 1) look.Scale = Vector3.One * high;
        }
    }

    /// <summary>Puts up what the life has built, whenever that has changed.</summary>
    private void ShowHomes()
    {
        var home = _fight.Built; var camp = _fight.Camp; var now = $"{home?.Number} {home?.Ruin} {string.Join(',', home?.Buildings.Select(b => b.At) ?? [])} {string.Join(',', home?.Sites.Select(s => s.At) ?? [])} {camp?.At} {_fight.Workshop is { } it && _fight.Works(it)} {string.Join(',', home?.Buildings.Where(b => b.Beds.Count > 0).Select(b => string.Join('+', b.Beds.Select(x => $"{x.Plant}{x.Since}"))) ?? [])} {string.Join(',', _fight.Pack.Penned.Select(b => b.Who))}"; if (now == _built) return; _built = now;
        _homes?.QueueFree(); _rising.Clear(); _roofs.Clear(); _sprouts.Clear(); foreach (var was in new[] { _campFire, _bench }) if (was is not null) _stations.Take(was); _campFire = _bench = null; _world.Houses.Clear(); AddChild(_homes = new Node3D { Name = "Homes" });
        Node3D Put(System.Numerics.Vector2 at, float y, float turn) { var n = new Node3D(); _homes!.AddChild(n); n.GlobalPosition = new Vector3(at.X, y, at.Y); n.RotationDegrees = new Vector3(0, turn, 0); return n; }
        if (home is not null)
        {
            Shapes.ClaimStone(Put(home.Stone, _world.Height(home.Stone.X, home.Stone.Y), 0), !home.Ruin);
            foreach (var b in home.Buildings.Where(b => b.Id == "house")) { var door = Front(b, (float)HouseIs.DeepMeters / 2 + 1.6f); var y = Floor(b.At, b.Turn); _roofs.Add((Build(Put(b.At, y, b.Turn), b.Id, null, Math.Max(0.1f, y - _world.Height(door.X, door.Z)), solid: true)!, p => HouseIs.Holds(b, p))); _world.Houses.Add((new(b.At.X, b.At.Y), (float)_content.Settlements.BuildingById[b.Id].Radius)); }
            if (_fight.Workshop is { } shop && Bench is { } bench)
            {
                _roofs.Add((Build(Put(shop.At, Foot(shop.Id, shop.At, shop.Turn), shop.Turn), shop.Id, shop.Craft, 0, solid: true)!, p => System.Numerics.Vector2.Distance(p, shop.At) < Shapes.ShopWide / 2)); _bench = _stations.Put(StationFor(shop.Craft), _world.On(bench.X, bench.Z), shop.Turn, _fight.Works(shop)); _world.Houses.Add((new(bench.X, bench.Z), 1));
            }
            foreach (var b in home.Buildings.Where(b => b.Id is "farm_plot" or "garden" or "beehive" or "pen"))
            {
                var look = Put(b.At, Foot(b.Id, b.At, b.Turn), b.Turn); var lie = Lie(b.At, b.Turn); Build(look, b.Id, null, 0, solid: true, lie); var beds = _fight.Beds(b);
                if (b.Id is "beehive" or "pen") _world.Houses.Add((new(b.At.X, b.At.Y), (float)_content.Settlements.BuildingById[b.Id].Radius)); if (b.Id == "beehive") _sprouts.Add((b, null, null, Shapes.Sign(look, new Vector3(0, 1.75f, 0))));
                for (var i = 0; i < b.Beds.Count && i < beds; i++)
                {
                    var spot = Shapes.BedAt(beds, i); var bed = new Node3D { Position = spot with { Y = lie(spot) + Shapes.BedHigh } }; look.AddChild(bed); var each = _content.Settlements.BuildingById[b.Id].Gives!.Each; for (var n = 0; n < each; n++) { var one = new Node3D { Position = new Vector3(0, 0, (n - (each - 1) / 2f) * 0.48f) }; bed.AddChild(one); Shapes.Grow(one, b.Beds[i].Plant); }
                    _sprouts.Add((b, b.Beds[i], bed, Shapes.Sign(look, bed.Position + Vector3.Up * 1.2f)));
                }
                if (b.Id == "pen") for (var i = 0; i < _fight.Pack.Penned.Count; i++) { var at = Front(b, Shapes.StandIn(i).Z, Shapes.StandIn(i).X); var beast = new PennedBeast(); _homes.AddChild(beast); beast.Setup(Kind.Beside(_content, _fight.Pack.Penned[i]), _world, _world.On(at.X, at.Z), Mathf.DegToRad(b.Turn) + (i - 1) * 0.5f, i); }
            }
            foreach (var s in home.Sites) { var look = Put(s.At, Foot(s.Id, s.At, s.Turn), s.Turn); Build(look, s.Id, s.Craft, 0.4f, solid: false, Lie(s.At, s.Turn)); look.Scale = new Vector3(1, Math.Max(0.05f, (float)_fight.RaisedShare(s)), 1); _rising.Add((s, look)); }
        }
        Grow(); if (camp is null) return; Shapes.Tent(Put(camp.At, _world.Height(camp.At.X, camp.At.Y), camp.Turn), fire: false); var by = new Basis(Vector3.Up, Mathf.DegToRad(camp.Turn)) * Shapes.FireBefore; _campFire = _stations.Put(Crafting.CookingFire, _world.On(camp.At.X + by.X, camp.At.Y + by.Z), camp.Turn);
    }
}
