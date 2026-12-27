using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.WorldChanges;

namespace Soulbound.StressTest.Changing;

/// <summary>
/// Draws every building piece. The graphics card holds one table with where each piece is, and a change rewrites only its row.
/// Each frame, the processor lists the pieces in view by model and distance, so a change never creates or resizes anything.
/// </summary>
public sealed partial class PieceField : Node3D
{
    /// <summary>Pieces that stand near each other, skipped or drawn together.</summary>
    public sealed class Cell
    {
        public required int[] Ids { get; init; }
        /// <summary>Holds every piece here, whole or fallen, with its full model.</summary>
        public Vector3 Low, High;
        public Vector3 Middle => (Low + High) / 2;
        public float Reach => (High - Low).Length() / 2;
    }

    private const int CellSize = 8, Kinds = (int)PieceKind.Thicket + 1, Models = Kinds * 2, Absent = 255;
    /// <summary>The town is up to 10 m high and the sun stands at 48 degrees, so shadows reach this far.</summary>
    private const float ShadowReach = 10;
    /// <summary>The sun's shadows end at 120 m, so pieces further away cast none.</summary>
    private const float ShadowEnd = 125;
    /// <summary>In view: near, middle, far, and too far for shadows. Then out of view but casting shadows: near, middle and far.</summary>
    private const int Bands = 7, FirstUnseen = 4;

    private GpuTable _table = null!;
    private DrawList _list = null!;
    private readonly DrawList.Group[] _groups = new DrawList.Group[Models * Bands];
    private Vector4[] _rows = [];
    private byte[] _model = [];
    private bool _changed;
    /// <summary>The cells of each town, then one for each raised piece, and which cell each piece is in.</summary>
    private sealed record Layout(Cell[] Cells, int[] CellOf, int FirstRaised);

    private readonly Dictionary<TownSize, Layout> _layouts = [];
    private Layout _layout = new([], [], 0);

    public Cell[] Cells => _layout.Cells;
    /// <summary>Pieces in view last frame.</summary>
    public int Shown { get; private set; }

    public void Build(RenderingDevice rd, Texture2D detail)
    {
        // The larger town has at least as many of every kind.
        var large = new Town(TownSize.Large);
        int most = large.Pieces.Count + World.RaisedPieces, height = (most + DrawList.Width - 1) / DrawList.Width;
        _rows = new Vector4[height * DrawList.Width];
        _model = new byte[most];
        _table = new GpuTable(rd, RenderingDevice.DataFormat.R32G32B32A32Sfloat, DrawList.Width, height);
        _list = new DrawList(rd, most);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/piece.gdshader") };
        material.SetShaderParameter("piece_tex", _table.Texture);
        material.SetShaderParameter("list_tex", _list.Texture);
        material.SetShaderParameter("detail_tex", detail);
        foreach (var size in Enum.GetValues<TownSize>()) _layouts[size] = Arrange(new Town(size));
        var counts = large.Pieces.CountBy(p => p.Kind).ToDictionary();
        for (int model = 0; model < Models; model++)
        {
            var (kind, state) = Look(model);
            var meshes = Enumerable.Range(0, PieceModels.Levels).Select(l => Meshes.Build(PieceModels.Of(kind, state, l))).ToArray();
            int capacity = counts.TryGetValue(kind, out int count) ? count : World.RaisedPieces;
            for (int band = 0; band < Bands; band++)
                _groups[model * Bands + band] = _list.Add(this, meshes[Math.Min(band % FirstUnseen, 2)], material, capacity, band switch
                {
                    3 => GeometryInstance3D.ShadowCastingSetting.Off,
                    >= FirstUnseen => GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
                    _ => GeometryInstance3D.ShadowCastingSetting.On,
                });
        }
    }

    public override void _ExitTree()
    {
        _table.Dispose();
        _list.Dispose();
    }

    private static (PieceKind Kind, PieceState State) Look(int model) => ((PieceKind)(model / 2), model % 2 == 0 ? PieceState.Whole : PieceState.Rubble);

    /// <summary>Which model a piece is drawn with now, or null if its place is empty.</summary>
    public (PieceKind Kind, PieceState State)? ModelOf(int id) => _model[id] == Absent ? null : Look(_model[id]);

    public Transform3D Place(int id) => new(new Basis(Vector3.Up, Turn(_rows[id].W) * MathF.PI / 2), Metres(_rows[id]));

    private static Vector3 Metres(Vector4 row) => new Vector3(row.X, row.Y, row.Z) / 100;
    private static int Turn(float packed) => (int)packed >> 16;

    /// <summary>Starts again with this world, or shows it all at once to a player who arrives.</summary>
    public void Show(World world)
    {
        Array.Clear(_rows);
        Array.Fill(_model, (byte)Absent);
        _layout = _layouts[world.Town.Size];
        for (int id = 0; id < world.Pieces.Length; id++) Set(id, world.Pieces[id]);
    }

    /// <summary>The battlefield without a town, for the arrival test.</summary>
    public void ShowNothing()
    {
        Array.Clear(_rows);
        Array.Fill(_model, (byte)Absent);
        _layout = new Layout([], [], 0);
        _changed = true;
    }

    private static Layout Arrange(Town town)
    {
        var byPlace = new Dictionary<(int, int), List<int>>();
        for (int id = 0; id < town.Pieces.Count; id++)
        {
            var p = town.Pieces[id].Position;
            var key = ((int)MathF.Floor(p.X / CellSize), (int)MathF.Floor(p.Z / CellSize));
            if (!byPlace.TryGetValue(key, out var ids)) byPlace[key] = ids = [];
            ids.Add(id);
        }
        var cells = new Cell[byPlace.Count + World.RaisedPieces];
        var cellOf = new int[town.Pieces.Count + World.RaisedPieces];
        int next = 0;
        foreach (var ids in byPlace.Values)
        {
            var places = ids.Select(id => Meshes.ToGodot(town.Pieces[id].Position)).ToArray();
            // A model reaches 1.4 m sideways and 2.5 m up, and a fallen piece lies up to 0.6 m aside.
            cells[next] = new Cell
            {
                Ids = [.. ids],
                Low = places.Aggregate((a, b) => a.Min(b)) * new Vector3(1, 0, 1) - new Vector3(2, 0.2f, 2),
                High = places.Aggregate((a, b) => a.Max(b)) + new Vector3(2, 2.6f, 2),
            };
            foreach (int id in ids) cellOf[id] = next;
            next++;
        }
        for (int i = 0; i < World.RaisedPieces; i++)
        {
            cells[next + i] = new Cell { Ids = [town.Pieces.Count + i] };
            cellOf[town.Pieces.Count + i] = next + i;
        }
        return new Layout(cells, cellOf, next);
    }

    /// <returns>The number of the cell the piece is in.</returns>
    public int Set(int id, in Piece p)
    {
        _rows[id] = new Vector4(p.X, p.Y, p.Z, (int)p.Kind | (int)p.State << 8 | p.Turn << 16);
        _model[id] = p.State == PieceState.Empty ? (byte)Absent : (byte)((int)p.Kind * 2 + (p.State == PieceState.Rubble ? 1 : 0));
        _changed = true;
        int cell = _layout.CellOf[id];
        if (cell >= _layout.FirstRaised && p.State != PieceState.Empty)
        {
            // Raised walls can appear anywhere. A thicket's stems lean out furthest.
            var at = Meshes.ToGodot(p.Position);
            Cells[cell].Low = at - new Vector3(2, 0.6f, 2);
            Cells[cell].High = at + new Vector3(2, 3.3f, 2);
        }
        return cell;
    }

    private static int BandAt(float distance) => distance < ShadowEnd ? PieceModels.LevelAt(distance) : 3;

    public void Advance(in View view)
    {
        if (_changed) _table.Send<Vector4>(_rows);
        _changed = false;
        _list.Empty();
        Shown = 0;
        Span<Vector3> low = stackalloc Vector3[Bands], high = stackalloc Vector3[Bands];
        low.Fill(new Vector3(1e9f, 1e9f, 1e9f));
        high.Fill(-low[0]);
        foreach (var cell in Cells)
        {
            float reach = cell.Reach, outside = view.Outside(cell.Middle) - reach;
            if (outside > ShadowReach) continue;
            int hidden = outside > 0 ? FirstUnseen : 0;
            float distance = cell.Middle.DistanceTo(view.Eye);
            int nearest = BandAt(distance - reach), furthest = BandAt(distance + reach);
            for (int band = nearest; band <= furthest; band++)
            {
                if (hidden + band >= Bands) break;
                low[hidden + band] = low[hidden + band].Min(cell.Low);
                high[hidden + band] = high[hidden + band].Max(cell.High);
            }
            int before = Shown;
            foreach (int id in cell.Ids)
            {
                int model = _model[id];
                if (model == Absent) continue;
                int band = nearest == furthest ? nearest : BandAt(Metres(_rows[id]).DistanceTo(view.Eye));
                if (hidden + band >= Bands) continue;
                _groups[model * Bands + hidden + band].Add(id);
                Shown++;
            }
            if (hidden > 0) Shown = before;
        }
        for (int i = 0; i < _groups.Length; i++) _groups[i].Reach(low[i % Bands], high[i % Bands]);
        _list.Send();
    }

    /// <summary>Reads the table back from the graphics card, so the check sees what is really drawn.</summary>
    public void Report(ShownWorld shown)
    {
        var rows = _table.Read<Vector4>();
        for (int id = 0; id < _model.Length; id++)
        {
            int packed = (int)rows[id].W;
            var state = (PieceState)(packed >> 8 & 255);
            if (state == PieceState.Empty) continue;
            var piece = new Piece((PieceKind)(packed & 255), state, (int)rows[id].X, (int)rows[id].Y, (int)rows[id].Z, (byte)(packed >> 16));
            shown.Piece(id, piece.Kind, state == PieceState.Rubble, piece.Transform);
        }
    }
}
