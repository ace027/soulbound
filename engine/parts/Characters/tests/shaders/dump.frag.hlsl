#include "bindings.hlsli"
// Writes a buffer of numbers into the picture, two pixels for each: the low half of its bits, then the high half.
// Texture 0 is the shared shadow map, so the buffer is number 1.
Texture2DArray<float> Unused : FS_TEXTURE(0);
SamplerState UnusedSampler : FS_SAMPLER(0);
StructuredBuffer<float4> Numbers : FS_BUFFER(1);
cbuffer Dump : FS_CONSTANTS(2) { uint Width; uint Count; uint Skip; uint Pad; };

float4 main(float4 at : SV_Position) : SV_Target
{
    uint pixel = (uint)at.y * Width + (uint)at.x;
    if (pixel < Skip || pixel >= Skip + Count * 2) discard;
    uint i = (pixel - Skip) / 2, bits = asuint(Numbers[i / 4][i % 4]) >> ((pixel - Skip) % 2 * 16);
    return float4((bits & 255) / 255.0, (bits >> 8 & 255) / 255.0, Unused.SampleLevel(UnusedSampler, 0, 0) * 0, 1);
}
