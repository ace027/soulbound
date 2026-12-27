// The noise is ported from FastNoiseLite, used under the MIT License:
// Copyright(c) 2023 Jordan Peck (jordan.me2@gmail.com)
// Copyright(c) 2023 Contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated
// documentation files (the "Software"), to deal in the Software without restriction, including without limitation
// the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and
// to permit persons to whom the Software is furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or substantial portions of
// the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO
// THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT,
// TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

namespace Soulbound.Engine.TestBench;

/// <summary>
/// The tiling noise pictures that Godot's FastNoiseLite makes with its default settings, byte for byte.
/// The kind of noise is OpenSimplex2S.
/// </summary>
internal static class GodotNoise
{
    private const int PrimeX = 501125321, PrimeY = 1136930381, Octaves = 5;
    private const float Sqrt3 = 1.7320508075688772935f, F2 = 0.5f * (Sqrt3 - 1), G2 = (3 - Sqrt3) / 6;
    private static readonly float[] Directions = MakeDirections();

    private static float[] MakeDirections()
    {
        // 24 directions, five times over, then eight more to fill 128 places.
        float[] sines = [0.130526192220052f, 0.38268343236509f, 0.608761429008721f, 0.793353340291235f, 0.923879532511287f, 0.99144486137381f];
        var circle = new List<(float X, float Y)>();
        for (int i = 0; i < 6; i++) circle.Add((sines[i], sines[5 - i]));
        for (int i = 0; i < 6; i++) circle.Add((sines[5 - i], -sines[i]));
        for (int i = 0; i < 12; i++) circle.Add((-circle[i].X, -circle[i].Y));
        var all = Enumerable.Repeat(circle, 5).SelectMany(c => c).Concat(new[] { 1, 4, 7, 10, 13, 16, 19, 22 }.Select(i => circle[i]));
        return [.. all.SelectMany(d => new[] { d.X, d.Y })];
    }

    /// <summary>One byte for each pixel, dark to light.</summary>
    public static byte[] SeamlessImage(int seed, float frequency, int size)
    {
        // Godot draws a tenth more than needed and fades that over the seams.
        int skirt = Math.Max(1, (int)(size * 0.1f)), wide = size + skirt, half = size / 2;
        var values = new float[wide * wide];
        float low = float.MaxValue, high = float.MinValue;
        for (int y = 0; y < wide; y++)
            for (int x = 0; x < wide; x++)
            {
                float v = values[y * wide + x] = Layers(seed, x * frequency, y * frequency);
                low = MathF.Min(low, v);
                high = MathF.Max(high, v);
            }
        var source = new byte[values.Length];
        for (int i = 0; i < values.Length; i++) source[i] = (byte)Math.Clamp((values[i] - low) / (high - low) * 255f, 0, 255);
        byte From(int x, int y) => source[y * wide + x];

        // Swapping the quarters puts the outer edges, which don't match, into a cross in the middle.
        var image = new byte[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) image[y * size + x] = From((x + half) % size, (y + half) % size);

        var fade = new int[skirt];
        for (int i = 0; i < skirt; i++) fade[i] = (int)(255 * (1 - SmoothStep(0.1f, 0.9f, i / (float)skirt)));
        for (int i = 0; i < skirt; i++)
            for (int along = 0; along < size; along++)
            {
                if (along >= half && along < half + skirt) continue; // The middle square comes last.
                int turned = (along + half) % size;
                ref byte down = ref image[along * size + half + i], across = ref image[(half + i) * size + along];
                down = Blend(down, From(size + i, turned), fade[i]);
                across = Blend(across, From(turned, size + i), fade[i]);
            }
        for (int y = 0; y < skirt; y++)
            for (int x = 0; x < skirt; x++)
            {
                byte top = Blend(From(x, size + y), From(size + x, size + y), fade[x]);
                byte bottom = Blend(From(x, y), From(size + x, y), fade[x]);
                image[(half + y) * size + half + x] = Blend(bottom, top, fade[y]);
            }
        return image;
    }

    private static byte Blend(byte under, byte over, int alpha) => (byte)(((alpha + 1) * over + (256 - alpha) * under) >> 8);

    private static float SmoothStep(float from, float to, float x)
    {
        float s = Math.Clamp((x - from) / (to - from), 0, 1);
        return s * s * (3 - 2 * s);
    }

    /// <summary>Five layers, each twice as fine and half as strong as the last.</summary>
    private static float Layers(int seed, float x, float y)
    {
        float t = (x + y) * F2, sum = 0, strength = 1 / 1.9375f;
        x += t;
        y += t;
        for (int o = 0; o < Octaves; o++, x *= 2, y *= 2, strength *= 0.5f) sum += Simplex(seed + o, x, y) * strength;
        return sum;
    }

    private static float Corner(int seed, int i, int j, float x, float y)
    {
        int hash = unchecked((seed ^ i ^ j) * 0x27d4eb2d);
        hash = (hash ^ (hash >> 15)) & (127 << 1);
        return x * Directions[hash] + y * Directions[hash | 1];
    }

    private static float Simplex(int seed, float x, float y)
    {
        unchecked
        {
            int i = x >= 0 ? (int)x : (int)x - 1, j = y >= 0 ? (int)y : (int)y - 1;
            float xi = x - i, yi = y - j;
            i *= PrimeX;
            j *= PrimeY;
            float t = (xi + yi) * G2, x0 = xi - t, y0 = yi - t;

            float a0 = 2f / 3 - x0 * x0 - y0 * y0;
            float value = a0 * a0 * (a0 * a0) * Corner(seed, i, j, x0, y0);
            float a1 = 2 * (1 - 2 * G2) * (1 / G2 - 2) * t + (-2 * (1 - 2 * G2) * (1 - 2 * G2) + a0);
            value += a1 * a1 * (a1 * a1) * Corner(seed, i + PrimeX, j + PrimeY, x0 - (1 - 2 * G2), y0 - (1 - 2 * G2));

            float Add(int di, int dj, float dx, float dy)
            {
                float a = 2f / 3 - dx * dx - dy * dy;
                return a > 0 ? a * a * (a * a) * Corner(seed, i + di, j + dj, dx, dy) : 0;
            }
            float across = xi - yi;
            if (t > G2)
            {
                value += xi + across > 1 ? Add(PrimeX << 1, PrimeY, x0 + (3 * G2 - 2), y0 + (3 * G2 - 1)) : Add(0, PrimeY, x0 + G2, y0 + (G2 - 1));
                value += yi - across > 1 ? Add(PrimeX, PrimeY << 1, x0 + (3 * G2 - 1), y0 + (3 * G2 - 2)) : Add(PrimeX, 0, x0 + (G2 - 1), y0 + G2);
            }
            else
            {
                value += xi + across < 0 ? Add(-PrimeX, 0, x0 + (1 - G2), y0 - G2) : Add(PrimeX, 0, x0 + (G2 - 1), y0 + G2);
                value += yi < across ? Add(0, -PrimeY, x0 - G2, y0 - (G2 - 1)) : Add(0, PrimeY, x0 + G2, y0 + (G2 - 1));
            }
            return value * 18.24196194486065f;
        }
    }
}
