#include "wornplace.hlsli"

float4 main(float3 position : TEXCOORD0, uint instance : SV_InstanceID) : SV_Position
{
    return mul(StepViewProjection, float4(mul(BoneOf(Slots[Visible[instance] & ~OnStandIn]), float4(position, 1)), 1));
}
