#include "lighting.hlsli"

float4 main(float4 at : SV_Position, float3 color : TEXCOORD0, float3 world : TEXCOORD1) : SV_Target
{
    return float4(Fog(color, world), 1);
}
