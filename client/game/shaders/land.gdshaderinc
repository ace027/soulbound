// The colors of the land. The ground and the grass on it read the same map, so the grass grows out of its own color.
uniform sampler2D noise_map : repeat_enable, filter_linear_mipmap;
uniform vec3 meadow : source_color = vec3(0.50, 0.70, 0.25);
uniform vec3 meadow_deep : source_color = vec3(0.32, 0.58, 0.28);
uniform vec3 gold : source_color = vec3(0.87, 0.77, 0.38);

vec3 land_color(vec2 at) {
	float wide = texture(noise_map, at * 0.0065).r;
	float mid = texture(noise_map, at * 0.021 + 0.37).r;
	vec3 c = mix(meadow_deep, meadow, smoothstep(0.32, 0.62, mid));
	return mix(c, gold, smoothstep(0.50, 0.66, wide + (mid - 0.5) * 0.25) * 0.85);
}
