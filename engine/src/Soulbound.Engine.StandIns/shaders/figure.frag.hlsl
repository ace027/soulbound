#include "lighting.hlsli"

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 normal : TEXCOORD1, float3 color : TEXCOORD2) : SV_Target
{
    normal = normalize(normal);
    return float4(Fog(ToonLight(color, normal, world) + ToonRim(color, normal, world), world), 1);
}
