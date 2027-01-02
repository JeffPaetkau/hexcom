// How bright it is round a pixel, 0 to 1 in full daylight, from what has been drawn so far: in a dark room a mark must not shine like a lamp.
// Whoever uses it has the engine copy the picture once before the marks.
uniform sampler2D drawn : hint_screen_texture, filter_linear, repeat_disable;

float daylight(vec2 uv, vec2 dot_) {
	const vec3 eye = vec3(0.21, 0.72, 0.07);
	float l = min(dot(textureLod(drawn, uv + vec2(-7.0, 3.5) * dot_, 0.0).rgb, eye), 1.0) + min(dot(textureLod(drawn, uv + vec2(6.5, -4.5) * dot_, 0.0).rgb, eye), 1.0);
	return clamp(l / 0.60, 0.0, 1.0);
}
