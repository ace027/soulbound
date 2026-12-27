#include "frame.hlsli"
#include "characters.hlsli"
#include "crowd.hlsli"
// One thread for each character. It picks how finely the character is drawn, then adds it to
// the matching list of every view it can be seen in.

StructuredBuffer<CharacterState> States : CS_BUFFER(0);
StructuredBuffer<Person> People : CS_BUFFER(1);
StructuredBuffer<uint> Bodies : CS_BUFFER(2);
RWStructuredBuffer<Seen> Visible : CS_WRITE(0);
// Five numbers a draw. The second counts the characters.
RWStructuredBuffer<uint> Commands : CS_WRITE(1);

struct Shape { uint FirstBatch; uint Levels; float Middle; float Reach; float RestReach; float Pad0, Pad1, Pad2; float4 Errors[2]; };
cbuffer Cull : CS_CONSTANTS(1) { uint Count; uint Batches; uint Views; float Sharpness; float4 Planes[30]; Shape Shapes[3]; };

[numthreads(64, 1, 1)]
void main(uint who : SV_DispatchThreadID)
{
    if (who >= Count) return;
    Shape shape = Shapes[Bodies[who]];
    float size = 1 + States[who].Growth;
    float3 middle = States[who].Position + float3(0, shape.Middle * size, 0);

    // The lightest mesh that still looks the same from here. Shadows use the same one, so they fit the body.
    float nearest = max(distance(middle, CameraPosition) - shape.RestReach * size, 0.05);
    uint level = 0;
    while (level + 1 < shape.Levels && shape.Errors[(level + 1) / 4][(level + 1) % 4] * Sharpness * size <= nearest) level++;

    Seen seen;
    seen.FirstBone = People[who].FirstBone;
    seen.FirstLook = People[who].FirstLook;
    for (uint view = 0; view < Views; view++)
    {
        bool inside = true;
        for (uint p = 0; p < 6; p++) inside = inside && dot(Planes[view * 6 + p], float4(middle, 1)) > -shape.Reach * size;
        if (!inside) continue;
        uint list = view * Batches + shape.FirstBatch + level, place;
        InterlockedAdd(Commands[list * 5 + 1], 1, place);
        Visible[list * Count + place] = seen;
    }
}
