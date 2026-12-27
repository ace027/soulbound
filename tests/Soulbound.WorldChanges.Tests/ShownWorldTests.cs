using Soulbound.WorldChanges;

namespace Soulbound.WorldChanges.Tests;

/// <summary>Plays a program that draws the world, right or wrong in one way.</summary>
public class ShownWorldTests
{
    private static readonly World End = ChangeList.Make(Scenario.WorstCase, 10).Play();

    private static ShownWorld Show(Action<ShownWorld>? extra = null, int skipPiece = -1, int movePiece = -1, bool skipChunk = false, bool oldChunk = false, bool look = true, int oldCharacter = -1)
    {
        var shown = new ShownWorld(End);
        for (int id = 0; id < End.Pieces.Length; id++)
        {
            var p = End.Pieces[id];
            if (p.State == PieceState.Empty || id == skipPiece) continue;
            var at = p.Transform;
            if (id == movePiece) at.M41 += 0.05f;
            shown.Piece(id, p.Kind, p.State == PieceState.Rubble, at);
        }
        var chunks = new HashSet<ChunkKey>();
        var ground = new Ground();
        foreach (var u in ChangeList.Make(Scenario.WorstCase, 10).Updates)
            foreach (var g in u.Ground) ground.Apply(g, chunks);
        var samples = new sbyte[GroundMesher.CopySize];
        var crater = ChangeList.Make(Scenario.WorstCase, 10).Updates.SelectMany(u => u.Ground).Last(g => g.Kind == GroundKind.Crater);
        var dug = new ChunkKey(crater.X / Ground.Spacing >> 4, 0, crater.Z / Ground.Spacing >> 4);
        foreach (var key in chunks.Where(k => !skipChunk || k != dug))
        {
            End.Ground.CopySamples(key, samples);
            if (oldChunk) samples[2000]++;
            oldChunk = false;
            shown.Chunk(key, samples);
        }
        if (look) shown.Look(End.Ground.Look);
        for (int i = 0; i < End.Characters.Length; i++)
            shown.Character(i, i == oldCharacter ? CharacterStats.Start(i, World.Players) : End.Characters[i]);
        extra?.Invoke(shown);
        return shown;
    }

    [Fact]
    public void TheRightWorldPasses() => Assert.Empty(Show().Problems());

    [Fact]
    public void AMissingPieceIsFound() => Assert.StartsWith("Piece 77 is missing", Assert.Single(Show(skipPiece: 77).Problems()));

    [Fact]
    public void AMovedPieceIsFound() => Assert.StartsWith("Piece 77 is", Assert.Single(Show(movePiece: 77).Problems()));

    [Fact]
    public void APieceTooManyIsFound() =>
        Assert.Contains("drawn twice", Assert.Single(Show(s => s.Piece(3, End.Pieces[3].Kind, false, End.Pieces[3].Transform)).Problems()));

    [Fact]
    public void MissingAndOldGroundIsFound()
    {
        Assert.EndsWith("is missing.", Assert.Single(Show(skipChunk: true).Problems()));
        Assert.EndsWith("shows old ground.", Assert.Single(Show(oldChunk: true).Problems()));
    }

    [Fact]
    public void AMissingLookMapIsFound() => Assert.StartsWith("The look map", Assert.Single(Show(look: false).Problems()));

    [Fact]
    public void AnOldCharacterIsFound() => Assert.StartsWith("Character 9 shows", Assert.Single(Show(oldCharacter: 9).Problems()));

    [Fact]
    public void ALongListIsCutShort()
    {
        var problems = new ShownWorld(End).Problems();
        Assert.Equal(21, problems.Count);
        Assert.StartsWith("And ", problems[^1]);
    }
}
