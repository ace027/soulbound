shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, cull_disabled;
#include "light.gdshaderinc"
#include "square.gdshaderinc"
// People with painted textures: the same two-tone light as toon, with the picture as the color and its clear parts cut away.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 shade_color : source_color = vec3(0.75, 0.70, 0.85);
uniform float edge = 0.05;
uniform float softness = 0.035;
uniform float shadow_reach = 1.0;    // how much cast shadows darken it; faces take less
uniform float rim = 0.35;
uniform float lift = 0.0;            // brightens very dark cloth so its folds read outdoors
uniform float edge_light = 1.0;      // how much of the square's rim light it takes; faces take none
uniform float sheen = 0.0;           // a soft band of light on leather and hair, only in the square
global uniform vec3 daylight;
global uniform vec3 square_rim_sun;
global uniform vec3 square_rim_sky;
varying flat float here;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void vertex() {
	here = in_square(MODEL_MATRIX[3].xyz);
}

void fragment() {
	vec4 paint = texture(picture, UV);
	ALPHA = paint.a;
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ALBEDO = mix(paint.rgb + lift * (1.0 - paint.rgb), flash.rgb, flash.a);
	float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	EMISSION = ALBEDO * smoothstep(0.62, 0.70, edge_on) * rim * smoothstep(-0.2, 0.6, dot(NORMAL, up)) + flash.rgb * flash.a * 0.6;
	if (here > 0.0) {
		EMISSION += square_rim_sky * daylight * smoothstep(0.64, 0.74, edge_on) * smoothstep(-0.7, 0.4, dot(NORMAL, up)) * edge_light * here;
	}
	ROUGHNESS = 1.0;
}

void light() {
	float cast = mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? shadow_reach : 1.0);
	vec3 soft = toon_light(NORMAL, LIGHT, cast, LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, edge, softness, shade_color);
	if (here > 0.0 && LIGHT_IS_DIRECTIONAL) {
		soft = mix(soft, ramp_light(NORMAL, LIGHT, (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz, cast, LIGHT_COLOR, edge, softness, shade_color), here * step(0.01, edge_light));
		float edge_on = 1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0);
		float open = mix(0.25, 1.0, ATTENUATION) * sunlit * here;
		SPECULAR_LIGHT += square_rim_sun * LIGHT_COLOR / PI * smoothstep(0.62, 0.70, edge_on) * sun_side(NORMAL, LIGHT, VIEW) * edge_light * open;
		SPECULAR_LIGHT += LIGHT_COLOR / PI * smoothstep(0.80, 0.93, dot(NORMAL, normalize(LIGHT + VIEW))) * sheen * open;
	}
	DIFFUSE_LIGHT += soft;
}
