shader_type spatial;
// Every copy of one part that evolving adds, on full bodies. It moves with its bone and has its wearer's new color.
#include "res://shaders/list.gdshaderinc"
uniform sampler2D pose_tex : filter_nearest, repeat_disable;
uniform sampler2D look_tex : filter_nearest, repeat_disable;
uniform int players = 0;
// The bone's first texel in the pose texture.
instance uniform int bone = 0;
varying vec3 paint;

void vertex() {
	int packed = listed(INSTANCE_ID), row = packed / 1024, who = packed % 1024;
	vec4 x = texelFetch(pose_tex, ivec2(bone, row), 0);
	vec4 y = texelFetch(pose_tex, ivec2(bone + 1, row), 0);
	vec4 z = texelFetch(pose_tex, ivec2(bone + 2, row), 0);
	vec4 v = vec4(VERTEX, 1.0);
	VERTEX = vec3(dot(x, v), dot(y, v), dot(z, v));
	NORMAL = normalize(vec3(dot(x.xyz, NORMAL), dot(y.xyz, NORMAL), dot(z.xyz, NORMAL)));
	// A player's cloth or a soldier's gear.
	paint = linear(COLOR.rgb) * texelFetch(look_tex, ivec2(who < players ? 3 : 1, who), 0).rgb;
}

void fragment() {
	ALBEDO = paint;
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	EMISSION = ALBEDO * smoothstep(0.35, 0.45, rim) * 0.5;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}

void light() {
	float lit = smoothstep(0.0, 0.06, dot(NORMAL, LIGHT)) * ATTENUATION;
	DIFFUSE_LIGHT += lit * LIGHT_COLOR / PI;
}
