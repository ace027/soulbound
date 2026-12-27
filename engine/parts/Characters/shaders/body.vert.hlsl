#include "body.hlsli"
// Linear color, then the detail pattern's number.
StructuredBuffer<float4> Looks : VS_BUFFER(2);

float4 main(Vertex v, uint instance : SV_InstanceID, out float3 world : TEXCOORD0, out float3 normal : TEXCOORD1,
    out nointerpolation float4 look : TEXCOORD2, out float2 uv : TEXCOORD3) : SV_Position
{
    Seen who = Visible[First + instance];
    float3x4 m = Follow(v, who);
    world = mul(m, float4(v.Position, 1));
    normal = normalize(mul((float3x3)m, v.NormalAndPart.xyz));
    look = Looks[who.FirstLook + (uint)round(v.NormalAndPart.w * 32767)];
    uv = v.Uv;
    return mul(StepViewProjection, float4(world, 1));
}
