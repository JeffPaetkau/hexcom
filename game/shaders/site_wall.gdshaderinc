// Walls, doors and roofs: site_kit, and a level to cut them off at so that a room can be looked into. What is above the level is
// pressed down to it, so the tops of the boxes make a clean flat section that the multisampling can smooth. `fade` dissolves the whole thing, for a roof.
// Only a roof does: what may throw away a point of itself is drawn without the quick test of depth, and there are forty walls.

#include "site_kit.gdshaderinc"
#include "bounce.gdshaderinc"
#include "room_glow.gdshaderinc"

instance uniform float cut_at = 100.0;
instance uniform float fade = 0.0;
instance uniform float hover = 0.0;
// One on a door's leaf, whose cut edge is bare steel; that of a wall is dark.
instance uniform float leaf = 0.0;
uniform vec3 section_colour : source_color = vec3(0.185, 0.180, 0.175);
uniform vec3 leaf_section : source_color = vec3(0.56, 0.56, 0.55);

varying float pressed;

void vertex() {
	// What hangs higher than the cut goes with the wall it hung on (Kit.Hung).
	float hung = UV2.x > 900.0 ? floor(UV2.x / 1000.0) : 0.0;
	UV2.x -= hung * 1000.0;
	bool stays = hung > 200.0;      // Kit.Stays: a frame, which the cut goes round
	bool gone = hung > 0.0 && !stays && (hung - 1.0) * 0.1 >= cut_at - 0.01;
	float over = stays ? 0.0 : max(0.0, UV2.x - cut_at);
	pressed = over > 0.0 ? 1.0 : 0.0;
	VERTEX = gone ? vec3(0.0) : VERTEX - vec3(0.0, over, 0.0);
	UV.y += over * (1.0 - abs(NORMAL.y));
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
#ifdef DISSOLVES
	if (fade > 0.0 && bayer(FRAGCOORD.xy) < fade) discard;
#endif
	vec3 albedo, bump, light, lean;
	float rough, metal, shade;
	kit_surface(UV, UV2, COLOR, albedo, bump, rough, metal, shade, light, lean);
	NORMAL = normalize(TANGENT * bump.x + BINORMAL * bump.y + NORMAL * bump.z + (VIEW_MATRIX * vec4(lean, 0.0)).xyz * 1.3);
	EMISSION = light + vec3(0.55, 0.60, 0.62) * hover * 0.35;
	SPECULAR = 0.4;
	AO = shade;
	if (pressed > 0.999) {
		// The section: one flat quiet tone, whatever was pressed into it.
		albedo = leaf > 0.5 ? leaf_section : section_colour;
		NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
		rough = 0.8;
		metal = 0.0;
		EMISSION = vec3(0.55, 0.60, 0.62) * hover * 0.35;
		AO = 1.0;
	}
	if (weather > 0.5) EMISSION += albedo * (1.0 - metal) * bounced(world_at, world_up, max(UV2.x, 0.0)) * shade;
	if (weather < 0.5 && pressed < 0.999) {
		// Higher up a wall more of the lamp gets by whatever stands about.
		vec4 glow = room_glow(world_at, world_up);
		float lamp = mix(mix(glow.a, 1.0, 0.65 * smoothstep(1.1, 2.6, UV2.x)), 1.0, unlit);
		EMISSION += albedo * (1.0 - metal) * glow.rgb * mix(0.75, 1.0, clamp(world_up.y, 0.0, 1.0));
		albedo *= mix(0.34, 1.0, lamp);
	}
	ALBEDO = albedo;
	ROUGHNESS = rough;
	METALLIC = metal;
}
