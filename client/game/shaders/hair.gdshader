shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
// Hair: two-tone like everything else, with a jagged ring of light that slides as the view moves.
// The model paints roots darker than tips (COLOR), gives each strand its own luck (COLOR.a), and lays UV across and along each strand.
uniform vec3 base_color : source_color = vec3(1.0);
uniform vec3 shade_color : source_color = vec3(0.72, 0.42, 0.58);
uniform vec3 ring_color : source_color = vec3(1.0, 0.72, 0.62);
uniform float ring = 0.75;
uniform float rim = 0.35;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

varying vec4 paint;
varying float band;

void vertex() {
	paint = COLOR;
}

void fragment() {
	ALBEDO = mix(base_color * paint.rgb, flash.rgb, flash.a);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	EMISSION = ALBEDO * smoothstep(0.62, 0.70, edge_on) * rim * smoothstep(-0.2, 0.6, dot(NORMAL, up)) + flash.rgb * flash.a * 0.6;
	// Where the strand turns from facing up to facing out, seen from here. Points break the line up strand by strand.
	float across = abs(UV.x - 0.5) * 2.0;
	float height = dot(NORMAL, normalize(up + VIEW * 0.35)) + (paint.a - 0.5) * 0.07;
	float inner = 0.60 - 0.10 * (1.0 - across);
	float outer = 0.72 + 0.05 * (1.0 - across);
	band = smoothstep(inner, inner + 0.02, height) * (1.0 - smoothstep(outer, outer + 0.02, height)) * (1.0 - smoothstep(0.72, 0.86, across)) * step(0.02, UV.y);
	ROUGHNESS = 1.0;
}

void light() {
	float cast = LIGHT_IS_DIRECTIONAL ? ATTENUATION : 1.0;
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.03, shade_color);
	if (LIGHT_IS_DIRECTIONAL) {
		DIFFUSE_LIGHT += band * ring * ring_color * mix(0.45, 1.0, cast) * LIGHT_COLOR / PI;
	}
}
