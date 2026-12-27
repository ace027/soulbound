#ifndef SHAPES_HLSLI
#define SHAPES_HLSLI
#include "frame.hlsli"

// The corners of a square from -1 to 1, as two triangles.
float2 Corner(uint id)
{
    static const float2 corners[6] = { float2(-1, -1), float2(-1, 1), float2(1, 1), float2(-1, -1), float2(1, 1), float2(1, -1) };
    return corners[id % 6];
}
#endif
