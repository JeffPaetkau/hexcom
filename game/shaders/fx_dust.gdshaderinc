// The body of fx_dust and fx_dust_room, which differ in how they are lit.
uniform sampler2D plan : filter_linear, repeat_disable;     // r: metres to the nearest wall. g: the floor over the base. b: metres from the bang
uniform vec4 lies;                  // corner and size of the plan
uniform sampler3D billows : filter_linear, repeat_enable;
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 centre;                // on the ground
uniform vec2 low;                   // the corners of what it covers
uniform vec2 high;
uniform float reach = 4.0;          // metres
uniform float height = 2.75;
uniform float roofed = 0.0;         // 1: up to a ceiling, and not a heap
uniform float front = 1.0;          // how far out it is, as a share of the reach
uniform float dense = 0.5;          // light lost to the metre
uniform float age = 0.0;
uniform float seed = 0.0;
uniform vec3 wind = vec3(0.0);
uniform vec3 key = vec3(0.0, 1.0, 0.0);     // the way most of the light comes from
uniform vec3 tint : source_color = vec3(0.5, 0.47, 0.43);
uniform vec3 soot : source_color = vec3(0.16, 0.15, 0.14);
uniform vec3 fire : source_color = vec3(1.0, 0.52, 0.2);

varying float sunlit;
varying float thin;

#ifdef ROOM
// Within doors it is lit by hand: the engine's lamps shine through walls, and letting it work out every one of them for so much of the picture costs more than the dust does.
#include "room_glow.gdshaderinc"

uniform vec4 lamps[6];              // where, and how far
uniform vec4 shines[6];             // colour and strength, and how quickly it falls off

vec3 lit_by(vec3 at, vec3 facing, float shade_) {
	vec4 glow = room_glow(at, vec3(0.0));
	vec3 sum = (glow.rgb + vec3(0.05, 0.055, 0.065)) * mix(0.45, 1.0, shade_);
	for (int i = 0; i < 6; i++) {
		if (lamps[i].w <= 0.0) break;
		vec3 off = lamps[i].xyz - at;
		float far = max(length(off), 0.25), share = far / lamps[i].w;
		float falls = max(1.0 - share * share * share * share, 0.0);
		sum += shines[i].rgb * (falls * falls * pow(far, -shines[i].a) * mix(0.15, 1.0, dot(facing, off) / far * 0.5 + 0.5) * mix(0.35, 1.0, shade_) * clamp(glow.a, 0.0, 1.0));
	}
	return sum;
}
#else
void light() {
	float faces = dot(NORMAL, LIGHT) * 0.5 + 0.5;
	float through = thin * 0.6 * pow(max(-dot(VIEW, LIGHT), 0.0), 4.0);
	float lit = LIGHT_IS_DIRECTIONAL ? sunlit * mix(0.25, 0.9, faces) : mix(0.15, 1.0, faces) * mix(0.35, 1.0, sunlit);
	DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * (lit + through);
}
#endif

// How thick it is where the noise is n; out_ is how far from the bang, as a share of how far it gets.
float body_of(vec3 p, vec3 at, float n, out float out_) {
	out_ = at.b / reach;
	if (at.r <= 0.0 || out_ > front) return 0.0;
	float up = (p.y - centre.y - at.g) / height;
	if (up > 1.0 || up < -0.1) return 0.0;
	// In the open a heap that sinks in on itself, under a roof as high as the room but for its front, which rolls along the floor.
	float top = mix(1.0 - 0.72 * out_ * out_, 1.0 - 0.55 * smoothstep(0.72, 1.0, out_ / max(front, 0.01)), roofed) * mix(1.0, 0.8, roofed * smoothstep(1.0, 6.0, age));
	float skin = smoothstep(0.0, 0.34, top - up + (n - 0.5) * 0.9) * smoothstep(0.0, 0.30, front - out_ + (n - 0.5) * 0.45) * smoothstep(0.0, 0.12, at.r);
	// Torn: some of it hardly there and some twice as thick, and more so as it gets old.
	float torn = mix(0.25, 1.9, smoothstep(0.34 + 0.05 * min(age, 4.0), 0.68, n));
	return skin * torn * mix(1.7, 0.30, smoothstep(0.0, 0.9, out_)) * mix(1.25, 0.75, up);
}

float churn(vec3 p) {
	vec3 q = p - wind * age * 0.5 + vec3(seed);
	// Blown outwards at first, and then it turns over slowly where it hangs.
	vec3 rush = normalize(p - centre + vec3(0.0, 0.3, 0.0)) * 1.1 * (1.0 - exp(-age * 5.0));
	float a = textureLod(billows, (q - rush) * 0.15 - vec3(0.0, age * 0.012, 0.0), 0.0).r;
	return a * 0.60 + textureLod(billows, (q - rush * 1.5) * 0.46 + a * 0.25 - vec3(0.0, age * 0.03, 0.0), 0.0).r * 0.40;
}

float bulk(vec3 p) {
	float o;
	float n = 0.5 + (textureLod(billows, (p - wind * age * 0.5 + vec3(seed)) * 0.15, 0.0).r - 0.5) * 0.8;
	return body_of(p, textureLod(plan, (p.xz - lies.xy) / lies.zw, 0.0).rgb, n, o);
}

void fragment() {
	vec3 eye = INV_VIEW_MATRIX[3].xyz;
	vec3 way = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - eye);
	vec3 a = (vec3(low.x, centre.y - 0.6, low.y) - eye) / way, b = (vec3(high.x, centre.y + height + 0.3, high.y) - eye) / way;
	vec3 enter = min(a, b), leave = max(a, b);
	float from = max(max(max(enter.x, enter.y), enter.z), 0.25), to = min(min(leave.x, leave.y), leave.z);
	float depth = textureLod(depth_tex, SCREEN_UV, 0.0).r;
	vec4 v = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	to = min(to, distance((INV_VIEW_MATRIX * vec4(v.xyz / v.w, 1.0)).xyz, eye));
	if (to <= from) discard;

	const int most = 8;
	float dice = fract(52.9829189 * fract(dot(FRAGCOORD.xy + 5.588238 * mod(floor(TIME * 60.0), 64.0), vec2(0.06711056, 0.00583715))));
	// Steps that grow with the way from the eye, all of it in the same number.
	float far = to - from, last = 0.0;
	float before = 0.0;
	float left = 1.0, shade = 0.0, burnt = 0.0, sky = 0.0, mean = 0.0, glow = 0.0;
	for (int i = 0; i < most && left > 0.02; i++) {
		float share = (float(i) + dice) / float(most);
		float run = far * share * mix(share, 1.0, 0.45);
		float stride = run - last;
		last = run;
		float t = from + run;
		vec3 p = eye + way * t;
		vec3 at = textureLod(plan, (p.xz - lies.xy) / lies.zw, 0.0).rgb;
		if (at.r <= 0.0 || at.b > front * reach) continue;
		float n = churn(p), out_;
		// Right before the lens it gives way, or it would be a pane of milk over everything.
		float d = body_of(p, at, n, out_) * smoothstep(0.3, 2.2, t) * dense * 1.9;
		if (d <= 0.002) continue;
		float stop = 1.0 - exp(-d * stride);
		// Its own shadow, asked for at every other step.
		if ((i & 1) == 0 && left > 0.2) before = dense * 2.4 * bulk(p + key * 0.65);
		shade += left * stop * exp(-before * 1.5);
		burnt += left * stop * exp(-out_ * out_ * 16.0);
		sky += left * stop * clamp(0.35 + 0.45 * (p.y - centre.y) / height + (n - 0.45) * 1.4, 0.15, 1.0);
		vec3 off = p - centre - vec3(0.0, 0.5, 0.0);
		glow += left * stop * exp(-dot(off, off) * 1.6) * smoothstep(0.3, 0.7, n);
		mean += left * stop * t;
		left *= 1.0 - stop;
	}
	float body = 1.0 - left;
	if (body < 0.004) discard;
	vec3 skin = eye + way * (mean / body);

	// Which way its billows face there, a third of a metre off.
	const vec2 k = vec2(1.0, -1.0);
	vec3 where = (skin - wind * age * 0.5 + vec3(seed)) * 0.15;
	const float w = 0.0525;             // that, in the noise
	vec3 slope = 2.4 * (k.xyy * textureLod(billows, where + k.xyy * w, 0.0).r + k.yyx * textureLod(billows, where + k.yyx * w, 0.0).r
			+ k.yxy * textureLod(billows, where + k.yxy * w, 0.0).r + k.xxx * textureLod(billows, where + k.xxx * w, 0.0).r);
	vec3 facing = normalize(-slope * 0.7 + key * 0.45 - way * 0.35);
	// What burnt is black, and is soon lost in what was thrown up.
	vec3 colour = mix(tint, soot, burnt / body * exp(-age * 1.3) * 0.85);
	vec3 burns = fire * glow / body * 26.0 * exp(-age * 30.0) * smoothstep(0.11, 0.05, age);
#ifdef ROOM
	ALBEDO = colour * lit_by(skin, facing, shade / body) * mix(0.55, 1.0, sky / body) + burns;
#else
	NORMAL = normalize((VIEW_MATRIX * vec4(facing, 0.0)).xyz);
	LIGHT_VERTEX = (VIEW_MATRIX * vec4(skin, 1.0)).xyz;
	sunlit = shade / body;
	thin = left;
	ALBEDO = colour;
	EMISSION = burns;
	AO = sky / body;
	ROUGHNESS = 1.0;
#endif
	ALPHA = body;
}
