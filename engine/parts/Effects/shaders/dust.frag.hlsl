#include "lighting.hlsli"
cbuffer Paint : FS_CONSTANTS(2) { float4 DustColor; };

// A soft round spot of one color, without light or shadow.
float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0, float3 world : TEXCOORD1, nointerpolation float opacity : TEXCOORD2) : SV_Target
{
    return float4(Fog(DustColor.rgb, world), opacity * saturate(1 - length(uv)));
}
