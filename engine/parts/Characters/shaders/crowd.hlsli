#ifndef CROWD_HLSLI
#define CROWD_HLSLI
// Matches Person in GpuCharacters.cs. Kind: 0 player, 1 soldier.
struct Person { uint Kind; uint FirstBone; uint FirstLook; uint Pad; };

// One character in one list of draws: where its placed bones and its colors start.
struct Seen { uint FirstBone; uint FirstLook; };
#endif
