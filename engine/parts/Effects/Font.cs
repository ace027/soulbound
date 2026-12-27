using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using StbTrueTypeSharp;
using static StbTrueTypeSharp.StbTrueType;

namespace Soulbound.Engine.Effects;

/// <summary>One letter's square. Matches Letter in text.hlsli.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Letter
{
    /// <summary>Bottom left and top right corners, measured right and up from the text's origin.</summary>
    public Vector2 From, To;
    public Vector2 UvFrom, UvTo;
    /// <summary>Which nameplate it belongs to.</summary>
    public uint Owner;
    private readonly uint _pad0, _pad1, _pad2;
}

/// <summary>
/// Open Sans, as distances to each letter's edge instead of plain pixels. One small texture then stays sharp at every size
/// and also gives the outline. Letters outside the set it was made with show as a question mark in a diamond.
/// </summary>
internal sealed unsafe class Font
{
    /// <summary>Texels for one em, and texels from a letter's edge to where the distance ends.</summary>
    public const int Em = 48, Spread = 8;
    /// <summary>Letters sit on a grid this wide, so <see cref="Mips"/> sizes stay free of their neighbours.</summary>
    private const int Grid = 8;
    private const int Unknown = 0xFFFD;
    public const int Mips = 4, Width = 1024;

    /// <summary>A letter's square and width, in ems. Spaces have no square.</summary>
    private readonly record struct Shape(float Advance, Vector2 From, Vector2 To, Vector2 UvFrom, Vector2 UvTo);

    private readonly Dictionary<int, Shape> _shapes = [];
    private readonly float _ascent, _descent;

    public int Height { get; }
    /// <summary>One byte a texel: 128 on the edge, 255 deep inside.</summary>
    public byte[] Atlas { get; }

    /// <summary>Western and Central European letters, plus the marks that names and HUD lines use.</summary>
    public static IEnumerable<int> Everyday => Enumerable.Range(0x20, 0x5F).Concat(Enumerable.Range(0xA0, 0xE0)).Concat([0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026]);

    public Font(IEnumerable<int> characters)
    {
        using var file = typeof(Font).Assembly.GetManifestResourceStream("OpenSans-SemiBold.ttf") ?? throw new InvalidOperationException("The font is missing from the effects part.");
        var data = new byte[file.Length];
        file.ReadExactly(data);
        var info = CreateFont(data, 0) ?? throw new InvalidDataException("The font can't be read.");
        float unit = stbtt_ScaleForMappingEmToPixels(info, 1);
        int ascent, descent, gap;
        stbtt_GetFontVMetrics(info, &ascent, &descent, &gap);
        (_ascent, _descent) = (ascent * unit, -descent * unit);

        var drawn = new List<(int Character, int Glyph, int W, int H, int X, int Y, byte[] Pixels)>();
        foreach (int c in characters.Append(Unknown).Distinct())
        {
            int glyph = stbtt_FindGlyphIndex(info, c);
            if (glyph == 0) continue; // Not in this font.
            int w = 0, h = 0, x = 0, y = 0;
            byte* pixels = stbtt_GetGlyphSDF(info, unit * Em, glyph, Spread, 128, 127f / Spread, &w, &h, &x, &y);
            drawn.Add((c, glyph, w, h, x, y, pixels == null ? [] : new Span<byte>(pixels, w * h).ToArray()));
            if (pixels != null) stbtt_FreeSDF(pixels, null);
        }

        // Rows of letters, tallest first, so little space is lost.
        var places = new Dictionary<int, (int X, int Y)>();
        int left = 0, top = 0, row = 0;
        foreach (var d in drawn.Where(d => d.Pixels.Length > 0).OrderByDescending(d => d.H).ThenBy(d => d.Character))
        {
            int w = Up(d.W), h = Up(d.H);
            if (left + w > Width) { left = 0; top += row; row = 0; }
            places[d.Character] = (left, top);
            left += w;
            row = Math.Max(row, h);
        }
        Height = (int)BitOperations.RoundUpToPowerOf2((uint)(top + row));
        Atlas = new byte[Width * Height];
        foreach (var d in drawn)
        {
            int advance, bearing;
            stbtt_GetGlyphHMetrics(info, d.Glyph, &advance, &bearing);
            if (!places.TryGetValue(d.Character, out var at)) { _shapes[d.Character] = new Shape(advance * unit, default, default, default, default); continue; }
            for (int y = 0; y < d.H; y++) d.Pixels.AsSpan(y * d.W, d.W).CopyTo(Atlas.AsSpan((at.Y + y) * Width + at.X));
            // The font counts rows downwards. Letters are placed upwards, so the bottom row's place comes first.
            var size = new Vector2(Width, Height);
            _shapes[d.Character] = new Shape(advance * unit, new Vector2(d.X, -(d.Y + d.H)) / Em, new Vector2(d.X + d.W, -d.Y) / Em,
                new Vector2(at.X, at.Y + d.H) / size, new Vector2(at.X + d.W, at.Y) / size);
        }
        static int Up(int v) => (v + Grid - 1) & -Grid;
    }

    /// <summary>Adds the letters of a text that may have several lines.</summary>
    /// <param name="size">Pixels for one em. Widths and line heights are rounded to whole pixels, as Godot does.</param>
    /// <param name="pixel">Length of one pixel: metres on a nameplate, 1 on the HUD.</param>
    /// <param name="lineGap">Extra pixels between lines.</param>
    /// <param name="centered">Puts the origin in the middle of the text and centers each line. Otherwise it is the top left corner.</param>
    public void Write(List<Letter> to, string text, int size, float pixel = 1, int lineGap = 0, bool centered = false, uint owner = 0)
    {
        string[] lines = text.ReplaceLineEndings("\n").Split('\n');
        float ascent = MathF.Ceiling(_ascent * size), line = ascent + MathF.Ceiling(_descent * size);
        float y = centered ? (lines.Length * line + (lines.Length - 1) * lineGap) / 2 : 0;
        foreach (string s in lines)
        {
            var pen = new Vector2(centered ? -Measure(s, size) / 2 : 0, y - ascent);
            foreach (var rune in s.EnumerateRunes())
            {
                var shape = ShapeOf(rune);
                if (shape.To.X > shape.From.X)
                    to.Add(new Letter { From = (pen + shape.From * size) * pixel, To = (pen + shape.To * size) * pixel, UvFrom = shape.UvFrom, UvTo = shape.UvTo, Owner = owner });
                pen.X += MathF.Round(shape.Advance * size);
            }
            y -= line + lineGap;
        }
    }

    /// <summary>The length of one line in pixels. This font has no kerning, so widths simply add up.</summary>
    internal float Measure(string line, int size) => line.EnumerateRunes().Sum(r => MathF.Round(ShapeOf(r).Advance * size));

    private Shape ShapeOf(Rune rune) => _shapes.TryGetValue(rune.Value, out var known) ? known : _shapes[Unknown];
}
