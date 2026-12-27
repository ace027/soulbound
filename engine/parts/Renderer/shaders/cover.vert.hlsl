// One triangle that covers the picture. uv runs from 0 at the top left to 1.
float4 main(uint id : SV_VertexID, out float2 uv : TEXCOORD0) : SV_Position
{
    uv = float2(id == 1 ? 2 : 0, id == 2 ? 2 : 0);
    return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}
