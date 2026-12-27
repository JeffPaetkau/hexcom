// Small things lying about: pebbles, weeds, tar in the joints. They sink into the ground as the camera goes, so that none is ever seen to come or go
// and from where a commander sits there is nothing to draw.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

uniform float gone = 25.0;

varying vec3 shade;

void vertex() {
	shade = pow(COLOR.rgb, vec3(2.2));
	VERTEX *= smoothstep(gone, gone * 0.62, distance(MODEL_MATRIX[3].xyz, CAMERA_POSITION_WORLD));
}

void fragment() {
	ALBEDO = shade;
	ROUGHNESS = 0.95;
}
