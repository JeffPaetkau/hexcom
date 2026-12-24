// Teeth, gums and tongue behind the lips: little light reaches them, and no lamp shines on them.
shader_type spatial;
render_mode cull_disabled;
uniform vec3 colour = vec3(0.1);
uniform float lit = 0.22;
uniform float rough = 0.35;
void fragment() { ALBEDO = colour * lit; ROUGHNESS = rough; SPECULAR = 0.12; }
