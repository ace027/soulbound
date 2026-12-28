shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
#include "square.gdshaderinc"
global uniform float gust;
// Leaves and petals. The mesh carries the normals of the whole canopy, so it shades as one soft mass.
uniform vec3 base_color : source_color = vec3(0.5, 0.7, 0.3);
uniform vec3 light_color : source_color = vec3(0.8, 0.9, 0.4);
uniform vec3 deep_color : source_color = vec3(0.2, 0.42, 0.32);
uniform float sway = 0.05;
varying vec3 soft;
varying flat float here;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX += vec3(sin(TIME * 1.3 + w.x * 0.8 + w.z * 0.5), sin(TIME * 1.9 + w.x) * 0.4, cos(TIME * 1.1 + w.z * 0.9)) * sway * gust;
	soft = NORMAL;
	here = in_square(MODEL_MATRIX[3].xyz);
}

void fragment() {
	// Leaves right in front of the camera thin out, so walking past a tree doesn't cover the picture.
	if (!IN_SHADOW_PASS && smoothstep(1.2, 4.0, length(VERTEX)) < fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))))) discard;
	vec3 n = normalize(soft);
	NORMAL = n;   // both sides of a leaf are lit alike
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float h = dot(n, up);
	ALBEDO = mix(mix(deep_color, base_color, smoothstep(-0.75, 0.05, h)), light_color, smoothstep(0.35, 0.95, h));
	if (soul_look > 0.5) ALBEDO = mix(ALBEDO, mix(vec3(0.16, 0.34, 0.24), vec3(0.30, 0.50, 0.26), smoothstep(-0.5, 0.8, h)), smoothstep(60.0, 220.0, length(VERTEX)) * 0.72);   // far woods turn one green
	ROUGHNESS = 1.0;
}

void light() {
	vec3 lit = toon_light(NORMAL, LIGHT, mix(0.35, 1.0, ATTENUATION), LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.28, shade_tint);
	if (here > 0.0 && LIGHT_IS_DIRECTIONAL) lit = mix(lit, ramp_light(NORMAL, LIGHT, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz, mix(0.35, 1.0, ATTENUATION), LIGHT_COLOR, 0.05, 0.28, shade_tint), here);
	DIFFUSE_LIGHT += lit;
}
