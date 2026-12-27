// Window glass: dark and reflecting outside, with the room's lamp just to be made out behind it. When its wall is cut down to look in, the pane stays in its
// frame as a breath of itself, enough to tell that there is one and not enough to hide who is behind it. UV below nought is broken glass: teeth and splinters.
shader_type spatial;
render_mode blend_mix, cull_disabled, diffuse_burley, specular_schlick_ggx, depth_draw_never;

uniform float alarm = 0.0;
uniform float glow_scale = 1.0;
instance uniform float cut_at = 100.0;
instance uniform vec3 glow : source_color = vec3(1.0, 0.75, 0.45);

void fragment() {
	float rim = 1.0 - abs(dot(NORMAL, VIEW));
	float open = smoothstep(2.6, 1.4, cut_at);
	ROUGHNESS = 0.06;
	SPECULAR = 0.7;
	// Blinds: the light comes through in bars, stronger low down.
	float bars = smoothstep(0.32, 0.42, abs(fract(UV.y * 9.0) - 0.5) + 0.06);
	if (UV.x < -0.5) {
		// Broken edges are bright whichever way they lie.
		ALBEDO = vec3(0.27, 0.31, 0.305);
		ALPHA = 0.62;
	} else {
		ALBEDO = mix(vec3(0.045, 0.05, 0.05), vec3(0.24, 0.29, 0.29), open);
		ALPHA = mix(mix(0.55, 0.92, pow(rim, 3.0)), mix(0.20, 0.60, pow(rim, 3.0)), open);
		EMISSION = mix(glow, vec3(1.0, 0.08, 0.04), alarm * 0.6) * (0.05 + 0.10 * bars * UV.y) * glow_scale * (1.0 - open);
	}
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
