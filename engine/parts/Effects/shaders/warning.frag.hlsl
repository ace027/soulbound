#include "lighting.hlsli"

// A ring that fills from the middle until the spell lands. Same shape as telegraph.gdshader in the Godot test.
float4 main(float4 at : SV_Position, float2 uv : TEXCOORD0, float3 world : TEXCOORD1, nointerpolation float4 color : TEXCOORD2) : SV_Target
{
    float r = length(uv);
    float ring = smoothstep(0.88, 0.92, r) * (1 - smoothstep(0.97, 1.0, r));
    float fill = r < color.a ? 0.35 : 0;
    return float4(Fog(color.rgb, world), saturate(ring + fill) * (r <= 1));
}
