shader_type spatial;
// toon.gdshader for a whole group of characters in one draw.
#include "res://shaders/skin.gdshaderinc"
uniform sampler2DArray detail_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
// Color and detail layer, by body part and character number.
uniform sampler2D look_tex : filter_nearest, repeat_disable;
uniform int part = 0;
varying flat vec4 look;

void vertex() {
	ivec2 who = member(INSTANCE_ID);
	pose(who.x, CUSTOM0, VERTEX, NORMAL);
	look = texelFetch(look_tex, ivec2(part, who.y), 0);
}

void fragment() {
	vec3 detail = texture(detail_tex, vec3(UV, look.a)).rgb;
	ALBEDO = look.rgb * mix(vec3(0.75), vec3(1.1), detail);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	EMISSION = ALBEDO * smoothstep(0.35, 0.45, rim) * 0.5;
	ROUGHNESS = 1.0;
	SPECULAR = 0.0;
}

void light() {
	float lit = smoothstep(0.0, 0.06, dot(NORMAL, LIGHT)) * ATTENUATION;
	DIFFUSE_LIGHT += lit * LIGHT_COLOR / PI;
}
