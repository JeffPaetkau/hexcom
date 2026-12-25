// Walls, doors and roofs: site_kit, and a level to cut them off at so that a room can be looked into. What is cut shows a solid section,
// drawn on the far side of the hollow shell. `fade` dissolves the whole thing, for a roof.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

#include "site_kit.gdshaderinc"

instance uniform float cut_at = 100.0;
instance uniform float fade = 0.0;
instance uniform float hover = 0.0;
uniform vec3 section_colour : source_color = vec3(0.055, 0.060, 0.066);

void vertex() {
	kit = CUSTOM0;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float bayer(vec2 p) {
	ivec2 i = ivec2(p) % ivec2(4);
	const float m[16] = float[](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (m[i.y * 4 + i.x] + 0.5) / 16.0;
}

void fragment() {
	if (UV2.x > cut_at || bayer(FRAGCOORD.xy) < fade) discard;
	vec3 albedo, bump, light;
	float rough, metal, shade;
	if (FRONT_FACING) {
		kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light);
		NORMAL = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z);
		ALBEDO = albedo;
		ROUGHNESS = rough;
		METALLIC = metal;
		SPECULAR = 0.4;
		AO = shade;
		EMISSION = light + vec3(0.10, 0.75, 0.85) * hover * (0.35 + 0.15 * sin(TIME * 6.0));
	} else {
		ALBEDO = section_colour;
		NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
		ROUGHNESS = 0.9;
		SPECULAR = 0.1;
	}
}
