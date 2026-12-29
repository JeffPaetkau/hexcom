shader_type spatial;
// The single grains of dust in a ray of sun: each a dot of a picture point or so, adrift, and seen only where the sun really is and only from near by.
render_mode blend_add, cull_disabled, depth_draw_never, specular_disabled, ambient_light_disabled, fog_disabled, skip_vertex_transform;

uniform vec3 corner;                // the shaft: a corner of the hole, and its three sides
uniform vec3 wide;
uniform vec3 high;
uniform vec3 deep;
varying float seen;

vec4 random4(float n) {
	vec4 p = fract(vec4(n * 1.37 + 3.1) * vec4(0.1031, 0.1030, 0.0973, 0.1099));
	p += dot(p, p.wzxy + 33.33);
	return fract((p.xxyz + p.yzzw) * p.zywx);
}

void vertex() {
	vec4 d = random4(float(INSTANCE_ID)), e = random4(float(INSTANCE_ID) + 311.0);
	vec3 share = fract(d.xyz + (e.xyz - 0.5) * vec3(0.012, 0.010, 0.006) * TIME);
	vec3 there = corner + wide * share.x + high * share.y + deep * share.z;
	there += 0.03 * sin(TIME * (0.3 + e.wxy * 0.5) + d.wxy * 6.28);
	vec3 v = (VIEW_MATRIX * vec4(there, 1.0)).xyz;
	// Never smaller than it can be drawn: fainter instead.
	float size = mix(0.0008, 0.0034, e.w * e.w * e.w), least = -v.z / abs(PROJECTION_MATRIX[1][1]) / VIEWPORT_SIZE.y * 1.6;
	float drawn = max(size, least);
	vec3 border = smoothstep(vec3(0.0), vec3(0.08), share) * smoothstep(vec3(1.0), vec3(0.92), share);
	seen = min(size * size / (drawn * drawn), 1.0) * smoothstep(0.25, 0.7, -v.z) * (1.0 - smoothstep(3.0, 6.5, -v.z)) * border.x * border.y * border.z;
	VERTEX = v + vec3(VERTEX.xy * 2.0 * drawn, 0.0) * step(0.004, seen);
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	ALBEDO = vec3(1.0);
	ALPHA = seen * smoothstep(1.0, 0.2, length(UV * 2.0 - 1.0));
}

void light() {
	// Brighter than white: a grain is a spark in the sun, and smoothed over several frames the most of it is lost.
	if (LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * (1.6 + 2.5 * pow(max(-dot(VIEW, LIGHT), 0.0), 2.0));
}
