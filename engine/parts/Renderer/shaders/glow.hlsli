#include "bindings.hlsli"
Texture2D Source : FS_TEXTURE(1);
SamplerState SourceSampler : FS_SAMPLER(1);

cbuffer Blur : FS_CONSTANTS(2)
{
    float2 SourceTexel;
    float Threshold;
    float BlurPad;
};

// A bell curve two texels wide, fitted to pictures of Godot 4.8's glow.
static const float Bell[5] = { 0.20416, 0.18017, 0.12383, 0.06628, 0.02763 };
