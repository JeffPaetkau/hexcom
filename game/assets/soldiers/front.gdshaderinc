// Moves a figure to the front half of the depth range, in order among its own kind: it shows through walls and still hides its own far side.
vec4 to_front(vec4 clip) {
	clip.z = 0.5 * clip.z + 0.5 * clip.w;
	return clip;
}
