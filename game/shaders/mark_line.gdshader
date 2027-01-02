shader_type spatial;
// Thin lines in the air: sight lines and the throw. Ribbons turned to the viewer, dimmed rather than hidden behind things.
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform float brightness = 1.0;
uniform float strength = 1.0;
uniform float half_width = 0.014;
uniform float least = 0.95;         // and never less than this many dots of the screen to each side
uniform float behind = 0.22;        // how much is left of it behind things
uniform float slim = 0.0;           // seen from behind somebody's head: never more than so many dots to each side, and it begins a good metre before him. 0: from above

uniform bool broken = false;        // behind things it is dashed as well: a shot is not fired through a roof
uniform float slack = 0.02;         // how deep in something it may lie and still count as in front: more for lines drawn on uneven ground

varying float along;
varying float across;
varying flat vec2 pattern;          // x: 0 solid, 1 dashed, 2 dotted. y: 0 still, 0.5 runs, 1 runs and keeps to its right, so two ways between two people never cover each other
varying float wide;
varying flat vec3 hue;
varying float far;                  // how far down the view this is: what VERTEX says is turned once more by the engine after vertex()

void vertex() {
	vec3 at = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 run = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 out_ = normalize(cross(run, normalize(at)));
	float px = -at.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float w = max(half_width, px * least);
	if (slim > 0.0) w = min(w, px * slim);
	wide = w / (w * 4.0);
	at += out_ * (UV.y * 4.0 + (UV2.y > 0.9 ? 2.4 : 0.0)) * w;
	along = UV.x;
	across = UV.y;
	pattern = UV2;
	hue = pow(COLOR.rgb, vec3(2.2));     // colours on vertices come as they are written, and as light an orange so read is a pale yellow
	POSITION = PROJECTION_MATRIX * vec4(at, 1.0);
	far = at.z;
}

void fragment() {
	float d = abs(across);
	float core = 1.0 - smoothstep(wide * 0.7, wide * 1.2, d);
	float halo = exp(-d * 5.0) * (1.0 - smoothstep(0.7, 1.0, d));
	float run = along - TIME * 3.0 * step(0.1, pattern.y);
	float on = 1.0;
	if (pattern.x > 1.5) on = smoothstep(0.30, 0.24, abs(fract(along * 2.6) - 0.5));
	else if (pattern.x > 0.5) on = smoothstep(0.33, 0.30, abs(fract(run * 0.8) - 0.5));
	float pulse = pattern.x < 1.5 ? pow(fract(run * 0.22), 8.0) : 0.0;    // which way it is looked

	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float hidden = smoothstep(slack, slack + 0.10, v.z / v.w - far);
	if (broken) on *= mix(1.0, smoothstep(0.30, 0.24, abs(fract(along * 1.4) - 0.5)), hidden);
	float k = on * COLOR.a * strength * mix(1.0, slim > 0.0 ? 0.0 : behind, hidden);
	if (slim > 0.0) k *= smoothstep(1.7, 2.7, -far);
	// The core covers what is under it and a dark seam runs along both its sides, so lamplit paving neither shines through nor washes it out.
	float seam = (1.0 - smoothstep(wide * 1.6, wide * 3.2, d)) * (1.0 - core);
	ALBEDO = (mix(hue, vec3(1.0), pulse * 0.5) * core * 0.9) * k * brightness;
	ALPHA = clamp((core + seam * 0.40 + halo * 0.05) * k, 0.0, 1.0);
}
