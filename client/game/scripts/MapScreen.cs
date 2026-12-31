using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>The whole world as a picture, worked out once beside the game. What of it a life may see is decided when the map is opened.</summary>
public sealed class Chart
{
    private const int Across = 1000, Down = 700;
    private readonly byte[] _colors, _lands; private readonly List<string> _names;
    public int Wide { get; }
    public int High { get; }
    /// <summary>Meters to one pixel.</summary>
    public double Scale { get; }
    public LifeMap Map { get; }
    public double Took { get; }
    /// <summary>The middle of each land in pixels, for its name.</summary>
    public Dictionary<string, Vector2> Middles { get; } = [];

    /// <summary>The sheet of the Underdeep, if this world has one.</summary>
    public Chart? Below { get; }
    private readonly double _x, _z; private readonly bool _deep;
    /// <summary>Whether a spot belongs on this sheet.</summary>
    public bool Holds(double z) => _earth.IsDeep(z) == _deep;
    private readonly WorldGround _earth;

    private Chart(ContentSet content, WideLand land, LifeMap? over = null)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew(); var earth = _earth = land.Earth; Map = over ?? new LifeMap(content, earth, new Whereabouts(content, earth)); _deep = over is not null; double wide = earth.Width, high = earth.Depth;
        if (_deep) (_x, _z, wide, high) = Caverns(earth); else if (earth.Deep is not null) Below = new Chart(content, land, Map);
        Scale = Math.Max(wide / Across, high / Down); Wide = (int)(wide / Scale); High = (int)(high / Scale);
        _colors = new byte[Wide * High * 3]; _lands = new byte[Wide * High]; _names = [.. earth.World.Lands.Select(l => l.Id), LandSet.Wellspring]; var sums = new (double X, double Y, int N)[_names.Count]; var above = new double[Wide];
        for (var y = 0; y < High; y++)
        {
            var before = 0.0;
            for (var x = 0; x < Wide; x++)
            {
                double mx = _x + (x + .5) * Scale, mz = _z + (y + .5) * Scale, h = earth.Height(mx, mz); var rock = _deep && h > earth.Roof(mx, mz) - 4; var i = y * Wide + x; var n = _names.IndexOf(earth.LandAt(mx, mz));
                // The sea belongs to the nearest coast, but only as far as somebody on the beach would draw it.
                var c = h < 0 ? new Color("2b4a68").Lerp(new Color("1c3350"), (float)Math.Clamp(-h / 20, 0, 1)) : land.Paint(land.Here(mx, mz), land.Up(h), 99).LinearToSrgb(); _lands[i] = rock || h < -20 ? (byte)255 : (byte)n;
                var slope = h < 0 || x == 0 ? 0 : (h - before + (h - above[x])) / Scale; c = slope > 0 ? c.Lightened((float)Math.Min(.35, slope * .9)) : c.Darkened((float)Math.Min(.5, -slope * 1.1)); above[x] = before = Math.Max(0, h);
                _colors[i * 3] = (byte)(c.R * 235); _colors[i * 3 + 1] = (byte)(c.G * 235); _colors[i * 3 + 2] = (byte)(c.B * 235); if (h >= 0 && !rock) sums[n] = (sums[n].X + x, sums[n].Y + y, sums[n].N + 1);
            }
        }
        for (var n = 0; n < sums.Length; n++) if (sums[n].N > 0) Middles[_names[n]] = new Vector2((float)(sums[n].X / sums[n].N), (float)(sums[n].Y / sums[n].N));
        Took = watch.Elapsed.TotalMilliseconds;
    }

    /// <summary>The caverns with a little rock around them.</summary>
    private static (double X, double Z, double Wide, double High) Caverns(WorldGround g)
    {
        var w = g.World; int x0 = w.Width, x1 = 0, z0 = w.Height, z1 = 0; for (var z = 0; z < w.Height; z++) for (var x = 0; x < w.Width; x++) if (w.UnderdeepBelow(new MapSpot(x, z))) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z); }
        const int rim = 6; return ((x0 - rim) * g.Cell, (z0 - rim) * g.Cell + g.DeepFrom, (x1 - x0 + 1 + 2 * rim) * g.Cell, (z1 - z0 + 1 + 2 * rim) * g.Cell);
    }

    public static Task<Chart> Draw(ContentSet content, WideLand land) => Task.Run(() => new Chart(content, land));

    public Vector2 At(double x, double z) => new((float)((x - _x) / Scale), (float)((z - _z) / Scale));

    /// <summary>The picture with everything this life doesn't know left blank.</summary>
    public Image Picture(LifeState life)
    {
        var known = _names.Select(n => Map.Knows(life, n)).ToArray(); var all = new byte[Wide * High * 4];
        for (var i = 0; i < _lands.Length; i++) { if (_lands[i] == 255 || !known[_lands[i]]) continue; Array.Copy(_colors, i * 3, all, i * 4, 3); all[i * 4 + 3] = 255; }
        return Image.CreateFromData(Wide, High, false, Image.Format.Rgba8, all);
    }
}

/// <summary>Where the leylines lead from the shrine the player stands at, and what a journey takes.</summary>
public sealed record Journeys(IReadOnlyList<(string Id, string Name)> To, double Motes, double Seconds, Action<string> Go, Action? Swear = null, Action? Rest = null);

/// <summary>The home of this life, in meters of the world, or what is left of it.</summary>
public sealed record MapHome(double X, double Z, bool Ruin);

/// <summary>The map of this life's world: what it has seen, the names it has found, and what the towns say about the next ones. North is up.</summary>
public partial class MapScreen : CanvasLayer
{
    private ContentSet _content = null!;
    private Sheet _sheet = null!;
    private Button? _other;
    /// <summary>Whether it shows the Underdeep.</summary>
    internal bool ShowsBelow { get; private set; }
    private VBoxContainer _side = null!;
    public event Action? Closed;
    /// <summary>What can be read on it, for the tests.</summary>
    internal List<string> Names => _sheet.Names;
    internal string Side => string.Join(" | ", _side.FindChildren("*", "Label", true, false).Cast<Label>().Select(l => l.Text));
    internal Sheet Paper => _sheet;

    public void Setup(ContentSet content, WideLand land, Chart chart, LifeState life, Vector3 at, float yaw, string place, Journeys? journeys = null, IReadOnlyList<(double X, double Z)>? unknown = null, IReadOnlyList<(double In, Weather What)>? sky = null, IReadOnlyList<(string Name, double X, double Z)>? hunts = null, IReadOnlyList<((double X, double Z) From, (double X, double Z) To)>? leylines = null, MapHome? home = null, IReadOnlyList<(int Day, double Hour, Weather What)>? stars = null)
    {
        _content = content; Layer = 4; Ui.Fill(this, new ColorRect { Color = new Color("05070d") with { A = 0.88f } }); var all = Ui.Fill(this, new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var here = land.There(at.X, at.Z); ShowsBelow = chart.Below is not null && land.IsDeep(at); leylines ??= []; Lay();
        void Lay()
        {
            var old = _sheet; var sheet = ShowsBelow ? chart.Below! : chart; var isHere = sheet.Holds(here.Z); var spot = isHere ? sheet.At(here.X, here.Z) : new Vector2(sheet.Wide, sheet.High) / 2; _sheet = new Sheet(content, land, sheet, life, spot, isHere ? yaw : null) { Leylines = isHere ? leylines : [], Unknown = [.. (unknown ?? []).Where(p => sheet.Holds(p.Z))], Hunts = [.. (hunts ?? []).Where(p => sheet.Holds(p.Z))], Home = home is not null && sheet.Holds(home.Z) ? home : null };
            Ui.Fill(all, _sheet, 24); _sheet.OffsetRight = -324; _sheet.OffsetTop = 24; old?.QueueFree(); if (_other is not null) _other.Text = Say(ShowsBelow ? "above" : "below");
        }
        _side = Hud.Stack<VBoxContainer>(10); var title = Hud.Text(Hud.Title, 28, Hud.Ink); title.Text = Say("title"); _side.AddChild(title); _side.AddChild(Ui.Para(Say("here", place), Hud.Ink, 16));
        if (home is not null && chart.Holds(home.Z) && chart.Holds(here.Z))
        {
            double east = home.X - here.X, south = home.Z - here.Z, off = Math.Sqrt(east * east + south * south); var called = Say(home.Ruin ? "home_left" : "home");
            _side.AddChild(Ui.Para(off < content.Settlements.Tiers[0].ClaimMeters ? Say("home_here", called) : Say("home_way", called, Ui.Word(content, $"way.{LifeMap.Compass(east, south)}"), Math.Max(1, Math.Round(off / content.Lands.Rules.Ground.MetersPerMinute))), Hud.Gold, 15));
        }
        if (journeys is not null) Offer(journeys);
        if (stars is { Count: > 0 })
        {
            _side.AddChild(Ui.Header(Say("stars"), Hud.Gold));
            foreach (var day in stars.GroupBy(s => s.Day)) _side.AddChild(Ui.Para(Say($"stars.{Math.Min(day.Key, 2)}", string.Join(", ", day.Select(s => Say("stars.from", Ui.Word(content, $"weather.{s.What.ToString().ToLowerInvariant()}"), $"{(int)s.Hour:00}:{(int)(s.Hour % 1 * 60):00}"))), day.Key), Hud.Ink, 14));
        }
        else if (sky is { Count: > 0 }) { _side.AddChild(Ui.Header(Say("weather"), Hud.Gold)); foreach (var (at_, what) in sky) _side.AddChild(Ui.Para(Say("weather_next", Math.Max(1, Math.Round(at_ / 60)), Ui.Word(content, $"weather.{what.ToString().ToLowerInvariant()}")), Hud.Ink, 15)); }
        var signs = journeys is not null ? [] : chart.Map.Signs(life).GroupBy(s => s.From).OrderBy(g => (chart.At(g.Key.X, g.Key.Z) - chart.At(here.X, here.Z)).Length()).Take(3).ToList(); if (signs.Count > 0) _side.AddChild(Ui.Header(Say("roads"), Hud.Gold));
        foreach (var town in signs)
        {
            _side.AddChild(Ui.Para(Say("from", Areas.PlaceName(content, town.Key.Id)), Hud.Ink, 15));
            foreach (var s in town.OrderBy(s => s.Minutes)) _side.AddChild(Ui.Para(Say(s.Boat ? "ferry" : s.Past ? "road_past" : "road", Areas.PlaceName(content, s.To), Ui.Word(content, $"way.{LifeMap.Compass(s.East, s.South)}"), Math.Max(1, Math.Round(s.Minutes)), Areas.NameOf(content, LandSet.Wellspring)), new Color("dde3f0"), 14));
        }
        if (chart.Below is not null && chart.Map.Knows(life, content.Lands.Lands.First(l => l.Below).Id)) _side.AddChild(_other = Ui.Button(Say(ShowsBelow ? "above" : "below"), false, Turn));
        void Turn() { ShowsBelow = !ShowsBelow; Lay(); }
        TurnOver = _other is null ? null : Turn; _side.AddChild(Ui.Para(Say("help"), Hud.Dim, 13)); _side.AddChild(Ui.Button(Say("close"), false, () => Closed?.Invoke()));
        foreach (var l in _side.FindChildren("*", "Label", true, false).Cast<Label>()) { l.AutowrapMode = TextServer.AutowrapMode.WordSmart; l.CustomMinimumSize = new Vector2(268, 0); }
        Ui.Pin(all, _side, 1, 0, new Vector2(-300, 40), new Vector2(276, 640));
    }

    /// <summary>The shrines this life has visited, for whoever stands at one.</summary>
    private void Offer(Journeys j)
    {
        _side.AddChild(Ui.Header(Ui.Word(_content, "ley.title"), Hud.Gold)); _side.AddChild(Ui.Para(j.To.Count == 0 ? Ui.Word(_content, "ley.none") : Ui.Word(_content, "ley.price", j.Motes, j.Seconds), new Color("dde3f0"), 14));
        foreach (var (id, name) in j.To) { var b = Ui.Button(name, false, () => j.Go(id)); _side.AddChild(b); Ways[id] = b; } if (j.Swear is { } swear) _side.AddChild(ToOaths = Ui.Button(Ui.Word(_content, "oath.open"), false, swear));
        if (j.Rest is { } sits) { _side.AddChild(Ui.Para(Ui.Word(_content, "rest.why", _content.Config.Assumed.Casting.RestSeconds), new Color("dde3f0"), 14)); _side.AddChild(RestHere = Ui.Button(Ui.Word(_content, "rest.here"), false, () => sits())); }
        (Ways.Values.FirstOrDefault() ?? ToOaths ?? RestHere)?.CallDeferred(Control.MethodName.GrabFocus);
    }
    /// <summary>Shows the other sheet, once there are two.</summary>
    internal Action? TurnOver { get; private set; }
    internal Dictionary<string, Button> Ways { get; } = [];
    /// <summary>Leads to the page of the oaths.</summary>
    internal Button? ToOaths { get; private set; }
    internal Button? RestHere { get; private set; }

    /// <summary>For an upright film: what the towns say goes below the paper, because there is no room beside it.</summary>
    internal void MakeUpright()
    {
        _sheet.OffsetRight = -24; _sheet.OffsetTop = 76; _sheet.AnchorBottom = 0.62f; _sheet.OffsetBottom = 0; _side.AnchorLeft = 0; _side.AnchorRight = 1; _side.AnchorTop = 0.62f; _side.AnchorBottom = 1; _side.OffsetLeft = 24; _side.OffsetRight = -24; _side.OffsetTop = 24; _side.OffsetBottom = -24;
    }

    private string Say(string key, params object[] with) => Ui.Word(_content, $"map.{key}", with);
    public void Close() => Closed?.Invoke();
    public override void _Process(double delta)
    {
        var pan = new Vector2(Stick(JoyAxis.LeftX), Stick(JoyAxis.LeftY)); if (pan != Vector2.Zero) _sheet.Pan(-pan * 700 * (float)delta); var zoom = Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft); if (Math.Abs(zoom) > 0.2f) _sheet.Zoom(MathF.Exp(zoom * 1.6f * (float)delta), _sheet.Size / 2);
    }
    private static float Stick(JoyAxis axis) { var v = Input.GetJoyAxis(0, axis); return Math.Abs(v) < 0.18f ? 0 : v; }

    /// <summary>The paper itself: it can be drawn closer and moved about.</summary>
    internal partial class Sheet : Control
    {
        private const float Closest = 6;
        private static readonly Color Wanted = new("ff8a6a");
        private readonly ContentSet _content; private readonly WideLand _land; private readonly Chart _chart; private readonly LifeState _life; private readonly Vector2 _here; private readonly float? _yaw; private readonly Texture2D _picture;
        private float _zoom = 1; private Vector2 _shift; private bool _moved;
        public List<string> Names { get; } = [];
        /// <summary>Where something lies that this life hasn't found, as Pathfinding shows it. Points without a name.</summary>
        internal IReadOnlyList<(double X, double Z)> Unknown { get; init; } = [];
        /// <summary>Where the targets live that this life took from a bounty board.</summary>
        internal IReadOnlyList<(string Name, double X, double Z)> Hunts { get; init; } = [];
        /// <summary>The player's own home, if it is on this sheet.</summary>
        internal MapHome? Home { get; init; }
        private readonly List<Rect2> _taken = [];

        public Sheet(ContentSet content, WideLand land, Chart chart, LifeState life, Vector2 here, float? yaw)
        {
            _content = content; _land = land; _chart = chart; _life = life; _here = here; _yaw = yaw; ClipContents = true; MouseFilter = MouseFilterEnum.Stop; TextureFilter = TextureFilterEnum.Linear;
            _picture = ImageTexture.CreateFromImage(chart.Picture(life)); Resized += Begin;
        }

        /// <summary>It opens on what is known, with the player in sight.</summary>
        private void Begin()
        {
            if (_moved || Size.X < 10) return; _zoom = Whole ? 1 : 2.2f; _shift = Size / 2 - _here * Fit * _zoom; Keep();
        }
        private float Fit => Math.Min(Size.X / _chart.Wide, Size.Y / _chart.High);
        /// <summary>For a film: all of the paper at once, without the player.</summary>
        internal bool Whole { get; init; }
        /// <summary>What a Leyline Child senses of the land it is in.</summary>
        internal IReadOnlyList<((double X, double Z) From, (double X, double Z) To)> Leylines { get; init; } = [];
        /// <summary>Where the player stands on the paper.</summary>
        internal Vector2 Me => Place(_here);
        private Vector2 Place(Vector2 p) => p * Fit * _zoom + _shift;
        public void Pan(Vector2 by) { _moved = true; _shift += by; Keep(); }
        public void Zoom(float by, Vector2 at) { _moved = true; var next = Math.Clamp(_zoom * by, 1, Closest); _shift = at - (at - _shift) * (next / _zoom); _zoom = next; Keep(); }
        /// <summary>The paper never leaves the table.</summary>
        private void Keep()
        {
            var full = new Vector2(_chart.Wide, _chart.High) * Fit * _zoom; for (var i = 0; i < 2; i++) _shift[i] = full[i] <= Size[i] ? (Size[i] - full[i]) / 2 : Math.Clamp(_shift[i], Size[i] - full[i], 0); QueueRedraw();
        }

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } up) Zoom(1.18f, up.Position); else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } down) Zoom(1 / 1.18f, down.Position);
            else if (e is InputEventMouseMotion { ButtonMask: MouseButtonMask.Left } drag) Pan(drag.Relative);
        }

        public override void _Draw()
        {
            Names.Clear(); _taken.Clear(); var map = _chart.Map; var paper = new Rect2(_shift, new Vector2(_chart.Wide, _chart.High) * Fit * _zoom); DrawRect(new Rect2(Vector2.Zero, Size), new Color("0b101c")); DrawRect(paper, new Color("161d2e")); DrawTextureRect(_picture, paper, false);
            foreach (var river in _land.Earth.Rivers.Where(r => _chart.Holds(r[0].Z))) for (var i = 0; i + 1 < river.Count; i++) { var p = river[i]; var q = river[i + 1]; if (map.Knows(_life, _land.Earth.LandAt(p.X, p.Z))) DrawLine(Place(_chart.At(p.X, p.Z)), Place(_chart.At(q.X, q.Z)), new Color("4f8fc4"), 1.2f + _zoom * 0.4f); }
            foreach (var way in _land.Earth.Ways.Where(w => _chart.Holds(w.Line[0].Z))) for (var i = 0; i + 1 < way.Line.Count; i++) if (map.Shows(_life, way, i)) DrawLine(Place(_chart.At(way.Line[i].X, way.Line[i].Z)), Place(_chart.At(way.Line[i + 1].X, way.Line[i + 1].Z)), new Color("f0d9a0") with { A = way.Road ? 0.95f : 0.6f }, way.Road ? 2.2f : 1.3f);
            foreach (var (from, to) in Leylines) DrawDashedLine(Place(_chart.At(from.X, from.Z)), Place(_chart.At(to.X, to.Z)), new Color("9fe6ff") with { A = 0.85f }, 2, 7);
            var marks = map.Marks(_life).Where(m => _chart.Holds(m.Z)).ToList(); foreach (var m in marks) Sign(m.Kind, Place(_chart.At(m.X, m.Z))); if (Home is { } own) House(Place(_chart.At(own.X, own.Z)), own.Ruin);
            foreach (var (x, z) in Unknown) { var at = Place(_chart.At(x, z)); DrawCircle(at, 6, new Color("0b0f1a")); DrawArc(at, 6, 0, Mathf.Tau, 20, Hud.Ink, 1.6f, true); DrawCircle(at, 2, Hud.Ink); }
            foreach (var (_, x, z) in Hunts) { var at = Place(_chart.At(x, z)); DrawArc(at, 7, 0, Mathf.Tau, 24, new Color("0b0f1a"), 5, true); DrawArc(at, 7, 0, Mathf.Tau, 24, Wanted, 2.2f, true); DrawLine(at - new Vector2(4, 4), at + new Vector2(4, 4), Wanted, 2, true); DrawLine(at - new Vector2(4, -4), at + new Vector2(4, -4), Wanted, 2, true); }
            // The player last, so that nothing hides them, but their arrow keeps its room from the names.
            var me = Place(_here); if (_yaw is not null) _taken.Add(new Rect2(me - Vector2.One * 9, Vector2.One * 18));
            if (Home is { } mine) _taken.Add(new Rect2(Place(_chart.At(mine.X, mine.Z)) - Vector2.One * 10, Vector2.One * 20));
            void HomeName() { if (Home is { } at) Label(Ui.Word(_content, at.Ruin ? "map.home_left" : "map.home"), Place(_chart.At(at.X, at.Z)) + new Vector2(0, -13), 15, at.Ruin ? Hud.Dim : new Color("ffb36b"), true); }
            var named = marks.Count(m => m.Kind == MarkKind.Town); if (named == 0) HomeName();
            foreach (var m in marks.OrderBy(m => m.Kind == MarkKind.Town ? 0 : 1)) { Label(Areas.PlaceName(_content, m.Id), Place(_chart.At(m.X, m.Z)) + new Vector2(0, -11), m.Kind == MarkKind.Town ? 16 : 13, m.Kind == MarkKind.Town ? Hud.Gold : Hud.Ink, true); if (--named == 0) HomeName(); }   // the towns first, then the home, then the rest
            foreach (var (name, x, z) in Hunts) Label(name, Place(_chart.At(x, z)) + new Vector2(0, -12), 13, Wanted, true);
            foreach (var s in map.Signs(_life).Where(s => _chart.Holds(s.From.Z)))
            {
                var way = new Vector2((float)s.East, (float)s.South); var from = Place(_chart.At(s.From.X, s.From.Z)); var a = from + way * 16; var b = from + way * 74; DrawLine(a, b, Hud.Gold with { A = 0.8f }, 1.5f); DrawColoredPolygon([b + way * 9, b + way.Orthogonal() * 4.5f, b - way.Orthogonal() * 4.5f], Hud.Gold);
                Label($"{Areas.PlaceName(_content, s.To)}, {Ui.Word(_content, "map.minutes", Math.Max(1, Math.Round(s.Minutes)))}", b + way * 14 + new Vector2(0, way.Y > 0.3f ? 14 : -4), 13, Hud.Gold, true);
            }
            foreach (var (land, at) in _chart.Middles) if (map.Knows(_life, land) && land != LandSet.Wellspring) Label(Areas.NameOf(_content, land), Place(at), 22, Colors.White with { A = 0.6f }, false);
            // Yaw 0 looks along +Z, which is down on the paper.
            if (_yaw is { } yaw) { var look = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw)); var side = look.Orthogonal(); Vector2[] arrow = [me + look * 13, me - look * 8 + side * 8, me - look * 4, me - look * 8 - side * 8]; DrawColoredPolygon(arrow, new Color("ff6a5a")); DrawPolyline([.. arrow, arrow[0]], Colors.White, 1.5f, true); }
            var rose = new Vector2(34, 46); DrawLine(rose + new Vector2(0, 22), rose - new Vector2(0, 10), Hud.Ink, 2); DrawColoredPolygon([rose - new Vector2(0, 20), rose + new Vector2(6, -8), rose + new Vector2(-6, -8)], Hud.Ink); var n = Ui.Word(_content, "compass.n"); DrawString(Hud.Strong, rose + new Vector2(-6, -24), n, HorizontalAlignment.Left, -1, 15, Hud.Ink);
            DrawRect(new Rect2(Vector2.Zero, Size), new Color("26304c"), false, 2);
        }

        /// <summary>A little house: warm while the ground is the player's, gray once it no longer is.</summary>
        private void House(Vector2 at, bool ruin)
        {
            Vector2[] Of(float s) => [at + new Vector2(0, -8) * s, at + new Vector2(8, -1) * s, at + new Vector2(5.5f, -1) * s, at + new Vector2(5.5f, 7) * s, at + new Vector2(-5.5f, 7) * s, at + new Vector2(-5.5f, -1) * s, at + new Vector2(-8, -1) * s];
            DrawColoredPolygon(Of(1.35f), new Color("0b0f1a")); DrawColoredPolygon(Of(1), ruin ? new Color("8b93a8") : new Color("ffb36b"));
        }

        private void Sign(MarkKind kind, Vector2 at)
        {
            var ink = new Color("0b0f1a");
            switch (kind)
            {
                case MarkKind.Town: DrawRect(new Rect2(at - new Vector2(6, 6), new Vector2(12, 12)), ink); DrawRect(new Rect2(at - new Vector2(4.5f, 4.5f), new Vector2(9, 9)), Hud.Gold); break;
                case MarkKind.Dungeon: DrawColoredPolygon([at + new Vector2(0, 7), at + new Vector2(-7, -6), at + new Vector2(7, -6)], ink); DrawColoredPolygon([at + new Vector2(0, 4), at + new Vector2(-4.5f, -4.5f), at + new Vector2(4.5f, -4.5f)], new Color("c78bff")); break;
                case MarkKind.Wellspring: DrawCircle(at, 8, ink); DrawCircle(at, 6, new Color("9fe6ff")); DrawCircle(at, 3, Colors.White); break;
                case MarkKind.Outpost: DrawColoredPolygon([at + new Vector2(0, -7), at + new Vector2(7, 0), at + new Vector2(0, 7), at + new Vector2(-7, 0)], ink); DrawColoredPolygon([at + new Vector2(0, -5), at + new Vector2(5, 0), at + new Vector2(0, 5), at + new Vector2(-5, 0)], new Color("9ad05a")); break;
                default: DrawCircle(at, 4.5f, ink); DrawCircle(at, 3, Hud.Ink); break;
            }
        }

        /// <summary>A name goes where no other stands. One that finds no room has to wait until the map is drawn closer.</summary>
        private void Label(string text, Vector2 at, int size, Color color, bool moves)
        {
            var font = size > 14 ? Hud.Title : Hud.Strong; var room = font.GetStringSize(text, HorizontalAlignment.Left, -1, size);
            foreach (var by in moves ? (Vector2[])[Vector2.Zero, new(0, 26), new(room.X / 2 + 12, 13), new(-room.X / 2 - 12, 13), new(0, -16), new(0, 42)] : [Vector2.Zero, new(0, 40), new(0, -40)])
            {
                var spot = at + by - new Vector2(room.X / 2, 0); var box = new Rect2(spot - new Vector2(2, size * 0.85f), new Vector2(room.X + 4, size * 1.1f)); if (box.Position.X < 4 || box.End.X > Size.X - 4 || box.Position.Y < 4 || box.End.Y > Size.Y - 4 || _taken.Exists(t => t.Intersects(box))) continue;
                _taken.Add(box); DrawStringOutline(font, spot, text, HorizontalAlignment.Left, -1, size, 5, new Color("0b0f1a") with { A = 0.85f * color.A }); DrawString(font, spot, text, HorizontalAlignment.Left, -1, size, color); Names.Add(text); return;
            }
        }
    }
}

/// <summary>A strip at the top of the screen: which way the camera looks. The needle in the middle is straight ahead.</summary>
public partial class Compass : Control
{
    private const float Reach = 1.15f;   // to each side, in radians
    private static readonly string[] Points = ["n", "ne", "e", "se", "s", "sw", "w", "nw"];
    private readonly string[] _words = new string[8];
    private float _way = float.NaN;
    /// <summary>What stands in the middle, for the tests.</summary>
    internal string Ahead => Points[Mathf.PosMod(Mathf.RoundToInt(_way / (Mathf.Tau / 8)), 8)];

    public Compass Setup(ContentSet content) { for (var i = 0; i < 8; i++) _words[i] = Ui.Word(content, $"compass.{Points[i]}"); MouseFilter = MouseFilterEnum.Ignore; return this; }

    /// <param name="forward">Where the camera looks. East is +X and north is -Z.</param>
    public void Look(Vector3 forward) { var way = Mathf.Atan2(forward.X, -forward.Z); if (Math.Abs(Mathf.AngleDifference(_way, way)) < 0.004f) return; _way = way; QueueRedraw(); }

    public override void _Draw()
    {
        if (float.IsNaN(_way)) return; var half = Size.X / 2; var line = Hud.Ink with { A = 0.35f }; DrawLine(new Vector2(0, Size.Y - 1), new Vector2(Size.X, Size.Y - 1), line, 1);
        for (var i = 0; i < 24; i++)
        {
            var off = Mathf.AngleDifference(_way, i * Mathf.Tau / 24); if (Math.Abs(off) > Reach) continue; var x = half + off / Reach * half; var fade = 1 - MathF.Pow(Math.Abs(off) / Reach, 3);
            if (i % 3 != 0) { DrawLine(new Vector2(x, Size.Y - 6), new Vector2(x, Size.Y - 1), Hud.Ink with { A = 0.5f * fade }, 1); continue; }
            var word = _words[i / 3]; var size = i % 6 == 0 ? 15 : 11; var wide = Hud.Strong.GetStringSize(word, HorizontalAlignment.Left, -1, size).X; DrawStringOutline(Hud.Strong, new Vector2(x - wide / 2, Size.Y - 4), word, HorizontalAlignment.Left, -1, size, 4, Colors.Black with { A = 0.6f * fade }); DrawString(Hud.Strong, new Vector2(x - wide / 2, Size.Y - 4), word, HorizontalAlignment.Left, -1, size, (i == 0 ? Hud.Gold : Hud.Ink) with { A = fade });
        }
        DrawColoredPolygon([new Vector2(half - 4, Size.Y), new Vector2(half + 4, Size.Y), new Vector2(half, Size.Y + 5)], Hud.Gold);
    }
}
