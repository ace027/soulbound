#include "lighting.hlsli"

// A soft dot, added to what is behind it.
float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0, float3 world : TEXCOORD1, nointerpolation float4 color : TEXCOORD2) : SV_Target
{
    return float4(Fog(color.rgb, world), color.a * saturate(1 - length(uv)));
}
