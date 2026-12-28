shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
// People with painted textures: the same two-tone light as toon, with the picture as the color and its clear parts cut away.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 shade_color : source_color = vec3(0.75, 0.70, 0.85);
uniform float edge = 0.05;
uniform float softness = 0.035;
uniform float shadow_reach = 1.0;    // how much cast shadows darken it; faces take less
uniform float rim = 0.35;
uniform float lift = 0.0;            // brightens very dark cloth so its folds read outdoors
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void fragment() {
	vec4 paint = texture(picture, UV);
	ALPHA = paint.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ALBEDO = mix(paint.rgb + lift * (1.0 - paint.rgb), flash.rgb, flash.a);
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	EMISSION = ALBEDO * smoothstep(0.62, 0.70, edge_on) * rim * smoothstep(-0.2, 0.6, dot(NORMAL, up)) + flash.rgb * flash.a * 0.6;
	ROUGHNESS = 1.0;
}

void light() {
	float cast = mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? shadow_reach : 1.0);
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, cast, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, edge, softness, shade_color);
}
