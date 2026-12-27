#include "spells.hlsli"
#include "particles.hlsli"

static const uint Count = 32; // Matches Spells.TrailCount.
static const Kind Trail = { 0.45, 0.1, 180, 0.2, 0.6, 0, 0.35 };

// Sparks the bolt leaves behind at a steady pace. They stay where they were born.
Glow main(uint id : SV_VertexID, uint instance : SV_InstanceID)
{
    Spell s = Spells[First + instance];
    float every = Trail.Life / Count;
    int birth = (int)floor(s.Age / every) - (int)(id / 6);
    float bornAt = birth * every;
    return Particle(Trail, BoltAt(s, saturate(bornAt / s.Flight)), s.Color, Mix(s.Seed, birth), birth < 0 ? -1 : s.Age - bornAt, id);
}
