// Everything built that is never cut open. See site_kit.gdshaderinc.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "site_kit.gdshaderinc"

void vertex() {
	kit = CUSTOM0;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 albedo, bump, light;
	float rough, metal, shade;
	kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light);
	NORMAL = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z);
	ALBEDO = albedo;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.4;
	AO = shade;
	EMISSION = light;
}
