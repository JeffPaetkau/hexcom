shader_type spatial;
// A burst of light in the air. kind 0: muzzle flame along the barrel, 1: star and bloom facing the viewer, 2: soft ball of light.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, skip_vertex_transform;

uniform int kind = 1;
uniform float age = 0.0;            // 0 to 1
uniform float seed = 0.0;
uniform vec3 origin;
uniform vec3 ahead = vec3(0.0, 0.0, -1.0);
uniform float size = 0.5;
uniform float power = 8.0;
uniform vec3 tint : source_color = vec3(1.0, 0.68, 0.32);
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

float hash(float n) { return fract(sin(n * 127.1 + seed * 311.7) * 43758.5453); }

void vertex() {
	vec3 at = (VIEW_MATRIX * vec4(origin, 1.0)).xyz;
	if (kind == 0) {
		vec3 run = (VIEW_MATRIX * vec4(ahead, 0.0)).xyz;
		vec3 side = normalize(cross(run, at));
		float grown = size * (0.55 + 0.45 * smoothstep(0.0, 0.35, age));
		at += run * (VERTEX.y + 0.5) * grown + side * VERTEX.x * grown * 0.42;
	} else {
		at += vec3(VERTEX.xy, 0.12) * size * 2.0;
	}
	VERTEX = at;
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float lit;
	vec3 core = vec3(1.0, 0.95, 0.85);
	if (kind == 0) {
		float up = 1.0 - UV.y;
		float ragged = 0.75 + 0.5 * hash(floor(up * 7.0));
		float width = mix(0.20, 0.75, smoothstep(0.0, 0.35, up)) * (1.0 - smoothstep(0.3, 1.0, up)) * ragged + 0.02;
		lit = exp(-pow(abs(p.x) / width, 2.0) * 2.2) * (1.0 - smoothstep(0.5, 1.0, up)) * smoothstep(0.0, 0.04, up);
		lit *= 1.0 - smoothstep(0.35, 1.0, age);
	} else if (kind == 1) {
		float r = length(p), a = atan(p.y, p.x);
		float n = 5.0 + floor(hash(1.0) * 3.0);
		float ray = pow(abs(cos((a + hash(2.0) * 6.28) * n * 0.5)), 10.0) * (0.35 + 0.65 * hash(floor((a + 3.1416) * n / 3.1416)));
		lit = exp(-r * 9.0) * 1.6 + ray * exp(-r * 4.5) * 0.55 + exp(-r * 3.2) * 0.10;
		lit *= (1.0 - smoothstep(0.75, 1.0, r)) * pow(1.0 - age, 1.6);
	} else {
		float r = length(p);
		lit = (exp(-r * 5.0) + exp(-r * 2.4) * 0.22) * (1.0 - smoothstep(0.7, 1.0, r)) * pow(1.0 - age, 1.8);
	}
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	lit *= clamp((VERTEX.z - v.z / v.w) / (0.10 + size * 0.45) + 0.25, 0.0, 1.0);
	ALBEDO = mix(tint, core, clamp(lit * 0.9, 0.0, 0.9)) * lit * power;
}
