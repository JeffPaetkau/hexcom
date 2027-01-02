// The light in a room at a place, from RoomGlow.cs: rgb what windows, open doors and screens give, a how much of the lamps gets there.
global uniform sampler2D room_map : filter_linear, repeat_disable;
global uniform vec2 room_from;
global uniform vec2 room_size;

// n is the way the surface looks: what a wall has is what lies a hand's breadth before it.
vec4 room_glow(vec3 at, vec3 n) { return textureLod(room_map, (at.xz + n.xz * 0.24 - room_from) / room_size, 0.0); }
