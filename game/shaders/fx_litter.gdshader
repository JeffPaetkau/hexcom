shader_type spatial;
// Chips that have come to rest. The mesh holds three pieces lying in one another; each chip keeps one, as UV says.

varying flat vec3 tint;

void vertex() {
	tint = pow(INSTANCE_CUSTOM.rgb, vec3(2.2));
	VERTEX *= step(abs(UV.x - float(INSTANCE_ID % 3)), 0.5);
}

void fragment() {
	ALBEDO = tint;
	ROUGHNESS = 0.95;
	SPECULAR = 0.3;
}
