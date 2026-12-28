shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
#include "soul.gdshaderinc"
#include "square.gdshaderinc"
// People with painted textures: the picture is the color, its clear parts are cut away, and the shade opens onto the Drift.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 shade_color : source_color = vec3(0.75, 0.70, 0.85);
uniform float edge = 0.05;
uniform float softness = 0.035;
uniform float shadow_reach = 1.0;    // how much cast shadows darken it; faces take less
uniform float rim = 0.0;             // light on the outline of skin, which has no soul light
uniform float lift = 0.0;            // brightens very dark cloth so its folds read outdoors
uniform bool soul = true;            // off for faces and skin, whose shade stays clean
uniform float sheen = 0.0;           // a soft band of light on leather, only in the square
varying flat float here;
varying float away;                  // metres from the eye
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void vertex() {
	away = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	here = in_square(MODEL_MATRIX[3].xyz);
}

void fragment() {
	vec4 paint = texture(picture, UV);
	ALPHA = paint.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ALBEDO = mix(paint.rgb + lift * (1.0 - paint.rgb), flash.rgb, flash.a);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	EMISSION = flash.rgb * flash.a * 0.6 + (soul ? soul_rim(NORMAL, VIEW, up) : ALBEDO * smoothstep(0.62, 0.70, edge_on) * rim * smoothstep(-0.2, 0.6, dot(NORMAL, up)));
	ROUGHNESS = 1.0;
}

void light() {
	float cast = mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? shadow_reach : 1.0);
	if (soul && LIGHT_IS_DIRECTIONAL) {
		float lit = soul_lit(NORMAL, LIGHT, cast, edge, softness);
		DIFFUSE_LIGHT += soul_paint(lit, shade_color, LIGHT_COLOR);
		SPECULAR_LIGHT += soul_window(NORMAL, LIGHT, lit, edge, softness, LIGHT_COLOR, (INV_VIEW_MATRIX * vec4(-VIEW, 0.0)).xyz, away);
		SPECULAR_LIGHT += LIGHT_COLOR / PI * smoothstep(0.80, 0.93, dot(NORMAL, normalize(LIGHT + VIEW))) * sheen * mix(0.25, 1.0, ATTENUATION) * sunlit * here;
	} else {
		DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, cast, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, edge, softness, shade_color);
	}
}
