#ifndef TEXT_HLSLI
#define TEXT_HLSLI
#include "bindings.hlsli"

// Matches Letter in Font.cs. Corners are measured right and up from the text's origin.
struct Letter { float2 From; float2 To; float2 UvFrom; float2 UvTo; uint Owner; uint Pad0, Pad1, Pad2; };

#if __SHADER_TARGET_STAGE == __SHADER_STAGE_PIXEL
Texture2D<float> Atlas : FS_TEXTURE(1);
SamplerState AtlasSampler : FS_SAMPLER(1);

cbuffer Ink : FS_CONSTANTS(2)
{
    float3 InkColor;
    float Grow;   // How far the outline reaches beyond the letter, in texels.
    float Spread; // Texels from a letter's edge to where the stored distance ends.
};

// How much of the pixel the letter covers. The atlas holds the distance to the letter's edge.
float Cover(float2 uv)
{
    float2 size;
    Atlas.GetDimensions(size.x, size.y);
    float2 across = ddx(uv) * size, down = ddy(uv) * size;
    float texels = sqrt(max(dot(across, across), dot(down, down)));
    // One size sharper than usual, because averaged distances make thin strokes look grey.
    float distance = (Atlas.SampleBias(AtlasSampler, uv, -1) - 128 / 255.0) * 255 / 127 * Spread + Grow;
    // Far away a pixel spans more than the stored distance. Without the limit, the empty part of the square would show.
    return saturate(0.5 + distance / clamp(texels, 1e-4, 2 * (Spread - Grow)));
}
#endif
#endif
