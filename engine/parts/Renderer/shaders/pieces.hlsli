#ifndef PIECES_HLSLI
#define PIECES_HLSLI
// Matches Record in TownPieces.cs. An empty place has ModelAndTurn 0xffffffff.
struct Piece { float3 Position; uint ModelAndTurn; };

// Quarter turns from +Z towards +X.
float3 TurnPiece(Piece p, float3 v)
{
    switch (p.ModelAndTurn >> 8)
    {
        case 0: return v;
        case 1: return float3(v.z, v.y, -v.x);
        case 2: return float3(-v.x, v.y, -v.z);
        default: return float3(-v.z, v.y, v.x);
    }
}
#endif
