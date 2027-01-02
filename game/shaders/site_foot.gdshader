// What is left of a thing that is being seen through: its foot, as solid as ever. See site_ghost for the rest, and SiteView.Through for when.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "site_kit.gdshaderinc"
#include "bounce.gdshaderinc"

instance uniform float above : instance_index(2) = 10000.0;     // metres, in the world; not in the place of what the decals have

void vertex() {
	kit = CUSTOM0;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	if (world_at.y > above) discard;
	vec3 albedo, bump, light, lean;
	float rough, metal, shade;
	kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light, lean);
	NORMAL = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z + (VIEW_MATRIX * vec4(lean, 0.0)).xyz * 1.3);
	ALBEDO = albedo;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.4;
	AO = shade;
	EMISSION = light;
	if (weather > 0.5) EMISSION += albedo * (1.0 - metal) * bounced(world_at, world_up, max(UV2.x, 0.0)) * shade;
}
