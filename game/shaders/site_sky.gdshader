// Dusk over another world: deep blue-green overhead, a band of fire low in the west, thin cloud lit from below, a ringed planet and two moons.
shader_type sky;

uniform vec3 zenith : source_color = vec3(0.075, 0.145, 0.265);
uniform vec3 upper : source_color = vec3(0.19, 0.31, 0.43);
uniform vec3 haze : source_color = vec3(0.47, 0.42, 0.42);
uniform vec3 fire : source_color = vec3(1.0, 0.50, 0.20);
uniform vec3 sun_to = vec3(-0.9, 0.1, 0.4);
uniform vec3 planet_to = vec3(0.45, 0.36, -0.82);
uniform float brightness = 1.0;
uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

float hash(vec3 p) { p = fract(p * 0.3183099 + 0.1); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }

vec4 ball(vec3 dir, vec3 to, float radius, vec3 tint, float marks) {
	float d = acos(clamp(dot(dir, to), -1.0, 1.0)) / radius;
	if (d > 1.02) return vec4(0.0);
	vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), to)), up = cross(to, right);
	vec2 q = vec2(dot(dir, right), dot(dir, up)) / sin(radius);
	vec3 n = right * q.x + up * q.y - to * sqrt(max(0.0, 1.0 - dot(q, q)));
	float lit = smoothstep(-0.15, 0.75, dot(n, normalize(sun_to + vec3(0.0, 0.25, 0.0) - to * 0.45)));
	float lat = q.y * 0.94 + q.x * 0.30;
	float bands = 0.5 + 0.22 * sin(lat * 7.0 + 0.6) + 0.16 * sin(lat * 17.0 + 1.9) + 0.09 * sin(lat * 41.0) + 0.10 * (textureLod(noise_map, vec2(q.x * 0.05, lat * marks * 0.6), 2.0).r - 0.5);
	return vec4(tint * (0.62 + 0.62 * smoothstep(0.2, 0.8, bands)) * lit, 1.0 - smoothstep(0.985, 1.0, d));
}

void sky() {
	vec3 dir = EYEDIR;
	float h = max(dir.y, 0.0);
	vec3 sun_flat = normalize(vec3(sun_to.x, 0.0, sun_to.z));
	float towards = dot(normalize(vec3(dir.x, 0.0001, dir.z)), sun_flat) * 0.5 + 0.5;

	vec3 c = mix(upper, zenith, smoothstep(0.05, 0.65, h));
	c = mix(c, haze, exp(-h * 7.5) * 0.85);
	float band = exp(-h * mix(15.0, 6.5, towards)) * pow(towards, 1.7);
	c = mix(c, fire, clamp(band * 1.05, 0.0, 1.0));
	c += fire * vec3(1.0, 0.8, 0.6) * pow(max(dot(dir, normalize(sun_to)), 0.0), 60.0) * 1.6;

	float night = smoothstep(0.12, 0.6, h) * (1.0 - towards * 0.6);
	vec3 cell = floor(dir * 260.0);
	float star = step(0.9984, hash(cell)) * smoothstep(0.55, 0.1, length(fract(dir * 260.0) - 0.5));
	vec3 heavens = c + vec3(0.8, 0.9, 1.0) * star * night * 0.8;

	// The planet and its ring, pale as a day moon.
	vec3 to = normalize(planet_to);
	vec4 planet = ball(dir, to, 0.105, vec3(0.80, 0.62, 0.50), 0.55);
	vec3 pole = normalize(vec3(0.30, 0.88, 0.36));
	float t = dot(to, pole) / dot(dir, pole);
	vec3 hit = dir * t - to;
	float ring_r = min(length(hit) / 0.105, 9.0);
	float ring = smoothstep(1.35, 1.42, ring_r) * (1.0 - smoothstep(2.25, 2.35, ring_r)) * step(0.0, t);
	ring *= 0.35 + 0.65 * texture(noise_map, vec2(ring_r * 0.32, 0.61)).g;
	ring *= 1.0 - 0.75 * (smoothstep(1.78, 1.81, ring_r) - smoothstep(1.86, 1.89, ring_r));
	if (!(ring_r < 2.4)) ring = 0.0;
	bool before = t < 1.0;
	vec3 ring_hue = vec3(0.86, 0.72, 0.60);
	float veil = smoothstep(0.02, 0.30, h);
	if (!before) heavens = mix(heavens, heavens * 0.55 + ring_hue * 0.36, ring * 0.75 * veil);
	heavens = mix(heavens, heavens * 0.5 + planet.rgb * 0.62, planet.a * veil);
	if (before) heavens = mix(heavens, heavens * 0.55 + ring_hue * 0.36, ring * 0.75 * veil);
	vec4 moon = ball(dir, normalize(vec3(-0.30, 0.42, -0.86)), 0.028, vec3(0.86, 0.88, 0.92), 1.7);
	heavens = mix(heavens, heavens * 0.45 + moon.rgb * 0.75, moon.a);
	moon = ball(dir, normalize(vec3(-0.12, 0.30, -0.95)), 0.013, vec3(0.92, 0.74, 0.62), 1.7);
	heavens = mix(heavens, heavens * 0.45 + moon.rgb * 0.75, moon.a);

	// Long thin cloud in two sheets, burning underneath towards the sun.
	vec2 p = dir.xz / (h + 0.16);
	p = mat2(vec2(0.86, 0.5), vec2(-0.5, 0.86)) * p;
	vec2 wander = (textureLod(noise_map, p * 0.006, 3.0).rg - 0.5) * 0.03;
	float n = textureLod(noise_map, p * vec2(0.012, 0.040) + wander, 1.5).r * 0.66 + textureLod(noise_map, p * vec2(0.034, 0.105) + wander * 1.6 + 0.3, 1.0).r * 0.24
		+ textureLod(noise_map, p * vec2(0.10, 0.26) + 0.7, 0.5).g * 0.10;
	float cloud = smoothstep(0.46, 0.86, n) * smoothstep(0.015, 0.12, h) * (1.0 - smoothstep(0.30, 0.8, h) * 0.75);
	vec3 glow = mix(vec3(0.27, 0.30, 0.38), fire * 1.05 + vec3(0.0, 0.08, 0.12), pow(towards, 2.4) * exp(-h * 2.0));
	heavens = mix(heavens, glow, cloud * 0.62);

	if (dir.y < 0.0) heavens = mix(heavens, vec3(0.20, 0.105, 0.125), smoothstep(0.0, -0.12, dir.y));
	COLOR = any(isnan(heavens)) ? c : heavens * brightness;
}
