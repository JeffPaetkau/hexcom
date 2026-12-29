// How smoke, gas and dust take light: not as a wall does, for it goes in, and out again on the other side. Bright towards the sun, a lamp or a flash, dark away from
// it, and with a bright edge where it is thin and one looks against the light. What it hides is no business of this: that is ALPHA, and is not touched.

varying float sunlit;       // how much of the sun gets through the cloud to what is seen of it
varying float thin;         // 1 where there is next to nothing of it, 0 where it is thick

void light() {
	float faces = dot(NORMAL, LIGHT) * 0.5 + 0.5;
	float through = thin * 0.8 * pow(max(-dot(VIEW, LIGHT), 0.0), 4.0);
	float lit = LIGHT_IS_DIRECTIONAL ? sunlit * mix(0.25, 0.9, faces) : mix(0.08, 1.0, faces * faces);
	DIFFUSE_LIGHT += LIGHT_COLOR / PI * ATTENUATION * (lit + through);
}
