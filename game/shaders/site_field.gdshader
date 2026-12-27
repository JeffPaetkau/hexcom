// The live fence. By day the field itself is hardly there: the air between the wires shivers, and in an alarm it reddens.
shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
uniform float alarm = 0.0;

void fragment() {
	float h = UV.y;
	float edge = exp(-h * 26.0) + exp(-(1.0 - h) * 30.0);
	float n = texture(noise_map, vec2(UV.x * 0.11 + TIME * 0.021, h * 0.35 - TIME * 0.05)).g;
	float n2 = texture(noise_map, vec2(UV.x * 0.31 - TIME * 0.034, h * 0.9)).r;
	float lines = 0.5 + 0.5 * sin(h * 95.0 - TIME * 2.6);
	lines = mix(lines, 0.5, clamp(fwidth(h) * 40.0, 0.0, 1.0));
	// The middle is all but clear: what matters is who stands behind it.
	float veil = 0.012 + 0.045 * smoothstep(0.25, 1.0, n * 0.65 + n2 * 0.45) * (0.45 + 0.55 * lines);
	vec3 hue = mix(vec3(0.62, 0.78, 0.90), vec3(1.0, 0.10, 0.04), alarm);
	ALBEDO = hue * (veil * 0.55 + edge * 0.05) * mix(1.0, 2.0, alarm);
	ALPHA = 1.0;
}
