shader_type spatial;
// A burst of light in the air, there for a frame or two. kind 0: what burns ahead of a muzzle, seen from the side; 1: the same facing the viewer, a torn blot and
// never a star; 2: lit gas, soft; 3: a charge going off, a torn ball.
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
		// Burning gas is drawn out the way it flies, in threads: a hot root at the muzzle and two or three tongues that come loose from it, each of another length.
		float up = 1.0 - UV.y;
		float bent = p.x + (lumps(vec2(up * 3.0, 5.0)) - 0.5) * 0.35 * up;
		float width = 0.10 + 0.50 * sqrt(up) * (1.0 - 0.45 * up);
		float side = bent / width;
		float threads = lumps(vec2(side * 5.0 + 20.0, up * 2.2)) * 0.6 + lumps(vec2(side * 13.0 + 7.0, up * 4.5)) * 0.4;
		float reach = 0.35 + 0.75 * lumps(vec2(side * 2.2 + 31.0, 1.0));
		lit = pow(max(1.0 - abs(side), 0.0), 0.7) * smoothstep(0.38, 0.80, threads + 0.35 * (1.0 - up / reach)) * smoothstep(reach, reach * 0.35, up) * 1.2;
		lit += exp(-pow(abs(p.x) / 0.13, 2.0)) * smoothstep(0.24, 0.0, up) * 1.4;
	} else if (kind == 1) {
		// From ahead or behind: threads out of a small core, of every length, and none of them in a ring.
		vec2 q = p + vec2(hash(vec2(1.0)) - 0.5, hash(vec2(2.0)) - 0.5) * 0.25;
		float r = length(q), turn = atan(q.y, q.x);
		vec2 round_ = vec2(cos(turn), sin(turn));
		float out_ = 0.22 + 0.85 * pow(lumps(round_ * 1.7 + 9.0), 1.6);
		float threads = lumps(round_ * 3.2 + vec2(r * 2.6, 40.0)) * 0.65 + lumps(round_ * 7.0 + vec2(r * 6.0, 17.0)) * 0.35;
		lit = smoothstep(out_, out_ * 0.15, r) * smoothstep(0.30, 0.75, threads + 0.75 * (1.0 - r / out_)) * 0.8 + exp(-r * r * 30.0) * 0.7;
		lit *= smoothstep(1.0, 0.8, length(p));
	} else if (kind == 3) {
		float r = length(p + vec2(hash(vec2(1.0)) - 0.5, hash(vec2(2.0)) - 0.5) * 0.3);
		mat2 askew = mat2(vec2(0.80, 0.60), vec2(-0.60, 0.80));
		vec2 q = askew * (p * 2.6 + (torn - 0.5) * 0.7);
		float rough = lumps(q + 5.0) * 0.5 + lumps(askew * q * 2.3 + 9.0) * 0.3 + lumps(askew * askew * q * 5.1) * 0.2;
		lit = smoothstep(0.62, 0.12, r + (0.5 - rough) * 1.0) * smoothstep(1.0, 0.7, length(p)) + exp(-r * r * 14.0) * 0.7;
	} else {
		float r = length(p);
		lit = (exp(-r * 4.0) * 0.6 + exp(-r * 2.0) * 0.12) * (0.6 + 0.8 * torn) * (1.0 - smoothstep(0.6, 1.0, r));
	}
	lit *= pow(1.0 - age, 1.6);
	float depth = texture(depth_tex, SCREEN_UV).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	lit *= clamp((VERTEX.z - v.z / v.w) / (0.10 + size * 0.45) + 0.25, 0.0, 1.0);
	// Hot where there is much of it, and red at its edges before it is out.
	ALBEDO = mix(tint * mix(vec3(1.0, 0.55, 0.35), vec3(1.0), smoothstep(0.0, 0.45, lit)), core, clamp(lit * 0.9 - 0.15, 0.0, 0.9)) * lit * power;
}
