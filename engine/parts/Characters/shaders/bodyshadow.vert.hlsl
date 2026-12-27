#include "body.hlsli"

float4 main(Vertex v, uint instance : SV_InstanceID) : SV_Position
{
    return mul(StepViewProjection, float4(mul(Follow(v, Visible[First + instance]), float4(v.Position, 1)), 1));
}
