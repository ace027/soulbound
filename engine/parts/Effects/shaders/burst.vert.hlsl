#include "spells.hlsli"
#include "particles.hlsli"

static const uint Count = 64; // Matches Spells.BurstCount.
static const Kind Burst = { 0.9, 0.6, 85, 3, 8, -9, 0.35 };

// Sparks thrown up where the spell lands. They leave within the first twentieth of their life.
Glow main(uint id : SV_VertexID, uint instance : SV_InstanceID)
{
    Spell s = Spells[First + instance];
    uint i = id / 6;
    float age = s.Age - s.Flight - 0.05 * Burst.Life * i / Count;
    return Particle(Burst, s.To + float3(0, 0.4, 0), s.Color, Mix(s.Seed, 1000 + i), age, id);
}
