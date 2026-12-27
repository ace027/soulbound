shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled, blend_mix, depth_draw_opaque;
#include "light.gdshaderinc"
// The river. UV is metres across and metres along; COLOR.r is how deep the water stands.
global uniform vec3 sky_low;
global uniform vec3 sun_way;
global uniform vec3 daylight;
global uniform float wet;
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
uniform vec3 shallow : source_color = vec3(0.50, 0.86, 0.80);
uniform vec3 deep : source_color = vec3(0.16, 0.56, 0.74);
varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float depth = COLOR.r;
	vec2 flow = vec2(UV.x * 0.055, UV.y * 0.022 - TIME * 0.030);
	float a = texture(noise_map, flow).r;
	float b = texture(noise_map, flow * vec2(1.7, 1.9) + vec2(0.4, -TIME * 0.018)).r;
	float ripple = a * 0.6 + b * 0.4;
	vec3 c = mix(shallow, deep, smoothstep(0.10, 0.85, depth + (ripple - 0.5) * 0.35));
	c = mix(c, c * 1.16, smoothstep(0.52, 0.56, ripple));
	float lace = 1.0 - smoothstep(0.010, 0.022, abs(ripple - 0.585));   // thin bright lines riding the current
	float shore = smoothstep(0.24, 0.10, depth + (b - 0.5) * 0.30);
	vec3 eye = normalize(at - CAMERA_POSITION_WORLD);
	float grazing = pow(1.0 - clamp(-eye.y, 0.0, 1.0), 4.0);
	c = mix(c, sky_low / max(daylight, vec3(0.25)), grazing * 0.55);
	vec3 bounce = reflect(eye, normalize(vec3((a - 0.5) * 0.5, 1.0, (b - 0.5) * 0.5)));
	float glint = smoothstep(0.965, 0.985, dot(bounce, sun_way)) * sunlit;
	float rain_ring = wet * smoothstep(0.62, 0.66, texture(noise_map, at.xz * 0.9 + vec2(floor(TIME * 9.0) * 0.37, 0.0)).r);
	float foam = clamp(shore + lace * 0.55 + rain_ring * 0.4, 0.0, 1.0);
	c = mix(c, vec3(0.97, 1.0, 0.98), foam * 0.85);
	ALBEDO = c;
	EMISSION = daylight * glint * 0.8;
	ALPHA = clamp(mix(0.62, 0.94, smoothstep(0.05, 0.7, depth)) + foam * 0.3, 0.0, 1.0) * smoothstep(0.0, 0.05, depth);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.05, mix(shade_tint, vec3(1.0), 0.35));
}
