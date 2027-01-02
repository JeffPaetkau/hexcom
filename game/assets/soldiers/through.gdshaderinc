uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
instance uniform vec4 through : source_color, instance_index(13) = vec4(0.0);
instance uniform vec3 sway : instance_index(4) = vec3(0.0);

// Whether something stands before a depth of the view, and not just his own sleeve or the sand at his soles.
float hidden(vec2 uv, float at, mat4 inv_projection) {
	vec4 v = inv_projection * vec4(uv * 2.0 - 1.0, texture(depth_tex, uv).r, 1.0);
	return smoothstep(0.20, 0.35, v.z / v.w - at) * smoothstep(3.0, 6.0, -at);
}
