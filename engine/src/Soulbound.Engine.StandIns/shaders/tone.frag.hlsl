#include "bindings.hlsli"
Texture2D Scene : FS_TEXTURE(1);
SamplerState SceneSampler : FS_SAMPLER(1);

// Squeezes bright light into the screen's range, then encodes it as sRGB.
float4 main(float4 at : SV_Position) : SV_Target
{
    float3 c = Scene.Load(int3(at.xy, 0)).rgb;
    c = saturate(c * (2.51 * c + 0.03) / (c * (2.43 * c + 0.59) + 0.14));
    c = select(c <= 0.0031308, c * 12.92, 1.055 * pow(c, 1 / 2.4) - 0.055);
    return float4(c, 1);
}
