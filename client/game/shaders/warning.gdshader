shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
// Where a creature is about to strike: a shape on the ground that fills until the blow lands. UV is meters, across and away from the creature.
uniform int shape = 0;               // 0 lane, 1 cone, 2 circle
uniform vec2 size = vec2(0.85, 3.6); // half width in meters, or half angle in radians for a cone; then the length or radius
uniform float fill = 0.0;
uniform float fade = 1.0;
uniform bool star = false;           // the Radiance glyph
uniform vec3 tint : source_color = vec3(1.0, 0.36, 0.22);
uniform vec3 edge_tint : source_color = vec3(1.0, 0.36, 0.22);
uniform float bold = 0.0;            // 1: a wide edge in a color of its own. It also stands up, and there UV.x is 1000 and UV.y runs from 1 at the ground to 0

void fragment() {
	if (UV.x > 500.0) {
		ALBEDO = edge_tint;
		ALPHA = UV.y * UV.y * 0.8 * fade;
	} else {
	float r = length(UV);
	float inner;     // meters inside the edge
	float along;     // 0 where the blow starts, 1 where it ends
	if (shape == 0) {
		inner = min(size.x - abs(UV.x), min(UV.y, size.y - UV.y));
		along = UV.y / size.y;
	} else if (shape == 1) {
		inner = min(size.y - r, (size.x - abs(atan(UV.x, UV.y))) * r);
		along = r / size.y;
	} else {
		inner = size.y - r;
		along = r / size.y;
	}
	float edge = 1.0 - smoothstep(0.03 + bold * 0.12, 0.07 + bold * 0.15, inner);
	float inside = step(along, fill);
	float front = smoothstep(fill - 0.10, fill, along) * inside;
	float glyph = 0.0;
	if (star) {
		float a = atan(UV.x, UV.y);
		float ray = abs(fract(a / 6.28318 * 8.0) - 0.5) * 2.0;
		float reach = size.y * mix(0.18, 0.42, pow(ray, 2.5));
		glyph = 1.0 - smoothstep(reach - 0.03, reach, r);
	}
	ALBEDO = mix(tint, vec3(1.0, 0.93, 0.75), max(front * 0.8, glyph * 0.6));
	ALBEDO = mix(ALBEDO, edge_tint, edge * bold);
	ALPHA = clamp(0.16 + inside * 0.22 + front * 0.4 + edge * 0.75 + glyph * 0.35, 0.0, 0.95) * fade * step(0.0, inner);
	}
}
