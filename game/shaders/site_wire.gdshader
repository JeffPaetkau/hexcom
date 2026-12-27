// Chain link. Near by it is wire; from play height no wire is as wide as a pixel, and then hardly a shade is left of it: never a pale sheet. That
// there is a fence is told by its posts, its rail and their shadows, and by the wires it is strained on, which are drawn here as thin dark lines.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled, diffuse_lambert, specular_disabled;

uniform sampler2D noise_map : filter_linear_mipmap, repeat_enable;

const float MESH = 0.055;   // metres across a diamond
const float WIRE = 0.0036;  // metres across the wire

void fragment() {
	vec2 q = vec2(UV.x + UV.y, UV.x - UV.y) * 0.7071 / MESH;
	vec2 w = max(fwidth(q), 0.0001);
	vec2 d = abs(fract(q) - 0.5);
	float half_wire = WIRE / MESH * 0.5;
	// How much of each pixel the wires cover, exactly enough to neither sparkle nor vanish.
	vec2 c = clamp((half_wire + w * 0.5 - (0.5 - d)) / w, 0.0, 1.0) * min(vec2(1.0), half_wire * 2.0 / w + step(w, vec2(half_wire * 2.0)));
	float far = smoothstep(0.3, 0.8, max(w.x, w.y));
	float cover = mix(max(c.x, c.y), 1.0 - pow(1.0 - half_wire * 2.0, 2.0), far);
	ALBEDO = vec3(0.085, 0.085, 0.08);      // darker than galvanising is: in the sun a veil as bright as that is a sheet of plastic
	ROUGHNESS = 0.8;
	// Looked at aslant, more wires stand in the way of the same view; a sheet turned edge on closes up, as real mesh does.
	float aslant = 1.0 / max(0.7, abs(dot(normalize(NORMAL), VIEW)));
	cover = mix(cover, 1.0 - pow(1.0 - clamp(cover, 0.0, 0.9), aslant), far);
	float mesh = cover * mix(1.2, 0.62 + 0.4 * texture(noise_map, UV * vec2(0.11, 0.23)).g, far);
	// The straining wires, foot, middle and head, as wide as they are or fainter where that is less than a pixel.
	float tall = max(fwidth(UV.y), 0.0001), straining = 0.0;
	for (int i = 0; i < 3; i++) {
		float wide = max(0.010, tall * 1.1);
		straining = max(straining, (1.0 - smoothstep(wide * 0.5, wide * 0.5 + tall, abs(UV.y - 0.10 - 1.05 * float(i)))) * min(1.0, 0.010 / tall + 0.30));
	}
	ALPHA = clamp(max(mesh, straining * 0.7), 0.0, 0.9);
}
