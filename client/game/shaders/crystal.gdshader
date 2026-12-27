shader_type spatial;
render_mode unshaded, shadows_disabled;
// Aether crystal: cut faces in a few flat tones, lit from inside.
uniform vec3 base_color : source_color = vec3(0.5, 0.9, 1.0);
uniform float power = 1.0;    // 0 once it is dead
instance uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);

void fragment() {
	vec3 n = normalize(cross(dFdy(VERTEX), dFdx(VERTEX)));
	vec3 up = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
	float tone = floor((dot(n, normalize(up + vec3(0.5, 0.0, 0.6))) * 0.5 + 0.5) * 4.0) / 3.0;
	float pulse = 0.94 + 0.06 * sin(TIME * 1.8);
	vec3 live = mix(base_color * 0.62, mix(base_color, vec3(1.0), 0.38), tone) * (0.92 + 0.30 * tone) * pulse;
	vec3 dead = mix(vec3(0.05, 0.06, 0.10), vec3(0.13, 0.14, 0.21), tone);
	ALBEDO = mix(mix(dead, live, power), flash.rgb, flash.a);
}
