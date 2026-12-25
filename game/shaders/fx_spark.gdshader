shader_type spatial;
// Hot bits: streaks drawn along their own flight that cool from white through orange to nothing.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, skip_vertex_transform;

#include "fx_motion.gdshaderinc"

uniform vec2 size = vec2(0.008, 0.02);  // half widths
uniform float streak = 0.03;            // seconds of flight each one smears over
uniform vec3 hot : source_color = vec3(1.0, 0.86, 0.6);
uniform vec3 cool : source_color = vec3(1.0, 0.32, 0.06);
uniform float power = 6.0;

varying float heat;

void vertex() {
	Flight f = fly(INSTANCE_ID);
	float there = step(0.0, f.t) * step(f.t, 1.0);
	vec3 at = (VIEW_MATRIX * vec4(f.at, 1.0)).xyz;
	vec3 run = (VIEW_MATRIX * vec4(f.velocity, 0.0)).xyz * streak;
	run.z *= 0.5;
	float px = -at.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float w = max(mix(size.x, size.y, f.dice2.y) * (1.0 - 0.6 * f.t), px * 0.7);
	vec3 along = run + normalize(run + vec3(1e-4)) * w;
	vec3 across = normalize(cross(along, at)) * w;
	VERTEX = at + (along * (VERTEX.y * 2.0 - 1.0 + 0.0) + across * VERTEX.x * 2.0) * there;
	heat = pow(clamp(1.0 - f.t, 0.0, 1.0), 1.4) * there * (0.4 + 0.6 * f.dice.z) * (0.75 + 0.25 * sin(f.seconds * 90.0 + f.dice.x * 40.0));
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float shape = (1.0 - smoothstep(0.2, 1.0, abs(p.x))) * smoothstep(1.0, 0.3, p.y) * smoothstep(-1.0, 0.6, -p.y);
	ALBEDO = mix(cool, hot, heat * heat) * heat * power * shape;
}
