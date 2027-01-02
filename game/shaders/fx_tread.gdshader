shader_type spatial;
// A footprint: the ground itself a little darker in the hollow and a little lighter on the rim that faces the sun. Laid on whatever is there, as the marks are.
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled, blend_premul_alpha;

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 to_sun = vec3(-0.847, 0.375, 0.377);

varying flat vec4 what;     // x: how deep, y: chance, z: 1 for the left
varying flat vec3 foot;
varying flat vec2 ahead;

void vertex() {
	what = INSTANCE_CUSTOM;
	foot = MODEL_MATRIX[3].xyz;
	ahead = normalize(-MODEL_MATRIX[2].xz);
}

// How deep the sole has gone in there: p.y towards the toe, metres.
float deep(vec2 p) {
	p.x += (what.z > 0.5 ? 0.010 : -0.010) * smoothstep(-0.02, 0.10, p.y);
	float wide = mix(0.036, 0.047, smoothstep(-0.06, 0.07, p.y));
	float sole = length(vec2(p.x, max(abs(p.y) - (0.145 - wide), 0.0))) - wide;
	float waist = smoothstep(0.030, 0.012, abs(p.y + 0.035));       // between heel and ball it hardly touches
	float bars = 0.72 + 0.28 * smoothstep(-0.3, 0.3, sin(p.y * 260.0));
	return (1.0 - smoothstep(-0.010, 0.006, sole)) * mix(1.0, 0.45, waist) * bars;
}

void fragment() {
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	vec3 at = (INV_VIEW_MATRIX * vec4(v.xyz / v.w, 1.0)).xyz;
	vec2 by = at.xz - foot.xz;
	vec2 p = vec2(dot(by, vec2(-ahead.y, ahead.x)), dot(by, ahead));
	float near = 1.0 - smoothstep(0.12, 0.20, abs(at.y - foot.y));
	if (near <= 0.0 || abs(p.x) > 0.07 || abs(p.y) > 0.17) discard;
	vec2 sun = vec2(dot(to_sun.xz, vec2(-ahead.y, ahead.x)), dot(to_sun.xz, ahead));
	float d = deep(p);
	float slope = deep(p + sun * 0.012) - deep(p - sun * 0.012);        // rises towards the sun: in its own shade
	float shade = d * 0.27 - slope * 0.38;
	ALBEDO = vec3(0.0);
	ALPHA = clamp(shade * what.x * near, -0.5, 0.7);
}
