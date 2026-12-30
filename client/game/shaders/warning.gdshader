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
uniform int spots = 0;               // places inside that it leaves alone, for a blow on a whole lair
uniform vec4 spot[12];               // where one begins, its length or radius, and half its width, which is 0 for a circle
uniform vec2 spot_way[12];           // which way a lane runs
uniform vec3 safe_tint : source_color = vec3(0.62, 0.95, 1.0);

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
	float safe = -1000.0;    // meters inside a place it leaves alone
	for (int i = 0; i < spots; i++) {
		vec2 off = UV - spot[i].xy;
		float on = dot(off, spot_way[i]);
		float side = abs(off.x * spot_way[i].y - off.y * spot_way[i].x);
		safe = max(safe, spot[i].w > 0.0 ? min(spot[i].w - side, min(on, spot[i].z - on)) : spot[i].z - length(off));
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
	if (safe > 0.0) {
		// Its edge is a double line, so it can be told from the rest without any color.
		float line = max(1.0 - smoothstep(0.16, 0.24, safe), (1.0 - smoothstep(0.06, 0.12, abs(safe - 0.6))));
		ALBEDO = safe_tint;
		ALPHA = (0.10 + line * 0.8) * fade * step(0.0, inner);
	} else {
	ALBEDO = mix(tint, vec3(1.0, 0.93, 0.75), max(front * 0.8, glyph * 0.6));
	ALBEDO = mix(ALBEDO, edge_tint, edge * bold);
	ALPHA = clamp(0.16 + inside * 0.22 + front * 0.4 + edge * 0.75 + glyph * 0.35, 0.0, 0.95) * fade * step(0.0, inner);
	}
	}
}
