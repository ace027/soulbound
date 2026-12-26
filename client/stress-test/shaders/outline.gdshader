shader_type spatial;
// Second pass that draws the back faces, pushed outwards, as a dark outline.
render_mode unshaded, cull_front, shadows_disabled;
uniform float width = 0.012;

void vertex() {
	VERTEX += NORMAL * width;
}

void fragment() {
	ALBEDO = vec3(0.04, 0.03, 0.06);
}
