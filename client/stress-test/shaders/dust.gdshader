shader_type spatial;
// Every puff of dust in one draw. UV2 holds the cloud, then the puff's number. Follows DustCloud.Puff in the shared library.
render_mode unshaded, blend_mix, shadows_disabled;
#include "res://shaders/list.gdshaderinc"
// Middle and spread in metres, then when it began.
uniform sampler2D cloud_tex : filter_nearest, repeat_disable;
uniform float now = 0.0;
uniform float life = 1.4;
uniform int puffs = 12;
varying flat float opacity;

void vertex() {
	int cloud = int(UV2.x + 0.5), puff = int(UV2.y + 0.5);
	vec4 middle = texelFetch(cloud_tex, ivec2(cloud, 0), 0);
	float t = clamp((now - texelFetch(cloud_tex, ivec2(cloud, 1), 0).x) / life, 0.0, 1.0);
	float angle = float(puff) * 2.39996, far = sqrt((float(puff) + 0.5) / float(puffs)) * (middle.w + 1.2 * t);
	vec3 at = middle.xyz + vec3(cos(angle) * far, 0.3 + (0.4 + 0.1 * float(puff % 5)) * 2.0 * t, sin(angle) * far);
	opacity = 0.55 * (1.0 - t) * min(1.0, t * 12.0);
	float radius = opacity > 0.0 ? 0.5 + 1.1 * t : 0.0;
	VERTEX = at + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * radius;
}

void fragment() {
	ALBEDO = linear(vec3(0.62, 0.55, 0.46));
	ALPHA = opacity * clamp(1.0 - length(UV - vec2(0.5)) * 2.0, 0.0, 1.0);
}
