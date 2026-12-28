shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled, world_vertex_coords;
#include "light.gdshaderinc"
#include "land.gdshaderinc"
#include "square.gdshaderinc"
#include "lawn.gdshaderinc"
// Everything that covers the ground in tufts: grass, wheat and small flowers. The patches follow the player; each tuft finds its own height, lean and
// color from the land's maps, so nothing has to be planted ahead. COLOR.r is how far up the blade a point is, COLOR.g a number for each blade, COLOR.b marks ears and petals.
global uniform vec3 walker;   // whoever is pushing through the grass
global uniform float gust;
uniform int kind = 0;           // 0 grass, 1 wheat, 2 flowers
uniform float near_end = 0.0;   // grows in from this distance; 0 for the patches around the player
uniform float reach = 62.0;     // and shrinks into the ground before this one
varying vec3 tone;
varying vec3 up;
varying flat float here;

float some(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	vec2 home = root.xz;
	vec4 m = land_mask(home);
	up = land_normal(home);
	float pick = some(floor(home * 16.0));
	here = in_square(root);
	float far = distance(root.xz, CAMERA_POSITION_WORLD.xz);
	float size = 1.0 - smoothstep(reach * 0.72, reach, far);
	if (near_end > 0.0) { size *= smoothstep(near_end * 0.72, near_end, far); }
	float cover = max(max(m.r, m.b), m.a);
	float standing = size;
	if (kind == 1) {
		size *= step(0.35 + pick * 0.3, m.g) * step(cover, 0.4);
	} else {
		size *= step(m.g, 0.35 + pick * 0.3) * (1.0 - cover * 0.6) * step(cover, 0.35 + pick * 0.25) * step(0.80, up.y);
	}
	if (kind == 2) {
		size *= step(0.56, textureLod(noise_map, home * 0.031 + 0.7, 0.0).r + (pick - 0.5) * 0.10);
	}
	root.y = land_height(home);
	if (size < 0.02) {
		VERTEX = root - vec3(0.0, 5.0, 0.0);
	} else {
		float t = COLOR.r;
		vec3 p = root + (VERTEX - MODEL_MATRIX[3].xyz) * vec3(1.0, size, 1.0);
		float blow = textureLod(noise_map, home * 0.012 - vec2(TIME * 0.045, TIME * 0.02), 0.0).r;
		float flutter = sin(TIME * 3.1 + home.x * 1.7 + home.y * 1.3 + COLOR.g * 6.3) * 0.035;
		float bend = (kind == 1 ? 0.55 : 1.0) * gust;
		p.xz += vec2(0.85, 0.35) * ((blow - 0.38) * 0.75 + flutter) * t * t * bend;
		vec2 away = p.xz - walker.xz;
		float push = smoothstep(0.85, 0.15, length(away)) * smoothstep(1.2, 0.4, abs(root.y - walker.y));
		p.xz += normalize(away + 0.0001) * push * 0.35 * t;
		p.y -= push * 0.18 * t;
		VERTEX = p;
		vec3 land = land_color(home);
		if (kind == 1) {
			vec3 field = ripe * mix(0.90, 1.10, smoothstep(0.40, 0.62, blow));
			tone = mix(field * 0.62, mix(field, vec3(1.0, 0.90, 0.55), COLOR.b * 0.45 + 0.1 * COLOR.g), t);
		} else {
			tone = mix(land * 0.93, mix(land * 1.10, vec3(1.0, 0.93, 0.56), 0.22 + 0.12 * COLOR.g), t * t);
			tone *= 1.0 + smoothstep(0.52, 0.68, blow) * t * 0.22;
			if (kind == 2 && COLOR.b > 0.5) {
				float hue = fract(pick * 7.0);
				tone = hue < 0.45 ? vec3(1.0, 0.98, 0.94) : hue < 0.72 ? vec3(1.0, 0.62, 0.66) : hue < 0.88 ? vec3(0.62, 0.66, 1.0) : vec3(1.0, 0.80, 0.30);
			}
		}
	}
	if (here > 0.0 && size >= 0.02 && kind != 1) {
		// One quiet lawn: blades nearly the color of the ground they grow from, and paler flowers.
		vec3 quiet = lawn(land_color(home), 1.0) * mix(0.95, 1.07, COLOR.r * COLOR.r);
		tone = mix(tone, mix(quiet, tone, kind == 2 && COLOR.b > 0.5 ? 0.62 : 0.16), here);
		tone *= contact_shade(contact_at(root).r * (1.0 - 0.75 * COLOR.r) * here);
	}
	NORMAL = up;
}

void fragment() {
	ALBEDO = tone;
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
	ROUGHNESS = 1.0;
}

void light() {
	vec3 lit = toon_light(NORMAL, LIGHT, ATTENUATION, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, 0.25, 0.22, shade_tint);
	if (here > 0.0 && LIGHT_IS_DIRECTIONAL) lit = mix(lit, ramp_light(NORMAL, LIGHT, NORMAL, ATTENUATION, LIGHT_COLOR, 0.25, 0.22, shade_tint), here);
	DIFFUSE_LIGHT += lit;
}
