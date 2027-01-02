// Everything built that is never cut open. See site_kit.gdshaderinc.
shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "site_kit.gdshaderinc"
#include "bounce.gdshaderinc"
#include "room_glow.gdshaderinc"

void vertex() {
	kit = CUSTOM0;
	world_at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_up = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	vec3 albedo, bump, light, lean;
	float rough, metal, shade;
	kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light, lean);
	NORMAL = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z + (VIEW_MATRIX * vec4(lean, 0.0)).xyz * 1.3);
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = 0.4;
	AO = shade;
	EMISSION = light;
	if (weather > 0.5) EMISSION += albedo * (1.0 - metal) * bounced(world_at, world_up, max(UV2.x, 0.0)) * shade;
	if (weather < 0.5) {
		// Higher up a wall more of the lamp gets by whatever stands about.
		vec4 glow = room_glow(world_at, world_up);
		float lamp = mix(mix(glow.a, 1.0, 0.65 * smoothstep(1.1, 2.6, UV2.x)), 1.0, unlit);
		EMISSION += albedo * (1.0 - metal) * glow.rgb * mix(0.75, 1.0, clamp(world_up.y, 0.0, 1.0));
		albedo *= mix(0.34, 1.0, lamp);
	}
	ALBEDO = albedo;
}
