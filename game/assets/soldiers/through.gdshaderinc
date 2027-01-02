uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
instance uniform vec4 through : source_color, instance_index(13) = vec4(0.0);
instance uniform vec3 sway : instance_index(4) = vec3(0.0);

// Whether something stands before a depth of the view: a thing that comes up to his knees at least, and not his own sleeve, the grass or a stone at his boots.
float hidden(vec2 uv, float at, mat4 inv_projection, mat4 inv_view, float feet) {
	vec4 v = inv_projection * vec4(uv * 2.0 - 1.0, texture(depth_tex, uv).r, 1.0);
	v /= v.w;
	return smoothstep(0.40, 0.55, v.z - at) * smoothstep(0.45, 0.60, (inv_view * v).y - feet) * smoothstep(3.0, 6.0, -at);
}
