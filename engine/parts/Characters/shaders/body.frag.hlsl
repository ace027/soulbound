#include "lighting.hlsli"
Texture2DArray Details : FS_TEXTURE(1);
SamplerState DetailSampler : FS_SAMPLER(1);

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 normal : TEXCOORD1, nointerpolation float4 look : TEXCOORD2, float2 uv : TEXCOORD3) : SV_Target
{
    normal = normalize(normal);
    float3 albedo = look.rgb * lerp(0.75, 1.1, Details.Sample(DetailSampler, float3(uv, look.w)).rgb);
    return float4(Fog(ToonLight(albedo, normal, world) + ToonRim(albedo, normal, world), world), 1);
}
