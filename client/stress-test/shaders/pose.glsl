#[compute]
#version 450
// Poses one character per invocation: samples up to four clips, blends them the way
// Godot's AnimationMixer does, then walks down the skeleton. Matches Poser.cs.
layout(local_size_x = 32) in;

struct Layer { float key, part, legs, upper; };
struct Character { vec4 place; Layer layers[4]; vec4 size; };
struct Bone { vec4 local_parent; vec4 joint_leg; };

layout(set = 0, binding = 0, std430) restrict readonly buffer Characters { Character characters[]; };
layout(set = 0, binding = 1, std430) restrict readonly buffer Turns { vec4 turns[]; };
layout(set = 0, binding = 2, std430) restrict readonly buffer Hips { vec4 hips[]; };
layout(set = 0, binding = 3, std430) restrict readonly buffer Bones { Bone bones[]; };
layout(set = 0, binding = 4, rgba32f) restrict writeonly uniform image2D poses;
layout(push_constant, std430) uniform Push { int count, players, player_bones, soldier_bones; };

const int MAX_BONES = 64;

vec4 mul(vec4 a, vec4 b) {
	return vec4(a.w * b.xyz + b.w * a.xyz + cross(a.xyz, b.xyz), a.w * b.w - dot(a.xyz, b.xyz));
}

vec3 rotate(vec4 q, vec3 v) {
	return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

vec4 slerp(vec4 a, vec4 b, float t) {
	float c = dot(a, b);
	if (c < 0.0) { b = -b; c = -c; }
	// Keys are a thirtieth of a second apart, so this is the usual case.
	if (c > 0.9995) return normalize(mix(a, b, t));
	float angle = acos(c);
	return (sin((1.0 - t) * angle) * a + sin(t * angle) * b) / sin(angle);
}

void main() {
	int who = int(gl_GlobalInvocationID.x);
	if (who >= count) return;
	Character c = characters[who];
	int bone_count = who < players ? player_bones : soldier_bones;
	vec4 facing = vec4(0.0, sin(c.place.w * 0.5), 0.0, cos(c.place.w * 0.5));
	vec4 turn[MAX_BONES];
	vec3 place[MAX_BONES];

	for (int b = 0; b < bone_count; b++) {
		Bone bone = bones[b];
		bool leg = bone.joint_leg.w > 0.5;
		vec4 q = vec4(0.0, 0.0, 0.0, 1.0);
		vec3 p = bone.local_parent.xyz;
		for (int i = 0; i < 4; i++) {
			Layer l = c.layers[i];
			float weight = leg ? l.legs : l.upper;
			if (weight < 0.00001) continue;
			int key = int(l.key + 0.5);
			vec4 k = slerp(turns[key * player_bones + b], turns[(key + 1) * player_bones + b], l.part);
			q = normalize(mul(q, slerp(vec4(0.0, 0.0, 0.0, 1.0), k, weight)));
			if (b == 0) p += mix(hips[key].xyz, hips[key + 1].xyz, l.part) * weight;
		}
		int parent = int(bone.local_parent.w);
		vec4 parent_turn = parent < 0 ? facing : turn[parent];
		vec3 parent_place = parent < 0 ? c.place.xyz : place[parent];
		turn[b] = mul(parent_turn, q);
		place[b] = parent_place + rotate(parent_turn, p);

		// From the rest pose straight to the battlefield, so drawing needs no other transform.
		vec3 x = rotate(turn[b], vec3(1.0, 0.0, 0.0));
		vec3 y = rotate(turn[b], vec3(0.0, 1.0, 0.0));
		vec3 z = cross(x, y);
		vec3 o = place[b] - rotate(turn[b], bone.joint_leg.xyz);
		// Grown from the feet up. A size of 1 changes nothing.
		x *= c.size.x;
		y *= c.size.x;
		z *= c.size.x;
		o = o * c.size.x + c.place.xyz * (1.0 - c.size.x);
		imageStore(poses, ivec2(b * 3, who), vec4(x.x, y.x, z.x, o.x));
		imageStore(poses, ivec2(b * 3 + 1, who), vec4(x.y, y.y, z.y, o.y));
		imageStore(poses, ivec2(b * 3 + 2, who), vec4(x.z, y.z, z.z, o.z));
	}
}
