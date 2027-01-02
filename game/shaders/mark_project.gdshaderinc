// Shared by every mark that lies on the ground: a box is drawn, and each pixel in it asks the depth buffer what ground it is over.
// So marks follow slopes, steps and decks by themselves and never fight the ground for depth.

uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;
uniform sampler2D normal_tex : hint_normal_roughness_texture, filter_nearest, repeat_disable;
uniform float brightness = 1.0;
uniform float strength = 1.0;       // fades the whole mark in and out
uniform float slim = 0.0;           // seen from behind somebody's head: no line is thicker than so many pixels to each side, and none begins at the lens. 0: from above

struct Ground {
	vec3 at;        // world position of what is under the pixel
	float up;       // 1 on flat ground, 0 on a wall
	float pixel;    // metres one pixel covers there, along the ground
};

// The place alone, for whoever can tell from it that there is nothing to draw: most of the picture, and the rest is dear.
vec3 seen_at(vec2 uv, mat4 inv_projection) {
	vec4 view = inv_projection * vec4(uv * 2.0 - 1.0, texture(depth_tex, uv).r, 1.0);
	return view.xyz / view.w;
}

Ground ground_at(vec3 view, vec2 uv, mat4 inv_projection, mat4 inv_view, float viewport_height) {
	Ground g;
	g.at = (inv_view * vec4(view, 1.0)).xyz;
	vec3 n = normalize(texture(normal_tex, uv).rgb * 2.0 - 1.0);
	g.up = (inv_view * vec4(n, 0.0)).y;
	float facing = abs(dot(n, normalize(view)));
	if (slim > 0.0) g.up *= smoothstep(1.6, 2.6, -view.z);
	g.pixel = -view.z * 2.0 * abs(inv_projection[1][1]) / viewport_height * mix(1.0, 1.0 / max(facing, 0.2), 0.5);
	return g;
}

Ground ground_under(vec2 uv, mat4 inv_projection, mat4 inv_view, float viewport_height) {
	return ground_at(seen_at(uv, inv_projection), uv, inv_projection, inv_view, viewport_height);
}

// A line of a given half width round d = 0, never thinner than a pixel and a bit, so it does not break up from far off.
float line(float d, float half_width, float pixel) {
	float w = max(half_width, pixel * 0.65);
	if (slim > 0.0) w = min(w, pixel * slim);
	return 1.0 - smoothstep(w - pixel * 0.6, w + pixel * 0.6, abs(d));
}

// The same with a dark seam down both its sides, which is what makes a pale line hold on pale ground. x: the line, y: the seam.
vec2 seamed(float d, float half_width, float pixel) {
	float w = max(half_width, pixel * 0.85);
	if (slim > 0.0) { w = min(w, pixel * slim); half_width = w; }
	float core = 1.0 - smoothstep(w - pixel * 0.6, w + pixel * 0.6, abs(d));
	float seam = 1.0 - smoothstep(w + pixel * 0.4, w + max(pixel * 2.2, half_width * 1.6), abs(d));
	return vec2(core, seam * (1.0 - core));
}

float hash12(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * 0.1031);
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float noise12(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), f.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), f.x), f.y);
}

vec2 rotate2(vec2 p, float a) {
	float c = cos(a), s = sin(a);
	return vec2(c * p.x - s * p.y, s * p.x + c * p.y);
}
