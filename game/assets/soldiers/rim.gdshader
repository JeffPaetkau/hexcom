// A thin bright edge round a solid man, for the cursor.
shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled, fog_disabled;

instance uniform vec4 edge : source_color = vec4(1.0);
instance uniform float edge_width = 2.5;

void vertex() {
	vec4 clip = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	vec2 n = (PROJECTION_MATRIX * vec4(normalize(MODELVIEW_NORMAL_MATRIX * NORMAL), 0.0)).xy;
	clip.xy += normalize(n + vec2(1e-5)) * edge_width * 2.0 / VIEWPORT_SIZE.y * vec2(VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0) * clip.w;
	POSITION = clip;
}

void fragment() { ALBEDO = edge.rgb * 1.4; }
