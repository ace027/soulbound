#include "scenery.hlsli"
Texture2DArray Details : FS_TEXTURE(1);
SamplerState DetailSampler : FS_SAMPLER(1);

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0) : SV_Target
{
    float2 uv = (world.xz + 300) / 600;
    float fine = Details.Sample(DetailSampler, float3(uv * 40, 0)).r;
    float broad = Details.Sample(DetailSampler, float3(uv * 5, 0)).g;
    float3 albedo = lerp(float3(0.16, 0.26, 0.08), float3(0.32, 0.34, 0.13), fine * 0.5 + broad * 0.5);
    return float4(Fog(SceneryLight(albedo, float3(0, 1, 0), world), world), 1);
}
