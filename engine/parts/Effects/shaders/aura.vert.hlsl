#include "particles.hlsli"

static const uint Count = 24; // Matches Auras.Count.
static const Kind Aura = { 0.8, 0.5, 180, 0.2, 0.6, 2.5, 0.28 };

struct Owner { float3 Color; float Pad; };
StructuredBuffer<Owner> Owners : VS_BUFFER(0);
// Where every owner stood at each of the last births: one row for each birth.
StructuredBuffer<float4> Births : VS_BUFFER(1);

cbuffer Now : VS_CONSTANTS(2)
{
    uint OwnerCount;
    int Newest;      // Number of the latest birth.
    uint NewestRow;
    float NewestAge;
};

// Sparks rising around a character. They stay behind when it runs.
Glow main(uint id : SV_VertexID, uint owner : SV_InstanceID)
{
    uint back = id / 6;
    uint row = (NewestRow + Count - back) % Count;
    float3 place = Births[row * OwnerCount + owner].xyz + float3(0, 0.6, 0);
    return Particle(Aura, place, Owners[owner].Color, Mix(owner, (uint)(Newest - (int)back)), NewestAge + back * Aura.Life / Count, id);
}
