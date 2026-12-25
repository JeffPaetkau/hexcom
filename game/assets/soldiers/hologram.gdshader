// A man drawn as a flat hologram: each pixel once, whatever lies behind it in him. Leaves its mark in the stencil for the edge.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 7;

instance uniform vec4 tint : source_color = vec4(1.0, 0.4, 0.1, 0.2);
instance uniform float drift = 1.0;

void fragment() {
	float line = 0.5 + 0.5 * sin(FRAGCOORD.y * 1.6 - TIME * 5.0 * drift);
	ALBEDO = tint.rgb * (0.75 + 0.5 * line);
	ALPHA = tint.a * (0.55 + 0.6 * line);
}
