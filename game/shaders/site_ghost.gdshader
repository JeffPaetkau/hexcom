// A thing between the camera and whoever matters, above its foot: hardly there, a little more of it at its edges, so that one knows what stands there and how
// high. It keeps nothing out of the picture: no depth, so that people behind it are people and not outlines, and the grid lies on the ground beyond it.
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_disabled, shadows_disabled;

#include "site_kit.gdshaderinc"

instance uniform float above : instance_index(2) = 10000.0;     // metres, in the world; not in the place of what the decals have
instance uniform float thin : instance_index(3) = 0.0;

void vertex() {
	kit = CUSTOM0;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	if (world_at.y <= above) discard;
	vec3 albedo, bump, light, lean;
	float rough, metal, shade;
	kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light, lean);
	float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	// Just over the foot it is denser, so that the one goes over into the other.
	float low = 1.0 - smoothstep(0.0, 0.35, world_at.y - above);
	ALBEDO = albedo;
	ROUGHNESS = 1.0;
	EMISSION = light * (1.0 - thin);
	ALPHA = mix(1.0, 0.10 + 0.22 * edge + 0.20 * low, thin);
}
