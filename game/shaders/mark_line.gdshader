shader_type spatial;
// Thin lines in the air: sight lines and the throw. Ribbons turned to the viewer, dimmed rather than hidden behind things.
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform float half_width = 0.022;
uniform float behind = 0.22;        // how much is left of it behind things

varying float along;
varying float across;
varying flat vec2 pattern;          // x: 0 solid, 1 dashed, 2 dotted. y: 0 still, 0.5 runs, 1 runs and keeps to its right, so two ways between two people never cover each other
varying float wide;

void vertex() {
	vec3 at = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 run = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 out_ = normalize(cross(run, normalize(at)));
	float px = -at.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float w = max(half_width, px * 0.95);
	wide = w / (w * 4.0);
	at += out_ * (UV.y * 4.0 + (UV2.y > 0.9 ? 2.4 : 0.0)) * w;
	along = UV.x;
	across = UV.y;
	pattern = UV2;
	POSITION = PROJECTION_MATRIX * vec4(at, 1.0);
	VERTEX = at;
}

void fragment() {
	float d = abs(across);
	float core = 1.0 - smoothstep(wide * 0.7, wide * 1.2, d);
	float halo = exp(-d * 5.0) * (1.0 - smoothstep(0.7, 1.0, d));
	float run = along - TIME * 3.0 * step(0.1, pattern.y);
	float on = 1.0;
	if (pattern.x > 1.5) on = smoothstep(0.30, 0.24, abs(fract(along * 2.6) - 0.5));
	else if (pattern.x > 0.5) on = smoothstep(0.33, 0.30, abs(fract(run * 0.8) - 0.5));
	float pulse = pattern.x < 1.5 ? pow(fract(run * 0.22), 8.0) : 0.0;

	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float hidden = smoothstep(0.02, 0.12, v.z / v.w - VERTEX.z);
	float k = on * COLOR.a * strength * mix(1.0, behind, hidden);
	ALBEDO = (mix(COLOR.rgb, vec3(1.0), 0.08) * core * (1.0 + 1.6 * pulse) + COLOR.rgb * halo * 0.34) * k * brightness;
	ALPHA = clamp((core * 0.85 + halo * 0.25) * k, 0.0, 1.0);
}
