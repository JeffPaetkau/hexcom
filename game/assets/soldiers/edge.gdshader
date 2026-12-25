// The line round a hologram: the same man swollen by a few pixels, drawn only outside him.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 7;

instance uniform vec4 edge : source_color = vec4(1.0, 0.45, 0.15, 1.0);
instance uniform float edge_width = 2.2;

void vertex() {
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	vec2 n = (PROJECTION_MATRIX * vec4(normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), 0.0)).xy;
	clip.xy += normalize(n + vec2(1e-5)) * edge_width * 2.0 / VIEWPORT_SIZE.y * vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0) * clip.w;
	POSITION = clip;
}

void fragment() {
	ALBEDO = edge.rgb;
	ALPHA = edge.a;
}
