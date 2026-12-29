shader_type spatial;
// Chips, clods, splinters and shards: solid tumbling pieces that land and shrink away.
render_mode cull_disabled, skip_vertex_transform;

#include "fx_motion.gdshaderinc"

uniform vec2 size = vec2(0.02, 0.06);
uniform vec3 shape = vec3(1.0, 1.0, 1.0);
uniform vec3 tint : source_color = vec3(0.5, 0.49, 0.47);
uniform float shapes = 0.0;     // of how many pieces lying in one another each takes one, by UV
uniform float shine = 0.0;      // glass: glints as it turns

varying float glint;
varying float tone;

void vertex() {
	Flight f = fly(INSTANCE_ID);
	float there = step(0.0, f.t) * step(f.t, 1.0);
	float s = mix(size.x, size.y, f.dice2.y * f.dice2.y) * there * smoothstep(1.0, 0.8, f.t);
	if (shapes > 0.5) s *= step(abs(UV.x - mod(float(INSTANCE_ID), shapes)), 0.5);
	tone = 0.72 + 0.5 * f.dice2.w;      // a fresh break is paler than the skin of it
	// None right before the lens, where a crumb would be a brick.
	s *= smoothstep(0.5, 1.2, length((VIEW_MATRIX * vec4(f.at, 1.0)).xyz));
	float landed = f.at.y <= ground + 0.03 ? 0.15 : 1.0;
	float a = f.dice.x * 6.28 + min(f.seconds, 0.7) * (f.dice.y * 2.0 - 1.0) * 26.0;
	float b = f.dice.z * 6.28 + min(f.seconds, 0.7) * (f.dice2.z * 2.0 - 1.0) * 20.0;
	mat3 turn = mat3(vec3(cos(a), 0.0, -sin(a)), vec3(0.0, 1.0, 0.0), vec3(sin(a), 0.0, cos(a)))
			* mat3(vec3(1.0, 0.0, 0.0), vec3(0.0, cos(b), sin(b)), vec3(0.0, -sin(b), cos(b)));
	vec3 world = f.at + turn * (VERTEX * shape * (0.6 + 0.8 * f.dice2.xzw)) * s;
	world.y = max(world.y, ground);
	vec3 n = turn * NORMAL;
	VERTEX = (VIEW_MATRIX * vec4(world, 1.0)).xyz;
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	glint = pow(abs(sin(a * 1.7 + b)), 24.0) * landed;
}

void fragment() {
	ALBEDO = tint * tone;
	ROUGHNESS = mix(0.9, 0.08, shine);
	METALLIC = shine * 0.3;
	EMISSION = vec3(0.8, 0.95, 1.0) * glint * shine * 3.0;
}
