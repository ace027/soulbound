#include "lighting.hlsli"
Texture2DArray Details : FS_TEXTURE(1);
SamplerState DetailSampler : FS_SAMPLER(1);

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0) : SV_Target
{
    float a = Details.Sample(DetailSampler, float3(world.xz / 15, 0)).r;
    float b = Details.Sample(DetailSampler, float3(world.xz / 120, 1)).g;
    float3 albedo = lerp(float3(0.16, 0.26, 0.08), float3(0.32, 0.34, 0.13), a * 0.5 + b * 0.5);
    return float4(Fog(ToonLight(albedo, float3(0, 1, 0), world), world), 1);
}
