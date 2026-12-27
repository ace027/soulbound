#include "frame.hlsli"
// Matches Prop in Field.cs.
struct Prop { float3 Position; float Scale; float Cos; float Sin; float Pad0, Pad1; };
StructuredBuffer<Prop> Props : VS_BUFFER(0);
StructuredBuffer<uint> VisibleProps : VS_BUFFER(1);

float3 Turned(Prop p, float3 v) { return float3(p.Cos * v.x + p.Sin * v.z, v.y, p.Cos * v.z - p.Sin * v.x); }
