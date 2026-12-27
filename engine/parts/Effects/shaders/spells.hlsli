#ifndef SPELLS_HLSLI
#define SPELLS_HLSLI
#include "shapes.hlsli"

// Matches Spell in Spells.cs.
struct Spell { float3 From; float Age; float3 To; float Flight; float3 Color; uint Seed; };
StructuredBuffer<Spell> Spells : VS_BUFFER(0);

// Each draw covers one stretch of the list.
cbuffer Range : VS_CONSTANTS(2) { uint First; };

// Matches SpellEvent.BoltAt. Progress runs from 0 at launch to 1 on landing.
float3 BoltAt(Spell s, float progress)
{
    return lerp(s.From, s.To, progress) + float3(0, sin(progress * 3.14159265) * 2.5, 0);
}
#endif
