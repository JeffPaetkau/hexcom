// The dark under a man: one flat sheet with four soft blots, one a boot and two for his body. x, z, size and strength each.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

instance uniform vec4 left = vec4(0.0);
instance uniform vec4 right = vec4(0.0);
instance uniform vec4 hips = vec4(0.0);
instance uniform vec4 chest = vec4(0.0);
instance uniform vec2 slope = vec2(0.0);

varying vec2 at;

void vertex() {
	at = VERTEX.xz;
	VERTEX.y += dot(slope, at);
	vec3 v = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	VERTEX = v;
	POSITION = PROJECTION_MATRIX * vec4(v * (1.0 - 0.12 / max(length(v), 0.1)), 1.0);
	NORMAL = MODELVIEW_NORMAL_MATRIX * NORMAL;
}

float blot(vec4 b) {
	float d = length(at - b.xy) / max(b.z, 0.001);
	float f = clamp(1.0 - d, 0.0, 1.0);
	return b.w * f * f * (3.0 - 2.0 * f);
}

void fragment() {
	ALBEDO = vec3(0.018, 0.017, 0.016);
	ALPHA = 1.0 - (1.0 - blot(left)) * (1.0 - blot(right)) * (1.0 - blot(hips)) * (1.0 - blot(chest));
}
