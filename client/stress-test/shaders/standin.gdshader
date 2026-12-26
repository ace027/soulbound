shader_type spatial;
// Distant soldiers: one draw for all of them. Bone poses come from a texture,
// so they cost the CPU nothing to animate.
uniform sampler2D pose_tex : filter_nearest, repeat_disable;
uniform float battle_time = 0.0;
varying vec3 team;

void vertex() {
	int bone = int(UV2.x + 0.5) * 3;
	float frames = INSTANCE_CUSTOM.y;
	float f = (battle_time - INSTANCE_CUSTOM.z) * 30.0;
	// Looping clips wrap; one-shot clips (w = 1) hold their last frame.
	f = INSTANCE_CUSTOM.w > 0.5 ? clamp(f, 0.0, frames - 1.0) : mod(f, frames);
	int row = int(INSTANCE_CUSTOM.x + 0.5) + int(f);
	vec4 r0 = texelFetch(pose_tex, ivec2(bone, row), 0);
	vec4 r1 = texelFetch(pose_tex, ivec2(bone + 1, row), 0);
	vec4 r2 = texelFetch(pose_tex, ivec2(bone + 2, row), 0);
	vec4 v = vec4(VERTEX, 1.0);
	VERTEX = vec3(dot(r0, v), dot(r1, v), dot(r2, v));
	NORMAL = vec3(dot(r0.xyz, NORMAL), dot(r1.xyz, NORMAL), dot(r2.xyz, NORMAL));
	team = COLOR.rgb;
}

void fragment() {
	ALBEDO = team;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}

void light() {
	float lit = smoothstep(0.0, 0.06, dot(NORMAL, LIGHT)) * ATTENUATION;
	DIFFUSE_LIGHT += lit * LIGHT_COLOR / PI;
}
