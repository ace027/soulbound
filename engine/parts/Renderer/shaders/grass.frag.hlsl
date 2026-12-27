#include "scenery.hlsli"

float4 main(float4 at : SV_Position, float3 world : TEXCOORD0, float up : TEXCOORD1, bool front : SV_IsFrontFace) : SV_Target
{
    float3 albedo = lerp(float3(0.14, 0.22, 0.07), float3(0.42, 0.48, 0.18), up);
    // As in the test, the back of a blade is lit as if it faced down.
    return float4(Fog(SceneryLight(albedo, float3(0, front ? 1 : -1, 0), world), world), 1);
}
