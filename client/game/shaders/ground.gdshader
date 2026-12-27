shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
#include "land.gdshaderinc"
global uniform float wet;
uniform vec3 path : source_color = vec3(0.86, 0.72, 0.50);
uniform vec3 cliff : source_color = vec3(0.66, 0.58, 0.54);
uniform vec3 soil : source_color = vec3(0.60, 0.42, 0.30);
uniform vec3 paving : source_color = vec3(0.84, 0.77, 0.67);
varying vec3 at;
varying vec3 up;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = NORMAL;
}

// Rounded stones of uneven size: how far a point is from the nearest joint, and a number for each stone.
vec2 cobbles(vec2 p) {
	vec2 cell = floor(p);
	float first = 9.0;
	float second = 9.0;
	float id = 0.0;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 c = cell + vec2(float(x), float(y));
			vec2 h = fract(sin(vec2(dot(c, vec2(127.1, 311.7)), dot(c, vec2(269.5, 183.3)))) * 43758.5453);
			float d = length(c + 0.5 + (h - 0.5) * 0.55 - p);
			if (d < first) { second = first; first = d; id = h.x; } else { second = min(second, d); }
		}
	}
	return vec2(second - first, id);
}

void fragment() {
	float grain = texture(noise_map, at.xz * 0.16).r;
	float fine = texture(noise_map, at.xz * 0.35).r;
	float far = length(at - CAMERA_POSITION_WORLD);
	vec4 m = texture(mask_map, (at.xz - land_corner) / land_size);
	vec3 c = land_color(at.xz) * mix(0.93, 1.05, smoothstep(0.42, 0.56, grain));
	float steep = 1.0 - normalize(up).y;
	c = mix(c, cliff * mix(0.86, 1.05, smoothstep(0.4, 0.6, texture(noise_map, vec2(at.x + at.z, at.y * 4.0) * 0.04).r)), smoothstep(0.24, 0.30, steep + (grain - 0.5) * 0.12));
	// Ripe fields keep their color and their waves of wind when the stalks are too far off to draw.
	float wave = texture(noise_map, at.xz * 0.012 - vec2(TIME * 0.045, TIME * 0.02)).r;
	vec3 field = ripe * mix(0.90, 1.10, smoothstep(0.40, 0.62, wave)) * mix(0.93, 1.03, smoothstep(0.4, 0.6, grain));
	c = mix(c, mix(field * 0.72, field, smoothstep(30.0, 90.0, far)), smoothstep(0.35, 0.65, m.g));
	c = mix(c, soil * mix(0.86, 1.06, smoothstep(0.42, 0.58, fine)), smoothstep(0.35, 0.65, m.a * (1.0 - m.g * smoothstep(60.0, 160.0, far)) + (grain - 0.5) * 0.4));   // from afar a field of sunblooms is all gold
	c = mix(c, path * mix(0.92, 1.04, smoothstep(0.45, 0.55, fine)), smoothstep(0.40, 0.56, m.r + (grain - 0.5) * 0.7));
	if (m.b > 0.05) {
		vec2 stone = cobbles(at.xz * 1.75);
		float joint = mix(smoothstep(0.03, 0.12, stone.x), 0.9, smoothstep(25.0, 70.0, far));
		c = mix(c, paving * mix(0.90, 1.06, stone.y) * mix(0.70, 1.0, joint), smoothstep(0.42, 0.56, m.b + (grain - 0.5) * 0.35));
	}
	ALBEDO = c * mix(1.0, 0.80, wet);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.25, 0.22, shade_tint);
}
