// Lettering, stripes, stains and screens, laid a few millimetres off whatever they are on.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D sheet : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
// How much of the sky it lies under, as site_kit has it: in a room, some; in a room with the lamps out, next to none.
uniform float sky = 1.0;
instance uniform float cut_at = 100.0;
instance uniform float fade = 0.0;

void fragment() {
	if (UV2.x > cut_at) discard;
	vec4 mark = texture(sheet, UV);
	ALBEDO = mark.rgb * COLOR.rgb * COLOR.rgb;
	ALPHA = mark.a * COLOR.a * (1.0 - fade);
	ROUGHNESS = 0.75;
	SPECULAR = 0.3;
	AO = sky;
	EMISSION = mark.rgb * COLOR.rgb * UV2.y;
}
