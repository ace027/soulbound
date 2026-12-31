using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Soulbound.Rules;

namespace Soulbound.Game;

/// <summary>
/// The puzzles in the side rooms: what they look like and what the player does with them. <see cref="PuzzleTry"/> knows whether it was right.
/// Each stone carries a shape of its own, and the far wall shows the shapes in their order, from the lowest to the highest. A plate that bore a step sinks and shines. So nothing depends on telling colors apart, and nothing has to be read.
/// </summary>
public sealed partial class Den
{
    private sealed class Riddle { public required PuzzleTry Try { get; set; } public required Node3D Lid { get; init; } public required Vector3 Chest { get; init; } public readonly List<MeshInstance3D> Pieces = [], Signs = []; public readonly List<OmniLight3D> Lights = []; public float Lift, Wrong; public int Shown = -1; }

    private readonly List<Riddle> _riddles = [];
    private ShaderMaterial? _asleep, _awake, _wrong, _sign;

    /// <summary>What the tests look at.</summary>
    public PuzzleTry? TryIn(int room) => _riddles.Find(r => r.Try.Puzzle.Room.Number == room)?.Try;

    private void DressPuzzles()
    {
        if (Plan.Puzzles.Count == 0) return; ShaderMaterial Glow(Color color, float glow) => Look.Of("toon", ("base_color", color), ("glow", glow)); _asleep = Glow(Stone.Lightened(0.22f), 0.12f); _awake = Glow(new Color("ffe9b0"), 1.9f); _wrong = Glow(new Color("4a4458"), 0); _sign = Glow(new Color("e8e2f4"), 0.55f);
        foreach (var p in Plan.Puzzles)
        {
            var down = p.Room.Down; var seat = At(p.Chest.X, p.Chest.Z, down); var way = new Vector3((float)p.VX, 0, (float)p.VZ); var right = way.Cross(Vector3.Up); var chest = _world.Masonry.Raise(this, "chest").Node; chest.GlobalPosition = seat; chest.Rotation = new Vector3(0, Mathf.Atan2(way.X, way.Z) + Mathf.Pi, 0);
            var lid = new Node3D { Position = new Vector3(0, 0.5f, -0.38f) }; chest.AddChild(lid); foreach (var name in new[] { "chest_lid", "jewel" }) ((Node3D)chest.FindChild(name + "*", true, false)).Reparent(lid);
            var taken = Emptied(p, _world.Age); var riddle = new Riddle { Try = new PuzzleTry(p, taken), Lid = lid, Chest = seat, Lift = taken ? 1 : 0 }; _riddles.Add(riddle);
            if (p.Kind == PuzzleKind.Plates) { foreach (var (x, z) in p.Spots) riddle.Pieces.Add(Piece(new BoxMesh { Size = new Vector3((float)p.Size * 0.9f, 0.1f, (float)p.Size * 0.9f) }, At(x, z, down, 0.02f))); }
            else
            {
                for (var i = 0; i < p.Spots.Count; i++)
                {
                    var foot = At(p.Spots[i].X, p.Spots[i].Z, down); var post = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.26f, BottomRadius = 0.36f, Height = 0.9f, RadialSegments = 8, Rings = 1 }, MaterialOverride = Look.Plain(Stone.Lightened(0.1f)) }; AddChild(post); post.GlobalPosition = foot + Vector3.Up * 0.45f;
                    var body = new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.36f, Height = 1.5f } }; _solid.AddChild(body); body.GlobalPosition = foot + Vector3.Up * 0.75f; riddle.Pieces.Add(Piece(Shape(i, 0.46f), foot + Vector3.Up * 1.22f));
                    var light = new OmniLight3D { LightColor = new Color("ffe9b0"), OmniRange = 4, LightEnergy = 0 }; AddChild(light); light.GlobalPosition = foot + Vector3.Up * 1.6f; riddle.Lights.Add(light);
                }
                // The order, on the wall behind the chest: a row that rises from the first to the last.
                var wall = At(p.Room.X, p.Room.Z, down) + way * ((float)(p.VX != 0 ? p.Room.Wide : p.Room.Deep) / 2 - 0.12f); for (var i = 0; i < p.Order.Count; i++)
                {
                    var at = wall + right * ((i - (p.Order.Count - 1) / 2f) * 1.25f) + Vector3.Up * (1.75f + i * 0.32f); riddle.Signs.Add(Piece(Shape(p.Order[i], 0.42f), at)); var step = Piece(new BoxMesh { Size = right.Abs() * 0.9f + way.Abs() * 0.2f + Vector3.Up * 0.1f }, at + Vector3.Down * 0.42f); step.MaterialOverride = Look.Plain(Stone.Lightened(0.3f));
                }
            }
            Show(riddle);
        }
    }

    private MeshInstance3D Piece(Mesh mesh, Vector3 at) { var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = _asleep, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(m); m.GlobalPosition = at; return m; }

    /// <summary>A shape for each stone that nobody mistakes for another, from every side: a cube, a ball, a spike, a disc and a ring.</summary>
    private static Mesh Shape(int stone, float size) => stone switch
    {
        0 => new BoxMesh { Size = Vector3.One * size }, 1 => new SphereMesh { Radius = size * 0.6f, Height = size * 1.2f, RadialSegments = 14, Rings = 8 }, 2 => new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.55f, Height = size * 1.4f, RadialSegments = 4, Rings = 1 },
        3 => new CylinderMesh { TopRadius = size * 0.75f, BottomRadius = size * 0.75f, Height = size * 0.28f, RadialSegments = 16, Rings = 1 }, _ => new TorusMesh { InnerRadius = size * 0.4f, OuterRadius = size * 0.75f, Rings = 16, RingSegments = 8 },
    };

    private void Show(Riddle r)
    {
        var p = r.Try.Puzzle; var wrong = r.Wrong > 0; r.Shown = wrong ? -1 : r.Try.Lit.Count; for (var i = 0; i < r.Pieces.Count; i++)
        {
            var lit = r.Try.Lit.Contains(i); r.Pieces[i].MaterialOverride = wrong ? _wrong : lit ? _awake : _asleep; if (p.Kind == PuzzleKind.Plates) r.Pieces[i].Position = r.Pieces[i].Position with { Y = -(float)p.Room.Down + (lit ? -0.035f : 0.02f) }; else r.Lights[i].LightEnergy = lit ? 0.9f : 0;
        }
        for (var i = 0; i < r.Signs.Count; i++) r.Signs[i].MaterialOverride = i < r.Try.Lit.Count ? _awake : _sign;
    }

    private void Came(Riddle r, PuzzleStep step, Vector3 at)
    {
        if (step == PuzzleStep.Nothing) return; if (step == PuzzleStep.Over) { r.Wrong = 0.5f; _effects.Ring(at, 0.8f, new Color("8a82a6"), 0.3f, 0); } else { r.Wrong = 0; _effects.Ring(at, 0.8f, new Color("ffe9b0"), 0.3f); } if (step == PuzzleStep.Solved) { _effects.Ring(r.Chest + Vector3.Up * 0.8f, 2.4f, new Color("ffd25a"), 0.8f); _effects.Sparks(r.Chest + Vector3.Up * 0.8f, Vector3.Up, new Color("ffe9b0"), 30, 5); } Show(r);
    }

    private bool Emptied(DenPuzzle p, double age) => Told is { } told ? told.Emptied(Plan.Puzzles.ToList().IndexOf(p)) : State.Taken(p.Room.Number, age);

    private (string Word, Action Use)? OfferPuzzle(Vector3 p, Action<string> found, Action<Played.Delving, string>? ask)
    {
        foreach (var r in _riddles)
        {
            var riddle = r.Try.Puzzle; var room = riddle.Room.Number; if (Room(p) != room) continue; if (p.DistanceTo(r.Chest) < 1.9f && !Emptied(riddle, _world.Age)) return r.Try.Solved ? ("open_chest", ask is not null ? () => ask(Played.Delving.Riddle, string.Join(',', r.Try.Lit.Prepend(Plan.Puzzles.ToList().IndexOf(riddle)))) : () => { if (State.Take(room, _world.Age)) found("puzzle"); _effects.Ring(r.Chest + Vector3.Up * 0.8f, 1.4f, new Color("ffd25a"), 0.6f); }) : ("puzzle.shut", () => { });
            if (r.Try.Solved || riddle.Kind != PuzzleKind.Stones) return null; for (var i = 0; i < riddle.Spots.Count; i++) { var foot = At(riddle.Spots[i].X, riddle.Spots[i].Z, riddle.Room.Down); if (p.DistanceTo(foot) > 1.3f || r.Try.Lit.Contains(i)) continue; var stone = i; return ("puzzle.touch", () => Came(r, r.Try.Touch(stone), foot + Vector3.Up * 1.22f)); }
        }
        return null;
    }

    /// <summary>Only the player's steps count, not those of whoever follows. The day after, it can be solved again.</summary>
    private void StepPuzzles(float dt, double age, Vector3 player)
    {
        foreach (var r in _riddles)
        {
            var p = r.Try.Puzzle; var room = p.Room.Number; var here = Room(player) == room; var taken = Emptied(p, age); if (r.Lift >= 1 && !taken && !here) { r.Try = new PuzzleTry(p); r.Shown = -1; }
            if (here && p.Kind == PuzzleKind.Plates) { var (x, z) = Spot(player); Came(r, r.Try.Walk(x, z, player.Y - (GlobalPosition.Y - (float)p.Room.Down) < 0.25f), player + Vector3.Up * 0.1f); }
            if (r.Wrong > 0) r.Wrong -= dt; if (r.Wrong <= 0 && r.Shown != r.Try.Lit.Count) Show(r); var open = taken ? 1f : 0; if (r.Lift != open) r.Lift = Mathf.MoveToward(r.Lift, open, dt * 1.6f); r.Lid.Rotation = new Vector3(-1.75f * Mathf.SmoothStep(0, 1, r.Lift), 0, 0);
        }
    }
}
