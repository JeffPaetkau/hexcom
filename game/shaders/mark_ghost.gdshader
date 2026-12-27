shader_type spatial;
// The pale figure that shows where the soldier will stand, and for the same reason any other body that is not really there.
render_mode unshaded, cull_back, depth_draw_always, shadows_disabled, fog_disabled, blend_premul_alpha;

uniform vec3 tint : source_color = vec3(0.45, 0.95, 1.0);
uniform float brightness = 1.0;
uniform float strength = 1.0;

void fragment() {
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);
	float lit = 0.14 + 0.36 * rim;
	ALBEDO = tint * lit * strength * min(brightness, 1.3);
	ALPHA = clamp((0.22 + rim * 0.38) * strength, 0.0, 1.0);
}
