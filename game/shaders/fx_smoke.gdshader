shader_type spatial;
// A standing cloud of smoke, walked through step by step. Its plan is a drawn shape, so it stops at walls; it is lit by whatever lights there are.
render_mode cull_front, depth_test_disabled, depth_draw_never, specular_disabled;

#include "fx_lit.gdshaderinc"

uniform sampler2D shape : filter_linear, repeat_disable;    // r: metres inside its edge on the plan. g: height of its floor over the base
uniform sampler3D billows : filter_linear, repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec4 area;                  // corner and size of the shape on the plan
uniform vec3 centre;                // on the ground
uniform float radius = 3.0;
uniform float height = 2.6;
uniform float density = 1.0;        // 1 thick, 0.4 thin
uniform float grown = 1.0;          // 0 only just let off, 1 full size
uniform float going = 0.0;          // 0 whole, 1 all gone
uniform float age = 0.0;
uniform vec3 sun = vec3(-0.847, 0.375, 0.377);  // the way to it
uniform vec2 floors = vec2(-1.5, 1.5);  // lowest and highest floor in it, over the base
uniform vec3 tint : source_color = vec3(0.72, 0.73, 0.745);

// It boils upwards and leans with the wind.
const vec3 drift = vec3(-0.024, -0.042, -0.011);

float churn(vec3 p) {
	vec3 slow = drift * age;
	float a = textureLod(billows, p * 0.13 + slow, 0.0).r;
	return a * 0.66 + textureLod(billows, p * 0.38 + slow * 2.1 + a * 0.22, 0.0).r * 0.34;
}

// How thick it is where the noise is n: nothing at its edge, which the noise eats into, most in the middle and near the ground. Out in the open it may
// swell a little past the circle it hides, but never through a wall. Grown thin it is eaten through and hangs in rags.
float body_of(vec3 p, vec2 at, float up, float n) {
	float off = length(p.xz - centre.xz);
	float inside = at.r + 0.5 * smoothstep(radius - 1.1, radius - 0.2, off);
	if (inside <= 0.0) return 0.0;
	float heap = height * (0.50 + 0.62 * smoothstep(0.0, 1.9, inside));
	float front = grown * (radius + 1.6) - off - max(up, 0.0) * 0.55;
	float deep = min(min(inside / 1.15, (heap - up) / 0.85), front / 0.8);
	// Where nothing but distance ends it, it ends in rags and not at a line.
	float ends = smoothstep(radius + 0.55, radius - 0.1, off + (n - 0.5) * 1.2);
	float eaten = 0.10 + 0.42 * (1.0 - smoothstep(0.35, 1.0, density)) + going * 2.6;
	return smoothstep(0.0, 0.95, deep - eaten + (n - 0.5) * 2.3) * smoothstep(0.0, 0.4, inside) * ends
			* mix(0.65, 1.45, smoothstep(0.2, 2.2, inside)) * mix(1.30, 0.80, clamp(up / height, 0.0, 1.0));
}

// How thick it is at a place. The noise goes out in n and the height within it, 0 to 1, in h.
float thickness(vec3 p, out float n, out float h) {
	vec2 at = textureLod(shape, (p.xz - area.xy) / area.zw, 0.0).rg;
	n = 0.5; h = 0.0;
	if (at.r <= -0.5) return 0.0;
	float up = p.y - centre.y - at.g;
	h = up / height;
	if (h > 1.15 || h < -0.2) return 0.0;
	n = churn(p);
	return body_of(p, at, up, n);
}

// The same with only the broad billows: enough to tell which way its skin faces, at a third of the price.
float bulk(vec3 p) {
	vec2 at = textureLod(shape, (p.xz - area.xy) / area.zw, 0.0).rg;
	float n = 0.5 + (textureLod(billows, p * 0.13 + drift * age, 0.0).r - 0.5) * 0.85;
	return body_of(p, at, p.y - centre.y - at.g, n);
}

void fragment() {
	vec3 eye = INV_VIEW_MATRIX[3].xyz;
	vec3 way = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - eye);
	vec3 low = vec3(area.x, centre.y + floors.x - 0.2, area.y), high = vec3(area.x + area.z, centre.y + floors.y + height * 1.12, area.y + area.w);
	vec3 a = (low - eye) / way, b = (high - eye) / way;
	vec3 enter = min(a, b), leave = max(a, b);
	float from = max(max(max(enter.x, enter.y), enter.z), 0.0), to = min(min(leave.x, leave.y), leave.z);

	// And no further than the circle it cannot leave.
	vec2 off = eye.xz - centre.xz;
	float flat_ = max(dot(way.xz, way.xz), 1e-5), b_ = dot(off, way.xz) / flat_, c_ = (dot(off, off) - (radius + 0.55) * (radius + 0.55)) / flat_;
	float root = b_ * b_ - c_;
	if (root <= 0.0) discard;
	from = max(from, -b_ - sqrt(root));
	to = min(to, -b_ + sqrt(root));
	if (to <= from) discard;

	float depth = textureLod(depth_tex, SCREEN_UV, 0.0).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	vec3 behind = (INV_VIEW_MATRIX * vec4(v.xyz / v.w, 1.0)).xyz;
	to = min(to, distance(behind, eye));
	if (to <= from) discard;

	// Short steps through the skin, where the look of it is, and longer ones further in: seven and a half metres in all.
	const int most = 12;
	const float swell = 1.25;
	float stride = 0.14;
	// Begun somewhere else every frame, so that the smoothing over time takes the steps for one cloud and not for a pile of plates.
	float t = from + stride * fract(52.9829189 * fract(dot(FRAGCOORD.xy + 5.588238 * mod(floor(TIME * 60.0), 64.0), vec2(0.06711056, 0.00583715))));
	float left = 1.0, shade = 0.0, sky = 0.0, before = 3.0, n, h;
	float first = -1.0;
	for (int i = 0; i < most && t < to && left > 0.02; i++) {
		vec3 p = eye + way * t;
		// Right before the lens it gives way, or it would be a pane of milk over everything.
		float d = thickness(p, n, h) * smoothstep(0.5, 3.0, t);
		if (d > 0.004) {
			float stop = 1.0 - exp(-d * density * 1.7 * stride);
			// Its own shadow: how much of it lies towards the sun, close by and further off. And how much of the sky it sees: less low down and in its folds.
			if (left <= 0.25) before = 3.0;
			else if ((i & 1) == 0 || first < 0.0) before = 1.1 * bulk(p + sun * 0.45) + 2.4 * bulk(p + sun * 1.3);
			shade += left * stop * exp(-before * mix(0.6, 1.0, density));
			sky += left * stop * clamp(0.30 + 0.45 * h + (n - 0.42) * 1.5, 0.12, 1.0);
			left *= 1.0 - stop;
			if (first < 0.0 && left < 0.72) first = t;
		}
		t += stride;
		stride *= swell;
	}
	float body = 1.0 - left;
	if (body < 0.004) discard;
	if (first < 0.0) first = min(t, to);

	// Which way its skin faces there, for the lights.
	vec3 skin = eye + way * first;
	const float e = 0.38;
	const vec2 k = vec2(1.0, -1.0);     // four corners of a cube give the slope as well as six faces do
	vec3 slope = (k.xyy * bulk(skin + k.xyy * e * 0.7) + k.yyx * bulk(skin + k.yyx * e * 0.7)
			+ k.yxy * bulk(skin + k.yxy * e * 0.7) + k.xxx * bulk(skin + k.xxx * e * 0.7)) * 0.7;
	vec3 facing = normalize(-slope * 0.9 + vec3(0.0, 0.40, 0.0) - way * 0.30);

	// Looked down on, it lets through a little of whatever stands in it, so nobody is lost to the player; seen from the side it is a wall.
	vec2 under = textureLod(shape, (behind.xz - area.xy) / area.zw, 0.0).rg;
	float stands = smoothstep(0.25, 0.55, behind.y - centre.y - under.g) * smoothstep(0.10, 0.35, under.r) * step(behind.y - centre.y - under.g, height);
	float down = smoothstep(0.25, 0.75, -way.y);
	float most_hidden = mix(0.98, mix(0.90, 0.58, stands), down) * mix(0.35, 1.0, smoothstep(0.2, 1.0, density));

	NORMAL = normalize((VIEW_MATRIX * vec4(facing, 0.0)).xyz);
	LIGHT_VERTEX = (VIEW_MATRIX * vec4(skin, 1.0)).xyz;
	ALBEDO = tint;
	AO = sky / body;
	sunlit = shade / body;
	thin = left;
	ROUGHNESS = 1.0;
	ALPHA = body * most_hidden;
}
