using System.Collections.Generic;
using Godot;

namespace Soulbound.StressTest;

/// <summary>
/// Builds all nameplates into a few meshes, laid out letter by letter as Label3D does.
/// Each letter also stores whose plate it is on and how high it floats.
/// </summary>
public sealed class PlateMesh
{
    private const float PixelSize = 0.006f;
    private const int OutlineSize = 6;

    private sealed class Sheet
    {
        public readonly List<Vector3> Verts = new();
        public readonly List<Vector2> Uvs = new(), Owners = new();
        public readonly List<int> Index = new();
    }

    private sealed record Plate(int Who, string Text, float Height, int Size, int Line, int Mark);

    private readonly List<Plate> _plates = new();

    /// <param name="line">The only line to draw, or -1 for all. The others still take up their room.</param>
    /// <param name="mark">Stored as each corner's Z, for a shader that shows only some of the letters.</param>
    public void Add(int who, string text, float height, int size, int line = -1, int mark = 0) =>
        _plates.Add(new Plate(who, text, height, size, line, mark));

    /// <summary>One mesh for each sheet of letters, outlines apart from fills.</summary>
    public List<(ArrayMesh Mesh, Rid Letters, bool Outline)> Build()
    {
        var sheets = new Dictionary<(Rid, bool), Sheet>();
        // The first pass draws every letter into the font's sheets, which may still move. The second uses them.
        foreach (var p in _plates) Lay(p, sheets);
        sheets.Clear();
        foreach (var p in _plates) Lay(p, sheets);

        var result = new List<(ArrayMesh, Rid, bool)>();
        foreach (var ((letters, outline), s) in sheets)
        {
            var a = new Godot.Collections.Array();
            a.Resize((int)Mesh.ArrayType.Max);
            a[(int)Mesh.ArrayType.Vertex] = s.Verts.ToArray();
            a[(int)Mesh.ArrayType.TexUV] = s.Uvs.ToArray();
            a[(int)Mesh.ArrayType.TexUV2] = s.Owners.ToArray();
            a[(int)Mesh.ArrayType.Index] = s.Index.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a);
            result.Add((mesh, letters, outline));
        }
        return result;
    }

    private static void Lay(Plate plate, Dictionary<(Rid, bool), Sheet> sheets)
    {
        var (who, text, height, size, only, mark) = plate;
        var ts = TextServerManager.GetPrimaryInterface();
        var font = ThemeDB.FallbackFont;
        var lines = new List<Rid>();
        float total = 0;
        foreach (string line in text.Split('\n'))
        {
            var shaped = ts.CreateShapedText();
            ts.ShapedTextAddString(shaped, line, font.GetRids(), size, font.GetOpentypeFeatures());
            lines.Add(shaped);
            total += ts.ShapedTextGetSize(shaped).Y * PixelSize;
        }
        float y = total / 2;
        for (int l = 0; l < lines.Count; l++)
        {
            var shaped = lines[l];
            float left = -(float)ts.ShapedTextGetWidth(shaped) * PixelSize / 2;
            y -= (float)ts.ShapedTextGetAscent(shaped) * PixelSize;
            var letters = ts.ShapedTextGetGlyphs(shaped);
            foreach (int outline in new[] { OutlineSize, 0 })
            {
                float x = left;
                foreach (var g in letters)
                {
                    var from = g["font_rid"].AsRid();
                    long index = g["index"].AsInt64();
                    float advance = g["advance"].AsSingle() * PixelSize * g["repeat"].AsInt32();
                    var key = new Vector2I(g["font_size"].AsInt32(), outline);
                    var sheet = index != 0 && from.IsValid ? ts.FontGetGlyphTextureRid(from, key, index) : default;
                    if (sheet.IsValid && (only < 0 || only == l))
                    {
                        var offset = (ts.FontGetGlyphOffset(from, key, index) + g["offset"].AsVector2()) * PixelSize;
                        var box = ts.FontGetGlyphSize(from, key, index) * PixelSize;
                        var uv = ts.FontGetGlyphUVRect(from, key, index);
                        var texture = ts.FontGetGlyphTextureSize(from, key, index);
                        if (!sheets.TryGetValue((sheet, outline > 0), out var to)) sheets[(sheet, outline > 0)] = to = new Sheet();
                        int start = to.Verts.Count;
                        for (int c = 0; c < 4; c++)
                        {
                            // Clockwise from the top left.
                            var corner = new Vector2(c is 1 or 2 ? 1 : 0, c >= 2 ? 1 : 0);
                            to.Verts.Add(new Vector3(x + offset.X + box.X * corner.X, y - offset.Y - box.Y * corner.Y, mark));
                            to.Uvs.Add((uv.Position + uv.Size * corner) / texture);
                            to.Owners.Add(new Vector2(who, height));
                        }
                        to.Index.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                    }
                    x += advance;
                }
            }
            y -= (float)ts.ShapedTextGetDescent(shaped) * PixelSize;
            ts.FreeRid(shaped);
        }
    }
}
