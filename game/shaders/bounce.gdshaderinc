// The light of the sunlit ground on what stands on it, and whether the sun falls at a place (Bounce.cs). Lengths in metres; the map covers 96 to each side of the middle.
global uniform sampler2D bounce_map : filter_linear_mipmap, repeat_disable;
global uniform vec3 sun_way;
global uniform vec3 sun_light;
global uniform vec3 sky_light;

// What a surface there gets off the ground: most if it looks down or sideways, less the higher it is, and from further round about.
vec3 bounced(vec3 at, vec3 n, float high) {
	vec2 from = at.xz + n.xz * 1.2;
	vec3 ground = textureLod(bounce_map, from / 192.0 + 0.5, clamp(high * 0.5, 0.0, 3.0)).rgb;
	return ground * sun_light * (max(sun_way.y, 0.0) * (0.5 - 0.5 * n.y)) / (1.0 + 0.12 * high * high);
}
