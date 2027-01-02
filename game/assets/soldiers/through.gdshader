// A man behind something, seen through it: first his whole shape is noted in the stencil, each dot of it once, with a breath of colour where he is hidden.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_back, shadows_disabled, fog_disabled;
stencil_mode read, write, compare_not_equal, 7;
#include "through.gdshaderinc"

void vertex() { VERTEX += sway * COLOR.r; }

void fragment() {
	ALBEDO = through.rgb;
	ALPHA = through.a * 0.16 * hidden(FRAGCOORD.xy / VIEWPORT_SIZE, VERTEX.z, INV_PROJECTION_MATRIX, INV_VIEW_MATRIX, NODE_POSITION_WORLD.y);
}
