shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
#include "square.gdshaderinc"
#include "lawn.gdshaderinc"
// Buildings and things people made. Tiles, stones and planks are painted on from a point's place on the model, so the models need no pictures.
global uniform float night;
uniform vec3 base_color : source_color = vec3(1.0);
uniform vec3 shade_color : source_color = vec3(0.72, 0.68, 0.88);
uniform int pattern = 0;         // 0 plain, 1 roof tiles, 2 stone courses, 3 planks, 4 thatch and hay, 5 window glass
uniform int matter = 0;          // only in the square: 1 stone, 2 wood, 3 cloth, 4 metal, 5 plaster, 6 leaves
uniform float strength = 1.0;
uniform float glow = 0.0;        // how brightly it shines at night
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
varying vec3 at;
varying vec3 face;
varying vec3 stand;       // where the point is in the world
varying vec2 grain_at;    // metres along the wood and across it
varying flat float here;

void vertex() {
	at = VERTEX;
	face = NORMAL;
	stand = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	grain_at = UV;
	here = in_square(MODEL_MATRIX[3].xyz);
}

float some(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

// What stone, wood, cloth, metal and plaster are made of, seen close by.
vec3 define(vec3 c, vec3 n, vec2 p, float far, float bent, vec3 bounce, float blot) {
	float near = 1.0 - smoothstep(10.0, 30.0, far);
	float mid = 1.0 - smoothstep(30.0, 75.0, far);
	if (matter == 1) {
		// Stone: courses of cut blocks, some warm and some cool, gritty, with chipped pale edges.
		float row = floor(p.y / 0.42);
		float x = p.x / 0.85 + some(vec2(row, 3.0));
		vec2 q = vec2(fract(x), fract(p.y / 0.42));
		float block = some(vec2(floor(x), row));
		float joint = min(min(q.x, 1.0 - q.x) * 0.85, min(q.y, 1.0 - q.y) * 0.42);
		float grit = texture(noise_map, p * 1.9).r;
		c = base_color * mix(vec3(0.89, 0.90, 0.97), vec3(1.05, 1.02, 0.97), mix(0.5, block, mid));
		c *= mix(0.93, 1.04, smoothstep(0.36, 0.62, blot));
		c *= mix(1.0, mix(0.90, 1.03, smoothstep(0.34, 0.50, grit)), near);
		c *= 1.0 - 0.20 * smoothstep(0.028, 0.010, joint) * mid;
		c *= 1.0 + 0.09 * smoothstep(0.022, 0.034, joint) * smoothstep(0.070, 0.045, joint) * step(0.5, q.y) * near;
		c *= 1.0 + 0.14 * bent;
	} else if (matter == 2) {
		// Wood: long streaks and a few dark lines that run with the piece, and edges worn pale by hands.
		bool piece = grain_at.x > 2.0;   // one beam or slat; anything else is a panel of upright boards
		vec2 g = piece ? grain_at : p.yx;
		if (piece) c = base_color * mix(0.92, 1.06, some(vec2(floor(g.x / 8.0), 2.0)));
		float streak = texture(noise_map, vec2(g.x * 0.11, g.y * 2.3)).r;
		float line = texture(noise_map, vec2(g.x * 0.05 + 0.4, g.y * 5.5)).r;
		c *= mix(vec3(0.80, 0.75, 0.74), vec3(1.16, 1.11, 1.02), mix(0.55, smoothstep(0.32, 0.68, streak), mid));
		c *= 1.0 - 0.26 * smoothstep(0.045, 0.012, abs(line - 0.47)) * near;
		c *= 1.0 + 0.30 * bent;
	} else if (matter == 3) {
		// Cloth: a woven thread close by, and soft folds.
		vec2 w = p * 95.0;
		float thread = sin(w.x) * sin(w.y);
		c *= 1.0 + 0.075 * thread * (1.0 - smoothstep(2.5, 7.0, far));
		c *= mix(0.92, 1.05, smoothstep(0.35, 0.65, texture(noise_map, vec2(p.x * 0.9, p.y * 0.16)).r));
	} else if (matter == 4) {
		// Metal: it shows a bright sky, a hard horizon and a dark ground.
		float sky = smoothstep(-0.12, 0.02, bounce.y);
		c *= mix(vec3(0.46, 0.42, 0.48), vec3(0.90, 0.88, 0.90), sky) * (1.0 + 0.22 * smoothstep(0.04, 0.12, bounce.y) * smoothstep(0.55, 0.40, bounce.y));
		c *= 1.0 + 0.35 * bent;
	} else if (matter == 5) {
		// Plaster: limewash put on by hand.
		float sweep = texture(noise_map, vec2(p.x * 0.55 + p.y * 0.25, p.y * 0.9)).r;
		c *= mix(vec3(0.955, 0.95, 0.965), vec3(1.02, 1.015, 1.0), smoothstep(0.38, 0.60, sweep));
	} else if (matter == 6) {
		c = lawn(c, 0.75);   // plants in tubs and boxes keep as quiet as the grass
	}
	return c;
}

void fragment() {
	vec3 n = normalize(face);
	vec3 side = normalize(cross(vec3(0.0, 1.0, 0.0), n) + vec3(0.0001, 0.0, 0.0));
	bool flat_top = abs(n.y) > 0.92;
	vec2 p = flat_top ? at.xz : vec2(dot(at, side), at.y / max(length(n.xz), 0.25));
	float far = length(VERTEX);
	float detail = 1.0 - smoothstep(28.0, 85.0, far);
	float blot = texture(noise_map, p * 0.11 + 0.3).r;
	float fine = texture(noise_map, p * vec2(0.45, 0.45)).r;
	vec3 c = base_color * mix(1.0, mix(0.93, 1.045, smoothstep(0.40, 0.60, blot)), strength);
	if (pattern == 1) {
		float row = floor(p.y / 0.30);
		float x = p.x / 0.34 + mod(row, 2.0) * 0.5;
		vec2 q = vec2(fract(x) - 0.5, fract(p.y / 0.30));
		float tile = some(vec2(floor(x), row));
		float lip = q.y - 0.20 * (1.0 - 4.0 * q.x * q.x) * -1.0;   // the rounded lower edge
		float line = smoothstep(0.30, 0.22, lip) * smoothstep(0.02, 0.10, lip);
		c *= mix(1.0, mix(0.90, 1.09, tile), detail);
		c *= 1.0 - 0.32 * line * detail;
		c *= 1.0 + 0.10 * smoothstep(0.75, 1.0, q.y) * detail;
	} else if (pattern == 2) {
		float row = floor(p.y / 0.42);
		float x = p.x / 0.85 + some(vec2(row, 3.0));
		vec2 q = vec2(fract(x), fract(p.y / 0.42));
		float block = some(vec2(floor(x), row));
		float joint = min(min(q.x, 1.0 - q.x) * 0.85, min(q.y, 1.0 - q.y) * 0.42);
		float drawn = step(0.42, block) * smoothstep(0.35, 0.6, blot + block * 0.3);   // only some stones are drawn, the way a painter would
		c *= mix(1.0, mix(0.95, 1.05, block), detail);
		c *= 1.0 - 0.17 * smoothstep(0.030, 0.012, joint) * detail * drawn * strength;
	} else if (pattern == 3) {
		float board = floor(p.x / 0.28);
		c *= mix(1.0, mix(0.90, 1.07, some(vec2(board, 1.0))), detail);
		c *= 1.0 - 0.30 * smoothstep(0.06, 0.02, min(fract(p.x / 0.28), 1.0 - fract(p.x / 0.28))) * detail;
		c *= mix(0.95, 1.04, smoothstep(0.45, 0.55, texture(noise_map, vec2(p.x * 1.6, p.y * 0.12)).r));
	} else if (pattern == 4) {
		c *= mix(0.86, 1.08, smoothstep(0.38, 0.62, texture(noise_map, vec2(p.x * 1.3, p.y * 0.10)).r));
		c *= 1.0 - 0.16 * smoothstep(0.12, 0.0, fract(p.y / 0.9 + fine * 0.25)) * detail;
	} else if (pattern == 5) {
		vec3 glass = mix(vec3(0.36, 0.50, 0.66), vec3(0.72, 0.88, 0.95), smoothstep(-0.02, 0.02, sin((p.x + p.y) * 3.2 + 0.6) - 0.35));
		c = mix(glass, base_color, night);
	}
	if (here > 0.0) {
		// A bevel is where the face turns a lot within a few centimetres.
		float bent = smoothstep(9.0, 22.0, length(fwidth(face)) / max(length(fwidth(at)), 0.0001)) * (1.0 - smoothstep(14.0, 34.0, far));
		vec3 bounce = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.0)).xyz;
		vec3 fine_look = define(c, n, p, far, bent, bounce, blot);
		// Dark where it meets the ground, and on floors and steps where something stands on them.
		float low = smoothstep(0.60, 0.0, at.y);
		float shut = low * 0.70 * (1.0 - smoothstep(0.75, 0.95, n.y));
		if (n.y > 0.85) {
			vec2 contact = contact_at(stand);
			shut = contact.r * (1.0 - smoothstep(0.12, 0.30, abs(stand.y - contact.g)));
		}
		c = mix(c, fine_look * contact_shade(shut), here);
	}
	ALBEDO = c;
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	EMISSION = c * glow * night;
	EMISSION += c * smoothstep(0.70, 0.78, edge_on) * 0.10 * (1.0 - night);
	ROUGHNESS = 1.0;
}

void light() {
	vec3 shade = shade_color * mix(vec3(1.0), shade_tint / vec3(0.46, 0.55, 0.78), 0.6);
	vec3 lit = toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.05, 0.035, shade);
	if (here > 0.0 && LIGHT_IS_DIRECTIONAL) {
		// Cloth and stone turn softly into shade, metal sharply.
		float softness = matter == 3 ? 0.26 : matter == 1 || matter == 5 ? 0.09 : 0.035;
		vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
		lit = mix(lit, ramp_light(NORMAL, LIGHT, up, ATTENUATION, LIGHT_COLOR, 0.05, softness, shade), here);
		float turn = dot(NORMAL, LIGHT);
		float h = dot(NORMAL, normalize(LIGHT + VIEW));
		if (matter == 3) {
			lit += LIGHT_COLOR / PI * 0.42 * smoothstep(0.0, 0.8, -turn) * sunlit * here;   // sun through the cloth
		} else if (matter == 4) {
			SPECULAR_LIGHT += mix(base_color, vec3(1.0), 0.35) * LIGHT_COLOR / PI * (smoothstep(0.90, 0.93, h) * 0.45 + smoothstep(0.975, 0.985, h) * 1.2) * ATTENUATION * sunlit * here;
		} else if (matter == 2) {
			SPECULAR_LIGHT += base_color * LIGHT_COLOR / PI * smoothstep(0.80, 0.97, h) * 0.16 * ATTENUATION * sunlit * here;
		}
	}
	DIFFUSE_LIGHT += lit;
}
