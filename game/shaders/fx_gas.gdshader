shader_type spatial;
// Gas: heavier than air and never a cloud. It lies along the floor to the shin, creeps out from where the can fell, stands higher against walls and in door frames where it has
// nowhere to go, and over it there is only a stain in the air. Whoever stands in it is seen through it. Its plan is a drawn shape, as for smoke.
render_mode cull_front, depth_test_disabled, depth_draw_never, specular_disabled;

#include "fx_lit.gdshaderinc"

uniform sampler2D shape : filter_linear, repeat_disable;    // r: metres inside its edge on the plan. g: height of its floor over the base
uniform sampler3D billows : filter_linear, repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec4 area;                  // corner and size of the shape on the plan
uniform vec3 centre;                // on the ground
uniform float radius = 3.0;
uniform float height = 2.6;
uniform float density = 1.0;        // 1 in a room, 0.4 in the open
uniform float grown = 1.0;          // 0 only just let off, 1 as far as it gets
uniform float going = 0.0;          // 0 whole, 1 all gone
uniform float age = 0.0;
uniform vec3 sun = vec3(-0.847, 0.375, 0.377);  // the way to it
uniform vec2 floors = vec2(-1.5, 1.5);  // lowest and highest floor in it, over the base
uniform vec3 tint : source_color = vec3(0.55, 0.565, 0.43);

const float head = 1.7;             // over this there is nothing of it

float thickness(vec3 p) {
	vec2 at = textureLod(shape, (p.xz - area.xy) / area.zw, 0.0).rg;
	if (at.r <= 0.0) return 0.0;
	float up = p.y - centre.y - at.g;
	if (up < -0.15 || up > head) return 0.0;
	// It slides outwards along the floor, slowly, in long flat tongues.
	vec2 off = p.xz - centre.xz;
	vec2 out_ = off / max(length(off), 0.3);
	vec3 q = vec3(p.x, p.y * 2.6, p.z);
	float a = textureLod(billows, q * 0.11 - vec3(out_.x, 0.10, out_.y) * age * 0.012, 0.0).r;
	float n = a * 0.62 + textureLod(billows, q * 0.31 + a * 0.30 - vec3(out_.y, 0.0, -out_.x) * age * 0.010, 0.0).r * 0.38;
	float wall = 1.0 - smoothstep(0.05, 0.85, at.r);
	float lies = (0.13 + 0.17 * wall) * (0.55 + 0.9 * n);
	float low = exp(-max(up, 0.0) / lies) * mix(0.03, 1.60, smoothstep(0.40, 0.68, n + 0.14 * wall));
	float front = grown * (radius + 1.8) - length(off) - 0.9 * n;
	return (low + 0.045 * (1.0 - smoothstep(0.9, head, up))) * smoothstep(0.0, 0.14, at.r) * smoothstep(0.0, 0.9, front);
}

void fragment() {
	vec3 eye = INV_VIEW_MATRIX[3].xyz;
	vec3 way = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - eye);
	vec3 low = vec3(area.x, centre.y + floors.x - 0.15, area.y), high = vec3(area.x + area.z, centre.y + floors.y + head, area.y + area.w);
	vec3 a = (low - eye) / way, b = (high - eye) / way;
	vec3 enter = min(a, b), leave = max(a, b);
	float from = max(max(max(enter.x, enter.y), enter.z), 0.0), to = min(min(leave.x, leave.y), leave.z);

	float depth = textureLod(depth_tex, SCREEN_UV, 0.0).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	to = min(to, distance((INV_VIEW_MATRIX * vec4(v.xyz / v.w, 1.0)).xyz, eye));
	if (to <= from) discard;

	// Counted back from the floor, for that is where it lies: closer together there.
	const int most = 14;
	float dice = fract(52.9829189 * fract(dot(FRAGCOORD.xy + 5.588238 * mod(floor(TIME * 60.0), 64.0), vec2(0.06711056, 0.00583715))));
	float long_ = to - from, much = 0.0, last = 0.0;
	for (int i = 0; i < most; i++) {
		float share = (float(i) + dice) / float(most);
		float back = long_ * share * share;
		float stride = back - last;
		last = back;
		float t = to - back;
		much += thickness(eye + way * t) * stride * smoothstep(0.3, 1.6, t);
	}
	float body = 1.0 - exp(-much * 2.1 * mix(0.35, 1.0, smoothstep(0.3, 1.0, density)) * (1.0 - going));
	if (body < 0.004) discard;

	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
	vec3 skin = eye + way * max(to - 0.3, from);
	LIGHT_VERTEX = (VIEW_MATRIX * vec4(skin, 1.0)).xyz;
	// What stands higher towards the sun, against a wall or in a tongue of it, takes the sun from the rest.
	sunlit = exp(-1.1 * (thickness(skin + sun * 0.3) + thickness(skin + sun * 0.8)));
	thin = 1.0 - body;
	ALBEDO = tint;
	ROUGHNESS = 1.0;
	// However much of it one looks through, a man in it is not lost.
	ALPHA = body * 0.47;
}
