shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
// Sunblooms. Each one turns through the day to keep its face to the sun, and waits for it at night.
global uniform vec3 sun_way;
global uniform float gust;
uniform vec3 base_color : source_color = vec3(0.5, 0.7, 0.3);
uniform vec3 light_color : source_color = vec3(0.8, 0.9, 0.4);
uniform vec3 deep_color : source_color = vec3(0.2, 0.42, 0.32);
varying vec3 soft;

void vertex() {
	vec3 root = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	vec3 to = (inverse(MODEL_MATRIX) * vec4(sun_way, 0.0)).xyz;
	float a = atan(to.x, to.z) * smoothstep(0.0, 0.5, VERTEX.y) + sin(root.x * 3.0 + root.z * 5.0) * 0.25;
	mat3 turn = mat3(vec3(cos(a), 0.0, -sin(a)), vec3(0.0, 1.0, 0.0), vec3(sin(a), 0.0, cos(a)));
	VERTEX = turn * VERTEX;
	NORMAL = turn * NORMAL;
	float t = VERTEX.y * VERTEX.y;
	VERTEX.x += (sin(TIME * 1.3 + root.x * 0.8 + root.z * 0.5) * 0.05 + 0.03) * t * gust;
	VERTEX.z += cos(TIME * 1.1 + root.z * 0.9) * 0.035 * t * gust;
	soft = NORMAL;
}

void fragment() {
	vec3 n = normalize(soft);
	NORMAL = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(n, 0.0)).xyz);
	ALBEDO = mix(mix(deep_color, base_color, smoothstep(-0.75, 0.05, n.y)), light_color, smoothstep(0.35, 0.95, n.y));
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, mix(0.35, 1.0, ATTENUATION), LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.28, shade_tint);
}
