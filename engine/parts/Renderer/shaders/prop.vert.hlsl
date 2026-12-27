#include "prop.hlsli"

float4 main(float3 position : TEXCOORD0, float3 normal : TEXCOORD1, uint instance : SV_InstanceID,
    out float3 world : TEXCOORD0, out float3 facing : TEXCOORD1) : SV_Position
{
    Prop p = Props[VisibleProps[instance]];
    world = p.Position + Turned(p, position) * p.Scale;
    facing = Turned(p, normal);
    return mul(StepViewProjection, float4(world, 1));
}
