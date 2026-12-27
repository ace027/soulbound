#include "frame.hlsli"
#include "characters.hlsli"
#include "worn.hlsli"
// One thread for each slot of each character: is something worn there, how finely, and in which views is it seen?

StructuredBuffer<Worn> Slots : CS_BUFFER(0);
StructuredBuffer<CharacterState> States : CS_BUFFER(1);
StructuredBuffer<uint> Bodies : CS_BUFFER(2);
RWStructuredBuffer<uint> Visible : CS_WRITE(0);
RWStructuredBuffer<uint> Commands : CS_WRITE(1);

cbuffer Cull : CS_CONSTANTS(1) { uint Count; uint Models; uint Views; float NearEnd; float3 Middle; float Reach; float4 Planes[30]; };

[numthreads(64, 1, 1)]
void main(uint slot : SV_DispatchThreadID)
{
    if (slot >= Count) return;
    Worn worn = Slots[slot];
    if (worn.Model == 0) return;
    CharacterState who = States[worn.Character];
    float size = 1 + who.Growth;
    float3 middle = who.Position + Middle * size;
    bool standIn = Bodies[worn.Character] == 2;
    uint level = standIn ? 2 : distance(who.Position, CameraPosition) < NearEnd ? 0 : 1;
    for (uint view = 0; view < Views; view++)
    {
        bool inside = true;
        for (uint p = 0; p < 6; p++) inside = inside && dot(Planes[view * 6 + p], float4(middle, 1)) > -Reach * size;
        if (!inside) continue;
        uint draw = (view * 3 + level) * Models + worn.Model - 1, place;
        InterlockedAdd(Commands[draw * 5 + 1], 1, place);
        Visible[Commands[draw * 5 + 4] + place] = slot | (standIn ? OnStandIn : 0);
    }
}
