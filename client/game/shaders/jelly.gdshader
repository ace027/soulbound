shader_type spatial;
render_mode ambient_light_disabled, specular_disabled, depth_prepass_alpha, cull_back;
#include "light.gdshaderinc"
// Clear living jelly: see-through where you look straight in, thick and dark along its outline, with light gathering at its foot and stars inside.
uniform vec3 base_color : source_color = vec3(0.2, 0.8, 0.75);
uniform vec3 deep_color : source_color = vec3(0.05, 0.45, 0.55);
uniform vec3 light_color : source_color = vec3(0.62, 1.0, 0.93);
uniform vec3 shade_color : source_color = vec3(0.72, 0.78, 0.95);
uniform vec3 ink : source_color = vec3(0.03, 0.27, 0.36);
uniform float tall = 0.63;
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);
varying float up_share;

void vertex() { up_share = clamp(VERTEX.y / tall, 0.0, 1.0); }

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 c = mix(base_color, deep_color, smoothstep(0.35, 1.0, up_share) * 0.75);
	c = mix(c, light_color, smoothstep(0.42, 0.0, up_share) * 0.55);
	float turned = abs(dot(normalize(cross(dFdx(VERTEX), dFdy(VERTEX))), VIEW));   // the true slope: a squashed body bends its stored normals too far
	float rim = smoothstep(0.52, 0.44, facing) * smoothstep(0.85, 0.65, turned);            // a clear lighter band, as in cel-painted glass
	float line = smoothstep(6.5, 4.5, facing / max(fwidth(facing), 0.0001)) * step(facing, 0.35) * smoothstep(0.50, 0.30, turned);   // and the drawn outline, as thin on a flat puddle as on a round drop
	c = mix(c, light_color, rim * 0.55);
	c = mix(c, ink, line * 0.85);
	ALBEDO = mix(c, flash.rgb, flash.a);
	EMISSION = ALBEDO * 0.10 + flash.rgb * flash.a * 0.5;
	// The Drift lies inside it, deepest near the top where the jelly is thick.
	float deep = smoothstep(0.15, 0.75, up_share) * smoothstep(0.30, 0.75, facing);
	EMISSION += drift((INV_VIEW_MATRIX * vec4(-VIEW, 0.0)).xyz, length(VERTEX)) * (0.30 + deep) * (1.0 - line);
	ALBEDO *= 1.0 - 0.45 * deep;
	ALPHA = mix(mix(0.80, 0.90, rim), 1.0, line);
	ROUGHNESS = 1.0;
}

void light() {
	DIFFUSE_LIGHT += toon_light(NORMAL, LIGHT, mix(1.0, ATTENUATION, LIGHT_IS_DIRECTIONAL ? 0.6 : 1.0), LIGHT_COLOR, LIGHT_IS_DIRECTIONAL, -0.05, 0.05, shade_color);
}
