shader_type spatial;
// Something that burns on its way from the muzzle to where it lands: a short bright streak with nothing behind it.
// kind 0: a tracer, which most rounds are not; 1: the bolt of an energy weapon, whiter and with more of a glow.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, skip_vertex_transform;

uniform int kind = 0;
uniform vec3 from;
uniform vec3 to;
uniform float head = 0.0;           // metres the front has gone
uniform float tail = 4.0;           // metres of it that burn
uniform float half_width = 0.02;
uniform float power = 5.0;
uniform vec3 tint : source_color = vec3(1.0, 0.7, 0.35);

varying float along;
varying float across;
varying float narrow;

void vertex() {
	vec3 a = (VIEW_MATRIX * vec4(from, 1.0)).xyz, b = (VIEW_MATRIX * vec4(to, 1.0)).xyz;
	float t = VERTEX.y + 0.5;
	vec3 at = mix(a, b, t);
	vec3 side = normalize(cross(b - a, at));
	float px = -at.z * 2.0 / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float w = max(half_width, px * 0.8);
	narrow = half_width / w;
	float wide = w * (kind == 0 ? 5.0 : 11.0);
	along = t * distance(from, to);
	across = VERTEX.x * 2.0;
	VERTEX = at + side * across * wide;
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	float d = abs(across) * (kind == 0 ? 5.0 : 11.0);      // in half widths
	float behind = head - along;
	float burn = step(0.0, behind) * smoothstep(0.0, 0.2, behind) * pow(clamp(1.0 - behind / tail, 0.0, 1.0), 1.5);
	float core = exp(-d * d * 1.1);
	float glow = exp(-d * 0.62) * (1.0 - smoothstep(0.75, 1.0, abs(across)));
	vec3 lit = (mix(tint, vec3(1.0, 0.95, 0.88), kind == 0 ? 0.6 : 0.78) * core + tint * glow * (kind == 0 ? 0.06 : 0.10)) * burn * power;
	ALBEDO = lit * mix(0.55, 1.0, narrow);
}
