shader_type spatial;
// fx_dust under a roof.
render_mode cull_front, depth_test_disabled, depth_draw_never, unshaded, fog_disabled, shadows_disabled;

#define ROOM
#include "fx_dust.gdshaderinc"
