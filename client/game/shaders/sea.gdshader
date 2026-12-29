shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
// The sea around the world: one wide sheet that follows the eye, so everything is worked out from where a point really is.
global uniform vec3 sky_low;
global uniform vec3 daylight;
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
uniform vec3 deep : source_color = vec3(0.14, 0.50, 0.70);
varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float a = texture(noise_map, at.xz * 0.011 + vec2(TIME * 0.006, TIME * 0.004)).r;
	float b = texture(noise_map, at.xz * 0.031 - vec2(TIME * 0.010, TIME * 0.007)).r;
	float ripple = a * 0.6 + b * 0.4;
	vec3 c = deep * mix(0.90, 1.14, smoothstep(0.40, 0.60, ripple));
	c = mix(c, vec3(0.93, 1.0, 0.98), (1.0 - smoothstep(0.006, 0.016, abs(ripple - 0.60))) * 0.45);
	float grazing = pow(1.0 - clamp(-normalize(at - CAMERA_POSITION_WORLD).y, 0.0, 1.0), 4.0);
	ALBEDO = mix(c, sky_low / max(daylight, vec3(0.25)), grazing * 0.55);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.05, mix(shade_tint, vec3(1.0), 0.35));
}
