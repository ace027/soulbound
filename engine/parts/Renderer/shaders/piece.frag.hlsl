#include "scenery.hlsli"
Texture2DArray Details : FS_TEXTURE(1);
SamplerState DetailSampler : FS_SAMPLER(1);

// Agreed with the Godot version: soft light like the ground, and detail pattern 1 over the model's own color.
float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 facing : TEXCOORD1, float2 uv : TEXCOORD2, nointerpolation float3 color : TEXCOORD3) : SV_Target
{
    float3 albedo = color * lerp(0.75, 1.1, Details.Sample(DetailSampler, float3(uv, 1)).r);
    return float4(Fog(SceneryLight(albedo, normalize(facing), world), world), 1);
}
