#include "scenery.hlsli"
Texture2DArray Details : FS_TEXTURE(1);
SamplerState DetailSampler : FS_SAMPLER(1);
Texture2D<float> Look : FS_TEXTURE(2);
SamplerState LookSampler : FS_SAMPLER(2);

float3 Linear(float3 c) { return select(c <= 0.04045, c / 12.92, pow((c + 0.055) / 1.055, 2.4)); }

// The plain ground's colors, then the look map over them, then bare earth where the height changed.
float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 facing : TEXCOORD1) : SV_Target
{
    float2 uv = (world.xz + 300) / 600;
    float fine = Details.Sample(DetailSampler, float3(uv * 40, 0)).r;
    float broad = Details.Sample(DetailSampler, float3(uv * 5, 0)).g;
    float3 albedo = lerp(float3(0.16, 0.26, 0.08), float3(0.32, 0.34, 0.13), fine * 0.5 + broad * 0.5);
    // The map holds -100 to 100 as bytes, and its square of 256 m starts at (-128, -64).
    float look = Look.SampleLevel(LookSampler, (world.xz + float2(128, 64)) / 256, 0) * 1.27;
    albedo = lerp(albedo, Linear(look < 0 ? float3(0.40, 0.32, 0.20) : float3(0.20, 0.60, 0.12)), saturate(abs(look)));
    albedo = lerp(albedo, Linear(float3(0.42, 0.31, 0.20)) * lerp(0.75, 1.1, fine), smoothstep(0.1, 0.2, abs(world.y)));
    return float4(Fog(SceneryLight(albedo, normalize(facing), world), world), 1);
}
