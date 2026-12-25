// Window glass: dark and reflecting outside, with the room's lamp glowing through it.
shader_type spatial;
render_mode blend_mix, cull_disabled, diffuse_burley, specular_schlick_ggx, depth_draw_never;

uniform float alarm = 0.0;
uniform float glow_scale = 1.0;
instance uniform float cut_at = 100.0;
instance uniform vec3 glow : source_color = vec3(1.0, 0.75, 0.45);

varying float high;

void vertex() { high = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y; }

void fragment() {
	if (high > cut_at) discard;
	float rim = 1.0 - abs(dot(NORMAL, VIEW));
	ALBEDO = vec3(0.05, 0.07, 0.08);
	ROUGHNESS = 0.06;
	SPECULAR = 0.7;
	ALPHA = mix(0.42, 0.85, pow(rim, 3.0));
	// Blinds: the light comes through in bars, stronger low down.
	float bars = smoothstep(0.32, 0.42, abs(fract(UV.y * 9.0) - 0.5) + 0.06);
	EMISSION = mix(glow, vec3(1.0, 0.08, 0.04), alarm * 0.6) * (0.30 + 0.55 * bars * UV.y) * 0.85 * glow_scale;
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
