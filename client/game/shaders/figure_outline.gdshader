shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
#include "style.gdshaderinc"
// The ink line for painted figures: like outline, but it leaves out what the picture cuts away.
global uniform vec3 daylight;
uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
uniform float width = 0.0013;
instance uniform vec4 shine : source_color, instance_index(1) = vec4(1.0, 1.0, 1.0, 0.0);   // an evolving body turns to light, lines and all

void vertex() {
	float distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * width * INK_WIDTH * clamp(distance, 0.8, 9.0);
}

void fragment() {
	ALPHA = texture(picture, UV).a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ALBEDO = mix(INK * daylight, shine.rgb, shine.a);
}
