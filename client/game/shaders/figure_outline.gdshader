shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
// The ink line for painted figures: like outline, but it leaves out what the picture cuts away and takes its color from the picture.
global uniform vec3 daylight;
uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
uniform float width = 0.0013;
instance uniform vec4 shine : source_color, instance_index(1) = vec4(1.0, 1.0, 1.0, 0.0);   // an evolving body turns to light, lines and all

void vertex() {
	float distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * width * COLOR.r * clamp(distance, 0.8, 9.0);   // sculpted hair thins its line toward each tip; everything else is white
}

void fragment() {
	vec4 paint = texture(picture, UV);
	ALPHA = paint.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ALBEDO = mix(paint.rgb * 0.28, vec3(0.023, 0.008, 0.019), 0.35) * daylight;
	ALBEDO = mix(ALBEDO, shine.rgb, shine.a);
}
