shader_type spatial;
// A round in flight or a beam: one ribbon from the muzzle to where it lands, lit where it is hot now.
// kind 0: tracer, 1: bolt, 2: beam. The afterimage of the energy kinds burns longest at the muzzle, so it points back at the shooter.
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled, skip_vertex_transform;

uniform int kind = 0;
uniform vec3 from;
uniform vec3 to;
uniform float head = 0.0;           // metres the front has gone
uniform float tail = 4.0;           // metres of it that burn
uniform float age = 0.0;            // seconds since the shot
uniform float linger = 0.8;         // seconds the afterimage takes to go
uniform float half_width = 0.02;
uniform float power = 5.0;
uniform vec3 tint : source_color = vec3(1.0, 0.7, 0.35);
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

varying float along;
varying float across;
varying float whole;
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
	whole = distance(from, to);
	along = t * whole;
	across = VERTEX.x * 2.0;
	VERTEX = at + side * across * wide;
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	float d = abs(across) * (kind == 0 ? 5.0 : 11.0);      // in half widths
	float behind = head - along;
	float passed = step(0.0, behind);
	vec3 lit = vec3(0.0);
	float core = exp(-d * d * 1.1);
	float glow = exp(-d * 0.62) * (1.0 - smoothstep(0.75, 1.0, abs(across)));

	if (kind == 0) {
		float burn = passed * exp(-behind / tail * 2.2) * smoothstep(0.0, 0.25, behind);
		lit = (mix(tint, vec3(1.0, 0.93, 0.8), 0.6) * core + tint * glow * 0.30) * burn * power;
		// The faintest vapour behind it.
		lit += vec3(0.55, 0.62, 0.7) * glow * passed * 0.035 * exp(-age * 7.0) * linger;
	} else {
		float now;
		if (kind == 1) now = passed * exp(-behind / tail * 1.8) * smoothstep(0.0, 0.18, behind);
		else now = passed * exp(-pow(age * 11.0, 2.0));
		float flicker = 0.85 + 0.3 * texture(noise, vec2(along * 0.31 - age * 5.0, 0.37)).r;
		lit = (mix(tint, vec3(1.0), 0.78) * core * 1.25 + tint * glow * 0.42) * now * power * flicker;

		// Afterimage: burnt air that thins from the far end first and frays as it goes.
		float share = along / max(whole, 0.01);
		float gone = clamp(age / linger, 0.0, 1.0);
		float left = passed * pow(1.0 - gone, 1.5) * smoothstep(0.0, 0.25, 1.0 - gone * 1.05 - share * gone * 0.9);
		float wisp = texture(noise, vec2(along * 0.09, across * 0.10 + age * 0.12)).r;
		float fray = mix(1.0, smoothstep(0.30, 0.75, wisp), clamp(gone * 2.2, 0.0, 1.0));
		float spreadout = exp(-d * mix(0.9, 0.42, gone)) * (1.0 - smoothstep(0.7, 1.0, abs(across)));
		lit += tint * (spreadout * 0.34 + core * 0.55 * (1.0 - gone)) * left * fray * mix(1.35, 0.55, share);
	}
	ALBEDO = lit * mix(0.55, 1.0, narrow);
}
