#ifndef CHARACTERS_HLSLI
#define CHARACTERS_HLSLI
// Matches CharacterState in FrameView.cs.
struct CharacterState
{
    float3 Position; float Yaw;
    uint Action; float ActionStart; float ActionEnd; float Run;
    float Phase; float Growth; float AuraGrowth; float Pad0;
};

static const uint ClipIdle = 0, ClipRun = 1, ClipAttack = 2, ClipCast = 3, ClipFall = 4;

// Matches Clips.ActionWeight.
float ActionWeight(CharacterState c, float time)
{
    return saturate((time - c.ActionStart) / 0.1) * saturate((c.ActionEnd - time) / 0.2);
}

// Turns a direction from model space to the world.
float3 Turn(float3 v, float yaw)
{
    float s = sin(yaw), c = cos(yaw);
    return float3(c * v.x + s * v.z, v.y, c * v.z - s * v.x);
}
#endif
