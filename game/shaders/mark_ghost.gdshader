shader_type spatial;
// The figure of light that shows where the soldier will stand, and for the same reason any other body that is not really there.
render_mode unshaded, cull_back, depth_draw_always, shadows_disabled, fog_disabled, blend_premul_alpha;

uniform vec3 tint : source_color = vec3(0.45, 0.95, 1.0);
uniform float brightness = 1.0;
uniform float strength = 1.0;
varying float height;

void vertex() { height = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y; }

void fragment() {
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.2);
	float scan = 0.72 + 0.28 * sin((height * 14.0 - TIME * 0.7) * 6.2831853);
	float lit = (0.10 + 0.95 * rim) * scan;
	ALBEDO = tint * lit * strength * brightness;
	ALPHA = clamp((0.16 + rim * 0.5) * strength, 0.0, 1.0);
}
