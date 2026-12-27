shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
// Buildings and things people made. Tiles, stones and planks are painted on from a point's place on the model, so the models need no pictures.
global uniform float night;
uniform vec3 base_color : source_color = vec3(1.0);
uniform vec3 shade_color : source_color = vec3(0.72, 0.68, 0.88);
uniform int pattern = 0;         // 0 plain, 1 roof tiles, 2 stone courses, 3 planks, 4 thatch and hay, 5 window glass
uniform float strength = 1.0;
uniform float glow = 0.0;        // how brightly it shines at night
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
varying vec3 at;
varying vec3 face;

void vertex() {
	at = VERTEX;
	face = NORMAL;
}

float some(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

void fragment() {
	vec3 n = normalize(face);
	vec3 side = normalize(cross(vec3(0.0, 1.0, 0.0), n) + vec3(0.0001, 0.0, 0.0));
	bool flat_top = abs(n.y) > 0.92;
	vec2 p = flat_top ? at.xz : vec2(dot(at, side), at.y / max(length(n.xz), 0.25));
	float far = length(VERTEX);
	float detail = 1.0 - smoothstep(28.0, 85.0, far);
	float blot = texture(noise_map, p * 0.11 + 0.3).r;
	float fine = texture(noise_map, p * vec2(0.45, 0.45)).r;
	vec3 c = base_color * mix(1.0, mix(0.93, 1.045, smoothstep(0.40, 0.60, blot)), strength);
	if (pattern == 1) {
		float row = floor(p.y / 0.30);
		float x = p.x / 0.34 + mod(row, 2.0) * 0.5;
		vec2 q = vec2(fract(x) - 0.5, fract(p.y / 0.30));
		float tile = some(vec2(floor(x), row));
		float lip = q.y - 0.20 * (1.0 - 4.0 * q.x * q.x) * -1.0;   // the rounded lower edge
		float line = smoothstep(0.30, 0.22, lip) * smoothstep(0.02, 0.10, lip);
		c *= mix(1.0, mix(0.90, 1.09, tile), detail);
		c *= 1.0 - 0.32 * line * detail;
		c *= 1.0 + 0.10 * smoothstep(0.75, 1.0, q.y) * detail;
	} else if (pattern == 2) {
		float row = floor(p.y / 0.42);
		float x = p.x / 0.85 + some(vec2(row, 3.0));
		vec2 q = vec2(fract(x), fract(p.y / 0.42));
		float block = some(vec2(floor(x), row));
		float joint = min(min(q.x, 1.0 - q.x) * 0.85, min(q.y, 1.0 - q.y) * 0.42);
		float drawn = step(0.42, block) * smoothstep(0.35, 0.6, blot + block * 0.3);   // only some stones are drawn, the way a painter would
		c *= mix(1.0, mix(0.95, 1.05, block), detail);
		c *= 1.0 - 0.17 * smoothstep(0.030, 0.012, joint) * detail * drawn * strength;
	} else if (pattern == 3) {
		float board = floor(p.x / 0.28);
		c *= mix(1.0, mix(0.90, 1.07, some(vec2(board, 1.0))), detail);
		c *= 1.0 - 0.30 * smoothstep(0.06, 0.02, min(fract(p.x / 0.28), 1.0 - fract(p.x / 0.28))) * detail;
		c *= mix(0.95, 1.04, smoothstep(0.45, 0.55, texture(noise_map, vec2(p.x * 1.6, p.y * 0.12)).r));
	} else if (pattern == 4) {
		c *= mix(0.86, 1.08, smoothstep(0.38, 0.62, texture(noise_map, vec2(p.x * 1.3, p.y * 0.10)).r));
		c *= 1.0 - 0.16 * smoothstep(0.12, 0.0, fract(p.y / 0.9 + fine * 0.25)) * detail;
	} else if (pattern == 5) {
		vec3 glass = mix(vec3(0.36, 0.50, 0.66), vec3(0.72, 0.88, 0.95), smoothstep(-0.02, 0.02, sin((p.x + p.y) * 3.2 + 0.6) - 0.35));
		c = mix(glass, base_color, night);
	}
	ALBEDO = c;
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	EMISSION = c * glow * night;
	EMISSION += c * smoothstep(0.70, 0.78, edge_on) * 0.10 * (1.0 - night);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.035, shade_color * mix(vec3(1.0), shade_tint / vec3(0.46, 0.55, 0.78), 0.6));
}
