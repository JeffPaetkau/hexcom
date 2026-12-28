// Lettering, stripes, stains and screens, laid a few millimetres off whatever they are on.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D sheet : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
// How much of the sky it lies under, as site_kit has it: in a room, some; in a room with the lamps out, next to none.
uniform float sky = 1.0;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
instance uniform float cut_at = 100.0;
instance uniform float fade = 0.0;

varying vec3 world_at;

void vertex() { world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	if (UV2.x > cut_at) discard;
	vec4 mark = vec4(1.0);
	float glow = UV2.y;
	if (UV2.y > -0.5) mark = texture(sheet, UV);
	else {
		// Not off the sheet: a soft round soiling with a ragged rim (Kit.Blot).
		glow = 0.0;
		float grain = texture(noise_map, world_at.xz * 0.9 + world_at.y * vec2(0.67, 0.61)).g;
		mark.a = smoothstep(0.0, 0.75, 1.0 - length(UV * 2.0 - 1.0) + (grain - 0.5) * 0.7);
	}
	ALBEDO = mark.rgb * COLOR.rgb * COLOR.rgb;
	ALPHA = mark.a * COLOR.a * (1.0 - fade);
	ROUGHNESS = 0.75;
	SPECULAR = 0.3;
	AO = sky;
	EMISSION = mark.rgb * COLOR.rgb * glow;
}
