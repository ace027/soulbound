#include "frame.hlsli"
#include "blade.hlsli"
Texture2D<float> Look : VS_TEXTURE(0);
SamplerState LookSampler : VS_SAMPLER(0);
StructuredBuffer<float4> Blades : VS_BUFFER(1);
// Heights every half metre: columns of 16 x 16, 32 x 32 columns.
StructuredBuffer<float> Heights : VS_BUFFER(2);
// One bit for each square metre with a building.
StructuredBuffer<uint> Covered : VS_BUFFER(3);

// These match WorldView and GroundHeights.
static const int2 Corner = int2(-128, -64);
static const int Size = 256;

float HeightAt(int2 sample)
{
    sample -= Corner * 2;
    if (any(sample < 0) || any(sample >= Size * 2)) return 0;
    int2 column = sample >> 4, inside = sample & 15;
    return Heights[(column.y * 32 + column.x) * 256 + inside.y * 16 + inside.x];
}

// The shared library's HasGrass, and no building.
bool Grows(float2 at)
{
    float2 grid = at * 2, whole = floor(grid), part = grid - whole;
    int2 s = (int2)whole;
    float height = lerp(lerp(HeightAt(s), HeightAt(s + int2(1, 0)), part.x), lerp(HeightAt(s + int2(0, 1)), HeightAt(s + 1), part.x), part.y);
    if (abs(height) > 0.1) return false;
    int2 square = (int2)floor(at) - Corner;
    if (any(square < 0) || any(square >= Size)) return true;
    if (Covered[(square.y * Size + square.x) / 32] >> (square.x & 31) & 1) return false;
    return round(Look.Load(int3(square, 0)) * 127) > -40;
}

float4 main(uint id : SV_VertexID, out float3 world : TEXCOORD0, out float up : TEXCOORD1) : SV_Position
{
    float4 blade = Blades[id / 4];
    float4 at = Blade(blade, id, world, up);
    // All four corners in one point draw nothing.
    return Grows(blade.xy) ? at : float4(0, 0, 0, 1);
}
