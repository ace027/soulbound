#include "frame.hlsli"
#include "pieces.hlsli"
StructuredBuffer<Piece> Pieces : VS_BUFFER(0);
StructuredBuffer<uint> VisiblePieces : VS_BUFFER(1);

float4 main(float3 position : TEXCOORD0, uint instance : SV_InstanceID) : SV_Position
{
    Piece p = Pieces[VisiblePieces[instance]];
    return mul(StepViewProjection, float4(p.Position + TurnPiece(p, position), 1));
}
