#include "lighting.hlsli"
#include "text.hlsli"

float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0, float3 world : TEXCOORD1) : SV_Target
{
    return float4(Fog(InkColor, world), Cover(uv));
}
