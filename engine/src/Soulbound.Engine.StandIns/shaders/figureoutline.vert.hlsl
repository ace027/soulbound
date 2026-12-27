#include "body.hlsli"

float4 main(Vertex v, uint instance : SV_InstanceID) : SV_Position
{
    Placed p = Place(v, instance);
    return mul(StepViewProjection, float4(p.World + p.Normal * 0.012, 1));
}
