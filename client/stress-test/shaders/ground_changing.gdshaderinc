// The first test's ground, which now also withers, greens over and shows bare earth.
#include "res://shaders/list.gdshaderinc"
uniform sampler2D detail_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
// One number for each square metre, from 0 (withered) through 100 (untouched) to 200 (regrown). Its corner is at -128, -64.
uniform sampler2D look_tex : filter_linear, repeat_disable;
varying vec3 place;

vec3 ground_color() {
	vec2 uv = (place.xz + 300.0) / 600.0;
	float a = texture(detail_tex, uv * 40.0).r;
	float b = texture(detail_tex, uv * 5.0).g;
	vec3 color = mix(vec3(0.16, 0.26, 0.08), vec3(0.32, 0.34, 0.13), a * 0.5 + b * 0.5);
	float look = texture(look_tex, (place.xz + vec2(128.0, 64.0)) / 256.0).r * 2.55 - 1.0;
	color = mix(color, linear(look < 0.0 ? vec3(0.40, 0.32, 0.20) : vec3(0.20, 0.60, 0.12)), min(abs(look), 1.0));
	return mix(color, linear(vec3(0.42, 0.31, 0.20)) * mix(0.75, 1.1, a), smoothstep(0.1, 0.2, abs(place.y)));
}
