shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, depth_test_disabled, blend_mix;
#include "style.gdshaderinc"
// Air between the eye and what is far away: a blue sheet over the picture that covers more the farther off a thing stands.
global uniform vec3 daylight;
global uniform float night;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
	float depth = texture(depth_map, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	ALBEDO = mix(AIR_DAY, AIR_NIGHT, night) * mix(vec3(1.0), daylight, 0.8);
	ALPHA = depth <= 0.0 ? 0.0 : smoothstep(AIR_START, AIR_END, length(v.xyz / v.w)) * AIR_MOST;   // the painted sky has its own air
}
