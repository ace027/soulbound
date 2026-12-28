shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_mix, depth_draw_never, world_vertex_coords;
// Streaks of rain in a box that stays around the camera, and the rings they leave on the ground. INSTANCE_CUSTOM holds each drop's own place and moment.
global uniform float soul_look;
#include "land.gdshaderinc"
global uniform vec3 daylight;
uniform float amount = 0.0;
uniform bool rings = false;
uniform vec3 box = vec3(26.0, 16.0, 26.0);
varying float fade;

void vertex() {
	vec4 k = INSTANCE_CUSTOM;
	vec3 eye = CAMERA_POSITION_WORLD;
	vec2 slant = vec2(2.6, 1.1);
	if (rings) {
		float beat = floor(TIME * 2.2 + k.w * 7.0);
		float age = fract(TIME * 2.2 + k.w * 7.0);
		vec2 home = eye.xz + (fract(k.xz + beat * vec2(0.37, 0.71)) - 0.5) * 22.0;
		VERTEX = vec3(home.x, land_height(home) + 0.05, home.y) + vec3(VERTEX.x, 0.0, VERTEX.y) * (0.05 + age * 0.24);
		fade = (1.0 - age) * step(k.w, amount);
	} else {
		float fall = TIME * 15.0;
		vec3 p = k.xyz * box - vec3(slant.x * TIME, fall, slant.y * TIME);
		p = eye + mod(p - eye, box) - box * 0.5;
		vec3 way = normalize(vec3(slant.x, 15.0, slant.y));
		vec3 across = normalize(cross(way, p - eye));
		fade = smoothstep(13.0, 7.0, length(p.xz - eye.xz)) * smoothstep(2.0, 4.5, length(p - eye)) * step(k.w, amount) * step(land_height(p.xz), p.y);
		VERTEX = p + across * VERTEX.x * 0.009 + way * VERTEX.y * 0.42;
	}
}

void fragment() {
	float a = 0.34;
	if (rings) {
		float r = length(UV * 2.0 - 1.0);
		a = smoothstep(0.25, 0.10, abs(r - 0.75)) * 0.5;
	}
	ALBEDO = vec3(0.86, 0.93, 1.0) * mix(vec3(0.5), daylight, 0.7);
	ALPHA = a * fade;
}
