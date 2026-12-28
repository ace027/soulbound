shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
#include "style.gdshaderinc"
// The back faces, pushed out, as an ink line of nearly the same width at any distance.
global uniform vec3 daylight;
uniform float width = 0.0016;

void vertex() {
	float distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * width * INK_WIDTH * clamp(distance, 0.8, 9.0);
}

void fragment() {
	ALBEDO = INK * daylight;
}
