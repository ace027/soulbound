shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, depth_test_disabled, blend_mix;
// Air between the eye and what is far away: a sheet over the picture that covers more the farther off a thing stands. Drawn while the eye is in the square, and everywhere outdoors with the soul light look.
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;
uniform vec3 near_air = vec3(0.6, 0.78, 0.95);
uniform vec3 far_air = vec3(0.8, 0.9, 0.95);
uniform float start = 60.0;        // metres of clear air, so the temple stays sharp
uniform float thickness = 0.004;
uniform float most = 0.8;
uniform float amount = 0.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
	float depth = texture(depth_map, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float far = length(v.xyz / v.w);
	float air = 1.0 - exp(-max(far - start, 0.0) * thickness);
	ALBEDO = mix(near_air, far_air, air);
	ALPHA = depth <= 0.0 ? 0.0 : air * most * amount;   // the painted sky has its own air
}
