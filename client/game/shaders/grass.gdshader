shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
#include "land.gdshaderinc"
// Tufts of grass. COLOR.r is how far up the blade a point is, COLOR.g a number for each blade.
global uniform vec3 walker;   // whoever is pushing through the grass
uniform float reach = 62.0;   // the grass shrinks into the ground before this distance
varying vec3 tone;
varying vec3 up;

void vertex() {
	vec3 root = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	float t = COLOR.r;
	float gust = texture(noise_map, root.xz * 0.012 - vec2(TIME * 0.045, TIME * 0.02)).r;
	float flutter = sin(TIME * 3.1 + root.x * 1.7 + root.z * 1.3 + COLOR.g * 6.3) * 0.035;
	p.xz += vec2(0.85, 0.35) * ((gust - 0.38) * 0.75 + flutter) * t * t;
	vec2 away = p.xz - walker.xz;
	float push = smoothstep(0.85, 0.15, length(away)) * smoothstep(1.2, 0.4, abs(root.y - walker.y));
	p.xz += normalize(away + 0.0001) * push * 0.35 * t;
	p.y -= push * 0.18 * t;
	float far = distance(root, CAMERA_POSITION_WORLD);
	p.y = mix(p.y, root.y - 0.05, smoothstep(reach * 0.72, reach, far));
	VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz;
	up = normalize(INSTANCE_CUSTOM.xyz * 2.0 - 1.0);
	vec3 land = land_color(root.xz);
	tone = mix(land * 0.93, mix(land * 1.10, vec3(1.0, 0.93, 0.56), 0.22 + 0.12 * COLOR.g), t * t);
	tone *= 1.0 + smoothstep(0.52, 0.68, gust) * t * 0.22;
}

void fragment() {
	ALBEDO = tone;
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.25, 0.22, shade_tint);
}
