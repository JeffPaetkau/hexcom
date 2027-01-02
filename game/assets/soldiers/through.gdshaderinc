uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
instance uniform vec4 through : source_color, instance_index(13) = vec4(0.0);
instance uniform vec4 stands : instance_index(14) = vec4(0.0, 0.0, 0.0, 1.8);   // where his feet are, and how high his head
instance uniform vec3 sway : instance_index(4) = vec3(0.0);

// Whether a thing stands before a depth of the view: one that comes up to his knees at least, and not his own sleeve, the grass or a stone at his boots.
float hidden(vec2 uv, float at, mat4 inv_projection, mat4 inv_view) {
	vec4 v = inv_projection * vec4(uv * 2.0 - 1.0, textureLod(depth_tex, uv, 0.0).r, 1.0);
	v /= v.w;
	return smoothstep(0.40, 0.55, v.z - at) * smoothstep(0.45, 0.60, (inv_view * v).y - stands.y) * smoothstep(3.0, 6.0, -at);
}

// How much of him is hidden, by six places on him: nothing is drawn for a boot or an elbow.
float share(mat4 projection, mat4 view, mat4 inv_projection, mat4 inv_view) {
	float much = 0.0;
	for (int i = 0; i < 6; i++) {
		float side = i == 2 ? -0.18 : i == 3 ? 0.18 : 0.0;
		float up = i == 0 ? 0.2 : i == 1 ? 0.42 : i < 4 ? 0.68 : i == 4 ? 0.80 : 0.95;
		vec3 at = (view * vec4(stands.xyz + vec3(0.0, up * stands.w, 0.0), 1.0)).xyz + vec3(side, 0.0, 0.0);
		vec4 clip = projection * vec4(at, 1.0);
		vec2 uv = clip.xy / clip.w * 0.5 + 0.5;
		much += any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0))) ? 0.0 : hidden(uv, at.z, inv_projection, inv_view);
	}
	return smoothstep(1.6, 2.4, much);
}
