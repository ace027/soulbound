shader_type spatial;
render_mode ambient_light_disabled, specular_disabled;
#include "light.gdshaderinc"
// Characters, creatures and things made of parts.
uniform vec3 base_color : source_color = vec3(1.0);
uniform vec3 shade_color : source_color = vec3(0.75, 0.70, 0.85);   // multiplies the base color in shade
uniform float edge = 0.05;
uniform float softness = 0.035;
uniform float shadow_reach = 1.0;    // how much cast shadows darken it; faces take less
uniform float rim = 0.35;
uniform float shine = 0.0;           // a sharp highlight for metal, a band for hair
uniform float shine_size = 0.08;
uniform float glow = 0.0;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void fragment() {
	ALBEDO = mix(base_color * COLOR.rgb, flash.rgb, flash.a);   // models may paint tints onto their color
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float toward_sky = smoothstep(-0.2, 0.6, dot(NORMAL, up));
	EMISSION = ALBEDO * (smoothstep(0.62, 0.70, edge_on) * rim * toward_sky + glow) + flash.rgb * flash.a * 0.6;
	ROUGHNESS = 1.0;
}

void light() {
	float cast = mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? shadow_reach : 1.0);
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, cast, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, edge, softness, shade_color);
	if (LIGHT_IS_DIRECTIONAL && shine > 0.0) {
		float h = dot(NORMAL, normalize(LIGHT + VIEW));
		DIFFUSE_LIGHT += smoothstep(1.0 - shine_size, 1.0 - shine_size * 0.7, h) * shine * cast * LIGHT_COLOR / PI;
	}
}
