shader_type spatial;
// A burst of light in the air, there for a frame or two. kind 0: what burns ahead of a muzzle, seen from the side; 1: the same facing the viewer, a torn blot and
// never a star; 2: lit gas, soft.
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

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7)) + seed * 74.7) * 43758.5453); }

float lumps(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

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
	float torn = lumps(p * 2.3 + 11.0) * 0.6 + lumps(p * 5.1 + 3.0) * 0.4;
	if (kind == 0) {
		// Two or three lumps of it, thinning away from the muzzle, with gaps between.
		float up = 1.0 - UV.y;
		float width = 0.16 + 0.55 * torn * smoothstep(0.0, 0.3, up) * (1.0 - 0.6 * up);
		lit = smoothstep(1.0, 0.1, abs(p.x + (torn - 0.5) * 0.5) / width) * smoothstep(0.30, 0.62, torn + 0.45 * (1.0 - up)) * smoothstep(1.0, 0.45, up);
	} else if (kind == 1) {
		float r = length(p + vec2(hash(vec2(1.0)) - 0.5, hash(vec2(2.0)) - 0.5) * 0.35);
		lit = smoothstep(0.75, 0.05, r + (0.5 - torn) * 1.1) * smoothstep(1.0, 0.7, length(p)) + exp(-r * 7.0) * 0.6;
	} else {
		float r = length(p);
		lit = (exp(-r * 4.0) * 0.6 + exp(-r * 2.0) * 0.12) * (0.6 + 0.8 * torn) * (1.0 - smoothstep(0.6, 1.0, r));
	}
	lit *= pow(1.0 - age, 1.6);
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	lit *= clamp((VERTEX.z - v.z / v.w) / (0.10 + size * 0.45) + 0.25, 0.0, 1.0);
	ALBEDO = mix(tint, core, clamp(lit * 0.9, 0.0, 0.9)) * lit * power;
}
