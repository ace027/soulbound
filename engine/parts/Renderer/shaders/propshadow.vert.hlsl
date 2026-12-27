#include "prop.hlsli"

float4 main(float3 position : TEXCOORD0, uint instance : SV_InstanceID) : SV_Position
{
    Prop p = Props[VisibleProps[instance]];
    return mul(StepViewProjection, float4(p.Position + Turned(p, position) * p.Scale, 1));
}
