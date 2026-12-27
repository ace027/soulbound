shader_type spatial;
// outline.gdshader for a whole group of characters in one draw.
render_mode unshaded, cull_front, shadows_disabled;
#include "res://shaders/skin.gdshaderinc"
uniform float width = 0.012;

void vertex() {
	pose(member(INSTANCE_ID).x, CUSTOM0, VERTEX, NORMAL);
	VERTEX += NORMAL * width;
}

void fragment() {
	ALBEDO = vec3(0.04, 0.03, 0.06);
}
