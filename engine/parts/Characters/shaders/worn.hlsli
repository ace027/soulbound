#ifndef WORN_HLSLI
#define WORN_HLSLI
// Matches Worn in WornParts.cs. Model 0 is an empty slot. Bone is the first of its three rows among the placed bones.
struct Worn { uint Model; uint Character; uint Bone; uint Pad0; float3 Color; float Pad1; };
// The highest bit of an entry in the visible list says that the wearer is a stand-in.
static const uint OnStandIn = 0x80000000;
#endif
