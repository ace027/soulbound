shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
// The back faces, pushed out, as an ink line of nearly the same width at any distance.
global uniform vec3 daylight;
uniform vec3 ink : source_color = vec3(0.16, 0.10, 0.14);
uniform float width = 0.0016;
uniform float taper = 0.0;   // 1 lets the line thin out toward the tips of hair (UV.y)

void vertex() {
	float distance = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	VERTEX += NORMAL * width * (1.0 - taper * smoothstep(0.55, 1.0, UV.y)) * clamp(distance, 0.8, 9.0);
}

void fragment() {
	ALBEDO = ink * daylight;
}
