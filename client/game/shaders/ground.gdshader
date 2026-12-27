shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
#include "land.gdshaderinc"
uniform vec3 path : source_color = vec3(0.86, 0.72, 0.50);
uniform vec3 cliff : source_color = vec3(0.62, 0.55, 0.52);
varying vec3 at;
varying vec3 up;

void vertex() {
	at = VERTEX;
	up = NORMAL;
}

void fragment() {
	float grain = texture(noise_map, at.xz * 0.16).r;
	vec3 c = land_color(at.xz) * mix(0.93, 1.05, smoothstep(0.42, 0.56, grain));
	float worn = smoothstep(0.40, 0.56, COLOR.r + (grain - 0.5) * 0.7);
	c = mix(c, path * mix(0.92, 1.04, smoothstep(0.45, 0.55, texture(noise_map, at.xz * 0.35).r)), worn);
	float steep = 1.0 - normalize(up).y;
	c = mix(c, cliff * mix(0.86, 1.05, smoothstep(0.4, 0.6, texture(noise_map, vec2(at.x + at.z, at.y * 4.0) * 0.04).r)), smoothstep(0.24, 0.30, steep + (grain - 0.5) * 0.12));
	ALBEDO = c;
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.25, 0.22, shade_tint);
}
