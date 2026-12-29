shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
#include "land.gdshaderinc"
// The seed's land around the patch. COLOR is the ground's own color, and its alpha how much of the patch's meadow shows.
global uniform float wet;
uniform vec3 cliff : source_color = vec3(0.60, 0.55, 0.53);
varying vec3 at;
varying vec3 up;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = NORMAL;
}

void fragment() {
	float grain = texture(noise_map, at.xz * 0.16).r;
	float mid = texture(noise_map, at.xz * 0.021 + 0.37).r;
	vec3 c = COLOR.rgb * mix(0.88, 1.08, smoothstep(0.32, 0.62, mid)) * mix(0.94, 1.04, smoothstep(0.42, 0.56, grain));
	c = mix(c, land_color(at.xz) * mix(0.93, 1.05, smoothstep(0.42, 0.56, grain)), COLOR.a);
	float steep = 1.0 - normalize(up).y;
	c = mix(c, mix(cliff, COLOR.rgb, 0.35) * mix(0.86, 1.05, smoothstep(0.4, 0.6, texture(noise_map, vec2(at.x + at.z, at.y * 4.0) * 0.04).r)), smoothstep(0.22, 0.30, steep + (grain - 0.5) * 0.12));
	ALBEDO = c * mix(1.0, 0.80, wet);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.25, 0.22, shade_tint);
}
