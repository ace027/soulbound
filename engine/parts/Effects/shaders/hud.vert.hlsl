#include "shapes.hlsli"
#include "text.hlsli"
StructuredBuffer<Letter> Letters : VS_BUFFER(0);
cbuffer Place : VS_CONSTANTS(2) { float2 Origin; }; // Picture pixels from the top left.

float4 main(uint id : SV_VertexID, uint instance : SV_InstanceID, out float2 uv : TEXCOORD0) : SV_Position
{
    Letter l = Letters[instance];
    float2 t = Corner(id) * 0.5 + 0.5, at = lerp(l.From, l.To, t);
    uv = lerp(l.UvFrom, l.UvTo, t);
    float2 p = (Origin + float2(at.x, -at.y)) * Picture.zw;
    return float4(p.x * 2 - 1, 1 - p.y * 2, 0, 1);
}
