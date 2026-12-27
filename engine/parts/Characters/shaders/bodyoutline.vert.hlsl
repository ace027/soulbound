#include "body.hlsli"

// The same body, 12 mm larger all round. Only its back faces are drawn.
float4 main(Vertex v, uint instance : SV_InstanceID) : SV_Position
{
    float3x4 m = Follow(v, Visible[First + instance]);
    float3 world = mul(m, float4(v.Position, 1)) + normalize(mul((float3x3)m, v.NormalAndPart.xyz)) * 0.012;
    return mul(StepViewProjection, float4(world, 1));
}
