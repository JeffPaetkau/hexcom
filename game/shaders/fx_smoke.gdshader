shader_type spatial;
// A standing cloud of smoke, walked through step by step. Its plan is a drawn shape, so it stops at walls; it is lit by whatever lights there are.
render_mode cull_front, depth_test_disabled, depth_draw_never, diffuse_lambert_wrap, specular_disabled;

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
uniform vec2 floors = vec2(-1.5, 1.5);  // lowest and highest floor in it, over the base
uniform vec3 tint : source_color = vec3(0.72, 0.73, 0.745);

float churn(vec3 p) {
	vec3 slow = vec3(0.012, -0.030, 0.009) * age;
	float a = textureLod(billows, p * 0.13 + slow, 0.0).r;
	return a * 0.72 + textureLod(billows, p * 0.36 + slow * 2.3 + a * 0.15, 0.0).r * 0.28;
}

// How thick it is at a place, 0 to 1. The noise goes out in n and the height within it, 0 to 1, in h.
float thickness(vec3 p, out float n, out float h) {
	vec2 at = textureLod(shape, (p.xz - area.xy) / area.zw, 0.0).rg;
	n = 0.5; h = 0.0;
	if (at.r <= 0.0) return 0.0;
	float up = p.y - centre.y - at.g;
	h = up / height;
	if (h > 1.12 || h < -0.2) return 0.0;
	n = churn(p);
	float front = grown * (radius + 1.6) - length(p.xz - centre.xz) - max(up, 0.0) * 0.55;
	float deep = min(min(at.r / 0.50, (height * 1.10 - up) / 0.75), front / 0.8);
	return smoothstep(0.0, 1.15, deep + (n - 0.5) * 1.7 - going * 2.6) * mix(0.75, 1.15, n);
}

// The same with only the broad billows: enough to tell which way its skin faces, at a third of the price.
float bulk(vec3 p) {
	vec2 at = textureLod(shape, (p.xz - area.xy) / area.zw, 0.0).rg;
	float up = p.y - centre.y - at.g;
	float n = 0.5 + (textureLod(billows, p * 0.13 + vec3(0.012, -0.030, 0.009) * age, 0.0).r - 0.5) * 0.85;
	float front = grown * (radius + 1.6) - length(p.xz - centre.xz) - max(up, 0.0) * 0.55;
	float deep = min(min(at.r / 0.50, (height * 1.10 - up) / 0.75), front / 0.8);
	return smoothstep(0.0, 1.15, deep + (n - 0.5) * 1.7 - going * 2.6) * mix(0.75, 1.15, n);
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
	float flat_ = max(dot(way.xz, way.xz), 1e-5), b_ = dot(off, way.xz) / flat_, c_ = (dot(off, off) - (radius + 0.45) * (radius + 0.45)) / flat_;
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

	// Short steps through the skin, where the look of it is, and longer ones further in: eight metres in all.
	const int most = 16;
	const float swell = 1.16;
	float stride = 0.13;
	float t = from + stride * fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715))));
	float left = 1.0, shade = 0.0, n, h;
	float first = -1.0;
	for (int i = 0; i < most && t < to && left > 0.02; i++) {
		vec3 p = eye + way * t;
		float d = thickness(p, n, h);
		if (d > 0.004) {
			float stop = 1.0 - exp(-d * density * 1.7 * stride);
			shade += left * stop * mix(0.42, 1.10, clamp(h * 0.62 + (n - 0.36) * 1.5, 0.0, 1.0));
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
	ALBEDO = tint * shade / body;
	ROUGHNESS = 1.0;
	ALPHA = body * most_hidden;
}
