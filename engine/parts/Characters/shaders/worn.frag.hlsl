#include "lighting.hlsli"

// Lit like the body it is worn on: with a rim on full bodies, without one on stand-ins.
float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 normal : TEXCOORD1, nointerpolation float4 look : TEXCOORD2) : SV_Target
{
    normal = normalize(normal);
    return float4(Fog(ToonLight(look.rgb, normal, world) + ToonRim(look.rgb, normal, world) * look.w, world), 1);
}
