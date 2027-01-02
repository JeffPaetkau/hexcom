// A veil of dust going by over the yard (Drift.cs): a soft, torn patch that turns to the eye, lit by the sky and, where it is in the sun, by the sun.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "bounce.gdshaderinc"

uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;
uniform sampler2D depth_map : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 dust : source_color = vec3(0.60, 0.52, 0.42);
uniform float most = 0.36;

varying flat vec4 own;
varying flat vec3 light;

void vertex() {
	vec3 at = MODEL_MATRIX[3].xyz;
	float size = length(MODEL_MATRIX[0].xyz) * 5.0, age = INSTANCE_CUSTOM.y;
	own = vec4(fract(at.y * 71.3 + float(INSTANCE_ID) * 0.377), float(INSTANCE_ID) * 0.731, smoothstep(0.0, 0.30, age) * smoothstep(1.0, 0.55, age), size);
	float sunny = max(textureLod(bounce_map, at.xz / 192.0 + 0.5, 2.0).a, 0.0);
	light = dust * (vec3(0.30, 0.34, 0.39) + sun_light * 0.17 * sunny);
	vec3 middle = (VIEW_MATRIX * vec4(at.x, at.y + 0.5 + own.x, at.z, 1.0)).xyz;
	// Flat along the ground as such a thing is: as wide as it is, and half as high.
	VERTEX = middle + vec3(VERTEX.x * size * 1.5, VERTEX.y * size * 0.8, 0.0);
	POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
}

void fragment() {
	vec2 q = UV - 0.5;
	float round_it = smoothstep(0.5, 0.06, length(q));
	vec2 n = texture(noise_map, UV * 0.34 + own.yx + TIME * 0.006).rg;
	float torn = smoothstep(0.34, 0.72, n.r * 0.6 + n.g * 0.4);
	// Nothing of it ends in a line where it touches the ground.
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth_map, SCREEN_UV).r, 1.0);
	float soft = smoothstep(0.0, 0.9, VERTEX.z - behind.z / behind.w);
	ALBEDO = light;
	// From above one looks through all of it at once, and there it would be a cloud over somebody: hardly a breath is left.
	float down = smoothstep(0.30, 0.75, (INV_VIEW_MATRIX * vec4(normalize(-VERTEX), 0.0)).y * -1.0);
	ALPHA = most * mix(1.0, 0.22, down) * own.z * round_it * torn * soft;
}
