#include "characters.hlsli"
#include "bindings.hlsli"
// One thread group per view. Each lists who is inside that view and writes its draw command.
StructuredBuffer<CharacterState> States : CS_BUFFER(0);
RWStructuredBuffer<uint> Visible : CS_WRITE(0);
RWStructuredBuffer<uint> Commands : CS_WRITE(1);
cbuffer Cull : CS_CONSTANTS(1) { uint Count; uint Indices; uint2 CullPad; float4 Planes[30]; };

groupshared uint Found;

[numthreads(64, 1, 1)]
void main(uint3 group : SV_GroupID, uint thread : SV_GroupIndex)
{
    uint view = group.x;
    if (thread == 0) Found = 0;
    GroupMemoryBarrierWithGroupSync();
    for (uint i = thread; i < Count; i += 64)
    {
        float3 middle = States[i].Position + float3(0, 0.9, 0);
        bool inside = true;
        for (uint p = 0; p < 6; p++) inside = inside && dot(Planes[view * 6 + p], float4(middle, 1)) > -1.6;
        if (!inside) continue;
        uint place;
        InterlockedAdd(Found, 1, place);
        Visible[view * Count + place] = i;
    }
    GroupMemoryBarrierWithGroupSync();
    if (thread != 0) return;
    Commands[view * 5] = Indices;
    Commands[view * 5 + 1] = Found;
    Commands[view * 5 + 2] = 0;
    Commands[view * 5 + 3] = 0;
    Commands[view * 5 + 4] = 0;
}
