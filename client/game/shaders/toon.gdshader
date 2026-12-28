shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
#include "soul.gdshaderinc"
#include "square.gdshaderinc"
// Creatures and things made of parts.
uniform vec3 base_color : source_color = vec3(1.0);
uniform vec3 shade_color : source_color = vec3(0.75, 0.70, 0.85);   // multiplies the base color in shade
uniform float edge = 0.05;
uniform float softness = 0.035;
uniform float shadow_reach = 1.0;    // how much cast shadows darken it; faces take less
uniform float rim = 0.35;
uniform float shine = 0.0;           // a sharp highlight for metal, a band for hair
uniform float shine_size = 0.08;
uniform float glow = 0.0;
uniform bool soul = false;           // on for living things, whose shade opens onto the Drift
uniform int matter = 0;              // only in the square: 1 stone, 2 wood, 3 cloth, 4 metal
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
global uniform vec3 daylight;
global uniform vec3 sun_way;
global uniform vec3 square_rim_sun;
global uniform vec3 square_rim_sky;
varying flat float here;
varying float away;                  // metres from the eye
varying vec3 at;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void vertex() {
	away = length((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz);
	here = soul ? 0.0 : in_square(MODEL_MATRIX[3].xyz);
	at = VERTEX;
}

void fragment() {
	ALBEDO = mix(base_color, flash.rgb, flash.a);
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float toward_sky = smoothstep(-0.2, 0.6, dot(NORMAL, up));
	EMISSION = ALBEDO * ((soul ? 0.0 : smoothstep(0.62, 0.70, edge_on) * rim * toward_sky) + glow) + flash.rgb * flash.a * 0.6;
	if (soul) EMISSION += soul_rim(NORMAL, VIEW, up);
	if (here > 0.0) {
		vec3 c = ALBEDO;
		if (matter == 1) {
			float blot = texture(noise_map, vec2(at.x + at.z * 0.7, at.y) * 0.35).r;
			float grit = texture(noise_map, vec2(at.x - at.z, at.y * 1.3) * 2.1).r;
			c *= mix(vec3(0.90, 0.90, 0.95), vec3(1.05, 1.03, 0.98), smoothstep(0.36, 0.62, blot)) * mix(0.93, 1.03, smoothstep(0.35, 0.55, grit));
			c *= contact_shade(0.55 * smoothstep(0.55, 0.0, at.y));
		} else if (matter == 4) {
			vec3 bounce = (INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.0)).xyz;
			c *= mix(0.56, 0.92, smoothstep(-0.25, -0.05, bounce.y)) * mix(1.0, 1.20, smoothstep(0.02, 0.10, bounce.y) * smoothstep(0.62, 0.45, bounce.y));
		}
		ALBEDO = mix(ALBEDO, c, here);
		float skyward = smoothstep(-0.6, 0.5, dot(NORMAL, up));
		EMISSION += square_rim_sky * daylight * smoothstep(0.66, 0.74, edge_on) * skyward * min(rim * 1.6, 1.0) * here;
	}
	ROUGHNESS = 1.0;
}

void light() {
	float cast = mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? shadow_reach : 1.0);
	vec3 soft;
	if (soul && LIGHT_IS_DIRECTIONAL) {
		float lit = soul_lit(NORMAL, LIGHT, cast, edge, softness);
		soft = soul_paint(lit, shade_color, LIGHT_COLOR);
		SPECULAR_LIGHT += soul_window(NORMAL, LIGHT, lit, edge, softness, LIGHT_COLOR, (INV_VIEW_MATRIX * vec4(-VIEW, 0.0)).xyz, away);
	} else {
		soft = toon_light(NORMAL, LIGHT, cast, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, edge, softness, shade_color);
	}
	if (here > 0.0 && LIGHT_IS_DIRECTIONAL) {
		soft = mix(soft, ramp_light(NORMAL, LIGHT, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz, cast, LIGHT_COLOR, edge, softness, shade_color), here);
		float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
		SPECULAR_LIGHT += square_rim_sun * LIGHT_COLOR / PI * smoothstep(0.62, 0.70, edge_on) * sun_side(NORMAL, LIGHT, VIEW) * cast * min(rim * 1.6, 1.0) * sunlit * here;
	}
	DIFFUSE_LIGHT += soft;
	if (LIGHT_IS_DIRECTIONAL && shine > 0.0) {
		float h = dot(NORMAL, normalize(LIGHT + VIEW));
		DIFFUSE_LIGHT += smoothstep(1.0 - shine_size, 1.0 - shine_size * 0.7, h) * shine * cast * LIGHT_COLOR / PI;
	}
}
