#include "frame.hlsli"
#include "pieces.hlsli"
// One thread for each building piece. It picks how finely the piece is drawn, then adds it to the matching
// list of every view it can be seen in.

struct Model { float3 Middle; float Radius; uint FirstPlace; uint Pad0, Pad1, Pad2; };
StructuredBuffer<Piece> Pieces : CS_BUFFER(0);
StructuredBuffer<Model> Models : CS_BUFFER(1);
RWStructuredBuffer<uint> Visible : CS_WRITE(0);
// Five numbers a draw. The second counts the pieces.
RWStructuredBuffer<uint> Commands : CS_WRITE(1);

cbuffer Cull : CS_CONSTANTS(1) { uint Count; uint ModelCount; uint Views; uint CullPad; float4 LevelEnds; float4 Planes[30]; };

[numthreads(64, 1, 1)]
void main(uint id : SV_DispatchThreadID)
{
    if (id >= Count) return;
    Piece piece = Pieces[id];
    if (piece.ModelAndTurn == 0xffffffff) return;
    uint number = piece.ModelAndTurn & 255;
    Model model = Models[number];
    float3 middle = piece.Position + TurnPiece(piece, model.Middle);

    // The shared library's rule. Shadows use the same level, so they fit the piece.
    float away = distance(piece.Position, CameraPosition);
    uint level = away < LevelEnds.x ? 0 : away < LevelEnds.y ? 1 : 2;
    for (uint view = 0; view < Views; view++)
    {
        bool inside = true;
        for (uint p = 0; p < 6; p++) inside = inside && dot(Planes[view * 6 + p], float4(middle, 1)) > -model.Radius;
        if (!inside) continue;
        uint list = view * 3 + level, place;
        InterlockedAdd(Commands[(list * ModelCount + number) * 5 + 1], 1, place);
        Visible[list * Count + model.FirstPlace + place] = id;
    }
}
