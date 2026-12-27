shader_type canvas_item;
// A slanted bar with a trailing ghost of what was just lost.
uniform float value = 1.0;
uniform float ghost = 1.0;
uniform vec4 tint : source_color = vec4(0.31, 0.77, 0.42, 1.0);
uniform vec2 size = vec2(240.0, 10.0);

void fragment() {
	vec2 p = UV * size;
	float r = size.y * 0.5;
	float d = length(vec2(max(max(r - p.x, p.x - (size.x - r)), 0.0), p.y - r));
	float shape = 1.0 - smoothstep(r - 1.0, r, d);
	float x = UV.x;
	vec3 c = vec3(0.04, 0.055, 0.10);
	float a = 0.62;
	if (x < ghost) { c = vec3(0.96, 0.92, 0.82); a = 0.85; }
	if (x < value) { c = tint.rgb * mix(1.12, 0.90, smoothstep(0.35, 0.65, UV.y)); a = 1.0; }
	COLOR = vec4(c, a * shape);
}
