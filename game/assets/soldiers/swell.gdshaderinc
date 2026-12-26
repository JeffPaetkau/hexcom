// The same man swollen by a line's width, for an edge round him. The width is in pixels of a picture 1080 lines high and thins with
// distance. Its depth lies half a body behind him along the line of sight, so the edge never covers any part of the man himself.
vec4 swell(vec3 at, vec3 normal, float width, mat4 projection, vec2 size) {
	float away = length(at);
	vec4 clip = projection * vec4(at, 1.0), back = projection * vec4(at * (1.0 + 0.35 / away), 1.0);
	vec2 n = (projection * vec4(normal, 0.0)).xy;
	clip.xy += normalize(n + vec2(1e-5)) * width * mix(1.0, 0.45, smoothstep(8.0, 40.0, away)) * 2.0 / 1080.0 * vec2(size.y / size.x, 1.0) * clip.w;
	clip.z = back.z / back.w * clip.w;
	return clip;
}
