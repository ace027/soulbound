// Reads one character's bones from the texture that pose.glsl fills. The result is
// already in battlefield coordinates, so the instance transform stays empty.
uniform sampler2D pose_tex : filter_nearest, repeat_disable;
// Which characters this group draws: pose row, then character number.
uniform sampler2D list_tex : filter_nearest, repeat_disable;
instance uniform int group = 0;

ivec2 member(int copy) {
	return ivec2(texelFetch(list_tex, ivec2(copy, group), 0).xy + 0.5);
}

// skin holds the two bones' first texels, then their weights.
void pose(int row, vec4 skin, inout vec3 vertex, inout vec3 normal) {
	int bone = int(skin.x + 0.5);
	vec4 x = texelFetch(pose_tex, ivec2(bone, row), 0) * skin.z;
	vec4 y = texelFetch(pose_tex, ivec2(bone + 1, row), 0) * skin.z;
	vec4 z = texelFetch(pose_tex, ivec2(bone + 2, row), 0) * skin.z;
	if (skin.w > 0.0) {
		bone = int(skin.y + 0.5);
		x += texelFetch(pose_tex, ivec2(bone, row), 0) * skin.w;
		y += texelFetch(pose_tex, ivec2(bone + 1, row), 0) * skin.w;
		z += texelFetch(pose_tex, ivec2(bone + 2, row), 0) * skin.w;
	}
	vec4 v = vec4(vertex, 1.0);
	vertex = vec3(dot(x, v), dot(y, v), dot(z, v));
	normal = normalize(vec3(dot(x.xyz, normal), dot(y.xyz, normal), dot(z.xyz, normal)));
}
