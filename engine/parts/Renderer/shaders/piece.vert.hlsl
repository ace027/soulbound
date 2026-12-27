#include "frame.hlsli"
#include "pieces.hlsli"
StructuredBuffer<Piece> Pieces : VS_BUFFER(0);
StructuredBuffer<uint> VisiblePieces : VS_BUFFER(1);

float4 main(float3 position : TEXCOORD0, float4 normal : TEXCOORD1, float2 uv : TEXCOORD2, float4 color : TEXCOORD3, uint instance : SV_InstanceID,
    out float3 world : TEXCOORD0, out float3 facing : TEXCOORD1, out float2 uvOut : TEXCOORD2, out nointerpolation float3 colorOut : TEXCOORD3) : SV_Position
{
    Piece p = Pieces[VisiblePieces[instance]];
    world = p.Position + TurnPiece(p, position);
    facing = TurnPiece(p, normal.xyz);
    uvOut = uv;
    colorOut = color.rgb;
    return mul(StepViewProjection, float4(world, 1));
}
