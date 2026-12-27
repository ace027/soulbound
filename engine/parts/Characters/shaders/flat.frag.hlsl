#include "lighting.hlsli"

// Far soldiers and banners: one color, no pattern and no rim light, as in the Godot test.
float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float3 normal : TEXCOORD1, nointerpolation float4 look : TEXCOORD2) : SV_Target
{
    return float4(Fog(ToonLight(look.rgb, normalize(normal), world), world), 1);
}
