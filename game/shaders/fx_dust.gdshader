shader_type spatial;
// The dust of a bang, walked through step by step. Its plan says how far every place is from the bang by the way the air goes, so it fills a corridor along its length,
// goes round corners and never through a wall. Thick and dark about the middle, thinner the further out; and lit from one side, with its own shadow in it.
render_mode cull_front, depth_test_disabled, depth_draw_never, specular_disabled;

#include "fx_dust.gdshaderinc"
