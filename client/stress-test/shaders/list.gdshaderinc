// Finds which thing a copy is. Each group reads its own stretch of one long list, which DrawList.cs fills every frame.
uniform sampler2D list_tex : filter_nearest, repeat_disable;
instance uniform int first = 0;

int listed(int copy) {
	int at = first + copy;
	return int(texelFetch(list_tex, ivec2(at & 255, at >> 8), 0).x + 0.5);
}

vec3 linear(vec3 srgb) {
	return mix(pow((srgb + vec3(0.055)) / 1.055, vec3(2.4)), srgb / 12.92, lessThan(srgb, vec3(0.04045)));
}
